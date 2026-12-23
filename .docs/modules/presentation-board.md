# Presentation: board

`com.camitan.presentation.board` renders the board and public pieces, owns the camera rig and board input, highlights legal targets, and plays event animations. It never evaluates rules.

## Rendering

- `BoardView.Render(BoardDefinition)` / `Render(PlayerView)` rebuild the board from immutable data.
- With a `VisualTheme` assigned (`BoardView.Theme`, serialized as `theme`), `ThemedBoardRenderer` instantiates the theme's models: one tile per hex (variant and 60° rotation from a stable hash of the coordinate), number tokens, harbors on their coastal edges (roads and harbors turn around the vertical axis only, so no direction flips a model), a sea plane, then settlements, cities, roads, and the bandit. Pieces get a clone of the theme's model material tinted with the player color; harbors use their resource color.
- Without a theme, the procedural graybox (hex prisms, primitive pieces, segment-digit tokens) is used. Tests and the graybox theme share the same entry points.
- Objects are deactivated before deferred destruction so a same-frame re-render in Play Mode never shows duplicates.

## Other components

- `BoardLegalTargetHighlighter`: hex, vertex, and edge markers from legal commands or typed IDs.
- `BoardCameraRig` / `BoardCameraInput`: pan, orbit, and zoom through semantic Input System actions (default pitch 52°, distance 11.5, zoom range 4.5–32). `Zoom(steps, anchor)` takes wheel notches (one is about 14%, eased over 0.16 s), `Pinch(factor, anchor)` follows the fingers directly; the board point under the pointer stays still while zooming in, and zooming out leads back to the starting view. `BoardCameraInput.ToSteps` normalizes a notch that arrives as 1 or as 120, depending on the platform.
- `BoardEventAnimationQueue`: ordered `GameEvent` batches with pause, 1x/2x speed, and skip. `CurrentEventElapsedSeconds` (speed-scaled) lets views sample their animation; `DiceEventDurationSeconds` (default 1.2) sets how long a dice roll plays.
- `DiceThrowView`: on `DiceRolledEvent` it plays one of the theme's baked throws (cycling) into a felt tray beside the island (`trayPosition` 6.1, 0.05, -0.35; yaw -90 degrees so dice fly away from the camera; scale 1.4). `Bind(queue)` stretches the dice event to the longest throw, and the view samples the clip at the queue's elapsed time, so 1x/2x, pause, and skip stay in sync. Every clip lands on face 1; the result is a rotation of each `Die_X_Mesh` under its animated root (`FaceNormal`: 1 = -Z, 6 = +Z, 2 = -Y, 5 = +Y, 3 = +X, 4 = -X). Dice stay at rest until the next roll or `Clear()`, which the app calls when a match ends. Without themed dice it does nothing; without its own theme it uses the `BoardView` theme on the same GameObject.

- `ActionSequenceView`: presents villages, towns, roads (setup included), and bandit moves of every seat. The app calls `Prepare(events)` before `BoardView.Render`, so the new piece stays hidden (an upgraded village keeps a stand-in) until its event starts. The queue asks `DurationOf` for the length (about 3.4 s for a village, 3.9 s for a town, 2.4 s for a road, 2.6 s for the bandit at 1x). `CameraFilter` picks whose actions are filmed; for everyone else the piece is still built up, but the camera stays put and the lead-in is shorter. `BoardEventAnimationQueue.SkipCurrent()` ends only the action on screen, `SkipAll()` the whole queue. `SequenceProps` draws scaffold, dust, and confetti as small cubes with ballistic positions, so no particle system is needed. Skip jumps to the final pose.
- `BoardCameraRig.PlayShot(focus, distance, pitch, yawOffset, seconds)` / `EndShot(seconds)`: blended close-ups on top of the player's view. `ResetView(focus, distanceScale)` leaves room for screen UI.
- `BoardView` exposes the latest instances (`BuildingAt`, `RoadAt`, `BanditPiece`) and raises `PiecesRendered` after each player-view render.

## Dependencies

`foundation`, `game` (read-only contracts), `content` (Visual Theme), Input System.

## Testing

Action sequences are tested with a real session in the app's `ActionSequenceTests`. EditMode tests in `Tests/Editor/`: `BoardViewTests` (graybox, camera, highlighter, queue), `DiceThrowViewTests` (rolled values read from the top-face pips of the real throws, queue sync, skip, throw cycling, graybox no-op), and `BoardViewThemeTests` (themed tiles, determinism, tokens, sea, harbors upright and facing out to sea, player-tinted pieces, bandit height).

`BoardView.PresentProduction(GameEvent)` consumes production source hexes to pulse rewarded tiles. App bridges queue start events; UI supplies localized per-player quantities above each source tile. Queue `IsSuspended` freezes menu playback independently from user animation pause.
