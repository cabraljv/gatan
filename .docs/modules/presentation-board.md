# Presentation: board

`com.camitan.presentation.board` renders the board and public pieces, owns the camera rig and board input, highlights legal targets, and plays event animations. It never evaluates rules.

## Rendering

- `BoardView.Render(BoardDefinition)` / `Render(PlayerView)` rebuild the board from immutable data.
- With a `VisualTheme` assigned (`BoardView.Theme`, serialized as `theme`), `ThemedBoardRenderer` instantiates the theme's models: one tile per hex (variant and 60° rotation from a stable hash of the coordinate), number tokens, harbors on their coastal edges, a sea plane, then settlements, cities, roads, and the bandit. Pieces get a clone of the theme's model material tinted with the player color; harbors use their resource color.
- Without a theme, the procedural graybox (hex prisms, primitive pieces, segment-digit tokens) is used. Tests and the graybox theme share the same entry points.
- Objects are deactivated before deferred destruction so a same-frame re-render in Play Mode never shows duplicates.

## Other components

- `BoardLegalTargetHighlighter`: hex, vertex, and edge markers from legal commands or typed IDs.
- `BoardCameraRig` / `BoardCameraInput`: pan, orbit, and zoom through semantic Input System actions (default pitch 52°, distance 11.5, zoom range 4.5–32).
- `BoardEventAnimationQueue`: ordered `GameEvent` batches with pause, 1x/2x speed, and skip.

## Dependencies

`foundation`, `game` (read-only contracts), `content` (Visual Theme), Input System.

## Testing

EditMode tests in `Tests/Editor/`: `BoardViewTests` (graybox, camera, highlighter, queue) and `BoardViewThemeTests` (themed tiles, determinism, tokens, sea, harbors facing out to sea, player-tinted pieces, bandit height).

`BoardView.PresentProduction(GameEvent)` consumes production source hexes to pulse rewarded tiles. App bridges queue start events; UI supplies localized per-player quantities above each source tile. Queue `IsSuspended` freezes menu playback independently from user animation pause.
