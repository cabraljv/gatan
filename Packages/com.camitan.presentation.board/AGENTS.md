# Board presentation module

- `BoardView` renders `BoardDefinition`/`PlayerView`; it does not generate or mutate game state.
- With a `VisualTheme` (`Theme`), `ThemedBoardRenderer` instantiates content models; without one, the graybox meshes are used. Map domain enums to theme names here, never in `content`.
- Tile variant/rotation choice must stay a pure function of the hex coordinate (deterministic renders).
- `BoardLegalTargetHighlighter` consumes legal commands/typed board IDs; keep legality decisions in `game`/`session`.
- `BoardCameraRig` and `BoardCameraInput` own camera navigation through semantic Input System actions. Zoom is counted in wheel notches (`ToSteps` hides platform differences), keeps the pointed spot still, and is ignored over screen UI (`IsOverUi`, set by the app).
- `BoardEventAnimationQueue` accepts ordered `GameEvent` batches; App/session code bridges the session event stream.
- `DiceThrowView` plays the theme's baked dice throws on `DiceRolledEvent`, sampled at the queue's elapsed time; results rotate the die mesh, never the animated root.
- `ActionSequenceView` stages building and bandit events: scripted camera shot, hammered-up piece behind a scaffold, dust, confetti. Call `Prepare(events)` before rendering their outcome. Everything is sampled from the queue's elapsed time; `CuePlayed` tells sound when to strike.
- `BoardCameraRig.PlayShot`/`EndShot` never change the player's own pan, orbit, and zoom; input is ignored during a shot.
- EditMode tests live in `Tests/Editor/` and run through the Unity CLI.
- Details: [.docs/modules/presentation-board.md](../../.docs/modules/presentation-board.md).
- `BoardView.PresentProduction` pulses source tiles from production events. Queue `IsSuspended` freezes playback for menus independently from user animation pause.
