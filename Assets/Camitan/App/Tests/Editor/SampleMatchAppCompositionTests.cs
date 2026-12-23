#nullable enable
using System.Collections;
using System.Linq;
using Camitan.App;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Camitan.App.Tests
{
    public sealed class SampleMatchAppCompositionTests
    {
        // SessionState outlives a domain reload when entering Play Mode; test fields may not.
        private const string BackupPrefix = "Camitan.App.Tests.Backup.";
        private const string RunInBackgroundBackup = BackupPrefix + "RunInBackground";
        private static readonly string[] MatchKeys = { SampleMatchApp.SaveKey, SampleMatchApp.RivalsKey };

        [SetUp]
        public void BackUpLocalMatch()
        {
            foreach (var key in MatchKeys)
            {
                SessionState.SetBool(BackupPrefix + key + ".Exists", PlayerPrefs.HasKey(key));
                SessionState.SetString(BackupPrefix + key, PlayerPrefs.GetString(key));
            }
            SessionState.SetBool(RunInBackgroundBackup, Application.runInBackground);
        }

        [SetUp]
        public void SelectTestLocale()
        {
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale =
                AssetDatabase.LoadAssetAtPath<UnityEngine.Localization.Locale>("Assets/Camitan/Localization/en.asset");
        }

        [Test]
        public void BotActionsThinkBrieflyRespectPauseAndWaitForAnimations()
        {
            var root = new GameObject("Pacing Test");
            var boardRoot = new GameObject("Pacing Board");
            try
            {
                var app = root.AddComponent<SampleMatchApp>();
                var document = root.AddComponent<UIDocument>();
                document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
                var hud = root.AddComponent<GameHudController>();
                var queue = root.AddComponent<BoardEventAnimationQueue>();
                var menus = root.AddComponent<MenuController>();
                var players = Enumerable.Range(0, 4).Select(value => new PlayerId(value)).ToArray();
                var session = new LocalGameSession(new MatchSetup(17UL, RulesConfig.Default,
                    BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, players));
                // Finish the first human setup placement, leaving the next bot waiting.
                Assert.That(session.SubmitCommand(session.GetLegalCommands(players[0]).First()).IsSuccess, Is.True);
                Assert.That(session.SubmitCommand(session.GetLegalCommands(players[0]).First()).IsSuccess, Is.True);
                hud.Initialize(session, players[0], document);
                var scheduler = new BotTurnScheduler(session, players.Skip(1).Select(player =>
                    new BotSeat(player, new Camitan.Bots.HeuristicBotStrategy(), 31UL)));
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                void Set(string field, object value) => typeof(SampleMatchApp).GetField(field, flags)!.SetValue(app, value);
                void Tick(float seconds) => typeof(SampleMatchApp).GetMethod("AdvanceMatchTime", flags)!.Invoke(app, new object[] { seconds });
                Set("session", session); Set("botScheduler", scheduler); Set("hud", hud);
                Set("menus", menus); Set("animationQueue", queue); Set("boardView", boardRoot.AddComponent<BoardView>());
                var before = session.GetPlayerView(players[0]);
                var settlements = before.Players.Sum(player => player.Settlements.Count);
                Tick(0.1f);
                Assert.That(session.GetPlayerView(players[0]).Players.Sum(player => player.Settlements.Count), Is.EqualTo(settlements));
                hud.ShowPauseMenu(true);
                Tick(50f);
                Assert.That(session.GetPlayerView(players[0]).Players.Sum(player => player.Settlements.Count), Is.EqualTo(settlements));
                hud.ShowPauseMenu(false);
                Tick(4f);
                var after = session.GetPlayerView(players[0]);
                Assert.That(after.Players.Sum(player => player.Settlements.Count), Is.EqualTo(settlements + 1));
                Assert.That(after.CurrentPlayerId, Is.EqualTo(before.CurrentPlayerId), "Only one command runs, leaving the bot's road pending.");
                var roads = after.Players.Sum(player => player.Roads.Count);
                Tick(5f);
                Assert.That(session.GetPlayerView(players[0]).Players.Sum(player => player.Roads.Count), Is.EqualTo(roads), "Queued animation blocks the next command.");
                queue.SkipAll();
                Tick(0.1f);
                Assert.That(session.GetPlayerView(players[0]).Players.Sum(player => player.Roads.Count), Is.EqualTo(roads));
                Tick(4f);
                Assert.That(session.GetPlayerView(players[0]).Players.Sum(player => player.Roads.Count), Is.EqualTo(roads + 1));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(boardRoot); }
        }

        [Test]
        public void TurnDeadlineResolvesMandatorySetupAndProgressCountsDown()
        {
            var root = new GameObject("Deadline Test");
            var boardRoot = new GameObject("Deadline Board");
            try
            {
                var app = root.AddComponent<SampleMatchApp>();
                var document = root.AddComponent<UIDocument>();
                document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
                var hud = root.AddComponent<GameHudController>();
                var queue = root.AddComponent<BoardEventAnimationQueue>();
                var menus = root.AddComponent<MenuController>();
                var players = Enumerable.Range(0, 4).Select(value => new PlayerId(value)).ToArray();
                var session = new LocalGameSession(new MatchSetup(17UL, RulesConfig.Default,
                    BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, players));
                hud.Initialize(session, players[0], document);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                void Set(string field, object value) => typeof(SampleMatchApp).GetField(field, flags)!.SetValue(app, value);
                void Tick(float seconds) => typeof(SampleMatchApp).GetMethod("AdvanceMatchTime", flags)!.Invoke(app, new object[] { seconds });
                Set("session", session); Set("hud", hud); Set("menus", menus);
                Set("animationQueue", queue); Set("boardView", boardRoot.AddComponent<BoardView>());
                Tick(59f);
                Assert.That(session.GetPlayerView(players[0]).Players[0].Settlements.Count, Is.Zero);
                var clock = document.rootVisualElement.Q<CatTimerElement>("turnClock");
                Assert.That(clock.Value, Is.EqualTo(1f));
                Tick(1f);
                Assert.That(session.GetPlayerView(players[0]).Players[0].Settlements.Count, Is.EqualTo(1));
                Assert.That(clock.Value, Is.Zero);
                queue.SkipAll();
                Tick(0.1f);
                Assert.That(session.GetPlayerView(players[0]).Players[0].Roads.Count, Is.EqualTo(1));
                queue.SkipAll();
                Tick(0.1f);
                Assert.That(clock.Value, Is.GreaterThan(59f), "The next seat gets a fresh budget.");
                while (session.GetPlayerView(players[0]).Phase == GamePhase.Setup)
                {
                    var current = session.GetPlayerView(players[0]).CurrentPlayerId;
                    Assert.That(session.SubmitCommand(session.GetLegalCommands(current).First()).IsSuccess, Is.True);
                }
                Tick(0.1f);
                Tick(60f);
                for (var step = 0; step < 10 && session.GetPlayerView(players[0]).CurrentPlayerId == players[0]; step++)
                {
                    queue.SkipAll();
                    Tick(0.1f);
                }
                Assert.That(session.GetPlayerView(players[0]).CurrentPlayerId, Is.EqualTo(players[1]),
                    "An expired regular turn rolls/resolves required choices and ends without optional purchases.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(boardRoot); }
        }

        [Test]
        public void NewMatchesStartWithTheHumanSeat()
        {
            for (var seed = 1UL; seed <= 12UL; seed++)
                Assert.That(SampleMatchApp.CreateSession(new MatchOptions { Seed = seed }).GetPlayerView(new PlayerId(0)).CurrentPlayerId,
                    Is.EqualTo(new PlayerId(0)), "The new game screen promises the first turn (seed " + seed + ").");
        }

        [Test]
        public void ContinuedMatchesKeepTheirBoardAndTargetForARematch()
        {
            var created = SampleMatchApp.CreateSession(new MatchOptions
            {
                Seed = 3UL, Board = BoardKind.BalancedRandom, VictoryPointTarget = 8
            });
            var loaded = LocalGameSession.LoadFromJson(created.SaveToJson().Value).Value;

            var options = SampleMatchApp.OptionsOf(loaded, new[] { RivalStyle.Warlord, RivalStyle.Builder, RivalStyle.Merchant });

            Assert.That(options.Board, Is.EqualTo(BoardKind.BalancedRandom));
            Assert.That(options.VictoryPointTarget, Is.EqualTo(8));
            Assert.That(options.Rivals, Is.EqualTo(new[] { RivalStyle.Warlord, RivalStyle.Builder, RivalStyle.Merchant }));
        }

        [Test]
        public void RollResultsStayHiddenUntilTheDiceComeToRest()
        {
            var root = new GameObject("Roll Test");
            try
            {
                var hud = CreateHud(root);
                var session = SampleMatchApp.CreateSession(new MatchOptions { Seed = 5UL });
                var human = new PlayerId(0);
                FinishSetup(session);
                var document = root.GetComponent<UIDocument>();
                hud.Initialize(session, human, document);
                var log = document.rootVisualElement.Q<ScrollView>("logList");
                var before = log.contentContainer.childCount;
                var events = session.SubmitCommand(new RollDiceCommand(human)).Value;

                hud.HoldRollResults();
                hud.AppendEvents(events);
                hud.Refresh();
                Assert.That(log.contentContainer.childCount, Is.EqualTo(before), "The log must not announce a roll that is still tumbling.");
                Assert.That(hud.CurrentModel!.Phase, Is.EqualTo(GamePhase.AwaitingRoll), "Hands and decisions wait for the dice.");
                Assert.That(document.rootVisualElement.Q<Button>("rollButton").enabledSelf, Is.False);

                hud.CompletePresentedEvent(events.OfType<DiceRolledEvent>().Single());
                Assert.That(log.contentContainer.childCount, Is.GreaterThan(before));
                var newest = log.contentContainer[0];
                hud.Refresh();
                Assert.That(log.contentContainer[0], Is.SameAs(newest), "A refresh without news leaves the list and its scroll position alone.");
                hud.AppendEvents(new GameEvent[] { new TurnEndedEvent(human, new PlayerId(1)) });
                Assert.That(log.contentContainer[1].Q<Label>().text, Is.EqualTo(newest.Q<Label>().text), "The newest line comes first.");
                Assert.That(hud.CurrentModel!.Phase, Is.Not.EqualTo(GamePhase.AwaitingRoll));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void HudShowsTheConfiguredAnimationSpeed()
        {
            var root = new GameObject("Speed Test");
            try
            {
                var hud = CreateHud(root);
                var raised = 0;
                hud.AnimationSpeedRequested += _ => raised++;
                hud.SetAnimationSpeed(2);
                hud.Initialize(SampleMatchApp.CreateSession(new MatchOptions { Seed = 5UL }), new PlayerId(0), root.GetComponent<UIDocument>());
                var tree = root.GetComponent<UIDocument>().rootVisualElement;
                Assert.That(tree.Q<Button>("animationSpeedTwoButton").ClassListContains("hud-control--selected"), Is.True);
                Assert.That(tree.Q<Button>("animationSpeedOneButton").ClassListContains("hud-control--selected"), Is.False);
                Assert.That(raised, Is.Zero, "Showing the configured speed is not a player request.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void OffersTheHumanCannotAcceptAreDeclinedWithoutInterrupting()
        {
            var root = new GameObject("Offer Test");
            var boardRoot = new GameObject("Offer Board");
            try
            {
                var app = root.AddComponent<SampleMatchApp>();
                var hud = CreateHud(root);
                var human = new PlayerId(0);
                var session = SampleMatchApp.CreateSession(new MatchOptions { Seed = 5UL });
                FinishSetup(session);
                var offer = PlayUntilUnpayableOffer(session, human);
                hud.Initialize(session, human, root.GetComponent<UIDocument>());
                Assert.That(hud.ActiveModal, Is.EqualTo(HudModalKind.None), "There is nothing to decide about " + offer + ".");

                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                void Set(string field, object value) => typeof(SampleMatchApp).GetField(field, flags)!.SetValue(app, value);
                Set("session", session); Set("hud", hud); Set("menus", root.AddComponent<MenuController>());
                Set("botScheduler", new BotTurnScheduler(session, new[] { new BotSeat(new PlayerId(1), new Camitan.Bots.HeuristicBotStrategy(), 1UL) }));
                Set("animationQueue", root.AddComponent<BoardEventAnimationQueue>()); Set("boardView", boardRoot.AddComponent<BoardView>());
                typeof(SampleMatchApp).GetMethod("AdvanceMatchTime", flags)!.Invoke(app, new object[] { 0.1f });

                Assert.That(session.GetPlayerView(human).Phase, Is.EqualTo(GamePhase.Main));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(boardRoot); }
        }

        [Test]
        public void GeneratedScenePreservesCameraAntiAliasing()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("Camitan/App/Generate Playable Sample Scene"), Is.True);
            var boardCamera = Object.FindAnyObjectByType<Camera>()!;
            Assert.That(boardCamera.allowMSAA, Is.True);
            var cameraData = new SerializedObject(boardCamera.GetComponent("UniversalAdditionalCameraData"));
            Assert.That(cameraData.FindProperty("m_Antialiasing").intValue, Is.EqualTo(2), "The generated camera uses SMAA.");
            Assert.That(cameraData.FindProperty("m_AntialiasingQuality").intValue, Is.EqualTo(2), "SMAA uses high quality.");
            Assert.That(cameraData.FindProperty("m_RenderPostProcessing").boolValue, Is.True);
            Assert.That(cameraData.FindProperty("m_Dithering").boolValue, Is.True);
        }

        [UnityTest]
        public IEnumerator GeneratedSceneStartsBoardAndHudAndProjectsInfrastructureAndWinner()
        {
            var panelSettingsAsset = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Camitan/App/CamitanPanelSettings.asset");
            Assert.That(panelSettingsAsset, Is.Not.Null,
                "The generated scene's panel settings asset must be available to the editor.");
            Assert.That(EditorApplication.ExecuteMenuItem("Camitan/App/Generate Playable Sample Scene"), Is.True);
            var generatedScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            Assert.That(generatedScene.IsValid(), Is.True);
            Assert.That(generatedScene.isLoaded, Is.True);
            Assert.That(Object.FindAnyObjectByType<SampleMatchApp>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<BoardView>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<BoardLegalTargetHighlighter>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<BoardEventAnimationQueue>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<GameHudController>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<Camera>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<GameHudController>()!.GetComponent<UIDocument>(), Is.Not.Null,
                "The HUD controller must share its GameObject with the UIDocument expected by SampleMatchApp.");
            Assert.That(Object.FindAnyObjectByType<UIDocument>()!.panelSettings, Is.Not.Null,
                "The generated scene must serialize panel settings so the HUD can render in a player build.");

            Assert.That(Object.FindAnyObjectByType<MenuController>(), Is.Not.Null);
            Assert.That(Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None), Has.Length.EqualTo(2),
                "The HUD and the menus each own a UI document.");

            yield return new EnterPlayMode();
            // Without this an unfocused editor pauses the player loop and the HUD never gets a layout pass.
            Application.runInBackground = true;
            yield return null;

            var app = Object.FindAnyObjectByType<SampleMatchApp>();
            var menus = Object.FindAnyObjectByType<MenuController>();
            Assert.That(menus!.IsVisible, Is.True, "The app opens on the main menu.");
            Assert.That(app!.InMatch, Is.False);
            app.StartNewMatch(new MatchOptions { Seed = 20261015UL });
            yield return null;
            yield return null;
            yield return null;
            Assert.That(menus.IsVisible, Is.False, "Starting a match hides the menus.");
            var board = Object.FindAnyObjectByType<BoardView>();
            var hud = Object.FindAnyObjectByType<GameHudController>();
            var document = Object.FindAnyObjectByType<GameHudController>()!.GetComponent<UIDocument>();
            Assert.That(app, Is.Not.Null);
            Assert.That(app!.Session, Is.Not.Null);
            Assert.That(board, Is.Not.Null);
            Assert.That(hud, Is.Not.Null);
            Assert.That(document, Is.Not.Null);
            Assert.That(document!.panelSettings, Is.Not.Null);
            Assert.That(document.rootVisualElement.panel, Is.Not.Null,
                "The HUD visual tree must be attached to a runtime panel after startup.");
            Assert.That(document.rootVisualElement.resolvedStyle.width, Is.GreaterThan(0f));
            Assert.That(document.rootVisualElement.resolvedStyle.height, Is.GreaterThan(0f));
            Assert.That(hud!.CurrentModel, Is.Not.Null);
            Assert.That(hud.CurrentModel!.LegalCommands, Is.Not.Empty);
            Assert.That(document!.rootVisualElement.Q<Button>("rollButton"), Is.Not.Null);
            Assert.That(document.rootVisualElement.Q<VisualElement>("playersPanel")!.childCount, Is.EqualTo(4),
                "The HUD shows one card per seat.");
            Assert.That(hud.HighlightedCommands, Is.Not.Empty, "The running HUD must offer an actionable setup choice.");

            var initialView = app.Session!.GetPlayerView(new PlayerId(0));
            Assert.That(initialView.Phase, Is.EqualTo(GamePhase.Setup));
            Assert.That(hud.CurrentModel!.LegalSettlementTargets, Is.Not.Empty,
                "The initial human turn is waiting for a legal setup settlement selection.");
            Assert.That(Object.FindAnyObjectByType<BoardLegalTargetHighlighter>()!.LegalVertexCount,
                Is.EqualTo(hud.CurrentModel.LegalSettlementTargets.Count));
            Assert.That(board!.Theme, Is.Not.Null, "The sample scene renders the generated Diorama theme.");
            var dice = board.GetComponent<DiceThrowView>();
            Assert.That(dice, Is.Not.Null, "Dice rolls play in a tray beside the board.");
            Assert.That(dice!.Theme, Is.SameAs(board.Theme));
            Assert.That(board.transform.Find("Dice Tray"), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<BoardEventAnimationQueue>()!.DiceEventDurationSeconds, Is.GreaterThan(2f),
                "The dice event lasts as long as the baked throw.");
            Assert.That(board.transform.Cast<Transform>().Count(child => child.name.StartsWith("Tile ")),
                Is.EqualTo(initialView.Board.Hexes.Count));
            Assert.That(board.transform.Cast<Transform>().Count(child => child.name == "Sea"), Is.EqualTo(1));
            var projectedSettlementCount = initialView.Players.Sum(player => player.Settlements.Count);
            var projectedCityCount = initialView.Players.Sum(player => player.Cities.Count);
            var projectedRoadCount = initialView.Players.Sum(player => player.Roads.Count);
            Assert.That(projectedSettlementCount, Is.Zero,
                "No settlement is shown until the player selects one of the highlighted setup targets.");
            Assert.That(projectedRoadCount, Is.Zero,
                "No road is shown until the player selects an edge after placing a settlement.");
            Assert.That(board.GetComponentsInChildren<Transform>().Count(child => child.name == "Settlement"),
                Is.EqualTo(projectedSettlementCount));
            Assert.That(board.GetComponentsInChildren<Transform>().Count(child => child.name == "City"),
                Is.EqualTo(projectedCityCount));
            Assert.That(board.GetComponentsInChildren<Transform>().Count(child => child.name == "Road"),
                Is.EqualTo(projectedRoadCount));
            Assert.That(board.GetComponentsInChildren<Transform>().Count(child => child.name == "Bandit"), Is.EqualTo(1));

            var terminalSession = CreateWonSession();
            var winnerView = terminalSession.GetPlayerView(new PlayerId(0));
            board.Render(winnerView);
            hud.Initialize(terminalSession, new PlayerId(0), document);
            hud.Refresh();
            Assert.That(hud.CurrentModel!.IsGameOver, Is.True);
            Assert.That(hud.CurrentModel.Winner, Is.EqualTo(new PlayerId(0)));
            Assert.That(hud.CurrentModel.VictoryPoints, Is.EqualTo(2));
            Assert.That(hud.ActiveModal, Is.EqualTo(HudModalKind.GameOver), "A finished match shows the game-over screen.");
            Assert.That(document.rootVisualElement.Q<VisualElement>("modalLayer")!.ClassListContains("cm-hidden"), Is.False);
            yield return null;
            Assert.That(board.GetComponentsInChildren<Transform>().Count(child => child.name == "Bandit"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RunningMatchKeepsClicksPopupsAndLogOnTheirOwnLayers()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("Camitan/App/Generate Playable Sample Scene"), Is.True);
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            yield return null;
            var app = Object.FindAnyObjectByType<SampleMatchApp>()!;
            app.StartNewMatch(new MatchOptions { Seed = 20261015UL });
            var hud = Object.FindAnyObjectByType<GameHudController>()!;
            var root = hud.GetComponent<UIDocument>().rootVisualElement;
            hud.AppendEvents(Enumerable.Range(0, 30)
                .Select(index => (GameEvent)new TurnEndedEvent(new PlayerId(index % 4), new PlayerId((index + 1) % 4))).ToArray());
            var logButton = root.Q<Button>("logToggle");
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = logButton;
                logButton.SendEvent(submit);
            }
            // The dice panel squeezes the log to its smallest size.
            var roll = new DiceRolledEvent(new PlayerId(1), new[] { 3, 4 });
            hud.PresentEvent(roll);
            hud.CompletePresentedEvent(roll);
            var hex = app.Session!.GetPlayerView(new PlayerId(0)).Board.Hexes[0].Position;
            hud.PresentEvent(new ResourceProducedEvent(new PlayerId(1), ResourceType.Wood, 1, new[] { new TileResourceGrant(hex, 1) }));
            // Player frames, not editor ticks: layout and the log's delayed scroll both need them.
            for (var target = Time.frameCount + 20; Time.frameCount < target;) yield return null;

            var isOverUi = typeof(SampleMatchApp).GetMethod("IsOverUi",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            bool OverUi(Vector2 screen) => (bool)isOverUi.Invoke(app, new object[] { screen });
            var button = root.Q<Button>("buildRoadButton").worldBound.center * (Screen.width / root.worldBound.width);
            var popup = root.Q<Label>(className: "hud-tile-gain");
            var modalLayer = root.Q<VisualElement>("modalLayer");
            // Picking honours clipping, so a row drawn over the title would be picked instead of the toggle.
            var toggle = root.Q<Button>("logToggle");
            var overTitle = root.panel.Pick(toggle.worldBound.center);
            var problems = new System.Collections.Generic.List<string>();
            void Check(bool condition, string problem) { if (!condition) problems.Add(problem); }
            // Input System positions start at the bottom-left corner, panel positions at the top-left one.
            Check(OverUi(new Vector2(button.x, Screen.height - button.y)), "HUD buttons must shield the board behind them.");
            Check(!OverUi(new Vector2(button.x, button.y)), "The open sea above the board is not UI.");
            Check(popup != null && popup.parent == modalLayer.parent && popup.parent.IndexOf(popup) < popup.parent.IndexOf(modalLayer),
                "Gain labels must stay below modals.");
            Check(overTitle == toggle, $"Log rows must not cover the log title (found {overTitle?.name} {overTitle?.GetType().Name}).");
            var logList = root.Q<ScrollView>("logList");
            Check(logList.contentContainer.usageHints == UsageHints.None, "As a GPU group, lines added to an open log are never drawn.");
            var view = logList.contentViewport.worldBound;
            var rows = logList.contentContainer.Children().Select(row => row.worldBound).ToList();
            Check(rows.Any(row => row.height > 0f && row.yMin >= view.yMin - 1f && row.yMin < view.yMax),
                $"The open log must show its lines (view {view}, offset {logList.scrollOffset}, {rows.Count} rows, first {rows.FirstOrDefault()}).");
            Assert.That(problems, Is.Empty);
        }

        [UnityTearDown]
        public IEnumerator LeavePlayModeAndRestoreLocalMatch()
        {
            Application.runInBackground = SessionState.GetBool(RunInBackgroundBackup, false);
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();

            // Leaving Play Mode saves the running match, so the developer's own match goes back last.
            foreach (var key in MatchKeys)
            {
                if (SessionState.GetBool(BackupPrefix + key + ".Exists", false))
                    PlayerPrefs.SetString(key, SessionState.GetString(BackupPrefix + key, string.Empty));
                else
                    PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
        }

        private static GameHudController CreateHud(GameObject root)
        {
            var document = root.AddComponent<UIDocument>();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
            return root.AddComponent<GameHudController>();
        }

        private static void FinishSetup(LocalGameSession session)
        {
            while (session.GetPlayerView(new PlayerId(0)).Phase == GamePhase.Setup)
                Assert.That(session.SubmitCommand(session.GetLegalCommands(session.GetPlayerView(new PlayerId(0)).CurrentPlayerId).First()).IsSuccess, Is.True);
        }

        /// <summary>Plays legal turns until a rival asks the human for a card the human does not hold.</summary>
        private static ProposeDomesticTradeCommand PlayUntilUnpayableOffer(LocalGameSession session, PlayerId human)
        {
            for (var step = 0; step < 400; step++)
            {
                var view = session.GetPlayerView(human);
                var legal = session.GetLegalCommands(view.CurrentPlayerId);
                var offer = view.CurrentPlayerId == human ? null : legal.OfType<ProposeDomesticTradeCommand>()
                    .FirstOrDefault(command => command.Target == human && view.OwnResources[command.RequestedResource] < command.RequestedAmount);
                Assert.That(session.SubmitCommand(offer ?? legal.OfType<EndTurnCommand>().FirstOrDefault() ?? legal.First()).IsSuccess, Is.True);
                if (offer != null) return offer;
            }
            throw new System.InvalidOperationException("The fixture never produced an offer the human cannot pay.");
        }

        private static LocalGameSession CreateWonSession()
        {
            var players = Enumerable.Range(0, 4).Select(value => new PlayerId(value)).ToArray();
            var session = new LocalGameSession(new MatchSetup(7UL, new RulesConfig(victoryPointTarget: 2),
                BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, players));
            while (session.GetPlayerView(players[0]).Phase == GamePhase.Setup)
            {
                var current = session.GetPlayerView(players[0]).CurrentPlayerId;
                var legal = session.GetLegalCommands(current);
                var setupSettlement = legal.OfType<PlaceSetupSettlementCommand>().FirstOrDefault();
                var command = (GameCommand?)setupSettlement ?? legal.OfType<PlaceSetupRoadCommand>().First();
                Assert.That(session.SubmitCommand(command).IsSuccess, Is.True);
            }

            var won = session.SubmitCommand(new RollDiceCommand(players[0]));
            Assert.That(won.IsSuccess, Is.True);
            Assert.That(won.Value.OfType<GameWonEvent>().Single().PlayerId, Is.EqualTo(players[0]));
            return session;
        }
    }
}
