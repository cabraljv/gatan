#nullable enable
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>The online screen: a nickname form, then the matchmaking queue. The app owns the connection.</summary>
    public sealed partial class MenuController
    {
        /// <summary>The key press that submitted the name still ends the editing a few frames later.</summary>
        private const long RefocusMilliseconds = 150;

        private bool _wantsBots;

        /// <summary>The player asked for a match under this nickname (not validated here).</summary>
        public event Action<string>? QueueRequested;
        /// <summary>The player left the queue or stopped connecting.</summary>
        public event Action? QueueLeft;
        /// <summary>The player asked for bots in the empty seats, or took that back.</summary>
        public event Action<bool>? StartWithBotsRequested;

        /// <summary>Text of the nickname field; the app fills in the last one used.</summary>
        public string Nickname
        {
            get => _onlineScreen?.Q<TextField>("nicknameField")?.value ?? string.Empty;
            set => _onlineScreen?.Q<TextField>("nicknameField")?.SetValueWithoutNotify(value);
        }

        /// <summary>Shows the nickname form, with the reason when the last attempt ended badly.</summary>
        public void ShowOnlineEntry(string? errorKey = null)
        {
            var error = _onlineScreen?.Q<Label>("onlineError");
            error?.EnableInClassList("cm-hidden", errorKey == null);
            if (errorKey != null) BindText(error, errorKey);
            ShowOnlinePanel(queue: false);
            FocusNickname();
        }

        /// <summary>Shows or updates the waiting panel.</summary>
        public void ShowOnlineQueue(OnlineMenuState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (_onlineScreen == null) return;
            _wantsBots = state.WantsBots;
            if (state.IsQueued) BindText(_onlineScreen.Q<Label>("queueStatus"), MenuTextKeys.OnlineSearching, state.Players.Count, state.SeatCount);
            else BindText(_onlineScreen.Q<Label>("queueStatus"), state.StatusKey);

            var seats = _onlineScreen.Q<VisualElement>("queueSeats");
            while (seats.childCount < state.SeatCount) seats.Add(CreateQueueSeat(seats.childCount));
            for (var index = 0; index < seats.childCount; index++)
            {
                var taken = index < state.Players.Count;
                var name = seats[index].Q<Label>();
                var joined = taken && seats[index].ClassListContains("menu-online__seat--open");
                seats[index].EnableInClassList("menu-online__seat--open", !taken);
                BindText(name, taken ? CommonTextKeys.PlayerBot : MenuTextKeys.OnlineOpenSeat, taken ? new object[] { state.Players[index] } : Array.Empty<object>());
                if (joined) HudMotion.Wobble(seats[index].Q<VisualElement>(className: "cm-cat"));
            }

            var hint = _onlineScreen.Q<Label>("queueHint");
            hint.style.visibility = state.IsQueued ? Visibility.Visible : Visibility.Hidden;
            if (state.BotVotes > 0) BindText(hint, MenuTextKeys.OnlineBotVotes, state.BotVotes, state.Players.Count);
            else if (state.SecondsUntilBots.HasValue) BindText(hint, MenuTextKeys.OnlineBotsIn, state.SecondsUntilBots.Value);
            else BindText(hint, MenuTextKeys.OnlineAloneHint);
            var bots = _onlineScreen.Q<Button>("startWithBotsButton");
            bots.SetEnabled(state.IsQueued);
            bots.EnableInClassList(SelectedClass, state.WantsBots);
            ShowOnlinePanel(queue: true);
        }

        private void BindOnline(VisualElement screen)
        {
            BindText(screen.Q<Label>("onlineTitle"), MenuTextKeys.OnlineTitle);
            BindText(screen.Q<Label>("nicknameHeading"), MenuTextKeys.OnlineNickname);
            BindText(screen.Q<Label>("nicknameHint"), MenuTextKeys.OnlineNicknameHint);
            WireButton(screen, "onlineBackButton", CommonTextKeys.Back, Back);
            WireButton(screen, "joinQueueButton", MenuTextKeys.OnlineJoin, RequestQueue);
            WireButton(screen, "leaveQueueButton", MenuTextKeys.OnlineLeaveQueue, Back);
            WireButton(screen, "startWithBotsButton", MenuTextKeys.OnlineStartWithBots, () => StartWithBotsRequested?.Invoke(!_wantsBots));
            // Enter submits after the field has handled the key itself; stopping the event leaves the field unable to edit.
            var field = screen.Q<TextField>("nicknameField");
            field?.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) field.schedule.Execute(RequestQueue);
            }, TrickleDown.TrickleDown);
        }

        /// <summary>Enter takes the focus out of the text, so it is given back once the event is over.</summary>
        private void FocusNickname()
        {
            var field = _onlineScreen?.Q<TextField>("nicknameField");
            if (field == null) return;
            field.Blur();
            field.schedule.Execute(() =>
            {
                if (CurrentScreen == MenuScreen.Online && !IsQueueShown) field.Focus();
            }).ExecuteLater(RefocusMilliseconds);
        }

        private void RequestQueue() => QueueRequested?.Invoke(Nickname);

        private bool IsQueueShown => _onlineScreen?.Q<VisualElement>("onlineQueue")?.ClassListContains("cm-hidden") == false;

        /// <summary>From the queue back to the nickname, and from there to the main menu.</summary>
        private void BackFromOnline()
        {
            if (!IsQueueShown)
            {
                ShowMainMenu(_hasSavedMatch);
                return;
            }
            QueueLeft?.Invoke();
            ShowOnlineEntry();
        }

        private void ShowOnlinePanel(bool queue)
        {
            if (_onlineScreen == null || CurrentScreen == MenuScreen.Online && IsQueueShown == queue) return;
            _onlineScreen.Q<VisualElement>("onlineEntry").EnableInClassList("cm-hidden", queue);
            _onlineScreen.Q<VisualElement>("onlineQueue").EnableInClassList("cm-hidden", !queue);
            Show(MenuScreen.Online);
        }

        private static VisualElement CreateQueueSeat(int index)
        {
            var seat = new VisualElement();
            seat.AddToClassList("menu-online__seat");
            seat.AddToClassList("menu-online__seat--open");
            var cat = new VisualElement();
            cat.AddToClassList("cm-cat");
            cat.AddToClassList("cat--" + index % 4);
            cat.AddToClassList("menu-online__cat");
            seat.Add(cat);
            var name = new Label();
            name.AddToClassList("cm-display");
            name.AddToClassList("menu-online__name");
            seat.Add(name);
            return seat;
        }
    }
}
