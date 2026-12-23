#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>Moments of an action sequence that other presentation (sound, HUD) can follow.</summary>
    public enum ActionCue { CameraMove, Strike, Plank, VillageDone, TownDone, RoadDone, BanditLanded }

    /// <summary>
    /// Stages what any seat does on the board: the camera travels to the spot, the piece is hammered up behind a
    /// scaffold (or the bandit hops over), and confetti in the seat's color closes it. Every pose is a function of the
    /// animation queue's elapsed time, so pause, 2x, and skip apply here too. It never decides what happened: it only
    /// hides a rendered piece until its event is presented.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActionSequenceView : MonoBehaviour
    {
        private const float CameraLead = 0.75f;
        private const float QuickLead = 0.1f;
        private const float ReturnSeconds = 0.8f;

        private readonly List<Stage> waiting = new List<Stage>();
        private BoardEventAnimationQueue? queue;
        private BoardView? board;
        private BoardCameraRig? rig;
        private Stage? current;
        private SequenceProps? props;
        private float previousTime;
        private bool filming;
        private float lead;
        private Vector3 banditStart;

        public event Action<ActionCue>? CuePlayed;

        /// <summary>
        /// Whose actions the camera travels to. For anyone else pieces are still built up, but the camera stays with the
        /// player and the sequence is shorter.
        /// </summary>
        public Predicate<PlayerId> CameraFilter { get; set; } = _ => true;

        /// <summary>True while the camera is at an action.</summary>
        public bool IsFilming => current != null && filming;

        /// <summary>True while a sequence is being presented.</summary>
        public bool IsPlaying => current != null;

        /// <summary>True when the filter changed during a close-up and no longer wants it.</summary>
        public bool IsFilmingUnwanted => IsFilming && !Films(current!.Player);

        private bool Films(PlayerId player) => rig != null && CameraFilter(player);

        private float LeadFor(PlayerId player) => Films(player) ? CameraLead : QuickLead;

        public void Bind(BoardEventAnimationQueue animationQueue, BoardView boardView, BoardCameraRig? cameraRig)
        {
            if (animationQueue == null) throw new ArgumentNullException(nameof(animationQueue));
            if (boardView == null) throw new ArgumentNullException(nameof(boardView));
            Unbind();
            queue = animationQueue;
            board = boardView;
            rig = cameraRig;
            queue.AnimationStarted += OnAnimationStarted;
            queue.AnimationCompleted += OnAnimationCompleted;
            queue.SequenceDuration = DurationOf;
            board.PiecesRendered += Restage;
        }

        /// <summary>
        /// Announces events before the board renders their outcome, so new pieces stay hidden (and an upgraded village
        /// stays visible) until their turn in the queue.
        /// </summary>
        public void Prepare(IReadOnlyList<GameEvent> events)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (board == null) return;
            foreach (var gameEvent in events)
            {
                var stage = Stage.For(gameEvent);
                if (stage == null) continue;
                if (stage.Kind == StageKind.Bandit && board.BanditPiece != null && waiting.All(entry => entry.Kind != StageKind.Bandit))
                    banditStart = board.BanditPiece.transform.position;
                waiting.Add(stage);
            }
        }

        /// <summary>Drops every staged action, for example when a match ends.</summary>
        public void Clear()
        {
            waiting.Clear();
            current = null;
            props?.Dispose();
            props = null;
            if (rig != null) rig.EndShot(0.01f);
        }

        /// <summary>Sequence length for an event; 0 when the event has no sequence.</summary>
        public float DurationOf(GameEvent gameEvent)
        {
            var stage = Stage.For(gameEvent);
            return stage == null ? 0f : LeadFor(stage.Player) + stage.EndTime;
        }

        /// <summary>Poses the current sequence at the queue's progress; called every frame and by tests.</summary>
        public void Sample()
        {
            if (current == null || queue == null || !ReferenceEquals(queue.CurrentEvent, current.Event)) return;
            SampleAt(queue.CurrentEventElapsedSeconds - lead);
        }

        private void LateUpdate() => Sample();

        private void OnDestroy()
        {
            Unbind();
            props?.Dispose();
        }

        private void Unbind()
        {
            if (queue != null)
            {
                queue.AnimationStarted -= OnAnimationStarted;
                queue.AnimationCompleted -= OnAnimationCompleted;
                queue.SequenceDuration = null;
            }
            if (board != null) board.PiecesRendered -= Restage;
            queue = null;
            board = null;
        }

        private void OnAnimationStarted(GameEvent gameEvent)
        {
            var index = waiting.FindIndex(stage => ReferenceEquals(stage.Event, gameEvent));
            if (index < 0) return;
            current = waiting[index];
            waiting.RemoveRange(0, index + 1);
            if (current.Piece == null) Attach(current);
            if (current.Piece == null)
            {
                current = null;
                return;
            }
            current.Piece.SetActive(true);
            var spot = current.BasePosition;
            props = new SequenceProps(transform, board!.Theme != null ? board.Theme.ModelMaterial : null, spot,
                current.BaseRotation, board.PlayerColor(current.Player), current);
            previousTime = float.NegativeInfinity;
            // Fixed for the whole sequence, so changing the option halfway never makes it jump.
            filming = Films(current.Player);
            lead = LeadFor(current.Player);
            if (filming)
            {
                rig!.PlayShot(spot + Vector3.up * 0.12f, current.ShotDistance, 40f, current.ShotYaw, CameraLead / queue!.PlaybackSpeed);
                CuePlayed?.Invoke(ActionCue.CameraMove);
            }
            SampleAt(-lead);
        }

        private void OnAnimationCompleted(GameEvent gameEvent)
        {
            if (current == null || !ReferenceEquals(current.Event, gameEvent)) return;
            Finish(current);
            current = null;
            props?.Dispose();
            props = null;
            if (rig != null) rig.EndShot(ReturnSeconds / queue!.PlaybackSpeed);
        }

        /// <summary>A render replaced every instance: hide what is still to come and pose what is playing.</summary>
        private void Restage()
        {
            foreach (var stage in waiting) Attach(stage);
            // Two moves of the same bandit share one piece; it shows where the first one starts.
            var bandit = waiting.FirstOrDefault(stage => stage.Kind == StageKind.Bandit);
            if (bandit?.Piece != null)
            {
                bandit.Piece.SetActive(true);
                bandit.Piece.transform.position = banditStart;
            }
            if (current == null) return;
            Attach(current);
            if (current.Piece != null) current.Piece.SetActive(true);
            Sample();
        }

        private void Attach(Stage stage)
        {
            if (board == null) return;
            stage.StandIn = null;
            stage.Piece = stage.Kind switch
            {
                StageKind.Road => stage.Edge.HasValue ? board.RoadAt(stage.Edge.Value) : null,
                StageKind.Bandit => board.BanditPiece,
                _ => stage.Vertex.HasValue ? board.BuildingAt(stage.Vertex.Value) : null
            };
            if (stage.Piece == null) return;
            if (stage.Kind != StageKind.Bandit || !stage.HasBase)
            {
                stage.HasBase = true;
                stage.BasePosition = stage.Kind == StageKind.Bandit ? board.BanditSpot(((BanditMovedEvent)stage.Event).Target) : stage.Piece.transform.position;
                stage.BaseRotation = stage.Piece.transform.rotation;
                stage.BaseScale = stage.Piece.transform.localScale;
            }
            stage.Piece.SetActive(false);
            if (stage.Kind == StageKind.Town) stage.StandIn = board.CreateVillageStandIn(stage.Vertex!.Value, stage.Player);
        }

        private void Finish(Stage stage)
        {
            if (stage.StandIn != null) stage.StandIn.SetActive(false);
            if (stage.Piece == null) return;
            stage.Piece.SetActive(true);
            stage.Piece.transform.SetPositionAndRotation(stage.BasePosition, stage.BaseRotation);
            stage.Piece.transform.localScale = stage.BaseScale;
            banditStart = stage.Kind == StageKind.Bandit ? stage.BasePosition : banditStart;
        }

        private void SampleAt(float time)
        {
            var stage = current!;
            if (stage.Piece == null) return;
            var piece = stage.Piece.transform;
            switch (stage.Kind)
            {
                case StageKind.Bandit: PoseBandit(stage, piece, time); break;
                case StageKind.Road: PoseRoad(stage, piece, time); break;
                default: PoseBuilding(stage, piece, time); break;
            }
            props?.Sample(time);
            for (var index = 0; index < stage.Strikes.Length; index++) Cue(stage.Strikes[index], time, stage.StrikeCue);
            Cue(stage.DoneTime, time, stage.DoneCue);
            previousTime = time;
        }

        private void Cue(float at, float time, ActionCue cue)
        {
            if (previousTime < at && time >= at) CuePlayed?.Invoke(cue);
        }

        private static void PoseBuilding(Stage stage, Transform piece, float time)
        {
            var upgrading = stage.Kind == StageKind.Town && time < stage.Strikes[0];
            piece.gameObject.SetActive(!upgrading);
            if (stage.StandIn != null) stage.StandIn.SetActive(upgrading);
            var height = stage.Kind == StageKind.Town ? 0.35f : 0f;
            var squash = 0f;
            for (var index = 0; index < stage.Strikes.Length; index++)
            {
                var since = time - stage.Strikes[index];
                if (since < 0f) break;
                var from = height;
                var to = Mathf.Lerp(stage.Kind == StageKind.Town ? 0.35f : 0f, 1f, (index + 1f) / stage.Strikes.Length);
                height = Mathf.LerpUnclamped(from, to, OutBack(Mathf.Clamp01(since / 0.24f)));
                squash = Mathf.Max(0f, 1f - since / 0.2f) * 0.14f;
            }
            var cheer = Pulse(time - stage.DoneTime, 0.4f) * 0.2f;
            piece.localScale = Vector3.Scale(stage.BaseScale,
                new Vector3(1f + squash + cheer * 0.5f, Mathf.Max(0.001f, height * (1f - squash * 0.5f) + cheer), 1f + squash + cheer * 0.5f));
            piece.rotation = stage.BaseRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(time * 55f) * squash * 18f);
        }

        private static void PoseRoad(Stage stage, Transform piece, float time)
        {
            var length = 0f;
            for (var index = 0; index < stage.Strikes.Length; index++)
                length += OutBack(Mathf.Clamp01((time - stage.Strikes[index]) / 0.16f)) / stage.Strikes.Length;
            var cheer = Pulse(time - stage.DoneTime, 0.35f) * 0.3f;
            // The road model runs along its local X axis.
            piece.localScale = Vector3.Scale(stage.BaseScale, new Vector3(Mathf.Max(0.001f, length), 1f + cheer, 1f + cheer * 0.4f));
        }

        private void PoseBandit(Stage stage, Transform piece, float time)
        {
            var hops = stage.Strikes.Length;
            var travelled = 0f;
            var lift = 0f;
            var squash = 0f;
            for (var index = 0; index < hops; index++)
            {
                var start = index == 0 ? stage.Strikes[0] - 0.34f : stage.Strikes[index - 1];
                var progress = Mathf.Clamp01((time - start) / (stage.Strikes[index] - start));
                travelled += progress / hops;
                if (progress > 0f && progress < 1f) lift = Mathf.Sin(progress * Mathf.PI) * 0.55f;
                var landed = time - stage.Strikes[index];
                if (landed >= 0f) squash = Mathf.Max(0f, 1f - landed / 0.16f) * 0.22f;
            }
            piece.position = Vector3.Lerp(banditStart, stage.BasePosition, travelled) + Vector3.up * lift;
            piece.localScale = Vector3.Scale(stage.BaseScale, new Vector3(1f + squash, 1f - squash, 1f + squash));
            piece.rotation = stage.BaseRotation * Quaternion.Euler(0f, travelled * 360f, 0f);
        }

        private static float Pulse(float time, float length) => time <= 0f || time >= length ? 0f : Mathf.Sin(time / length * Mathf.PI);

        private static float OutBack(float time)
        {
            const float overshoot = 1.7f;
            var shifted = time - 1f;
            return 1f + (overshoot + 1f) * shifted * shifted * shifted + overshoot * shifted * shifted;
        }

        internal enum StageKind { Village, Town, Road, Bandit }

        /// <summary>One staged event: what to move and when things happen, in seconds after the camera arrives.</summary>
        internal sealed class Stage
        {
            private Stage(GameEvent gameEvent, PlayerId player, StageKind kind, float[] strikes, float doneTime, float endTime,
                float shotDistance, float shotYaw, ActionCue strikeCue, ActionCue doneCue)
            {
                Event = gameEvent;
                Player = player;
                Kind = kind;
                Strikes = strikes;
                DoneTime = doneTime;
                EndTime = endTime;
                ShotDistance = shotDistance;
                ShotYaw = shotYaw;
                StrikeCue = strikeCue;
                DoneCue = doneCue;
            }

            public GameEvent Event { get; }
            public PlayerId Player { get; }
            public StageKind Kind { get; }
            public float[] Strikes { get; }
            public float DoneTime { get; }
            public float EndTime { get; }
            public float ShotDistance { get; }
            public float ShotYaw { get; }
            public ActionCue StrikeCue { get; }
            public ActionCue DoneCue { get; }
            public Camitan.Game.Board.BoardVertexId? Vertex { get; private set; }
            public Camitan.Game.Board.BoardEdgeId? Edge { get; private set; }
            public GameObject? Piece { get; set; }
            public GameObject? StandIn { get; set; }
            public bool HasBase { get; set; }
            public Vector3 BasePosition { get; set; }
            public Quaternion BaseRotation { get; set; }
            public Vector3 BaseScale { get; set; }

            public static Stage? For(GameEvent gameEvent)
            {
                switch (gameEvent)
                {
                    case SetupSettlementPlacedEvent e: return Village(e, e.PlayerId, e.Vertex);
                    case SettlementBuiltEvent e: return Village(e, e.PlayerId, e.Vertex);
                    case CityBuiltEvent e:
                        return new Stage(e, e.PlayerId, StageKind.Town, new[] { 0.2f, 0.55f, 0.9f, 1.25f, 1.6f }, 2f, 3.1f, 2.7f, 24f,
                            ActionCue.Strike, ActionCue.TownDone) { Vertex = e.Vertex };
                    case SetupRoadPlacedEvent e: return Road(e, e.PlayerId, e.Edge);
                    case RoadBuiltEvent e: return Road(e, e.PlayerId, e.Edge);
                    case BanditMovedEvent e:
                        return new Stage(e, e.PlayerId, StageKind.Bandit, new[] { 0.34f, 0.72f, 1.1f }, 1.12f, 1.8f, 3.6f, 12f,
                            ActionCue.Plank, ActionCue.BanditLanded);
                    default: return null;
                }
            }

            private static Stage Village(GameEvent gameEvent, PlayerId player, Camitan.Game.Board.BoardVertexId vertex) =>
                new Stage(gameEvent, player, StageKind.Village, new[] { 0.2f, 0.55f, 0.9f, 1.25f }, 1.6f, 2.6f, 2.35f, 18f,
                    ActionCue.Strike, ActionCue.VillageDone) { Vertex = vertex };

            private static Stage Road(GameEvent gameEvent, PlayerId player, Camitan.Game.Board.BoardEdgeId edge) =>
                new Stage(gameEvent, player, StageKind.Road, new[] { 0.05f, 0.22f, 0.39f, 0.56f, 0.73f }, 0.95f, 1.6f, 2.35f, -14f,
                    ActionCue.Plank, ActionCue.RoadDone) { Edge = edge };
        }
    }
}
