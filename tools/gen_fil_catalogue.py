#!/usr/bin/env python3
"""THE FLOOR IS LAVA furniture catalogue -> games/floor_is_lava/catalogue.gd (2026-12-08 room layouts).

Every piece of furniture a generated floor stands up is placed at a real size: a height out of the range a real
one comes in, and the footprint that the model has at that height (scaled the same on every axis). The footprint
per metre of height comes from the model's bounding box, so the generator (which runs on dedicated servers too,
without loading any model) knows each piece's size from this table alone.

Usage: python3 tools/gen_fil_catalogue.py SIZES.txt > games/floor_is_lava/catalogue.gd
SIZES.txt: "kit/name sx sy sz" per line (Models.size_of of every model; a throwaway Godot script prints it).
"""
import sys

# Fields: id, models (the first one sets the footprint; the others are drawn fitted into it), height range (m),
# wall (2 against a wall, 1 either, 0 out in the room), n (up to n side by side), pair (back to back, out in the
# room), perch (a way up may stand on it), tint (r, g, b) or None, stack (units stacked: giant toy bricks).
RED = (0.72, 0.14, 0.12)
T = [
    # 0 garage
    [
        ("bench", ["survival/workbench", "survival/workbench-grind"], (0.9, 1.0), 2, 2, 0, 1, None),
        ("toolchest", ["house/Kitchen_3Drawers", "house/Kitchen_2Drawers", "house/Kitchen_1Drawers"], (0.95, 1.15), 2, 3, 0, 1, RED),
        ("longchest", ["house/Drawer_5"], (0.9, 1.1), 2, 1, 0, 1, (0.25, 0.3, 0.42)),
        ("tank", ["qsurvival/PropaneTank"], (1.1, 1.35), 1, 2, 0, 1, None),
        ("car", ["kaykit_city/car_sedan", "kaykit_city/car_stationwagon", "kaykit_city/car_hatchback"], (1.4, 1.5), 0, 1, 0, 1, None),
        ("truck", ["car/truck", "car/suv"], (1.6, 1.75), 0, 1, 0, 1, None),
        ("van", ["car/van", "car/delivery"], (1.95, 2.2), 0, 1, 0, 1, None),
        ("tractor", ["car/tractor"], (1.5, 1.7), 1, 1, 0, 1, None),
        ("crates", ["kaykit_dungeon/crates_stacked"], (1.5, 1.9), 1, 1, 0, 0, None),
        ("fridge", ["house/Kitchen_Fridge"], (1.75, 2.0), 2, 1, 0, 1, None),
        ("washer", ["furniture/washer", "furniture/dryer"], (0.85, 0.95), 2, 2, 0, 1, None),
        ("tires", ["props/tires"], (0.5, 0.75), 1, 2, 0, 1, None),
        ("drum", ["kaykit_dungeon/barrel_large", "survival/barrel"], (0.7, 0.95), 1, 3, 0, 1, None),
        ("can", ["qsurvival/Can_Red", "qsurvival/Can_Closed", "qsurvival/Can_Open"], (0.25, 0.35), 1, 3, 0, 1, None),
        ("bucket", ["props/bucket"], (0.3, 0.4), 1, 2, 0, 1, None),
        ("cardbox", ["furniture/cardboardBoxClosed", "furniture/cardboardBoxOpen"], (0.3, 0.45), 1, 3, 0, 1, None),
        ("toolbox", ["props/toolbox"], (0.22, 0.3), 1, 2, 0, 1, None),
        ("shelving", ["props/shelf-tall", "kaykit_dungeon/shelves"], (1.8, 2.1), 2, 3, 1, 1, None),
    ],
    # 1 kitchen
    [
        ("counter", ["house/Kitchen_1Drawers", "house/Kitchen_2Drawers", "house/Kitchen_3Drawers", "house/Kitchen_Sink", "house/Kitchen_Oven",
                     "house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2"], (0.9, 1.0), 2, 5, 0, 1, None),
        ("counter2", ["furniture/kitchenCabinet", "furniture/kitchenCabinetDrawer", "furniture/kitchenSink", "furniture/kitchenStoveElectric"], (0.9, 1.0), 2, 4, 0, 1, None),
        ("island", ["furniture/kitchenBar"], (0.95, 1.05), 0, 3, 1, 1, None),
        ("fridgebig", ["furniture/kitchenFridgeLarge"], (1.75, 2.0), 2, 1, 0, 1, None),
        ("fridge", ["house/Kitchen_Fridge"], (1.6, 1.95), 2, 1, 0, 1, None),
        ("minifridge", ["furniture/kitchenFridgeSmall"], (1.3, 1.5), 2, 1, 0, 1, None),
        ("hutch", ["house/Drawer_4"], (1.15, 1.4), 2, 1, 0, 1, None),
        ("pantry", ["furniture/bookcaseClosedDoors"], (1.9, 2.2), 2, 2, 0, 1, None),
        ("table", ["furniture/tableCloth", "furniture/tableCross"], (0.75, 0.8), 0, 1, 0, 1, None),
        ("tablesq", ["kaykit_kitchen/kitchentable_A", "kaykit_kitchen/kitchentable_B"], (0.75, 0.8), 0, 1, 0, 1, None),
        ("tableround", ["kaykit_kitchen/table_round_A_small"], (0.75, 0.8), 0, 1, 0, 0, None),
        ("chair", ["kaykit_kitchen/chair_A", "kaykit_kitchen/chair_B"], (0.9, 1.0), 0, 1, 0, 1, None),
        ("stool", ["furniture/stoolBar"], (0.7, 0.8), 0, 2, 0, 1, None),
        ("crate", ["kaykit_kitchen/crate"], (0.25, 0.35), 1, 2, 0, 1, None),
        ("bin", ["house/Trashcan_Cylindric", "furniture/trashcan"], (0.45, 0.6), 1, 1, 0, 1, None),
    ],
    # 2 kids' room
    [
        ("bed", ["kaykit_furniture/bed_single_A", "kaykit_furniture/bed_single_B"], (0.55, 0.7), 1, 1, 0, 1, None),
        ("bunk", ["furniture/bedBunk"], (1.5, 1.8), 1, 1, 0, 1, None),
        ("desk", ["furniture/desk"], (0.7, 0.8), 2, 1, 0, 1, None),
        ("dresser", ["kaykit_furniture/cabinet_medium"], (0.85, 1.0), 2, 1, 0, 1, None),
        ("cabinet", ["kaykit_furniture/cabinet_small"], (0.85, 1.0), 1, 2, 0, 1, None),
        ("lowshelf", ["furniture/bookcaseOpenLow"], (0.95, 1.15), 2, 3, 0, 1, None),
        ("wardrobe", ["furniture/bookcaseClosed", "furniture/bookcaseClosedDoors"], (1.8, 2.1), 2, 2, 0, 1, None),
        ("blocks2", ["bricks/round-lq-brick-2x4", "bricks/round-lq-brick-2x2"], (0.24, 0.32), 0, 1, 0, 1, None, 2),
        ("blocks3", ["bricks/round-lq-brick-2x4", "bricks/round-lq-brick-2x2"], (0.36, 0.48), 0, 1, 0, 1, None, 3),
        ("toyshelf", ["furniture/bookcaseOpen"], (1.5, 1.9), 2, 2, 0, 0, None),
        ("toychest", ["survival/chest", "kaykit_dungeon/trunk_small_A"], (0.4, 0.55), 1, 1, 0, 1, None),
        ("playtable", ["kaykit_furniture/table_medium"], (0.45, 0.55), 0, 1, 0, 1, None),
        ("toy", ["lunch/toy-tank", "furniture/bear"], (0.3, 0.45), 0, 1, 0, 1, None),
        ("books", ["kaykit_furniture/book_set"], (0.22, 0.3), 1, 2, 0, 1, None),
        ("kidchair", ["kaykit_furniture/chair_C"], (0.75, 0.9), 0, 1, 0, 1, None),
    ],
    # 3 laundry
    [
        ("washer", ["furniture/washer", "furniture/dryer", "house/Bathroom_WashingMachine"], (0.85, 0.95), 2, 4, 0, 1, None),
        ("stack", ["furniture/washerDryerStacked"], (1.7, 1.9), 2, 2, 0, 1, None),
        ("utility", ["house/Kitchen_1Drawers", "house/Kitchen_Sink", "house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2"], (0.9, 1.0), 2, 3, 0, 1, None),
        ("sinktable", ["kaykit_kitchen/kitchentable_sink"], (0.95, 1.05), 2, 1, 0, 1, None),
        ("heater", ["qsurvival/PropaneTank"], (1.1, 1.6), 2, 1, 0, 1, (0.92, 0.92, 0.9)),
        ("cupboard", ["furniture/bookcaseClosedDoors"], (1.9, 2.2), 2, 2, 0, 1, None),
        ("foldtable", ["furniture/table", "kaykit_kitchen/kitchentable_A"], (0.8, 0.9), 0, 1, 0, 1, None),
        ("shelving", ["props/shelf-tall", "kaykit_dungeon/shelves"], (1.8, 2.1), 2, 3, 1, 1, None),
        ("hamper", ["house/Trashcan_Large"], (0.45, 0.6), 1, 2, 0, 1, None),
        ("bucket", ["props/bucket"], (0.3, 0.4), 1, 2, 0, 1, None),
        ("bottle", ["props/container-bottle", "props/hand-wash-bottle"], (0.3, 0.4), 1, 2, 0, 1, None),
        ("box", ["kaykit_proto/Box_C", "kaykit_proto/Box_A"], (0.3, 0.45), 1, 2, 0, 1, None),
    ],
    # 4 living room
    [
        ("sofa", ["kaykit_furniture/couch", "kaykit_furniture/couch_pillows", "house/Couch_Medium1", "house/Couch_Medium2"], (0.8, 0.9), 1, 1, 0, 1, None),
        ("loveseat", ["house/Couch_Small1", "furniture/loungeSofa"], (0.8, 0.9), 1, 1, 0, 1, None),
        ("armchair", ["kaykit_furniture/armchair", "kaykit_furniture/armchair_pillows"], (0.8, 0.9), 1, 1, 0, 1, None),
        ("sideboard", ["house/Drawer_1", "house/Drawer_3", "house/Drawer_2"], (0.8, 0.95), 2, 1, 0, 1, None),
        ("highboy", ["house/Drawer_4"], (1.15, 1.55), 2, 1, 0, 1, None),
        ("curio", ["kaykit_furniture/cabinet_medium_decorated"], (1.0, 1.2), 2, 2, 0, 1, None),
        ("fireplace", ["house/Fireplace"], (1.2, 1.4), 2, 1, 0, 1, None),
        ("bookcase", ["furniture/bookcaseClosed"], (1.8, 2.2), 2, 3, 0, 1, None),
        ("display", ["furniture/bookcaseClosedDoors"], (1.8, 2.2), 2, 2, 0, 1, None),
        ("coffee", ["furniture/tableCoffee", "furniture/tableCoffeeGlass"], (0.4, 0.5), 0, 1, 0, 1, None),
        ("tvunit", ["furniture/cabinetTelevisionDoors", "furniture/cabinetTelevision"], (0.5, 0.65), 2, 1, 0, 1, None),
        ("clock", ["props/grandfathers-clock"], (1.9, 2.2), 2, 1, 0, 0, None),
        ("ottoman", ["furniture/loungeSofaOttoman"], (0.4, 0.5), 0, 1, 0, 1, None),
        ("books", ["kaykit_furniture/book_set", "furniture/books"], (0.2, 0.3), 1, 2, 0, 1, None),
    ],
    # 5 library
    [
        ("bookcase", ["furniture/bookcaseClosed", "furniture/bookcaseOpen", "furniture/bookcaseClosedDoors"], (1.7, 2.2), 2, 4, 1, 1, None),
        ("tallshelf", ["house/Bookshelf", "house/Shelf_Large"], (1.9, 2.2), 2, 3, 1, 0, None),
        ("lowcase", ["furniture/bookcaseOpenLow"], (0.95, 1.15), 1, 3, 1, 1, None),
        ("lowwide", ["furniture/bookcaseClosedWide"], (0.95, 1.15), 2, 3, 0, 0, None),
        ("lowshelf", ["kaykit_furniture/shelf_B_large_decorated"], (0.8, 1.0), 2, 2, 0, 0, None),
        ("desk", ["furniture/desk"], (0.75, 0.8), 1, 1, 0, 1, None),
        ("readtable", ["kaykit_dungeon/table_long"], (0.75, 0.85), 0, 1, 0, 1, None),
        ("table", ["kaykit_dungeon/table_medium"], (0.75, 0.85), 0, 1, 0, 1, None),
        ("catalogue", ["house/Drawer_4"], (1.2, 1.5), 1, 1, 0, 1, None),
        ("cabinet", ["house/Drawer_2"], (0.8, 0.9), 2, 1, 0, 1, None),
        ("clock", ["props/grandfathers-clock"], (1.9, 2.2), 2, 1, 0, 0, None),
        ("armchair", ["furniture/loungeChair", "kaykit_furniture/armchair"], (0.8, 0.9), 1, 1, 0, 1, None),
        ("books", ["kaykit_furniture/book_set", "furniture/books"], (0.2, 0.35), 1, 3, 0, 1, None),
        ("stool", ["kaykit_dungeon/stool", "house/Stool"], (0.45, 0.6), 0, 1, 0, 1, None),
        ("globe", ["props/globe"], (0.9, 1.1), 0, 1, 0, 0, None),
    ],
    # 6 attic
    [
        ("trunk", ["kaykit_dungeon/trunk_large_A", "kaykit_dungeon/trunk_large_B", "kaykit_dungeon/trunk_large_C"], (0.6, 0.8), 1, 2, 0, 1, None),
        ("boxes", ["kaykit_dungeon/box_stacked"], (1.0, 1.4), 1, 1, 0, 1, None),
        ("crates", ["kaykit_dungeon/crates_stacked"], (1.4, 1.9), 1, 1, 0, 1, None),
        ("dresser", ["props/dresser"], (0.9, 1.0), 2, 1, 0, 1, None),
        ("chest", ["sheet:house/Drawer_4", "house/Drawer_4"], (1.1, 1.5), 1, 1, 0, 1, None),
        ("wardrobe", ["furniture/bookcaseClosedDoors", "sheet:furniture/bookcaseClosedDoors"], (1.8, 2.2), 2, 1, 0, 1, None),
        ("sofa", ["sheet:kaykit_furniture/couch", "sheet:house/Couch_Medium1"], (0.8, 0.9), 1, 1, 0, 1, None),
        ("chair", ["sheet:kaykit_furniture/armchair"], (0.8, 0.9), 1, 1, 0, 0, None),
        ("trunkm", ["kaykit_dungeon/trunk_medium_A", "kaykit_dungeon/trunk_medium_B", "kaykit_dungeon/trunk_medium_C"], (0.45, 0.6), 1, 2, 0, 1, None),
        ("barrel", ["kaykit_dungeon/barrel_large", "kaykit_dungeon/keg"], (0.7, 0.9), 1, 2, 0, 1, None),
        ("box", ["kaykit_dungeon/box_large", "kaykit_dungeon/box_small"], (0.4, 0.6), 1, 2, 0, 1, None),
        ("clock", ["props/grandfathers-clock"], (1.9, 2.2), 2, 1, 0, 0, None),
        ("cardbox", ["furniture/cardboardBoxClosed", "furniture/cardboardBoxOpen"], (0.3, 0.45), 1, 3, 0, 1, None),
    ],
]

# Dressing (no collider: you walk through it): [model, height] -> footprint from the model too.
D = ["kaykit_kitchen/chair_A", "kaykit_kitchen/chair_B", "furniture/stoolBar", "furniture/chairDesk", "kaykit_dungeon/chair",
     "furniture/kitchenMicrowave", "props/toolbox", "furniture/televisionModern", "furniture/televisionVintage", "props/globe",
     "furniture/lampRoundFloor", "house/Light_Floor2", "house/Light_Stand1", "kaykit_furniture/lamp_standing", "house/Houseplant_1",
     "house/Houseplant_8", "furniture/pottedPlant", "props/rocking-chair", "props/mannequin", "props/mirror", "props/coat-rack",
     "props/traffic-cone", "props/bucket", "qsurvival/Can_Red", "car/debris-tire", "lunch/toy-tank", "lunch/windup-robot", "furniture/bear",
     "props/rubber-duck", "props/doll", "house/Trashcan_Cylindric", "kaykit_kitchen/crate", "furniture/books", "kaykit_furniture/book_set",
     "furniture/radio", "furniture/computerScreen", "kaykit_furniture/pillow_A", "kaykit_furniture/pillow_B", "furniture/speaker",
     "house/Stool", "kaykit_halloween/lantern_standing", "kaykit_dungeon/candle_triple", "props/closed-umbrella", "furniture/loungeSofaOttoman",
     "kaykit_dungeon/stool", "survival/box", "kaykit_proto/Box_A", "kaykit_proto/Box_C", "props/container-bottle", "props/hand-wash-bottle",
     "kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "furniture/kitchenStove", "kaykit_kitchen/jar_A_large", "kaykit_kitchen/bowl",
     "qsurvival/WaterBottle_2", "furniture/sideTableDrawers", "house/NightStand_1", "house/NightStand_2", "furniture/sideTable",
     "kaykit_furniture/cactus_medium_A", "props/skateboard", "survival/barrel", "survival/chest", "kaykit_dungeon/barrel_small",
     "kaykit_dungeon/trunk_small_B", "furniture/cardboardBoxOpen", "props/towel", "house/Bathroom_Towel", "kaykit_kitchen/towelrail"]


def main():
    S = {}
    for line in open(sys.argv[1]):
        p = line.split()
        if len(p) == 4:
            S[p[0]] = tuple(map(float, p[1:]))

    def ratio(m):
        x, y, z = S[m.replace("sheet:", "")]
        return round(x / y, 3), round(z / y, 3)

    out = ["extends RefCounted",
           "## THE FLOOR IS LAVA furniture catalogue (generated by tools/gen_fil_catalogue.py from the models' bounding boxes;",
           "## edit the table there and run it again). Per room (procgen.gd THEMES order) the pieces a floor is furnished",
           "## with: {\"id\", \"v\": models (the first sets the footprint, the others are drawn fitted into it), \"h\": [lo, hi]",
           "## heights a real one comes in, \"r\": [width, depth] per metre of height (the model's own proportions: placed at",
           "## height h a piece is r * h across, so nothing is stretched), \"wall\" (2 against a wall, 1 either, 0 out in",
           "## the room), \"n\" (up to n side by side), \"pair\" (back to back out in the room), \"perch\" (a way up may stand on",
           "## it), \"tint\", \"stack\" (giant toy bricks, units stacked)}.",
           "",
           "const CAT := ["]
    for th in T:
        out.append("\t[")
        for it in th:
            iid, vs, h, wall, n, pair, perch, tint = it[:8]
            stack = it[8] if len(it) > 8 else 1
            rw, rd = ratio(vs[0])
            if stack > 1:
                # a brick's height is a third of the stack (or a half): its footprint per metre of the whole stack
                rw, rd = round(rw / stack, 3), round(rd / stack, 3)
            ts = "null" if tint is None else "Color(%.2f, %.2f, %.2f)" % tint
            out.append("\t\t{\"id\": \"%s\", \"v\": [%s], \"h\": [%.2f, %.2f], \"r\": [%.3f, %.3f], \"wall\": %d, \"n\": %d, \"pair\": %s, \"perch\": %s, \"tint\": %s, \"stack\": %d}," % (
                iid, ", ".join('"%s"' % v for v in vs), h[0], h[1], rw, rd, wall, n, "true" if pair else "false", "true" if perch else "false", ts, stack))
        out.append("\t],")
    out.append("]")
    out.append("")
    out.append("## Dressing (no collider): model -> [width, depth] per metre of height.")
    out.append("const DRESS := {")
    for m in D:
        rw, rd = ratio(m)
        out.append("\t\"%s\": [%.3f, %.3f]," % (m, rw, rd))
    out.append("}")
    print("\n".join(out))


main()
