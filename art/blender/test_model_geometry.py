"""Geometry regressions; run with Blender --background --python this_file.

Independent parts can run side by side: append `-- Forest Pasture` to check only those terrains, or `-- Pieces`
for the player pieces and shared rules. Without arguments everything runs.
"""
import math
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
for folder in ("lib", "terrain", "buildings"):
    sys.path.insert(0, os.path.join(HERE, folder))

import camitan_art as art
import tiles
import pieces


SELECTION = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [*tiles.BUILDERS, "Pieces"]
TERRAINS = [terrain for terrain in tiles.BUILDERS if terrain in SELECTION]

TILE_TRIANGLE_BUDGET = 16000
PIECE_TRIANGLE_BUDGET = {"City": 10500}
DEFAULT_PIECE_BUDGET = 5200
ROAD_HALF_WIDTH = 0.066
SETTLEMENT_RADIUS = 0.221


def triangles(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def fingerprint(obj):
    colors = obj.data.color_attributes["Col"].data
    return ([tuple(round(c, 5) for c in v.co) for v in obj.data.vertices],
            [tuple(round(c, 4) for c in item.color) for item in colors])


class TileContractTests(unittest.TestCase):
    """Every variant, because each one carries its own landmark."""

    @classmethod
    def setUpClass(cls):
        cls.tiles = {f"{terrain}_{variant}": tiles.build_tile(terrain, variant)
                     for terrain in TERRAINS for variant in range(tiles.VARIANTS)}

    def assert_no_vertices(self, offends):
        """Fails with the offending tiles, how many vertices they have there, and one example."""
        found = {}
        for name, obj in self.tiles.items():
            points = [tuple(round(c, 3) for c in v.co) for v in obj.data.vertices if offends(v.co)]
            if points:
                found[name] = (len(points), points[0])
        self.assertEqual(found, {})

    def test_tiles_stay_inside_their_hex(self):
        rim = art.TILE_RADIUS * math.sqrt(3) / 2 + 0.0005
        self.assert_no_vertices(lambda p: tiles.apothem(p.x, p.y) > rim)

    def test_number_token_disc_is_flat_and_empty(self):
        self.assert_no_vertices(lambda p: math.hypot(p.x, p.y) < 0.29 and p.z > art.TILE_TOP + 0.004)

    def test_road_lanes_are_clear(self):
        lane = math.sqrt(3) / 2 - ROAD_HALF_WIDTH + 0.012  # border footings may touch the gravel shoulder
        self.assert_no_vertices(lambda p: p.z > art.TILE_TOP + 0.02 and tiles.apothem(p.x, p.y) > lane)

    def test_settlement_plazas_are_clear(self):
        corners = [tiles.polar(30 + 60 * k, 1.0) for k in range(6)]
        self.assert_no_vertices(lambda p: p.z > art.TILE_TOP + 0.02 and min(
            math.hypot(p.x - c.x, p.y - c.y) for c in corners) < SETTLEMENT_RADIUS)

    def test_borders_frame_the_parcel_away_from_building_corners(self):
        for name, obj in self.tiles.items():
            border = [v.co for v in obj.data.vertices if 0.81 < math.hypot(v.co.x, v.co.y) < 0.87
                      and art.TILE_TOP + 0.045 < v.co.z < art.TILE_TOP + 0.11]
            self.assertGreater(len(border), 24, name)

    def test_triangle_budget(self):
        heavy = {name: triangles(obj) for name, obj in self.tiles.items() if triangles(obj) > TILE_TRIANGLE_BUDGET}
        self.assertEqual(heavy, {})

    def test_generation_is_deterministic(self):
        for terrain in TERRAINS:
            again = fingerprint(tiles.build_tile(terrain, 1))
            self.assertTrue(again == fingerprint(self.tiles[f"{terrain}_1"]), terrain)


class ModelGeometryTests(unittest.TestCase):
    def test_pieces_fit_their_triangle_budget_and_are_deterministic(self):
        for name, build in pieces.BUILDERS.items():
            with self.subTest(piece=name):
                obj = build()
                self.assertLessEqual(triangles(obj), PIECE_TRIANGLE_BUDGET.get(name, DEFAULT_PIECE_BUDGET))
                self.assertTrue(fingerprint(obj) == fingerprint(build()), "same seed, same mesh")

    def test_road_fits_the_lane_between_borders(self):
        self.assertLess(max(abs(v.co.y) for v in pieces.build_road().data.vertices), ROAD_HALF_WIDTH)

    def test_bandit_faces_the_same_way_as_building_doors(self):
        obj = pieces.build_bandit()
        colors = obj.data.color_attributes["Col"].data
        eye = [art.srgb_to_linear(c) for c in art.color("eye")]
        eyes = [face.center.y for face in obj.data.polygons
                if all(abs(a - e) < 0.01 for a, e in zip(colors[face.loop_start].color, eye))]
        self.assertTrue(eyes)
        self.assertGreater(min(eyes), 0.0)

    def test_number_token_top_matches_the_board_contract(self):
        # ThemedBoardRenderer.TokenHeight: the bandit stands on the parchment, digits stay nearly flush.
        top = max(v.co.z for v in pieces.build_number_token(8).data.vertices)
        self.assertLess(top, 0.06)

    def test_tile_seam_is_less_than_one_percent_of_edge_length(self):
        self.assertLess(math.sqrt(3) * (1 - art.TILE_RADIUS), 0.01)

    def test_player_buildings_have_neutral_bright_plinth_rim(self):
        for build in (pieces.build_settlement, pieces.build_city):
            obj = build()
            colors = obj.data.color_attributes["Col"].data
            rim = [colors[loop.index].color for face in obj.data.polygons
                   if all(obj.data.vertices[i].co.z < 0.075 for i in face.vertices)
                   for loop in (obj.data.loops[i] for i in face.loop_indices)]
            self.assertTrue(any(min(c[:3]) > 0.65 and c[3] > 0.9 for c in rim), obj.name)


cases = ([TileContractTests] if TERRAINS else []) + ([ModelGeometryTests] if "Pieces" in SELECTION else [])
suite = unittest.TestSuite(unittest.defaultTestLoader.loadTestsFromTestCase(case) for case in cases)
if not unittest.TextTestRunner(verbosity=2).run(suite).wasSuccessful():
    sys.exit(1)
