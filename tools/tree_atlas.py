"""Zet de takken en bladtrossen van tools/tree_textures.py en twee stukken schors in één atlas (2048 × 1024), zodat de
app alle bomen met één materiaal tekent. De indeling staat ook in FietsApp.TreeAtlas; wijzig ze samen.

  blender -b -P tools/tree_atlas.py -- kaarten/ schors_den.png schors_loof.png Assets/.../Bomen_Kleur.png
"""
import os
import sys

import bpy
import numpy as np

WIDTH, HEIGHT = 2048, 1024
# naam: (x, y vanaf onder, breedte, hoogte)
CELLS = {"Dennentak1": (0, 512, 1024, 512), "Dennentak2": (0, 0, 1024, 512), "Bladtros1": (1024, 512, 512, 512),
         "Bladtros2": (1024, 0, 512, 512), "den": (1536, 512, 512, 512), "loof": (1536, 0, 512, 512)}


def pixels(path, width, height):
    image = bpy.data.images.load(os.path.abspath(path))
    if tuple(image.size) != (width, height):
        image.scale(width, height)
    data = np.empty(width * height * 4, "f")
    image.pixels.foreach_get(data)
    return data.reshape(height, width, 4)


def main():
    cards, fir_bark, leaf_bark, out = sys.argv[sys.argv.index("--") + 1:]
    atlas = np.zeros((HEIGHT, WIDTH, 4), "f")
    for name, (x, y, w, h) in CELLS.items():
        source = {"den": fir_bark, "loof": leaf_bark}.get(name) or os.path.join(cards, name + ".png")
        atlas[y:y + h, x:x + w] = pixels(source, w, h)
        if name in ("den", "loof"):
            atlas[y:y + h, x:x + w, :3] *= 1.8 if name == "den" else 1.1  # dennenschors is op de foto erg donker
            atlas[y:y + h, x:x + w, 3] = 1
    image = bpy.data.images.new("atlas", WIDTH, HEIGHT, alpha=True)
    image.pixels.foreach_set(atlas.ravel())
    image.filepath_raw = os.path.abspath(out)
    image.file_format = "PNG"
    image.save()


main()
