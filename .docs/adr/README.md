# Architecture Decision Records

This directory records durable technical decisions for Camitan.

Create each ADR as `NNNN-short-title.md` and include its status, context, decision, and consequences. Do not rewrite an accepted decision to hide a later change; add a superseding ADR and link the records.

## Index

| ADR | Title | Status |
|---|---|---|
| [0001](0001-urp-3d-diorama.md) | Use the URP 3D template for the 2.5D board | Accepted (platform scope superseded by 0003) |
| [0002](0002-local-git-and-conventional-commits.md) | Use local Git with Conventional Commits | Accepted |
| [0003](0003-platform-agnostic-targets.md) | Platform-agnostic targets with a mobile-ready path | Accepted |
| [0004](0004-modular-upm-packages.md) | Modules as embedded UPM packages with enforced layering | Accepted |
| [0005](0005-pure-core-tested-with-dotnet.md) | Pure C# modules tested with `dotnet test` | Accepted |
| [0006](0006-command-event-deterministic-engine.md) | Deterministic command → validation → events engine | Accepted |
| [0007](0007-test-pyramid-and-tooling.md) | Test pyramid and tooling first | Accepted |
| [0008](0008-bots-playerview-heuristic-then-ismcts.md) | Fair bots via PlayerView, heuristic first, then ISMCTS | Accepted |
| [0009](0009-art-as-code-pipeline.md) | Art as code | Accepted |
| [0010](0010-ui-toolkit-input-system-localization.md) | UI Toolkit, semantic input, and localization from day one | Accepted |
| [0011](0011-game-session-and-multiplayer-direction.md) | Game session abstraction and multiplayer direction | Accepted |
| [0012](0012-ip-safe-terminology.md) | IP-safe terminology and identity | Accepted |
| [0013](0013-replay-based-saves.md) | Replay-based saves with versioned JSON | Accepted |
| [0014](0014-documentation-conventions.md) | Documentation conventions: AGENTS.md per module and `.docs/` | Accepted |
| [0015](0015-player-view-game-contract.md) | Keep the PlayerView contract in the game layer | Accepted |
| [0016](0016-vertex-colored-toon-models.md) | Vertex-colored toon models with an accent mask | Accepted |
| [0017](0017-local-turn-pacing.md) | Local turn pacing | Accepted |
| [0018](0018-gatan-sticker-ui.md) | Gatan identity and the "Patada" UI | Accepted |
| [0019](0019-action-sequences-and-procedural-sound.md) | Action sequences and procedural sound | Accepted |
| [0020](0020-web-player.md) | Browser player with Unity Web | Accepted |
| [0021](0021-online-play.md) | Online play over WebSockets with an authoritative server | Accepted |
| [0022](0022-releases-on-the-homelab.md) | Releases published on the homelab | Accepted, build superseded by 0023 |
| [0023](0023-web-player-built-on-the-pc.md) | The released web player is built on the author's PC | Accepted |
