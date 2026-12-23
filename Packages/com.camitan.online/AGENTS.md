# Online module instructions

- Pure module (`noEngineReferences: true`) shared by the game client and `server/Camitan.Server`. Depend only on session, game, and foundation.
- Everything must run in a browser: no threads, no blocking waits, no .NET sockets outside `SocketTransport`. Transports are polled.
- A new game event needs a form in `GameWire`; a test fails until it has one. A new command goes through `GameCommandCodec`.
- Raise `MessageCodec.ProtocolVersion` when old clients could misread a message.
- `RemoteGameSession` never evaluates rules: legality comes from the server.
- Unity strips unused code; this assembly is kept whole in `Assets/Camitan/App/link.xml`.
- Tests live in `Tests~/`; run `dotnet test` and keep at least 90% line coverage.
- Update `.docs/modules/online.md` when messages or the public contract change.
