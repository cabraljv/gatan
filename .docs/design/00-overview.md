# Camitan — Game Design Overview

- Status: Draft v1
- Last updated: 2026-12-23

## Vision

Gatan (code name Camitan, see [ADR 0018](../adr/0018-gatan-sticker-ui.md)) is a turn-based, hex-board strategy game about cats, in the tradition of classic resource-trading board games (Catan is the primary design reference). The board is a living 2.5D diorama: when dice are rolled, little characters walk out and chop wood, mine ore, and herd sheep; when something is built, it rises out of the ground. The lighting and camera language take inspiration from Civilization VI, while the art itself is a stylized diorama that can be produced by code (see [03-art-and-animation.md](03-art-and-animation.md)).

## Pillars

1. **Faithful rules, zero ambiguity.** The base-game rules are implemented exactly and every rule is covered by automated tests.
2. **A board that feels alive.** Every meaningful game event has a readable, satisfying animation, and the player controls the pacing (1x / 2x / skip).
3. **Opponents worth playing.** Bots that read the match, adapt their plan, trade, and punish the leader without cheating.
4. **Built to grow.** Platform-agnostic, ready for mobile, multiplayer, new boards, and expansions without rewrites.

## v1 scope

| Area | In v1 |
|---|---|
| Players | 4 seats: 1 human + 3 bots. Player count is a parameter in the core and is never hard-coded. |
| Rules | Full base game per the current reference rulebook (5th edition). See [01-game-rules.md](01-game-rules.md). |
| Boards | Selectable: *Starter* (fixed layout) and *Balanced Random* (seeded generator). Pluggable layouts and generators. |
| Bots | Heuristic bot first, then ISMCTS with opponent modelling, 3 difficulties, and personalities. See [02-bots-ai.md](02-bots-ai.md). |
| Presentation | Graybox first, then the art-as-code pipeline. Event-driven animation queue. |
| Platforms | Browser ([ADR 0020](../adr/0020-web-player.md)) and Windows builds. Mobile-ready input, UI, and quality profile; periodic Android smoke builds. |
| Languages | UI localized from day one: PT-BR and EN. Code and docs in English. |
| Saves | Save/load as seed + command log (replay-based). |

## Explicit non-goals for v1

- Asynchronous online play, accounts, and rankings. Real-time online matches exist ([ADR 0021](../adr/0021-online-play.md)).
- Expansions, 5–6 player boards, and house rules.
- Cross-match bot adaptation (learning the human's style).
- End-to-end (PlayMode) automated tests.
- Monetization.

## Document map

| Document | Content |
|---|---|
| [01-game-rules.md](01-game-rules.md) | Rules scope, components, rule details that become test cases |
| [02-bots-ai.md](02-bots-ai.md) | Bot information model, decision engines, difficulty, testing |
| [03-art-and-animation.md](03-art-and-animation.md) | Art direction, art-as-code pipeline, animation choreography |
| [04-ux-camera-input.md](04-ux-camera-input.md) | Camera, input, UI technology, mobile readiness, localization |
| [05-multiplayer-direction.md](05-multiplayer-direction.md) | Session abstraction, server direction, persistence |
| [06-roadmap.md](06-roadmap.md) | Milestones, starting with the tooling walking skeleton |
| [../architecture/](../architecture/README.md) | Layers, modules, the command/event engine, testing strategy |
| [../adr/](../adr/README.md) | Decision records for every choice above |
| [../glossary.md](../glossary.md) | Domain terms (code ↔ UI ↔ reference game) |

## Intellectual property stance

Game mechanics are referenced, but the brand, art, text, and specific naming of the reference game are not reused. Code and UI use Camitan's own terminology, and all player-facing wording goes through localization so it can be rebranded without code changes. "Catan" may appear in internal design docs only as a design reference. See [ADR 0012](../adr/0012-ip-safe-terminology.md).

## Open questions

| Question | Notes |
|---|---|
| Publishing and monetization model | Undecided. `com.unity.purchasing` came with the template; remove it until needed. |
| 3D AI provider for characters (Meshy vs Tripo) | Decide during the art-pipeline milestone by comparing rig quality and pricing; record as an ADR. |
| Audio direction | Effects and sea ambience are synthesized (ADR 0019). Music is not discussed yet. |
| Minimum mobile hardware target | Needed before the first Android quality pass. |
| Renaming the code identifiers from Camitan to Gatan | Postponed until it is worth its cost (ADR 0018). |
