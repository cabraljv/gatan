# ADR 0021: Online play over plain WebSockets with an authoritative server

- Status: Accepted
- Date: 2026-12-22
- Refines: ADR 0011, which left the server technology open and preferred SignalR

## Context

Online matches must work in the browser player and be hosted on a home server. The SignalR .NET client needs threads and .NET sockets, which a WebAssembly player does not have; wrapping its JavaScript client would add a second runtime dependency for a handful of messages.

## Decision

- **Server:** ASP.NET Core (`server/Camitan.Server`) reusing the pure modules. One process serves the web player and the WebSocket endpoint `/ws`, so the client finds its server next to the page.
- **Protocol:** JSON text frames defined once in `com.camitan.online`, with a protocol version checked in the first message. Transports are polled, never called back.
- **Authority:** clients send commands tied to the update they were decided on. The server validates them with the engine and answers every seat with its own view, legal commands, and events. Secrets (a bought card, a stolen resource, the seed) never leave the server; events carry `null` for what a seat may not know.
- **Time:** the server owns the clocks. A turn has 60 seconds, an answer 20; both stand still while an action is shown.
- **Absence:** a bot plays for a lost connection after 20 seconds and hands the seat back on return. Leaving gives the seat to a bot for good.
- **Identity:** a nickname plus a random token kept by the player. There are no accounts, and nicknames are not unique.
- **Matchmaking:** one queue. Four people start at once; two or three get bots after 30 seconds; anyone waiting can agree to start with bots, which lets a lone player begin right away.
- **Concurrency:** all server state lives on one loop. Time enters through `Tick`, so tests run whole matches in milliseconds.

## Alternatives considered

- SignalR, Netcode for GameObjects, and Unity Relay/Lobby: see above and [05-multiplayer-direction.md](../design/05-multiplayer-direction.md).
- Sending the seed and running the engine on every client: less traffic, but any client could read all hands and future dice.

## Consequences

- Matches live in memory: restarting the server ends them. Persistence as seed plus command log stays open; `LocalGameSession.SaveToJson` already produces it.
- Asynchronous play needs that persistence and accounts first.
- One loop is enough for a home server and limits a single process to the matches one core can run.
