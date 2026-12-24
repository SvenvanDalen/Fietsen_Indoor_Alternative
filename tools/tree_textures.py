"""Rendert takken en bladtrossen uit de CC0-bomen van Poly Haven naar kleine texturen met doorzichtigheid.

De modellen zelf (honderdduizenden driehoeken) zijn te zwaar om honderden keren te tekenen. De app bouwt lichte
bomen uit een stam en vlakken met deze takken erop (FietsApp.TreeMeshes). Draait in Blender, zonder venster:

  blender -b -Y fir_tree_01.blend -P tools/tree_textures.py -- fir uit/
  blender -b -Y tree_small_02.blend -P tools/tree_textures.py -- broadleaf uit/

Bronnen en licenties: zie docs/bronnen.md.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector


class CardRenderer:
    """Tekent een uitsnede van een boom plat van één kant: alleen kleur (met wat schaduw in de diepte) en alpha."""

    def __init__(self, source, out):
        self.source, self.out = source, out
        self.scene = bpy.data.scenes.new("kaart")
        self.scene.world = bpy.data.worlds.new("leeg")
        r = self.scene.render
        r.engine = "CYCLES"
        r.film_transparent = True
        r.image_settings.file_format = "PNG"
        r.image_settings.color_mode = "RGBA"
        self.scene.cycles.samples = 24
        self.scene.cycles.use_denoising = False
        self.scene.cycles.transparent_max_bounces = 32
        self.scene.view_settings.view_transform = "Standard"
        camera = bpy.data.cameras.new("camera")
        camera.type = "ORTHO"
        camera.clip_end = 200
        self.camera = bpy.data.objects.new("camera", camera)
        self.scene.collection.objects.link(self.camera)
        self.scene.camera = self.camera
        for slot in source.material_slots:
            self._flat(slot.material)

    @staticmethod
    def _flat(material):
        """Vervangt het materiaal door zijn eigen kleur zonder licht, iets donkerder waar bladeren elkaar afdekken."""
        nodes, links = material.node_tree.nodes, material.node_tree.links
        images = {n.image.name.lower(): n for n in nodes if n.type == "TEX_IMAGE" and n.image}
        color = next(n for name, n in images.items() if "_diff" in name)
        alpha = next((n for name, n in images.items() if "_alpha" in name), None)
        ao = nodes.new("ShaderNodeAmbientOcclusion")
        ao.inputs["Distance"].default_value = 0.4
        shade = nodes.new("ShaderNodeMapRange")
        shade.inputs["From Min"].default_value = 0.15
        shade.inputs["From Max"].default_value = 0.85
        shade.inputs["To Min"].default_value = 0.08
        links.new(ao.outputs["AO"], shade.inputs["Value"])
        emission = nodes.new("ShaderNodeEmission")
        links.new(color.outputs["Color"], emission.inputs["Color"])
        links.new(shade.outputs["Result"], emission.inputs["Strength"])
        surface = emission
        if alpha is not None:
            surface = nodes.new("ShaderNodeMixShader")
            links.new(alpha.outputs["Color"], surface.inputs[0])
            links.new(nodes.new("ShaderNodeBsdfTransparent").outputs[0], surface.inputs[1])
            links.new(emission.outputs[0], surface.inputs[2])
        output = next(n for n in nodes if n.type == "OUTPUT_MATERIAL")
        links.new(surface.outputs[0], output.inputs["Surface"])

    def cut(self, keep, transform):
        """Een kopie met alleen de losse stukken waarvan het midden aan keep(midden) voldoet."""
        import numpy as np
        mesh = self.source.data
        co = np.empty(len(mesh.vertices) * 3, "f")
        mesh.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        # Per vlak beslissen op het midden; losse bladeren en naalden zijn klein, dus dat snijdt nauwelijks zichtbaar.
        centers = np.empty(len(mesh.polygons) * 3, "f")
        mesh.polygons.foreach_get("center", centers)
        drop = ~keep(centers.reshape(-1, 3))
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(drop)[0]], context="FACES")
        part = bpy.data.meshes.new("deel")
        bm.to_mesh(part)
        bm.free()
        for material in mesh.materials:
            part.materials.append(material)
        part.transform(transform)
        return bpy.data.objects.new("deel", part)

    def clear(self):
        """Haalt de losse twijgen van de vorige kaart weg."""
        for o in [o for o in self.scene.collection.objects if o.name.startswith("twijg")]:
            bpy.data.objects.remove(o)

    def render(self, name, part, center, width, height, pixels):
        """Kijkt langs -z op het deel; width × height is de uitsnede in meters rond center (x, y)."""
        if part.name not in self.scene.collection.objects:
            self.scene.collection.objects.link(part)
        self.camera.location = (center[0], center[1], 50)
        self.camera.data.ortho_scale = max(width, height)
        self.scene.render.resolution_x = pixels
        self.scene.render.resolution_y = round(pixels * height / width)
        self.scene.render.filepath = os.path.join(self.out, name + ".png")
        bpy.ops.render.render(scene=self.scene.name, write_still=True)
        self.scene.collection.objects.unlink(part)


def fir(out):
    """Twee volle takken van een den, van bovenaf, met de stam links en de punt rechts: een paar echte takken over elkaar."""
    import numpy as np
    tree = bpy.data.objects["fir_tree_01_a_LOD0"]
    cards = CardRenderer(tree, out)
    height = tree.dimensions.z

    def branch(angle, low):
        def keep(c):
            around = np.abs((np.arctan2(c[:, 1], c[:, 0]) - angle + np.pi) % (2 * np.pi) - np.pi)
            z, r = c[:, 2] / height, np.hypot(c[:, 0], c[:, 1])
            return (around < 0.36) & (z > low) & (z < low + 0.06) & (r > 0.1) & (r < 2.5)
        return cards.cut(keep, Matrix.Rotation(-angle, 4, "Z") @ Matrix.Translation((0, 0, -low * height))).data

    full, light = branch(2.6, 0.5), branch(0.4, 0.42)
    # (tak, draaiing om de stam, schaal, hoogte, gespiegeld); samen rond de as van de kaart.
    layouts = {
        "Dennentak1": [(full, 0.0, 1.0, 0.0, 1), (full, 0.02, 0.86, -0.15, -1), (light, 0.3, 0.6, 0.1, 1), (light, -0.3, 0.6, 0.12, 1)],
        "Dennentak2": [(full, 0.05, 0.95, 0.0, -1), (light, 0.0, 1.0, -0.2, 1), (full, 0.3, 0.6, 0.1, 1), (light, -0.32, 0.65, 0.1, -1)],
    }
    for name, layout in layouts.items():
        root = bpy.data.objects.new(name, None)
        for mesh, turn, scale, lift, mirror in layout:
            part = bpy.data.objects.new("twijg", mesh)
            part.matrix_world = (Matrix.Rotation(turn, 4, "Z") @ Matrix.Translation((0, 0, lift))
                                 @ Matrix.Diagonal((scale, scale * mirror, scale, 1)))
            cards.scene.collection.objects.link(part)
        cards.render(name, root, (1.25, 0), 2.5, 1.25, 1024)
        cards.clear()


def broadleaf(out):
    """Twee dichte bladtrossen, van opzij, uit de losse twijgen van een loofboom."""
    import random
    tree = bpy.data.objects["tree_small_02_LOD0"]
    cards = CardRenderer(tree, out)
    twigs = [bpy.data.objects[f"tree_small_02_leaves_{x}_LOD0"].data for x in "abcd"]
    for name, seed in (("Bladtros1", 3), ("Bladtros2", 8)):
        rng = random.Random(seed)
        clump = bpy.data.objects.new(name, None)
        cards.scene.collection.objects.link(clump)
        # Twijgen wijzen naar buiten uit een afgeplatte bol; het midden is dicht, de rand rafelig.
        for _ in range(230):
            out_ = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized()
            place = Vector((out_.x * 0.5, out_.y * 0.42, out_.z * 0.42)) * rng.uniform(0.0, 1.0) ** 0.7
            twig = bpy.data.objects.new("twijg", rng.choice(twigs))
            turn = out_.to_track_quat("Y", "Z").to_matrix().to_4x4() @ Matrix.Rotation(rng.uniform(-0.9, 0.9), 4, "Y")
            twig.matrix_world = Matrix.Translation(place) @ turn @ Matrix.Scale(rng.uniform(0.6, 0.95), 4)
            cards.scene.collection.objects.link(twig)
        cards.render(name, clump, (0, 0), 1.45, 1.45, 512)
        cards.clear()


if __name__ == "__main__":
    kind, folder = sys.argv[sys.argv.index("--") + 1:]
    os.makedirs(folder, exist_ok=True)
    {"fir": fir, "broadleaf": broadleaf}[kind](os.path.abspath(folder))
