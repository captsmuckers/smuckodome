extends RefCounted
## THE FLOOR IS LAVA: what a generated floor LOOKS like (2026-12-08 room overhaul, owner: "if the floor is a
## garage it should look like we're in a garage; if it's a kitchen, a kitchen"; no blocky or hand-made stand-ins).
## game.gd still builds every collider exactly as before from procgen.gd's records; this only draws, on every peer
## that draws (nothing on a dedicated server), from the tower seed, so every client sees the same room:
##  - every perch is a real model fitted to its collider box: the room's furniture that suits the box's size
##    (a counter, a washer, a tool chest, a bookcase...), several side by side or stacked when the box is long or
##    tall (fill()), turned to face into the room. A box on a box gets the small things (a microwave, a crate),
##    one against a wall up high a wall cabinet or a shelf; platforms on posts a deck on a frame, hung platforms
##    a deck (or a lamp) on chains; procgen.gd's "v" tags pick the model for the hand-made pieces (the car, the
##    fridge, the fireplace...). Ladders are ladder models.
##  - the room shell (shell()): its own floor, wall finish and ceiling (models/surfaces/fil_*.png from
##    tools/gen_fil_surfaces.py), ceiling lights, the garage door, windows, a door and wall decor;
##  - set dressing (dress()): flat on the walls where nothing climbs, and floor things in the clear spots along
##    the walls, away from every perch, climb and hatch. None of it has a collider: routes and reach are untouched.
## Variety: a model is placed at most MAX_USE times on a floor while another one fits (used / placed).
## Since the room layouts (2026-12-08, rooms.gd) the furniture records carry their own models ("parts": each at
## its real size, _parts()) and the dressing comes as "prop" records (_prop()): fill() and the groups below are
## only for records without them. Things over the furniture are hung decks ("hung", "rim"), decks fixed to the
## wall ("wall", _wall_deck()) and the teases' looks (_tease_look()).

const Models = preload("res://scripts/models.gd")
const Build = preload("res://scripts/build.gd")
const Procgen = preload("res://games/floor_is_lava/procgen.gd")
const Cat = preload("res://games/floor_is_lava/catalogue.gd")
## Models rooms.gd uses outside the catalogue (upper cabinets, rugs, the TV, stools ...).
const _ROOM_EXTRA := ["furniture/kitchenCabinetUpper", "furniture/kitchenCabinetUpperDouble", "kaykit_kitchen/kitchencabinet", "house/Carpet_Round",
	"house/Carpet_1", "house/Carpet_2", "kaykit_furniture/rug_rectangle_A", "kaykit_furniture/rug_rectangle_B", "kaykit_furniture/rug_oval_A",
	"kaykit_furniture/rug_rectangle_stripes_A", "kaykit_furniture/rug_rectangle_stripes_B", "furniture/rugRound", "kaykit_kitchen/pan_B"]

const HX := 12.5
const HZ := 7.5
const CLEAR := 8.7
const MAX_USE := 3
const Rooms = preload("res://games/floor_is_lava/rooms.gd")
const RK: float = Rooms.K     # the room's scale (rooms.gd K): walls, doors and windows are as big as the furniture
const SPAWN := Rect2(-8.0, 3.4, 14.0, 4.1)

var par: Node3D
var k := 0
var th := 0
var B := 0.0
var recs: Array = []
var holes_up: Array = []      # the hatches in this floor's ceiling
var holes_dn: Array = []      # the hatches in its floor (the way in from below)
var rng := RandomNumberGenerator.new()
var used := {}                # model -> instances on this floor
var placed := {}              # model -> placements (a row of 3 counters is one)
var foot: Array = []          # Rect2s of everything that stands, climbs or opens (dressing keeps clear)
var dressed: Array = []       # Rect2s of floor dressing already placed
var _below: Array = []        # [Rect2, top] of floor boxes (a raised box resting on one is "on top")
var _has_rugs := false        # rooms.gd laid rugs under its sets (no random ones then)

# ------------------------------------------------------------------ the catalogue

## What fills a perch box, per room (THEMES order). fill() keeps the ones whose shape fits the box.
## POOL: against a wall (counter runs, appliances, washers, bookcases, wardrobes, tool chests);
## MID_POOL: standing free in the room (an island, a table, a trunk, a crate pile): nothing that belongs on a wall.
const POOL := [
	# garage
	["survival/workbench", "survival/workbench-grind", "house/Kitchen_3Drawers", "house/Kitchen_2Drawers", "props/shelf-tall",
		"kaykit_dungeon/crates_stacked", "props/tires", "kaykit_kitchen/fridge_B", "house/Drawer_5", "survival/box-large", "survival/barrel"],
	# kitchen
	["kaykit_kitchen/kitchencounter_straight_A", "kaykit_kitchen/kitchencounter_straight_B", "kaykit_kitchen/kitchencounter_sink",
		"furniture/kitchenCabinet", "furniture/kitchenCabinetDrawer", "furniture/kitchenSink", "furniture/kitchenStoveElectric",
		"kaykit_kitchen/oven", "kaykit_kitchen/fridge_A", "furniture/kitchenFridgeLarge", "house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2",
		"house/Kitchen_2Drawers", "kaykit_kitchen/kitchencabinet", "house/Kitchen_Oven",
		"furniture/bookcaseClosedDoors"],
	# kids' room
	["kaykit_furniture/cabinet_medium", "kaykit_furniture/cabinet_small", "kaykit_furniture/bed_single_A", "kaykit_furniture/bed_single_B",
		"furniture/cabinetBedDrawer", "furniture/bookcaseOpenLow", "furniture/bookcaseClosed", "furniture/desk", "props/dresser",
		"furniture/sideTableDrawers", "furniture/bedSingle", "furniture/bedBunk"],
	# laundry
	["furniture/washer", "furniture/dryer", "furniture/washerDryerStacked", "house/Bathroom_WashingMachine", "kaykit_kitchen/kitchentable_sink",
		"furniture/kitchenCabinet", "furniture/kitchenCabinetDrawer", "props/shelf-tall", "furniture/bookcaseClosedDoors", "house/Kitchen_Cabinet1",
		"furniture/bathroomSink", "house/Kitchen_1Drawers", "kaykit_kitchen/kitchencabinet"],
	# living room
	["furniture/loungeSofa", "furniture/loungeSofaLong", "furniture/cabinetTelevision", "furniture/cabinetTelevisionDoors", "furniture/bookcaseClosedWide",
		"furniture/bookcaseClosedDoors", "kaykit_furniture/couch", "kaykit_furniture/couch_pillows", "kaykit_furniture/cabinet_medium_decorated",
		"house/Drawer_1", "house/Drawer_3", "props/grandfathers-clock", "house/Couch_Medium1", "house/Bookshelf", "house/Fireplace"],
	# library
	["furniture/bookcaseClosed", "furniture/bookcaseClosedWide", "furniture/bookcaseClosedDoors", "furniture/bookcaseOpen",
		"furniture/bookcaseOpenLow", "kaykit_furniture/shelf_B_large_decorated", "house/Bookshelf", "house/Drawer_2", "house/Drawer_4",
		"props/grandfathers-clock", "kaykit_furniture/cabinet_medium", "furniture/desk"],
	# attic
	["kaykit_dungeon/trunk_large_A", "kaykit_dungeon/trunk_large_B", "kaykit_dungeon/trunk_medium_A", "kaykit_dungeon/box_stacked",
		"kaykit_dungeon/crates_stacked", "kaykit_dungeon/barrel_large", "survival/chest", "furniture/cardboardBoxClosed", "props/dresser",
		"house/Drawer_4", "house/NightStand_2", "furniture/bookcaseClosedDoors", "sheet:house/Drawer_1"],
]
const MID_POOL := [
	["kaykit_kitchen/kitchentable_A", "survival/workbench", "kaykit_dungeon/crates_stacked", "kaykit_dungeon/box_large", "survival/box-large",
		"props/tires", "survival/barrel", "kaykit_dungeon/barrel_large", "survival/box", "house/Kitchen_3Drawers"],
	["kaykit_kitchen/kitchentable_A", "kaykit_kitchen/kitchentable_B", "furniture/kitchenBar", "furniture/tableCloth",
		"kaykit_kitchen/kitchencounter_straight_A", "kaykit_kitchen/table_round_A", "furniture/table", "furniture/tableCross",
		"furniture/tableCrossCloth", "furniture/kitchenBarEnd", "kaykit_kitchen/table_round_A_small", "kaykit_kitchen/chair_stool",
		"furniture/stoolBar", "house/Kitchen_1Drawers", "house/Trashcan_Cylindric"],
	["kaykit_furniture/table_small", "kaykit_furniture/table_medium", "survival/chest", "kaykit_dungeon/trunk_small_A",
		"bricks/round-lq-brick-2x2", "bricks/round-lq-brick-2x4", "furniture/bedSingle", "kaykit_furniture/bed_single_A"],
	["kaykit_kitchen/kitchentable_A", "kaykit_kitchen/kitchentable_B", "furniture/cardboardBoxClosed", "house/Trashcan_Large",
		"furniture/washer", "furniture/dryer", "furniture/cardboardBoxOpen", "kaykit_proto/Box_C", "house/Trashcan_Cylindric",
		"house/Kitchen_1Drawers", "kaykit_kitchen/kitchentable_sink", "furniture/bench"],
	["furniture/tableCoffee", "furniture/tableCoffeeSquare", "furniture/tableCoffeeGlass", "kaykit_furniture/table_low",
		"furniture/loungeSofaOttoman", "kaykit_furniture/table_medium", "furniture/sideTableDrawers", "furniture/sideTable", "house/NightStand_1",
		"house/NightStand_3", "house/Drawer_1", "kaykit_furniture/cabinet_small", "furniture/benchCushion", "kaykit_furniture/pillow_B",
		"furniture/loungeChair", "kaykit_furniture/armchair"],
	["kaykit_dungeon/table_medium", "kaykit_dungeon/table_long", "furniture/desk", "furniture/table", "furniture/loungeChair",
		"furniture/bookcaseClosedWide", "furniture/bookcaseClosed", "house/NightStand_2", "house/Drawer_2", "house/Drawer_4",
		"kaykit_furniture/cabinet_medium", "kaykit_dungeon/stool", "furniture/sideTableDrawers", "house/Bookshelf", "furniture/bench"],
	["kaykit_dungeon/trunk_large_C", "kaykit_dungeon/trunk_medium_B", "kaykit_dungeon/trunk_medium_C", "kaykit_dungeon/box_large",
		"kaykit_dungeon/keg", "survival/box-large", "furniture/cardboardBoxOpen", "sheet:kaykit_furniture/couch", "sheet:furniture/tableCoffee"],
]
## Tall perches on posts (a platform): one real piece of furniture from the floor up to the top (a shelving rack, a
## pantry, a bunk bed, a bookcase, a wardrobe), never a deck on sticks.
const PLAT_POOL := [
	["props/shelf-tall"],
	["house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2", "kaykit_kitchen/fridge_A"],
	["furniture/bedBunk", "furniture/bookcaseClosed", "kaykit_furniture/cabinet_medium", "bricks/round-lq-brick-2x2"],
	["props/shelf-tall", "furniture/washerDryerStacked", "furniture/bookcaseClosedDoors", "house/Kitchen_Cabinet1"],
	["furniture/bookcaseClosedWide", "house/Bookshelf", "furniture/bookcaseClosed", "furniture/bookcaseClosedDoors"],
	["furniture/bookcaseClosed", "furniture/bookcaseClosedWide", "house/Bookshelf", "furniture/bookcaseOpen"],
	["furniture/bookcaseClosedDoors", "kaykit_dungeon/crates_stacked", "kaykit_dungeon/box_stacked", "kaykit_dungeon/trunk_large_A"],
]
## Hung perches: a light fixture you can stand on (small), else a real hanging shelf / rack model on chains.
const HANG_RACK := ["kaykit_proto/Pallet_Large", "kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_B_large", "kaykit_dungeon/shelf_large",
	"kaykit_dungeon/floor_wood_large_dark", "kaykit_dungeon/floor_wood_large_dark", "kaykit_dungeon/floor_wood_large"]
## Small things that sit on another box (a box resting on a perch).
## The pieces that say which room this is get picked more often when they fit (garage: benches, tool chests,
## shelving, tyres; kitchen: counters and appliances; ...).
const HERO := {"survival/workbench": 3.0, "survival/workbench-grind": 2.0, "house/Kitchen_3Drawers": 2.5, "house/Kitchen_2Drawers": 2.0,
	"props/shelf-tall": 2.5, "props/tires": 2.0, "kaykit_kitchen/fridge_B": 1.5, "kaykit_kitchen/kitchencounter_straight_A": 2.0,
	"kaykit_kitchen/kitchencounter_sink": 2.0, "kaykit_kitchen/oven": 2.0, "furniture/kitchenStoveElectric": 2.0, "kaykit_kitchen/fridge_A": 1.5,
	"furniture/washer": 2.5, "furniture/dryer": 2.5, "furniture/washerDryerStacked": 2.5, "house/Bathroom_WashingMachine": 2.0,
	"kaykit_furniture/bed_single_A": 2.0, "kaykit_furniture/bed_single_B": 2.0, "survival/chest": 1.5, "furniture/bookcaseOpen": 1.5,
	"kaykit_furniture/couch": 2.0, "kaykit_furniture/couch_pillows": 2.0, "kaykit_furniture/armchair": 2.0, "furniture/loungeSofa": 2.0,
	"furniture/bookcaseClosed": 2.5, "furniture/bookcaseClosedWide": 2.5, "house/Bookshelf": 2.5, "kaykit_dungeon/trunk_large_A": 2.0,
	"kaykit_dungeon/trunk_large_B": 2.0, "kaykit_dungeon/trunk_medium_A": 2.0}
const ON_TOP := [
	["kaykit_proto/Box_A", "kaykit_proto/Box_C", "survival/box", "kaykit_dungeon/box_small", "props/toolbox", "survival/chest"],
	["furniture/kitchenMicrowave", "kaykit_kitchen/crate", "furniture/kitchenCabinetDrawer", "kaykit_kitchen/fridge_B", "furniture/kitchenFridgeSmall"],
	["kaykit_proto/Box_B", "survival/chest", "furniture/cardboardBoxClosed", "kaykit_furniture/cabinet_small", "furniture/bear"],
	["furniture/dryer", "furniture/cardboardBoxClosed", "kaykit_proto/Box_C", "furniture/washer"],
	["kaykit_furniture/cabinet_small", "furniture/sideTableDrawers", "house/NightStand_1", "furniture/cabinetTelevision"],
	["kaykit_furniture/cabinet_small", "house/NightStand_2", "furniture/sideTableDrawers", "kaykit_furniture/shelf_B_small_decorated"],
	["kaykit_dungeon/trunk_small_A", "kaykit_dungeon/trunk_small_B", "kaykit_dungeon/box_small", "furniture/cardboardBoxClosed"],
]
## A box against a wall up off the floor (not on anything): a wall cabinet, or a shelf when it's thin.
const WALL_UNIT := [
	["kaykit_dungeon/shelf_large", "kaykit_proto/Pallet_Small"],
	["furniture/kitchenCabinetUpper", "furniture/kitchenCabinetUpperDouble", "furniture/kitchenCabinetUpperLow"],
	["kaykit_furniture/shelf_B_large", "kaykit_furniture/cabinet_small"],
	["furniture/bathroomCabinet", "furniture/kitchenCabinetUpperLow", "kaykit_furniture/shelf_B_large"],
	["kaykit_furniture/shelf_B_large", "furniture/cabinetTelevision"],
	["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big"],
	["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_B_large"],
]
## The hand-made pieces' tags (procgen.gd Ctx.v) -> what they are.
const TAG := {
	"workbench": ["survival/workbench", "survival/workbench-grind", "kaykit_kitchen/kitchentable_A"],
	"toolchest": ["house/Kitchen_3Drawers", "house/Kitchen_2Drawers", "house/Drawer_5"],
	"crate": ["kaykit_dungeon/box_large", "survival/box-large", "kaykit_proto/Box_A", "kaykit_dungeon/box_small"],
	"tires": ["props/tires"],
	"rack": ["props/shelf-tall", "house/Kitchen_3Drawers"],
	"heater": ["qsurvival/PropaneTank"],
	"counter": ["kaykit_kitchen/kitchencounter_straight_A", "kaykit_kitchen/kitchencounter_straight_B", "kaykit_kitchen/kitchencounter_sink",
		"furniture/kitchenCabinet", "furniture/kitchenCabinetDrawer", "furniture/kitchenSink"],
	"pantry": ["house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2", "furniture/bookcaseClosedDoors"],
	"hutch": ["furniture/bookcaseClosedDoors", "house/Kitchen_Cabinet2"],
	"fridge": ["kaykit_kitchen/fridge_A", "furniture/kitchenFridgeLarge", "house/Kitchen_Fridge", "kaykit_kitchen/fridge_B"],
	"stove": ["kaykit_kitchen/oven", "kaykit_kitchen/stove_multi", "furniture/kitchenStoveElectric", "house/Kitchen_Oven"],
	"hood": ["kaykit_kitchen/extractorhood"],
	"toychest": ["survival/chest", "kaykit_dungeon/trunk_small_A", "kaykit_proto/Box_B"],
	"dresser": ["props/dresser", "furniture/cabinetBedDrawer", "kaykit_furniture/cabinet_medium", "house/Drawer_3"],
	"wardrobe": ["furniture/bookcaseClosedDoors", "house/Kitchen_Cabinet1", "furniture/bookcaseClosed"],
	"beanbag": ["furniture/loungeSofaOttoman", "kaykit_furniture/pillow_A", "kaykit_furniture/pillow_B"],
	"desk": ["furniture/desk", "furniture/deskCorner", "kaykit_furniture/table_medium", "kaykit_dungeon/table_medium"],
	"toyshelf": ["furniture/bookcaseOpen", "props/shelf-tall", "furniture/bookcaseOpenLow"],
	"bookcase": ["furniture/bookcaseClosed", "furniture/bookcaseClosedWide", "furniture/bookcaseOpen", "house/Bookshelf"],
	"washer": ["furniture/washer", "furniture/dryer", "house/Bathroom_WashingMachine"],
	"washerdryer": ["furniture/washerDryerStacked", "furniture/washer", "furniture/dryer"],
	"sink": ["kaykit_kitchen/kitchentable_sink", "furniture/bathroomSink", "house/Kitchen_Sink"],
	"cupboard": ["furniture/bookcaseClosedDoors", "house/Kitchen_Cabinet1", "house/Kitchen_Cabinet2"],
	"basket": ["kaykit_proto/Box_C", "furniture/cardboardBoxOpen", "kaykit_kitchen/crate"],
	"boiler": ["qsurvival/PropaneTank", "kaykit_kitchen/fridge_B"],
	"foldtable": ["kaykit_kitchen/kitchentable_A", "kaykit_kitchen/kitchentable_B", "furniture/table"],
	"shelving": ["props/shelf-tall", "house/Shelf_Large"],
	"sofa": ["furniture/loungeSofa", "furniture/loungeSofaLong", "kaykit_furniture/couch", "kaykit_furniture/couch_pillows", "house/Couch_Medium1"],
	"piano": ["kaykit_furniture/cabinet_medium_decorated", "furniture/cabinetTelevisionDoors"],
	"cabinet": ["furniture/bookcaseClosedDoors", "kaykit_furniture/cabinet_medium", "house/Drawer_1", "furniture/cabinetTelevisionDoors"],
	"armchair": ["furniture/loungeChair", "furniture/loungeChairRelax", "kaykit_furniture/armchair", "kaykit_furniture/armchair_pillows", "house/Couch_Small1"],
	"fireplace": ["house/Fireplace"],
	"chimney": ["kaykit_dungeon/pillar"],
	"filing": ["house/Drawer_2", "furniture/sideTableDrawers", "house/NightStand_3", "house/Kitchen_3Drawers"],
	"stool": ["kaykit_dungeon/stool", "house/Stool", "furniture/loungeSofaOttoman"],
	"globe": ["props/globe"],
	"trunk": ["kaykit_dungeon/trunk_large_A", "kaykit_dungeon/trunk_large_B", "kaykit_dungeon/trunk_medium_C", "kaykit_dungeon/trunk_large_C"],
	"trunks": ["kaykit_dungeon/trunk_medium_A", "kaykit_dungeon/trunk_medium_B", "kaykit_dungeon/trunk_small_B"],
	"boxes": ["kaykit_dungeon/box_stacked", "kaykit_dungeon/crates_stacked", "furniture/cardboardBoxClosed"],
	"barrel": ["survival/barrel", "kaykit_dungeon/barrel_large", "props/tires"],
}
## Models that read right as several side by side (a run of counters) or stacked (crates, a washer on a washer).
const ROW := {"kaykit_kitchen/kitchencounter_straight_A": 1, "kaykit_kitchen/kitchencounter_straight_B": 1, "furniture/kitchenCabinet": 1,
	"furniture/kitchenCabinetDrawer": 1, "furniture/kitchenCabinetUpper": 1, "furniture/kitchenCabinetUpperDouble": 1,
	"furniture/kitchenCabinetUpperLow": 1, "house/Kitchen_2Drawers": 1, "house/Kitchen_3Drawers": 1, "furniture/washer": 1,
	"furniture/dryer": 1, "furniture/bookcaseClosed": 1, "furniture/bookcaseOpen": 1, "house/Bookshelf": 1,
	"kaykit_dungeon/shelf_large": 1, "kaykit_furniture/shelf_B_large": 1, "props/shelf-tall": 1, "furniture/bookcaseClosedDoors": 1,
	"house/Kitchen_Cabinet1": 1, "kaykit_proto/Box_A": 1, "kaykit_proto/Box_B": 1, "kaykit_proto/Box_C": 1, "survival/box-large": 1,
	"kaykit_dungeon/box_large": 1, "kaykit_dungeon/trunk_large_A": 1, "kaykit_dungeon/trunk_medium_A": 1,
	"furniture/cardboardBoxClosed": 1, "kaykit_dungeon/floor_wood_large": 1, "kaykit_dungeon/floor_wood_large_dark": 1,
	"house/Drawer_2": 1, "house/Drawer_4": 1, "furniture/bookcaseClosedWide": 1, "kaykit_kitchen/kitchentable_A": 1,
	"props/tires": 1}
## Shallow things that go back to back when the box is deep (a double-sided bookcase, a kitchen island).
const PAIR := {"furniture/bookcaseClosed": 1, "furniture/bookcaseClosedWide": 1, "furniture/bookcaseOpen": 1, "furniture/bookcaseOpenLow": 1,
	"furniture/bookcaseClosedDoors": 1, "house/Bookshelf": 1, "props/shelf-tall": 1, "kaykit_kitchen/kitchencounter_straight_A": 1,
	"kaykit_kitchen/kitchencounter_straight_B": 1, "furniture/kitchenCabinet": 1, "furniture/kitchenCabinetDrawer": 1,
	"house/Kitchen_2Drawers": 1, "house/Kitchen_3Drawers": 1, "house/Kitchen_Cabinet1": 1, "house/Kitchen_Cabinet2": 1,
	"furniture/cabinetTelevision": 1, "furniture/cabinetTelevisionDoors": 1, "kaykit_furniture/cabinet_medium": 1, "house/Drawer_1": 1,
	"house/Drawer_2": 1, "house/Drawer_3": 1, "house/Drawer_4": 1, "furniture/washer": 1, "furniture/dryer": 1,
	"props/dresser": 1, "furniture/loungeSofa": 1, "kaykit_furniture/couch": 1}
const STACK := {"house/Kitchen_Cabinet1": 1, "house/Kitchen_Cabinet2": 1, "props/shelf-tall": 1, "furniture/bookcaseClosed": 1, "furniture/bookcaseClosedWide": 1, "house/Bookshelf": 1, "furniture/washerDryerStacked": 1, "bricks/round-lq-brick-2x2": 1, "bricks/round-lq-brick-2x4": 1, "kaykit_proto/Box_A": 1, "kaykit_proto/Box_B": 1, "kaykit_proto/Box_C": 1, "survival/box-large": 1, "survival/box": 1,
	"kaykit_dungeon/box_large": 1, "kaykit_dungeon/box_small": 1, "furniture/cardboardBoxClosed": 1, "furniture/washer": 1,
	"furniture/dryer": 1, "props/tires": 1, "kaykit_dungeon/trunk_large_A": 1, "kaykit_dungeon/trunk_large_B": 1,
	"kaykit_dungeon/trunk_medium_A": 1, "kaykit_dungeon/trunk_medium_B": 1, "kaykit_dungeon/trunk_medium_C": 1,
	"kaykit_dungeon/trunk_small_B": 1,
	"kaykit_dungeon/barrel_large": 1, "house/Drawer_5": 1, "kaykit_dungeon/crates_stacked": 1, "furniture/bookcaseOpenLow": 1,
	"kaykit_kitchen/crate": 1}

## Kenney's furniture is pale pine; the living room and the library stain it dark (its "wood" material).
const STAIN := [null, null, null, null, Color(0.42, 0.26, 0.16), Color(0.34, 0.2, 0.12), null]
## Lamps you can stand on (small hung perches, the "pendant" / "lamp" pieces).
const LAMP := [["furniture/lampSquareCeiling"], ["house/Light_Ceiling1", "house/Light_Ceiling3", "house/Light_Ceiling4"],
	["house/Light_Ceiling2", "house/Light_Ceiling6"], ["furniture/lampSquareCeiling", "house/Light_Ceiling4"],
	["house/Light_Chandelier", "house/Light_Ceiling5"], ["house/Light_Ceiling5", "house/Light_Chandelier", "kaykit_halloween/lantern_hanging"],
	["kaykit_halloween/lantern_hanging", "house/Light_CeilingSingle"]]
const SHELF := ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_B_large", "kaykit_furniture/shelf_B_large", "kaykit_furniture/shelf_B_large",
	"kaykit_furniture/shelf_A_big", "kaykit_dungeon/shelf_large", "kaykit_dungeon/shelf_large"]
const CHAIN := [Color(0.3, 0.3, 0.32), Color(0.3, 0.3, 0.32), Color(0.82, 0.68, 0.45), Color(0.6, 0.6, 0.62), Color(0.72, 0.6, 0.3),
	Color(0.72, 0.6, 0.3), Color(0.75, 0.6, 0.38)]
const TOY := [Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4), Color(0.75, 0.45, 0.9)]

## The shell per room: [floor, lower wall, upper wall, band height (lower up to it), ceiling]; texture metres in SURF_M.
const SHELL := [
	["concrete_oil", "cinder", "cinder", 0.0, "plaster_cream"],
	["checker", "subway", "plaster_cream", 2.2, "plaster_cream"],
	["carpet_kids", "wallpaper_kids", "wallpaper_kids", 0.0, "plaster_cream"],
	["lino", "subway_blue", "plaster_mint", 1.8, "plaster_cream"],
	["parquet", "panel_light", "damask", 1.3, "plaster_cream"],
	["boards_dark", "panel_dark", "plaster_green", 2.6, "panel_dark"],
	["boards_attic", "boards_attic", "boards_attic", 0.0, "boards_attic"],
]
const SURF_M := {"concrete_oil": 4.0, "cinder": 1.6, "plaster_cream": 3.0, "checker": 2.0, "subway": 1.2, "carpet_kids": 2.0,
	"wallpaper_kids": 1.6, "lino": 1.2, "subway_blue": 1.2, "plaster_mint": 3.0, "parquet": 1.6, "panel_light": 1.2, "damask": 1.6,
	"boards_dark": 2.0, "panel_dark": 1.2, "plaster_green": 3.0, "boards_attic": 2.4, "boards_light": 2.0, "panel": 1.2}
## Ceiling lights (the three lamp spots of game.gd _room): model, size.
const LIGHT := [["furniture/lampSquareCeiling", Vector3(0.35, 0.22, 1.9)], ["house/Light_Ceiling3", Vector3(0.7, 0.9, 0.7)],
	["house/Light_Ceiling2", Vector3(0.8, 0.6, 0.8)], ["furniture/lampSquareCeiling", Vector3(0.35, 0.22, 1.9)],
	["house/Light_Chandelier", Vector3(1.3, 0.9, 1.3)], ["house/Light_Ceiling5", Vector3(0.8, 0.7, 0.8)],
	["house/Light_CeilingSingle", Vector3(0.35, 0.7, 0.35)]]

## Wall decor per room (flat on a wall): [model, width, height, centre height]. "window" entries also get curtains
## in the living room and the library.
const WALL_DECO := [
	[["props/wall-corkboard", 1.6, 1.1, 1.8], ["factory/pipe-large-valve", 0.7, 0.7, 6.8], ["kaykit_kitchen/shelf_papertowel", 0.9, 0.5, 1.6],
		["house/Window_Small1", 1.1, 1.4, 6.0], ["props/wall-corkboard", 2.0, 1.2, 2.0]],
	[["house/Window_Large1", 1.8, 1.7, 2.6], ["house/Window_Small1", 1.1, 1.4, 2.4], ["kaykit_kitchen/shelf_papertowel_decorated", 1.0, 0.6, 1.7],
		["kaykit_kitchen/towelrail", 0.8, 0.3, 1.1], ["kaykit_furniture/pictureframe_medium", 0.8, 0.8, 3.2], ["house/Window_Large2", 1.8, 1.7, 5.6]],
	[["house/Window_Large2", 1.8, 1.7, 2.4], ["kaykit_furniture/pictureframe_large_A", 1.2, 0.9, 2.0], ["kaykit_furniture/pictureframe_small_C", 0.7, 0.7, 1.6],
		["kaykit_furniture/pictureframe_large_B", 1.3, 0.8, 3.0], ["props/wall-corkboard", 1.2, 0.85, 1.7], ["house/Window_Large1", 1.8, 1.7, 5.5]],
	[["house/Window_Small2", 1.1, 1.4, 2.4], ["props/towel-rack", 1.0, 0.5, 1.3], ["house/Bathroom_Towel", 0.9, 0.5, 1.2],
		["kaykit_kitchen/shelf_papertowel", 0.9, 0.5, 1.7], ["house/Bathroom_Mirror1", 0.6, 0.9, 1.7], ["house/Window_Small3", 1.1, 1.4, 5.5]],
	[["house/Window_Large1", 1.8, 1.7, 2.6], ["kaykit_furniture/pictureframe_large_A", 1.4, 1.0, 2.4], ["kaykit_furniture/pictureframe_large_B", 1.6, 1.0, 3.6],
		["props/mirror", 0.9, 0.9, 2.2], ["furniture/televisionModern", 1.6, 1.0, 1.9], ["kaykit_furniture/pictureframe_medium", 0.8, 0.8, 2.2],
		["house/Window_Large2", 1.8, 1.7, 5.8]],
	[["house/Window_Round1", 1.1, 1.8, 3.0], ["house/Window_Large2", 1.8, 1.7, 3.0], ["kaykit_furniture/pictureframe_large_A", 1.2, 0.9, 3.6],
		["kaykit_furniture/pictureframe_medium", 0.8, 0.8, 2.0], ["kaykit_dungeon/torch_mounted", 0.4, 0.8, 2.6], ["house/Window_Round1", 1.1, 1.8, 6.0],
		["kaykit_furniture/pictureframe_large_B", 1.4, 0.9, 5.2]],
	[["house/Window_Round1", 1.0, 1.6, 3.4], ["kaykit_dungeon/wall_shelves", 1.6, 1.6, 1.8], ["props/mirror", 0.8, 0.8, 1.6],
		["kaykit_furniture/pictureframe_large_B", 1.2, 0.8, 2.2], ["house/Window_Small2", 1.1, 1.4, 6.2]],
]
## Floor things along the walls (no collider): [model, width, depth, height].
const FLOOR_DECO := [
	[["props/tires", 0.9, 0.9, 0.55], ["props/traffic-cone", 0.45, 0.45, 0.6], ["survival/bottle-large", 0.35, 0.35, 0.55], ["qsurvival/PropaneTank", 0.45, 0.45, 0.8],
		["survival/barrel", 0.6, 0.6, 0.9], ["props/bucket", 0.4, 0.4, 0.45], ["props/skateboard", 0.3, 0.8, 0.14], ["kaykit_dungeon/barrel_large", 0.6, 0.6, 0.9],
		["survival/tool-shovel", 0.3, 0.1, 1.2], ["qsurvival/Can_Red", 0.3, 0.3, 0.35]],
	[["house/Trashcan_Cylindric", 0.45, 0.45, 0.75], ["kaykit_kitchen/chair_A", 0.5, 0.5, 0.95], ["kaykit_kitchen/chair_B", 0.5, 0.5, 0.95],
		["house/Houseplant_4", 0.4, 0.4, 0.9], ["kaykit_kitchen/crate", 0.6, 0.45, 0.35], ["kaykit_kitchen/chair_stool", 0.45, 0.45, 0.7],
		["furniture/trashcan", 0.4, 0.4, 0.7], ["kaykit_kitchen/table_round_A_small", 1.0, 1.0, 0.8]],
	[["furniture/bear", 0.5, 0.4, 0.6], ["props/doll", 0.3, 0.2, 0.55], ["props/rubber-duck", 0.45, 0.45, 0.45], ["lunch/dino", 0.6, 0.3, 0.6],
		["lunch/toy-tank", 0.55, 0.45, 0.35], ["lunch/windup-robot", 0.35, 0.3, 0.6], ["kaykit_furniture/pillow_A", 0.6, 0.5, 0.2],
		["props/skateboard", 0.3, 0.8, 0.14], ["kaykit_furniture/lamp_standing", 0.5, 0.5, 1.6], ["kaykit_furniture/chair_C", 0.5, 0.5, 0.85],
		["kaykit_furniture/cactus_medium_A", 0.5, 0.5, 0.6]],
	[["house/Trashcan_Large", 0.6, 0.6, 0.8], ["props/bucket", 0.4, 0.4, 0.45], ["props/hand-wash-bottle", 0.25, 0.25, 0.45],
		["props/container-bottle", 0.3, 0.3, 0.5], ["qsurvival/WaterBottle_2", 0.3, 0.3, 0.6], ["furniture/trashcan", 0.45, 0.45, 0.75],
		["kaykit_proto/Box_C", 0.6, 0.5, 0.5], ["props/coat-rack", 0.5, 0.5, 1.8], ["house/Houseplant_3", 0.35, 0.35, 0.8]],
	[["house/Houseplant_1", 0.6, 0.6, 1.3], ["house/Houseplant_6", 0.8, 0.8, 0.9], ["house/Light_Floor2", 0.45, 0.45, 1.6], ["house/Light_Stand1", 0.6, 0.6, 1.8],
		["kaykit_furniture/lamp_standing", 0.5, 0.5, 1.7], ["furniture/speaker", 0.35, 0.35, 1.1], ["props/grandfathers-clock", 0.6, 0.4, 2.1],
		["furniture/pottedPlant", 0.5, 0.5, 1.0], ["furniture/lampRoundFloor", 0.45, 0.45, 1.6], ["house/Houseplant_7", 0.8, 0.8, 1.0]],
	[["props/globe", 0.6, 0.6, 1.1], ["props/grandfathers-clock", 0.6, 0.4, 2.1], ["house/Light_Stand2", 0.6, 0.6, 1.8], ["kaykit_furniture/lamp_standing", 0.5, 0.5, 1.7],
		["house/Houseplant_8", 0.5, 0.5, 1.4], ["furniture/books", 0.5, 0.35, 0.3], ["kaykit_furniture/book_set", 0.5, 0.3, 0.3], ["house/Bookshelf", 1.2, 0.4, 2.2],
		["furniture/bookcaseClosedWide", 1.6, 0.45, 2.0], ["kaykit_dungeon/chair", 0.55, 0.55, 1.0]],
	[["props/mannequin", 0.55, 0.45, 1.7], ["props/rocking-chair", 0.7, 0.9, 1.1], ["props/mirror", 0.7, 0.2, 1.4], ["kaykit_dungeon/trunk_small_A", 0.7, 0.55, 0.5],
		["furniture/cardboardBoxOpen", 0.6, 0.5, 0.45], ["kaykit_dungeon/barrel_small", 0.55, 0.55, 0.6], ["kaykit_halloween/lantern_standing", 0.4, 0.4, 0.9],
		["props/coat-rack", 0.5, 0.5, 1.8], ["props/closed-umbrella", 0.25, 0.25, 0.9], ["kaykit_dungeon/candle_triple", 0.35, 0.35, 0.5], ["sheet:house/Couch_Medium2", 1.8, 0.8, 0.9],
		["sheet:house/Drawer_1", 1.2, 0.5, 0.9], ["kaykit_dungeon/box_stacked", 1.0, 0.8, 1.0]],
]
## Each room's signature pieces (dressing, placed first): [model, width, depth, height, [set beside it]].
## Each room's furniture groups (dressing, placed first, against a wall, the way a room is laid out):
## [width along the wall, depth out from it, [[model, w, d, h, along, out (centre), turn, y], ...]]. "rug:" lies flat.
const GROUPS := [
	[   # garage: the car parked nose-in; a workbench with its tool chest and shelving; the tyre corner
		[2.4, 4.6, [["kaykit_city/car_sedan", 1.9, 4.2, 1.5, 0.0, 2.25, 0.0, 0.0]]],
		[4.2, 1.0, [["survival/workbench", 2.0, 0.9, 1.0, 0.0, 0.5, 0.0, 0.0], ["house/Kitchen_3Drawers", 0.7, 0.6, 1.1, -1.5, 0.35, 0.0, 0.0],
			["props/shelf-tall", 1.0, 0.45, 2.0, 1.6, 0.25, 0.0, 0.0], ["props/toolbox", 0.5, 0.25, 0.25, 0.4, 0.5, 15.0, 1.0]]],
		[2.0, 1.0, [["props/tires", 0.9, 0.9, 0.55, -0.5, 0.5, 0.0, 0.0], ["props/tires", 0.9, 0.9, 0.55, -0.5, 0.5, 40.0, 0.55],
			["props/tires", 0.9, 0.9, 0.55, 0.5, 0.5, 20.0, 0.0], ["props/traffic-cone", 0.4, 0.4, 0.6, 0.95, 0.3, 0.0, 0.0]]],
	],
	[   # kitchen: a counter run with the sink, the stove and the fridge; the dining table
		[5.2, 0.9, [["kaykit_kitchen/kitchencounter_straight_A", 1.0, 0.85, 0.95, -2.05, 0.45, 0.0, 0.0],
			["kaykit_kitchen/kitchencounter_sink", 1.0, 0.85, 0.95, -1.05, 0.45, 0.0, 0.0], ["kaykit_kitchen/oven", 1.0, 0.85, 0.95, -0.05, 0.45, 0.0, 0.0],
			["kaykit_kitchen/kitchencounter_straight_B", 1.0, 0.85, 0.95, 0.95, 0.45, 0.0, 0.0], ["kaykit_kitchen/fridge_A", 1.0, 0.8, 2.0, 2.0, 0.42, 0.0, 0.0]]],
		[2.6, 2.4, [["kaykit_kitchen/table_round_A", 1.4, 1.4, 0.85, 0.0, 1.3, 0.0, 0.0], ["kaykit_kitchen/chair_A", 0.5, 0.5, 0.95, -1.0, 1.3, 90.0, 0.0],
			["kaykit_kitchen/chair_B", 0.5, 0.5, 0.95, 1.0, 1.3, -90.0, 0.0], ["rug:kaykit_furniture/rug_rectangle_A", 2.6, 2.4, 0.02, 0.0, 1.2, 0.0, 0.0]]],
	],
	[   # kids' room: the bed with its nightstand on a rug; the toy corner
		[2.6, 2.4, [["kaykit_furniture/bed_single_B", 1.2, 2.2, 0.8, 0.0, 1.1, 0.0, 0.0], ["kaykit_furniture/cabinet_small", 0.6, 0.5, 0.6, 1.0, 0.3, 0.0, 0.0],
			["rug:kaykit_furniture/rug_oval_A", 2.6, 1.6, 0.02, 0.0, 1.6, 90.0, 0.0]]],
		[2.4, 1.0, [["survival/chest", 0.9, 0.6, 0.6, 0.0, 0.35, 0.0, 0.0], ["furniture/bear", 0.45, 0.35, 0.55, -0.9, 0.4, 20.0, 0.0],
			["props/rubber-duck", 0.4, 0.4, 0.4, 0.9, 0.5, -30.0, 0.0], ["lunch/windup-robot", 0.35, 0.3, 0.55, 0.0, 0.85, 10.0, 0.0]]],
	],
	[   # laundry: washers and dryers in a row with a hamper; the folding table
		[3.8, 0.8, [["furniture/washer", 0.8, 0.75, 0.9, -1.35, 0.4, 0.0, 0.0], ["furniture/dryer", 0.8, 0.75, 0.9, -0.45, 0.4, 0.0, 0.0],
			["furniture/washer", 0.8, 0.75, 0.9, 0.45, 0.4, 0.0, 0.0], ["house/Trashcan_Large", 0.6, 0.6, 0.8, 1.4, 0.35, 0.0, 0.0]]],
		[2.0, 0.9, [["kaykit_kitchen/kitchentable_A", 1.6, 0.8, 0.9, 0.0, 0.45, 0.0, 0.0], ["props/container-bottle", 0.25, 0.25, 0.4, -0.4, 0.4, 0.0, 0.9],
			["props/hand-wash-bottle", 0.2, 0.2, 0.35, 0.4, 0.4, 0.0, 0.9]]],
	],
	[   # living room: sofa, coffee table and lamp on a rug facing the TV; the fireplace with an armchair
		[3.4, 3.0, [["rug:house/Carpet_1", 3.2, 2.8, 0.02, 0.0, 1.5, 0.0, 0.0], ["kaykit_furniture/couch_pillows", 2.4, 1.0, 1.0, 0.0, 0.5, 0.0, 0.0],
			["furniture/tableCoffee", 1.2, 0.7, 0.45, 0.0, 1.6, 0.0, 0.0], ["house/Light_Floor2", 0.45, 0.45, 1.6, 1.5, 0.3, 0.0, 0.0],
			["furniture/cabinetTelevision", 1.6, 0.5, 0.55, 0.0, 2.75, 180.0, 0.0], ["furniture/televisionModern", 1.3, 0.2, 0.8, 0.0, 2.8, 180.0, 0.55]]],
		[3.0, 1.6, [["house/Fireplace", 2.0, 0.6, 1.3, 0.0, 0.3, 0.0, 0.0], ["kaykit_furniture/armchair", 0.95, 0.9, 0.9, 1.0, 1.25, -30.0, 0.0],
			["house/Houseplant_1", 0.5, 0.5, 1.2, -1.3, 0.35, 0.0, 0.0]]],
	],
	[   # library: a run of bookcases; the reading corner
		[4.2, 0.5, [["furniture/bookcaseClosedWide", 1.4, 0.45, 2.2, -1.4, 0.25, 0.0, 0.0], ["house/Bookshelf", 1.3, 0.42, 2.2, 0.0, 0.25, 0.0, 0.0],
			["furniture/bookcaseClosed", 1.4, 0.45, 2.2, 1.4, 0.25, 0.0, 0.0]]],
		[2.6, 1.8, [["furniture/loungeChair", 0.9, 0.85, 0.9, -0.4, 0.8, 20.0, 0.0], ["house/Light_Stand2", 0.5, 0.5, 1.8, -1.1, 0.35, 0.0, 0.0],
			["props/globe", 0.6, 0.6, 1.1, 0.9, 0.6, 0.0, 0.0], ["rug:house/Carpet_Round", 2.0, 1.8, 0.02, 0.0, 0.9, 0.0, 0.0]]],
	],
	[   # attic: old furniture under dust sheets round a dress form; a pile of boxes and trunks
		[3.2, 1.2, [["sheet:kaykit_furniture/couch", 2.0, 0.85, 0.95, -0.5, 0.45, 0.0, 0.0], ["props/mannequin", 0.55, 0.45, 1.7, 1.2, 0.5, -20.0, 0.0],
			["props/mirror", 0.6, 0.15, 1.3, 1.3, 0.12, 0.0, 0.0]]],
		[2.6, 1.0, [["kaykit_dungeon/box_stacked", 1.0, 0.9, 1.1, -0.7, 0.5, 0.0, 0.0], ["kaykit_dungeon/trunk_large_B", 1.0, 0.7, 0.7, 0.6, 0.4, 0.0, 0.0],
			["furniture/cardboardBoxOpen", 0.5, 0.45, 0.4, 0.6, 0.4, 15.0, 0.7]]],
	],
]
const RUGS := [[], ["kaykit_furniture/rug_rectangle_A"], ["kaykit_furniture/rug_oval_A", "kaykit_furniture/rug_rectangle_stripes_A", "furniture/rugRound"],
	["furniture/rugSquare"], ["house/Carpet_1", "kaykit_furniture/rug_rectangle_stripes_B", "furniture/rugRounded"],
	["house/Carpet_2", "house/Carpet_Round", "kaykit_furniture/rug_rectangle_B"], ["kaykit_furniture/rug_oval_B"]]


# ------------------------------------------------------------------ set-up

const _EXTRA := ["kaykit_city/car_sedan", "kaykit_city/car_stationwagon", "kaykit_city/car_hatchback",
	"kaykit_furniture/bed_single_A", "kaykit_furniture/bed_single_B", "furniture/bedSingle", "house/Light_Chandelier", "props/towel",
	"house/Bathroom_Towel", "bricks/round-lq-brick-2x2", "kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B",
	"props/wall-corkboard", "props/wrench", "props/screwdriver", "props/hand-saw", "survival/tool-hammer", "survival/tool-axe",
	"qsurvival/Shovel", "survival/tool-pickaxe", "qsurvival/Can_Red", "qsurvival/Can_Closed", "qsurvival/Can_Open", "props/mirror",
	"house/Curtains_Single", "kaykit_dungeon/floor_wood_small", "kaykit_dungeon/pillar", "props/metal-ladder", "props/ladder",
	"factory/door-wide-closed", "kaykit_furniture/shelf_A_small", "kaykit_proto/Pallet_Small", "nature/rock_largeA", "house/Door_1",
	"house/Door_4", "house/Door_6", "furniture/doorwayFront", "kaykit_kitchen/extractorhood"]


## Every model the rooms use, as "kit/name".
static func all_models() -> Array:
	var out := {}
	var stack: Array = [POOL, MID_POOL, PLAT_POOL, HANG_RACK, ON_TOP, WALL_UNIT, TAG.values(), LAMP, SHELF, LIGHT, WALL_DECO, FLOOR_DECO, RUGS, SHELF_FILL, _EXTRA, Cat.DRESS.keys(), _ROOM_EXTRA]
	for th_cat in Cat.CAT:
		for it in th_cat:
			stack.append(it.v)
	for g in GROUPS:
		for gr in g:
			for it in gr[2]:
				stack.append(str(it[0]).trim_prefix("rug:"))
	while not stack.is_empty():
		var a = stack.pop_back()
		if a is Array:
			stack.append_array(a)
		elif a is String and str(a).contains("/"):
			out[str(a).trim_prefix("sheet:")] = true
	return out.keys()


## Start loading them on worker threads (game.gd build_static, before the seed arrives): the build then
## finds them loaded instead of reading ~200 files while it lays the floors out.
static func warm() -> void:
	for name in all_models():
		var p := Models.path_of(name)
		if ResourceLoader.exists(p) and not ResourceLoader.has_cached(p):
			ResourceLoader.load_threaded_request(p)

func _init(parent: Node3D, floor_k: int, theme: int, base_y: float, floor_recs: Array, up: Array, down: Array, tower_seed: int) -> void:
	par = parent
	k = floor_k
	th = theme
	B = base_y
	recs = floor_recs
	holes_up = up
	holes_dn = down
	rng.seed = hash([tower_seed, k, theme, "fil-decor"])
	var inp := Procgen.reach_input(recs, [])
	for s in inp.s:
		if (s.r as Rect2).size.x < HX * 1.9:   # (not the floor itself)
			foot.append(s.r)
		if float(s.get("y0", 1.0)) < 0.05:
			_below.append([s.r, float(s.y)])
	for c in inp.c:
		foot.append(c.r)
	for r in recs:
		if str(r.f) == "prop" and float(r.y) < 2.0:
			var s := Vector2(float(r.w), float(r.d))
			foot.append(Rect2(Vector2(float(r.x), float(r.z)) - Vector2(maxf(s.x, s.y), maxf(s.x, s.y)) * 0.5, Vector2(maxf(s.x, s.y), maxf(s.x, s.y))))
			if str(r.m).begins_with("rug:"):
				_has_rugs = true
	for h in holes_up + holes_dn:
		foot.append(Procgen.hole_rect(h))


## One record's look (game.gd _commit calls this for every record on a generated floor).
func piece(r: Dictionary) -> void:
	var v := str(r.get("v", ""))
	if r.has("parts"):
		_parts(r)   # (rooms.gd furniture: the models it was laid out with, at their real size)
		return
	match str(r.f):
		"prop":
			_prop(r)
		"blk", "mdl":
			_box(r, v)
		"plat":
			_plat(r, v)
		"hang":
			_hang(r, v)
		"tower":
			_tower(r)
		"wshelf":
			_wshelf(r)
		"solid":
			_solid(r, v)
		"deco":
			_deco(r, v)
		"cyl":
			if v == "pot":
				var c: Vector3 = r.c
				put(_pick(["kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B"]), Vector3(c.x, c.y - 0.15, c.z), Vector3(0.45, 0.3, 0.45), rng.randf_range(0, 360), false)
				_cable(Vector3(c.x, c.y + 0.12, c.z), 0.2, CHAIN[th], 0.015)
		"ladder":
			_ladder(r)
		"holds":
			_holds(r)


## rooms.gd furniture: each part is a model at its real size (scaled the same on every axis, to fit its
## footprint; a little taller is fine: a tap over a sink), tinted when the piece says so (a red tool chest).
func _parts(r: Dictionary) -> void:
	for p in r.parts:
		if p.has("toy"):
			_brick = int(p.toy)
		var flat := str(p.get("fit", "")) == "stretch"   # (a plank or a rack fitted to its slab)
		var n := put(str(p.m), Vector3(float(p.x), float(p.y), float(p.z)), Vector3(float(p.w), float(p.h) * (1.0 if flat else 1.3), float(p.d)), float(p.yaw), flat)
		if n != null and p.has("tint"):
			_tint(n, p.tint)
		if n != null and SHELVES.has(str(p.m)):
			var yw := float(p.yaw)
			var fw := Vector3(sin(deg_to_rad(yw)), 0, cos(deg_to_rad(yw)))
			_books(str(p.m), Vector3(float(p.x), float(p.y), float(p.z)) + fw * float(p.d) * 0.1, float(p.w), float(p.h), float(p.d), yw)


## Dressing from rooms.gd (no collider): a model standing at its spot, a rug, the pegboard over a workbench, a
## light hung out of reach.
func _prop(r: Dictionary) -> void:
	var m := str(r.m)
	var p := Vector3(float(r.x), float(r.y), float(r.z))
	var yaw := float(r.yaw)
	if m.begins_with("rug:"):
		put(m.substr(4), p + Vector3(0, 0.012, 0), Vector3(float(r.w), 0.02, float(r.d)), yaw)
		return
	if m == "cord" or m == "chain":
		_cable(p, float(r.h), CHAIN[th] if m == "chain" else Color(0.15, 0.15, 0.16), 0.025 if m == "cord" else 0.045)
		return
	if m == "pegboard":
		var f := Vector2(sin(deg_to_rad(yaw)), cos(deg_to_rad(yaw)))
		_pegboard(p + Vector3(0, float(r.h) * 0.5, 0), float(r.w), float(r.h), f)
		return
	if m.begins_with("hang:"):
		var look := m.substr(5)
		var lamp: String = _pick(LAMP[th]) if look != "lantern" else "kaykit_halloween/lantern_hanging"
		put(lamp, p, Vector3(float(r.w), float(r.h), float(r.d)), yaw)
		_cable(p + Vector3(0, float(r.h), 0), CLEAR - p.y - float(r.h), CHAIN[th], 0.02)
		return
	var n := put(m, p, Vector3(float(r.w), float(r.h) * 1.2, float(r.d)), yaw, false)
	if n != null and r.has("tint"):
		_tint(n, r.tint)


static var _tints := {}


## Every surface of a placed model multiplied by colour c (one shared material per source material and colour).
func _tint(n: Node, c: Color) -> void:
	for node in n.find_children("*", "MeshInstance3D", true, false):
		var mi := node as MeshInstance3D
		if mi.mesh == null:
			continue
		for i in mi.mesh.get_surface_count():
			var cur := mi.get_surface_override_material(i)
			var base: Material = cur if cur != null else mi.mesh.surface_get_material(i)
			if not base is BaseMaterial3D:
				continue
			var key := [base.get_instance_id(), c]
			if not _tints.has(key):
				var m := (base as BaseMaterial3D).duplicate() as BaseMaterial3D
				var a: Color = m.albedo_color
				var lum := a.r * 0.3 + a.g * 0.59 + a.b * 0.11
				m.albedo_color = Build.grade(Color(c.r, c.g, c.b) * clampf(lum * 1.6, 0.35, 1.25)) if m.albedo_texture == null else Build.grade(c.lightened(0.35))
				_tints[key] = m
			mi.set_surface_override_material(i, _tints[key])


## A perch fixed to the wall it stands against (procgen.gd "wall"): a deep shelf of the room's planks on brackets
## (the library's: a gallery walkway with its railing posts).
func _wall_deck(r: Dictionary) -> void:
	var cx := float(r.x)
	var cz := float(r.z)
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	var wn: Vector2 = r.get("wn", _near_wall(cx, cz, w, d, 0.3))
	if wn == Vector2.ZERO:
		wn = Vector2(0, 1)
	var along_x := absf(wn.y) > 0.5
	var len := w if along_x else d
	var dep := d if along_x else w
	var deck: String = ["kaykit_dungeon/floor_wood_large", "kaykit_dungeon/floor_wood_large", "kaykit_dungeon/floor_wood_large", "kaykit_dungeon/floor_wood_large",
		"kaykit_dungeon/floor_wood_large_dark", "kaykit_dungeon/floor_wood_large_dark", "kaykit_dungeon/floor_wood_large"][th]
	put(deck, Vector3(cx, top - 0.15, cz), Vector3(len, 0.15, dep), yaw_to(wn))
	# a beam along the front edge and brackets under it, to the wall
	var front := Vector3(cx, 0, cz) + Vector3(wn.x, 0, wn.y) * (dep * 0.5 - 0.06)
	put("kaykit_dungeon/floor_wood_large_dark" if th != 0 else "kaykit_dungeon/floor_wood_large", Vector3(front.x, top - 0.33, front.z), Vector3(len, 0.18, 0.12), yaw_to(wn))
	_brackets(cx, cz, w, d, top - 0.15, wn)
	if th == 5:
		var t := Vector3(-wn.y, 0, wn.x)
		var np := maxi(2, int(len / 0.9) + 1)
		for i in np:
			var pp := front + t * (-len * 0.5 + 0.06 + (len - 0.12) * i / (np - 1))
			_cable(Vector3(pp.x, top, pp.z), 0.9, Color(0.3, 0.2, 0.12), 0.03)
		put("kaykit_dungeon/floor_wood_large_dark", Vector3(front.x, top + 0.86, front.z), Vector3(len, 0.06, 0.08), yaw_to(wn))


## Things hung from the ceiling out of reach (procgen.gd teases): the garage's storage rack with boxes and tyres
## on it, the kitchen's pot rack, the laundry's drying rack, a swing in the kids' room.
func _tease_look(r: Dictionary, v: String) -> void:
	var cx := float(r.x)
	var cz := float(r.z)
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	_hang_deck(cx, cz, w, d, top, 0.2)
	var long_x := w >= d
	var L := maxf(w, d)
	var ax := Vector3(1, 0, 0) if long_x else Vector3(0, 0, 1)
	match v:
		"rack":
			var things := ["kaykit_proto/Box_A", "props/tires", "survival/box", "kaykit_proto/Box_C", "qsurvival/Can_Red"]
			var nt := maxi(2, int(L / 0.7))
			for i in nt:
				if rng.randf() < 0.25:
					continue
				var q := Vector3(cx, top, cz) + ax * (-L * 0.5 + (i + 0.5) * L / nt)
				put(_pick(things), q, Vector3(0.55, 0.45, 0.55), rng.randf_range(-20, 20), false)
		"potrack":
			var np := maxi(2, int(L / 0.4))
			for i in np:
				var q := Vector3(cx, top - 0.65, cz) + ax * (-L * 0.5 + (i + 0.5) * L / np)
				put(_pick(["kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B", "kaykit_kitchen/pan_B"]), q, Vector3(0.34, 0.3, 0.34), rng.randf_range(0, 360), false)
				_cable(q + Vector3(0, 0.3, 0), 0.15, CHAIN[th], 0.012)
		"dryrack":
			var nt2 := maxi(2, int(L / 0.5))
			for i in nt2:
				var q := Vector3(cx, top - 0.95, cz) + ax * (-L * 0.5 + (i + 0.5) * L / nt2)
				put(_pick(["props/towel", "house/Bathroom_Towel"]), q, Vector3(0.42, 0.75, 0.06), 0.0 if long_x else 90.0)


# ------------------------------------------------------------------ placing models

## Place model `name` with its bounding box fitted to `fit` (local: x across its front, y up, z depth), bottom
## centre on p (local to the floor), facing yaw (0 = +z).
func put(name: String, p: Vector3, fit: Vector3, yaw: float, stretch := true) -> Node3D:
	var real := name
	var sheet := name.begins_with("sheet:")
	if sheet:
		real = name.substr(6)
	var ms := Models.size_of(real)
	for i in 3:
		if ms[i] < 0.002:   # (a flat model, e.g. the roll-up door: no target on that axis, else it scales to infinity)
			fit[i] = 0.0
	var n := Models.place(par, real, Vector3(p.x, B + p.y, p.z), fit, yaw, stretch)
	if n == null:
		return null
	used[name] = int(used.get(name, 0)) + 1
	if STAIN[th] != null and real.begins_with("furniture/"):
		_stain(n, STAIN[th])
	var over: Color = Color(0.9, 0.88, 0.82) if sheet else Color.TRANSPARENT
	if real.begins_with("bricks/"):   # giant toy bricks: a bright toy colour each
		over = TOY[_brick % TOY.size()]
		_brick += 1
	if over.a > 0.0:   # (a dust sheet: one plain off-white cloth colour over the whole model)
		var m := Build.mat(over)
		for mi in n.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).material_override = m
	return n


var _brick := 0


static var _stained := {}


## Kenney furniture's "wood" surfaces in a darker stain (one shared material per source material and colour).
func _stain(n: Node, c: Color) -> void:
	for node in n.find_children("*", "MeshInstance3D", true, false):
		var mi := node as MeshInstance3D
		if mi.mesh == null:
			continue
		for i in mi.mesh.get_surface_count():
			var src := mi.mesh.surface_get_material(i)
			if src == null or not src.resource_name.begins_with("wood"):
				continue
			var cur := mi.get_surface_override_material(i)
			var base: Material = cur if cur != null else src
			var key := [base.get_instance_id(), c]
			if not _stained.has(key):
				var m := (base as BaseMaterial3D).duplicate() as BaseMaterial3D if base is BaseMaterial3D else null
				if m == null:
					continue
				m.albedo_color = Build.grade(c)
				_stained[key] = m
			mi.set_surface_override_material(i, _stained[key])


## The yaw that turns a model's front (+z) to face direction d (x, z).
static func yaw_to(d: Vector2) -> float:
	return rad_to_deg(atan2(d.x, d.y))


## How badly `name` has to be stretched to fill (W, H, D) as n side by side x m stacked: [distortion, n, m].
func _shape(name: String, W: float, H: float, D: float) -> Array:
	var s: Vector3 = Models.size_of(name.trim_prefix("sheet:"))
	if s.x < 0.001 or s.y < 0.001 or s.z < 0.001:
		return [INF, 1, 1]
	var best := [INF, 1, 1, 1]
	for n in ([1, 2, 3, 4] if ROW.has(name) else [1]):
		for m in ([1, 2, 3] if STACK.has(name) else [1]):
			for p in ([1, 2] if PAIR.has(name) else [1]):
				var sx: float = W / float(n) / s.x
				var sy: float = H / float(m) / s.y
				var sz: float = D / float(p) / s.z
				var dist: float = maxf(sx, maxf(sy, sz)) / minf(sx, minf(sy, sz)) + 0.04 * (n * m * p - 1)
				if dist < float(best[0]):
					best = [dist, n, m, p]
	return best


## The model for a box from `pool`: the shapes that fit best (a little worse is fine for variety), models already
## used MAX_USE times only when nothing else fits. -> [name, n, m, yaw-turn (0 or 90)] or [] (nothing at all).
func _choose(pool: Array, W: float, H: float, D: float, turn_ok: bool) -> Array:
	var opts: Array = []
	var best := INF
	for name in pool:
		for t in ([0, 90] if turn_ok else [0]):
			var sh := _shape(name, W if t == 0 else D, H, D if t == 0 else W)
			if float(sh[0]) == INF:
				continue
			opts.append([name, sh[1], sh[2], t, float(sh[0]), sh[3]])
			best = minf(best, float(sh[0]))
	if opts.is_empty():
		return []
	# (models used MAX_USE times already only when no fresh one fits within 2.8)
	var fresh := INF
	for o in opts:
		if int(placed.get(o[0], 0)) < MAX_USE:
			fresh = minf(fresh, float(o[4]))
	if fresh <= 2.8:
		best = fresh
	var lim := maxf(best + 0.35, minf(best * 1.25, 1.9))
	var tot := 0.0
	var ws: Array = []
	for o in opts:
		var w := 0.0
		var u := int(placed.get(o[0], 0))
		if float(o[4]) <= lim and (u < MAX_USE or fresh > 2.8):
			w = (1.0 if u == 0 else (0.5 if u < MAX_USE else 0.02)) / pow(float(o[4]), 3.0) * float(HERO.get(o[0], 1.0))
			if o[3] != 0:
				w *= 0.6   # (sideways to the wall only when that fits clearly better)
		ws.append(w)
		tot += w
	var x := rng.randf() * tot
	for i in opts.size():
		x -= float(ws[i])
		if x <= 0.0 and float(ws[i]) > 0.0:
			return opts[i]
	return opts[0]


func _pick(pool: Array) -> String:
	var best := ""
	var bu := 999
	for name in pool:
		var u := int(placed.get(name, 0)) * 10 + rng.randi() % 7
		if u < bu:
			bu = u
			best = name
	placed[best] = int(placed.get(best, 0)) + 1
	return best


## Fill the box (centre cx, cz; w along x, d along z; y0 up to top) with a model from pool, front facing `face`.
func fill(pool: Array, cx: float, cz: float, w: float, d: float, y0: float, top: float, face: Vector2, turn_ok := true) -> String:
	var along_x := absf(face.y) >= absf(face.x)   # front faces +-z: the model's width runs along x
	var W := w if along_x else d
	var D := d if along_x else w
	var H := top - y0
	var c := _choose(pool, W, H, D, turn_ok)
	if c.is_empty():
		return ""
	var name: String = c[0]
	var n: int = c[1]
	var m: int = c[2]
	var yaw := yaw_to(face) + float(c[3])
	var pr: int = c[5]
	var mw := W if c[3] == 0 else D
	var md := D if c[3] == 0 else W
	placed[name] = int(placed.get(name, 0)) + 1
	var ax := Vector3(cos(deg_to_rad(yaw)), 0, -sin(deg_to_rad(yaw)))   # the model's local +x in the room
	var fw := Vector3(sin(deg_to_rad(yaw)), 0, cos(deg_to_rad(yaw)))    # its front
	for q in pr:
		# (a pair: back to back, half the depth each, one facing each way: a double-sided bookcase, an island)
		var back := fw * (md * 0.25) * (1.0 if q == 0 else -1.0) if pr == 2 else Vector3.ZERO
		for i in n:
			var off := ax * ((i + 0.5) * mw / n - mw * 0.5) + back
			for j in m:
				put(name, Vector3(cx, y0 + H * j / m, cz) + off, Vector3(mw / n, H / m, md / pr), yaw + 180.0 * q)
				if SHELVES.has(name):
					_books(name, Vector3(cx, y0 + H * j / m, cz) + off + fw * (md / pr) * (0.1 if q == 0 else -0.1), mw / n, H / m, md / pr, yaw + 180.0 * q)
	return name


## Open shelving and where its shelves are (fractions of its height): they get filled with books / boxes / jars.
const SHELVES := {"furniture/bookcaseOpen": [0.04, 0.29, 0.53, 0.77], "furniture/bookcaseOpenLow": [0.06, 0.53],
	"furniture/bookcaseClosed": [0.05, 0.29, 0.53, 0.77], "furniture/bookcaseClosedWide": [0.06, 0.53], "house/Bookshelf": [0.03, 0.22, 0.41, 0.6, 0.79],
	"props/shelf-tall": [0.04, 0.29, 0.53, 0.77], "kaykit_dungeon/shelves": [0.08, 0.55]}
const SHELF_FILL := [["kaykit_proto/Box_A", "survival/box", "qsurvival/Can_Red"], ["kaykit_kitchen/jar_A_large", "kaykit_kitchen/jar_C_large", "kaykit_kitchen/bowl"],
	["kaykit_furniture/book_set", "furniture/bear", "kaykit_furniture/cactus_small_A"], ["furniture/cardboardBoxClosed", "qsurvival/WaterBottle_2", "props/container-bottle"],
	["kaykit_furniture/book_set", "furniture/books"], ["kaykit_furniture/book_set", "furniture/books", "kaykit_furniture/book_set"],
	["kaykit_dungeon/box_small", "kaykit_dungeon/candle_triple", "furniture/cardboardBoxOpen"]]


## Fill an open shelf unit (placed at p, w x h x d, facing yaw) with the room's things: rows of books in the
## library, jars in the kitchen, boxes in the garage. (Shelves below the top only: the top is a perch.)
func _books(name: String, p: Vector3, w: float, h: float, d: float, yaw: float) -> void:
	var lv: Array = SHELVES[name]
	var ax := Vector3(cos(deg_to_rad(yaw)), 0, -sin(deg_to_rad(yaw)))
	var fill: Array = SHELF_FILL[th]
	for f in lv:
		var gap := h * 0.2
		var y := p.y + h * float(f)
		if y + gap > p.y + h - 0.1:
			continue
		var nb := maxi(1, int(w / 0.55))
		for i in nb:
			if rng.randf() < 0.15:
				continue
			var item: String = fill[rng.randi() % fill.size()]
			var big := item.contains("book")
			var q := Vector3(p.x, y, p.z) + ax * ((i + 0.5) * w / nb - w * 0.5)
			put(item, q, Vector3(w / nb * (0.85 if big else 0.5), gap * (0.8 if big else 0.6), d * 0.55), yaw + (0.0 if big else rng.randf_range(-20, 20)), big)


## Which way a thing at (cx, cz) of size (w, d) faces: away from the nearest wall (when it's near one), else a
## random side.
func _face(cx: float, cz: float, w: float, d: float) -> Vector2:
	var ds := [cz + HZ - d * 0.5, HZ - cz - d * 0.5, cx + HX - w * 0.5, HX - cx - w * 0.5]
	var dirs := [Vector2(0, 1), Vector2(0, -1), Vector2(1, 0), Vector2(-1, 0)]
	var i := 0
	for j in 4:
		if float(ds[j]) < float(ds[i]):
			i = j
	if float(ds[i]) < 1.6:
		return dirs[i]
	return dirs[rng.randi() % 4]


func _near_wall(cx: float, cz: float, w: float, d: float, gap := 0.2) -> Vector2:
	if cz - d * 0.5 < -HZ + gap:
		return Vector2(0, 1)
	if cz + d * 0.5 > HZ - gap:
		return Vector2(0, -1)
	if cx - w * 0.5 < -HX + gap:
		return Vector2(1, 0)
	if cx + w * 0.5 > HX - gap:
		return Vector2(-1, 0)
	return Vector2.ZERO


# ------------------------------------------------------------------ perches

func _box(r: Dictionary, v: String) -> void:
	var cx := float(r.x)
	var cz := float(r.z)
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	var y0 := float(r.y0)
	if v == "carcab":
		return
	if v == "car":
		# the car (body and cabin are two boxes; the model covers both, down to the floor)
		var face := Vector2(1, 0) if w >= d else Vector2(0, 1)
		var car := _pick(["kaykit_city/car_sedan", "kaykit_city/car_stationwagon", "kaykit_city/car_hatchback"])
		put(car, Vector3(cx, 0.0, cz), Vector3(d if w >= d else w, 1.75, w if w >= d else d), yaw_to(face) + 0.0)
		return
	if v == "hood":
		var fh := _near_wall(cx, cz, w, d, 0.3)
		put(_pick(TAG.hood), Vector3(cx, y0, cz), Vector3(w if absf(fh.y) > 0 else d, top - y0, d if absf(fh.y) > 0 else w), yaw_to(fh if fh != Vector2.ZERO else Vector2(0, 1)))
		_cable(Vector3(cx, top, cz) - Vector3(fh.x, 0, fh.y) * 0.1, CLEAR - top, Color(0.7, 0.7, 0.72), 0.12)
		return
	if v == "beam":
		var n := Vector3(1, 0, 0) if w >= d else Vector3(0, 0, 1)
		put("kaykit_dungeon/floor_wood_large_dark" if th == 5 else "kaykit_dungeon/floor_wood_large", Vector3(cx, y0, cz), Vector3(d if w >= d else w, top - y0, w if w >= d else d), 90.0 if w >= d else 0.0)
		return
	if y0 > 0.05:
		# off the floor: on another box (the small things), against a wall (a wall unit), or hung
		var on := false
		var rr := Rect2(cx - w * 0.5, cz - d * 0.5, w, d)
		for b in _below:
			if (b[0] as Rect2).intersects(rr.grow(-0.05)) and absf(float(b[1]) - y0) < 0.08:
				on = true
		var wall := _near_wall(cx, cz, w, d)
		if on:
			fill(TAG.get(v, ON_TOP[th]), cx, cz, w, d, y0, top, _face(cx, cz, w, d))
		elif wall != Vector2.ZERO:
			var pool: Array = WALL_UNIT[th]
			if v == "gallery":
				pool = ["kaykit_dungeon/floor_wood_large_dark"]
			elif top - y0 < 0.45:
				pool = [SHELF[th]]
			var nm := fill(pool, cx, cz, w, d, y0, top, wall, false)
			if v == "gallery":
				_gallery_cases(cx, cz, w, d, y0, wall)
			elif top - y0 < 0.45:
				_brackets(cx, cz, w, d, y0, wall)
			elif nm == "":
				pass
		else:
			_hang_deck(cx, cz, w, d, top, top - y0)
		return
	# against a wall: the room's wall furniture; out in the room: what stands free there (an island, a table, a trunk)
	var wall_d: float = minf(minf(cz - d * 0.5 + HZ, HZ - cz - d * 0.5), minf(cx - w * 0.5 + HX, HX - cx - w * 0.5))
	var pool2: Array = TAG.get(v, POOL[th] if wall_d < 1.2 else MID_POOL[th])
	var f := _face(cx, cz, w, d)
	var got := fill(pool2, cx, cz, w, d, 0.0, top, f)
	if got == "" and pool2 != POOL[th]:
		fill(POOL[th], cx, cz, w, d, 0.0, top, f)


## The free-standing pool when far from the walls (decor for hand pieces' untagged boxes too).
func _pool_at(cx: float, cz: float, w: float, d: float) -> Array:
	var wall_d: float = minf(minf(cz - d * 0.5 + HZ, HZ - cz - d * 0.5), minf(cx - w * 0.5 + HX, HX - cx - w * 0.5))
	return POOL[th] if wall_d < 1.2 else MID_POOL[th]


## Under a library gallery: a run of bookcases up to its walkway, when nothing else stands in that strip of floor
## (else brackets).
func _gallery_cases(cx: float, cz: float, w: float, d: float, y0: float, wall: Vector2) -> void:
	var strip := Rect2(cx - w * 0.5, cz - d * 0.5, w, d)
	for f in foot:
		var fr := f as Rect2
		if fr.intersects(strip.grow(-0.05)) and not fr.is_equal_approx(strip):
			_brackets(cx, cz, w, d, y0, wall)
			return
	fill(["furniture/bookcaseClosed", "house/Bookshelf", "furniture/bookcaseClosedWide"], cx, cz, w, d, 0.0, y0 - 0.02, wall, false)


## Little brackets under a wall shelf or a gallery (looks only).
func _brackets(cx: float, cz: float, w: float, d: float, y0: float, wall: Vector2) -> void:
	var along := Vector3(1, 0, 0) if absf(wall.y) > 0 else Vector3(0, 0, 1)
	var len := w if absf(wall.y) > 0 else d
	var depth := d if absf(wall.y) > 0 else w
	var back := Vector3(cx, 0, cz) - Vector3(wall.x, 0, wall.y) * (depth * 0.5 - 0.05)
	var nb := maxi(2, int(len / 1.6) + 1)
	for i in nb:
		var u := -len * 0.5 + 0.15 + (len - 0.3) * i / (nb - 1)
		var p := back + along * u
		put("kaykit_furniture/shelf_A_small" if th != 0 else "kaykit_proto/Pallet_Small", Vector3(p.x, y0 - 0.32, p.z), Vector3(0.12, 0.3, minf(depth, 0.6)), yaw_to(wall))


func _plat(r: Dictionary, v: String) -> void:
	var cx := float(r.x)
	var cz := float(r.z)
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	var f := _face(cx, cz, w, d)
	if v == "bunk":
		# a bunk / loft bed: the frame up to the mattress, the bed on top
		fill(["furniture/bedBunk"], cx, cz, w, d, 0.0, top, f, true)
		return
	# one real piece of furniture from the floor up to the platform's top (a shelving rack, a pantry, a bookcase)
	fill(PLAT_POOL[th], cx, cz, w, d, 0.0, top, f)


func _hang(r: Dictionary, v: String) -> void:
	var cx := float(r.x)
	var cz := float(r.z)
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	if v == "wall":
		_wall_deck(r)
		return
	if v in ["rack", "potrack", "dryrack", "swing"]:
		_tease_look(r, v)
		return
	if v == "chandelier":
		put("house/Light_Chandelier", Vector3(cx, top - 1.0, cz), Vector3(w, 1.05, d), 0.0)
		_cable(Vector3(cx, top, cz), CLEAR - top, CHAIN[th], 0.05)
		return
	if v in ["pendant", "lamp"]:
		var lamp := _pick(LAMP[th])
		put(lamp, Vector3(cx, top - 0.7, cz), Vector3(w, 0.72, d), 0.0)
		_cable(Vector3(cx, top, cz), CLEAR - top, CHAIN[th], 0.04)
		return
	if maxf(w, d) <= 1.5 and v == "lamp_perch":   # (lamps you stand on: none since 2026-12-08, they read oddly)
		# small: a light fixture you can stand on
		put(_pick(LAMP[th]), Vector3(cx, top - 0.7, cz), Vector3(maxf(w, d), 0.72, minf(w, d)), 0.0 if w >= d else 90.0)
		_cable(Vector3(cx, top, cz), CLEAR - top, CHAIN[th], 0.04)
		return
	_hang_deck(cx, cz, w, d, top, 0.35 if HANG_RACK[th].contains("Chandelier") else 0.25)
	if th == 3 and rng.randf() < 0.7:
		# laundry: towels drying over the edge
		var nt := maxi(1, int(w / 0.7))
		for i in nt:
			put(_pick(["props/towel", "house/Bathroom_Towel"]), Vector3(cx - w * 0.5 + (i + 0.5) * w / nt, top - 0.95, cz + d * 0.5 - 0.05), Vector3(0.5, 0.7, 0.08), 0.0)
	elif th == 1 and rng.randf() < 0.6:
		# kitchen: pots and pans hung under the rack
		var lx := w >= d
		var L := maxf(w, d)
		var np := maxi(2, int(L / 0.45))
		for i in np:
			var u := -L * 0.5 + (i + 0.5) * L / np
			var q := Vector3(cx + (u if lx else 0.0), top - 0.6, cz + (0.0 if lx else u))
			put(_pick(["kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B", "kaykit_kitchen/pan_B"]), q, Vector3(0.32, 0.28, 0.32), rng.randf_range(0, 360), false)
			_cable(q + Vector3(0, 0.28, 0), 0.08, CHAIN[th], 0.01)


## A deck (theme's planks / pallet) at top on four chains or ropes from the ceiling.
func _hang_deck(cx: float, cz: float, w: float, d: float, top: float, thick: float) -> void:
	var rack: String = HANG_RACK[th]
	if rack.contains("Chandelier"):   # (the living room / library: a big chandelier, its crown the perch)
		put(rack, Vector3(cx, top - 1.0, cz), Vector3(maxf(w, d), 1.0, minf(w, d)), 0.0 if w >= d else 90.0)
		_cable(Vector3(cx, top, cz), CLEAR - top, CHAIN[th], 0.05)
		return
	put(rack, Vector3(cx, top - maxf(thick, 0.25), cz), Vector3(maxf(w, d), maxf(thick, 0.25), minf(w, d)), 0.0 if w >= d else 90.0)
	# two chains (a bar across each end) on the small ones, four on the big
	if maxf(w, d) < 2.4:
		var lx := w >= d
		for s in [-1.0, 1.0]:
			var e := Vector3(cx + (s * (w * 0.5 - 0.12) if lx else 0.0), top, cz + (0.0 if lx else s * (d * 0.5 - 0.12)))
			_cable(e, CLEAR - top, CHAIN[th])
		return
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			_cable(Vector3(cx + sx * (w * 0.5 - 0.1), top, cz + sz * (d * 0.5 - 0.1)), CLEAR - top, CHAIN[th])


## A chain / rope / cable from p (local) up h metres (a thin rod: what a chain or a rope is).
func _cable(p: Vector3, h: float, col: Color, r := 0.018) -> void:
	if h <= 0.05:
		return
	# (no ink outline: on a thin rod it reads as a pole)
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = h
	cm.radial_segments = 6
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = Build.mat(col)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	par.add_child(mi)
	mi.position = Vector3(p.x, B + p.y + h * 0.5, p.z)


func _tower(r: Dictionary) -> void:
	# giant toy bricks, one per collider block
	var s := float(r.s)
	var top := float(r.top)
	var y := 0.0
	var j := int(r.i)
	while y < top - 0.01:
		var hgt := minf(1.2, top - y)
		_brick = j
		put("bricks/round-lq-brick-2x2", Vector3(float(r.x), y, float(r.z)), Vector3(s, hgt, s), 90.0 * (j % 2))
		y += hgt
		j += 1


func _wshelf(r: Dictionary) -> void:
	var c: Vector3 = r.c
	var n: Vector3 = r.n
	var w := float(r.w)
	var d := float(r.d)
	var top := float(r.top)
	put(SHELF[th], Vector3(c.x, top - 0.3, c.z), Vector3(w, 0.3, d), yaw_to(Vector2(n.x, n.z)))
	var along_x := absf(n.z) > 0.5
	_brackets(c.x, c.z, w if along_x else d, d if along_x else w, top - 0.3, Vector2(n.x, n.z))


func _solid(r: Dictionary, v: String) -> void:
	var c: Vector3 = r.c
	var sz: Vector3 = r.size
	var y0 := c.y - sz.y * 0.5
	if v == "post":
		put("kaykit_dungeon/floor_wood_large", Vector3(c.x, y0, c.z), Vector3(sz.x, sz.y, sz.z), 0.0)
		return
	var pool: Array = TAG.get(v, ON_TOP[th] if y0 > 0.05 else POOL[th])
	fill(pool, c.x, c.z, sz.x, sz.z, y0, c.y + sz.y * 0.5, _face(c.x, c.z, sz.x, sz.z))


## A hand piece's decoration: the tagged ones become models (the pegboard, a painting, curtains...), the rest
## (perch bands, counter tops, handles) are part of the models already.
func _deco(r: Dictionary, v: String) -> void:
	var c: Vector3 = r.c
	var sz: Vector3 = r.size
	var face := _near_wall(c.x, c.z, sz.x, sz.z, 0.25)
	if face == Vector2.ZERO:
		face = Vector2(0, 1)
	var wid := sz.x if absf(face.y) > 0 else sz.z
	match v:
		"pegboard":
			_pegboard(c, wid, sz.y, face)
		"paint":
			for i in 3:
				var along := Vector3(-face.y, 0, face.x)
				put(_pick(["qsurvival/Can_Red", "qsurvival/Can_Closed", "qsurvival/Can_Open"]), c + along * (i - 1) * 0.3 - Vector3(0, sz.y * 0.5, 0), Vector3(0.25, 0.32, 0.25), rng.randf_range(0, 360), false)
		"painting":
			put(_pick(["kaykit_furniture/pictureframe_large_A", "kaykit_furniture/pictureframe_large_B"]), c - Vector3(0, sz.y * 0.5, 0), Vector3(wid, sz.y, 0.08), yaw_to(face))
		"mirror":
			put("props/mirror", c - Vector3(0, sz.y * 0.5, 0), Vector3(wid, sz.y, 0.08), yaw_to(face))
		"curtain":
			put("house/Curtains_Single", c - Vector3(0, sz.y * 0.5, 0), Vector3(wid, sz.y, 0.2), yaw_to(face))
		"sheet", "clothes":
			put(_pick(["props/towel", "house/Bathroom_Towel"]), c - Vector3(0, sz.y * 0.5, 0), Vector3(maxf(wid, 0.4), sz.y, 0.08), yaw_to(face))
		"swing":
			put("kaykit_dungeon/floor_wood_small", c - Vector3(0, sz.y * 0.5, 0), Vector3(sz.x, 0.08, sz.z), 0.0)
		"chimneywall":
			put("kaykit_dungeon/pillar", Vector3(c.x, 0, c.z) + Vector3(face.x, 0, face.y) * 0.25, Vector3(wid, CLEAR, 0.5), yaw_to(face))


## A pegboard on the wall with tools hanging on it.
func _pegboard(c: Vector3, wid: float, h: float, face: Vector2) -> void:
	var yaw := yaw_to(face)
	put("props/wall-corkboard", c - Vector3(0, h * 0.5, 0), Vector3(wid, h, 0.06), yaw)
	var along := Vector3(-face.y, 0, face.x)
	var tools := ["props/wrench", "props/screwdriver", "props/hand-saw", "survival/tool-hammer", "survival/tool-axe", "qsurvival/Shovel", "survival/tool-pickaxe"]
	var nt := maxi(2, int(wid / 0.45))
	for i in nt:
		var t: String = tools[rng.randi() % tools.size()]
		var p := c + along * ((i + 0.5) * wid / nt - wid * 0.5) + Vector3(face.x, 0, face.y) * 0.06
		put(t, p - Vector3(0, h * 0.3, 0), Vector3(0.25, h * 0.55, 0.06), yaw, false)


func _ladder(r: Dictionary) -> void:
	var at: Vector3 = r.at
	var n: Vector3 = r.n
	var y0 := float(r.y0)
	var y1 := float(r.y1)
	var name := "props/metal-ladder" if th in [0, 1, 3] else "props/ladder"
	var h := y1 - y0
	var segs := maxi(1, int(round(h / 2.6)))
	var p := at + n * 0.06
	for i in segs:
		put(name, Vector3(p.x, y0 + h * i / segs, p.z), Vector3(0.62, h / segs, 0.1), yaw_to(Vector2(n.x, n.z)))
	placed[name] = int(placed.get(name, 0)) + 1


## The holds panels per room: the panel's finish and the holds' colours (the garage's is a pegboard model).
const HOLD_PANEL := ["", "subway", "plaster_mint", "subway_blue", "panel_light", "panel_dark", "boards_attic"]
const HOLD_COLS := [[Color(0.75, 0.2, 0.15), Color(0.3, 0.3, 0.32), Color(0.9, 0.7, 0.2)], [Color(0.35, 0.35, 0.38), Color(0.7, 0.45, 0.3)],
	TOY, [Color(0.95, 0.95, 0.95), Color(0.4, 0.6, 0.85)], [Color(0.45, 0.28, 0.18), Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6)],
	[Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6), Color(0.25, 0.5, 0.3), Color(0.7, 0.55, 0.2)], [Color(0.4, 0.3, 0.22), Color(0.55, 0.42, 0.3)]]
static var _hold_mesh: Mesh = null
static var _hold_mat: StandardMaterial3D = null


## A climbing panel: the room's finish on the wall and rock holds on it (one MultiMesh per panel).
func _holds(r: Dictionary) -> void:
	var at: Vector3 = r.at
	var n: Vector3 = r.n
	var w := float(r.w)
	var y0 := float(r.y0)
	var vt := minf(float(r.y1), CLEAR)
	var t := n.cross(Vector3.UP)
	var face := Vector2(n.x, n.z)
	if th == 0:
		put("props/wall-corkboard", Vector3(at.x, y0, at.z) + n * 0.03, Vector3(w, vt - y0, 0.06), yaw_to(face))
	else:
		_panel(Vector3(absf(t.x) * w + absf(n.x) * 0.04, vt - y0, absf(t.z) * w + absf(n.z) * 0.04), Vector3(at.x, (y0 + vt) * 0.5, at.z) + n * 0.04, surf(HOLD_PANEL[th]))
	if _hold_mesh == null:
		var rock := Models.spawn("nature/rock_largeA")
		if rock != null:
			for mi in rock.find_children("*", "MeshInstance3D", true, false):
				_hold_mesh = (mi as MeshInstance3D).mesh
				break
			rock.free()
		_hold_mat = StandardMaterial3D.new()
		_hold_mat.vertex_color_use_as_albedo = true
		_hold_mat.vertex_color_is_srgb = true
		Build.toon(_hold_mat)
	if _hold_mesh == null:
		return
	var hr := RandomNumberGenerator.new()
	hr.seed = k * 31 + int(at.x * 10.0) + int(at.z * 7.0)
	var xs: Array = []
	var y := y0 + 0.2
	while y < vt - 0.1:
		var u := -w * 0.5 + 0.2
		while u < w * 0.5 - 0.1:
			xs.append(Vector3(at.x, y + hr.randf_range(-0.08, 0.08), at.z) + t * (u + hr.randf_range(-0.1, 0.1)) + n * 0.09)
			u += 0.45
		y += 0.42
	var aabb := _hold_mesh.get_aabb()
	var sc := 0.2 / maxf(aabb.size.x, maxf(aabb.size.y, aabb.size.z))
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = _hold_mesh
	mm.instance_count = xs.size()
	var cols: Array = HOLD_COLS[th]
	for i in xs.size():
		var b := Basis(Vector3.UP, hr.randf_range(0, TAU)).rotated(n.cross(Vector3.UP).normalized() if n != Vector3.UP else Vector3.RIGHT, hr.randf_range(-0.6, 0.6)).scaled(Vector3.ONE * sc * hr.randf_range(0.8, 1.2))
		mm.set_instance_transform(i, Transform3D(b, (xs[i] as Vector3) + Vector3(0, B, 0) - b * Vector3(aabb.get_center().x, aabb.position.y + aabb.size.y * 0.5, aabb.get_center().z)))
		mm.set_instance_color(i, Build.grade(cols[hr.randi() % cols.size()]))
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.material_override = _hold_mat
	par.add_child(mmi)
	used["nature/rock_largeA"] = int(used.get("nature/rock_largeA", 0)) + 1


# ------------------------------------------------------------------ the shell

static var _surf_mats := {}


static func surf(name: String) -> Material:
	if _surf_mats.has(name):
		return _surf_mats[name]
	var m := StandardMaterial3D.new()
	m.albedo_texture = Build.png("res://models/surfaces/fil_%s.png" % name)
	m.uv1_triplanar = true
	m.uv1_world_triplanar = true
	m.uv1_triplanar_sharpness = 8.0
	m.uv1_scale = Vector3.ONE / (float(SURF_M.get(name, 2.0)) * RK)   # (the room's scale: tiles, boards and paper as big as the furniture)
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	m.roughness = 0.85
	Build.toon(m)
	_surf_mats[name] = m
	return m


## A flat panel (looks only): size, centre (local to the floor), material.
func _panel(size: Vector3, c: Vector3, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	par.add_child(mi)
	mi.position = c + Vector3(0, B, 0)


## [Rect2] strips of the footprint less the given hatches (the same cut as game.gd _slab).
static func strips(holes: Array) -> Array:
	var xs: Array = [-HX, HX]
	for h in holes:
		xs.append(float(h[0]) - float(h[2]) * 0.5)
		xs.append(float(h[0]) + float(h[2]) * 0.5)
	xs.sort()
	var out: Array = []
	for i in xs.size() - 1:
		var x0: float = xs[i]
		var x1: float = xs[i + 1]
		if x1 - x0 < 0.01:
			continue
		var xm := (x0 + x1) * 0.5
		var cuts: Array = []
		for h in holes:
			if absf(xm - float(h[0])) < float(h[2]) * 0.5:
				cuts.append([float(h[1]) - float(h[3]) * 0.5, float(h[1]) + float(h[3]) * 0.5])
		cuts.sort_custom(func(a, b): return a[0] < b[0])
		var z := -HZ
		for c in cuts:
			if c[0] > z + 0.01:
				out.append(Rect2(x0, z, x1 - x0, c[0] - z))
			z = maxf(z, c[1])
		if z < HZ - 0.01:
			out.append(Rect2(x0, z, x1 - x0, HZ - z))
	return out


## Floor, walls, ceiling and lights.
func shell(g) -> void:
	var sh: Array = SHELL[th]
	# floor (over the slab, round the hatches people come up through) and ceiling (under the slab above)
	for r in strips(holes_dn):
		_panel(Vector3(r.size.x, 0.02, r.size.y), Vector3(r.get_center().x, 0.01, r.get_center().y), surf(sh[0]))
	for r in strips(holes_up):
		_panel(Vector3(r.size.x, 0.02, r.size.y), Vector3(r.get_center().x, CLEAR - 0.012, r.get_center().y), surf(sh[4]))
	# walls: the lower finish up to the band, the upper above it, a skirting board and (with a band) a rail
	var band: float = minf(float(sh[3]) * 1.5, 5.0)
	var lo: Material = surf(sh[1])
	var hi: Material = surf(sh[2])
	for s in [-1.0, 1.0]:
		for part in ([[0.0, band, lo], [band, CLEAR, hi]] if band > 0.0 else [[0.0, CLEAR, hi]]):
			var a: float = part[0]
			var b: float = part[1]
			_panel(Vector3(HX * 2, b - a, 0.04), Vector3(0, (a + b) * 0.5, s * (HZ - 0.02)), part[2])
			_panel(Vector3(0.04, b - a, HZ * 2), Vector3(s * (HX - 0.02), (a + b) * 0.5, 0), part[2])
	var trim := Build.mat([Color(0.35, 0.36, 0.38), Color(0.95, 0.95, 0.92), Color(0.98, 0.98, 0.98), Color(0.95, 0.95, 0.95),
		Color(0.4, 0.25, 0.15), Color(0.28, 0.17, 0.1), Color(0.45, 0.32, 0.2)][th])
	for s in [-1.0, 1.0]:
		var sk := 0.11 * RK   # (a skirting board and a rail at the room's scale)
		_panel(Vector3(0.05 * RK, sk, HZ * 2), Vector3(s * (HX - 0.025 * RK), sk * 0.5, 0), trim)
		_panel(Vector3(HX * 2, sk, 0.05 * RK), Vector3(0, sk * 0.5, s * (HZ - 0.025 * RK)), trim)
		if band > 0.0:
			_panel(Vector3(0.04 * RK, 0.05 * RK, HZ * 2), Vector3(s * (HX - 0.02 * RK), band, 0), trim)
			_panel(Vector3(HX * 2, 0.05 * RK, 0.04 * RK), Vector3(0, band, s * (HZ - 0.02 * RK)), trim)
	# ceiling lights (where game.gd _room hangs its spot lights)
	var L: Array = LIGHT[th]
	for x in [-7.0, 0.0, 7.0]:
		var sz: Vector3 = L[1] * RK * 0.7
		put(L[0], Vector3(x, CLEAR - sz.y - 0.01, 0.0), sz, 0.0)
	if th == 6:
		_attic_roof(g)
	if th == 0:
		_garage_door()


## The attic: rafters across (gaps over the hatches, game.gd _hits_hatch) and slanting roof beams down the long walls.
func _attic_roof(g) -> void:
	var beam := "kaykit_dungeon/floor_wood_large"
	for x in [-10.0, -6.0, -2.0, 2.0, 6.0, 10.0]:
		if g._hits_hatch(k, Rect2(x - 0.15, -HZ, 0.3, HZ * 2.0)):
			continue
		put(beam, Vector3(x, CLEAR - 0.3, 0), Vector3(0.3, 0.3, HZ * 2), 90.0)
		# the slant from the ceiling down to each long wall, where nothing climbs that wall
		for s in [-1.0, 1.0]:
			if _wall_free("n" if s < 0 else "s", x - 0.3, x + 0.3):
				var n := put(beam, Vector3(x, 0, 0), Vector3(0.3, 0.3, 4.4), 0.0)
				if n != null:
					n.position = Vector3(x, B + CLEAR - 1.7, s * (HZ - 1.75))
					n.rotation_degrees = Vector3(s * 50.0, 0.0, 0.0)


## The garage's roll-up door on the front wall, clear of the spawn rows (it's high: you see it over everyone).
func _garage_door() -> void:
	put("factory/door-wide-closed", Vector3(-1.0, 0.0, HZ - 0.08), Vector3(2.4 * RK, 2.1 * RK, 0.12), 180.0)


## No climb, perch or hatch along wall `wn` between u0 and u1 (u = x on n/s, z on e/w), within 1.2 m of it.
func _wall_free(wn: String, u0: float, u1: float, reach := 1.2) -> bool:
	var band: Rect2
	match wn:
		"n":
			band = Rect2(u0, -HZ, u1 - u0, reach)
		"s":
			band = Rect2(u0, HZ - reach, u1 - u0, reach)
		"w":
			band = Rect2(-HX, u0, reach, u1 - u0)
		_:
			band = Rect2(HX - reach, u0, reach, u1 - u0)
	for f in foot:
		if (f as Rect2).intersects(band):
			return false
	return true


# ------------------------------------------------------------------ set dressing

## Wall decor, a door and windows, floor things in clear spots along the walls, rugs.
func dress() -> void:
	var walls := ["n", "e", "w", "s"]
	# a door on one wall (not the garage: it has its roll-up door)
	if th != 0:
		for t in 12:
			var wn: String = walls[rng.randi() % 3]
			var u := _wall_u(wn, 1.2)
			if _wall_free(wn, u - 0.5 * RK, u + 0.5 * RK, 1.6):
				_on_wall(_pick(["house/Door_1", "house/Door_4", "house/Door_6", "furniture/doorwayFront"]), wn, u, 0.0, 0.9 * RK, 2.05 * RK, 0.08)
				_wall_items.append([wn, u, 1.6])
				break
	# (the room's furniture groups are procgen.gd's now, with colliders: rooms.gd PLAN; GROUPS stays for reference)
	# wall decor (flat): up to ~9 things, each where nothing climbs that stretch of wall
	var deco: Array = WALL_DECO[th]
	var nd := 0
	for t in 90:
		if nd >= 20:
			break
		var e0: Array = deco[rng.randi() % deco.size()]
		if int(placed.get(e0[0], 0)) >= MAX_USE:
			continue
		# (at the room's scale: a window, a picture, a mirror as big as they are next to the furniture)
		var eh := float(e0[2]) * RK * 0.8
		var e := [e0[0], float(e0[1]) * RK * 0.8, eh, clampf(float(e0[3]) * 1.4, eh * 0.5 + 0.8, CLEAR - eh * 0.5 - 0.3)]
		var wn: String = walls[rng.randi() % (4 if th != 0 else 3)]
		var u := _wall_u(wn, float(e[1]) * 0.5 + 0.4)
		if not _wall_free(wn, u - float(e[1]) * 0.5 - 0.3, u + float(e[1]) * 0.5 + 0.3, 1.0 if float(e[3]) < 4.0 else 0.6):
			continue
		if not _wall_clear_of_decor(wn, u, float(e[1])):
			continue
		if th == 0 and e[0] == "props/wall-corkboard":
			var pw := _wall_point(wn, u, 0.06)
			_pegboard(Vector3(pw.x, float(e[3]), pw.y), float(e[1]), float(e[2]), _inward(wn))   # (the tool board)
		else:
			_on_wall(e[0], wn, u, float(e[3]) - float(e[2]) * 0.5, float(e[1]), float(e[2]), 0.12)
		placed[e[0]] = int(placed.get(e[0], 0)) + 1
		if str(e[0]).contains("Window") and th in [4, 5]:
			for s in [-1.0, 1.0]:
				_on_wall("house/Curtains_Single", wn, u + s * (float(e[1]) * 0.5 + 0.2), float(e[3]) - float(e[2]) * 0.5 - 0.4, 0.6, float(e[2]) + 1.4, 0.2)
		nd += 1
	# floor things along the walls, in the clear
	var fd: Array = FLOOR_DECO[th]
	var nf := 0
	for t in 120:
		if nf >= 5:
			break
		# (only the low ones, at the room's scale: anything taller is furniture and procgen.gd's, with a collider)
		var e2: Array = fd[rng.randi() % fd.size()]
		if int(placed.get(e2[0], 0)) >= MAX_USE or float(e2[3]) * RK > 0.75 or e2.size() > 4:
			continue
		if _floor_thing([e2[0], float(e2[1]) * RK, float(e2[2]) * RK, float(e2[3]) * RK]):
			nf += 1
	# kitchen / laundry: a rack hung from the ceiling over clear floor, 2 m from anything you climb (pots / washing)
	if false:   # (the pot rack / airer over the floor: procgen.gd hangs real ones now, rooms.gd UPPER)
		for t in 30:
			var rw2 := 1.8
			var rd2 := 0.7
			var rc2 := Vector2(rng.randf_range(-HX + 2.0, HX - 2.0), rng.randf_range(-HZ + 2.0, HZ - 2.0))
			var rr2 := Rect2(rc2 - Vector2(rw2, rd2) * 0.5, Vector2(rw2, rd2))
			if not _floor_free(rr2, 2.0):
				continue
			var y := 3.0
			put("kaykit_kitchen/towelrail", Vector3(rc2.x, y - 0.15, rc2.y), Vector3(rw2, 0.25, 0.2), 0.0)
			for sx in [-1.0, 1.0]:
				_cable(Vector3(rc2.x + sx * 0.8, y + 0.08, rc2.y), CLEAR - y - 0.08, CHAIN[th], 0.02)
			for i in 4:
				var px := rc2.x - 0.65 + i * 0.43
				if th == 1:
					put(_pick(["kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B", "kaykit_kitchen/pan_B"]), Vector3(px, y - 0.45, rc2.y), Vector3(0.36, 0.3, 0.36), rng.randf_range(0, 360), false)
				else:
					put(_pick(["props/towel", "house/Bathroom_Towel"]), Vector3(px, y - 0.7, rc2.y), Vector3(0.38, 0.7, 0.06), 0.0)
			dressed.append(rr2)
			break
	# rugs: one to three, flat (anywhere but over a hatch in the floor)
	var rg: Array = RUGS[th]
	if not rg.is_empty():
		for i in 1 + rng.randi() % 2:
			var rw := rng.randf_range(1.6, 2.5) * RK   # (a real rug, at the room's scale)
			var rd := rng.randf_range(1.1, 1.7) * RK
			var rc := Vector2(rng.randf_range(-HX + rw * 0.5 + 0.5, HX - rw * 0.5 - 0.5), rng.randf_range(-HZ + rd * 0.5 + 0.5, HZ - rd * 0.5 - 0.5))
			var ok := true
			for h in holes_dn:
				if Procgen.hole_rect(h).grow(0.3).intersects(Rect2(rc - Vector2(rw, rd) * 0.5, Vector2(rw, rd))):
					ok = false
			if ok:
				put(_pick(rg), Vector3(rc.x, 0.015, rc.y), Vector3(rw, 0.03, rd), 0.0)


## One floor thing e = [model, width, depth, height(, extra models beside it)] against a random wall, if that spot
## is clear (1 m from every perch, climb and hatch, clear of the other dressing). -> placed?
func _floor_thing(e: Array) -> bool:
	var walls := ["n", "e", "w", "s"]
	var wn: String = walls[rng.randi() % 4]
	var w := float(e[1])
	var d := float(e[2])
	var span := w + (1.9 if e.size() > 4 else 0.0)   # (with its set beside it)
	var u := _wall_u(wn, span * 0.5 + 0.3)
	var pc := _wall_point(wn, u, d * 0.5 + 0.15)
	var ext := Vector2(span, d) if wn in ["n", "s"] else Vector2(d, span)
	var rr := Rect2(pc - ext * 0.5, ext)
	if not _floor_free(rr, 1.0):
		return false
	var face := _inward(wn)
	var jitter := rng.randf_range(-12.0, 12.0) if maxf(w, d) < 1.5 else 0.0
	put(e[0], Vector3(pc.x, 0, pc.y), Vector3(w, float(e[3]), d), yaw_to(face) + jitter, not str(e[0]).begins_with("lunch/"))
	placed[e[0]] = int(placed.get(e[0], 0)) + 1
	if SHELVES.has(e[0]):
		_books(e[0], Vector3(pc.x, 0, pc.y) + Vector3(face.x, 0, face.y) * d * 0.1, w, float(e[3]) + 0.4, d, yaw_to(face))
	# a set: things that go with it (chairs round the table, a lamp by the sofa), along the same wall
	if e.size() > 4:
		var along := Vector2(-face.y, face.x)
		var i := 0
		for x in e[4]:
			var s := -1.0 if i % 2 == 0 else 1.0
			var px := pc + along * s * (w * 0.5 + 0.45) + face * 0.0
			put(x[0], Vector3(px.x, 0, px.y), Vector3(x[1], x[3], x[2]), yaw_to(face) + rng.randf_range(-15.0, 15.0))
			placed[x[0]] = int(placed.get(x[0], 0)) + 1
			i += 1
	dressed.append(rr)
	return true


## A furniture group against a random wall where its whole footprint is clear (0.8 m from every perch, climb
## and hatch, off the other dressing). -> placed?
func _group(g: Array) -> bool:
	var walls := ["n", "e", "w", "s"]
	var wn: String = walls[rng.randi() % 4]
	var W := float(g[0])
	var D := float(g[1])
	var u := _wall_u(wn, W * 0.5 + 0.2)
	var pc := _wall_point(wn, u, D * 0.5 + 0.05)
	var ext := Vector2(W, D) if wn in ["n", "s"] else Vector2(D, W)
	var rr := Rect2(pc - ext * 0.5, ext)
	if not _floor_free(rr, 0.8):
		return false
	var face := _inward(wn)
	var along := Vector2(-face.y, face.x)
	# (models already used MAX_USE times elsewhere on the floor are left out of the group)
	for it in g[2]:
		var name := str(it[0])
		var rug := name.begins_with("rug:")
		name = name.trim_prefix("rug:")
		if not rug and int(placed.get(name, 0)) >= MAX_USE:
			continue
		var q := _wall_point(wn, u, 0.05 + float(it[5])) + along * float(it[4])
		put(name, Vector3(q.x, float(it[7]) + (0.015 if rug else 0.0), q.y), Vector3(float(it[1]), float(it[3]), float(it[2])), yaw_to(face) + float(it[6]))
		placed[name] = int(placed.get(name, 0)) + 1
	dressed.append(rr)
	return true


func _wall_clear_of_decor(wn: String, u: float, w: float) -> bool:
	for e in _wall_items:
		if e[0] == wn and absf(float(e[1]) - u) < (float(e[2]) + w) * 0.5 + 0.4:
			return false
	_wall_items.append([wn, u, w])
	return true


var _wall_items: Array = []


func _wall_u(wn: String, margin: float) -> float:
	var half := HX if wn in ["n", "s"] else HZ
	return snappedf(rng.randf_range(-half + margin, half - margin), 0.1)


func _wall_point(wn: String, u: float, off: float) -> Vector2:
	match wn:
		"n":
			return Vector2(u, -HZ + off)
		"s":
			return Vector2(u, HZ - off)
		"w":
			return Vector2(-HX + off, u)
	return Vector2(HX - off, u)


static func _inward(wn: String) -> Vector2:
	match wn:
		"n":
			return Vector2(0, 1)
		"s":
			return Vector2(0, -1)
		"w":
			return Vector2(1, 0)
	return Vector2(-1, 0)


## A flat thing on wall wn at u, bottom at y0, w wide, h tall, `depth` deep.
func _on_wall(name: String, wn: String, u: float, y0: float, w: float, h: float, depth: float) -> void:
	var p := _wall_point(wn, u, depth * 0.5 + 0.05)
	put(name, Vector3(p.x, y0, p.y), Vector3(w, h, depth), yaw_to(_inward(wn)))


func _floor_free(r: Rect2, margin: float) -> bool:
	if r.position.x < -HX + 0.05 or r.end.x > HX - 0.05 or r.position.y < -HZ + 0.05 or r.end.y > HZ - 0.05:
		return false
	var g := r.grow(margin)
	for f in foot:
		if (f as Rect2).intersects(g):
			return false
	for f in dressed:
		if (f as Rect2).intersects(r.grow(0.2)):
			return false
	if k == 0 and SPAWN.grow(0.4).intersects(r):
		return false
	for x in [-7.0, 0.0, 7.0]:
		pass
	return true


## Counts for the report: instances and placements per model, triangles.
func stats() -> Dictionary:
	var tris := 0
	for mi in par.find_children("*", "MeshInstance3D", true, false):
		var m: Mesh = (mi as MeshInstance3D).mesh
		if m == null:
			continue
		for i in m.get_surface_count():
			var arr := m.surface_get_arrays(i)
			var idx = arr[Mesh.ARRAY_INDEX]
			if idx != null and (idx as PackedInt32Array).size() > 0:
				tris += (idx as PackedInt32Array).size() / 3
			else:
				tris += (arr[Mesh.ARRAY_VERTEX] as PackedVector3Array).size() / 3
	return {"used": used, "placed": placed, "tris": tris}
