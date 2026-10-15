#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using Camitan.Foundation.Geometry;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Runtime UI Toolkit HUD. The app owns session construction and event animation.</summary>
    public sealed class GameHudController : MonoBehaviour
    {
        private const string TableName = UiStringCatalog.TableName;
        [SerializeField] private UIDocument? _document;
        private IGameSession? _session;
        private PlayerId _player;
        private VisualElement? _root;
        private VisualElement? _resources;
        private VisualElement? _opponents;
        private VisualElement? _actions;
        private VisualElement? _pauseOverlay;
        private VisualElement? _gameOverBanner;
        private Label? _turnLabel;
        private Label? _phaseLabel;
        private Label? _statusLabel;
        private Label? _messageLabel;
        private Label? _winnerLabel;
        private Label? _victoryPointsLabel;
        private bool _initialized;
        private bool _animationsPaused;
        private readonly List<(LocalizedString String, LocalizedString.ChangeHandler Handler)> _localizedStrings = new List<(LocalizedString, LocalizedString.ChangeHandler)>();

        public event Action<IReadOnlyList<GameEvent>>? EventsSubmitted;
        public event Action<IReadOnlyList<GameCommand>>? LegalCommandsUpdated;
        public event Action<string>? SaveRequested;
        public event Action<bool>? AnimationPauseRequested;
        public event Action<int>? AnimationSpeedRequested;
        public event Action? AnimationSkipRequested;
        public GameHudModel? CurrentModel { get; private set; }

        /// <summary>Connects the HUD to the app-owned session and selected human seat.</summary>
        public void Initialize(IGameSession session, PlayerId player, UIDocument? document = null)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _player = player;
            if (document != null) _document = document;
            if (_document == null) throw new InvalidOperationException("A UIDocument must be assigned before initializing the match HUD.");
            BindVisualTree(_document.rootVisualElement);
            _initialized = true;
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
            Refresh();
        }

        /// <summary>Refreshes the view after external session changes such as bot turns.</summary>
        public void Refresh()
        {
            if (!_initialized || _session == null) return;
            ClearLocalizedStrings();
            var view = _session.GetPlayerView(_player);
            var model = GameHudModel.Create(view, _session.GetLegalCommands(_player));
            CurrentModel = model;
            SetLocalized(_root?.Q<Label>("resourcesTitle"), GameHudTextKeys.Resources);
            SetLocalized(_root?.Q<Label>("opponentsTitle"), GameHudTextKeys.Opponents);
            SetLocalized(_root?.Q<Label>("pauseTitle"), GameHudTextKeys.PauseTitle);
            SetButtonText(_root?.Q<Button>("englishButton"), GameHudTextKeys.English);
            SetButtonText(_root?.Q<Button>("portugueseButton"), GameHudTextKeys.Portuguese);
            SetButtonText(_root?.Q<Button>("resumeButton"), GameHudTextKeys.Resume);
            SetButtonText(_root?.Q<Button>("saveButton"), GameHudTextKeys.Save);
            SetLocalized(_root?.Q<Label>("animationTitle"), GameHudTextKeys.AnimationTitle);
            SetButtonText(_root?.Q<Button>("pauseButton"), GameHudTextKeys.Pause);
            SetButtonText(_root?.Q<Button>("animationPauseButton"), GameHudTextKeys.AnimationPauseToggle);
            SetButtonText(_root?.Q<Button>("animationSpeedOneButton"), GameHudTextKeys.AnimationSpeedOne);
            SetButtonText(_root?.Q<Button>("animationSpeedTwoButton"), GameHudTextKeys.AnimationSpeedTwo);
            SetButtonText(_root?.Q<Button>("animationSkipButton"), GameHudTextKeys.AnimationSkipAll);
            SetLocalized(_turnLabel, GameHudTextKeys.Turn, model.CurrentPlayer.Value + 1);
            SetLocalized(_phaseLabel, PhaseKey(model.Phase));
            SetLocalized(_statusLabel, model.IsGameOver ? GameHudTextKeys.StatusFinished
                : model.CurrentPlayer == _player ? GameHudTextKeys.StatusYourTurn : GameHudTextKeys.StatusWaiting);
            if (model.IsGameOver && model.Winner.HasValue)
            {
                SetLocalized(_winnerLabel, GameHudTextKeys.ResultWinner, model.Winner.Value.Value + 1);
                SetLocalized(_victoryPointsLabel, GameHudTextKeys.ResultVictoryPoints, model.VictoryPoints);
            }
            _gameOverBanner?.EnableInClassList("is-hidden", !model.IsGameOver);
            PopulateResources(model);
            PopulateOpponents(model);
            PopulateActions(model);
            LegalCommandsUpdated?.Invoke(model.LegalCommands);
        }

        /// <summary>Called by the board interaction bridge when a human selects a vertex.</summary>
        public bool TrySubmitVertexTarget(BoardVertexId vertex)
        {
            if (_session == null) return false;
            var command = _session.GetLegalCommands(_player).FirstOrDefault(candidate =>
                candidate is PlaceSetupSettlementCommand setup && setup.Vertex.Equals(vertex) ||
                candidate is BuildSettlementCommand settlement && settlement.Vertex.Equals(vertex) ||
                candidate is UpgradeSettlementToCityCommand city && city.Vertex.Equals(vertex));
            return command != null && Submit(command);
        }

        /// <summary>Called by the board interaction bridge when a human selects an edge.</summary>
        public bool TrySubmitEdgeTarget(BoardEdgeId edge)
        {
            if (_session == null) return false;
            var command = _session.GetLegalCommands(_player).FirstOrDefault(candidate =>
                candidate is PlaceSetupRoadCommand setup && setup.Edge.Equals(edge) ||
                candidate is BuildRoadCommand road && road.Edge.Equals(edge));
            return command != null && Submit(command);
        }

        /// <summary>Called by the board bridge when a human selects one of the legal bandit hexes.</summary>
        public bool TrySubmitHexTarget(AxialCoord hex)
        {
            if (_session == null) return false;
            var moves = _session.GetLegalCommands(_player).OfType<MoveBanditCommand>()
                .Where(command => command.Target == hex).ToArray();
            if (moves.Length == 0) return false;
            if (moves.Length == 1) return Submit(moves[0]);

            if (_actions != null)
            {
                _actions.Clear();
                foreach (var move in moves)
                {
                    if (move.Victim.HasValue) AddVictimChoice(move);
                }
            }
            SetLocalized(_statusLabel, GameHudTextKeys.StatusSelectVictim);
            return true;
        }

        /// <summary>Opens the in-game pause menu.</summary>
        public void ShowPauseMenu(bool visible)
        {
            if (_pauseOverlay == null) return;
            _pauseOverlay.EnableInClassList("is-hidden", !visible);
        }

        /// <summary>Selects one of the supported project locales, provided in the Localization settings.</summary>
        public void SelectLocale(string localeCode)
        {
            if (string.IsNullOrWhiteSpace(localeCode)) throw new ArgumentException("A locale code is required.", nameof(localeCode));
            var locale = LocalizationSettings.AvailableLocales?.Locales.FirstOrDefault(candidate => candidate.Identifier.Code == localeCode);
            if (locale == null) return;
            LocalizationSettings.SelectedLocale = locale;
        }

        private void OnEnable()
        {
            if (_initialized) Refresh();
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
            ClearLocalizedStrings();
        }

        private void HandleLocaleChanged(Locale _) { if (_initialized) Refresh(); }

        private void BindVisualTree(VisualElement root)
        {
            _root = root;
            _resources = root.Q<VisualElement>("resourceList");
            _opponents = root.Q<VisualElement>("opponentsList");
            _actions = root.Q<VisualElement>("actionList");
            _pauseOverlay = root.Q<VisualElement>("pauseOverlay");
            _gameOverBanner = root.Q<VisualElement>("gameOverBanner");
            _turnLabel = root.Q<Label>("turnLabel");
            _phaseLabel = root.Q<Label>("phaseLabel");
            _statusLabel = root.Q<Label>("statusLabel");
            _messageLabel = root.Q<Label>("messageLabel");
            _winnerLabel = root.Q<Label>("winnerLabel");
            _victoryPointsLabel = root.Q<Label>("victoryPointsLabel");
            var english = root.Q<Button>("englishButton");
            var portuguese = root.Q<Button>("portugueseButton");
            var resume = root.Q<Button>("resumeButton");
            var save = root.Q<Button>("saveButton");
            var pause = root.Q<Button>("pauseButton");
            if (english != null) english.clicked += () => SelectLocale("en");
            if (portuguese != null) portuguese.clicked += () => SelectLocale("pt-BR");
            if (resume != null) resume.clicked += () => ShowPauseMenu(false);
            if (save != null) save.clicked += RequestSave;
            if (pause != null) pause.clicked += () => ShowPauseMenu(true);
            var pauseAnimation = root.Q<Button>("animationPauseButton");
            var speedOne = root.Q<Button>("animationSpeedOneButton");
            var speedTwo = root.Q<Button>("animationSpeedTwoButton");
            var skipAnimations = root.Q<Button>("animationSkipButton");
            if (pauseAnimation != null) pauseAnimation.clicked += RequestAnimationPauseToggle;
            if (speedOne != null) speedOne.clicked += () => RequestAnimationSpeed(1);
            if (speedTwo != null) speedTwo.clicked += () => RequestAnimationSpeed(2);
            if (skipAnimations != null) skipAnimations.clicked += RequestAnimationSkip;
        }

        private void PopulateResources(GameHudModel model)
        {
            if (_resources == null) return;
            _resources.Clear();
            foreach (var resource in Enum.GetValues(typeof(ResourceType)).Cast<ResourceType>())
            {
                var row = new VisualElement();
                row.AddToClassList("resource-row");
                var name = new Label();
                name.AddToClassList("resource-name");
                SetLocalized(name, GameHudTextKeys.ForResource(resource));
                var count = new Label(model.Resources.TryGetValue(resource, out var amount) ? amount.ToString() : "0");
                count.AddToClassList("resource-count");
                row.Add(name);
                row.Add(count);
                _resources.Add(row);
            }
        }

        private void PopulateOpponents(GameHudModel model)
        {
            if (_opponents == null) return;
            _opponents.Clear();
            foreach (var opponent in model.Opponents)
            {
                var row = new VisualElement();
                row.AddToClassList("opponent-row");
                var name = new Label();
                name.AddToClassList("opponent-name");
                SetLocalized(name, GameHudTextKeys.OpponentName, opponent.Id.Value + 1);
                var cards = new Label();
                cards.AddToClassList("opponent-count");
                SetLocalized(cards, GameHudTextKeys.OpponentCards, opponent.HandSize);
                row.Add(name);
                row.Add(cards);
                _opponents.Add(row);
            }
        }

        private void PopulateActions(GameHudModel model)
        {
            if (_actions == null) return;
            _actions.Clear();
            if (model.IsGameOver) return;
            if (model.CanRoll) AddCommandButton(GameHudTextKeys.ActionRoll, model.LegalCommands.OfType<RollDiceCommand>().First());
            if (model.CanEndTurn) AddCommandButton(GameHudTextKeys.ActionEndTurn, model.LegalCommands.OfType<EndTurnCommand>().First());
            if (model.LegalSettlementTargets.Count > 0) AddTargetHint(GameHudTextKeys.ActionSetupSettlement, GameHudTextKeys.StatusSelectSettlement);
            if (model.LegalRoadTargets.Count > 0) AddTargetHint(GameHudTextKeys.ActionSetupRoad, GameHudTextKeys.StatusSelectRoad);
            if (model.LegalBuildSettlementTargets.Count > 0) AddTargetHint(GameHudTextKeys.ActionBuildSettlement, GameHudTextKeys.StatusSelectSettlement);
            if (model.LegalBuildRoadTargets.Count > 0) AddTargetHint(GameHudTextKeys.ActionBuildRoad, GameHudTextKeys.StatusSelectRoad);
            if (model.CanUpgradeCity) AddTargetHint(GameHudTextKeys.ActionUpgradeCity, GameHudTextKeys.StatusSelectSettlement);
            if (model.CanBuyDevelopmentCard) AddCommandButton(GameHudTextKeys.ActionBuyDevelopment, model.LegalCommands.OfType<BuyDevelopmentCardCommand>().First());
            if (model.LegalBanditTargets.Count > 0) AddTargetHint(GameHudTextKeys.ActionMoveBandit, GameHudTextKeys.StatusSelectHex);
            foreach (var discard in model.LegalDiscards) AddDiscardButton(discard);
            foreach (var knight in model.LegalKnights) AddCommandButton(GameHudTextKeys.ActionPlayKnight, knight);
            foreach (var roadBuilding in model.LegalRoadBuildingCards) AddCommandButton(GameHudTextKeys.ActionPlayRoadBuilding, roadBuilding);
            foreach (var plenty in model.LegalYearOfPlentyCards) AddResourcePairButton(GameHudTextKeys.ActionPlayYearOfPlenty, plenty, plenty.First, plenty.Second);
            foreach (var monopoly in model.LegalMonopolyCards) AddResourceButton(GameHudTextKeys.ActionPlayMonopoly, monopoly, monopoly.Resource);
            foreach (var proposal in model.LegalDomesticTradeProposals) AddDomesticTradeButton(proposal);
            foreach (var response in model.LegalDomesticTradeResponses)
                AddCommandButton(response.Accept ? GameHudTextKeys.ActionAcceptTrade : GameHudTextKeys.ActionRejectTrade, response);
            foreach (var trade in model.LegalTrades) AddTradeButton(trade);
        }

        private void AddDiscardButton(DiscardResourcesCommand command)
        {
            var summary = string.Join(", ", command.Resources.Where(pair => pair.Value > 0)
                .Select(pair => string.Format(Localize(GameHudTextKeys.ResourceCount), Localize(GameHudTextKeys.ForResource(pair.Key)), pair.Value)));
            AddCommandButton(GameHudTextKeys.ActionDiscard, command, summary);
        }

        private void AddVictimChoice(MoveBanditCommand command)
        {
            var button = new Button(() => Submit(command));
            button.AddToClassList("action-button");
            button.text = FormatLocalized(GameHudTextKeys.ActionStealFrom, command.Victim!.Value.Value + 1);
            _actions?.Add(button);
        }

        private void AddResourceButton(string actionKey, GameCommand command, ResourceType resource)
        {
            AddCommandButton(actionKey, command, Localize(GameHudTextKeys.ForResource(resource)));
        }

        private void AddResourcePairButton(string actionKey, GameCommand command, ResourceType first, ResourceType second)
        {
            AddCommandButton(actionKey, command, Localize(GameHudTextKeys.ForResource(first)), Localize(GameHudTextKeys.ForResource(second)));
        }

        private void AddDomesticTradeButton(ProposeDomesticTradeCommand trade)
        {
            AddCommandButton(GameHudTextKeys.ActionDomesticTradeOffer, trade,
                Localize(GameHudTextKeys.ForResource(trade.OfferedResource)), trade.OfferedAmount,
                Localize(GameHudTextKeys.ForResource(trade.RequestedResource)), trade.RequestedAmount,
                trade.Target.Value + 1);
        }

        private string Localize(string key) => LocalizationSettings.StringDatabase.GetLocalizedString(TableName, key);

        private string FormatLocalized(string key, params object[] arguments) => string.Format(Localize(key), arguments);

        private void AddTargetHint(string key, string statusKey)
        {
            if (_actions == null) return;
            var button = new Button(() => SetLocalized(_statusLabel, statusKey));
            button.AddToClassList("action-button");
            SetButtonText(button, key);
            _actions.Add(button);
        }

        private void AddCommandButton(string key, GameCommand command, params object[] arguments)
        {
            if (_actions == null) return;
            var button = new Button(() => Submit(command));
            button.AddToClassList("action-button");
            SetButtonText(button, key, arguments);
            _actions.Add(button);
        }

        private void AddTradeButton(MaritimeTradeCommand trade)
        {
            if (_actions == null) return;
            var button = new Button(() => Submit(trade));
            button.AddToClassList("action-button");
            SetTradeButtonText(button, trade);
            _actions.Add(button);
        }

        private void SetTradeButtonText(Button button, MaritimeTradeCommand trade)
        {
            var give = new LocalizedString(TableName, GameHudTextKeys.ForResource(trade.Give));
            var receive = new LocalizedString(TableName, GameHudTextKeys.ForResource(trade.Receive));
            void UpdateGive(string value) => button.text = value + "  →  " + receive.GetLocalizedString();
            void UpdateReceive(string value) => button.text = give.GetLocalizedString() + "  →  " + value;
            LocalizedString.ChangeHandler giveHandler = UpdateGive;
            LocalizedString.ChangeHandler receiveHandler = UpdateReceive;
            give.StringChanged += giveHandler;
            receive.StringChanged += receiveHandler;
            _localizedStrings.Add((give, giveHandler));
            _localizedStrings.Add((receive, receiveHandler));
            give.RefreshString();
            receive.RefreshString();
        }

        private bool Submit(GameCommand command)
        {
            if (_session == null || !_session.GetLegalCommands(_player).Any(legal => legal.Equals(command))) return false;
            var result = _session.SubmitCommand(command);
            if (!result.IsSuccess)
            {
                SetLocalized(_messageLabel, GameHudTextKeys.StatusActionRejected);
                return false;
            }
            if (_messageLabel != null) _messageLabel.text = string.Empty;
            EventsSubmitted?.Invoke(result.Value);
            Refresh();
            return true;
        }

        private void RequestSave()
        {
            if (_session is LocalGameSession local)
            {
                var result = local.SaveToJson();
                if (result.IsSuccess) SaveRequested?.Invoke(result.Value);
                else SetLocalized(_messageLabel, GameHudTextKeys.StatusActionRejected);
            }
        }

        /// <summary>Toggles event playback pause and notifies the app-owned animation queue.</summary>
        public void RequestAnimationPauseToggle()
        {
            _animationsPaused = !_animationsPaused;
            AnimationPauseRequested?.Invoke(_animationsPaused);
        }

        /// <summary>Requests one of the queue's supported playback speeds.</summary>
        public void RequestAnimationSpeed(int multiplier)
        {
            if (multiplier != 1 && multiplier != 2) throw new ArgumentOutOfRangeException(nameof(multiplier));
            AnimationSpeedRequested?.Invoke(multiplier);
        }

        /// <summary>Requests that the app finish the current and pending visual events immediately.</summary>
        public void RequestAnimationSkip() => AnimationSkipRequested?.Invoke();

        private void SetButtonText(Button? button, string key, params object[] arguments)
        {
            if (button == null) return;
            SetLocalizedCallback(key, arguments, value => button.text = value);
        }

        private void SetLocalized(Label? label, string key, params object[] arguments)
        {
            if (label == null) return;
            SetLocalizedCallback(key, arguments, value => label.text = value);
        }

        private void SetLocalizedCallback(string key, object[] arguments, LocalizedString.ChangeHandler update)
        {
            var localized = new LocalizedString(TableName, key) { Arguments = arguments };
            localized.StringChanged += update;
            _localizedStrings.Add((localized, update));
            localized.RefreshString();
        }

        private void ClearLocalizedStrings()
        {
            foreach (var binding in _localizedStrings) binding.String.StringChanged -= binding.Handler;
            _localizedStrings.Clear();
        }

        private static string PhaseKey(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.Setup: return GameHudTextKeys.PhaseSetup;
                case GamePhase.AwaitingRoll: return GameHudTextKeys.PhaseAwaitingRoll;
                case GamePhase.GameOver: return GameHudTextKeys.PhaseGameOver;
                default: return GameHudTextKeys.PhaseMain;
            }
        }
    }
}
