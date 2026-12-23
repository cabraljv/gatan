using Camitan.Bots;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Online;
using Camitan.Session;

namespace Camitan.Server;

/// <summary>
/// One running match: the authoritative engine, its clocks, and four seats. Each seat only ever receives its own view,
/// its own legal commands, and events without other players' secrets. Not thread-safe; the game loop owns it.
/// </summary>
internal sealed class MatchRoom
{
    public const int SeatCount = 4;
    private const int MissedTurnsBeforeAbsent = 2;
    private static readonly string[] BotNames = ["Milo", "Luna", "Pipoca", "Nino"];
    private static readonly BotPersonality[] Personalities = Enum.GetValues<BotPersonality>();

    private readonly ServerOptions _options;
    private readonly Random _random;
    private readonly LocalGameSession _session;
    private readonly BotTurnScheduler _bots;
    private readonly Seat[] _seats;
    private PlayerView _view;
    private int _sequence;
    private int _offersThisTurn;
    /// <summary>The update that opened the current offer to everyone.</summary>
    private int _openOfferSequence;
    private double _turnSeconds;
    private double _responseSeconds;
    private double _presentationSeconds;
    private double _botSeconds;
    /// <summary>Who holds up the turn: the player asked, or the proposer of an offer that everyone answers at once.</summary>
    private (GamePhase Phase, PlayerId Player)? _response;

    /// <param name="random">Decides seating and pacing; only the server sees the match seed, which predicts every dice roll.</param>
    public MatchRoom(string id, IReadOnlyList<Player> players, ServerOptions options, ulong seed, Random random)
    {
        if (players.Count is < 1 or > SeatCount) throw new ArgumentException("A match takes one to four people.", nameof(players));
        Id = id;
        _options = options;
        _random = random;
        var people = players.Cast<Player?>().Concat(Enumerable.Repeat<Player?>(null, SeatCount - players.Count)).ToArray();
        random.Shuffle(people);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _seats = people.Select((player, index) => new Seat(new PlayerId(index), player, player == null ? string.Empty : UniqueName(player.Nickname, names))).ToArray();
        foreach (var seat in _seats.Where(seat => seat.Owner == null)) seat.Name = UniqueName(BotNames[seat.Id.Value], names);

        var ids = _seats.Select(seat => seat.Id).ToArray();
        _session = new LocalGameSession(new MatchSetup(seed, new RulesConfig(victoryPointTarget: options.VictoryPointTarget),
            BoardLayout.CreateStandard(), new BalancedRandomBoardGenerator(), ids, ids));
        // Every seat has a bot at hand: it steps in for people who leave, lose their connection, or run out of time.
        _bots = new BotTurnScheduler(_session, _seats.Select(seat => new BotSeat(seat.Id, new HeuristicBotStrategy(),
            seed + 1103UL * (ulong)(seat.Id.Value + 1), Personalities[random.Next(Personalities.Length)])));
        _view = _session.GetPlayerView(ids[0]);
        ResetTurnClock();
        _botSeconds = NextBotDelay();
        foreach (var player in players) player.Room = this;
        foreach (var seat in _seats) SendStart(seat);
    }

    public string Id { get; }
    public bool IsOver => _view.Phase == GamePhase.GameOver;
    /// <summary>True while someone still owns a seat, connected or not.</summary>
    public bool HasPeople => _seats.Any(seat => seat.Owner != null);
    internal LocalGameSession Session => _session;

    /// <summary>Applies a player's decision. Decisions made on an older state are refused, however they would play out now.</summary>
    public void Submit(Player player, SubmitCommandMessage message)
    {
        var seat = SeatOf(player);
        if (seat == null) return;
        if (!TryDecode(message, out var command) || !IsCurrent(message.BasedOn, command) || command.PlayerId != seat.Id || !LegalFor(seat.Id).Contains(command))
        {
            player.Send(new CommandRejectedMessage { BasedOn = message.BasedOn });
            return;
        }
        seat.MissedTurns = 0;
        Apply(command);
    }

    /// <summary>Answers to one open offer cross on their way here, so they stay valid until the offer closes.</summary>
    private bool IsCurrent(int basedOn, GameCommand command) => basedOn == _sequence ||
        _view.PendingOpenTrade != null && (command is RespondDomesticTradeCommand or CloseOpenTradeCommand) && basedOn >= _openOfferSequence && basedOn < _sequence;

    /// <summary>Sends a returning player everything needed to continue.</summary>
    public void Reconnect(Player player)
    {
        var seat = SeatOf(player);
        if (seat == null) return;
        seat.AwaySeconds = 0;
        SendStart(seat);
        SendSeats(except: seat);
    }

    public void ConnectionLost(Player player)
    {
        if (SeatOf(player) != null) SendSeats();
    }

    /// <summary>Hands the player's seat to a bot for good.</summary>
    public void Leave(Player player)
    {
        var seat = SeatOf(player);
        if (seat == null) return;
        seat.Owner = null;
        player.Room = null;
        SendSeats();
    }

    /// <summary>Releases everyone, for a finished match.</summary>
    public void Close()
    {
        foreach (var seat in _seats)
        {
            if (seat.Owner != null) seat.Owner.Room = null;
            seat.Owner = null;
        }
    }

    public void Tick(TimeSpan elapsed)
    {
        if (IsOver) return;
        var seconds = elapsed.TotalSeconds;
        foreach (var seat in _seats)
            if (seat.Owner is { Connection: null }) seat.AwaySeconds += seconds;

        // Watching an action costs nobody thinking time.
        if (_presentationSeconds > 0)
        {
            _presentationSeconds -= seconds;
            return;
        }

        // An offer to everyone waits for several seats: those that need no person go first and never wait for the others.
        var actors = ActingSeats();
        var actor = actors.FirstOrDefault(seat => HasOnlyAnswer(seat) || IsPlayedByBot(seat)) ?? actors[0];
        var onlyAnswer = HasOnlyAnswer(actor);
        if (onlyAnswer || IsPlayedByBot(actor))
        {
            _botSeconds -= seconds;
            if (_botSeconds > 0) return;
            if (onlyAnswer) Apply(LegalFor(actor.Id)[0]);
            else PlayBot(actor);
            return;
        }

        if (_response.HasValue) _responseSeconds -= seconds;
        else _turnSeconds -= seconds;
        if (RemainingSeconds > 0) return;
        if (!_response.HasValue) actor.MissedTurns++;
        foreach (var seat in actors) Expire(seat);
    }

    /// <summary>The seats whose decision the match waits for right now.</summary>
    private Seat[] ActingSeats() => _view.Phase == GamePhase.AwaitingTradeResponse && _view.PendingOpenTrade is { } open
        ? open.Answers.Where(answer => !answer.Accepted.HasValue).Select(answer => _seats[answer.Player.Value]).ToArray()
        : [_seats[_view.CurrentPlayerId.Value]];

    private bool HasOnlyAnswer(Seat seat) => _view.Phase == GamePhase.AwaitingTradeResponse && LegalFor(seat.Id).Count == 1;

    private bool IsPlayedByBot(Seat seat) => seat.Owner == null || seat.AwaySeconds >= _options.BotTakeoverSeconds;

    private double RemainingSeconds => _response.HasValue ? _responseSeconds : _turnSeconds;

    /// <summary>Ends an expired turn, or takes one mandatory decision at a time until it can end.</summary>
    private void Expire(Seat seat)
    {
        var legal = LegalFor(seat.Id);
        var simple = legal.FirstOrDefault(command => command is EndTurnCommand or RollDiceCommand
            or RespondDomesticTradeCommand { Accept: false } or CloseOpenTradeCommand { Partner: null });
        if (simple != null) Apply(simple);
        else PlayBot(seat);
    }

    private void PlayBot(Seat seat)
    {
        var played = _bots.ExecuteCommandFor(seat.Id);
        if (played.IsSuccess && played.Value.Executed) Publish(played.Value.Events);
        else Apply(LegalFor(seat.Id)[0]);
    }

    private void Apply(GameCommand command)
    {
        var applied = _session.SubmitCommand(command);
        if (applied.IsFailure) throw new InvalidOperationException($"Match {Id} refused its own legal command: {applied.Error}");
        Publish(applied.Value);
    }

    private void Publish(IReadOnlyList<GameEvent> events)
    {
        var before = _view;
        _view = _session.GetPlayerView(_seats[0].Id);
        _sequence++;
        if (events.Any(gameEvent => gameEvent is DomesticTradeProposedEvent or OpenTradeProposedEvent)) _offersThisTurn++;
        if (events.Any(gameEvent => gameEvent is OpenTradeProposedEvent)) _openOfferSequence = _sequence;
        if (events.Any(gameEvent => gameEvent is TurnEndedEvent or SetupCompletedEvent) ||
            _view.Phase == GamePhase.Setup && (before.SetupRound != _view.SetupRound || before.CurrentPlayerId != _view.CurrentPlayerId))
        {
            _offersThisTurn = 0;
            ResetTurnClock();
        }
        var response = _view.Phase is GamePhase.AwaitingTradeResponse or GamePhase.Discarding
            ? (_view.Phase, _view.PendingOpenTrade?.Proposer ?? _view.CurrentPlayerId)
            : ((GamePhase, PlayerId)?)null;
        if (response != _response) _responseSeconds = _options.ResponseSeconds;
        _response = response;
        _presentationSeconds = events.Sum(PresentationSeconds);
        _botSeconds = NextBotDelay();
        foreach (var seat in _seats) seat.Owner?.Send(UpdateFor(seat, events));
    }

    private void ResetTurnClock() => _turnSeconds = TurnBudget;

    private double TurnBudget => _seats[_view.CurrentPlayerId.Value].MissedTurns >= MissedTurnsBeforeAbsent
        ? Math.Min(_options.AbsentTurnSeconds, _options.TurnSeconds)
        : _options.TurnSeconds;

    /// <summary>About how long clients need to show an event at normal speed; the clocks stand still for it.</summary>
    private static double PresentationSeconds(GameEvent gameEvent) => gameEvent switch
    {
        DiceRolledEvent => 2.2,
        SetupSettlementPlacedEvent or SetupRoadPlacedEvent or SettlementBuiltEvent or CityBuiltEvent or RoadBuiltEvent or BanditMovedEvent => 3.2,
        _ => 0.55
    };

    private double NextBotDelay()
    {
        var legal = LegalFor(_view.CurrentPlayerId);
        return legal.Count <= 2 ? 0.45 + _random.NextDouble() * 0.65 : 1.1 + _random.NextDouble() * 1.7;
    }

    private IReadOnlyList<GameCommand> LegalFor(PlayerId player)
    {
        var legal = _session.GetLegalCommands(player);
        return _offersThisTurn < _options.TradeOffersPerTurn ? legal : legal.Where(command =>
            command is not (ProposeDomesticTradeCommand or ProposeOpenTradeCommand)).ToArray();
    }

    private static bool TryDecode(SubmitCommandMessage message, out GameCommand command)
    {
        command = null!;
        if (message.Command == null) return false;
        try
        {
            command = GameCommandCodec.FromJson(message.Command);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException or Newtonsoft.Json.JsonException)
        {
            return false;
        }
    }

    private Seat? SeatOf(Player player) => _seats.FirstOrDefault(seat => seat.Owner == player);

    private void SendStart(Seat seat) => seat.Owner?.Send(new MatchStartedMessage
    {
        MatchId = Id,
        Seat = seat.Id.Value,
        Seats = DescribeSeats(),
        Board = GameWire.EncodeBoard(_view.Board),
        VictoryPointTarget = _options.VictoryPointTarget,
        Update = UpdateFor(seat, [])
    });

    private void SendSeats(Seat? except = null)
    {
        var message = new SeatsChangedMessage { Seats = DescribeSeats() };
        foreach (var seat in _seats)
            if (seat != except) seat.Owner?.Send(message);
    }

    private SeatDocument[] DescribeSeats() => _seats.Select(seat => new SeatDocument
    {
        Player = seat.Id.Value,
        Nickname = seat.Name,
        IsBot = seat.Owner == null,
        IsConnected = seat.Owner == null || seat.Owner.Connection != null
    }).ToArray();

    private MatchUpdateMessage UpdateFor(Seat seat, IReadOnlyList<GameEvent> events) => new()
    {
        Sequence = _sequence,
        View = GameWire.EncodeView(_session.GetPlayerView(seat.Id)),
        Legal = GameWire.EncodeLegal(LegalFor(seat.Id)),
        Events = GameWire.EncodeEvents(GameEventPrivacy.ForViewer(events, seat.Id)),
        RemainingMilliseconds = (int)(Math.Max(0, RemainingSeconds) * 1000),
        TotalMilliseconds = (int)((_response.HasValue ? _options.ResponseSeconds : TurnBudget) * 1000)
    };

    /// <summary>Two people may use the same nickname; inside a match the second becomes "Name 2".</summary>
    private static string UniqueName(string nickname, HashSet<string> taken)
    {
        var name = nickname;
        for (var number = 2; !taken.Add(name); number++) name = $"{nickname} {number}";
        return name;
    }

    private sealed class Seat(PlayerId id, Player? owner, string name)
    {
        public PlayerId Id { get; } = id;
        /// <summary>The person in this seat; null when a bot has it for good.</summary>
        public Player? Owner { get; set; } = owner;
        public string Name { get; set; } = name;
        public double AwaySeconds { get; set; }
        public int MissedTurns { get; set; }
    }
}
