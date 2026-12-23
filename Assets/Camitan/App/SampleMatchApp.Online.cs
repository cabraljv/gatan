#nullable enable
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;
using Camitan.Online;
using Camitan.Presentation.UI;
using UnityEngine;

namespace Camitan.App
{
    /// <summary>Online matches: the server decides and keeps time; this side presents one update after another.</summary>
    public sealed partial class SampleMatchApp
    {
        /// <summary>With more unseen updates than this (a tab in the background), the older ones are not animated.</summary>
        private const int MostAnimatedUpdates = 3;

        [SerializeField, Tooltip("Game server used outside a browser. A web build uses the server it was loaded from.")]
        private string onlineServer = "ws://localhost:8080/ws";

        private OnlinePlay? online;
        private float onlineSecondsLeft;

        /// <summary>Prepares online play; true when the player is on the way back to a running match.</summary>
        private bool StartOnline()
        {
            online = new OnlinePlay(OnlinePlay.ServerAddress(Application.absoluteURL, onlineServer), menus!);
            online.MatchStarted += BeginOnlineMatch;
            online.MatchEnded += () =>
            {
                if (session is RemoteGameSession) ShowMainMenu();
            };
            return online.TryReturnToMatch();
        }

        private void BeginOnlineMatch(RemoteGameSession match)
        {
            PresentMatch(match, match.LocalPlayer, match.Seats.Select(seat => new SeatInfo(seat.Player, seat.Player == match.LocalPlayer, null, seat.Nickname)).ToArray());
            currentOptions = null;
            hud!.SetOnline(true);
            onlineSecondsLeft = match.RemainingSeconds;
            foreach (var seat in match.Seats)
                if (!seat.IsConnected) hud.SetSeatAway(seat.Player, true);
            match.SeatsChanged += before => ShowSeatChanges(before, match.Seats);
            match.CommandRejected += () =>
            {
                hud.ShowActionRejected();
                hud.Refresh();
            };
            match.Resynchronized += () =>
            {
                animationQueue!.SkipAll();
                ShowOnlineState(match);
                ShowSeatChanges(match.Seats, match.Seats);
            };
        }

        /// <summary>Counterpart of the local pacing: shows the next update once the previous one has been watched.</summary>
        private bool AdvanceOnlineMatch(RemoteGameSession match, float deltaSeconds)
        {
            animationQueue!.IsSuspended = false;
            hud!.SetConnectionLost(online != null && online.IsReconnecting);
            if (match.PendingUpdates > MostAnimatedUpdates)
            {
                animationQueue.SkipAll();
                // Going idle below also clears produced cards that will never fly to the hand.
                hud.SetPresentationBusy(true);
                while (match.PendingUpdates > 1 && match.TryAdvance(out var missed)) hud.AppendEvents(missed);
                ShowOnlineState(match);
            }

            var busy = animationQueue.IsAnimating || animationQueue.PendingCount > 0;
            hud.SetPresentationBusy(busy);
            if (!busy && match.TryAdvance(out var events))
            {
                Present(events);
                hud.AppendEvents(events);
                ShowOnlineState(match);
            }
            // The server's clock stands still while an action is shown.
            else if (!busy && !match.GetPlayerView(match.LocalPlayer).Winner.HasValue)
                onlineSecondsLeft = Mathf.Max(0f, onlineSecondsLeft - deltaSeconds);
            var share = match.TotalSeconds > 0f ? onlineSecondsLeft / match.TotalSeconds : 0f;
            hud.SetTurnTiming(CatTimerElement.FullSeconds * (1f - share), 0f);
            return animationQueue.IsAnimating || animationQueue.PendingCount > 0;
        }

        private void ShowOnlineState(RemoteGameSession match)
        {
            var view = match.GetPlayerView(match.LocalPlayer);
            onlineSecondsLeft = match.RemainingSeconds;
            boardView!.Render(view);
            hud!.Refresh();
            if (view.Winner.HasValue) online?.MatchFinished();
        }

        private void ShowSeatChanges(IReadOnlyList<OnlineSeat> before, IReadOnlyList<OnlineSeat> now)
        {
            foreach (var seat in now)
            {
                if (seat.IsBot && !before.First(earlier => earlier.Player == seat.Player).IsBot) hud!.AnnounceSeatLeft(seat.Player);
                else hud!.SetSeatAway(seat.Player, !seat.IsConnected);
            }
        }

        private void FindAnotherMatch()
        {
            ShowMainMenu();
            online!.FindAnotherMatch();
        }
    }
}
