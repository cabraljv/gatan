# Art and Animation

- Status: Draft v1

## Art direction

**A stylized low/mid-poly diorama with Civilization VI–inspired lighting and camera.** References for form: *Townscaper*, *Islanders*, *Dorfromantik*. References for mood: Civ VI's warm key light, soft ambient occlusion, tilt-shift depth of field, and atmospheric haze at the map edges.

We do **not** aim to replicate Civ VI's hand-painted realism. The chosen style is one that can be produced reliably by code (see below) and runs well on mobile.

Much of the "Civ look" comes from lighting and post-processing, which are configured in URP:

- Warm directional key light plus a cool fill, with soft shadows
- SSAO, subtle bloom, and color grading (LUT)
- Tilt-shift depth of field driven by camera height
- Edge haze or clouds framing the board, with water and table surroundings

The PC and mobile URP assets (`PC_RPAsset`, `Mobile_RPAsset`) each define a tier of these effects.

## Art as code

Every asset is generated from versioned source in `art/`, so the agent can create, review, and iterate on art without manual modelling.

| Asset class | Technique | Source location |
|---|---|---|
| Hex terrain (relief, water, coast, edges) | Procedural meshes in C# + Shader Graph | `com.camitan.presentation.board` |
| Buildings, roads, props (settlement, city, trees, rocks, sheep, harbors) | Blender Python (`bpy`) scripts, run headless, exported as glTF/FBX | `art/blender/{lib,terrain,buildings,props}/` |
| Characters (woodcutter, miner, shepherd, brickmaker, farmer) | Generative 3D API (Meshy or Tripo: prompt/image → model → auto-rig → animation library), then a Blender cleanup and normalization script | `art/characters/` (prompts, configs, cleanup scripts) |
| Simple motion (buildings rising, roads unrolling, cards flying) | Code tweens + Timeline | Presentation modules |

### Review loop

1. Edit a generator script, for example `art/blender/buildings/city.py`. Scripts are parameterized (`make_city(style, player_color)`) and share helpers from `art/blender/lib/`.
2. Run the export script. Blender renders a **turntable** (4 angles, PNG) next to the export.
3. The agent inspects the PNGs against the mood board in `art/references/` and iterates.
4. When approved, the output is exported into the `com.camitan.content` package with `.meta` files. Generation is deterministic: re-running a script yields the same asset.

An optional Blender MCP connection allows interactive sessions where the human watches the scene change live.

### Requirements

- Blender installed locally (CLI on PATH, or path configured in `scripts/`).
- A Meshy or Tripo account. The API key lives in an environment variable and is never committed. Provider choice is an open question to be recorded as an ADR.

## Visual themes

`com.camitan.content` exposes a **Visual Theme** (`ScriptableObject`) that maps domain concepts to visuals:

- `Terrain.Forest → forest tile prefab + material`
- `Piece.City → city prefab (tinted per player color)`
- `Production.Wood → woodcutter prefab + "chop" clip + VFX + SFX`

Graybox and final art are just two themes. Swapping art never touches gameplay or presentation code.

## Animation choreography

The core emits domain events. The presentation layer turns them into **sequences** played through a queue (see [../architecture/command-event-flow.md](../architecture/command-event-flow.md)).

| Event | Choreography (final art) |
|---|---|
| `DiceRolled` | Dice tumble on the table edge, the result is highlighted, and matching number tokens pulse |
| `ResourceProduced` | Optional camera focus on the hex; a worker walks out of the settlement, works the tile (chop / mine / herd / harvest / mould bricks), and a resource card flies to the player's hand |
| `RoadBuilt` | A road unrolls along the edge with a dust trail |
| `SettlementBuilt` / `CityUpgraded` | Scaffolding rises and turns into the building, with a small celebration |
| `BanditMoved` / `ResourceStolen` | The bandit hops to the hex and a card slides between hands |
| `DevelopmentCardPlayed` | A card reveal, then the effect's own choreography |
| `GameWon` | A camera sweep and fireworks over the winner's cities |

Rules:

- Sequences are authored per event type (code or Timeline) and resolved through the Visual Theme.
- A global **speed control** (1x / 2x / skip) applies to every sequence. "Skip" must jump straight to the final visual state.
- Optional automatic camera focus can be disabled in settings.
- Animation never gates game logic. The core has already resolved the event before it plays.

## Graybox first

Until the art pipeline milestone, the graybox theme uses colored hexes, cubes for pieces, and capsules for workers. All choreography still runs (workers walk, "work", and a card flies), so gameplay and pacing are validated before any art exists.
