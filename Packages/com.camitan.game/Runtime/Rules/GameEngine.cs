using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Foundation.Randomness;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    public sealed class GameEngine
    {
        private const ulong SeatOrderSeedSalt = 0xD1B54A32D192ED03UL;
        private const ulong DiceSeedSalt = 0x94D049BB133111EBUL;
        private const int DiceCount = 2;
        private const int DiceSides = 6;
        private DeterministicRandom _random;

        private GameEngine(GameState state, DeterministicRandom random)
        {
            State = state;
            _random = random;
        }

        public GameState State { get; }

        public static GameEngine Create(MatchSetup setup)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            var board = setup.BoardGenerator.Generate(setup.BoardLayout, setup.Seed);
            var seatOrder = setup.ExplicitSeatOrder?.ToArray() ?? CreateSeatOrder(setup.Players, setup.Seed);
            var state = new GameState(board, setup.RulesConfig, seatOrder);
            return new GameEngine(state, new DeterministicRandom(setup.Seed ^ DiceSeedSalt));
        }

        public GameEngine Clone() => new GameEngine(State.Clone(), _random);

        public IReadOnlyList<GameCommand> GetLegalCommands(PlayerId player)
        {
            if (State.Phase == GamePhase.GameOver) return Array.Empty<GameCommand>();
            if (State.Phase == GamePhase.Setup)
            {
                if (player != State.CurrentSetupPlayer) return Array.Empty<GameCommand>();
                return State.HasPendingSetupVertex
                    ? GetLegalSetupRoads(player)
                    : GetLegalSetupSettlements(player);
            }

            if (State.Phase == GamePhase.Discarding)
                return player == State.CurrentDiscardPlayer ? GetLegalDiscards(player) : Array.Empty<GameCommand>();
            if (State.Phase == GamePhase.AwaitingBanditMove)
                return player == State.ActivePlayerId ? GetLegalBanditMoves(player) : Array.Empty<GameCommand>();
            if (State.Phase == GamePhase.AwaitingTradeResponse)
                return GetLegalTradeResponses(player);
            if (State.Phase == GamePhase.ChoosingTradePartner) return GetLegalTradeClosings(player);
            if (State.Phase == GamePhase.PlayingRoadBuilding)
                return player == State.ActivePlayerId ? GetLegalFreeRoadCommands(player) : Array.Empty<GameCommand>();

            if (player != State.ActivePlayerId) return Array.Empty<GameCommand>();
            if (State.Phase == GamePhase.AwaitingRoll)
            {
                var commands = new List<GameCommand> { new RollDiceCommand(player) };
                AddPlayableDevelopmentCommands(player, commands);
                return Array.AsReadOnly(commands.ToArray());
            }
            return GetLegalMainCommands(player);
        }

        public Result<IReadOnlyList<GameEvent>> Apply(GameCommand command)
        {
            if (command == null) return Result<IReadOnlyList<GameEvent>>.Failure("A command is required.");
            if (!GetLegalCommands(command.PlayerId).Contains(command))
                return Result<IReadOnlyList<GameEvent>>.Failure("The command is not legal in the current game state.");

            Result<IReadOnlyList<GameEvent>> result;
            if (command is PlaceSetupSettlementCommand settlement) result = PlaceSetupSettlement(settlement);
            else if (command is PlaceSetupRoadCommand road) result = PlaceSetupRoad(road);
            else if (command is RollDiceCommand roll) result = RollDice(roll);
            else if (command is EndTurnCommand end) result = EndTurn(end);
            else if (command is BuildRoadCommand buildRoad) result = BuildRoad(buildRoad);
            else if (command is BuildSettlementCommand buildSettlement) result = BuildSettlement(buildSettlement);
            else if (command is UpgradeSettlementToCityCommand upgradeCity) result = UpgradeToCity(upgradeCity);
            else if (command is BuyDevelopmentCardCommand buyCard) result = BuyDevelopmentCard(buyCard);
            else if (command is MaritimeTradeCommand maritimeTrade) result = MaritimeTrade(maritimeTrade);
            else if (command is DiscardResourcesCommand discard) result = DiscardResources(discard);
            else if (command is MoveBanditCommand moveBandit) result = MoveBandit(moveBandit);
            else if (command is PlayKnightCommand knight) result = PlayKnight(knight);
            else if (command is PlayRoadBuildingCommand roadBuilding) result = PlayRoadBuilding(roadBuilding);
            else if (command is PlayYearOfPlentyCommand plenty) result = PlayYearOfPlenty(plenty);
            else if (command is PlayMonopolyCommand monopoly) result = PlayMonopoly(monopoly);
            else if (command is ProposeDomesticTradeCommand proposeTrade) result = ProposeDomesticTrade(proposeTrade);
            else if (command is ProposeOpenTradeCommand openTrade) result = ProposeOpenTrade(openTrade);
            else if (command is CloseOpenTradeCommand closeTrade) result = CloseOpenTrade(closeTrade);
            else if (command is RespondDomesticTradeCommand respondTrade) result = RespondDomesticTrade(respondTrade);
            else return Result<IReadOnlyList<GameEvent>>.Failure("The command type is not supported.");

            if (!result.IsSuccess || command is PlaceSetupSettlementCommand || command is PlaceSetupRoadCommand || State.Phase == GamePhase.GameOver)
                return result;
            var winner = command is EndTurnCommand ? State.ActivePlayerId : command.PlayerId;
            if (command is EndTurnCommand || command.PlayerId == State.ActivePlayerId)
            {
                if (State.GetVictoryPoints(winner) >= State.RulesConfig.VictoryPointTarget)
                {
                    State.SetWinner(winner);
                    return Result<IReadOnlyList<GameEvent>>.Success(Array.AsReadOnly(result.Value.Concat(new GameEvent[]
                    {
                        new GameWonEvent(winner, State.GetVictoryPoints(winner), State.GetPlayer(winner).HiddenVictoryPointCards)
                    }).ToArray()));
                }
            }
            return result;
        }

        private IReadOnlyList<GameCommand> GetLegalMainCommands(PlayerId player)
        {
            var commands = new List<GameCommand> { new EndTurnCommand(player) };
            var state = State.GetPlayer(player);
            if (state.RoadsRemaining > 0 && HasResources(player, State.RulesConfig.RoadCost))
                foreach (var edge in State.Topology.Edges)
                    if (IsRoadPositionLegal(player, edge)) commands.Add(new BuildRoadCommand(player, edge.Id));

            if (state.SettlementsRemaining > 0 && HasResources(player, State.RulesConfig.SettlementCost))
                foreach (var vertex in State.Topology.Vertices)
                    if (IsSettlementPositionLegal(vertex) && IsConnectedToPlayerRoad(player, vertex))
                        commands.Add(new BuildSettlementCommand(player, vertex));

            if (state.CitiesRemaining > 0 && HasResources(player, State.RulesConfig.CityCost))
                foreach (var vertex in state.Settlements) commands.Add(new UpgradeSettlementToCityCommand(player, vertex));

            if (State.DevelopmentCardsRemaining > 0 && HasResources(player, State.RulesConfig.DevelopmentCardCost))
                commands.Add(new BuyDevelopmentCardCommand(player));

            foreach (var give in GameResources.All)
                foreach (var receive in GameResources.All)
                    if (give != receive && CanMaritimeTrade(player, give, receive, out _))
                        commands.Add(new MaritimeTradeCommand(player, give, receive));
            AddDomesticTradeCommands(player, commands);
            AddOpenTradeCommands(player, commands);
            AddPlayableDevelopmentCommands(player, commands);
            return Array.AsReadOnly(commands.ToArray());
        }

        private IReadOnlyList<GameCommand> GetLegalTradeResponses(PlayerId player)
        {
            var open = State.PendingOpenTrade;
            if (open != null && open.Proposer == player) return GetLegalTradeClosings(player);
            var offer = open != null && open.IsWaitingFor(player) ? open.For(player) : State.PendingDomesticTrade;
            if (offer == null || offer.Target != player) return Array.Empty<GameCommand>();
            var commands = new List<GameCommand> { new RespondDomesticTradeCommand(player, false) };
            if (State.GetPlayer(player).GetResourceCount(offer.RequestedResource) >= offer.RequestedAmount)
                commands.Add(new RespondDomesticTradeCommand(player, true));
            return Array.AsReadOnly(commands.ToArray());
        }

        /// <summary>The proposer may settle with anyone who accepted so far, or withdraw the offer.</summary>
        private IReadOnlyList<GameCommand> GetLegalTradeClosings(PlayerId player)
        {
            var open = State.PendingOpenTrade;
            if (open == null || open.Proposer != player) return Array.Empty<GameCommand>();
            var commands = new List<GameCommand> { new CloseOpenTradeCommand(player, null) };
            foreach (var answer in open.Answers)
                if (answer.Accepted == true) commands.Add(new CloseOpenTradeCommand(player, answer.Player));
            return Array.AsReadOnly(commands.ToArray());
        }

        /// <summary>Offers are bounded by the target's public hand size only, so the list never reveals which cards it holds.</summary>
        private void AddDomesticTradeCommands(PlayerId player, List<GameCommand> commands)
        {
            var proposer = State.GetPlayer(player);
            foreach (var target in State.Players.Where(candidate => candidate.Id != player))
            {
                var targetHandSize = target.Resources.Values.Sum();
                foreach (var offered in GameResources.All)
                    for (var offeredAmount = 1; offeredAmount <= proposer.GetResourceCount(offered); offeredAmount++)
                        foreach (var requested in GameResources.All)
                        {
                            if (requested == offered) continue;
                            for (var requestedAmount = 1; requestedAmount <= targetHandSize; requestedAmount++)
                                commands.Add(new ProposeDomesticTradeCommand(player, target.Id, offered, offeredAmount, requested, requestedAmount));
                        }
            }
        }

        /// <summary>An offer to everyone may ask for as many cards as the largest public hand holds; smaller hands decline.</summary>
        private void AddOpenTradeCommands(PlayerId player, List<GameCommand> commands)
        {
            var others = State.Players.Where(candidate => candidate.Id != player).ToArray();
            if (others.Length < 2) return;
            var proposer = State.GetPlayer(player);
            var largestHand = others.Max(other => other.Resources.Values.Sum());
            foreach (var offered in GameResources.All)
                for (var offeredAmount = 1; offeredAmount <= proposer.GetResourceCount(offered); offeredAmount++)
                    foreach (var requested in GameResources.All)
                        if (requested != offered)
                            for (var requestedAmount = 1; requestedAmount <= largestHand; requestedAmount++)
                                commands.Add(new ProposeOpenTradeCommand(player, offered, offeredAmount, requested, requestedAmount));
        }

        private void AddPlayableDevelopmentCommands(PlayerId player, List<GameCommand> commands)
        {
            if (State.HasPlayedDevelopmentCard) return;
            if (State.HasPlayableDevelopmentCard(player, DevelopmentCardType.Knight)) commands.Add(new PlayKnightCommand(player));
            if (State.HasPlayableDevelopmentCard(player, DevelopmentCardType.RoadBuilding) &&
                State.GetPlayer(player).RoadsRemaining > 0 && State.Topology.Edges.Any(edge => IsRoadPositionLegal(player, edge)))
                commands.Add(new PlayRoadBuildingCommand(player));
            if (State.HasPlayableDevelopmentCard(player, DevelopmentCardType.Monopoly))
                foreach (var resource in GameResources.All) commands.Add(new PlayMonopolyCommand(player, resource));
            if (State.HasPlayableDevelopmentCard(player, DevelopmentCardType.YearOfPlenty))
                foreach (var first in GameResources.All)
                    foreach (var second in GameResources.All)
                        if (State.BankCards[first] >= 1 + (first == second ? 1 : 0) && State.BankCards[second] > 0)
                            commands.Add(new PlayYearOfPlentyCommand(player, first, second));
        }

        private IReadOnlyList<GameCommand> GetLegalFreeRoadCommands(PlayerId player)
        {
            var commands = new List<GameCommand>();
            if (State.GetPlayer(player).RoadsRemaining > 0)
                foreach (var edge in State.Topology.Edges)
                    if (IsRoadPositionLegal(player, edge)) commands.Add(new BuildRoadCommand(player, edge.Id));
            return Array.AsReadOnly(commands.ToArray());
        }

        private bool IsRoadPositionLegal(PlayerId player, BoardEdge edge)
        {
            if (State.Players.Any(owner => owner.Roads.Contains(edge.Id))) return false;
            var blockedVertices = State.Players.Where(owner => owner.Id != player)
                .SelectMany(owner => owner.Settlements.Concat(owner.Cities)).ToArray();
            return CanConnectRoadAt(player, edge.FirstVertex, blockedVertices) || CanConnectRoadAt(player, edge.SecondVertex, blockedVertices);
        }

        private bool CanConnectRoadAt(PlayerId player, BoardVertexId vertex, IReadOnlyCollection<BoardVertexId> blockedVertices)
        {
            var owner = State.GetPlayer(player);
            if (owner.Settlements.Contains(vertex) || owner.Cities.Contains(vertex)) return true;
            if (blockedVertices.Contains(vertex)) return false;
            return owner.Roads.Any(roadId => State.Topology.Edges.Any(edge => edge.Id == roadId &&
                (edge.FirstVertex == vertex || edge.SecondVertex == vertex)));
        }

        private bool IsConnectedToPlayerRoad(PlayerId player, BoardVertexId vertex)
        {
            var owner = State.GetPlayer(player);
            return owner.Roads.Any(roadId => State.Topology.Edges.Any(edge => edge.Id == roadId &&
                (edge.FirstVertex == vertex || edge.SecondVertex == vertex)));
        }

        private bool HasResources(PlayerId player, params (ResourceType Resource, int Amount)[] cost)
        {
            var state = State.GetPlayer(player);
            foreach (var item in cost)
                if (state.GetResourceCount(item.Resource) < item.Amount) return false;
            return true;
        }

        private bool HasResources(PlayerId player, ResourceCost cost)
        {
            var state = State.GetPlayer(player);
            return cost.Amounts.All(item => state.GetResourceCount(item.Key) >= item.Value);
        }

        private static IReadOnlyList<PlayerId> CreateSeatOrder(IReadOnlyList<PlayerId> players, ulong seed)
        {
            var order = players.ToArray();
            var random = new DeterministicRandom(seed ^ SeatOrderSeedSalt);
            for (var index = order.Length - 1; index > 0; index--)
            {
                var swap = random.NextInt(index + 1);
                (order[index], order[swap]) = (order[swap], order[index]);
            }
            return Array.AsReadOnly(order);
        }

        private IReadOnlyList<GameCommand> GetLegalSetupSettlements(PlayerId player)
        {
            var commands = new List<GameCommand>();
            foreach (var vertex in State.Topology.Vertices)
                if (IsSettlementPositionLegal(vertex)) commands.Add(new PlaceSetupSettlementCommand(player, vertex));
            return Array.AsReadOnly(commands.ToArray());
        }

        private IReadOnlyList<GameCommand> GetLegalSetupRoads(PlayerId player)
        {
            var commands = new List<GameCommand>();
            foreach (var edge in State.Topology.Edges)
            {
                if (edge.FirstVertex != State.PendingSetupVertex && edge.SecondVertex != State.PendingSetupVertex) continue;
                if (State.Players.Any(owner => owner.Roads.Contains(edge.Id))) continue;
                commands.Add(new PlaceSetupRoadCommand(player, edge.Id));
            }
            return Array.AsReadOnly(commands.ToArray());
        }

        private bool IsSettlementPositionLegal(BoardVertexId candidate)
        {
            foreach (var player in State.Players)
            {
                foreach (var existing in player.Settlements)
                {
                    if (existing == candidate) return false;
                    if (State.Topology.Edges.Any(edge =>
                        (edge.FirstVertex == candidate && edge.SecondVertex == existing) ||
                        (edge.SecondVertex == candidate && edge.FirstVertex == existing))) return false;
                }
                foreach (var existing in player.Cities)
                    if (existing == candidate || State.Topology.Edges.Any(edge =>
                        (edge.FirstVertex == candidate && edge.SecondVertex == existing) ||
                        (edge.SecondVertex == candidate && edge.FirstVertex == existing))) return false;
            }
            return true;
        }

        private Result<IReadOnlyList<GameEvent>> PlaceSetupSettlement(PlaceSetupSettlementCommand command)
        {
            var player = State.GetPlayer(command.PlayerId);
            State.AddSettlement(command.PlayerId, command.Vertex);
            State.SetPendingSetupVertex(command.Vertex);
            var events = new List<GameEvent>
            {
                new SetupSettlementPlacedEvent(command.PlayerId, command.Vertex, State.SetupRound, State.SetupSeatIndex)
            };

            if (State.SetupRound == 1 && player.Settlements.Count == 2)
                events.Add(GrantStartingResources(command.PlayerId, command.Vertex));
            return Success(events);
        }

        private StartingResourcesGrantedEvent GrantStartingResources(PlayerId player, BoardVertexId vertex)
        {
            var grants = new Dictionary<ResourceType, int>();
            foreach (var position in AdjacentHexPositions(vertex))
            {
                var hex = State.Board[position];
                if (hex.Terrain == Terrain.Desert) continue;
                var resource = GameResources.FromTerrain(hex.Terrain);
                grants.TryGetValue(resource, out var current);
                grants[resource] = current + 1;
            }

            var granted = new List<ResourceGrant>();
            foreach (var resource in GameResources.All)
            {
                if (!grants.TryGetValue(resource, out var requested)) continue;
                var amount = Math.Min(requested, State.BankCards[resource]);
                if (amount == 0) continue;
                State.RemoveFromBank(resource, amount);
                State.AddResource(player, resource, amount);
                granted.Add(new ResourceGrant(resource, amount));
            }
            return new StartingResourcesGrantedEvent(player, granted);
        }

        private Result<IReadOnlyList<GameEvent>> PlaceSetupRoad(PlaceSetupRoadCommand command)
        {
            State.AddRoad(command.PlayerId, command.Edge);
            State.ClearPendingSetupVertex();
            var events = new List<GameEvent>
            {
                new SetupRoadPlacedEvent(command.PlayerId, command.Edge, State.SetupRound, State.SetupSeatIndex)
            };

            if (State.SetupRound == 0)
            {
                if (State.SetupSeatIndex + 1 < State.SeatOrder.Count)
                    State.SetSetupPosition(0, State.SetupSeatIndex + 1);
                else
                    State.SetSetupPosition(1, 0);
            }
            else if (State.SetupSeatIndex + 1 < State.SeatOrder.Count)
            {
                State.SetSetupPosition(1, State.SetupSeatIndex + 1);
            }
            else
            {
                State.CompleteSetup();
                events.Add(new SetupCompletedEvent(State.ActivePlayerId));
            }
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> RollDice(RollDiceCommand command)
        {
            var dice = new int[DiceCount];
            var total = 0;
            for (var index = 0; index < dice.Length; index++)
            {
                dice[index] = _random.NextInt(1, DiceSides + 1);
                total += dice[index];
            }

            var events = new List<GameEvent> { new DiceRolledEvent(command.PlayerId, dice) };
            if (total == 7)
            {
                var required = State.SeatOrder.Where(player => State.GetPlayer(player).Resources.Values.Sum() > State.RulesConfig.DiscardThreshold).ToArray();
                State.BeginSevenResolution(required);
                if (required.Length > 0) SetCurrentDiscardAmount();
            }
            else
            {
                events.AddRange(ResolveProduction(total));
                State.EnterMainPhase();
            }
            return Success(events);
        }

        private IReadOnlyList<GameCommand> GetLegalDiscards(PlayerId player)
        {
            var commands = new List<GameCommand>();
            var resources = GameResources.All;
            var choice = new Dictionary<ResourceType, int>();
            AddDiscardChoices(0, State.RequiredDiscardAmount, player, resources, choice, commands);
            return Array.AsReadOnly(commands.ToArray());
        }

        private void AddDiscardChoices(int index, int remaining, PlayerId player, ResourceType[] resources,
            Dictionary<ResourceType, int> choice, List<GameCommand> commands)
        {
            if (index == resources.Length)
            {
                if (remaining == 0) commands.Add(new DiscardResourcesCommand(player, choice));
                return;
            }
            var resource = resources[index];
            var max = Math.Min(remaining, State.GetPlayer(player).GetResourceCount(resource));
            for (var amount = 0; amount <= max; amount++)
            {
                choice[resource] = amount;
                AddDiscardChoices(index + 1, remaining - amount, player, resources, choice, commands);
            }
            choice.Remove(resource);
        }

        private IReadOnlyList<GameCommand> GetLegalBanditMoves(PlayerId player)
        {
            var commands = new List<GameCommand>();
            foreach (var target in State.Board.Layout.HexPositions)
            {
                if (target == State.Board.BanditPosition) continue;
                var victims = GetEligibleVictims(target);
                if (victims.Length == 0) commands.Add(new MoveBanditCommand(player, target, null));
                else foreach (var victim in victims) commands.Add(new MoveBanditCommand(player, target, victim));
            }
            return Array.AsReadOnly(commands.ToArray());
        }

        private PlayerId[] GetEligibleVictims(Camitan.Foundation.Geometry.AxialCoord target) =>
            State.SeatOrder.Where(player => player != State.ActivePlayerId &&
                State.GetPlayer(player).Resources.Values.Sum() > 0 &&
                State.GetPlayer(player).Settlements.Concat(State.GetPlayer(player).Cities)
                    .Any(vertex => AdjacentHexPositions(vertex).Contains(target))).ToArray();

        private IEnumerable<GameEvent> ResolveProduction(int number)
        {
            var demand = State.SeatOrder.ToDictionary(player => player, _ => new Dictionary<ResourceType, int>());
            foreach (var hex in State.Board.Hexes)
            {
                if (hex.NumberToken != number || hex.Position == State.Board.BanditPosition) continue;
                var resource = GameResources.FromTerrain(hex.Terrain);
                foreach (var player in State.SeatOrder)
                {
                    var settlements = State.GetPlayer(player).Settlements;
                    var count = settlements.Count(vertex => AdjacentHexPositions(vertex).Contains(hex.Position));
                    count += 2 * State.GetPlayer(player).Cities.Count(vertex => AdjacentHexPositions(vertex).Contains(hex.Position));
                    if (count == 0) continue;
                    demand[player].TryGetValue(resource, out var current);
                    demand[player][resource] = current + count;
                }
            }

            foreach (var resource in GameResources.All)
            {
                var affectedPlayers = State.SeatOrder.Where(player => demand[player].TryGetValue(resource, out var amount) && amount > 0).ToArray();
                if (affectedPlayers.Length == 0) continue;
                var totalDemand = affectedPlayers.Sum(player => demand[player][resource]);
                var available = State.BankCards[resource];
                if (available < totalDemand && affectedPlayers.Length != 1) continue;

                foreach (var player in affectedPlayers)
                {
                    var requested = demand[player][resource];
                    var amount = available >= totalDemand ? requested : Math.Min(requested, available);
                    if (amount == 0) continue;
                    State.RemoveFromBank(resource, amount);
                    State.AddResource(player, resource, amount);
                    available -= amount;
                    // Attribute only actual grants, including partial bank payouts, in stable board order.
                    var sources = new List<TileResourceGrant>();
                    var remaining = amount;
                    foreach (var hex in State.Board.Hexes.OrderBy(tile => tile.Position))
                    {
                        if (remaining == 0) break;
                        if (hex.NumberToken != number || hex.Position == State.Board.BanditPosition ||
                            GameResources.FromTerrain(hex.Terrain) != resource) continue;
                        var owner = State.GetPlayer(player);
                        var quantity = owner.Settlements.Count(vertex => AdjacentHexPositions(vertex).Contains(hex.Position))
                            + 2 * owner.Cities.Count(vertex => AdjacentHexPositions(vertex).Contains(hex.Position));
                        quantity = Math.Min(quantity, remaining);
                        if (quantity == 0) continue;
                        sources.Add(new TileResourceGrant(hex.Position, quantity));
                        remaining -= quantity;
                    }
                    yield return new ResourceProducedEvent(player, resource, amount, sources);
                }
            }
        }

        private IEnumerable<Camitan.Foundation.Geometry.AxialCoord> AdjacentHexPositions(BoardVertexId vertex)
        {
            var positions = new[] { vertex.A, vertex.B, vertex.C };
            Array.Sort(positions);
            return positions.Where(State.Board.Layout.Contains).Distinct();
        }

        private Result<IReadOnlyList<GameEvent>> EndTurn(EndTurnCommand command)
        {
            var currentIndex = IndexOf(State.SeatOrder, command.PlayerId);
            var nextPlayer = State.SeatOrder[(currentIndex + 1) % State.SeatOrder.Count];
            State.EndTurn(nextPlayer);
            return Success(new GameEvent[] { new TurnEndedEvent(command.PlayerId, nextPlayer) });
        }

        private Result<IReadOnlyList<GameEvent>> DiscardResources(DiscardResourcesCommand command)
        {
            foreach (var pair in command.Resources)
            {
                if (pair.Value == 0) continue;
                State.RemoveResource(command.PlayerId, pair.Key, pair.Value);
                State.AddToBank(pair.Key, pair.Value);
            }
            State.CompleteDiscard();
            if (State.Phase == GamePhase.Discarding) SetCurrentDiscardAmount();
            return Success(new GameEvent[] { new ResourcesDiscardedEvent(command.PlayerId, command.Resources) });
        }

        private void SetCurrentDiscardAmount()
        {
            var held = State.GetPlayer(State.CurrentDiscardPlayer).Resources.Values.Sum();
            State.SetRequiredDiscardAmount(held / 2);
        }

        private Result<IReadOnlyList<GameEvent>> MoveBandit(MoveBanditCommand command)
        {
            var events = new List<GameEvent> { new BanditMovedEvent(command.PlayerId, command.Target) };
            State.MoveBandit(command.Target);
            if (command.Victim.HasValue)
            {
                var victim = command.Victim.Value;
                var victimState = State.GetPlayer(victim);
                var cardIndex = _random.NextInt(victimState.Resources.Values.Sum());
                foreach (var resource in GameResources.All)
                {
                    var count = victimState.GetResourceCount(resource);
                    if (cardIndex < count)
                    {
                        State.RemoveResource(victim, resource, 1);
                        State.AddResource(command.PlayerId, resource, 1);
                        events.Add(new ResourceStolenEvent(command.PlayerId, victim, resource));
                        break;
                    }
                    cardIndex -= count;
                }
            }
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> PlayKnight(PlayKnightCommand command)
        {
            State.ConsumeDevelopmentCard(command.PlayerId, DevelopmentCardType.Knight);
            State.MarkDevelopmentCardPlayed();
            State.RecordKnightPlayed(command.PlayerId);
            var returnPhase = State.Phase;
            State.BeginBanditMove(returnPhase);
            return Success(new GameEvent[] { new DevelopmentCardPlayedEvent(command.PlayerId, DevelopmentCardType.Knight) });
        }

        private Result<IReadOnlyList<GameEvent>> PlayRoadBuilding(PlayRoadBuildingCommand command)
        {
            State.ConsumeDevelopmentCard(command.PlayerId, DevelopmentCardType.RoadBuilding);
            State.MarkDevelopmentCardPlayed();
            State.BeginRoadBuilding(State.Phase);
            var events = new List<GameEvent> { new DevelopmentCardPlayedEvent(command.PlayerId, DevelopmentCardType.RoadBuilding) };
            if (GetLegalFreeRoadCommands(command.PlayerId).Count == 0)
            {
                State.FinishRoadBuilding();
                events.Add(new RoadBuildingFinishedEvent(command.PlayerId, 0));
            }
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> PlayYearOfPlenty(PlayYearOfPlentyCommand command)
        {
            State.ConsumeDevelopmentCard(command.PlayerId, DevelopmentCardType.YearOfPlenty);
            State.MarkDevelopmentCardPlayed();
            var grants = new Dictionary<ResourceType, int>();
            grants[command.First] = 1;
            grants.TryGetValue(command.Second, out var existing);
            grants[command.Second] = existing + 1;
            var events = new List<GameEvent> { new DevelopmentCardPlayedEvent(command.PlayerId, DevelopmentCardType.YearOfPlenty) };
            var taken = new List<ResourceGrant>();
            foreach (var pair in grants.OrderBy(pair => pair.Key))
            {
                State.RemoveFromBank(pair.Key, pair.Value);
                State.AddResource(command.PlayerId, pair.Key, pair.Value);
                taken.Add(new ResourceGrant(pair.Key, pair.Value));
            }
            events.Add(new ResourcesTakenEvent(command.PlayerId, taken));
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> PlayMonopoly(PlayMonopolyCommand command)
        {
            State.ConsumeDevelopmentCard(command.PlayerId, DevelopmentCardType.Monopoly);
            State.MarkDevelopmentCardPlayed();
            var total = 0;
            foreach (var other in State.Players.Where(player => player.Id != command.PlayerId))
            {
                var amount = other.GetResourceCount(command.Resource);
                if (amount == 0) continue;
                State.RemoveResource(other.Id, command.Resource, amount);
                State.AddResource(command.PlayerId, command.Resource, amount);
                total += amount;
            }
            return Success(new GameEvent[]
            {
                new DevelopmentCardPlayedEvent(command.PlayerId, DevelopmentCardType.Monopoly),
                new ResourceMonopolizedEvent(command.PlayerId, command.Resource, total)
            });
        }

        private Result<IReadOnlyList<GameEvent>> ProposeDomesticTrade(ProposeDomesticTradeCommand command)
        {
            var offer = new DomesticTradeOffer(command.PlayerId, command.Target, command.OfferedResource, command.OfferedAmount,
                command.RequestedResource, command.RequestedAmount);
            State.BeginDomesticTrade(offer);
            return Success(new GameEvent[] { new DomesticTradeProposedEvent(offer) });
        }

        private Result<IReadOnlyList<GameEvent>> RespondDomesticTrade(RespondDomesticTradeCommand command)
        {
            if (State.PendingOpenTrade != null) return AnswerOpenTrade(State.PendingOpenTrade, command);
            var offer = State.PendingDomesticTrade!;
            if (command.Accept) ExchangeCards(offer);
            State.CompleteDomesticTrade();
            var events = new List<GameEvent> { new DomesticTradeResolvedEvent(offer, command.Accept) };
            if (command.Accept) events.Add(new DomesticTradeCompletedEvent(offer));
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> ProposeOpenTrade(ProposeOpenTradeCommand command)
        {
            var offer = new OpenTradeOffer(command.PlayerId, command.OfferedResource, command.OfferedAmount, command.RequestedResource,
                command.RequestedAmount, State.SeatOrder.Where(player => player != command.PlayerId));
            State.SetOpenTrade(offer);
            return Success(new GameEvent[] { new OpenTradeProposedEvent(offer) });
        }

        private Result<IReadOnlyList<GameEvent>> AnswerOpenTrade(OpenTradeOffer offer, RespondDomesticTradeCommand command)
        {
            var answered = offer.WithAnswer(command.PlayerId, command.Accept);
            State.SetOpenTrade(answered);
            var events = new List<GameEvent> { new OpenTradeAnsweredEvent(command.PlayerId, command.Accept) };
            if (answered.Answers.All(answer => answer.Accepted == false))
            {
                State.CloseOpenTrade();
                events.Add(new OpenTradeClosedEvent(offer.Proposer, null, true));
            }
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> CloseOpenTrade(CloseOpenTradeCommand command)
        {
            var open = State.PendingOpenTrade!;
            State.CloseOpenTrade();
            var events = new List<GameEvent> { new OpenTradeClosedEvent(open.Proposer, command.Partner, false) };
            if (command.Partner.HasValue)
            {
                var offer = open.For(command.Partner.Value);
                ExchangeCards(offer);
                events.Add(new DomesticTradeCompletedEvent(offer));
            }
            return Success(events);
        }

        private void ExchangeCards(DomesticTradeOffer offer)
        {
            State.RemoveResource(offer.Proposer, offer.OfferedResource, offer.OfferedAmount);
            State.AddResource(offer.Target, offer.OfferedResource, offer.OfferedAmount);
            State.RemoveResource(offer.Target, offer.RequestedResource, offer.RequestedAmount);
            State.AddResource(offer.Proposer, offer.RequestedResource, offer.RequestedAmount);
        }

        private Result<IReadOnlyList<GameEvent>> BuildRoad(BuildRoadCommand command)
        {
            var isFreeRoadBuilding = State.Phase == GamePhase.PlayingRoadBuilding;
            if (!isFreeRoadBuilding) Pay(command.PlayerId, State.RulesConfig.RoadCost);
            State.AddRoad(command.PlayerId, command.Edge);
            var events = new List<GameEvent> { new RoadBuiltEvent(command.PlayerId, command.Edge) };
            if (isFreeRoadBuilding)
            {
                State.RoadBuildingRoadPlaced();
                var remainingRoads = GetLegalFreeRoadCommands(command.PlayerId);
                if (State.RoadBuildingRemaining == 0 || remainingRoads.Count == 0)
                {
                    State.FinishRoadBuilding();
                    events.Add(new RoadBuildingFinishedEvent(command.PlayerId, State.RoadBuildingPlaced));
                }
            }
            return Success(events);
        }

        private Result<IReadOnlyList<GameEvent>> BuildSettlement(BuildSettlementCommand command)
        {
            Pay(command.PlayerId, State.RulesConfig.SettlementCost);
            State.AddSettlement(command.PlayerId, command.Vertex);
            return Success(new GameEvent[] { new SettlementBuiltEvent(command.PlayerId, command.Vertex) });
        }

        private Result<IReadOnlyList<GameEvent>> UpgradeToCity(UpgradeSettlementToCityCommand command)
        {
            Pay(command.PlayerId, State.RulesConfig.CityCost);
            State.UpgradeToCity(command.PlayerId, command.Vertex);
            return Success(new GameEvent[] { new CityBuiltEvent(command.PlayerId, command.Vertex) });
        }

        private Result<IReadOnlyList<GameEvent>> BuyDevelopmentCard(BuyDevelopmentCardCommand command)
        {
            Pay(command.PlayerId, State.RulesConfig.DevelopmentCardCost);
            var cardIndex = _random.NextInt(State.DevelopmentCardsRemaining);
            var card = GameResources.DevelopmentCardTypes[0];
            foreach (var candidate in GameResources.DevelopmentCardTypes)
            {
                var count = State.DevelopmentCardCount(candidate);
                if (cardIndex < count) { card = candidate; break; }
                cardIndex -= count;
            }
            State.RemoveDevelopmentCard(card);
            State.AddDevelopmentCard(command.PlayerId, card);
            return Success(new GameEvent[] { new DevelopmentCardPurchasedEvent(command.PlayerId, card) });
        }

        private Result<IReadOnlyList<GameEvent>> MaritimeTrade(MaritimeTradeCommand command)
        {
            CanMaritimeTrade(command.PlayerId, command.Give, command.Receive, out var ratio);
            Pay(command.PlayerId, (command.Give, ratio));
            State.AddResource(command.PlayerId, command.Receive, 1);
            State.RemoveFromBank(command.Receive, 1);
            return Success(new GameEvent[] { new MaritimeTradeCompletedEvent(command.PlayerId, command.Give, command.Receive, ratio) });
        }

        private bool CanMaritimeTrade(PlayerId player, ResourceType give, ResourceType receive, out int ratio)
        {
            ratio = 4;
            if (give == receive || Array.IndexOf(GameResources.All, give) < 0 || Array.IndexOf(GameResources.All, receive) < 0)
                return false;
            var state = State.GetPlayer(player);
            foreach (var harbor in State.Board.Harbors)
            {
                var edge = State.Topology.Edges.First(candidate => candidate.Id == harbor.Slot);
                var ownsHarbor = state.Settlements.Concat(state.Cities).Any(vertex =>
                    vertex == edge.FirstVertex || vertex == edge.SecondVertex);
                if (!ownsHarbor) continue;
                if (harbor.Type == HarborType.Specific && harbor.Resource == give)
                    ratio = Math.Min(ratio, 2);
                else if (harbor.Type == HarborType.Generic)
                    ratio = Math.Min(ratio, 3);
            }
            return state.GetResourceCount(give) >= ratio && State.BankCards[receive] > 0;
        }

        private void Pay(PlayerId player, ResourceCost cost)
        {
            foreach (var item in cost.Amounts)
            {
                State.RemoveResource(player, item.Key, item.Value);
                State.AddToBank(item.Key, item.Value);
            }
        }

        private void Pay(PlayerId player, params (ResourceType Resource, int Amount)[] cost)
        {
            foreach (var item in cost)
            {
                State.RemoveResource(player, item.Resource, item.Amount);
                State.AddToBank(item.Resource, item.Amount);
            }
        }

        private static int IndexOf(IReadOnlyList<PlayerId> players, PlayerId player)
        {
            for (var index = 0; index < players.Count; index++)
                if (players[index] == player) return index;
            throw new ArgumentOutOfRangeException(nameof(player));
        }

        private static Result<IReadOnlyList<GameEvent>> Success(IEnumerable<GameEvent> events) =>
            Result<IReadOnlyList<GameEvent>>.Success(Array.AsReadOnly(events.ToArray()));
    }
}
