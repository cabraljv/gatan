# ADR 0022: Releases published on the homelab

- Status: Accepted; where the web player is built was superseded by [ADR 0023](0023-web-player-built-on-the-pc.md)
- Date: 2026-12-23
- Builds on: ADR 0020 (web player) and ADR 0021 (online play)

## Context

A link is the easiest way to let people play. The author's home server already publishes apps at `*.cabraljv.dev`, but it cannot build Unity projects: the Editor needs a license and more memory than the server has free. Online matches need a running server, not only static files.

## Decision

- Publishing a GitHub release puts the game online at `https://gatan.cabraljv.dev`.
- A GitHub runner builds everything: the web player with GameCI, through the same `WebBuild` entry point as `scripts/build-web`, and the game server with `dotnet publish`.
- A self-hosted runner packs both into one image (`deploy/web/Dockerfile`) and replaces the container. The game server delivers the page, so the player and `/ws` share one address and always have the same version.
- Container, routes, tunnel, and limits live in `cabraljv/homelab`. The image keeps to its contract: port 8080, `/healthz`, a read-only file system, no root, 128 MB of memory, and `wget` for the health check.

## Alternatives considered

- nginx for the files and a second container for the matches: two images and a route to keep in step, for files the game server already delivers correctly.
- Building the server inside the image: the .NET SDK would take about 1 GB of the home server's disk.

## Consequences

- A deployment restarts the server and ends running matches (ADR 0021). `/healthz` tells whether someone is playing.
- Rolling back builds the old tag again and uses GitHub Actions minutes.
- The Unity license is a repository secret; when it expires, the build fails before anything changes on the server.
