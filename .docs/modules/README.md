# Modules

One file per module: `<module>.md` (e.g. `game.md` for `com.camitan.game`). Each file is created together with its module and covers:

1. Purpose and boundaries (what it owns, what it must not do)
2. Public API and contracts
3. Internal structure (feature folders)
4. Extension points
5. Testing approach and notable fixtures
6. Related ADRs

## Modules

| Module | Doc | Status |
|---|---|---|
| `com.camitan.foundation` | [foundation.md](foundation.md) | Done (M0–M1) |
| `com.camitan.game` | [game.md](game.md) | Done (M0–M5) |
| `com.camitan.session` | [session.md](session.md) | Done (M5) |
| `com.camitan.bots` | [bots.md](bots.md) | Heuristic done (M6); ISMCTS planned (M9) |
| `com.camitan.content` | [content.md](content.md) | Diorama models, theme, and HUD image assets (M8, in progress) |
| `com.camitan.presentation.board` | [presentation-board.md](presentation-board.md) | Themed rendering (M8, in progress) |
| `com.camitan.presentation.ui` | [presentation.ui.md](presentation.ui.md) | "Patada" HUD and menus |
| `com.camitan.online` | [online.md](online.md) | Protocol, client, and remote session |
| `com.camitan.presentation.audio` | [presentation-audio.md](presentation-audio.md) | Effects and sea ambience |

See [../architecture/layers-and-modules.md](../architecture/layers-and-modules.md) for the catalog and dependency rules.
