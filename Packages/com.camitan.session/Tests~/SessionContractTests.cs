using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Foundation.Geometry;
using Camitan.Session;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Camitan.Session.Tests
{
    public sealed class SessionContractTests
    {
        [Test]
        public void PlayerViewExposesOnlyItsOwnResourceTypesAndPublicOpponentSummaries()
        {
            var session = new LocalGameSession(CreateSetup());
            CompleteSetup(session);

            var view = session.GetPlayerView(Player(0));
            Assert.That(typeof(PlayerView).Assembly.GetName().Name, Is.EqualTo("Camitan.Game"));
            var ownHandSize = view.OwnResources.Values.Sum();
            Assert.That(ownHandSize, Is.GreaterThan(0));
            Assert.That(view.Players.Single(player => player.Id == Player(0)).HandSize, Is.EqualTo(ownHandSize));

            var publicProperties = typeof(PublicPlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(publicProperties.Any(property => property.Name.Contains("Resource") || property.Name.Contains("Cards")), Is.False);
            Assert.That(view.Players.Where(player => player.Id != Player(0)).All(player => player.HandSize >= 0), Is.True);
            Assert.That(typeof(PlayerView).GetProperties().Any(property => property.Name.Contains("Deck")), Is.False);
            Assert.That(view.Viewer, Is.EqualTo(Player(0)));
            Assert.That(view.Board, Is.Not.Null);
            Assert.That(view.Phase, Is.EqualTo(GamePhase.AwaitingRoll));
            Assert.That(view.ActivePlayerId, Is.EqualTo(view.CurrentPlayerId));
            Assert.That(view.SetupSeatIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(view.Players[0].Id, Is.Not.EqualTo(new PlayerId(-1)));
            Assert.That(view.Players[0].Settlements, Is.Not.Null);
            Assert.That(view.Players[0].Roads, Is.Not.Null);
        }

        [Test]
        public void PlayerViewCollectionsAreReadOnlySnapshots()
        {
            var session = new LocalGameSession(CreateSetup());
            var view = session.GetPlayerView(Player(0));

            Assert.That(view.Players, Is.InstanceOf<IList<PublicPlayerView>>());
            Assert.Throws<NotSupportedException>(() => ((IList<PublicPlayerView>)view.Players)[0] = null!);
            Assert.That(view.OwnResources, Is.InstanceOf<IDictionary<ResourceType, int>>());
            Assert.Throws<NotSupportedException>(() => ((IDictionary<ResourceType, int>)view.OwnResources)[ResourceType.Wood] = 99);
            Assert.That(view.BankCards, Is.InstanceOf<IDictionary<ResourceType, int>>());
            Assert.Throws<NotSupportedException>(() => ((IDictionary<ResourceType, int>)view.BankCards)[ResourceType.Wood] = 99);
        }

        [Test]
        public void LegalCommandsAreForwardedAndOnlyAcceptedCommandsEnterTheReplay()
        {
            var session = new LocalGameSession(CreateSetup());
            var current = Player(0);
            var next = Player(1);
            var legal = session.GetLegalCommands(current);

            Assert.That(legal.OfType<PlaceSetupSettlementCommand>(), Is.Not.Empty);
            Assert.That(session.GetLegalCommands(next), Is.Empty);
            Assert.That(session.SubmitCommand(new EndTurnCommand(current)).IsFailure, Is.True);

            var result = session.SubmitCommand(legal.OfType<PlaceSetupSettlementCommand>().First());
            Assert.That(result.IsSuccess, Is.True, result.Error);
            Assert.That(result.Value.Single(), Is.TypeOf<SetupSettlementPlacedEvent>());
            Assert.That(session.GetPlayerView(current).CurrentPlayerId, Is.EqualTo(current));
            Assert.Throws<ArgumentOutOfRangeException>(() => session.GetPlayerView(new PlayerId(99)));
            Assert.That(session.SubmitCommand(null!).IsFailure, Is.True);
        }

        [Test]
        public void SaveContainsVersionedReplayHeaderAndRejectsUnsupportedVersions()
        {
            var session = new LocalGameSession(CreateSetup());
            var save = session.SaveToJson();

            Assert.That(save.IsSuccess, Is.True, save.Error);
            var document = JObject.Parse(save.Value);
            Assert.That((int?)document["schemaVersion"], Is.EqualTo(2));
            Assert.That((ulong?)document["setup"]?["seed"], Is.EqualTo(42UL));
            Assert.That((string?)document["setup"]?["boardGenerator"], Is.EqualTo("starter"));
            Assert.That((int?)document["setup"]?["rules"]?["bankCardsPerResource"], Is.EqualTo(19));
            Assert.That(document["commands"], Is.TypeOf<JArray>());

            document["schemaVersion"] = 99;
            var loaded = LocalGameSession.LoadFromJson(document.ToString());
            Assert.That(loaded.IsFailure, Is.True);
            Assert.That(loaded.Error, Does.Contain("schema version"));
        }

        [Test]
        public void SaveRejectsCustomBoardGeneratorsThatCannotBeRecreatedFromTheHeader()
        {
            var setup = new MatchSetup(5UL, RulesConfig.Default, BoardLayout.CreateStandard(),
                new FixedBoardGenerator(), Players(), Players());
            var result = new LocalGameSession(setup).SaveToJson();

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Does.Contain("board generator"));
        }

        [Test]
        public void InvalidOrTamperedReplayLogsAreRejected()
        {
            var save = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            ((JArray)save["commands"]!).Add(new JObject { ["kind"] = "unknown-command", ["playerId"] = 0 });

            var result = LocalGameSession.LoadFromJson(save.ToString());

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Does.Contain("command"));
        }

        [Test]
        public void EmptyMalformedAndIncompleteDocumentsReturnFailures()
        {
            Assert.That(LocalGameSession.LoadFromJson(" ").IsFailure, Is.True);
            Assert.That(LocalGameSession.LoadFromJson("null").IsFailure, Is.True);
            Assert.That(LocalGameSession.LoadFromJson("{").IsFailure, Is.True);
            Assert.That(LocalGameSession.LoadFromJson("{}").IsFailure, Is.True);
            Assert.That(LocalGameSession.LoadFromJson("{\"schemaVersion\":1,\"commands\":[]}").IsFailure, Is.True);

            var noRules = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            noRules["setup"]!["rules"] = null;
            Assert.That(LocalGameSession.LoadFromJson(noRules.ToString()).IsFailure, Is.True);

            var unknownGenerator = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            unknownGenerator["setup"]!["boardGenerator"] = "unknown";
            Assert.That(LocalGameSession.LoadFromJson(unknownGenerator.ToString()).IsFailure, Is.True);
        }

        [Test]
        public void GoldenReplayIncludesRollAndEndTurnCommands()
        {
            var original = new LocalGameSession(CreateSetup());
            CompleteSetup(original);
            var activePlayer = original.GetPlayerView(Player(0)).CurrentPlayerId;
            var roll = original.GetLegalCommands(activePlayer).OfType<RollDiceCommand>().Single();
            Assert.That(original.SubmitCommand(roll).IsSuccess, Is.True);
            var endTurn = original.GetLegalCommands(activePlayer).OfType<EndTurnCommand>().Single();
            Assert.That(original.SubmitCommand(endTurn).IsSuccess, Is.True);

            var save = original.SaveToJson();
            Assert.That(save.IsSuccess, Is.True, save.Error);
            var replay = LocalGameSession.LoadFromJson(save.Value);

            Assert.That(replay.IsSuccess, Is.True, replay.Error);
            Assert.That(replay.Value.GetPlayerView(Player(0)).CurrentPlayerId, Is.EqualTo(Player(1)));
            Assert.That(replay.Value.GetPlayerView(Player(0)).Phase, Is.EqualTo(GamePhase.AwaitingRoll));
        }

        [Test]
        public void BalancedGeneratorCanBeRestoredFromItsStableIdentifier()
        {
            var setup = new MatchSetup(123UL, RulesConfig.Default, BoardLayout.CreateStandard(),
                new BalancedRandomBoardGenerator(), Players(), Players());
            var save = new LocalGameSession(setup).SaveToJson();

            Assert.That(save.IsSuccess, Is.True, save.Error);
            Assert.That((string?)JObject.Parse(save.Value)["setup"]?["boardGenerator"], Is.EqualTo("balanced-random"));
            var loaded = LocalGameSession.LoadFromJson(save.Value);
            Assert.That(loaded.IsSuccess, Is.True);
            Assert.That(loaded.Value.BoardGenerator, Is.TypeOf<BalancedRandomBoardGenerator>());
        }

        [Test]
        public void PlayerViewRevealsOnlyTheViewersOwnDevelopmentCardsAndPassesRulesThrough()
        {
            var rules = new RulesConfig(victoryPointTarget: 12);
            var session = new LocalGameSession(new MatchSetup(42UL, rules, BoardLayout.CreateStandard(),
                new StarterBoardGenerator(), Players(), Players()));
            CompleteSetup(session);
            var buyer = PlayUntilSomeoneBuysADevelopmentCard(session);

            var buyerView = session.GetPlayerView(buyer);
            Assert.That(buyerView.Rules, Is.SameAs(rules));
            Assert.That(buyerView.OwnDevelopmentCards.Values.Sum(), Is.EqualTo(1));
            Assert.That(buyerView.OwnNewDevelopmentCards, Is.EqualTo(buyerView.OwnDevelopmentCards));
            Assert.That(buyerView.Players.Single(player => player.Id == buyer).DevelopmentCardCount, Is.EqualTo(1));

            var opponent = Players().First(player => player != buyer);
            var opponentView = session.GetPlayerView(opponent);
            Assert.That(opponentView.OwnDevelopmentCards, Is.Empty);
            Assert.That(opponentView.OwnNewDevelopmentCards, Is.Empty);
            Assert.That(opponentView.Players.Single(player => player.Id == buyer).DevelopmentCardCount, Is.EqualTo(1));
            Assert.That(opponentView.Players.Single(player => player.Id == opponent).DevelopmentCardCount, Is.Zero);

            Assert.That(session.SubmitCommand(new EndTurnCommand(buyer)).IsSuccess, Is.True);
            var nextTurnView = session.GetPlayerView(buyer);
            Assert.That(nextTurnView.OwnDevelopmentCards.Values.Sum(), Is.EqualTo(1));
            Assert.That(nextTurnView.OwnNewDevelopmentCards, Is.Empty);
        }

        [Test]
        public void SaveRoundTripRestoresRulesGeneratorKindAndSeed()
        {
            var rules = new RulesConfig(
                bankCardsPerResource: 17,
                discardThreshold: 9,
                roadCost: new ResourceCost((ResourceType.Wood, 2)),
                developmentCardCost: new ResourceCost((ResourceType.Ore, 2), (ResourceType.Grain, 1)),
                roadPieceSupply: 13,
                settlementPieceSupply: 6,
                cityPieceSupply: 3,
                developmentCardCounts: new Dictionary<DevelopmentCardType, int> { [DevelopmentCardType.Knight] = 10 },
                victoryPointTarget: 8,
                longestRoadMinimum: 4,
                largestArmyMinimumKnights: 2,
                specialCardVictoryPoints: 3);
            var setup = new MatchSetup(777UL, rules, BoardLayout.CreateStandard(), new BalancedRandomBoardGenerator(), Players(), Players());
            var original = new LocalGameSession(setup);
            PlaceFirstSetupPair(original);
            var save = original.SaveToJson();
            Assert.That(save.IsSuccess, Is.True, save.Error);

            var loaded = LocalGameSession.LoadFromJson(save.Value);

            Assert.That(loaded.IsSuccess, Is.True, loaded.Error);
            var restored = loaded.Value.GetPlayerView(Player(0)).Rules;
            Assert.That(restored.VictoryPointTarget, Is.EqualTo(8));
            Assert.That(restored.BankCardsPerResource, Is.EqualTo(17));
            Assert.That(restored.DiscardThreshold, Is.EqualTo(9));
            Assert.That(restored.RoadCost.Amounts, Is.EquivalentTo(rules.RoadCost.Amounts));
            Assert.That(restored.SettlementCost.Amounts, Is.EquivalentTo(rules.SettlementCost.Amounts));
            Assert.That(restored.CityCost.Amounts, Is.EquivalentTo(rules.CityCost.Amounts));
            Assert.That(restored.DevelopmentCardCost.Amounts, Is.EquivalentTo(rules.DevelopmentCardCost.Amounts));
            Assert.That(restored.RoadPieceSupply, Is.EqualTo(13));
            Assert.That(restored.SettlementPieceSupply, Is.EqualTo(6));
            Assert.That(restored.CityPieceSupply, Is.EqualTo(3));
            Assert.That(restored.DevelopmentCardCounts, Is.EquivalentTo(rules.DevelopmentCardCounts));
            Assert.That(restored.LongestRoadMinimum, Is.EqualTo(4));
            Assert.That(restored.LargestArmyMinimumKnights, Is.EqualTo(2));
            Assert.That(restored.SpecialCardVictoryPoints, Is.EqualTo(3));
            Assert.That(loaded.Value.GetPlayerView(Player(0)).Board.Hexes,
                Is.EqualTo(original.GetPlayerView(Player(0)).Board.Hexes));
            Assert.That(loaded.Value.SaveToJson().Value, Is.EqualTo(save.Value));
            var header = JObject.Parse(save.Value)["setup"]!;
            Assert.That((string?)header["boardGenerator"], Is.EqualTo("balanced-random"));
            Assert.That((ulong?)header["seed"], Is.EqualTo(777UL));
        }

        [Test]
        public void VersionOneSavesStillLoadWithDefaultRulesForMissingFields()
        {
            var document = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            document["schemaVersion"] = 1;
            document["setup"]!["rules"] = new JObject { ["bankCardsPerResource"] = 18 };

            var loaded = LocalGameSession.LoadFromJson(document.ToString());

            Assert.That(loaded.IsSuccess, Is.True, loaded.Error);
            var rules = loaded.Value.GetPlayerView(Player(0)).Rules;
            Assert.That(rules.BankCardsPerResource, Is.EqualTo(18));
            Assert.That(rules.VictoryPointTarget, Is.EqualTo(RulesConfig.Default.VictoryPointTarget));
            Assert.That(rules.DiscardThreshold, Is.EqualTo(RulesConfig.Default.DiscardThreshold));
            Assert.That(rules.RoadCost.Amounts, Is.EquivalentTo(RulesConfig.Default.RoadCost.Amounts));
            Assert.That(rules.DevelopmentCardCounts, Is.EquivalentTo(RulesConfig.Default.DevelopmentCardCounts));
        }

        [Test]
        public void SavesWithUnknownRuleEntriesAreRejected()
        {
            var document = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            document["setup"]!["rules"]!["roadCost"] = new JArray(new JObject { ["resource"] = "Gold", ["amount"] = 1 });
            Assert.That(LocalGameSession.LoadFromJson(document.ToString()).IsFailure, Is.True);

            document = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            document["setup"]!["rules"]!["developmentCardCounts"] = new JArray(new JObject { ["card"] = "Dragon", ["amount"] = 1 });
            Assert.That(LocalGameSession.LoadFromJson(document.ToString()).IsFailure, Is.True);

            document = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            document["setup"]!["rules"]!["roadCost"] = new JArray(JValue.CreateNull());
            Assert.That(LocalGameSession.LoadFromJson(document.ToString()).IsFailure, Is.True);

            document = JObject.Parse(new LocalGameSession(CreateSetup()).SaveToJson().Value);
            document["setup"]!["rules"]!["developmentCardCounts"] = new JArray(JValue.CreateNull());
            Assert.That(LocalGameSession.LoadFromJson(document.ToString()).IsFailure, Is.True);
        }

        [Test]
        public void ReplayCommandCodecCoversEveryCurrentGameCommand()
        {
            var player = Player(0);
            var vertex = new BoardVertexId(new AxialCoord(0, 0), new AxialCoord(1, 0), new AxialCoord(0, 1));
            var edge = new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0));
            var commands = new GameCommand[]
            {
                new PlaceSetupSettlementCommand(player, vertex),
                new PlaceSetupRoadCommand(player, edge),
                new RollDiceCommand(player),
                new EndTurnCommand(player),
                new BuildRoadCommand(player, edge),
                new BuildSettlementCommand(player, vertex),
                new UpgradeSettlementToCityCommand(player, vertex),
                new BuyDevelopmentCardCommand(player),
                new MaritimeTradeCommand(player, ResourceType.Wood, ResourceType.Brick),
                new DiscardResourcesCommand(player, new Dictionary<ResourceType, int> { [ResourceType.Wood] = 2, [ResourceType.Brick] = 1 }),
                new MoveBanditCommand(player, new AxialCoord(2, -1), Player(1)),
                new PlayKnightCommand(player),
                new PlayRoadBuildingCommand(player),
                new PlayYearOfPlentyCommand(player, ResourceType.Wool, ResourceType.Ore),
                new PlayMonopolyCommand(player, ResourceType.Grain),
                new ProposeDomesticTradeCommand(player, Player(1), ResourceType.Wood, 2, ResourceType.Ore, 1),
                new RespondDomesticTradeCommand(Player(1), true),
                new ProposeOpenTradeCommand(player, ResourceType.Wood, 2, ResourceType.Ore, 1),
                new CloseOpenTradeCommand(player, Player(2))
            };

            var encoded = GameSessionSave.Serialize(CreateSetup(), Players(), commands);
            Assert.That(encoded.IsSuccess, Is.True, encoded.Error);
            var document = JObject.Parse(encoded.Value);
            var encodedCommands = (JArray)document["commands"]!;
            Assert.That(encodedCommands.Select(item => (string?)item!["kind"]), Is.EqualTo(new[]
            {
                "setup-settlement", "setup-road", "roll-dice", "end-turn", "build-road",
                "build-settlement", "upgrade-settlement-to-city", "buy-development-card", "maritime-trade",
                "discard-resources", "move-bandit", "play-knight", "play-road-building",
                "play-year-of-plenty", "play-monopoly", "propose-domestic-trade", "respond-domestic-trade",
                "propose-open-trade", "close-open-trade"
            }));
            Assert.That((string?)encodedCommands[8]!["give"], Is.EqualTo("Wood"));
            Assert.That((string?)encodedCommands[8]!["receive"], Is.EqualTo("Brick"));
            Assert.That((string?)encodedCommands[9]!["resources"]?[0]?["resource"], Is.EqualTo("Wood"));
            Assert.That((int?)encodedCommands[9]!["resources"]?[0]?["amount"], Is.EqualTo(2));
            Assert.That((string?)encodedCommands[9]!["resources"]?[1]?["resource"], Is.EqualTo("Brick"));
            Assert.That((int?)encodedCommands[10]!["victimId"], Is.EqualTo(1));
            Assert.That((string?)encodedCommands[13]!["firstResource"], Is.EqualTo("Wool"));
            Assert.That((string?)encodedCommands[14]!["resource"], Is.EqualTo("Grain"));
            Assert.That((int?)encodedCommands[15]!["targetPlayerId"], Is.EqualTo(1));
            Assert.That((int?)encodedCommands[15]!["offeredAmount"], Is.EqualTo(2));
            Assert.That((string?)encodedCommands[15]!["requestedResource"], Is.EqualTo("Ore"));
            Assert.That((bool?)encodedCommands[16]!["accept"], Is.True);

            foreach (var command in encodedCommands)
            {
                var oneCommandSave = (JObject)document.DeepClone();
                oneCommandSave["commands"] = new JArray(command.DeepClone());
                var replay = LocalGameSession.LoadFromJson(oneCommandSave.ToString());
                if (replay.IsFailure)
                    Assert.That(replay.Error, Does.Contain("Replay command"),
                        $"The {command!["kind"]} command should decode before game validation rejects it.");
            }

            var invalidResource = (JObject)document.DeepClone();
            invalidResource["commands"] = new JArray(new JObject
            {
                ["kind"] = "maritime-trade", ["playerId"] = 0, ["give"] = "NotAResource", ["receive"] = "Ore"
            });
            Assert.That(LocalGameSession.LoadFromJson(invalidResource.ToString()).IsFailure, Is.True);

            var duplicateDiscard = (JObject)document.DeepClone();
            duplicateDiscard["commands"] = new JArray(new JObject
            {
                ["kind"] = "discard-resources", ["playerId"] = 0,
                ["resources"] = new JArray(
                    new JObject { ["resource"] = "Wood", ["amount"] = 1 },
                    new JObject { ["resource"] = "Wood", ["amount"] = 1 })
            });
            Assert.That(LocalGameSession.LoadFromJson(duplicateDiscard.ToString()).Error, Does.Contain("repeat"));
        }

        [Test]
        public void GoldenReplayRestoresTheSetupAndProducesTheSameFutureDice()
        {
            var original = new LocalGameSession(CreateSetup());
            PlaceFirstSetupPair(original);
            var golden = original.SaveToJson();
            Assert.That(golden.IsSuccess, Is.True, golden.Error);

            var replayedResult = LocalGameSession.LoadFromJson(golden.Value);
            Assert.That(replayedResult.IsSuccess, Is.True, replayedResult.Error);
            var replayed = replayedResult.Value;
            var restoredView = replayed.GetPlayerView(Player(0));
            Assert.That(restoredView.CurrentPlayerId, Is.EqualTo(Player(1)));
            Assert.That(restoredView.SetupRound, Is.EqualTo(0));
            Assert.That(restoredView.Players.Single(player => player.Id == Player(0)).Settlements, Has.Count.EqualTo(1));
            Assert.That(restoredView.Players.Single(player => player.Id == Player(0)).Roads, Has.Count.EqualTo(1));

            CompleteSetup(original);
            CompleteSetup(replayed);
            var player = original.GetPlayerView(Player(0)).CurrentPlayerId;
            var command = original.GetLegalCommands(player).Single();
            var originalEvents = original.SubmitCommand(command);
            var replayEvents = replayed.SubmitCommand(command);

            Assert.That(originalEvents.IsSuccess, Is.True, originalEvents.Error);
            Assert.That(replayEvents.IsSuccess, Is.True, replayEvents.Error);
            Assert.That(Summarize(originalEvents.Value), Is.EqualTo(Summarize(replayEvents.Value)));
            Assert.That(original.GetPlayerView(player).Phase, Is.EqualTo(replayed.GetPlayerView(player).Phase));
            Assert.That(original.GetPlayerView(player).Players.Select(entry => entry.HandSize),
                Is.EqualTo(replayed.GetPlayerView(player).Players.Select(entry => entry.HandSize)));
        }

        private static MatchSetup CreateSetup() => new MatchSetup(
            42UL,
            RulesConfig.Default,
            BoardLayout.CreateStandard(),
            new StarterBoardGenerator(),
            Players(),
            Players());

        private static PlayerId[] Players() => new[] { Player(0), Player(1), Player(2), Player(3) };
        private static PlayerId Player(int value) => new PlayerId(value);

        private static void CompleteSetup(IGameSession session)
        {
            while (session.GetPlayerView(Player(0)).Phase == GamePhase.Setup)
            {
                var player = session.GetPlayerView(Player(0)).CurrentPlayerId;
                var settlement = session.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().FirstOrDefault();
                if (settlement != null)
                {
                    Assert.That(session.SubmitCommand(settlement).IsSuccess, Is.True);
                    continue;
                }

                var road = session.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First();
                Assert.That(session.SubmitCommand(road).IsSuccess, Is.True);
            }
        }

        private static PlayerId PlayUntilSomeoneBuysADevelopmentCard(IGameSession session)
        {
            for (var step = 0; step < 2000; step++)
            {
                var player = session.GetPlayerView(Player(0)).CurrentPlayerId;
                var legal = session.GetLegalCommands(player);
                var buy = legal.OfType<BuyDevelopmentCardCommand>().FirstOrDefault();
                if (buy != null)
                {
                    Assert.That(session.SubmitCommand(buy).IsSuccess, Is.True);
                    return player;
                }

                var next = legal.FirstOrDefault(command => command is RollDiceCommand || command is DiscardResourcesCommand ||
                    command is MoveBanditCommand || command is EndTurnCommand) ?? legal.First();
                Assert.That(session.SubmitCommand(next).IsSuccess, Is.True);
            }

            Assert.Fail("No player could buy a development card.");
            return default;
        }

        private static void PlaceFirstSetupPair(IGameSession session)
        {
            var player = session.GetPlayerView(Player(0)).CurrentPlayerId;
            Assert.That(session.SubmitCommand(session.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().First()).IsSuccess, Is.True);
            Assert.That(session.SubmitCommand(session.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First()).IsSuccess, Is.True);
        }

        private static string[] Summarize(IReadOnlyList<GameEvent> events) => events.Select(gameEvent =>
        {
            if (gameEvent is DiceRolledEvent dice) return $"dice:{dice.FirstDie},{dice.SecondDie}";
            if (gameEvent is ResourceProducedEvent production) return $"produced:{production.PlayerId}:{production.Resource}:{production.Amount}";
            return gameEvent.GetType().Name;
        }).ToArray();

        private sealed class FixedBoardGenerator : IBoardGenerator
        {
            public BoardDefinition Generate(BoardLayout layout, ulong seed) => new StarterBoardGenerator().Generate(layout, seed);
        }
    }
}
