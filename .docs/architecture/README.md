# Architecture

| Document | Content |
|---|---|
| [layers-and-modules.md](layers-and-modules.md) | Layers, module catalog, dependency rules, extension points |
| [repository-layout.md](repository-layout.md) | Folder tree and the standard module template |
| [command-event-flow.md](command-event-flow.md) | The deterministic command → validation → events engine and how presentation consumes it |
| [testing-strategy.md](testing-strategy.md) | Test pyramid, tools, quality gates, fixtures |

## Architecture in one paragraph

Gatan (code name Camitan) is a set of modules shipped as embedded UPM packages. The game rules, bots, and session logic are **pure C#** (no `UnityEngine`), deterministic, and tested with `dotnet test` in seconds. Unity is a presentation shell: it sends **commands** to an `IGameSession`, receives **domain events** plus a `PlayerView`, and plays events through an animation queue. The same pure modules run inside the authoritative server for online matches ([ADR 0021](../adr/0021-online-play.md)).
