extends Node
## Renders a level's preview clip (tools/level_clips.sh): --clip=OUT.jpg [--clip-delay=S] with --host --mode=...
## (and the mode's own level arg: --track=..., --pb-map=...) --no-intro --no-hud. Once the level has loaded it
## flies the pre-game fly-over camera (scripts/flyover.gd: along a kart course, round anything else) through
## one loop, grabs FRAMES stills and packs them into one COLS x ROWS sheet of TILE-sized frames, then quits.
## scripts/ui/level_clip.gd plays the sheet (a cheap flipbook: no 3D at all while it plays).

const Flyover = preload("res://scripts/flyover.gd")
const LevelClip = preload("res://scripts/ui/level_clip.gd")

var out := ""
var delay := 5.0


func _init(path: String, d := 5.0) -> void:
	out = path
	delay = d


func _ready() -> void:
	_run.call_deferred()


func _run() -> void:
	await get_tree().create_timer(delay).timeout
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or g.rig == null:
		push_error("clip: no game")
		get_tree().quit(1)
		return
	var plan: Dictionary = Flyover.plan(g.mode)
	var loop := Flyover.ORBIT_TIME
	match str(plan.get("kind", "")):
		"path":
			loop = float(plan.len) / float(plan.speed)
		"sweep":
			loop = Flyover.SWEEP_TIME * 2.0
	var tile := LevelClip.TILE
	var sheet := Image.create(tile.x * LevelClip.COLS, tile.y * LevelClip.ROWS, false, Image.FORMAT_RGB8)
	for k in LevelClip.FRAMES:
		var xf: Transform3D = Flyover.at(plan, loop * float(k) / float(LevelClip.FRAMES))
		for _i in 4:   # (held there every frame: the rig eases its cameras, a mode's chase cam may move them)
			g.rig.override_xf = xf
			g.rig.close_cam.current = true
			g.rig.close_cam.global_transform = xf
			g.rig.cam.global_transform = xf
			await get_tree().process_frame
		g.rig.close_cam.global_transform = xf
		await RenderingServer.frame_post_draw
		var im := get_viewport().get_texture().get_image()
		im.convert(Image.FORMAT_RGB8)
		im.resize(tile.x, tile.y, Image.INTERPOLATE_LANCZOS)
		sheet.blit_rect(im, Rect2i(Vector2i.ZERO, tile), Vector2i((k % LevelClip.COLS) * tile.x, (k / LevelClip.COLS) * tile.y))
	sheet.save_jpg(out, 0.82)
	Net.log_line("Saved clip " + out)
	get_tree().quit()
