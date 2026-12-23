# ADR 0020: Browser player with Unity Web (WebAssembly)

- Status: Accepted
- Date: 2026-12-22

## Context

The whole game must run in a browser, without an installation. The rules, bots, and presentation already exist as C# in Unity.

## Decision

- Ship the existing Unity project as a Unity Web build: IL2CPP to WebAssembly, WebGL 2, one thread.
- `Assets/Editor/CamitanWebBuild.cs` holds every web player setting. `scripts/build-web` runs it in a synchronized project copy (`Builds/WebProject`), so an open editor never switches platform.
- Files are gzip-compressed, not brotli: browsers accept brotli only over https, and a home server may start on plain http.
- Code that runs in the player never blocks: no `WaitForCompletion`, threads, or .NET sockets. Localization starts from the saved locale and later choices apply when its tables have loaded.
- Assemblies filled through reflection (Json.NET documents) are kept whole in `Assets/Camitan/App/link.xml`.

## Alternatives considered

- A TypeScript/Three.js client: a smaller download, but it rebuilds the board, HUD, and animations and leaves two clients to maintain.
- Pixel streaming from the server: needs a GPU at home for every player.
- WebGPU: still experimental in Unity, and WebGL 2 draws the game correctly.

## Consequences

- The first visit downloads tens of megabytes; hashed file names let browsers cache them for good.
- Browsers pause hidden tabs, so anything timed by the player can stand still. Online time is kept by the server (ADR 0021).
- Quit does not exist on the web, and fullscreen only works after a click.
