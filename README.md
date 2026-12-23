# Camitan

Camitan is a turn-based, hex-board strategy game about producing resources, trading, building, and expanding. The board is a living 2.5D diorama: workers walk out to chop, mine, and herd when the dice are rolled, and buildings rise from the ground as you build. Lighting and camera take inspiration from Civilization VI.

v1 targets single-player (1 human vs 3 adaptive bots) on Windows and [in the browser](https://gatan.cabraljv.dev) ([how it is published](.docs/guides/web-deploy.md)). The architecture is platform-agnostic and prepared for mobile and online multiplayer.

## Requirements

- Unity `6000.6.5f1` with the Universal Render Pipeline (URP)
- .NET SDK 8+ (for pure-module tests and tools)
- Blender (for the art pipeline)

Open this folder from Unity Hub or open the project with the Unity CLI.

## Documentation

- [Game design overview](.docs/design/00-overview.md)
- [Architecture](.docs/architecture/README.md)
- [Roadmap](.docs/design/06-roadmap.md)
- [Architecture decision records](.docs/adr/README.md)
- [AGENTS.md](AGENTS.md): conventions for contributors and coding agents
