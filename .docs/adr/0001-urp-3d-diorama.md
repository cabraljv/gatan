# ADR 0001: Use the URP 3D Template for the 2.5D Board

- Status: Accepted (platform scope superseded by [ADR 0003](0003-platform-agnostic-targets.md))
- Date: 2026-10-15

## Context

Camitan is a turn-based board strategy prototype presented as a 2.5D cartoon diorama. The board needs freely composed 3D terrain, props, lighting, and a fixed or orbiting camera while keeping a clean path to Windows desktop builds.

## Decision

Start from Unity's Universal Render Pipeline (URP) 3D blank template. Treat the board as a 3D scene with a camera and presentation that create the 2.5D view. Keep the initial project focused on one playable match rather than adding unrelated platforms or services.

## Consequences

- URP is available for stylized materials, lighting, and post-processing.
- Scene presentation can use real 3D geometry while preserving a board-game camera.
- The project begins with Unity's sample scene and default URP settings; replace or adapt them as the first playable slice is built.
- Any later decision to use a 2D renderer or a different render pipeline must be recorded in a superseding ADR.
