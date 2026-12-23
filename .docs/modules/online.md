# Online module

`com.camitan.online` is everything a client and the server must agree on, plus the client side. It is pure C#; the only platform-specific parts are the two WebSocket transports.

## Protocol

`MessageCodec` writes each message as one JSON text frame with a `type`. `MessageCodec.ProtocolVersion` is checked in the first message; raise it for incompatible changes.

| Client → server | Server → client |
|---|---|
| `hello` (version, nickname, token) | `welcome` (token, nickname, in a match?) |
| `queue.join`, `queue.leave`, `queue.bots` | `queue.status` (names, votes, time until bots) |
| `match.command` (command, `basedOn`) | `match.started` (seat, names, board, first update), `match.update`, `match.rejected` |
| `match.leave` | `match.seats` (bots and lost connections) |
| | `error` (`OnlineErrors` code; the server then closes) |

`GameWire` encodes boards, views, legal commands, and events compactly. Domestic trade offers are sent as grids, because a full hand allows thousands of them. Commands use `GameCommandCodec` from `session`.

## Client

- `OnlineClient` is polled every frame. It connects, introduces the player, queues, and retries lost connections with growing pauses. `Token` identifies the player to the server; the app stores it so a reloaded page returns to its match.
- `RemoteGameSession` implements `IGameSession` for the local seat. `SubmitCommand` only sends; the outcome arrives as an update. Updates wait until `TryAdvance`, so the state never runs ahead of the animations, and there are no legal commands while an answer or an unseen update is outstanding.
- `OnlineTransport.Open` picks the browser's WebSocket (`Plugins/GatanSocket.jslib`) or .NET's. The browser one closes when the page is left: browsers may keep a left page frozen with its connection open, and the match would wait for a player who is gone.

## Verification

`dotnet test Packages/com.camitan.online/Tests~/Camitan.Online.Tests.csproj` plays a whole match through the wire format and drives the client with a scripted connection. `server/Camitan.Server.Tests` plays whole matches between real clients and the real server.

## References

- [ADR 0020: Browser player](../adr/0020-web-player.md)
- [ADR 0021: Online play](../adr/0021-online-play.md)
- [Web player and server guide](../guides/web-and-server.md)
