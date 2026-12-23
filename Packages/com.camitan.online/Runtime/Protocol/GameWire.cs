using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using Newtonsoft.Json.Linq;

namespace Camitan.Online
{
    /// <summary>
    /// Compact JSON for the public game contracts: coordinates are flat integer arrays, and resource or card counts are
    /// arrays in enum order. Decoding throws for malformed documents.
    /// </summary>
    public static class GameWire
    {
        private static readonly ResourceType[] Resources = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        private static readonly DevelopmentCardType[] Cards = (DevelopmentCardType[])Enum.GetValues(typeof(DevelopmentCardType));

        /// <summary>Stands for the target of an offer to every player.</summary>
        private const int Everyone = -1;

        // ---- board ----

        public static JObject EncodeBoard(BoardDefinition board) => new JObject
        {
            ["hexes"] = new JArray(board.Hexes.Select(hex => new JArray(hex.Position.Q, hex.Position.R, (int)hex.Terrain, hex.NumberToken ?? 0))),
            ["harbors"] = new JArray(board.Harbors.Select(harbor =>
                new JArray(harbor.Slot.A.Q, harbor.Slot.A.R, harbor.Slot.B.Q, harbor.Slot.B.R, harbor.Resource.HasValue ? (int)harbor.Resource.Value : -1)))
        };

        /// <summary>Restores the board with the bandit on the desert; every view then places the bandit.</summary>
        public static BoardDefinition DecodeBoard(JObject json)
        {
            var hexes = Array(json, "hexes").Select(entry =>
            {
                var values = Ints(entry, 4);
                return new BoardHex(new AxialCoord(values[0], values[1]), (Terrain)values[2], values[3] == 0 ? (int?)null : values[3]);
            }).ToArray();
            var harbors = Array(json, "harbors").Select(entry =>
            {
                var values = Ints(entry, 5);
                var slot = new BoardEdgeId(new AxialCoord(values[0], values[1]), new AxialCoord(values[2], values[3]));
                return values[4] < 0
                    ? new HarborDefinition(slot, HarborType.Generic, null)
                    : new HarborDefinition(slot, HarborType.Specific, (ResourceType)values[4]);
            }).ToArray();
            var layout = new BoardLayout(hexes.Select(hex => hex.Position), harbors.Select(harbor => harbor.Slot));
            return new BoardDefinition(layout, hexes, harbors, hexes.First(hex => hex.Terrain == Terrain.Desert).Position);
        }

        // ---- view ----

        public static JObject EncodeView(PlayerView view) => new JObject
        {
            ["viewer"] = view.Viewer.Value,
            ["phase"] = (int)view.Phase,
            ["current"] = view.CurrentPlayerId.Value,
            ["active"] = view.ActivePlayerId.Value,
            ["round"] = view.SetupRound,
            ["setupSeat"] = view.SetupSeatIndex,
            ["players"] = new JArray(view.Players.Select(player => new JObject
            {
                ["id"] = player.Id.Value,
                ["villages"] = new JArray(player.Settlements.Select(Vertex)),
                ["towns"] = new JArray(player.Cities.Select(Vertex)),
                ["roads"] = new JArray(player.Roads.Select(Edge)),
                ["hand"] = player.HandSize,
                ["points"] = player.PublicVictoryPoints,
                ["roadLength"] = player.LongestRoadLength,
                ["guards"] = player.PlayedKnightCount,
                ["cards"] = player.DevelopmentCardCount
            })),
            ["own"] = Counts(view.OwnResources),
            ["bank"] = Counts(view.BankCards),
            ["offer"] = view.PendingDomesticTrade == null ? null : Offer(view.PendingDomesticTrade),
            ["openOffer"] = view.PendingOpenTrade == null ? null : OpenOffer(view.PendingOpenTrade),
            ["bandit"] = Hex(view.BanditPosition),
            ["longestRoad"] = view.LongestRoadHolder?.Value,
            ["largestGuard"] = view.LargestArmyHolder?.Value,
            ["winner"] = view.Winner?.Value,
            ["points"] = view.VictoryPoints,
            ["cards"] = Counts(view.OwnDevelopmentCards),
            ["newCards"] = Counts(view.OwnNewDevelopmentCards)
        };

        public static PlayerView DecodeView(JObject json, BoardDefinition board, RulesConfig rules)
        {
            var bandit = Hex(json["bandit"]);
            return new PlayerView(
                Player(json, "viewer"),
                board.BanditPosition == bandit ? board : board.WithBanditPosition(bandit),
                (GamePhase)Int(json, "phase"),
                Player(json, "current"),
                Player(json, "active"),
                Int(json, "round"),
                Int(json, "setupSeat"),
                Array(json, "players").Cast<JObject>().Select(player => new PublicPlayerView(
                    Player(player, "id"),
                    Array(player, "villages").Select(Vertex),
                    Array(player, "roads").Select(Edge),
                    Int(player, "hand"),
                    Array(player, "towns").Select(Vertex),
                    Int(player, "points"),
                    Int(player, "roadLength"),
                    Int(player, "guards"),
                    Int(player, "cards"))),
                ResourceCounts(json["own"]),
                ResourceCounts(json["bank"]),
                json["offer"] is JArray offer ? Offer(offer) : null,
                bandit,
                OptionalPlayer(json, "longestRoad"),
                OptionalPlayer(json, "largestGuard"),
                OptionalPlayer(json, "winner"),
                Int(json, "points"),
                CardCounts(json["cards"]),
                CardCounts(json["newCards"]),
                rules,
                json["openOffer"] is JObject open ? OpenOffer(open) : null);
        }

        // ---- legal commands ----

        /// <summary>
        /// Trade offers are listed for every pair of amounts, which reaches thousands of entries with a full hand. A
        /// complete grid (1..n offered for 1..m requested) is sent as its corner; anything else is listed as it is.
        /// </summary>
        public static JObject EncodeLegal(IReadOnlyList<GameCommand> commands)
        {
            var list = new JArray();
            var grids = new JArray();
            foreach (var command in commands)
                if (!(command is ProposeDomesticTradeCommand) && !(command is ProposeOpenTradeCommand)) list.Add(GameCommandCodec.ToJson(command));
            var offers = commands.OfType<ProposeDomesticTradeCommand>().Select(offer => (Command: (GameCommand)offer, Target: offer.Target.Value,
                    offer.OfferedResource, offer.OfferedAmount, offer.RequestedResource, offer.RequestedAmount))
                .Concat(commands.OfType<ProposeOpenTradeCommand>().Select(offer => (Command: (GameCommand)offer, Target: Everyone,
                    offer.OfferedResource, offer.OfferedAmount, offer.RequestedResource, offer.RequestedAmount)));
            foreach (var group in offers.GroupBy(offer => (offer.Command.PlayerId, offer.Target, offer.OfferedResource, offer.RequestedResource)))
            {
                var offered = group.Max(offer => offer.OfferedAmount);
                var requested = group.Max(offer => offer.RequestedAmount);
                var complete = group.All(offer => offer.OfferedAmount > 0 && offer.RequestedAmount > 0) && group.Distinct().Count() == offered * requested;
                if (complete)
                    grids.Add(new JArray(group.Key.PlayerId.Value, group.Key.Target, (int)group.Key.OfferedResource, offered, (int)group.Key.RequestedResource, requested));
                else
                    foreach (var offer in group) list.Add(GameCommandCodec.ToJson(offer.Command));
            }
            return new JObject { ["commands"] = list, ["offers"] = grids };
        }

        public static IReadOnlyList<GameCommand> DecodeLegal(JObject json)
        {
            var commands = Array(json, "commands").Cast<JObject>().Select(GameCommandCodec.FromJson).ToList();
            foreach (var entry in Array(json, "offers"))
            {
                var grid = Ints(entry, 6);
                for (var offered = 1; offered <= grid[3]; offered++)
                    for (var requested = 1; requested <= grid[5]; requested++)
                        commands.Add(grid[1] == Everyone
                            ? (GameCommand)new ProposeOpenTradeCommand(new PlayerId(grid[0]), (ResourceType)grid[2], offered, (ResourceType)grid[4], requested)
                            : new ProposeDomesticTradeCommand(new PlayerId(grid[0]), new PlayerId(grid[1]),
                                (ResourceType)grid[2], offered, (ResourceType)grid[4], requested));
            }
            return commands.AsReadOnly();
        }

        // ---- events ----

        public static JArray EncodeEvents(IReadOnlyList<GameEvent> events) => new JArray(events.Select(EncodeEvent));

        public static IReadOnlyList<GameEvent> DecodeEvents(JArray json) =>
            System.Array.AsReadOnly(json.Cast<JObject>().Select(DecodeEvent).ToArray());

        private static JObject EncodeEvent(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case SetupSettlementPlacedEvent e: return Event("setup-village", e.PlayerId, ("at", Vertex(e.Vertex)), ("round", e.SetupRound), ("seat", e.SeatIndex));
                case SetupRoadPlacedEvent e: return Event("setup-road", e.PlayerId, ("at", Edge(e.Edge)), ("round", e.SetupRound), ("seat", e.SeatIndex));
                case StartingResourcesGrantedEvent e: return Event("starting-resources", e.PlayerId, ("grants", Grants(e.Grants)));
                case SetupCompletedEvent e: return Event("setup-completed", e.FirstPlayer);
                case DiceRolledEvent e: return Event("dice", e.PlayerId, ("dice", new JArray(e.Dice)));
                case ResourceProducedEvent e:
                    return Event("produced", e.PlayerId, ("resource", (int)e.Resource), ("amount", e.Amount),
                        ("sources", new JArray(e.Sources.Select(source => new JArray(source.Hex.Q, source.Hex.R, source.Amount)))));
                case TurnEndedEvent e: return Event("turn-ended", e.PlayerId, ("next", e.NextPlayer.Value));
                case RoadBuiltEvent e: return Event("road", e.PlayerId, ("at", Edge(e.Edge)));
                case SettlementBuiltEvent e: return Event("village", e.PlayerId, ("at", Vertex(e.Vertex)));
                case CityBuiltEvent e: return Event("town", e.PlayerId, ("at", Vertex(e.Vertex)));
                case DevelopmentCardPurchasedEvent e: return Event("card-bought", e.PlayerId, ("card", (int?)e.Card));
                case DevelopmentCardPlayedEvent e: return Event("card-played", e.PlayerId, ("card", (int)e.Card));
                case MaritimeTradeCompletedEvent e:
                    return Event("maritime-trade", e.PlayerId, ("give", (int)e.Give), ("receive", (int)e.Receive), ("ratio", e.Ratio));
                case ResourcesDiscardedEvent e: return Event("discarded", e.PlayerId, ("resources", Counts(e.Resources)));
                case BanditMovedEvent e: return Event("bandit", e.PlayerId, ("at", Hex(e.Target)));
                case ResourceStolenEvent e: return Event("stolen", e.Thief, ("victim", e.Victim.Value), ("resource", (int?)e.Resource));
                case ResourcesTakenEvent e: return Event("taken", e.PlayerId, ("grants", Grants(e.Grants)));
                case ResourceMonopolizedEvent e: return Event("monopoly", e.PlayerId, ("resource", (int)e.Resource), ("amount", e.Amount));
                case RoadBuildingFinishedEvent e: return Event("road-crew-finished", e.PlayerId, ("roads", e.RoadsPlaced));
                case DomesticTradeProposedEvent e: return Event("trade-proposed", e.Offer.Proposer, ("offer", Offer(e.Offer)));
                case DomesticTradeResolvedEvent e: return Event("trade-resolved", e.Offer.Target, ("offer", Offer(e.Offer)), ("accepted", e.Accepted));
                case DomesticTradeCompletedEvent e: return Event("trade-completed", e.Offer.Proposer, ("offer", Offer(e.Offer)));
                case OpenTradeProposedEvent e: return Event("open-trade-proposed", e.Offer.Proposer, ("offer", OpenOffer(e.Offer)));
                case OpenTradeAnsweredEvent e: return Event("open-trade-answered", e.PlayerId, ("accepted", e.Accepted));
                case OpenTradeClosedEvent e: return Event("open-trade-closed", e.Proposer, ("partner", e.Partner?.Value), ("nobody", e.NobodyAccepted));
                case GameWonEvent e: return Event("won", e.PlayerId, ("points", e.VictoryPoints), ("landmarks", e.RevealedVictoryPointCards));
                default: throw new NotSupportedException($"The online protocol has no form for '{gameEvent.GetType().Name}'.");
            }
        }

        private static GameEvent DecodeEvent(JObject json)
        {
            var player = Player(json, "player");
            var kind = (string?)json["kind"];
            switch (kind)
            {
                case "setup-village": return new SetupSettlementPlacedEvent(player, Vertex(json["at"]), Int(json, "round"), Int(json, "seat"));
                case "setup-road": return new SetupRoadPlacedEvent(player, Edge(json["at"]), Int(json, "round"), Int(json, "seat"));
                case "starting-resources": return new StartingResourcesGrantedEvent(player, Grants(json["grants"]));
                case "setup-completed": return new SetupCompletedEvent(player);
                case "dice": return new DiceRolledEvent(player, Ints(json["dice"], 2));
                case "produced":
                    return new ResourceProducedEvent(player, (ResourceType)Int(json, "resource"), Int(json, "amount"),
                        Array(json, "sources").Select(entry =>
                        {
                            var source = Ints(entry, 3);
                            return new TileResourceGrant(new AxialCoord(source[0], source[1]), source[2]);
                        }));
                case "turn-ended": return new TurnEndedEvent(player, Player(json, "next"));
                case "road": return new RoadBuiltEvent(player, Edge(json["at"]));
                case "village": return new SettlementBuiltEvent(player, Vertex(json["at"]));
                case "town": return new CityBuiltEvent(player, Vertex(json["at"]));
                case "card-bought": return new DevelopmentCardPurchasedEvent(player, (DevelopmentCardType?)(int?)json["card"]);
                case "card-played": return new DevelopmentCardPlayedEvent(player, (DevelopmentCardType)Int(json, "card"));
                case "maritime-trade":
                    return new MaritimeTradeCompletedEvent(player, (ResourceType)Int(json, "give"), (ResourceType)Int(json, "receive"), Int(json, "ratio"));
                case "discarded": return new ResourcesDiscardedEvent(player, ResourceCounts(json["resources"]));
                case "bandit": return new BanditMovedEvent(player, Hex(json["at"]));
                case "stolen": return new ResourceStolenEvent(player, Player(json, "victim"), (ResourceType?)(int?)json["resource"]);
                case "taken": return new ResourcesTakenEvent(player, Grants(json["grants"]));
                case "monopoly": return new ResourceMonopolizedEvent(player, (ResourceType)Int(json, "resource"), Int(json, "amount"));
                case "road-crew-finished": return new RoadBuildingFinishedEvent(player, Int(json, "roads"));
                case "trade-proposed": return new DomesticTradeProposedEvent(Offer(json["offer"]));
                case "trade-resolved": return new DomesticTradeResolvedEvent(Offer(json["offer"]), (bool)json["accepted"]!);
                case "trade-completed": return new DomesticTradeCompletedEvent(Offer(json["offer"]));
                case "open-trade-proposed": return new OpenTradeProposedEvent(OpenOffer((JObject)json["offer"]!));
                case "open-trade-answered": return new OpenTradeAnsweredEvent(player, (bool)json["accepted"]!);
                case "open-trade-closed": return new OpenTradeClosedEvent(player, OptionalPlayer(json, "partner"), (bool)json["nobody"]!);
                case "won": return new GameWonEvent(player, Int(json, "points"), Int(json, "landmarks"));
                default: throw new FormatException($"Unknown event '{kind}'.");
            }
        }

        // ---- parts ----

        private static JObject Event(string kind, PlayerId player, params (string Name, JToken? Value)[] fields)
        {
            var json = new JObject { ["kind"] = kind, ["player"] = player.Value };
            foreach (var (name, value) in fields) json[name] = value;
            return json;
        }

        private static JArray Hex(AxialCoord hex) => new JArray(hex.Q, hex.R);
        private static JArray Edge(BoardEdgeId edge) => new JArray(edge.A.Q, edge.A.R, edge.B.Q, edge.B.R);
        private static JArray Vertex(BoardVertexId vertex) => new JArray(vertex.A.Q, vertex.A.R, vertex.B.Q, vertex.B.R, vertex.C.Q, vertex.C.R);
        private static JArray Counts(IReadOnlyDictionary<ResourceType, int> counts) =>
            new JArray(Resources.Select(resource => counts.TryGetValue(resource, out var count) ? count : 0));
        private static JArray Counts(IReadOnlyDictionary<DevelopmentCardType, int> counts) =>
            new JArray(Cards.Select(card => counts.TryGetValue(card, out var count) ? count : 0));
        private static JArray Grants(IEnumerable<ResourceGrant> grants) => new JArray(grants.Select(grant => new JArray((int)grant.Resource, grant.Amount)));
        private static JArray Offer(DomesticTradeOffer offer) => new JArray(offer.Proposer.Value, offer.Target.Value,
            (int)offer.OfferedResource, offer.OfferedAmount, (int)offer.RequestedResource, offer.RequestedAmount);

        private static AxialCoord Hex(JToken? json)
        {
            var values = Ints(json, 2);
            return new AxialCoord(values[0], values[1]);
        }

        private static BoardEdgeId Edge(JToken? json)
        {
            var values = Ints(json, 4);
            return new BoardEdgeId(new AxialCoord(values[0], values[1]), new AxialCoord(values[2], values[3]));
        }

        private static BoardVertexId Vertex(JToken? json)
        {
            var values = Ints(json, 6);
            return new BoardVertexId(new AxialCoord(values[0], values[1]), new AxialCoord(values[2], values[3]), new AxialCoord(values[4], values[5]));
        }

        private static DomesticTradeOffer Offer(JToken? json)
        {
            var values = Ints(json, 6);
            return new DomesticTradeOffer(new PlayerId(values[0]), new PlayerId(values[1]), (ResourceType)values[2], values[3], (ResourceType)values[4], values[5]);
        }

        private static JObject OpenOffer(OpenTradeOffer offer) => new JObject
        {
            ["terms"] = new JArray(offer.Proposer.Value, (int)offer.OfferedResource, offer.OfferedAmount, (int)offer.RequestedResource, offer.RequestedAmount),
            // 1 accepted, 0 declined, -1 undecided
            ["answers"] = new JArray(offer.Answers.Select(answer => new JArray(answer.Player.Value, answer.Accepted.HasValue ? answer.Accepted.Value ? 1 : 0 : -1)))
        };

        private static OpenTradeOffer OpenOffer(JObject json)
        {
            var terms = Ints(json["terms"], 5);
            return new OpenTradeOffer(new PlayerId(terms[0]), (ResourceType)terms[1], terms[2], (ResourceType)terms[3], terms[4],
                Array(json, "answers").Select(entry =>
                {
                    var answer = Ints(entry, 2);
                    return new TradeAnswer(new PlayerId(answer[0]), answer[1] < 0 ? (bool?)null : answer[1] == 1);
                }));
        }

        private static IEnumerable<ResourceGrant> Grants(JToken? json) => ((JArray)json!).Select(entry =>
        {
            var grant = Ints(entry, 2);
            return new ResourceGrant((ResourceType)grant[0], grant[1]);
        });

        private static Dictionary<ResourceType, int> ResourceCounts(JToken? json)
        {
            var counts = Ints(json, Resources.Length);
            return Resources.ToDictionary(resource => resource, resource => counts[(int)resource]);
        }

        /// <summary>Cards not held are left out, as in a locally projected view.</summary>
        private static Dictionary<DevelopmentCardType, int> CardCounts(JToken? json)
        {
            var counts = Ints(json, Cards.Length);
            return Cards.Where(card => counts[(int)card] > 0).ToDictionary(card => card, card => counts[(int)card]);
        }

        private static JArray Array(JObject json, string name) => json[name] as JArray ?? throw new FormatException($"'{name}' must be a list.");
        private static int Int(JObject json, string name) => (int?)json[name] ?? throw new FormatException($"'{name}' is required.");
        private static PlayerId Player(JObject json, string name) => new PlayerId(Int(json, name));
        private static PlayerId? OptionalPlayer(JObject json, string name) => (int?)json[name] is { } value ? new PlayerId(value) : (PlayerId?)null;

        private static int[] Ints(JToken? json, int length)
        {
            if (!(json is JArray array) || array.Count != length) throw new FormatException($"A list of {length} numbers was expected.");
            return array.Select(value => (int)value).ToArray();
        }
    }
}
