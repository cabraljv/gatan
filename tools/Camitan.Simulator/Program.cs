using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Bots;
using Camitan.Foundation;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;

var seeds = 8;
for (var index = 0; index < args.Length; index++)
{
    if (args[index] == "--seeds" && index + 1 < args.Length && int.TryParse(args[++index], out var parsed) && parsed > 0)
        seeds = parsed;
    else
    {
        Console.Error.WriteLine("Usage: Camitan.Simulator [--seeds positive-integer]");
        return 2;
    }
}

const int maxCommandsPerGame = 100000;
var personalities = new[] { BotPersonality.Balanced, BotPersonality.Builder, BotPersonality.Merchant, BotPersonality.Warlord };
for (var seed = 0; seed < seeds; seed++)
{
    var players = Enumerable.Range(0, 4).Select(value => new PlayerId(value)).ToArray();
    var setup = new MatchSetup(
        (ulong)seed,
        RulesConfig.Default,
        BoardLayout.CreateStandard(),
        new StarterBoardGenerator(),
        players);
    var session = new LocalGameSession(setup);
    var botSeats = players.Select((player, playerIndex) => new BotSeat(
        player,
        new HeuristicBotStrategy(),
        ((ulong)seed + 1UL) * 0x9E3779B97F4A7C15UL ^ (ulong)(playerIndex + 1),
        personalities[playerIndex]));
    var scheduler = new BotTurnScheduler(session, botSeats);
    var commandLog = new List<string>();
    GameWonEvent? victory = null;

    for (var step = 0; step < maxCommandsPerGame; step++)
    {
        var result = scheduler.ExecuteNextCommand();
        if (result.IsFailure)
            return Fail(seed, $"bot scheduler failed: {result.Error}", commandLog);
        victory = result.Value.Events.OfType<GameWonEvent>().LastOrDefault() ?? victory;
        if (result.Value.Executed && result.Value.Command != null)
            commandLog.Add($"{result.Value.Command.PlayerId}:{result.Value.Command.GetType().Name}");
        if (result.Value.Executed)
        {
            var invariantFailure = ValidateState(session, players, RulesConfig.Default);
            if (invariantFailure != null)
                return Fail(seed, $"state invariant failed after command {commandLog.LastOrDefault()}: {invariantFailure}", commandLog);
        }
        if (result.Value.GameOver)
        {
            if (victory == null) return Fail(seed, "game reached GameOver without a GameWonEvent", commandLog);
            Console.WriteLine($"seed {seed}: player {victory.PlayerId} won with {victory.VictoryPoints} points after {commandLog.Count} commands");
            break;
        }
        if (!result.Value.Executed)
            return Fail(seed, $"unexpected human turn for player {result.Value.Player}", commandLog);

        if (step == maxCommandsPerGame - 1)
            return Fail(seed, $"game did not reach victory within {maxCommandsPerGame} commands", commandLog);
    }

    if (!session.GetPlayerView(players[0]).Winner.HasValue)
        return Fail(seed, "match loop ended without a winner", commandLog);
    if (victory == null)
        return Fail(seed, "match ended without publishing a GameWonEvent", commandLog);
    var winningView = session.GetPlayerView(victory.PlayerId);
    if (winningView.Winner != victory.PlayerId || winningView.VictoryPoints != victory.VictoryPoints)
        return Fail(seed, "GameWonEvent does not match final winner/score projection", commandLog);

    var saved = session.SaveToJson();
    if (saved.IsFailure) return Fail(seed, $"completed game could not be saved: {saved.Error}", commandLog);
    var restored = LocalGameSession.LoadFromJson(saved.Value);
    if (restored.IsFailure) return Fail(seed, $"completed game replay was rejected: {restored.Error}", commandLog);
    var equivalenceFailure = ValidateEquivalent(session, restored.Value, players);
    if (equivalenceFailure != null)
        return Fail(seed, $"completed replay state differs: {equivalenceFailure}", commandLog);
}

Console.WriteLine($"Simulator passed {seeds} seeded complete game(s).");
return 0;

static int Fail(int seed, string reason, IReadOnlyList<string> commandLog)
{
    Console.Error.WriteLine($"Simulation failed for seed {seed}: {reason}; command log:");
    foreach (var entry in commandLog) Console.Error.WriteLine(entry);
    return 1;
}

static string? ValidateState(IGameSession session, IReadOnlyList<PlayerId> players, RulesConfig rules)
{
    var views = players.Select(session.GetPlayerView).ToArray();
    var reference = views[0];
    var topology = BoardTopology.Derive(reference.Board.Layout);
    var validVertices = new HashSet<BoardVertexId>(topology.Vertices);
    var validEdges = new HashSet<BoardEdgeId>(topology.Edges.Select(edge => edge.Id));
    var occupiedVertices = new HashSet<BoardVertexId>();
    var occupiedEdges = new HashSet<BoardEdgeId>();
    var resourceTypes = Resources();
    var resourceTotalByType = resourceTypes.ToDictionary(resource => resource, _ => 0);

    foreach (var view in views)
    {
        if (view.Phase != reference.Phase || view.CurrentPlayerId != reference.CurrentPlayerId || view.ActivePlayerId != reference.ActivePlayerId)
            return "seat projections disagree about phase or turn actor";
        if (view.Board.BanditPosition != reference.Board.BanditPosition || view.BanditPosition != reference.BanditPosition)
            return "seat projections disagree about bandit position";
        if (view.Winner != reference.Winner) return "seat projections disagree about winner";
        if (resourceTypes.Any(resource => view.BankCards[resource] != reference.BankCards[resource]))
            return "seat projections disagree about the bank";

        foreach (var resource in resourceTypes)
        {
            var own = view.OwnResources.TryGetValue(resource, out var amount) ? amount : -1;
            var bank = view.BankCards.TryGetValue(resource, out var bankAmount) ? bankAmount : -1;
            if (own < 0 || bank < 0 || bank > rules.BankCardsPerResource) return $"invalid {resource} stock for player {view.Viewer}";
            resourceTotalByType[resource] += own;
            if (view.Viewer == players[0]) resourceTotalByType[resource] += bank;
        }

        if (!reference.Board.Layout.Contains(view.BanditPosition)) return "bandit is outside the board";
    }

    foreach (var player in reference.Players)
    {
        if (player.Settlements.Count > rules.SettlementPieceSupply || player.Cities.Count > rules.CityPieceSupply || player.Roads.Count > rules.RoadPieceSupply)
            return $"player {player.Id} exceeds a piece supply";
        foreach (var vertex in player.Settlements.Concat(player.Cities))
        {
            if (!validVertices.Contains(vertex)) return $"building at {vertex} is not a board topology vertex";
            if (!occupiedVertices.Add(vertex)) return $"building vertex {vertex} is occupied more than once";
        }
        foreach (var edge in player.Roads)
        {
            if (!validEdges.Contains(edge) || !occupiedEdges.Add(edge)) return "road placement is invalid or duplicated";
        }
    }

    foreach (var resource in resourceTypes)
    {
        if (resourceTotalByType[resource] != rules.BankCardsPerResource)
            return $"{resource} conservation expected {rules.BankCardsPerResource}, observed {resourceTotalByType[resource]}";
    }
    return null;
}

static string? ValidateEquivalent(IGameSession original, IGameSession replay, IReadOnlyList<PlayerId> players)
{
    foreach (var player in players)
    {
        var expected = original.GetPlayerView(player);
        var actual = replay.GetPlayerView(player);
        if (actual.Phase != expected.Phase || actual.CurrentPlayerId != expected.CurrentPlayerId || actual.ActivePlayerId != expected.ActivePlayerId)
            return $"turn state differs for player {player}";
        if (actual.Winner != expected.Winner || actual.VictoryPoints != expected.VictoryPoints)
            return $"winner or final score differs for player {player}";
        if (actual.BanditPosition != expected.BanditPosition || actual.LongestRoadHolder != expected.LongestRoadHolder || actual.LargestArmyHolder != expected.LargestArmyHolder)
            return $"public awards differ for player {player}";
        if (Resources().Any(resource => actual.OwnResources[resource] != expected.OwnResources[resource] || actual.BankCards[resource] != expected.BankCards[resource]))
            return $"resource state differs for player {player}";

        var actualPlayers = actual.Players.ToDictionary(entry => entry.Id);
        foreach (var expectedPlayer in expected.Players)
        {
            var restoredPlayer = actualPlayers[expectedPlayer.Id];
            if (restoredPlayer.HandSize != expectedPlayer.HandSize || restoredPlayer.PublicVictoryPoints != expectedPlayer.PublicVictoryPoints ||
                restoredPlayer.LongestRoadLength != expectedPlayer.LongestRoadLength || restoredPlayer.PlayedKnightCount != expectedPlayer.PlayedKnightCount ||
                !restoredPlayer.Settlements.SequenceEqual(expectedPlayer.Settlements) || !restoredPlayer.Cities.SequenceEqual(expectedPlayer.Cities) ||
                !restoredPlayer.Roads.SequenceEqual(expectedPlayer.Roads))
                return $"public player projection differs for viewer {player}, subject {expectedPlayer.Id}";
        }
    }
    return null;
}

static ResourceType[] Resources() => Enum.GetValues(typeof(ResourceType)).Cast<ResourceType>().ToArray();
