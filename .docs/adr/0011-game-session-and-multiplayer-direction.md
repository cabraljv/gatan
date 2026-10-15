# ADR 0011: Game Session Abstraction and Multiplayer Direction

- Status: Accepted
- Date: 2026-10-15

## Context

v1 is single-player with bots, but online multiplayer (real-time and asynchronous, with matches persisted on a server) is planned. The presentation must not need rewriting when it arrives.

## Decision

- Presentation talks only to `IGameSession` (send commands; receive events and `PlayerView`). v1 implements `LocalGameSession`, which runs the engine and bots in-process.
- The future `RemoteGameSession` talks to an authoritative server. The preferred direction is ASP.NET Core + SignalR reusing the pure modules, with per-match persistence as seed + config + append-only command log (event sourcing) and snapshots.
- Both real-time and asynchronous play are goals for the server.
- Final server technology is confirmed by a new ADR when multiplayer work starts.

See [../design/05-multiplayer-direction.md](../design/05-multiplayer-direction.md).

## Consequences

- Single-player already exercises the same pipe online play will use.
- The core must validate seat ownership and turn order even offline.
- Schema versioning is required from v1.
