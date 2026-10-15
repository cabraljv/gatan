# ADR 0010: UI Toolkit, Semantic Input, and Localization from Day One

- Status: Accepted
- Date: 2026-10-15

## Context

The UI must work with mouse and touch, scale to phones, and support multiple languages. The main developer has a web background.

## Decision

- UI uses **UI Toolkit** (UXML / USS / runtime binding), which is close to HTML/CSS with flexbox.
- Input uses **Input System action maps** with semantic actions. Desktop and touch bindings both exist from the start, and no interaction depends on hover.
- **Unity Localization** for every player-facing string, launching in PT-BR and EN.
- Camera: perspective with zoom-driven pitch, clamped pan, orbit, optional auto-focus, and global animation speed (1x / 2x / skip).
- Landscape only in v1.

See [../design/04-ux-camera-input.md](../design/04-ux-camera-input.md).

## Consequences

- UI Toolkit's runtime feature set is narrower than uGUI's in some areas (e.g. world-space UI); board highlights are rendered in 3D by the board presentation instead.
- Localization adds a small cost to every string, avoided later at a much higher cost.
