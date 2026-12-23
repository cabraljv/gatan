# Content module

Data-only Unity package: the Visual Theme, shaders, materials, and art generated from `art/` (ADR 0009).

- Never hand-model or hand-edit files under `Models/`. Edit the generators in `art/blender/` and run
  `blender --background --factory-startup --python art/blender/build_all.py`, then review
  `art/renders/models-contact-sheet.png` and `art/renders/board-preview.png`.
- `Editor/CamitanModelPostprocessor` owns the FBX import contract (no imported materials, calculated
  normals at 35°, no colliders; animation only under `Animations/`, as legacy clips). Do not tweak import settings per asset.
- After regenerating models, run `Camitan/Content/Rebuild Diorama Theme` (`DioramaThemeBuilder.Rebuild`).
- `VisualTheme` maps domain names (terrain, resource) to visuals. It must not reference game code;
  presentation modules translate enums to names.
- UI textures are generated: `python art/ui/patada/build.py` (logo, cat heads, paw, glyphs) and `./art/ui/export-icons.ps1`
  (icons). `Editor/UiTexturePostprocessor` owns their import contract (sprites with mipmaps).
- Sounds are synthesized by `python art/audio/build_sounds.py` (music: `build_music.py`) into `Audio/`; then run `Camitan/Content/Rebuild Sound Theme`.
- `Camitan/ToonLit` reads sRGB vertex colors; vertex alpha 0 marks accent faces tinted by `_AccentColor`
  (player color for pieces, resource color for harbors).
- Commit every asset together with its `.meta` file.
- Tile radius is 0.9975; each terrain bakes its own border style, reserving road lanes, vertex plazas, and the number token disc. Settlement, city, and bandit fronts face local +Z. Buildings use neutral plinth rims plus player-tinted inlays for terrain-independent contrast.
- Dice and their baked throws come from `art/blender/build_dice.py`; clips land on face 1 and results are shown by rotating the `_Mesh` child.
- Run `art/blender/test_model_geometry.py` with Blender before exporting geometry changes; it enforces the layout contract, triangle budgets, and determinism.
- Details: [.docs/modules/content.md](../../.docs/modules/content.md).

- UI uses licensed Titan One and Nunito fonts under Fonts/. Run Camitan/Content/Install UI Fonts to create the TextCore assets.
