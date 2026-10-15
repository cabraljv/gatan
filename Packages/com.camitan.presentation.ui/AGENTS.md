# UI presentation module

- Runtime HUD and match flows use UI Toolkit and consume only `IGameSession`, `PlayerView`, and the legal-command list.
- The app composition root provides `UIDocument`, the active `IGameSession`, and the human `PlayerId` to `GameHudController.Initialize`.
- Board highlighting reads `CurrentModel.LegalCommands` or `LegalCommandsUpdated`; vertex, edge, and bandit-hex selection is bridged through the matching `TrySubmit*Target` methods; legality stays in the session.
- Every decision flow is rendered from the current legal list, including discard combinations, bandit victims, development card choices, domestic trade proposals/responses, and maritime trades.
- The composition root forwards `EventsSubmitted` to the board event queue, `AnimationPauseRequested` to `IsPaused`, `AnimationSpeedRequested` to `SetSpeed`, and `AnimationSkipRequested` to `SkipAll`.
- All player-facing copy resolves from Unity Localization's `Camitan UI` string table. EN and PT-BR locales are supported.
- EditMode tests live in `Tests/Editor/`.
