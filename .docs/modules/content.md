# Content

`com.camitan.content` is the data-only art package: the Visual Theme, shaders, materials, models, and HUD image assets generated from `art/` ([ADR 0009](../adr/0009-art-as-code-pipeline.md), [ADR 0016](../adr/0016-vertex-colored-toon-models.md)). It references no game code.

## Contents

| Path | What |
|---|---|
| `Runtime/VisualTheme.cs` | `ScriptableObject` mapping domain names to visuals: terrain variants, number tokens, settlement, city, road, bandit, harbor, model and water materials, player colors, and harbor resource colors |
| `Runtime/Shaders/CamitanToonLit.shader` | `Camitan/ToonLit`: vertex-colored toon lighting; vertex alpha 0 faces are tinted by `_AccentColor` |
| `Runtime/Shaders/CamitanWater.shader` | `Camitan/StylizedWater`: shallow-to-deep sea gradient with drifting glints |
| `Models/Terrain/Tile_<Terrain>_<n>.fbx` | Three variants per terrain (Forest, Pasture, Fields, Hills, Mountains, Desert) |
| `Models/Pieces/*.fbx` | Settlement, City, Road, Bandit, Harbor, `NumberToken_<n>` (2–6, 8–12) |
| `Materials/` | `DioramaModel.mat` (ToonLit) and `DioramaWater.mat` |
| `Themes/DioramaTheme.asset` | The shipped theme |
| `Textures/UI/Resource_*.png` | Transparent Wood, Brick, Wool, Grain, and Ore HUD sprites |
| `Textures/UI/Action_*.png` | Transparent gameplay and trade action sprites, including setup/build, development-card effects, bandit flow, and trade responses |
| `Textures/UI/CamitanLogo.png` | Transparent horizontal game logo |
| `Editor/CamitanModelPostprocessor.cs` | FBX import contract for everything under `Models/` |
| `Editor/DioramaThemeBuilder.cs` | `Camitan/Content/Rebuild Diorama Theme`: creates materials and wires the theme to the models |

## Model conventions

- Units are Unity meters; hex corner radius is 1 on the board, tiles use 0.975 to leave a seam.
- Tiles are pointy-top, centered on the hex, with their top at `TileTopHeight` (0.12). Pieces have their pivot on the ground.
- Roads run along local +X (length 0.6). Harbors point their pier along local +X, out to sea, with the pivot on the coastline. Settlement and city doors face local +Z; the board yaws them toward the default camera.
- Accent faces (vertex alpha 0): roofs, tower cone, flags, road cobbles, harbor trade flag.

## Regenerating art

1. Edit `art/blender/{lib,terrain,buildings}`.
2. `blender --background --factory-startup --python art/blender/build_all.py` (optional `-- --only Tile_Forest`, `--no-render`, `--no-export`).
3. Review `art/renders/models-contact-sheet.png` and `art/renders/board-preview.png`.
4. In Unity, run `Camitan/Content/Rebuild Diorama Theme` (only needed when models are added or renamed).
5. Commit the FBX files, their `.meta` files, and the review PNGs together.

HUD image assets are generated from the source atlases and prompt notes in `art/ui/`. Run
`./art/ui/export-icons.ps1`; this crops individual transparent 512×512 icons into `Textures/UI/`
and copies the logo. Unity imports them as single sprites with mipmaps disabled. Commit generated
sprites and `.meta` files with the source atlases, script, and `art/ui/README.md`.

## Testing

`Tests/Editor/DioramaThemeTests` (EditMode) checks that every terrain has variants, every token and piece is assigned, tiles are pointy-top at the theme surface height, models carry vertex colors with an accent mask, and the harbor points along +X.
