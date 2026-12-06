extends Node
## Mirror lab (./lab.sh mirror_looks), run by the host in the lobby. Owner bug (v0.25.1): on the mirror's Body
## tab, the character you clicked wasn't the one you got.
## The host opens its own mirror and clicks each of the 12 Body buttons in turn (a real mouse click at the
## button's centre), then each Hats / Face / Back item it owns; then it starts one --join client
## (--lab=mirror_looks_client) that does the same over ENet. After each click it waits until the pick shows
## (or WAIT_MAX) and records: the button's label, the look id sent, the look the body was built with, the skin
## texture on the built mesh, the item worn (body and wallet), the button the panel highlights, and the list's
## scroll. Every pick must match: label == Looks.LIST[i] / the item's name, body == sent, the mesh's texture is
## that look's png (models/characters/<id>_<skin>.png), the panel highlights the pick (a client used to light
## the PREVIOUS pick: it read its body before the server's respawn came back), the mirror stays open through
## the respawn, and the list doesn't move under the cursor (it used to jump to the bottom of the Hats list).
## The server must have stored each look the client sent.
## --mirror-shots=DIR (with a display: xvfb-run -a -s "-screen 0 1280x720x24" godot --headless ... --lab=mirror_looks
## --mirror-shots=DIR): the client isn't headless and saves a screenshot of each pick to DIR/NN_<name>.png
## (head_/face_/back_NN_... for the other tabs).

const Looks = preload("res://scripts/looks.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const UI = preload("res://scripts/ui/theme.gd")
const SKINS := {   # tools/characters/looks.json: the skin texture each look's GLB was built with
	"character-male-a": "casualMaleA", "character-female-a": "casualFemaleA", "character-male-b": "businessMaleA",
	"character-female-b": "casualFemaleB", "character-male-c": "farmerA", "character-female-c": "athleteFemaleRed",
	"character-male-d": "skaterMaleA", "character-female-d": "skaterFemaleA", "character-male-e": "athleteMaleBlue",
	"character-female-e": "athleteFemaleYellow", "character-male-f": "businessMaleB", "character-female-f": "farmerB",
}
const WEAR := {"head": ["ballcap", "pumpkinhead", "hardhat"], "face": ["glasses", "sunglasses"], "back": ["backpack", "armypack"]}   # owned: clicked in turn
const OWNED := ["ballcap", "pumpkinhead", "hardhat", "glasses", "sunglasses", "backpack", "armypack"]
const WAIT_MAX := 6.0   # seconds a pick may take to show (a LAN round trip + respawn is well under 0.5 s)

var game
var _t := 0.0            # wall-clock seconds (--fixed-fps runs the game clock faster or slower than the network)
var _t0 := Time.get_ticks_msec()
var _kids: Array = []
var _done := false
var _out := {}
var _ok := true
var _server_seen := {}   # server: peer -> [look stored after each change]
var _plan: Array = []     # [do, shown (or null), then]
var _step_t := -1.0
var _shown_t := -1.0
var _step_frames := 0
var _rows: Array = []     # this side's records
var _shots := ""
var _planned := false
var _placed := {}


func _ready() -> void:
	name = "MirrorLab"
	get_window().size = Vector2i(1280, 720)   # (headless defaults to a tall window where every tab's list fits: no scrolling)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--mirror-shots="):
			_shots = a.get_slice("=", 1)
	if Net.lab == "mirror_looks_client":
		return
	Net.look_changed.connect(func(pid):
		if not _server_seen.has(pid):
			_server_seen[pid] = []
		_server_seen[pid].append(str(Net.players[pid].get("look", ""))))


func _hud():
	return game.hud


func _me():
	return game.players_by_peer.get(Net.my_id())


func _process(_dt: float) -> void:
	if _done:
		return
	_t = (Time.get_ticks_msec() - _t0) / 1000.0
	if game.is_server:   # every wallet owns the things to click through, wearing nothing
		for pid in Net._wallets:
			var e: Dictionary = Net._wallets[pid]
			if not e.has("mirror_lab"):
				e["mirror_lab"] = true
				e.w.owned = OWNED.duplicate()
				e.w.outfit = {}
				Net._dress(pid)   # (take off what an earlier run left on)
				Net._send_wallet(pid, 0, "")
		for pid in game.players_by_peer:   # a joining client walks into the booth (the host has left it)
			if pid != 1 and not _placed.has(pid):
				_placed[pid] = true
				game.mode.respawn(game.players_by_peer[pid], game.mode.WARDROBE + Vector3(0, 1.0, 0.3))
	if _t > (200.0 if _shots == "" else 900.0):   # (a rendered client under xvfb is slow)
		_check("in_time", false)
		_finish()
		return
	if not _planned:
		if _me() == null or _t < 2.0 or (Net.lab == "mirror_looks_client" and _t < 4.0):
			return
		_planned = true
		_make_plan()
	if _plan.is_empty():
		return
	# Each step: do it, then wait until it shows (or WAIT_MAX), so a slow (rendered, loaded) client is
	# judged on what it ends up showing, not on a fixed clock.
	var st: Array = _plan[0]
	if _step_t < 0.0:
		_step_t = _t
		_step_frames = 0
		(st[0] as Callable).call()
		return
	_step_frames += 1
	var waited := _t - _step_t
	if _step_frames < 3 or waited < 0.3:
		return
	var shown: bool = st[1] == null or (st[1] as Callable).call()
	if shown and _shown_t < 0.0:
		_shown_t = _t
	if (shown and _t - _shown_t >= 0.3) or waited >= WAIT_MAX:   # (a few more frames: the screenshot is of the settled panel)
		if st[2] != null:
			(st[2] as Callable).call()
		_plan.pop_front()
		_step_t = -1.0
		_shown_t = -1.0


func _make_plan() -> void:
	_plan.append([func():
		if game.is_server:
			game.mode.respawn(_me(), game.mode.WARDROBE + Vector3(0, 1.0, 0.3))
		_hud()._open_picker(), func(): return _t - _step_t > 1.0, null])
	for i in Looks.LIST.size():
		_plan.append([_click.bind("body", i), _settled.bind("body", i), _sample.bind("body", i)])
	for tab in WEAR:
		_plan.append([_hud()._shop.set_tab.bind(tab), null, null])
		for id in WEAR[tab]:
			var i: int = 1 + Cosmetics.in_slot(tab).find(id)   # (0 is "Nothing")
			_plan.append([_scroll_to.bind(i), null, null])   # (like the mouse wheel: Pumpkin Head is below the fold)
			_plan.append([_click.bind(tab, i), _settled.bind(tab, i), _sample.bind(tab, i)])
	_plan.append([_side_done, null, null])


func _scroll_to(i: int) -> void:
	var bs := _buttons()
	if i < bs.size():
		_hud()._shop._scroll.ensure_control_visible(bs[i])


## The pick shows everywhere it should: the body (look + skin, or the item worn), the wallet, the panel.
func _settled(tab: String, i: int) -> bool:
	var me = _me()
	if me == null or not is_instance_valid(me):
		return false
	if tab == "body":
		var id: String = Looks.LIST[i][0]
		return Looks.resolve(str(me.look), str(me.pname)) == id and _lit() == [Looks.LIST[i][1]] \
			and _skin_of(me) == ["res://models/characters/%s_%s.png" % [id, SKINS[id]]]
	var item: String = Cosmetics.in_slot(tab)[i - 1]
	return str(me.outfit.get(tab, "")) == item and str(Net.my_wallet.get("outfit", {}).get(tab, "")) == item \
		and _lit() == [Cosmetics.ITEMS[item].name]


## The grid's live buttons (the panel rebuilds it after every click: skip the ones on their way out).
func _buttons() -> Array:
	var out: Array = []
	for c in _hud()._shop._grid.get_children():
		if c is Button and not c.is_queued_for_deletion():
			out.append(c)
	return out


func _click(tab: String, i: int) -> void:
	var bs := _buttons()
	if i >= bs.size():
		_rows.append({"tab": tab, "i": i, "err": "no button"})
		return
	var b: Button = bs[i]
	var sc: ScrollContainer = _hud()._shop._scroll
	var row := {"tab": tab, "i": i, "label": str(b.text).get_slice("\n", 0), "scroll_before": sc.scroll_vertical}
	if not sc.get_global_rect().encloses(b.get_global_rect()):   # (a person can only click what they see)
		row["err"] = "button out of sight (the list moved?)"
		_rows.append(row)
		return
	# A real click: move, press, release at the button's centre (the GUI picks the control under it).
	var p: Vector2 = get_viewport().get_final_transform() * b.get_global_rect().get_center()   # (events arrive in window pixels)
	Input.warp_mouse(p)   # (with a display: the real pointer goes there too, or its own events pull the GUI's hover away)
	var mm := InputEventMouseMotion.new()
	mm.position = p
	mm.global_position = p
	Input.parse_input_event(mm)
	for down in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = down
		e.position = p
		e.global_position = p
		Input.parse_input_event(e)
	_rows.append(row)


func _sample(tab: String, i: int) -> void:
	var row: Dictionary = _rows.back()
	var me = _me()
	if me == null:
		row["err"] = "no body"
		return
	if tab == "body":
		row["want"] = Looks.LIST[i][0]
		row["want_label"] = Looks.LIST[i][1]
		row["body"] = Looks.resolve(str(me.look), str(me.pname))
		row["tex"] = _skin_of(me)
		row["want_tex"] = "res://models/characters/%s_%s.png" % [Looks.LIST[i][0], SKINS[Looks.LIST[i][0]]]
		row["sent"] = Net.local_look   # (what _set_look sent the server)
	else:
		row["want"] = Cosmetics.in_slot(tab)[i - 1]
		row["want_label"] = Cosmetics.ITEMS[row.want].name
		row["body"] = str(me.outfit.get(tab, ""))
		row["wallet"] = str(Net.my_wallet.get("outfit", {}).get(tab, ""))
	row["lit"] = _lit()
	row["scroll"] = _hud()._shop._scroll.scroll_vertical   # the list stays put under the cursor
	row["open"] = _hud()._picker.visible
	if _shots != "" and Net.lab == "mirror_looks_client":
		_shot(i, str(row.get("label", "")), tab)


## The labels of the buttons the panel shows as chosen (yellow).
func _lit() -> Array:
	var out: Array = []
	for b in _buttons():
		var t: Theme = b.theme
		if t != null and t.has_stylebox("normal", "Button"):
			var sb = t.get_stylebox("normal", "Button")
			if sb is StyleBoxFlat and (sb as StyleBoxFlat).bg_color.is_equal_approx(UI.YELLOW):
				out.append(str(b.text).get_slice("\n", 0))
	return out


## The skin texture(s) on the body's own meshes (not hats): the albedo of every surface that comes
## from models/characters/.
func _skin_of(me) -> Array:
	var out: Array = []
	if me._char == null:
		return out
	for n in me._char.find_children("*", "MeshInstance3D", true, false):
		var mi := n as MeshInstance3D
		if mi.mesh == null:
			continue
		for k in mi.mesh.get_surface_count():
			var m: Material = mi.get_active_material(k)
			if m is BaseMaterial3D and (m as BaseMaterial3D).albedo_texture != null:
				var path: String = (m as BaseMaterial3D).albedo_texture.resource_path
				if path.begins_with("res://models/characters/") and not out.has(path):
					out.append(path)
	return out


func _shot(i: int, label: String, tab: String) -> void:
	DirAccess.make_dir_recursive_absolute(_shots)
	await RenderingServer.frame_post_draw   # (this frame, panel and body as sampled)
	var img := get_viewport().get_texture().get_image()
	if img != null:
		img.save_png("%s/%s%02d_%s.png" % [_shots, "" if tab == "body" else tab + "_", i, label.to_lower().replace(" ", "_")])


func _rows_ok(rows: Array, side: String) -> bool:
	var ok := rows.size() == Looks.LIST.size() + OWNED.size()
	for r in rows:
		var good: bool = not r.has("err") and r.get("body", "?") == r.get("want", "!") and r.get("open", false) \
			and r.get("lit", []) == [r.get("label", "")] and r.get("label", "") == r.get("want_label", "!") \
			and r.get("scroll", -1) == r.get("scroll_before", -2)
		if r.tab == "body":
			good = good and r.sent == r.want and r.tex == [r.want_tex]
		else:
			good = good and r.wallet == r.want
		r["ok"] = good
		if not good:
			ok = false
			print("LAB mirror_looks %s BAD %s" % [side, JSON.stringify(r)])
	return ok


func _side_done() -> void:
	if Net.lab == "mirror_looks_client":
		_c_rows.rpc_id(1, _rows)
		return
	_check("host_rows", _rows_ok(_rows, "host"))
	var seen: Array = _server_seen.get(1, [])
	_check("host_server_stored", Looks.LIST.map(func(l): return l[0]).all(func(id): return seen.has(id)))
	_out["host"] = _rows.map(func(r): return "%s->%s %s" % [r.get("label", "?"), r.get("body", "?"), "ok" if r.get("ok") else "BAD"])
	_start_client()


func _start_client() -> void:
	game.mode.respawn(_me(), game.mode.WARDROBE + Vector3(7, 1.0, 5))   # out of the booth: the client's turn
	var args := PackedStringArray()
	if _shots == "":
		args.append("--headless")
	else:
		args.append_array(["--resolution", "1280x720"])
	args.append_array(["--fixed-fps", "60"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Mirror", "--lab=mirror_looks_client", "--no-intro"])
	if _shots != "":
		args.append("--mirror-shots=" + _shots)
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


@rpc("any_peer", "call_remote", "reliable")
func _c_rows(rows: Array) -> void:
	if not game.is_server:
		return
	var pid := multiplayer.get_remote_sender_id()
	_check("client_rows", _rows_ok(rows, "client"))
	var seen: Array = _server_seen.get(pid, [])
	var sent: Array = rows.filter(func(r): return r.tab == "body").map(func(r): return r.get("sent", ""))
	_check("client_server_stored", sent.size() == Looks.LIST.size() and sent.all(func(s): return seen.has(s)))
	_out["client"] = rows.map(func(r): return "%s->%s %s" % [r.get("label", "?"), r.get("body", "?"), "ok" if r.get("ok") else "BAD"])
	_finish()


func _check(key: String, cond: bool) -> void:
	_out[key] = cond
	if not cond:
		_ok = false


func _finish() -> void:
	if _done:
		return
	_done = true
	_out["ok"] = _ok
	print("LAB mirror_looks %s %s" % ["PASS" if _ok else "FAIL", JSON.stringify(_out)])
	for k in _kids:
		OS.kill(k)   # only our own child
	_kids.clear()
	get_tree().quit()


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)
