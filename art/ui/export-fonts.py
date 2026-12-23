"""Export licensed UI font sources. Requires fonttools (pip install fonttools)."""
from pathlib import Path
import shutil
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

source = Path(__file__).resolve().parent / "fonts"
destination = source.parents[2] / "Packages/com.camitan.content/Fonts"
destination.mkdir(parents=True, exist_ok=True)
for name in ("TitanOne-Regular.ttf", "TitanOne-OFL.txt", "Nunito-OFL.txt"):
    shutil.copyfile(source / name, destination / name)
font = instantiateVariableFont(TTFont(source / "Nunito-Variable.ttf"), {"wght": 600}, inplace=True)
font.save(destination / "Nunito-SemiBold.ttf")
