# Game module instructions

- Keep this package engine-independent (`noEngineReferences: true`) and deterministic.
- Depend only on `com.camitan.foundation`; never reference bots, session, or Unity APIs.
- Keep rule logic integer-only and independent of collection iteration order.
- Commands are validated by `GameEngine` before deterministic domain events mutate state; expose legality lists for UI and bots.
- `RulesConfig` owns costs, piece/deck supplies, discard threshold, victory target, award thresholds, and award points; rule values must not become constants in engine flows.
- Main-phase legal commands include building, development-card purchases, maritime/domestic trades, and turn end. Award holders and scores derive from current placements and each player's played knights.
- Keep the development deck represented by remaining count and deterministic draws; do not expose its order.
- Keep engine state read-only to callers; only the engine applies commands. Clone must preserve state and random stream for event replay.
- Keep `PlayerView` and `PublicPlayerView` immutable and free of session/presentation dependencies. The projection includes public placements/cities/roads, public VP/award stats, bandit location, and winner; only the viewer gets own resource types, own development cards (all and bought-this-turn), and total score; opponents expose only a development-card count. `PlayerView.Rules` carries the match `RulesConfig`.
- Tests live in `Tests~/` and reference the Runtime project; run with `dotnet test`.
- Legal commands must never depend on another player's hidden cards; domestic proposals use only the target's hand size.
- GameOver exposes the winner; check victory after the current player acts and when a turn advances to its owner. Keep award ties with the incumbent, and set a broken award aside when no eligible leader is unique.
- Update `.docs/modules/game.md` when public contracts change.
- Production events include immutable per-hex `TileResourceGrant` sources whose sum equals the actual payout, including bank shortages.
