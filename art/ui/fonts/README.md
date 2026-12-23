# UI typography sources

Titan One (UI display), Nunito (UI body), and Bree Serif (3D number tokens) are vendored from Google Fonts with their OFL licenses.

- https://github.com/google/fonts/tree/main/ofl/titanone
- https://github.com/google/fonts/tree/main/ofl/breeserif
- https://github.com/google/fonts/tree/main/ofl/nunito

Run `python art/ui/export-fonts.py` with fonttools installed to export the static Nunito weight-600 instance and the display font. Then use `Camitan/Content/Install UI Fonts` in Unity to install dynamic TextCore assets. UI text uses SDF rendering and includes the accented glyphs needed by EN and PT-BR.
