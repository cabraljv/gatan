#nullable enable
using System.Collections.Generic;
using Camitan.Game.Rules;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>What only online matches show: absent players, a lost connection, and controls without save or pause.</summary>
    public sealed partial class GameHudController
    {
        private readonly HashSet<PlayerId> _awaySeats = new HashSet<PlayerId>();
        private bool _online;

        /// <summary>Adapts the menus and controls to a match on the server. Call after <see cref="Initialize"/>, which resets it.</summary>
        public void SetOnline(bool online)
        {
            _online = online;
            Refresh();
        }

        /// <summary>Marks a player without a connection and announces the change.</summary>
        public void SetSeatAway(PlayerId player, bool away)
        {
            if (!(away ? _awaySeats.Add(player) : _awaySeats.Remove(player))) return;
            SeatView(player)?.Root.EnableInClassList("hud-seat--away", away);
            AnnounceSeat(player, away ? GameHudTextKeys.OnlineSeatAway : GameHudTextKeys.OnlineSeatBack);
        }

        /// <summary>Announces that a player left and a bot has the seat now.</summary>
        public void AnnounceSeatLeft(PlayerId player)
        {
            _awaySeats.Remove(player);
            SeatView(player)?.Root.EnableInClassList("hud-seat--away", false);
            AnnounceSeat(player, GameHudTextKeys.OnlineSeatLeft);
        }

        /// <summary>Keeps a notice on screen until the player's own connection is back.</summary>
        public void SetConnectionLost(bool lost) => _root?.Q<Label>("connectionNotice")?.EnableInClassList(Hidden, !lost);

        /// <summary>Tells the player that the server refused the last decision.</summary>
        public void ShowActionRejected() => ShowMessage(GameHudTextKeys.MessageActionRejected);

        private void AnnounceSeat(PlayerId player, string key)
        {
            if (CurrentModel != null) ShowMessage(new HudText(key, Seats(CurrentModel).NameOf(player)));
        }

        private void ResetOnlineState()
        {
            _online = false;
            _awaySeats.Clear();
            SetConnectionLost(false);
        }
    }
}
