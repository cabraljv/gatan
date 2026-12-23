# HUD and Menus

- Status: Accepted v1 (implementation spec)

Complete, playable UI for v1 (1 human vs 3 rivals): main menu, new game setup, options, in-match HUD, pause, and game over. Built with UI Toolkit, localized (EN, PT-BR), touch-friendly (≥ 44 px targets, no hover-only interaction), and styled in the "Patada" direction (ADR 0018, `art/ui/README.md`).

## Flow

```mermaid
stateDiagram-v2
  [*] --> MainMenu
  MainMenu --> NewGame: New game
  NewGame --> MainMenu: Back
  NewGame --> Match: Start
  MainMenu --> Match: Continue (saved match)
  MainMenu --> Nickname: Play online
  Nickname --> Queue: Find a match
  Queue --> Nickname: Leave
  Queue --> Match: four people, or bots
  MainMenu --> Options
  Options --> MainMenu: Back
  Match --> Pause: Menu button / Esc
  Pause --> Match: Resume
  Pause --> Options
  Pause --> MainMenu: Main menu (auto-saves)
  Match --> GameOver: winner
  GameOver --> Match: Play again (same options, new seed)
  GameOver --> MainMenu
  MainMenu --> [*]: Quit
```

The main menu shows an idle demo board with a slowly orbiting camera through a cat-shaped window; new game and options cover it with the paw wallpaper.

## Screens

| Screen | Content |
|---|---|
| Main menu | Logo, Continue (only when a save exists), New game, Options, Quit, fullscreen (top-right corner) |
| New game | Board (Starter / Balanced random), seed (random by default, editable), victory point target (8–12, default 10), style per rival seat (Balanced, Builder, Merchant, Warlord), Start, Back |
| Online | Nickname (remembered), then the queue: one cat per seat, time until bots fill in, a vote to start with bots, Leave |
| Options | Language (Português by default / English), default animation speed (1× / 2×), action camera (everyone / only me / nobody), sound, quality (PC / Mobile tier), fullscreen, Back. Saved in `PlayerPrefs` and applied immediately |
| HUD: players | One card per seat: color, name ("You" / "Rival n"), public VP, hand size, development card count, guards played, road length, badges (longest road, largest guard), active-turn highlight |
| HUD: hand | Resource cards with icons and counts; a pile button opens the development cards held (new ones marked "next turn") with play buttons when legal |
| HUD: actions | Roll dice, end turn, build bar (road, village, town, development card) with costs and disabled state, trade button |
| HUD: prompt | Speech bubble of the player's own cat telling the player what to do now (setup step, roll, choose a crossing, discard, move the bandit…) |
| HUD: dice | Last roll (two dice and total), shown once the 3D dice rest |
| HUD: log | Collapsible feed of localized domain events, newest first; a hint while it is empty |
| HUD: controls | Menu (pause), animation pause/resume, 1× / 2×, skip all, whose moves the camera shows, log, fullscreen. + and − zoom buttons sit between the own seat and the hand. During a close-up, "Skip zoom" takes the paw's place |
| Modals | Trade (maritime and domestic), discard picker, bandit victim picker, bountiful year and monopoly pickers, incoming domestic trade offer |
| Pause | Resume, Save, Options, Main menu, Quit |
| Game over | Winner, final standings, Play again, Main menu |

### Build mode

In the main phase nothing is highlighted until the player picks an action. Choosing *Build road*, *Build village*, or *Upgrade to town* enters a build mode that highlights only that action's legal targets; clicking a target submits the command, *Cancel* (or Esc) leaves the mode. During setup the required target type is highlighted automatically, and *Move bandit* highlights legal hexes automatically. The HUD signals what to highlight through `LegalCommandsUpdated`, passing only the commands whose targets should be shown.

## Contracts

### Game (`com.camitan.game`, `com.camitan.session`)

`PlayerView` gains `OwnDevelopmentCards` (all cards held, including ones bought this turn), `OwnNewDevelopmentCards` (bought this turn, not playable yet), and `Rules` (`RulesConfig`, for costs and the VP target). `PublicPlayerView` gains `DevelopmentCardCount`. Saves keep the rules and board generator choice so *Continue* restores the match exactly.

### UI (`com.camitan.presentation.ui`)

- `MenuController` (`Runtime/Menus/`): `Initialize(UIDocument, GameSettings, bool hasSavedMatch)`, `ShowMainMenu(bool hasSavedMatch)`, `ShowOptions()`, `HideAll()`, `IsVisible`; events `StartMatchRequested(MatchOptions)`, `ContinueRequested`, `QuitRequested`, `SettingsApplied(GameSettings)`, `OptionsClosed`.
- `MatchOptions`: `Board` (`BoardKind.Starter|BalancedRandom`), `Seed` (`ulong`), `VictoryPointTarget` (`int`), `Rivals` (3 × `RivalStyle.Balanced|Builder|Merchant|Warlord`).
- `GameSettings`: `LocaleCode`, `AnimationSpeed` (1 or 2), `QualityLevel`, `Fullscreen`, `ActionCamera`, `Sound`; `Load(ISettingsStore)`, `Save(ISettingsStore)`, `Apply()` (locale, quality, fullscreen). `PlayerPrefsSettingsStore` implements `ISettingsStore`.
- `GameHudController` (`Runtime/Hud/`): keeps `Initialize`, `Refresh`, `CurrentModel`, `TrySubmitVertexTarget/EdgeTarget/HexTarget`, `EventsSubmitted`, `LegalCommandsUpdated`, `SaveRequested`, `AnimationPauseRequested`, `AnimationSpeedRequested`, `AnimationSkipRequested`; adds `ConfigureSeats(IReadOnlyList<SeatInfo>)`, `AppendEvents(IReadOnlyList<GameEvent>)` (log and dice for bot turns), `CancelBuildMode()`, `ShowPauseMenu(bool)`, and events `OptionsRequested`, `MainMenuRequested`, `QuitRequested`, `RematchRequested`.
- `SeatInfo`: `Player` (`PlayerId`), `IsHuman`, `RivalStyle?`.
- Each feature owns its keys (`*TextKeys`) and default strings (`*Strings` → `UiStringSet`), registered in `UiStringCatalog`. Shared keys live in `CommonTextKeys`/`CommonStrings`. The editor bootstrapper installs the merged sets into the `Camitan UI` table.
- Shared look: `Runtime/Theme/CamitanTheme.uss` (tokens, panels, buttons, icon classes `icon--*`, player colors `player-0..3`). Feature stylesheets add layout only.

### App (`Assets/Camitan/App`)

The composition root owns the flow: it shows the menu over a demo board, builds `MatchSetup` and `BotSeat`s from `MatchOptions`, wires the HUD and board, forwards bot events to `AppendEvents` and the animation queue, auto-saves on leaving a match, and applies settings. One `UIDocument` hosts the HUD and another (higher sort order) hosts the menus.
