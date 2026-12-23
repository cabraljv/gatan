using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;

namespace Camitan.Session
{
    /// <summary>Scopes events to one seat, the way <see cref="PlayerView"/> scopes state: whatever a player may not know leaves as null.</summary>
    public static class GameEventPrivacy
    {
        public static IReadOnlyList<GameEvent> ForViewer(IReadOnlyList<GameEvent> events, PlayerId viewer)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            return Array.AsReadOnly(events.Select(gameEvent => ForViewer(gameEvent, viewer)).ToArray());
        }

        private static GameEvent ForViewer(GameEvent gameEvent, PlayerId viewer)
        {
            switch (gameEvent)
            {
                case DevelopmentCardPurchasedEvent bought when bought.PlayerId != viewer:
                    return new DevelopmentCardPurchasedEvent(bought.PlayerId, null);
                case ResourceStolenEvent stolen when stolen.Thief != viewer && stolen.Victim != viewer:
                    return new ResourceStolenEvent(stolen.Thief, stolen.Victim, null);
                default:
                    return gameEvent;
            }
        }
    }
}
