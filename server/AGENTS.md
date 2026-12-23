# Game server instructions

- ASP.NET Core host for online matches and the web player. Rules, bots, and the protocol come from the pure modules in `Packages/`; never reimplement them here.
- `GameServer` (players, queue, matches) and `MatchRoom` (one match) are plain synchronous classes owned by `GameLoop`. Keep them free of threads, clocks, and I/O; time enters through `Tick`.
- Never send a seat anything beyond its `PlayerView`, its legal commands, and `GameEventPrivacy` events. The seed must not leave the server or its logs.
- Treat every message as hostile: size, rate, and content are checked before the engine sees a command.
- Settings live in `appsettings.json` under `Game` (`ServerOptions`); environment variables such as `Game__TurnSeconds` override them.
- Run `dotnet test server/Camitan.Server.Tests`.
- It runs in a container with 128 MB of memory (`deploy/web`, ADR 0022): keep `/healthz`, port 8080, and a read-only file system working.
- Running and hosting: `.docs/guides/web-and-server.md` and `.docs/guides/web-deploy.md`.
