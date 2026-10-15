# Board presentation module

- `BoardView` builds terrain meshes from `BoardDefinition`; it does not generate or mutate game state.
- `BoardLegalTargetHighlighter` consumes legal commands/typed board IDs; keep legality decisions in `game`/`session`.
- `BoardCameraRig` and `BoardCameraInput` own camera navigation through semantic Input System actions.
- `BoardEventAnimationQueue` accepts ordered `GameEvent` batches; App/session code bridges the session event stream.
- EditMode tests live in `Tests/Editor/` and run through the Unity CLI.
