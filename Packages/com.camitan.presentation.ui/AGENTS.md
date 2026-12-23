# UI presentation module

- Runtime HUD and match flows use UI Toolkit and consume only `IGameSession`, `PlayerView`, and the legal-command list.
- The app composition root provides `UIDocument`, the active `IGameSession`, and the human `PlayerId` to `GameHudController.Initialize`.
- Board highlighting reads `CurrentModel.LegalCommands` or `LegalCommandsUpdated`; vertex, edge, and bandit-hex selection is bridged through the matching `TrySubmit*Target` methods; legality stays in the session.
- Every decision flow is rendered from the current legal list, including discard combinations, bandit victims, development card choices, domestic trade proposals/responses, and maritime trades.
- The composition root forwards `EventsSubmitted` to the board event queue, `AnimationPauseRequested` to `IsPaused`, `AnimationSpeedRequested` to `SetSpeed`, and `AnimationSkipRequested` to `SkipAll`. It calls `HoldRollResults` before presenting a dice roll and `SetAnimationSpeed` when settings change the speed.
- All player-facing copy resolves from Unity Localization's `Camitan UI` string table. EN and PT-BR locales are supported.
- Menus (`Runtime/Menus/`): `MenuController.Initialize(UIDocument, GameSettings, bool hasSavedMatch)` builds the main menu, new game, and options screens from `MainMenu.uxml`, `NewGame.uxml`, `Options.uxml` (serialized `VisualTreeAsset`s, or `SetAssets`; editor tools load `MenuController.DefaultAssetPaths`). It only raises intents (`StartMatchRequested(MatchOptions)`, `ContinueRequested`, `QuitRequested`, `SettingsApplied(GameSettings)`, `OptionsClosed`); options save to `ISettingsStore` and `Apply()` on every change. Hidden menus never block pointer input.
- Online: `MenuController.Online.cs` (nickname and queue) and `GameHudController.Online.cs` (absent players, lost connection). Both only show state and raise intents; the app owns the connection.
- The browser player cannot block or quit: never wait for an async operation, and check `PlatformFeatures`.
- Styling ("Patada", [ADR 0018](../../.docs/adr/0018-gatan-sticker-ui.md)): `Theme/CamitanTheme.uss` holds every color and component; feature stylesheets add layout only. No literal UI text in code or UXML: keys live in `*TextKeys`, EN/PT-BR defaults in `*Strings`, registered in `UiStringCatalog`.
- The panel uses `Expand` scaling and never gets smaller than 1920x1080: anchor HUD regions to screen edges.
- Seats (`HudSeatView`), hand cards, and the paw are built once and updated in place so they can animate; one-shot motions live in `HudMotion`. Do not rebuild them on refresh.
- EditMode tests live in `Tests/Editor/`.
- App forwards animation queue start/completion to `PresentEvent`/`CompletePresentedEvent`; `SetPresentationBusy` gates human commands. `SetTurnTiming` drives the turn clock drawn on the active cat's outline (`CatTimerElement`, named `turnClock` for the human seat). `ConfigureTileProjection` lets produced resources fly from their tile to the hand or rival; the hand counts them on landing (`ResourceLanded`).
- `SetCinematic` slides hand, paw, and prompt away while the camera shows an action.
- UI art comes from `art/ui/patada/build.py` and `art/ui/export-icons.ps1`; fonts are Titan One (display) and Nunito (body) from content/Fonts.
