# Content

`com.camitan.content` is the data-only art package: the Visual Theme, shaders, materials, models, and HUD image assets generated from `art/` ([ADR 0009](../adr/0009-art-as-code-pipeline.md), [ADR 0016](../adr/0016-vertex-colored-toon-models.md)). It references no game code.

## Contents

| Path | What |
|---|---|
| `Runtime/VisualTheme.cs` | `ScriptableObject` mapping domain names to visuals: terrain variants, number tokens, settlement, city, road, bandit, harbor, dice tray and throws, model and water materials, player colors, and harbor resource colors |
| `Runtime/Shaders/CamitanToonLit.shader` | `Camitan/ToonLit`: vertex-colored toon lighting; vertex alpha 0 faces are tinted by `_AccentColor` |
| `Runtime/Shaders/CamitanWater.shader` | `Camitan/StylizedWater`: shallow-to-deep sea gradient with drifting glints |
| `Models/Terrain/Tile_<Terrain>_<n>.fbx` | Three variants per terrain (Forest, Pasture, Fields, Hills, Mountains, Desert) |
| `Models/Pieces/*.fbx` | Settlement, City, Road, Bandit, Harbor, `NumberToken_<n>` (2–6, 8–12) |
| `Models/Pieces/Die.fbx` | Static die, pivot at its center (edge 0.2) |
| `Models/Pieces/DiceTray.fbx` | Felt dice tray, pivot on the felt, sized to every throw's landing area |
| `Animations/Dice/DiceThrow_<n>.fbx` | Four baked two-dice throws (`Die_A`, `Die_B` roots with `_Mesh` children), 60 fps |
| `Materials/` | `DioramaModel.mat` (ToonLit) and `DioramaWater.mat` |
| `Themes/DioramaTheme.asset` | The shipped theme |
| `Textures/UI/Resource_*.png` | Transparent Wood, Brick, Wool, Grain, and Ore HUD sprites |
| `Textures/UI/Action_*.png` | Transparent gameplay and trade action sprites, including setup/build, development-card effects, bandit flow, and trade responses |
| `Textures/UI/{Gatan_Logo,Cat_*,Paw_*,Menu_Window,Glyph_*,Bubble_Tail}.png` | "Patada" UI art drawn by `art/ui/patada/build.py` |
| `Audio/*.wav` | Sound effects synthesized by `art/audio/build_sounds.py` and music by `art/audio/build_music.py`; `name_1.wav` files are variants of `name` |
| `Runtime/SoundTheme.cs`, `Themes/GatanSounds.asset` | Sound names mapped to clips (`Camitan/Content/Rebuild Sound Theme`) |
| `Editor/UiTexturePostprocessor.cs` | Import contract for `Textures/UI/`: sprites with mipmaps and trilinear filtering |
| `Editor/CamitanModelPostprocessor.cs` | FBX import contract for everything under `Models/` and `Animations/` (the latter keeps legacy, uncompressed clips) |
| `Editor/DioramaThemeBuilder.cs` | `Camitan/Content/Rebuild Diorama Theme`: creates materials and wires the theme to the models |

## Model conventions

- Units are Unity meters; hex corner radius is 1 on the board, tiles use 0.9975 for a fine seam (approximately 0.0043 between neighbors).
- Each terrain bakes its own low border: split rails (Forest), white paddock (Pasture), wattle (Fields), brick wall (Hills), drystone wall (Mountains), rope posts (Desert). Borders are inset to leave a central road lane and open corner plazas. No extra runtime objects or colliders are needed.
- Every tile keeps a flat, empty disc in the center for the number token. Tall props stay away from it so numbers remain readable at the default camera pitch.
- Each variant has its own landmark:

| Terrain | Variant 0 | Variant 1 | Variant 2 |
|---|---|---|---|
| Forest | Log cabin | Ancient oak | Standing stones |
| Pasture | Shepherd wagon | Pond | Byre |
| Fields | Windmill | Red barn | Scarecrow and pumpkins |
| Hills | Beehive kiln and drying shed | Clay pit | Bottle kilns |
| Mountains | Mine | Waterfall | Beacon shrine |
| Desert | Oasis and tent | Rock arch and mesas | Ruins and skeleton |

- Tiles are pointy-top, centered on the hex, with their top at `TileTopHeight` (0.12). Pieces have their pivot on the ground.
- Roads run along local +X (length 0.6). Harbors point their pier along local +X, out to sea, with the pivot on the coastline. Settlement, city, and bandit fronts face local +Z; the board yaws them toward the default camera.
- Accent faces (vertex alpha 0): roofs, tower cone, flags, road cobbles, harbor trade flag, and building plinth inlays. Building plinths have a neutral ivory rim and dark foot for contrast on every terrain.
- Buildings match the HUD icons: the settlement is a stone-footed timber cottage with a front wing, the city a stone hall with a tower and gilded finials. Roofs are individual shingles over an opaque underlay. The bandit is a hooded cat burglar; harbors pair a pier with a moored cog.
- Number token digits use the repository's Bree Serif (`art/ui/fonts/`), not a system font. Tokens 6 and 8 are red.
- Triangle budgets: 16,000 per tile, 10,500 for the city, 5,200 for every other piece. They are regression limits, not a measured frame-time guarantee.

## Generators

| File in `art/blender/` | What |
|---|---|
| `lib/camitan_art.py` | Palette, `MeshBuilder`, deterministic mesh ordering, FBX export, review rendering |
| `lib/architecture.py` | Shared building parts: masonry, timber framing, windows, doors, shingled roofs, chimneys, crates |
| `terrain/tiles.py` | Tile layout, painted ground, and the six terrain builders |
| `terrain/{nature,borders,landmarks}.py` | Vegetation, animals, and rocks; border styles; variant landmarks |
| `buildings/pieces.py` | Settlement, city, road, bandit, harbor, number tokens |
| `dice/dice.py` | Die, tray (felt inlay, brass corners), and throw simulation |

## Dice

`art/blender/build_dice.py` builds the die (rounded ivory body, dimpled pips, red 1) and four throws
from a small deterministic rigid-body simulation in `art/blender/dice/dice.py`. Faces: 1 = +Z, 6 = −Z,
2 = −Y, 5 = +Y, 3 = +X, 4 = −X (Blender axes). Dice are thrown along local +X and settle on the
plane z = 0 within roughly x 0.1–1.3, |y| < 0.55, in 1.4–3 s.

Every clip ends with face 1 up on both dice. To show a result, the presentation rotates each
`Die_X_Mesh` child (not the animated root) by `result_rotation(value)`, the rotation that takes the
value's face normal to +Z; the trajectory itself is untouched. Review with `art/renders/dice-throws.mp4`,
`dice-throws.png`, `dice-turntable.png`, or open `art/renders/dice-throws.blend`. Throws live under `Animations/`, where the import
contract keeps the clip (legacy, uncompressed, not resampled) so presentation can sample it.
`DioramaThemeBuilder` assigns `DiceTray` and every `DiceThrow_<n>`; `DiceThrowView` in
`presentation.board` plays them.

## Regenerating art

1. Edit `art/blender/{lib,terrain,buildings}`.
2. `blender --background --factory-startup --python art/blender/build_all.py` (optional `-- --only Tile_Forest,City`, `--no-render`, `--no-export`). Partial runs leave the contact sheet alone; `-- --compose` rebuilds only the contact sheet and board preview.
3. Review `art/renders/models-contact-sheet.png`, `art/renders/board-preview.png`, and the four-angle `{settlement,city,bandit,harbor}-turntable.png` strips.
4. In Unity, run `Camitan/Content/Rebuild Diorama Theme` (only needed when models are added or renamed).
5. Commit the FBX files, their `.meta` files, and the review PNGs together.

HUD image assets are generated from the source atlases and prompt notes in `art/ui/`. Run
`./art/ui/export-icons.ps1`; this crops individual transparent 512×512 icons into `Textures/UI/`
and copies the logo. Unity imports them as single sprites with mipmaps disabled. Commit generated
sprites and `.meta` files with the source atlases, script, and `art/ui/README.md`.

## Testing

`Tests/Editor/DioramaThemeTests` (EditMode) checks that every terrain has variants, every token and piece is assigned, dice throws carry legacy clips and rest on face 1, tiles are pointy-top at the theme surface height, models carry vertex colors with an accent mask, and the harbor points along +X.

Run `blender --background --factory-startup --python art/blender/test_model_geometry.py` before exporting. It checks that tiles stay inside their hex with clear token discs, road lanes, and plazas, that every terrain has borders, plus piece proportions, facing, plinth contrast, triangle budgets, and determinism. Append `-- Forest Pasture` or `-- Pieces` to run one part; parts are independent and can run in parallel.

UI typography uses Bree Serif for display and a static Nunito weight-600 instance for body copy, with OFL licenses beside the TTF files in Fonts/. UiFontBuilder installs dynamic TextCore font assets with embedded atlas/material sub-assets. Generated HUD panels, parchment cards and menu buttons have source PNGs in art/ui/ and export through export-icons.ps1.
