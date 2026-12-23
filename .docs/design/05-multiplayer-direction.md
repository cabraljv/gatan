# Multiplayer Direction

- Status: Real-time matches with a queue are implemented ([ADR 0021](../adr/0021-online-play.md), which replaces SignalR below with plain WebSockets). Persistence, asynchronous play, and accounts are still direction only.

## Goals

- Online matches with humans and bots mixed.
- Both **real-time** play (everyone online, turn timers) and **asynchronous** play (take your turn whenever, with notifications).
- **Matches persisted on the server**, so players can leave and come back on any device.

## What v1 already guarantees

| v1 decision | Why it matters online |
|---|---|
| Deterministic core with seeded RNG ([ADR 0006](../adr/0006-command-event-deterministic-engine.md)) | The server and clients can replay the same match bit-for-bit. |
| Commands are serializable data | The command type set is the network protocol. |
| Every command carries a `PlayerId`, and the core rejects out-of-turn and foreign commands | Server-side anti-cheat is the same validation that runs locally. |
| `PlayerView` projection ([02-bots-ai.md](02-bots-ai.md)) | The server sends each client only what that seat may know. |
| Presentation talks only to `IGameSession` ([ADR 0011](../adr/0011-game-session-and-multiplayer-direction.md)) | Swapping local for remote does not touch Unity code. |
| Saves are seed + command log ([ADR 0013](../adr/0013-replay-based-saves.md)) | Server persistence is the same log in a database (event sourcing). |

## Session abstraction

```
Unity client ──Command──▶ IGameSession ──▶ engine (core)
             ◀── Events + PlayerView ──┘
```

- **v1:** `LocalGameSession` runs the engine and the bots in-process.
- **Future:** `RemoteGameSession` sends commands over a WebSocket and receives events and the `PlayerView` from the server. The Unity layer cannot tell the difference.

## Server direction

The preferred server is **ASP.NET Core + SignalR**, an authoritative server that reuses the pure packages (`foundation`, `game`, `bots`, `session`) directly.

- Rooms map to SignalR groups. Bots run server-side for online matches.
- Persistence stores the match header (seed, rules config, seats, version) plus an append-only command log per match. The state is rebuilt by replay, with snapshots for long matches.
- Async play adds turn notifications (push) and per-turn deadlines.
- Reconnect: the client receives a fresh `PlayerView` plus the events it missed.

Alternatives considered, to be revisited with an ADR when multiplayer starts:

- **Unity Multiplayer Services (Relay/Lobby)** is faster to start but gives less control and is weaker against cheating, and async play is awkward.
- **Netcode for GameObjects** is designed for real-time action games, not turn-based authoritative play.

## Versioning

Commands, events, and saves carry a schema version from v1. The server must reject or migrate mismatched client versions, and old saves become migration tests.
