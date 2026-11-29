extends RefCounted
## Display settings (Settings > Video). Saved in user://settings.cfg [video], applied at startup.

const CFG := "user://settings.cfg"
## Window mode default: released builds start borderless fullscreen; running from source (dev, tests) is
## windowed. See default_mode(). A mode the player picked in Settings always wins.
const DEFAULTS := {"mode": "", "resolution": "1920x1080", "vsync": true, "max_fps": 0,
	"scale": 1.0, "msaa": 2, "shadows": true, "quality": "medium", "screen_fx": "full"}
const MODES := [["windowed", "Windowed"], ["borderless", "Borderless fullscreen"], ["fullscreen", "Fullscreen"]]
const RESOLUTIONS := ["1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160"]
const FPS := [[0, "Unlimited"], [30, "30"], [60, "60"], [120, "120"], [144, "144"], [165, "165"], [240, "240"]]
const SCALES := [[0.5, "50% (fastest)"], [0.67, "67%"], [0.75, "75%"], [0.85, "85%"], [1.0, "100% (sharpest)"]]
## Graphics quality preset (shadow cascades/softness, SSAO, SSIL, bloom): scripts/lighting.gd.
const QUALITY := [["low", "Low (fastest)"], ["medium", "Medium"], ["high", "High (prettiest)"]]
const MSAA := [[0, "Off"], [1, "2x"], [2, "4x"], [3, "8x"]]
## Screen effects (the casino's drunk vision, any future screen shake): Full (already capped), Reduced
## (tint + vignette only: no roll, double vision or FOV change), Off (nothing on screen).
const SCREEN_FX := [["full", "Full"], ["reduced", "Reduced"], ["off", "Off"]]


## "full" / "reduced" / "off" (--screen-fx=... on the command line overrides it: tests, screenshots).
static func screen_fx() -> String:
	var v := str(get_value("screen_fx"))
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--screen-fx="):
			v = a.substr(12)
	return v if v in ["full", "reduced", "off"] else "full"


static func get_value(k: String):
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	var v = cfg.get_value("video", k, DEFAULTS[k])
	if k == "mode" and str(v) == "":
		v = default_mode()
	return v


## Exported game: borderless fullscreen. From source (editor binary), screenshot/test/bot runs: windowed.
static func default_mode() -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--screenshot") or a.begins_with("--menu-test") or a == "--bot" or a.begins_with("--lab"):
			return "windowed"
	return "borderless" if OS.has_feature("template") else "windowed"


static func set_value(tree: SceneTree, k: String, v) -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("video", k, v)
	cfg.save(CFG)
	apply(tree)


static func apply(tree: SceneTree) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var vp := tree.root
	var mode := str(get_value("mode"))
	match mode:
		"fullscreen":
			vp.mode = Window.MODE_EXCLUSIVE_FULLSCREEN
		"borderless":
			vp.mode = Window.MODE_FULLSCREEN
		_:
			if vp.mode in [Window.MODE_FULLSCREEN, Window.MODE_EXCLUSIVE_FULLSCREEN]:
				vp.mode = Window.MODE_WINDOWED
			var r := str(get_value("resolution")).split("x")
			var shot := false   # screenshot/test runs keep the size they were given
			for a in OS.get_cmdline_user_args():
				if a.begins_with("--screenshot") or a.begins_with("--menu-test") or a == "--bot":
					shot = true
			if r.size() == 2 and not shot:
				var want := Vector2i(int(r[0]), int(r[1]))
				var screen := DisplayServer.screen_get_usable_rect(DisplayServer.window_get_current_screen())
				want = want.min(screen.size)
				# Resize through the root Window (not DisplayServer directly) so the 3D view and UI
				# resize with it; otherwise the picture stays the old size until the window moves.
				var win := tree.root
				if win.size != want:
					win.size = want
					win.position = screen.position + (screen.size - want) / 2
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_ENABLED if get_value("vsync") else DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = int(get_value("max_fps"))
	vp.scaling_3d_scale = float(get_value("scale"))
	vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_FSR if float(get_value("scale")) < 0.99 else Viewport.SCALING_3D_MODE_BILINEAR
	vp.msaa_3d = int(get_value("msaa")) as Viewport.MSAA
	apply_shadows(tree)


## Lights put themselves in the "sun" group so this can switch their shadows.
static func apply_shadows(tree: SceneTree) -> void:
	var on := bool(get_value("shadows"))
	for l in tree.get_nodes_in_group("sun"):
		(l as Light3D).shadow_enabled = on
	load("res://scripts/lighting.gd").apply_quality(tree)
