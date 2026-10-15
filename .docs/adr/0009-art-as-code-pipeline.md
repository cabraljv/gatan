# ADR 0009: Art as Code

- Status: Accepted
- Date: 2026-10-15

## Context

There is no artist on the project, and the agent cannot sculpt manually. Assets must still be producible, reviewable, and iterable by the agent.

## Decision

- Art direction: a stylized low/mid-poly diorama with Civilization VI–inspired lighting, camera, and post-processing, rather than a replica of Civ VI's hand-painted realism.
- Terrain: procedural meshes in C# plus Shader Graph.
- Buildings, roads, and props: parameterized Blender Python scripts in `art/blender/`, run headless, exported to the `com.camitan.content` package.
- Characters: a generative 3D API (Meshy or Tripo, chosen via a later ADR) with auto-rig and animation library, normalized by Blender scripts.
- Review loop: scripts render turntable PNGs that the agent inspects against `art/references/`.
- A data-driven Visual Theme maps domain concepts to visuals, so graybox and final art are interchangeable.

See [../design/03-art-and-animation.md](../design/03-art-and-animation.md).

## Consequences

- Blender must be installed locally, and a paid 3D AI account is needed for characters (API key via environment variable only).
- Assets are reproducible from source and versioned like code.
- Visual fidelity is bounded by what procedural and generated art achieves; a human artist can later replace a theme without code changes.
