using Camitan.Bots;
using Camitan.Game.Rules;
using Camitan.Online;
using Camitan.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Camitan.Server.Tests;

public sealed class GameServerTests
{
    private ServerOptions _options = null!;
    private GameServer _server = null!;
    private readonly List<TestPlayer> _players = [];

    [SetUp]
    public void SetUp()
    {
        _options = new ServerOptions();
        _server = new GameServer(_options, NullLogger<GameServer>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var player in _players) player.Dispose();
        _players.Clear();
    }

    // ---- queue ----

    [Test]
    public void FourPeopleStartAtOnceOnTheSameIslandInDifferentSeats()
    {
        var players = Queue("Bia", "Leo", "Ana", "bia");

        Assert.That(_server.RunningMatches, Is.EqualTo(1));
        Assert.That(_server.QueuedPlayers, Is.Zero);
        Assert.That(players.Select(player => player.Match.LocalPlayer.Value), Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
        Assert.That(players.Select(player => player.Match.MatchId).Distinct().Count(), Is.EqualTo(1));
        foreach (var player in players)
        {
            Assert.That(player.Match.Seats.Any(seat => seat.IsBot), Is.False);
            Assert.That(player.Match.Seats.Select(seat => seat.Nickname).Distinct(StringComparer.OrdinalIgnoreCase).Count(), Is.EqualTo(4), "Equal nicknames are told apart.");
            Assert.That(player.Match.GetPlayerView(player.Match.LocalPlayer).Board.Hexes, Is.EqualTo(players[0].Match.GetPlayerView(players[0].Match.LocalPlayer).Board.Hexes));
        }
    }

    [Test]
    public void ALonePlayerWaitsUntilTheyAskForBots()
    {
        var player = Queue("Bia")[0];
        Pass(300);
        player.Poll();
        Assert.That(player.Client.Status, Is.EqualTo(OnlineStatus.Queued));
        Assert.That(player.Client.Queue!.SecondsUntilBots, Is.Null);

        player.Client.StartWithBots(true);
        player.Poll();
        Assert.That(player.Match.Seats.Count(seat => seat.IsBot), Is.EqualTo(3));
    }

    [Test]
    public void TwoPeopleGetBotsWhenBothAgreeOrAfterTheWait()
    {
        var players = Queue("Bia", "Leo");
        players[0].Client.StartWithBots(true);
        Pass(29);
        players[0].Poll();
        Assert.That(players[0].Client.Queue!.Players, Is.EqualTo(new[] { "Bia", "Leo" }));
        Assert.That(players[0].Client.Queue!.BotVotes, Is.EqualTo(1));
        Assert.That(players[0].Client.Queue!.SecondsUntilBots, Is.EqualTo(30f));
        Assert.That(_server.RunningMatches, Is.Zero);
        Pass(2);
        Assert.That(_server.RunningMatches, Is.EqualTo(1));

        var others = Queue("Ana", "Rui");
        others[0].Client.StartWithBots(true);
        others[1].Client.StartWithBots(true);
        Assert.That(_server.RunningMatches, Is.EqualTo(2));
    }

    [Test]
    public void LeavingTheQueueOrTheServerFreesThePlace()
    {
        var players = Queue("Bia", "Leo", "Ana");
        players[0].Client.LeaveQueue();
        players[1].Line!.Dispose();
        players[2].Poll();
        Assert.That(players[2].Client.Queue!.Players, Is.EqualTo(new[] { "Ana" }));
        Assert.That(_server.QueuedPlayers, Is.EqualTo(1));
        Assert.That(_server.ConnectedPlayers, Is.EqualTo(2));
    }

    // ---- match ----

    [Test]
    public void AWholeMatchBetweenFourClientsMatchesTheServerAndKeepsSecrets()
    {
        _options.VictoryPointTarget = 7;
        var players = Queue("Bia", "Leo", "Ana", "Rui");
        var room = _server.Rooms[0];
        var bots = players.ToDictionary(player => player, player => (Strategy: new HeuristicBotStrategy(), Context: new BotContext((ulong)player.Match.LocalPlayer.Value + 9)));
        var offered = new HashSet<TestPlayer>();
        for (var step = 0; step < 6000 && !players[0].Match.GetPlayerView(players[0].Match.LocalPlayer).Winner.HasValue; step++)
        {
            foreach (var player in players)
            {
                player.CatchUp();
                var me = player.Match.LocalPlayer;
                Assert.That(GameWire.EncodeView(player.Match.GetPlayerView(me)).ToString(), Is.EqualTo(GameWire.EncodeView(room.Session.GetPlayerView(me)).ToString()));
            }
            var acting = players.Single(player => player.Match.GetLegalCommands(player.Match.LocalPlayer).Count > 0);
            var legal = acting.Match.GetLegalCommands(acting.Match.LocalPlayer);
            if (offered.Contains(acting)) legal = legal.Where(command => command is not ProposeDomesticTradeCommand).ToArray();
            var (strategy, context) = bots[acting];
            var command = strategy.Decide(acting.Match.GetPlayerView(acting.Match.LocalPlayer), legal, context);
            if (command is ProposeDomesticTradeCommand) offered.Add(acting);
            if (command is EndTurnCommand) offered.Clear();
            Assert.That(acting.Match.SubmitCommand(command).IsSuccess, Is.True);
            foreach (var player in players) player.CatchUp();
        }

        Assert.That(players.All(player => player.Match.GetPlayerView(player.Match.LocalPlayer).Winner.HasValue), Is.True);
        var hidden = 0;
        foreach (var player in players)
        {
            var me = player.Match.LocalPlayer.Value;
            foreach (var gameEvent in EventsSentTo(player))
            {
                var kind = (string?)gameEvent["kind"];
                if (kind == "card-bought")
                {
                    Assert.That(gameEvent["card"]!.Type == JTokenType.Null, Is.EqualTo((int)gameEvent["player"]! != me));
                    hidden++;
                }
                if (kind == "stolen")
                    Assert.That(gameEvent["resource"]!.Type == JTokenType.Null, Is.EqualTo((int)gameEvent["player"]! != me && (int)gameEvent["victim"]! != me));
            }
            Assert.That(player.Frames.Any(frame => frame.Contains("seed", StringComparison.OrdinalIgnoreCase)), Is.False);
        }
        Assert.That(hidden, Is.Positive, "The match should have exercised hidden cards.");

        Pass(0.2);
        Assert.That(_server.RunningMatches, Is.Zero);
        players[0].Client.LeaveMatch();
        players[0].Client.JoinQueue();
        Assert.That(_server.QueuedPlayers, Is.EqualTo(1), "The winner can queue again.");
    }

    [Test]
    public void DecisionsOutOfTurnForOthersOrOnAnOldStateAreRefused()
    {
        var players = Queue("Bia", "Leo", "Ana", "Rui");
        var room = _server.Rooms[0];
        var first = players.Single(player => player.Match.LocalPlayer.Value == 0);
        var second = players.Single(player => player.Match.LocalPlayer.Value == 1);
        var legal = room.Session.GetLegalCommands(new PlayerId(0))[0];
        var json = GameCommandCodec.ToJson(legal);

        Send(second, new SubmitCommandMessage { BasedOn = 0, Command = json });
        Send(first, new SubmitCommandMessage { BasedOn = 7, Command = json });
        Send(first, new SubmitCommandMessage { BasedOn = 0, Command = GameCommandCodec.ToJson(new EndTurnCommand(new PlayerId(0))) });
        Send(first, new SubmitCommandMessage { BasedOn = 0, Command = new JObject { ["kind"] = "setup-road", ["a"] = "nonsense" } });
        Send(first, new SubmitCommandMessage { BasedOn = 0 });
        Assert.That(room.Session.GetLegalCommands(new PlayerId(0)), Does.Contain(legal), "Nothing changed.");
        Assert.That(first.Frames.Count(frame => frame.Contains("match.rejected")), Is.EqualTo(4));
        Assert.That(second.Frames.Count(frame => frame.Contains("match.rejected")), Is.EqualTo(1));

        Send(first, new SubmitCommandMessage { BasedOn = 0, Command = json });
        Assert.That(room.Session.GetPlayerView(new PlayerId(0)).Players[0].Settlements, Has.Count.EqualTo(1));
    }

    [Test]
    public void ExpiredTurnsPlayThemselvesAndAbsentPlayersGetLessTime()
    {
        var players = Queue("Bia", "Leo", "Ana", "Rui");
        var view = players[0].Match;
        Pass(59);
        players[0].CatchUp();
        Assert.That(view.GetPlayerView(view.LocalPlayer).Players.Sum(player => player.Settlements.Count), Is.Zero);
        Pass(2);
        players[0].CatchUp();
        Assert.That(view.GetPlayerView(view.LocalPlayer).Players[0].Settlements, Has.Count.EqualTo(1));

        // Nobody touches anything: every seat misses its setup turns, then the shorter budget applies.
        Pass(700);
        players[0].CatchUp();
        Assert.That(view.GetPlayerView(view.LocalPlayer).Phase, Is.Not.EqualTo(GamePhase.Setup));
        Assert.That(new[] { 15f, 20f }, Does.Contain(view.TotalSeconds));
    }

    [Test]
    public void ABotStepsInForALostConnectionUntilThePlayerReturns()
    {
        var players = Queue("Bia", "Leo", "Ana", "Rui");
        var first = players.Single(player => player.Match.LocalPlayer.Value == 0);
        var other = players.First(player => player != first);
        var match = first.Match;
        first.Line!.Dispose();
        other.Poll();
        Assert.That(other.Match.Seats[0].IsConnected, Is.False);
        Assert.That(other.Match.Seats[0].IsBot, Is.False);
        Pass(19);
        Assert.That(_server.Rooms[0].Session.GetPlayerView(new PlayerId(0)).Players[0].Settlements, Is.Empty);
        Pass(6);
        Assert.That(_server.Rooms[0].Session.GetPlayerView(new PlayerId(0)).Players[0].Settlements, Has.Count.EqualTo(1));

        first.Client.Poll(0.01f);
        first.Client.Poll(1.1f);
        first.Poll();
        first.Poll();
        Assert.That(first.Match, Is.SameAs(match));
        Assert.That(match.GetPlayerView(match.LocalPlayer).Players[0].Settlements, Has.Count.EqualTo(1));
        other.Poll();
        Assert.That(other.Match.Seats[0].IsConnected, Is.True);
    }

    [Test]
    public void AReloadedPageReturnsToItsMatchWithTheStoredToken()
    {
        var player = Queue("Bia")[0];
        player.Client.StartWithBots(true);
        player.Poll();
        var id = player.Match.MatchId;
        var token = player.Client.Token;
        player.Line!.Dispose();

        var reloaded = Join("Outro nome", token);
        Assert.That(reloaded.Match.MatchId, Is.EqualTo(id));
        Assert.That(reloaded.Match.Seats[reloaded.Match.LocalPlayer.Value].Nickname, Is.EqualTo("Bia"));
    }

    [Test]
    public void LeavingHandsTheSeatToABotAndTheLastPersonEndsTheMatch()
    {
        var players = Queue("Bia", "Leo");
        Pass(31);
        foreach (var player in players) player.Poll();
        var seat = players[0].Match.LocalPlayer.Value;
        players[0].Client.LeaveMatch();
        players[1].Poll();
        Assert.That(players[1].Match.Seats[seat].IsBot, Is.True);
        Assert.That(_server.RunningMatches, Is.EqualTo(1));
        players[1].Client.LeaveMatch();
        Pass(0.2);
        Assert.That(_server.RunningMatches, Is.Zero);
    }

    [Test]
    public void AbandonedMatchesAndIdentitiesAreForgotten()
    {
        var player = Queue("Bia")[0];
        player.Client.StartWithBots(true);
        var token = player.Client.Token;
        player.Line!.Dispose();
        for (var minute = 0; minute < 61; minute++) _server.Tick(TimeSpan.FromMinutes(1));
        Assert.That(_server.RunningMatches, Is.Zero);
        Assert.That(Join("Bia", token).Client.Token, Is.Not.EqualTo(token));
    }

    [Test]
    public void TradeOffersPerTurnAreLimited()
    {
        _options.TradeOffersPerTurn = 1;
        var players = Queue("Bia", "Leo", "Ana", "Rui");
        for (var step = 0; step < 3000; step++)
        {
            foreach (var player in players) player.CatchUp();
            var acting = players.Single(player => player.Match.GetLegalCommands(player.Match.LocalPlayer).Count > 0);
            var legal = acting.Match.GetLegalCommands(acting.Match.LocalPlayer);
            var offer = legal.OfType<ProposeDomesticTradeCommand>().FirstOrDefault();
            acting.Match.SubmitCommand((GameCommand?)offer ?? legal[0]);
            if (offer == null) continue;
            foreach (var player in players) player.CatchUp();
            var target = players.Single(player => player.Match.LocalPlayer == offer.Target);
            target.Match.SubmitCommand(new RespondDomesticTradeCommand(offer.Target, false));
            acting.CatchUp();
            Assert.That(acting.Match.GetPlayerView(acting.Match.LocalPlayer).Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(acting.Match.GetLegalCommands(acting.Match.LocalPlayer).OfType<ProposeDomesticTradeCommand>(), Is.Empty);
            return;
        }
        Assert.Fail("No trade was ever possible.");
    }

    [Test]
    public void EveryoneAnswersAnOpenOfferAtOnceAndTheProposerPicksAPartner()
    {
        var (players, proposer, offer) = OpenOffer(4);
        var others = players.Where(player => player != proposer).ToArray();
        foreach (var player in others) player.CatchUp();
        // All three decide on the same update, before seeing each other's answers.
        foreach (var player in others)
        {
            var me = player.Match.LocalPlayer;
            Assert.That(player.Match.GetPlayerView(me).PendingDomesticTrade!.Target, Is.EqualTo(me));
            var legal = player.Match.GetLegalCommands(me).Cast<RespondDomesticTradeCommand>().ToArray();
            Assert.That(player.Match.SubmitCommand(legal.OrderByDescending(answer => answer.Accept).First()).IsSuccess, Is.True);
        }
        Assert.That(others.SelectMany(player => player.Frames).Any(frame => frame.Contains("match.rejected")), Is.False, "Crossing answers are all valid.");
        proposer.CatchUp();
        var seat = proposer.Match.LocalPlayer;
        var view = proposer.Match.GetPlayerView(seat);
        var partner = view.PendingOpenTrade!.Answers.First(answer => answer.Accepted == true).Player;
        var before = view.OwnResources[offer.RequestedResource];
        Assert.That(view.Phase, Is.EqualTo(GamePhase.ChoosingTradePartner));
        Assert.That(proposer.Match.SubmitCommand(new CloseOpenTradeCommand(seat, partner)).IsSuccess, Is.True);
        proposer.CatchUp();
        Assert.That(proposer.Match.GetPlayerView(seat).OwnResources[offer.RequestedResource], Is.EqualTo(before + 1));
        Assert.That(proposer.Match.GetPlayerView(seat).PendingOpenTrade, Is.Null);
    }

    [Test]
    public void AnOpenOfferDoesNotWaitForPeopleWhoNeverAnswer()
    {
        var (players, proposer, _) = OpenOffer(4);
        Pass(25);
        foreach (var player in players) player.CatchUp();
        var view = proposer.Match.GetPlayerView(proposer.Match.LocalPlayer);
        Assert.That(view.PendingOpenTrade, Is.Null, "Silence counts as no for everyone after one shared wait.");
        Assert.That(view.Phase, Is.EqualTo(GamePhase.Main));
        Assert.That(proposer.Match.RemainingSeconds, Is.GreaterThan(20f), "The proposer's own time stood still.");
    }

    [Test]
    public void BotsAnswerAnOpenOfferWhileAPersonIsStillThinking()
    {
        var (_, proposer, _) = OpenOffer(2);
        Pass(14);
        proposer.CatchUp();
        var open = proposer.Match.GetPlayerView(proposer.Match.LocalPlayer).PendingOpenTrade;
        if (open == null) return; // Even the person had only one possible answer.
        Assert.That(open.Answers.Count(answer => answer.Accepted.HasValue), Is.GreaterThanOrEqualTo(2));
    }

    /// <summary>Plays until someone can make an offer to everyone that at least one other player is able to accept.</summary>
    private (TestPlayer[] Players, TestPlayer Proposer, ProposeOpenTradeCommand Offer) OpenOffer(int people)
    {
        var players = Queue(new[] { "Bia", "Leo", "Ana", "Rui" }.Take(people).ToArray());
        if (people < 4)
        {
            Pass(31);
            foreach (var player in players) player.Poll();
        }
        var session = _server.Rooms[0].Session;
        for (var step = 0; step < 4000; step++)
        {
            foreach (var player in players) player.CatchUp();
            var acting = players.FirstOrDefault(player => player.Match.GetLegalCommands(player.Match.LocalPlayer).Count > 0);
            if (acting == null)
            {
                Pass(1);
                continue;
            }
            var me = acting.Match.LocalPlayer;
            var legal = acting.Match.GetLegalCommands(me);
            var offer = legal.OfType<ProposeOpenTradeCommand>().FirstOrDefault(candidate => candidate.RequestedAmount == 1 &&
                Enumerable.Range(0, 4).Select(value => new PlayerId(value)).Any(other => other != me && session.GetPlayerView(other).OwnResources[candidate.RequestedResource] > 0));
            Assert.That(acting.Match.SubmitCommand((GameCommand?)offer ?? legal[0]).IsSuccess, Is.True);
            if (offer != null) return (players, acting, offer);
        }
        throw new InvalidOperationException("No open offer was ever possible.");
    }

    // ---- identity and abuse ----

    [Test]
    public void OpeningASecondWindowTakesOverFromTheFirst()
    {
        var first = Join("Bia");
        var second = Join("Bia", first.Client.Token);
        first.Poll();
        Assert.That(first.Error, Is.EqualTo(OnlineErrors.OpenedElsewhere));
        Assert.That(second.Client.Status, Is.EqualTo(OnlineStatus.Idle));
        Assert.That(_server.ConnectedPlayers, Is.EqualTo(1));
    }

    [Test]
    public void BadIntroductionsAreRefused()
    {
        Assert.That(Introduce(new HelloMessage { Protocol = 99, Nickname = "Bia" }), Is.EqualTo(OnlineErrors.OutdatedClient));
        Assert.That(Introduce(new HelloMessage { Protocol = MessageCodec.ProtocolVersion, Nickname = "<b>Bia</b>" }), Is.EqualTo(OnlineErrors.InvalidNickname));
        Assert.That(Introduce(new JoinQueueMessage()), Is.EqualTo(OnlineErrors.BadRequest));

        var player = Join("Bia");
        ((IOnlineTransport)player.Line!).Send("garbage");
        player.Poll();
        Assert.That(player.Error, Is.EqualTo(OnlineErrors.BadRequest));
        Assert.That(_server.ConnectedPlayers, Is.Zero);
    }

    [Test]
    public void SilentConnectionsAreClosedAndAFullServerSaysSo()
    {
        var line = new TestPlayer.MemoryLine(_server, []);
        Pass(11);
        Assert.That(line.State, Is.EqualTo(TransportState.Closed));

        _options.MaxConnections = 1;
        Join("Bia");
        var frames = new List<string>();
        _ = new TestPlayer.MemoryLine(_server, frames);
        Assert.That(frames.Single(), Does.Contain(OnlineErrors.ServerFull));
    }

    // ---- helpers ----

    private TestPlayer Join(string name, string? token = null)
    {
        var player = new TestPlayer(_server, name, token);
        _players.Add(player);
        return player;
    }

    private TestPlayer[] Queue(params string[] names)
    {
        var players = names.Select(name => Join(name)).ToArray();
        foreach (var player in players) player.Client.JoinQueue();
        foreach (var player in players) player.Poll();
        return players;
    }

    private void Pass(double seconds)
    {
        for (var passed = 0d; passed < seconds - 1e-9; passed += 0.1) _server.Tick(TimeSpan.FromSeconds(0.1));
    }

    private static void Send(TestPlayer player, object message) => ((IOnlineTransport)player.Line!).Send(MessageCodec.Encode(message));

    private string? Introduce(object message)
    {
        var frames = new List<string>();
        IOnlineTransport line = new TestPlayer.MemoryLine(_server, frames);
        line.Send(MessageCodec.Encode(message));
        return (MessageCodec.Decode(frames.Single()) as ErrorMessage)?.Code;
    }

    private static IEnumerable<JObject> EventsSentTo(TestPlayer player) => player.Frames.Select(frame => MessageCodec.Decode(frame))
        .OfType<MatchUpdateMessage>().SelectMany(update => update.Events!.Cast<JObject>());
}
