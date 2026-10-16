# UI presentation module

- Runtime HUD and match flows use UI Toolkit and consume only `IGameSession`, `PlayerView`, and the legal-command list.
- The app composition root provides `UIDocument`, the active `IGameSession`, and the human `PlayerId` to `GameHudController.Initialize`.
- Board highlighting reads `CurrentModel.LegalCommands` or `LegalCommandsUpdated`; vertex, edge, and bandit-hex selection is bridged through the matching `TrySubmit*Target` methods; legality stays in the session.
- Every decision flow is rendered from the current legal list, including discard combinations, bandit victims, development card choices, domestic trade proposals/responses, and maritime trades.
- The composition root forwards `EventsSubmitted` to the board event queue, `AnimationPauseRequested` to `IsPaused`, `AnimationSpeedRequested` to `SetSpeed`, and `AnimationSkipRequested` to `SkipAll`.
- All player-facing copy resolves from Unity Localization's `Camitan UI` string table. EN and PT-BR locales are supported.
- Menus (`Runtime/Menus/`): `MenuController.Initialize(UIDocument, GameSettings, bool hasSavedMatch)` builds the main menu, new game, and options screens from `MainMenu.uxml`, `NewGame.uxml`, `Options.uxml` (serialized `VisualTreeAsset`s, or `SetAssets`; editor tools load `MenuController.DefaultAssetPaths`). It only raises intents (`StartMatchRequested(MatchOptions)`, `ContinueRequested`, `QuitRequested`, `SettingsApplied(GameSettings)`, `OptionsClosed`); options save to `ISettingsStore` and `Apply()` on every change. Hidden menus never block pointer input.
- Styling: `Theme/CamitanTheme.uss` holds every color and component; feature stylesheets (`Menus/Menus.uss`) add layout only. No literal UI text in code or UXML: keys live in `*TextKeys`, EN/PT-BR defaults in `*Strings`, registered in `UiStringCatalog`.
- EditMode tests live in `Tests/Editor/`.
- App forwards animation queue start/completion to `PresentEvent`/`CompletePresentedEvent`; `SetPresentationBusy` gates human commands. `SetTurnTiming` renders elapsed human time/bot countdown; `ConfigureTileProjection` positions localized production popups.
