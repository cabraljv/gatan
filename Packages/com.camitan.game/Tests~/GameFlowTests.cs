using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;

namespace Camitan.Game.Tests
{
    public sealed class GameFlowTests
    {
        [Test]
        public void R_SET_01_SeatOrderIsSeededAndCanBeConfigured()
        {
            var players = PlayerIds(4);
            var first = GameEngine.Create(new MatchSetup(72UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players));
            var repeat = GameEngine.Create(new MatchSetup(72UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players));
            var explicitOrder = new[] { players[2], players[0], players[3], players[1] };
            var configured = GameEngine.Create(new MatchSetup(91UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, explicitOrder));

            Assert.That(first.State.SeatOrder, Is.EqualTo(repeat.State.SeatOrder));
            Assert.That(first.State.SeatOrder.OrderBy(id => id), Is.EqualTo(players.OrderBy(id => id)));
            Assert.That(configured.State.SeatOrder, Is.EqualTo(explicitOrder));
        }

        [Test]
        public void R_SET_02_SetupFollowsForwardThenReverseSnakeOrder()
        {
            var engine = CreateEngine(123UL);
            var seatOrder = engine.State.SeatOrder.ToArray();
            var actual = new List<PlayerId>();

            while (!engine.State.IsSetupComplete)
            {
                var player = engine.State.CurrentSetupPlayer;
                var settlement = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().First();
                var settlementResult = engine.Apply(settlement);
                Assert.That(settlementResult.IsSuccess, Is.True, settlementResult.Error);
                actual.Add(settlementResult.Value.OfType<SetupSettlementPlacedEvent>().Single().PlayerId);

                var road = engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First();
                Assert.That(engine.Apply(road).IsSuccess, Is.True);
            }

            var expected = seatOrder.Concat(seatOrder.Reverse()).ToArray();
            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(engine.State.ActivePlayerId, Is.EqualTo(seatOrder[0]));
            Assert.That(engine.State.Players.All(player => player.Settlements.Count == 2 && player.Roads.Count == 2), Is.True);
        }

        [Test]
        public void R_SET_03_SetupSettlementHonorsDistanceAndRoadAdjacency()
        {
            var engine = CreateEngine(8UL);
            var player = engine.State.CurrentSetupPlayer;
            var firstSettlement = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().First();
            Assert.That(engine.Apply(firstSettlement).IsSuccess, Is.True);

            var topology = BoardTopology.Derive(engine.State.Board.Layout);
            var adjacentVertices = topology.Edges
                .Where(edge => edge.FirstVertex == firstSettlement.Vertex || edge.SecondVertex == firstSettlement.Vertex)
                .Select(edge => edge.FirstVertex == firstSettlement.Vertex ? edge.SecondVertex : edge.FirstVertex)
                .ToArray();
            var legalVertices = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().Select(command => command.Vertex).ToArray();
            Assert.That(legalVertices, Does.Not.Contain(firstSettlement.Vertex));
            Assert.That(adjacentVertices.Any(legalVertices.Contains), Is.False);

            var legalRoads = engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().Select(command => command.Edge).ToArray();
            Assert.That(legalRoads.Length, Is.GreaterThan(0));
            Assert.That(legalRoads.All(edge => topology.Edges.Any(candidate => candidate.Id == edge &&
                (candidate.FirstVertex == firstSettlement.Vertex || candidate.SecondVertex == firstSettlement.Vertex))), Is.True);
        }

        [Test]
        public void R_SET_04_SecondSetupSettlementGrantsOneResourcePerAdjacentProducingHex()
        {
            var engine = CreateEngine(12UL);
            while (engine.State.SetupRound == 0)
            {
                var player = engine.State.CurrentSetupPlayer;
                Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().First()).IsSuccess, Is.True);
                Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First()).IsSuccess, Is.True);
            }

            var secondPlayer = engine.State.CurrentSetupPlayer;
            var command = engine.GetLegalCommands(secondPlayer).OfType<PlaceSetupSettlementCommand>().First();
            var result = engine.Apply(command);
            var startingResources = result.Value.OfType<StartingResourcesGrantedEvent>().Single();
            var adjacentProducingHexes = new[] { command.Vertex.A, command.Vertex.B, command.Vertex.C }
                .Where(engine.State.Board.Layout.Contains)
                .Count(position => engine.State.Board[position].Terrain != Terrain.Desert);
            var granted = startingResources.Grants.Sum(grant => grant.Amount);

            Assert.That(granted, Is.EqualTo(adjacentProducingHexes));
            Assert.That(engine.State.BankCards.Values.Sum(), Is.EqualTo(5 * RulesConfig.Default.BankCardsPerResource - granted));
        }

        [Test]
        public void R_TRN_01_TurnRollThenEndAdvancesActiveSeat()
        {
            var engine = CreateEngine(27UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;

            Assert.That(engine.GetLegalCommands(active).Single(), Is.TypeOf<RollDiceCommand>());
            Assert.That(engine.Apply(new EndTurnCommand(active)).IsFailure, Is.True);
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            Assert.That(engine.GetLegalCommands(active).OfType<EndTurnCommand>().Single(), Is.Not.Null);
            Assert.That(engine.Apply(new EndTurnCommand(active)).IsSuccess, Is.True);
            Assert.That(engine.State.ActivePlayerId, Is.EqualTo(engine.State.SeatOrder[1]));
        }

        [Test]
        public void R_TRN_03_OnlyActivePlayerCanRollBuildOrEnd()
        {
            var engine = CreateEngine(35UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            var inactive = engine.State.SeatOrder.First(player => player != active);

            Assert.That(engine.GetLegalCommands(inactive), Is.Empty);
            Assert.That(engine.Apply(new RollDiceCommand(inactive)).IsFailure, Is.True);
            Assert.That(engine.Apply(new EndTurnCommand(inactive)).IsFailure, Is.True);
            Assert.That(engine.State.ActivePlayerId, Is.EqualTo(active));
        }

        [Test]
        public void R_TRN_04_DiceUseTheSeededTwoD6Generator()
        {
            var first = CreateEngine(101UL);
            var second = CreateEngine(101UL);
            CompleteSetup(first);
            CompleteSetup(second);
            var firstResult = first.Apply(new RollDiceCommand(first.State.ActivePlayerId));
            var secondResult = second.Apply(new RollDiceCommand(second.State.ActivePlayerId));
            var firstDice = (DiceRolledEvent)firstResult.Value.First();
            var secondDice = (DiceRolledEvent)secondResult.Value.First();

            Assert.That(firstDice.FirstDie, Is.InRange(1, 6));
            Assert.That(firstDice.SecondDie, Is.InRange(1, 6));
            Assert.That(firstDice.Total, Is.EqualTo(firstDice.FirstDie + firstDice.SecondDie));
            Assert.That(secondDice.FirstDie, Is.EqualTo(firstDice.FirstDie));
            Assert.That(secondDice.SecondDie, Is.EqualTo(firstDice.SecondDie));
        }

        [Test]
        public void R_PRD_01_RollOfSevenProducesNoResources()
        {
            var engine = CreateEngine(5UL);
            CompleteSetup(engine);
            var before = engine.State.Players.ToDictionary(player => player.Id,
                player => player.Resources.ToDictionary(pair => pair.Key, pair => pair.Value));
            var events = engine.Apply(new RollDiceCommand(engine.State.ActivePlayerId)).Value;
            var dice = (DiceRolledEvent)events.First();

            Assert.That(dice.Total, Is.EqualTo(7));
            Assert.That(events.OfType<ResourceProducedEvent>(), Is.Empty);
            foreach (var player in engine.State.Players)
                Assert.That(player.Resources, Is.EqualTo(before[player.Id]));
        }

        [Test]
        public void R_PRD_02_SettlementReceivesOneResourcePerAdjacentHexMatchingTheRoll()
        {
            var board = CreateAllForestNumberTwoBoard();
            var engine = CreateEngine(20UL, new RulesConfig(99), board);
            CompleteSetup(engine);
            var before = engine.State.Players.ToDictionary(player => player.Id,
                player => player.Resources.ToDictionary(pair => pair.Key, pair => pair.Value));
            var events = engine.Apply(new RollDiceCommand(engine.State.ActivePlayerId)).Value;
            var dice = (DiceRolledEvent)events.First();
            var produced = events.OfType<ResourceProducedEvent>().ToArray();
            Assert.That(dice.Total, Is.EqualTo(2));
            foreach (var item in produced)
            {
                Assert.That(item.Sources.Sum(source => source.Amount), Is.EqualTo(item.Amount));
                Assert.That(item.Sources.All(source => board[source.Hex].NumberToken == dice.Total), Is.True);
                Assert.That(item.Sources.All(source => source.Hex != board.BanditPosition), Is.True);
            }


            foreach (var player in engine.State.Players)
            {
                var expected = player.Settlements.Sum(vertex => new[] { vertex.A, vertex.B, vertex.C }
                    .Where(engine.State.Board.Layout.Contains)
                    .Distinct()
                    .Count(position => engine.State.Board[position].NumberToken == dice.Total && position != engine.State.Board.BanditPosition));
                var actual = produced.Where(item => item.PlayerId == player.Id && item.Resource == ResourceType.Wood).Sum(item => item.Amount);
                Assert.That(actual, Is.EqualTo(expected));
                Assert.That(player.GetResourceCount(ResourceType.Wood) - before[player.Id][ResourceType.Wood], Is.EqualTo(expected));
            }
        }

        [Test]
        public void R_PRD_02_CityReceivesTwoResourcesPerAdjacentMatchingHex()
        {
            var engine = CreateEngine(20UL, new RulesConfig(99), CreateAllForestNumberTwoBoard());
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            var cityVertex = engine.State.GetPlayer(active).Settlements[0];
            engine.State.UpgradeToCity(active, cityVertex);
            var expected = engine.State.GetPlayer(active).Settlements.Sum(vertex => new[] { vertex.A, vertex.B, vertex.C }
                    .Where(engine.State.Board.Layout.Contains).Distinct()
                    .Count(position => engine.State.Board[position].NumberToken == 2)) +
                2 * engine.State.GetPlayer(active).Cities.Sum(vertex => new[] { vertex.A, vertex.B, vertex.C }
                    .Where(engine.State.Board.Layout.Contains).Distinct()
                    .Count(position => engine.State.Board[position].NumberToken == 2));

            var events = engine.Apply(new RollDiceCommand(active)).Value;
            var actual = events.OfType<ResourceProducedEvent>().Where(item => item.PlayerId == active && item.Resource == ResourceType.Wood)
                .Sum(item => item.Amount);

            Assert.That(((DiceRolledEvent)events.First()).Total, Is.EqualTo(2));
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void R_PRD_03_BankShortageSkipsResourceForMultipleAffectedPlayers()
        {
            var engine = CreateEngine(20UL, new RulesConfig(15), CreateAllForestNumberTwoBoard());
            CompleteSetup(engine);
            var bankBefore = engine.State.BankCards[ResourceType.Wood];
            var handsBefore = engine.State.Players.ToDictionary(player => player.Id, player => player.GetResourceCount(ResourceType.Wood));

            var events = engine.Apply(new RollDiceCommand(engine.State.ActivePlayerId)).Value;

            Assert.That(((DiceRolledEvent)events.First()).Total, Is.EqualTo(2));
            Assert.That(bankBefore, Is.GreaterThan(0));
            Assert.That(events.OfType<ResourceProducedEvent>().Any(item => item.Resource == ResourceType.Wood), Is.False);
            Assert.That(engine.State.BankCards[ResourceType.Wood], Is.EqualTo(bankBefore));
            foreach (var player in engine.State.Players)
                Assert.That(player.GetResourceCount(ResourceType.Wood), Is.EqualTo(handsBefore[player.Id]));
        }

        [Test]
        public void R_PRD_03_OnlyAffectedPlayerReceivesWhatRemainsInTheBank()
        {
            var layout = BoardLayout.CreateStandard();
            var fixture = FindSingleRecipientShortageFixture(layout);
            var producingHexes = fixture.Hexes;
            Assert.That(producingHexes.Demand, Is.GreaterThan(1), "Fixture needs a single recipient who requests multiple cards.");
            var board = CreateSelectiveWoodBoard(layout, fixture.OriginalBoard, producingHexes.Hexes);
            var setupEngine = CreateEngine(fixture.Seed, new RulesConfig(99), board);
            CompleteSetupForShortageFixture(setupEngine);
            var startingWood = setupEngine.State.Players.Sum(player => player.GetResourceCount(ResourceType.Wood));
            var bankCapacity = startingWood + producingHexes.Demand - 1;
            var engine = CreateEngine(fixture.Seed, new RulesConfig(bankCapacity), board);
            CompleteSetupForShortageFixture(engine);
            var recipientCount = CountProductionRecipients(engine.State, producingHexes.Hexes);
            Assert.That(recipientCount, Is.EqualTo(1));

            var events = engine.Apply(new RollDiceCommand(engine.State.ActivePlayerId)).Value;
            var produced = events.OfType<ResourceProducedEvent>().Where(item => item.Resource == ResourceType.Wood).ToArray();

            Assert.That(((DiceRolledEvent)events.First()).Total, Is.EqualTo(fixture.Roll));
            Assert.That(produced, Has.Length.EqualTo(1));
            Assert.That(produced[0].Amount, Is.EqualTo(producingHexes.Demand - 1));
            Assert.That(produced[0].Sources.Sum(source => source.Amount), Is.EqualTo(produced[0].Amount));
            Assert.That(produced[0].Sources.All(source => source.Amount > 0), Is.True);
            Assert.That(engine.State.BankCards[ResourceType.Wood], Is.Zero);
        }

        [Test]
        public void R_BLD_02_LegalRoadsMustExtendThePlayersNetwork()
        {
            var engine = CreateEngine(47UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);

            var legalRoads = engine.GetLegalCommands(active).OfType<BuildRoadCommand>().ToArray();
            Assert.That(legalRoads, Is.Not.Empty);
            var player = engine.State.GetPlayer(active);
            foreach (var road in legalRoads)
            {
                var edge = engine.State.Topology.Edges.Single(candidate => candidate.Id == road.Edge);
                Assert.That(player.Settlements.Concat(player.Cities).Concat(player.Roads.SelectMany(roadId => engine.State.Topology.Edges
                    .Where(candidate => candidate.Id == roadId)
                    .SelectMany(candidate => new[] { candidate.FirstVertex, candidate.SecondVertex })))
                    .Any(vertex => vertex == edge.FirstVertex || vertex == edge.SecondVertex), Is.True);
            }
            Assert.That(engine.Apply(new BuildRoadCommand(active, player.Roads[0])).IsFailure, Is.True);
        }

        [Test]
        public void R_BLD_02_RoadNetworkCannotContinueThroughAnOpponentBuilding()
        {
            var engine = CreateEngine(48UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            GrantResources(engine, active, (ResourceType.Wood, 1), (ResourceType.Brick, 1));
            var opponents = engine.State.Players.Where(player => player.Id != active).ToArray();
            var occupied = opponents.SelectMany(player => player.Settlements.Concat(player.Cities)).ToHashSet();
            var own = engine.State.GetPlayer(active);
            var pair = engine.State.Topology.Vertices.Where(occupied.Contains).SelectMany(blocked =>
            {
                var incident = engine.State.Topology.Edges.Where(edge => edge.FirstVertex == blocked || edge.SecondVertex == blocked).ToArray();
                return incident.SelectMany(first => incident.Where(second => second.Id != first.Id).Select(second => (Blocked: blocked, First: first, Second: second)));
            }).First(candidate =>
            {
                var farEndpoint = candidate.Second.FirstVertex == candidate.Blocked ? candidate.Second.SecondVertex : candidate.Second.FirstVertex;
                return !own.Roads.Any(roadId => engine.State.Topology.Edges.Any(edge => edge.Id == roadId &&
                    (edge.FirstVertex == candidate.Blocked || edge.SecondVertex == candidate.Blocked || edge.FirstVertex == farEndpoint || edge.SecondVertex == farEndpoint))) &&
                    !own.Settlements.Concat(own.Cities).Contains(candidate.Blocked) &&
                    !own.Settlements.Concat(own.Cities).Contains(farEndpoint) &&
                    !engine.State.Players.Any(player => player.Roads.Contains(candidate.Second.Id));
            });
            engine.State.AddRoad(active, pair.First.Id);

            Assert.That(engine.GetLegalCommands(active).OfType<BuildRoadCommand>().Any(command => command.Edge == pair.Second.Id), Is.False);
        }

        [Test]
        public void R_TRD_03_MaritimeTradeRequiresResourcesAndAnAvailableBankCard()
        {
            var engine = CreateEngine(52UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);

            Assert.That(engine.GetLegalCommands(active).OfType<MaritimeTradeCommand>(), Is.Empty);
            Assert.That(engine.Apply(new MaritimeTradeCommand(active, ResourceType.Wood, ResourceType.Ore)).IsFailure, Is.True);
        }

        [Test]
        public void R_BLD_01_RoadCostMovesFromPlayerToBank()
        {
            var engine = CreateEngine(61UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (ResourceType.Wood, 1), (ResourceType.Brick, 1));
            var command = engine.GetLegalCommands(player).OfType<BuildRoadCommand>().First();
            var woodBefore = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood);
            var brickBefore = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Brick);
            var woodBank = engine.State.BankCards[ResourceType.Wood];
            var brickBank = engine.State.BankCards[ResourceType.Brick];
            var beforeRoads = engine.State.GetPlayer(player).Roads.Count;

            var result = engine.Apply(command);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood), Is.EqualTo(woodBefore - 1));
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Brick), Is.EqualTo(brickBefore - 1));
            Assert.That(engine.State.BankCards[ResourceType.Wood], Is.EqualTo(woodBank + 1));
            Assert.That(engine.State.BankCards[ResourceType.Brick], Is.EqualTo(brickBank + 1));
            Assert.That(engine.State.GetPlayer(player).Roads.Count, Is.EqualTo(beforeRoads + 1));
        }

        [Test]
        public void R_BLD_03_SettlementMustBeConnectedAndRespectDistanceRule()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (ResourceType.Wood, 1), (ResourceType.Brick, 1),
                (ResourceType.Wool, 1), (ResourceType.Grain, 1));

            var existingBuildings = engine.State.Players.SelectMany(owner => owner.Settlements.Concat(owner.Cities)).ToArray();
            var connectedVertex = engine.State.Topology.Vertices.First(vertex =>
                !existingBuildings.Contains(vertex) && !engine.State.Topology.Edges.Any(edge =>
                    (edge.FirstVertex == vertex && existingBuildings.Contains(edge.SecondVertex)) ||
                    (edge.SecondVertex == vertex && existingBuildings.Contains(edge.FirstVertex))));
            var connectedEdge = engine.State.Topology.Edges.First(edge => edge.FirstVertex == connectedVertex || edge.SecondVertex == connectedVertex);
            engine.State.AddRoad(player, connectedEdge.Id);

            var legal = engine.GetLegalCommands(player).OfType<BuildSettlementCommand>().ToArray();
            Assert.That(legal.Any(command => command.Vertex == connectedVertex), Is.True);
            var disconnected = engine.State.Topology.Vertices.First(vertex => !legal.Any(command => command.Vertex == vertex));
            foreach (var command in legal)
            {
                var neighboring = engine.State.Topology.Edges.Any(edge =>
                    (edge.FirstVertex == command.Vertex || edge.SecondVertex == command.Vertex) &&
                    engine.State.GetPlayer(player).Roads.Contains(edge.Id));
                Assert.That(neighboring, Is.True);
            }
            Assert.That(engine.Apply(new BuildSettlementCommand(player, disconnected)).IsFailure, Is.True);
        }

        [Test]
        public void R_BLD_03_CityVertexCannotBeReusedForAnotherSettlement()
        {
            var engine = CreateEngine(20UL);
            var player = engine.State.CurrentSetupPlayer;
            var cityVertex = engine.State.Topology.Vertices[0];
            engine.State.AddSettlement(player, cityVertex);
            engine.State.UpgradeToCity(player, cityVertex);

            var legal = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>();

            Assert.That(legal.Any(command => command.Vertex == cityVertex), Is.False);
        }

        [Test]
        public void R_BLD_04_CityReplacesSettlementAndReturnsItsSupplyPiece()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (ResourceType.Ore, 3), (ResourceType.Grain, 2));
            var vertex = engine.State.GetPlayer(player).Settlements[0];
            var command = new UpgradeSettlementToCityCommand(player, vertex);

            Assert.That(engine.GetLegalCommands(player), Does.Contain(command));
            Assert.That(engine.Apply(command).IsSuccess, Is.True);
            Assert.That(engine.State.GetPlayer(player).Settlements, Does.Not.Contain(vertex));
            Assert.That(engine.State.GetPlayer(player).Cities, Does.Contain(vertex));
            Assert.That(engine.State.GetPlayer(player).SettlementsRemaining, Is.EqualTo(4));
        }

        [Test]
        public void R_BLD_05_ExhaustedPieceSupplyPreventsBuilding()
        {
            var engine = CreateEngine(64UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            var state = engine.State.GetPlayer(player);
            foreach (var edge in engine.State.Topology.Edges.Take(state.RoadsRemaining)) engine.State.AddRoad(player, edge.Id);
            foreach (var vertex in engine.State.Topology.Vertices.Take(state.SettlementsRemaining)) engine.State.AddSettlement(player, vertex);
            foreach (var vertex in state.Settlements.Take(state.CitiesRemaining).ToArray()) engine.State.UpgradeToCity(player, vertex);
            foreach (var vertex in engine.State.Topology.Vertices.Take(state.SettlementsRemaining)) engine.State.AddSettlement(player, vertex);
            GrantAvailableResources(engine, player);

            var legal = engine.GetLegalCommands(player);

            Assert.That(state.RoadsRemaining, Is.Zero);
            Assert.That(state.SettlementsRemaining, Is.Zero);
            Assert.That(state.CitiesRemaining, Is.Zero);
            Assert.That(legal.OfType<BuildRoadCommand>(), Is.Empty);
            Assert.That(legal.OfType<BuildSettlementCommand>(), Is.Empty);
            Assert.That(legal.OfType<UpgradeSettlementToCityCommand>(), Is.Empty);
        }

        [Test]
        public void R_BLD_06_DevelopmentCardDrawIsSeededAndDeckOrderIsHidden()
        {
            var first = CreateEngine(20UL);
            CompleteSetup(first);
            var player = first.State.ActivePlayerId;
            Assert.That(first.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(first, player, (ResourceType.Ore, 1), (ResourceType.Wool, 1), (ResourceType.Grain, 1));
            var clone = first.Clone();
            var remaining = first.State.DevelopmentCardsRemaining;

            var firstDraw = first.Apply(new BuyDevelopmentCardCommand(player));
            var replayDraw = clone.Apply(new BuyDevelopmentCardCommand(player));

            Assert.That(firstDraw.IsSuccess, Is.True);
            Assert.That(replayDraw.IsSuccess, Is.True);
            Assert.That(((DevelopmentCardPurchasedEvent)firstDraw.Value.Single()).Card,
                Is.EqualTo(((DevelopmentCardPurchasedEvent)replayDraw.Value.Single()).Card));
            Assert.That(first.State.DevelopmentCardsRemaining, Is.EqualTo(remaining - 1));
            Assert.That(first.State.GetPlayer(player).DevelopmentCards, Has.Count.EqualTo(1));
        }

        [Test]
        public void R_TRD_03_GenericHarborTradesAtThreeToOne()
        {
            var (engine, player) = CreateEngineClaimingHarbor(66UL, HarborType.Generic, null);
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (ResourceType.Wood, 3));
            var woodBefore = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood);
            var woodBank = engine.State.BankCards[ResourceType.Wood];
            var command = new MaritimeTradeCommand(player, ResourceType.Wood, ResourceType.Ore);

            Assert.That(engine.GetLegalCommands(player), Does.Contain(command));
            var result = engine.Apply(command);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(((MaritimeTradeCompletedEvent)result.Value.Single()).Ratio, Is.EqualTo(3));
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood), Is.EqualTo(woodBefore - 3));
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Ore), Is.EqualTo(1));
            Assert.That(engine.State.BankCards[ResourceType.Wood], Is.EqualTo(woodBank + 3));
        }

        [Test]
        public void R_TRD_03_SpecificHarborTradesItsResourceAtTwoToOne()
        {
            var (engine, player, resource) = CreateEngineClaimingSpecificHarbor(67UL);
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (resource, 2));
            var command = new MaritimeTradeCommand(player, resource, ResourceType.Ore == resource ? ResourceType.Wood : ResourceType.Ore);

            Assert.That(engine.GetLegalCommands(player), Does.Contain(command));
            var result = engine.Apply(command);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(((MaritimeTradeCompletedEvent)result.Value.Single()).Ratio, Is.EqualTo(2));
        }

        [Test]
        public void R_ROB_01_SevenProducesNothingAndStartsBanditResolution()
        {
            var engine = CreateEngine(5UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            var before = engine.State.Players.ToDictionary(player => player.Id,
                player => player.Resources.ToDictionary(pair => pair.Key, pair => pair.Value));

            var events = engine.Apply(new RollDiceCommand(active)).Value;

            Assert.That(((DiceRolledEvent)events.First()).Total, Is.EqualTo(7));
            Assert.That(events.OfType<ResourceProducedEvent>(), Is.Empty);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingBanditMove));
            foreach (var player in engine.State.Players)
                Assert.That(player.Resources, Is.EqualTo(before[player.Id]));
            Assert.That(engine.GetLegalCommands(active).OfType<MoveBanditCommand>().All(command =>
                command.Target != engine.State.Board.BanditPosition), Is.True);
        }

        [Test]
        public void R_ROB_02_03_SevenQueuesExactHalfRoundedDownDiscards()
        {
            var engine = CreateEngine(5UL, new RulesConfig(99),
                new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 5UL));
            CompleteSetup(engine);
            var discardOrder = engine.State.SeatOrder.ToArray();
            foreach (var player in engine.State.Players)
            {
                var cards = player.Resources.Values.Sum();
                if (cards < 8) GrantResources(engine, player.Id, (ResourceType.Wood, 8 - cards));
            }

            Assert.That(engine.Apply(new RollDiceCommand(engine.State.ActivePlayerId)).IsSuccess, Is.True);

            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Discarding));
            foreach (var playerId in discardOrder)
            {
                Assert.That(engine.State.CurrentDiscardPlayer, Is.EqualTo(playerId));
                Assert.That(engine.State.RequiredDiscardAmount, Is.EqualTo(4));
                var command = engine.GetLegalCommands(playerId).OfType<DiscardResourcesCommand>()
                    .First(discard => discard.Resources[ResourceType.Wood] == 4);
                Assert.That(engine.Apply(command).IsSuccess, Is.True);
                Assert.That(engine.State.GetPlayer(playerId).Resources.Values.Sum(), Is.EqualTo(4));
            }
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingBanditMove));
        }

        [Test]
        public void R_ROB_04_SevenWithDiscardsContinuesTheTurnEvenAfterAKnightPlayedBeforeRolling()
        {
            var engine = CreateEngine(5UL, new RulesConfig(99),
                new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 5UL));
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            engine.State.AddDevelopmentCard(active, DevelopmentCardType.Knight, -1);
            Assert.That(engine.Apply(new PlayKnightCommand(active)).IsSuccess, Is.True);
            // Stealing would consume the random stream and change the fixture's seven.
            Assert.That(engine.Apply(engine.GetLegalCommands(active).OfType<MoveBanditCommand>().First(move => !move.Victim.HasValue)).IsSuccess, Is.True);
            GrantResources(engine, active, (ResourceType.Wood, 8));

            var roll = engine.Apply(new RollDiceCommand(active));
            Assert.That(((DiceRolledEvent)roll.Value.First()).Total, Is.EqualTo(7));
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Discarding));
            while (engine.State.Phase == GamePhase.Discarding)
                Assert.That(engine.Apply(engine.GetLegalCommands(engine.State.CurrentDiscardPlayer).First()).IsSuccess, Is.True);
            Assert.That(engine.Apply(engine.GetLegalCommands(active).OfType<MoveBanditCommand>().First()).IsSuccess, Is.True);

            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Main), "The dice are rolled once per turn.");
            Assert.That(engine.GetLegalCommands(active).OfType<RollDiceCommand>(), Is.Empty);
        }

        [Test]
        public void R_DEV_01_OnlyOneDevelopmentCardCanBePlayedPerTurn()
        {
            var engine = CreateEngineWithPlayableCard(DevelopmentCardType.Monopoly, out var player);
            engine.State.AddDevelopmentCard(player, DevelopmentCardType.Knight, -1);

            var result = engine.Apply(new PlayMonopolyCommand(player, ResourceType.Wood));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(engine.State.HasPlayedDevelopmentCard, Is.True);
            Assert.That(engine.GetLegalCommands(player).OfType<PlayKnightCommand>(), Is.Empty);
            Assert.That(engine.Apply(new PlayKnightCommand(player)).IsFailure, Is.True);
        }

        [Test]
        public void R_DEV_02_NewDevelopmentCardsListOnlyCardsBoughtThisTurn()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            engine.State.AddDevelopmentCard(player, DevelopmentCardType.Monopoly, -1);
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            GrantResources(engine, player, (ResourceType.Ore, 1), (ResourceType.Wool, 1), (ResourceType.Grain, 1));
            var bought = engine.Apply(new BuyDevelopmentCardCommand(player));
            Assert.That(bought.IsSuccess, Is.True);
            var card = ((DevelopmentCardPurchasedEvent)bought.Value.Single()).Card!.Value;

            Assert.That(engine.State.GetPlayer(player).DevelopmentCards, Has.Count.EqualTo(2));
            Assert.That(engine.State.GetNewDevelopmentCards(player), Is.EqualTo(new[] { card }));
            Assert.Throws<NotSupportedException>(() => ((IList<DevelopmentCardType>)engine.State.GetNewDevelopmentCards(player))[0] = card);

            if (engine.State.Phase == GamePhase.Main) Assert.That(engine.Apply(new EndTurnCommand(player)).IsSuccess, Is.True);
            Assert.That(engine.State.GetNewDevelopmentCards(player), Is.Empty);
        }

        [Test]
        public void R_DEV_02_CannotPlayDevelopmentCardOnTheTurnItWasBought()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
            while (!engine.State.GetPlayer(player).DevelopmentCards.Contains(DevelopmentCardType.Knight))
            {
                GrantResources(engine, player, (ResourceType.Ore, 1), (ResourceType.Wool, 1), (ResourceType.Grain, 1));
                Assert.That(engine.Apply(new BuyDevelopmentCardCommand(player)).IsSuccess, Is.True);
            }

            Assert.That(engine.GetLegalCommands(player).OfType<PlayKnightCommand>(), Is.Empty);
            Assert.That(engine.Apply(new PlayKnightCommand(player)).IsFailure, Is.True);
        }

        [Test]
        public void R_DEV_03_KnightMovesBanditWithoutSevenDiscards()
        {
            var engine = CreateEngineWithPlayableCard(DevelopmentCardType.Knight, out var player);

            var played = engine.Apply(new PlayKnightCommand(player));

            Assert.That(played.IsSuccess, Is.True);
            Assert.That(engine.State.PlayedKnightCount, Is.EqualTo(1));
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingBanditMove));
            Assert.Throws<InvalidOperationException>(() => _ = engine.State.CurrentDiscardPlayer);
            var move = engine.GetLegalCommands(player).OfType<MoveBanditCommand>().First();
            Assert.That(engine.Apply(move).IsSuccess, Is.True);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingRoll));
        }

        [Test]
        public void R_DEV_04_RoadBuildingPlacesUpToTwoFreeConnectedRoads()
        {
            var engine = CreateEngineWithPlayableCard(DevelopmentCardType.RoadBuilding, out var player);
            var beforeWood = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood);
            var beforeBrick = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Brick);
            var beforeRoads = engine.State.GetPlayer(player).Roads.Count;

            Assert.That(engine.Apply(new PlayRoadBuildingCommand(player)).IsSuccess, Is.True);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.PlayingRoadBuilding));
            for (var count = 0; count < 2 && engine.State.Phase == GamePhase.PlayingRoadBuilding; count++)
                Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<BuildRoadCommand>().First()).IsSuccess, Is.True);

            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingRoll));
            Assert.That(engine.State.GetPlayer(player).Roads.Count, Is.EqualTo(beforeRoads + 2));
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood), Is.EqualTo(beforeWood));
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Brick), Is.EqualTo(beforeBrick));
        }

        [Test]
        public void R_DEV_05_YearOfPlentyTakesTwoAvailableResourceCards()
        {
            var engine = CreateEngineWithPlayableCard(DevelopmentCardType.YearOfPlenty, out var player);
            var before = engine.State.GetPlayer(player).Resources.ToDictionary(pair => pair.Key, pair => pair.Value);
            var command = new PlayYearOfPlentyCommand(player, ResourceType.Wood, ResourceType.Wood);

            Assert.That(engine.GetLegalCommands(player), Does.Contain(command));
            Assert.That(engine.Apply(command).IsSuccess, Is.True);
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wood), Is.EqualTo(before[ResourceType.Wood] + 2));
            Assert.That(engine.State.BankCards[ResourceType.Wood] + engine.State.Players.Sum(owner => owner.GetResourceCount(ResourceType.Wood)),
                Is.EqualTo(RulesConfig.Default.BankCardsPerResource));
        }

        [Test]
        public void R_DEV_06_MonopolyTransfersEveryOtherPlayersResourceIncludingZeroCase()
        {
            var engine = CreateEngineWithPlayableCard(DevelopmentCardType.Monopoly, out var player);
            var victim = engine.State.SeatOrder.First(other => other != player);
            GrantResources(engine, victim, (ResourceType.Wool, 3));
            var before = engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wool);
            var expected = engine.State.Players.Where(other => other.Id != player).Sum(other => other.GetResourceCount(ResourceType.Wool));

            var result = engine.Apply(new PlayMonopolyCommand(player, ResourceType.Wool));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(engine.State.GetPlayer(player).GetResourceCount(ResourceType.Wool), Is.EqualTo(before + expected));
            Assert.That(engine.State.GetPlayer(victim).GetResourceCount(ResourceType.Wool), Is.Zero);
            Assert.That(((ResourceMonopolizedEvent)result.Value.Last()).Amount, Is.EqualTo(expected));
        }

        [Test]
        public void R_DEV_07_VictoryPointCardsRemainInTheOwnersHiddenHand()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            engine.State.AddDevelopmentCard(player, DevelopmentCardType.VictoryPoint, -1);
            engine.State.AddDevelopmentCard(player, DevelopmentCardType.VictoryPoint, -1);

            Assert.That(engine.State.GetPlayer(player).HiddenVictoryPointCards, Is.EqualTo(2));
            Assert.That(engine.State.GetVictoryPoints(player), Is.EqualTo(2 + 2),
                "Two villages plus two cards: each card is worth 1 VP, whatever longest road and largest army are worth.");
            Assert.That(engine.GetLegalCommands(player).OfType<PlayKnightCommand>(), Is.Empty);
            Assert.That(engine.State.Players.Where(other => other.Id != player).All(other => other.DevelopmentCards.Count == 0), Is.True);
        }

        [Test]
        public void R_CFG_CustomCostsSuppliesThresholdAndDeckAreApplied()
        {
            var deck = new Dictionary<DevelopmentCardType, int> { [DevelopmentCardType.Knight] = 0 };
            var config = new RulesConfig(31, discardThreshold: 4,
                roadCost: new ResourceCost((ResourceType.Wood, 2), (ResourceType.Brick, 1)),
                roadPieceSupply: 3, settlementPieceSupply: 2, cityPieceSupply: 1,
                developmentCardCounts: deck, victoryPointTarget: 8, longestRoadMinimum: 4,
                largestArmyMinimumKnights: 2, specialCardVictoryPoints: 3);
            var engine = CreateEngine(20UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 20UL));
            CompleteSetup(engine);
            var player = engine.State.ActivePlayerId;
            Assert.That(engine.State.BankCards[ResourceType.Wood], Is.EqualTo(31 - engine.State.Players.Sum(owner => owner.GetResourceCount(ResourceType.Wood))));
            Assert.That(engine.State.GetPlayer(player).RoadsRemaining, Is.EqualTo(1));
            Assert.That(engine.State.DevelopmentCardCount(DevelopmentCardType.Knight), Is.Zero);
            Assert.That(config.DiscardThreshold, Is.EqualTo(4));
            Assert.That(config.VictoryPointTarget, Is.EqualTo(8));
            Assert.That(config.LongestRoadMinimum, Is.EqualTo(4));
            Assert.That(config.LargestArmyMinimumKnights, Is.EqualTo(2));
            Assert.That(config.SpecialCardVictoryPoints, Is.EqualTo(3));
        }

        [Test]
        public void R_VIC_01_LongestRoadIsAwardedAtConfiguredThresholdAndRetainedOnTie()
        {
            var config = new RulesConfig(longestRoadMinimum: 4);
            var engine = CreateEngine(29UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 29UL));
            var first = engine.State.SeatOrder[0];
            var second = engine.State.SeatOrder[1];
            var firstPath = FindRoadPath(engine.State.Topology.Edges, 4, new HashSet<BoardEdgeId>());
            var secondPath = FindRoadPath(engine.State.Topology.Edges, 4, new HashSet<BoardEdgeId>(firstPath.Select(edge => edge.Id)));
            Assert.That(firstPath.Count, Is.EqualTo(4));
            Assert.That(secondPath.Count, Is.EqualTo(4));
            foreach (var edge in firstPath) engine.State.AddRoad(first, edge.Id);
            Assert.That(engine.State.LongestRoadHolder, Is.EqualTo(first));
            foreach (var edge in secondPath) engine.State.AddRoad(second, edge.Id);

            Assert.That(engine.State.GetLongestRoadLength(first), Is.EqualTo(4));
            Assert.That(engine.State.GetLongestRoadLength(second), Is.EqualTo(4));
            Assert.That(engine.State.LongestRoadHolder, Is.EqualTo(first));
            Assert.That(engine.State.GetVictoryPoints(first), Is.EqualTo(2));
        }

        [Test]
        public void R_VIC_02_OpponentBuildingBreaksRoadAndSetsAsideAwardOnTie()
        {
            var config = new RulesConfig(longestRoadMinimum: 3);
            var engine = CreateEngine(31UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 31UL));
            var owner = engine.State.SeatOrder[0];
            var opponent = engine.State.SeatOrder[1];
            var path = FindRoadPath(engine.State.Topology.Edges, 7, new HashSet<BoardEdgeId>());
            var rivalPath = FindRoadPath(engine.State.Topology.Edges, 4, new HashSet<BoardEdgeId>(path.Select(edge => edge.Id)));
            foreach (var edge in path) engine.State.AddRoad(owner, edge.Id);
            foreach (var edge in rivalPath) engine.State.AddRoad(opponent, edge.Id);
            Assert.That(engine.State.LongestRoadHolder, Is.EqualTo(owner));
            var shared = new[] { path[2].FirstVertex, path[2].SecondVertex }
                .Intersect(new[] { path[3].FirstVertex, path[3].SecondVertex }).Single();
            engine.State.AddSettlement(opponent, shared);

            Assert.That(engine.State.GetLongestRoadLength(owner), Is.EqualTo(4));
            Assert.That(engine.State.GetLongestRoadLength(opponent), Is.EqualTo(4));
            Assert.That(engine.State.LongestRoadHolder, Is.Null);
        }

        [Test]
        public void R_VIC_03_LargestArmyUsesPerPlayerKnightCountsAndStrictLead()
        {
            var config = new RulesConfig(largestArmyMinimumKnights: 2);
            var engine = CreateEngine(37UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 37UL));
            var first = engine.State.SeatOrder[0];
            var second = engine.State.SeatOrder[1];
            engine.State.RecordKnightPlayed(first);
            Assert.That(engine.State.LargestArmyHolder, Is.Null);
            engine.State.RecordKnightPlayed(first);
            Assert.That(engine.State.LargestArmyHolder, Is.EqualTo(first));
            engine.State.RecordKnightPlayed(second);
            engine.State.RecordKnightPlayed(second);
            Assert.That(engine.State.LargestArmyHolder, Is.EqualTo(first));
            engine.State.RecordKnightPlayed(second);

            Assert.That(engine.State.LargestArmyHolder, Is.EqualTo(second));
            Assert.That(engine.State.GetPlayedKnightCount(first), Is.EqualTo(2));
            Assert.That(engine.State.GetVictoryPoints(second), Is.EqualTo(2));
        }

        [Test]
        public void R_VIC_04_05_VictoryIsDeclaredForCurrentPlayerAtTurnBoundary()
        {
            var config = new RulesConfig(victoryPointTarget: 3);
            var engine = CreateEngine(20UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 20UL));
            CompleteSetup(engine);
            var winner = engine.State.ActivePlayerId;
            Assert.That(engine.State.GetVictoryPoints(winner), Is.EqualTo(2));
            PlayUntilMain(engine, winner);
            Assert.That(engine.Apply(new EndTurnCommand(winner)).IsSuccess, Is.True);
            var next = engine.State.ActivePlayerId;
            PlayUntilMain(engine, next);
            engine.State.AddSettlement(winner, engine.State.Topology.Vertices.First(vertex =>
                !engine.State.Players.SelectMany(player => player.Settlements.Concat(player.Cities)).Contains(vertex)));
            Assert.That(engine.State.GetVictoryPoints(winner), Is.EqualTo(3));
            Assert.That(engine.State.Winner, Is.Null);

            Assert.That(engine.Apply(new EndTurnCommand(next)).IsSuccess, Is.True);
            Result<IReadOnlyList<GameEvent>> ended = default;
            while (engine.State.ActivePlayerId != winner)
            {
                var current = engine.State.ActivePlayerId;
                PlayUntilMain(engine, current);
                ended = engine.Apply(new EndTurnCommand(current));
                Assert.That(ended.IsSuccess, Is.True);
            }

            Assert.That(engine.State.Winner, Is.EqualTo(winner));
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.GameOver));
            Assert.That(ended.Value.OfType<GameWonEvent>().Single().PlayerId, Is.EqualTo(winner));
            Assert.That(engine.GetLegalCommands(winner), Is.Empty);
        }

        [Test]
        public void R_VIC_CustomScoringValuesDriveAwardsAndVictoryTarget()
        {
            var config = new RulesConfig(victoryPointTarget: 5, longestRoadMinimum: 3,
                largestArmyMinimumKnights: 1, specialCardVictoryPoints: 4);
            var engine = CreateEngine(41UL, config, new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 41UL));
            var player = engine.State.SeatOrder[0];
            foreach (var edge in FindRoadPath(engine.State.Topology.Edges, 3, new HashSet<BoardEdgeId>()))
                engine.State.AddRoad(player, edge.Id);
            engine.State.RecordKnightPlayed(player);

            Assert.That(engine.State.LongestRoadHolder, Is.EqualTo(player));
            Assert.That(engine.State.LargestArmyHolder, Is.EqualTo(player));
            Assert.That(engine.State.GetVictoryPoints(player), Is.EqualTo(8));
            Assert.That(engine.State.RulesConfig.VictoryPointTarget, Is.EqualTo(5));
        }

        [Test]
        public void R_TRD_01_02_04_DomesticTradeIsActivePostRollAndBothSidesExchangeCards()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            var target = engine.State.SeatOrder.First(player => player != active);
            var offer = new ProposeDomesticTradeCommand(active, target, ResourceType.Wood, 1, ResourceType.Brick, 1);
            Assert.That(engine.GetLegalCommands(active).OfType<ProposeDomesticTradeCommand>(), Is.Empty);
            Assert.That(engine.GetLegalCommands(target), Is.Empty);
            Assert.That(engine.Apply(new ProposeDomesticTradeCommand(target, active, ResourceType.Brick, 1, ResourceType.Wood, 1)).IsFailure, Is.True);

            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            GrantResources(engine, active, (ResourceType.Wood, 1));
            GrantResources(engine, target, (ResourceType.Brick, 1));
            Assert.That(engine.GetLegalCommands(active), Does.Contain(offer));
            Assert.That(engine.GetLegalCommands(active), Does.Not.Contain(new ProposeDomesticTradeCommand(active, target,
                ResourceType.Wood, 0, ResourceType.Brick, 1)));
            Assert.That(engine.Apply(offer).IsSuccess, Is.True);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.AwaitingTradeResponse));
            Assert.That(engine.GetLegalCommands(active), Is.Empty);
            Assert.That(engine.GetLegalCommands(target).OfType<RespondDomesticTradeCommand>().Count(), Is.EqualTo(2));

            Assert.That(engine.Apply(new RespondDomesticTradeCommand(target, true)).IsSuccess, Is.True);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(engine.State.GetPlayer(active).GetResourceCount(ResourceType.Brick), Is.GreaterThanOrEqualTo(1));
            Assert.That(engine.State.GetPlayer(target).GetResourceCount(ResourceType.Wood), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void R_TRD_05_ProposalsDependOnlyOnTheTargetsPublicHandSize()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            var target = engine.State.SeatOrder.First(player => player != active);
            GrantResources(engine, active, (ResourceType.Wood, 1));
            var other = engine.Clone();
            GrantResources(engine, target, (ResourceType.Brick, 3));
            GrantResources(other, target, (ResourceType.Ore, 3));

            Assert.That(engine.GetLegalCommands(active).OfType<ProposeDomesticTradeCommand>(),
                Is.EquivalentTo(other.GetLegalCommands(active).OfType<ProposeDomesticTradeCommand>()),
                "Legal offers must not reveal which cards a rival holds.");
            var held = engine.State.GetPlayer(target).Resources.Values.Sum();
            Assert.That(engine.GetLegalCommands(active).OfType<ProposeDomesticTradeCommand>()
                .Where(command => command.Target == target).Max(command => command.RequestedAmount), Is.EqualTo(held));
        }

        [Test]
        public void R_TRD_05_OnlyATargetHoldingTheRequestedCardsCanAccept()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            var target = engine.State.SeatOrder.First(player => player != active);
            GrantResources(engine, active, (ResourceType.Wood, 1));
            GrantResources(engine, target, (ResourceType.Brick, 2));
            var held = engine.State.GetPlayer(target).GetResourceCount(ResourceType.Ore);
            Assert.That(engine.Apply(new ProposeDomesticTradeCommand(active, target, ResourceType.Wood, 1, ResourceType.Ore, held + 1)).IsSuccess, Is.True);

            Assert.That(engine.GetLegalCommands(target), Is.EqualTo(new GameCommand[] { new RespondDomesticTradeCommand(target, false) }));
            Assert.That(engine.Apply(new RespondDomesticTradeCommand(target, true)).IsFailure, Is.True);
            Assert.That(engine.Apply(new RespondDomesticTradeCommand(target, false)).IsSuccess, Is.True);
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Main));
        }

        [Test]
        public void R_TRD_01_02_DomesticTradeMayBeRejectedWithoutChangingHands()
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            var active = engine.State.ActivePlayerId;
            Assert.That(engine.Apply(new RollDiceCommand(active)).IsSuccess, Is.True);
            var target = engine.State.SeatOrder.First(player => player != active);
            GrantResources(engine, active, (ResourceType.Wood, 1));
            GrantResources(engine, target, (ResourceType.Brick, 1));
            var beforeActive = engine.State.GetPlayer(active).Resources.ToDictionary(pair => pair.Key, pair => pair.Value);
            var beforeTarget = engine.State.GetPlayer(target).Resources.ToDictionary(pair => pair.Key, pair => pair.Value);
            Assert.That(engine.Apply(new ProposeDomesticTradeCommand(active, target, ResourceType.Wood, 1, ResourceType.Brick, 1)).IsSuccess, Is.True);

            Assert.That(engine.Apply(new RespondDomesticTradeCommand(target, false)).IsSuccess, Is.True);

            Assert.That(engine.State.GetPlayer(active).Resources, Is.EqualTo(beforeActive));
            Assert.That(engine.State.GetPlayer(target).Resources, Is.EqualTo(beforeTarget));
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Main));
        }

        private static List<BoardEdge> FindRoadPath(IReadOnlyList<BoardEdge> edges, int requiredLength, HashSet<BoardEdgeId> excluded)
        {
            foreach (var start in edges.SelectMany(edge => new[] { edge.FirstVertex, edge.SecondVertex }).Distinct())
            {
                var path = new List<BoardEdge>();
                var usedVertices = new HashSet<BoardVertexId> { start };
                if (FindRoadPathFrom(start, edges, requiredLength, excluded, path, usedVertices)) return path;
            }
            return new List<BoardEdge>();
        }

        private static bool FindRoadPathFrom(BoardVertexId vertex, IReadOnlyList<BoardEdge> edges, int requiredLength,
            HashSet<BoardEdgeId> excluded, List<BoardEdge> path, HashSet<BoardVertexId> usedVertices)
        {
            if (path.Count == requiredLength) return true;
            foreach (var edge in edges)
            {
                if (excluded.Contains(edge.Id) || path.Any(used => used.Id == edge.Id)) continue;
                BoardVertexId next;
                if (edge.FirstVertex == vertex) next = edge.SecondVertex;
                else if (edge.SecondVertex == vertex) next = edge.FirstVertex;
                else continue;
                if (!usedVertices.Add(next)) continue;
                path.Add(edge);
                if (FindRoadPathFrom(next, edges, requiredLength, excluded, path, usedVertices)) return true;
                path.RemoveAt(path.Count - 1);
                usedVertices.Remove(next);
            }
            return false;
        }

        private static void PlayUntilMain(GameEngine engine, PlayerId player)
        {
            for (var safety = 0; safety < 8 && engine.State.Phase != GamePhase.Main; safety++)
            {
                if (engine.State.Phase == GamePhase.AwaitingRoll)
                    Assert.That(engine.Apply(new RollDiceCommand(player)).IsSuccess, Is.True);
                else if (engine.State.Phase == GamePhase.Discarding)
                    Assert.That(engine.Apply(engine.GetLegalCommands(engine.State.CurrentDiscardPlayer).First()).IsSuccess, Is.True);
                else if (engine.State.Phase == GamePhase.AwaitingBanditMove)
                    Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<MoveBanditCommand>().First()).IsSuccess, Is.True);
                else Assert.Fail($"Unexpected phase while advancing to main: {engine.State.Phase}");
            }
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.Main));
        }

        private static GameEngine CreateEngine(ulong seed) => GameEngine.Create(new MatchSetup(
            seed,
            RulesConfig.Default,
            BoardLayout.CreateStandard(),
            new StarterBoardGenerator(),
            PlayerIds(4)));

        private static GameEngine CreateEngine(ulong seed, RulesConfig rules, BoardDefinition board) => GameEngine.Create(new MatchSetup(
            seed,
            rules,
            board.Layout,
            new FixedBoardGenerator(board),
            PlayerIds(4)));

        private static BoardDefinition CreateAllForestNumberTwoBoard()
        {
            var layout = BoardLayout.CreateStandard();
            var original = new StarterBoardGenerator().Generate(layout, 0UL);
            var hexes = original.Hexes.Select(hex => hex.Terrain == Terrain.Desert
                ? hex
                : new BoardHex(hex.Position, Terrain.Forest, 2));
            return new BoardDefinition(layout, hexes, original.Harbors, original.BanditPosition);
        }

        private static (ulong Seed, BoardDefinition OriginalBoard, (AxialCoord[] Hexes, int Demand) Hexes, int Roll)
            FindSingleRecipientShortageFixture(BoardLayout layout)
        {
            for (ulong seed = 0; seed < 1000; seed++)
            {
                var engine = GameEngine.Create(new MatchSetup(seed, new RulesConfig(99), layout,
                    new StarterBoardGenerator(), PlayerIds(4)));
                CompleteSetupForShortageFixture(engine);
                var rollProbe = engine.Clone();
                var roll = ((DiceRolledEvent)rollProbe.Apply(new RollDiceCommand(rollProbe.State.ActivePlayerId)).Value.First()).Total;
                if (roll != 2) continue;

                var state = engine.State;
                foreach (var player in state.Players)
                {
                    var otherSettlements = state.Players.Where(other => other.Id != player.Id).SelectMany(other => other.Settlements).ToArray();
                    var exclusive = state.Board.Layout.HexPositions.Where(position => position != state.Board.BanditPosition &&
                        player.Settlements.Any(vertex => AdjacentHexes(vertex).Contains(position)) &&
                        !otherSettlements.Any(vertex => AdjacentHexes(vertex).Contains(position))).ToArray();
                    var demand = player.Settlements.Sum(vertex => exclusive.Count(AdjacentHexes(vertex).Contains));
                    if (demand > 1)
                        return (seed, state.Board, (exclusive, demand), roll);
                }
            }
            return (0, null!, (Array.Empty<AxialCoord>(), 0), 0);
        }

        private static void CompleteSetupForShortageFixture(GameEngine engine)
        {
            var target = engine.State.SeatOrder[0];
            while (!engine.State.IsSetupComplete)
            {
                var player = engine.State.CurrentSetupPlayer;
                var legal = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().ToArray();
                var chosen = player == target
                    ? legal.OrderByDescending(command => AdjacentHexes(command.Vertex).Count(engine.State.Board.Layout.Contains))
                        .ThenBy(command => command.Vertex).First()
                    : legal.OrderBy(command => engine.State.Players.Where(owner => owner.Id == target)
                            .SelectMany(owner => owner.Settlements)
                            .SelectMany(AdjacentHexes)
                            .Intersect(AdjacentHexes(command.Vertex)).Count())
                        .ThenByDescending(command => AdjacentHexes(command.Vertex).Count(engine.State.Board.Layout.Contains))
                        .ThenBy(command => command.Vertex).First();
                Assert.That(engine.Apply(chosen).IsSuccess, Is.True);
                var road = engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First();
                Assert.That(engine.Apply(road).IsSuccess, Is.True);
            }
        }

        private static int CountProductionRecipients(GameState state, AxialCoord[] hexes) => state.Players.Count(player =>
            player.Settlements.Any(vertex => AdjacentHexes(vertex).Any(hexes.Contains)));

        private static System.Collections.Generic.IEnumerable<AxialCoord> AdjacentHexes(BoardVertexId vertex) =>
            new[] { vertex.A, vertex.B, vertex.C }.Distinct();

        private static BoardDefinition CreateSelectiveWoodBoard(BoardLayout layout, BoardDefinition original, AxialCoord[] woodHexes)
        {
            var selected = new System.Collections.Generic.HashSet<AxialCoord>(woodHexes);
            var hexes = original.Hexes.Select(hex => hex.Terrain == Terrain.Desert
                ? hex
                : selected.Contains(hex.Position)
                    ? new BoardHex(hex.Position, Terrain.Forest, 2)
                    : new BoardHex(hex.Position, Terrain.Fields, 3));
            return new BoardDefinition(layout, hexes, original.Harbors, original.BanditPosition);
        }

        private static PlayerId[] PlayerIds(int count) => Enumerable.Range(0, count).Select(value => new PlayerId(value)).ToArray();

        private static void GrantResources(GameEngine engine, PlayerId player, params (ResourceType Resource, int Amount)[] resources)
        {
            foreach (var item in resources)
            {
                Assert.That(engine.State.BankCards[item.Resource], Is.GreaterThanOrEqualTo(item.Amount));
                engine.State.RemoveFromBank(item.Resource, item.Amount);
                engine.State.AddResource(player, item.Resource, item.Amount);
            }
        }

        private static void GrantAvailableResources(GameEngine engine, PlayerId player)
        {
            foreach (var resource in Enum.GetValues(typeof(ResourceType)).Cast<ResourceType>())
            {
                var amount = engine.State.BankCards[resource];
                if (amount == 0) continue;
                engine.State.RemoveFromBank(resource, amount);
                engine.State.AddResource(player, resource, amount);
            }
        }

        private static GameEngine CreateEngineWithPlayableCard(DevelopmentCardType card, out PlayerId player)
        {
            var engine = CreateEngine(20UL);
            CompleteSetup(engine);
            player = engine.State.ActivePlayerId;
            engine.State.AddDevelopmentCard(player, card, -1);
            return engine;
        }

        private static (GameEngine Engine, PlayerId Player) CreateEngineClaimingHarbor(ulong seed, HarborType type, ResourceType? resource)
        {
            var layout = BoardLayout.CreateStandard();
            var players = PlayerIds(2);
            var engine = GameEngine.Create(new MatchSetup(seed, RulesConfig.Default, layout,
                new StarterBoardGenerator(), players, players));
            var harbor = engine.State.Board.Harbors.First(item => item.Type == type && item.Resource == resource);
            var harborEdge = engine.State.Topology.Edges.Single(edge => edge.Id == harbor.Slot);
            var player = engine.State.CurrentSetupPlayer;
            var vertex = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>()
                .Select(command => command.Vertex)
                .First(candidate => candidate == harborEdge.FirstVertex || candidate == harborEdge.SecondVertex);
            Assert.That(engine.Apply(new PlaceSetupSettlementCommand(player, vertex)).IsSuccess, Is.True);
            Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First()).IsSuccess, Is.True);
            CompleteSetup(engine);
            return (engine, player);
        }

        private static (GameEngine Engine, PlayerId Player, ResourceType Resource) CreateEngineClaimingSpecificHarbor(ulong seed)
        {
            var layout = BoardLayout.CreateStandard();
            var players = PlayerIds(2);
            var engine = GameEngine.Create(new MatchSetup(seed, RulesConfig.Default, layout,
                new StarterBoardGenerator(), players, players));
            var harbor = engine.State.Board.Harbors.First(item => item.Type == HarborType.Specific);
            var harborEdge = engine.State.Topology.Edges.Single(edge => edge.Id == harbor.Slot);
            var player = engine.State.CurrentSetupPlayer;
            var vertex = engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>()
                .Select(command => command.Vertex)
                .First(candidate => candidate == harborEdge.FirstVertex || candidate == harborEdge.SecondVertex);
            Assert.That(engine.Apply(new PlaceSetupSettlementCommand(player, vertex)).IsSuccess, Is.True);
            Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First()).IsSuccess, Is.True);
            CompleteSetup(engine);
            return (engine, player, harbor.Resource!.Value);
        }

        private static void CompleteSetup(GameEngine engine)
        {
            while (!engine.State.IsSetupComplete)
            {
                var player = engine.State.CurrentSetupPlayer;
                Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupSettlementCommand>().First()).IsSuccess, Is.True);
                Assert.That(engine.Apply(engine.GetLegalCommands(player).OfType<PlaceSetupRoadCommand>().First()).IsSuccess, Is.True);
            }
        }

        private sealed class FixedBoardGenerator : IBoardGenerator
        {
            private readonly BoardDefinition _board;
            public FixedBoardGenerator(BoardDefinition board) => _board = board;
            public BoardDefinition Generate(BoardLayout layout, ulong seed) => _board;
        }
    }
}
