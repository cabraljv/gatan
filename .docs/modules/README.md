# Modules

One file per module: `<module>.md` (e.g. `game.md` for `com.camitan.game`). Each file is created together with its module and covers:

1. Purpose and boundaries (what it owns, what it must not do)
2. Public API and contracts
3. Internal structure (feature folders)
4. Extension points
5. Testing approach and notable fixtures
6. Related ADRs

## Planned modules

| Module | Doc | Status |
|---|---|---|
| `com.camitan.foundation` | `foundation.md` | Planned (M0) |
| `com.camitan.game` | `game.md` | Planned (M0–M4) |
| `com.camitan.session` | `session.md` | Planned (M0, M5) |
| `com.camitan.bots` | `bots.md` | In progress (M6 heuristic) |
| `com.camitan.content` | `content.md` | Planned (M7–M8) |
| `com.camitan.presentation.board` | `presentation-board.md` | Planned (M0, M7) |
| `com.camitan.presentation.ui` | `presentation-ui.md` | Planned (M7) |

See [../architecture/layers-and-modules.md](../architecture/layers-and-modules.md) for the catalog and dependency rules.
