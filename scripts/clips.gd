extends RefCounted
## GAMEPLAY CLIPS: what each votable mode's "how it plays" clip is, for the pre-match screen
## (docs/designs/prematch_screen.md section 3). Recorded by tools/clips.sh (scripts/clip_lab.gd), played by
## scripts/ui/level_clip.gd show_mode_clip(), checked by the clip_present lab.
##
## A mode's clip settings: the BUILTIN table below for scripts/modes/*, or a `"clip": {...}` block in an add-on
## game's META. Every key is optional (DEFAULT fills the rest):
##   rev       bump it when the mode LOOKS or PLAYS differently on screen (a new map, a new main mechanic, the art
##             overhaul). tools/clips.sh --stale re-records every mode whose rev is ahead of clips/manifest.json.
##             Not bumped for balance, bug fixes, HUD text.
##   players   how many bodies (bots) the clip match has (the host body is a bot too)
##   start_at  game seconds after the mode loads before recording starts (past spawn + countdown)
##   len, fps  clip length in seconds and frames per second
##   cam       "follow" (the director cuts between the busiest players) or "overview" (the mode's own camera)
##   args      extra command-line args for the run (a fixed map / seed, so clips are stable)
## Files: clips/<mode>.ogv (Ogg Theora, the default: Godot plays it natively, ~2x smaller than a flipbook of the
## same quality) or clips/<mode>.sdclip (a WebP flipbook, tools/clip_pack.py; tools/clips.sh --format=webp), plus
## clips/manifest.json. Not in git (.gitignore: every re-record would stay in the public
## repo's history forever). tools/pack.gd adds them to content.pck when the publishing machine has them: ~0.5 MB a
## mode, ~15 MB in all, next to a ~300 MB pack that friends re-download whole on every release anyway, so a separate
## clips.pck (and its own updater path) isn't worth it yet. If clips grow past ~10% of the pack, split them out.
## A machine without clips/ publishes a pack without clips: every mode shows its still picture (publish.sh warns).

const Registry = preload("res://scripts/registry.gd")
const DEFAULT := {"rev": 1, "players": 6, "start_at": 20.0, "len": 12.0, "fps": 12, "cam": "follow", "args": []}
const BUILTIN := {
	"paintball": {"rev": 1, "players": 8, "start_at": 10.0, "args": ["--pb-map=backyard"]},
	"kart": {"rev": 1, "players": 8, "start_at": 14.0, "args": ["--track=court"]},
	"lunch": {"rev": 1, "players": 6, "start_at": 60.0},
	"ltw": {"rev": 1, "players": 4, "start_at": 60.0, "cam": "overview"},
	"tltw": {"rev": 1, "players": 4, "start_at": 60.0, "cam": "overview"},
	"elevator": {"rev": 2, "start_at": 10.0}, "fire": {"rev": 1}, "siege": {"rev": 1},
	"bridge": {"rev": 2, "players": 8, "start_at": 6.0},   # (bots carry the BBQ across in ~21 s: record the crossing)
	"tug": {"rev": 2, "start_at": 10.0},
}
## Add-on games whose META has no "clip" block yet get these (batch 3 moves them into each META).
const ADDON := {
	"floor_is_lava": {"rev": 2, "start_at": 26.0, "args": ["--fil-seed=0"]},
	"patio_panic": {"rev": 2, "start_at": 12.0},
}
const DIR := "res://clips"
const EXTS := [".ogv", ".sdclip"]   # (a mode has one; .ogv wins if both are there)
const MANIFEST := "res://clips/manifest.json"


## Every mode the vote can start (TOWER WARS is two modes: ltw and tltw), sorted.
static func votable() -> Array:
	var Lobby = load("res://scripts/modes/lobby.gd")
	var out: Array = []
	for g in Lobby.all_games():
		var id := str(g[0])
		if id == "towers":
			out.append_array(["ltw", "tltw"])
		else:
			out.append(id)
	out.sort()
	return out


static func config(mode_id: String) -> Dictionary:
	var c: Dictionary = DEFAULT.duplicate(true)
	if BUILTIN.has(mode_id):
		c.merge(BUILTIN[mode_id], true)
	elif ADDON.has(mode_id):
		c.merge(ADDON[mode_id], true)
	var m: Dictionary = Registry.meta(mode_id)
	if m.get("clip") is Dictionary:
		c.merge(m.clip, true)
	return c


static func rev(mode_id: String) -> int:
	return int(config(mode_id).rev)


## The mode's clip file, or "" (none yet).
static func path_for(mode_id: String) -> String:
	for e in EXTS:
		var p := "%s/%s%s" % [DIR, mode_id, e]
		if FileAccess.file_exists(p):
			return p
	return ""


## The vote tile's still picture (the fallback while a mode has no clip).
static func still_path(mode_id: String) -> String:
	if Registry.has(mode_id):
		return Registry.picture_path(mode_id)
	return "res://ui/levels/%s.png" % mode_id


## clips/manifest.json: {"format": 1, "modes": {id: {"rev", "date", "commit", "bytes", "frames", "fps", "w", "h"}}}
## ({} when there's none: a clean clone, or a pack published without clips).
static func manifest() -> Dictionary:
	if not FileAccess.file_exists(MANIFEST):
		return {}
	var d = JSON.parse_string(FileAccess.get_file_as_string(MANIFEST))
	return d if d is Dictionary else {}


## Modes whose clip is missing or older than their rev.
static func stale() -> Array:
	var have: Dictionary = manifest().get("modes", {})
	var out: Array = []
	for id in votable():
		if not have.has(id) or int(have[id].get("rev", 0)) < rev(id) or path_for(id) == "":
			out.append(id)
	return out


## tools/clips.sh asks for the plan: one line per mode, "CLIP <id> <rev> <stale 0/1> <fps> <args...>".
static func print_plan() -> void:
	var st := stale()
	for id in votable():
		var c := config(id)
		print("CLIP %s %d %d %d %s" % [id, int(c.rev), 1 if st.has(id) else 0, int(c.fps), " ".join(PackedStringArray(c.args))])


## --lab=clip_present: every votable mode has a clip that decodes, or a still picture to fall back on; the
## manifest names no unknown mode; the player really plays a clip and really falls back.
static func lab_present() -> bool:
	var LevelClip = load("res://scripts/ui/level_clip.gd")
	var ids := votable()
	var bad: Array = []
	var clips: Array = []
	var stills: Array = []
	for id in ids:
		var path := path_for(id)
		if path != "":
			if LevelClip.clip_seconds(path) <= 0.5:
				bad.append("%s: %s doesn't decode" % [id, path])
			else:
				clips.append(id)
		elif ResourceLoader.exists(still_path(id)):
			stills.append(id)
		else:
			bad.append("%s: no clip and no picture (%s)" % [id, still_path(id)])
	var man: Dictionary = manifest().get("modes", {})
	for id in man:
		if not ids.has(id):
			bad.append("manifest: unknown mode %s" % id)
		elif path_for(id) == "":
			bad.append("manifest: %s listed but its clip is missing" % id)
	# The player: a clip plays, a mode without one falls back to its picture.
	var lc: Control = LevelClip.new()
	lc.size = Vector2(320, 180)
	if not clips.is_empty() and not (lc.show_mode_clip(clips[0]) and lc.showing_mode_clip()):
		bad.append("player: show_mode_clip(%s) didn't play" % clips[0])
	if not stills.is_empty() and (lc.show_mode_clip(stills[0]) or lc.showing_mode_clip()):
		bad.append("player: show_mode_clip(%s) has no clip but said it played" % stills[0])
	if lc.show_mode_clip("no_such_mode_xyz"):
		bad.append("player: an unknown mode played a clip")
	lc.free()
	var ok := bad.is_empty()
	print("LAB clip_present %s %s" % ["PASS" if ok else "FAIL", JSON.stringify({"modes": ids.size(), "clips": clips,
		"stills": stills.size(), "stale": stale(), "bad": bad})])
	return ok
