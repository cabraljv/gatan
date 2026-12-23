# Camitan

Camitan is a turn-based, hex-board strategy game about producing resources, trading, building, and expanding. The board is a living 2.5D diorama: workers walk out to chop, mine, and herd when the dice are rolled, and buildings rise from the ground as you build. Lighting and camera take inspiration from Civilization VI.

It runs in the browser and on Windows, alone against three bots or online with a matchmaking queue.

## Requirements

- Unity `6000.6.5f1` with the Universal Render Pipeline (URP)
- .NET SDK 9 (for the game server, pure-module tests, and tools)
- Unity's Web Build Support module (for the browser player)
- Blender (for the art pipeline)

Open this folder from Unity Hub or open the project with the Unity CLI.

## Play online in a browser

`scripts/build-web.ps1` builds the browser player and `server/` hosts it together with the matches. See [Web player and server](.docs/guides/web-and-server.md).

## Documentation

- [Game design overview](.docs/design/00-overview.md)
- [Architecture](.docs/architecture/README.md)
- [Roadmap](.docs/design/06-roadmap.md)
- [Architecture decision records](.docs/adr/README.md)
- [AGENTS.md](AGENTS.md): conventions for contributors and coding agents
