# Content module

Data-only Unity package: the Visual Theme, shaders, materials, and art generated from `art/` (ADR 0009).

- Never hand-model or hand-edit files under `Models/`. Edit the generators in `art/blender/` and run
  `blender --background --factory-startup --python art/blender/build_all.py`, then review
  `art/renders/models-contact-sheet.png` and `art/renders/board-preview.png`.
- `Editor/CamitanModelPostprocessor` owns the FBX import contract (no imported materials, calculated
  normals at 35°, no animation/colliders). Do not tweak import settings per asset.
- After regenerating models, run `Camitan/Content/Rebuild Diorama Theme` (`DioramaThemeBuilder.Rebuild`).
- `VisualTheme` maps domain names (terrain, resource) to visuals. It must not reference game code;
  presentation modules translate enums to names.
- HUD sprites and the logo are generated from `art/ui/`; run `./art/ui/export-icons.ps1` to rebuild
  `Textures/UI/`. Unity imports them as single sprites with alpha transparency and no mipmaps.
- `Camitan/ToonLit` reads sRGB vertex colors; vertex alpha 0 marks accent faces tinted by `_AccentColor`
  (player color for pieces, resource color for harbors).
- Commit every asset together with its `.meta` file.
- Details: [.docs/modules/content.md](../../.docs/modules/content.md).
