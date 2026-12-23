# Art and Animation

- Status: Draft v1

## Art direction

**A stylized low/mid-poly diorama with Civilization VI–inspired lighting and camera.** References for form: *Townscaper*, *Islanders*, *Dorfromantik*. References for mood: Civ VI's warm key light, soft ambient occlusion, tilt-shift depth of field, and atmospheric haze at the map edges.

We do **not** aim to replicate Civ VI's hand-painted realism. The chosen style is one that can be produced reliably by code (see below) and runs well on mobile.

Models must read as specific places, not generic props: each biome has its own ground, border style, and one landmark per variant, and pieces follow the shapes of the HUD icons and cat portraits. Detail comes from geometry and vertex color, never textures, and must not compete with number tokens, roads, or player colors.

Much of the "Civ look" comes from lighting and post-processing, which are configured in URP:

- Warm directional key light plus a cool fill, with soft shadows
- SSAO, subtle bloom, and color grading (LUT)
- Tilt-shift depth of field driven by camera height
- Edge haze or clouds framing the board, with water and table surroundings

The PC and mobile URP assets (`PC_RPAsset`, `Mobile_RPAsset`) each define a tier of these effects.

Current rendering baseline in `SampleScene`:

- PC: Forward+, native render scale, 4x MSAA, HDR color grading, 4096-pixel main-light shadows with four cascades and a 40-unit shadow distance; SSAO remains enabled.
- Mobile: 2x MSAA at the existing 0.8 render scale, retaining the lower-cost shadow settings and renderer without SSAO.
- The shared board camera enables high-quality SMAA, post-processing and dithering. MSAA smooths geometry while SMAA also handles edges in the resolved image; dithering reduces color banding in gradients.
- `DioramaVolumeProfile` uses ACES tonemapping, restrained bloom with high-quality filtering, moderate color grading and a light vignette to keep pieces and corner tiles readable.
- Validate graphics changes in Game view at a fixed resolution and camera pose. These settings are a visual baseline, not a measured frame-time guarantee; profile representative desktop and mobile hardware before raising the quality budget.

## Art as code

Every asset is generated from versioned source in `art/`, so the agent can create, review, and iterate on art without manual modelling.

| Asset class | Technique | Source location |
|---|---|---|
| Hex terrain tiles (slab plus terrain props: trees, sheep, crops, clay works, peaks, dunes) | Blender Python (`bpy`) scripts, run headless, exported as FBX | `art/blender/terrain/` (tiles, nature, borders, landmarks) |
| Sea | Procedural quad + `Camitan/StylizedWater` shader | `com.camitan.presentation.board`, `com.camitan.content` |
| Buildings, roads, props (settlement, city, road, bandit, harbor, number tokens) | Blender Python (`bpy`) scripts, run headless, exported as FBX | `art/blender/buildings/` (shared helpers in `art/blender/lib/`) |
| Characters (woodcutter, miner, shepherd, brickmaker, farmer) | Generative 3D API (Meshy or Tripo: prompt/image → model → auto-rig → animation library), then a Blender cleanup and normalization script | `art/characters/` (prompts, configs, cleanup scripts) |
| Simple motion (buildings rising, roads unrolling, cards flying) | Code tweens + Timeline | Presentation modules |

### Review loop

1. Edit a generator, for example `build_city()` in `art/blender/buildings/pieces.py`. Generators share `MeshBuilder` and the palette from `art/blender/lib/camitan_art.py`.
2. Run `blender --background --factory-startup --python art/blender/build_all.py`. It exports FBX into `com.camitan.content/Models/`, renders one review frame per model to `art/renders/models/`, a contact sheet (`art/renders/models-contact-sheet.png`), and a composed board (`art/renders/board-preview.png`).
3. The agent inspects the PNGs, then checks the result in Unity (Play Mode capture), and iterates.
4. Generation is deterministic (seeded RNG per model): re-running a script yields the same asset. Commit FBX files with their `.meta` files.

### Shading model

Models carry per-face sRGB vertex colors and no textures. Vertex alpha 0 marks accent faces (roofs, flags, road cobbles) that `Camitan/ToonLit` tints with the player or harbor resource color. See [ADR 0016](../adr/0016-vertex-colored-toon-models.md) and [../modules/content.md](../modules/content.md).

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

The graybox remains the fallback: `BoardView` without a `VisualTheme` renders it, and its EditMode tests keep running. The sample scene uses the Diorama theme.
