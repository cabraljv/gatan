# Board presentation module

- `BoardView` renders `BoardDefinition`/`PlayerView`; it does not generate or mutate game state.
- With a `VisualTheme` (`Theme`), `ThemedBoardRenderer` instantiates content models; without one, the graybox meshes are used. Map domain enums to theme names here, never in `content`.
- Tile variant/rotation choice must stay a pure function of the hex coordinate (deterministic renders).
- `BoardLegalTargetHighlighter` consumes legal commands/typed board IDs; keep legality decisions in `game`/`session`.
- `BoardCameraRig` and `BoardCameraInput` own camera navigation through semantic Input System actions.
- `BoardEventAnimationQueue` accepts ordered `GameEvent` batches; App/session code bridges the session event stream.
- EditMode tests live in `Tests/Editor/` and run through the Unity CLI.
- Details: [.docs/modules/presentation-board.md](../../.docs/modules/presentation-board.md).
- `BoardView.PresentProduction` pulses source tiles from production events. Queue `IsSuspended` freezes playback for menus independently from user animation pause.
