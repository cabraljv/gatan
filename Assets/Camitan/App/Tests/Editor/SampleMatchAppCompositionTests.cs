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

            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeavePlayModeAfterFailure()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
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
