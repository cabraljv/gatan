# UX, Camera, Input, and Platforms

- Status: Draft v1

## Camera

- Perspective camera over the table at about 50° pitch.
- **Zoom drives pitch:** zoomed out is near top-down (strategic view), and zoomed in is low and cinematic (watch workers produce).
- Pan and zoom are clamped to the board bounds. Free orbit around the board center, plus a "reset view" action.
- Zoom with the mouse wheel, a pinch, or the + and − buttons on screen; it moves toward the pointed spot.
- Optional automatic focus on production events, which can be disabled in settings.
- Global animation speed: 1x / 2x / skip.

## Input

- The **Unity Input System** with action maps. Code reacts to semantic actions (`Select`, `Confirm`, `Cancel`, `Pan`, `Zoom`, `Orbit`), never to raw devices.
- Desktop: mouse and keyboard. Touch (tap, drag, pinch, two-finger rotate) is mapped from the start, even before mobile builds.
- **No hover-dependent interaction.** Every action works as "tap to select, tap again (or press Confirm) to execute". Hover may add tooltips on desktop but must never be required.
- Legal targets come from `GetLegalCommands` and are highlighted on the board when the player picks an action (e.g. "Build Road" highlights every legal edge).

## UI technology

- **UI Toolkit**: UXML (markup), USS (CSS-like styles with flexbox), and runtime data binding.
- Responsive layout, a minimum touch target of about 44 pt, and safe-area aware for notches.
- **Landscape only** in v1.

## Key screens and panels

| Screen / panel | Content |
|---|---|
| Main menu | New game, load game, settings, quit |
| New game setup | Board type (Starter / Balanced Random + optional seed), bot difficulty and personality per seat, VP target |
| In-game HUD | Own hand, build menu with costs, dev cards, VP and badges per player, dice button, end turn, speed control |
| Trade panel | Domestic offer builder, bot responses and counter-offers, maritime trade with available ratios |
| Discard / bandit flows | Modal discard picker; target selection highlighted on board |
| Game log | Human-readable feed of domain events |
| Settings | Language, animation speed, camera auto-focus, quality tier, audio |

## Localization

- **Unity Localization** from day one. Every player-facing string is a localization key; no literal UI text in code or UXML.
- Launch languages: **PT-BR** and **EN**.
- Terminology is Camitan's own (see [../glossary.md](../glossary.md)) and can be renamed by editing string tables.

## Platforms

| Platform | v1 status |
|---|---|
| Windows | Shipped |
| Android / iOS | Not shipped. The mobile URP quality profile is maintained, input and UI are touch-ready, and periodic Android smoke builds catch regressions. |
| Mobile performance | Bot budgets scale down; quality tiers select post-processing; minimum hardware target is an open question. |
