extends RefCounted
## Display settings (Settings > Video). Saved in user://settings.cfg [video], applied at startup.

const CFG := "user://settings.cfg"
const DEFAULTS := {"mode": "windowed", "resolution": "1600x900", "vsync": true, "max_fps": 0,
	"scale": 1.0, "msaa": 2, "shadows": true}
const MODES := [["windowed", "Windowed"], ["borderless", "Borderless fullscreen"], ["fullscreen", "Fullscreen"]]
const RESOLUTIONS := ["1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160"]
const FPS := [[0, "Unlimited"], [30, "30"], [60, "60"], [120, "120"], [144, "144"], [165, "165"], [240, "240"]]
const SCALES := [[0.5, "50% (fastest)"], [0.67, "67%"], [0.75, "75%"], [0.85, "85%"], [1.0, "100% (sharpest)"]]
const MSAA := [[0, "Off"], [1, "2x"], [2, "4x"], [3, "8x"]]


static func get_value(k: String):
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	return cfg.get_value("video", k, DEFAULTS[k])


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
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_EXCLUSIVE_FULLSCREEN)
		"borderless":
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
		_:
			if DisplayServer.window_get_mode() in [DisplayServer.WINDOW_MODE_FULLSCREEN, DisplayServer.WINDOW_MODE_EXCLUSIVE_FULLSCREEN]:
				DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
			var r := str(get_value("resolution")).split("x")
			if r.size() == 2 and not OS.get_cmdline_args().has("--resolution"):
				var want := Vector2i(int(r[0]), int(r[1]))
				var screen := DisplayServer.screen_get_usable_rect(DisplayServer.window_get_current_screen())
				want = want.min(screen.size)
				if DisplayServer.window_get_size() != want:
					DisplayServer.window_set_size(want)
					DisplayServer.window_set_position(screen.position + (screen.size - want) / 2)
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
