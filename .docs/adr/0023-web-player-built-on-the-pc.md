# ADR 0023: The released web player is built on the author's PC

- Status: Accepted
- Date: 2026-12-23
- Supersedes: the GameCI build in ADR 0022; the rest of that decision stands

## Context

GameCI activates Unity with an account password and a license file (`Unity_lic.ulf`). The author signs in to Unity with Google, and Unity 6 keeps a personal license in another format, so that file does not exist. Working around both would leave account credentials on GitHub for a fragile activation.

## Decision

- `scripts/release.ps1 <version>` builds the web player on the PC and attaches it to the GitHub release as `web-player.tar`.
- The script releases only a clean `main` that matches the remote, so the player always comes from the tagged code.
- The workflow downloads the player from the release, builds the game server, and deploys both as before.

## Consequences

- No Unity credentials on GitHub, and a deployment takes minutes instead of a full project import.
- A new version needs this PC, or another one with Unity. Rolling back does not: every release keeps its player.
