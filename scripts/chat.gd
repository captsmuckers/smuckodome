extends Node
## Text chat. Lives at /root/Main/Game/Chat on every peer (the dedicated server too).
## Clients send what they typed to the server; the server cleans it up (no control characters,
## MAX_LEN characters, a rate limit), stamps the real name and colour, and relays it:
## "All" goes to everyone, "Team" only to the sender's team (team matches). Join/leave lines are
## system messages. The chat box UI is scripts/ui/chat_box.gd (players' machines only).

const ChatBox = preload("res://scripts/ui/chat_box.gd")
const Mode = preload("res://scripts/modes/mode.gd")
const VoicePrefs = preload("res://scripts/voice.gd")

const MAX_LEN := 120
const RATE_N := 5          # at most this many messages...
const RATE_T := 4.0        # ...in this many seconds
const SYSTEM := 0
const ALL := 1
const TEAM := 2

var game
var box: Control = null            # chat box (null on the dedicated server / bots)
var log_lines: Array = []          # [kind, pid, name, color, text] (client: what arrived; for labs)
var _names := {}                   # server: peer -> last known name (for "left" lines)
var _sent := {}                    # server: peer -> [times]
var lab = null                     # chat/voice network labs (scripts/chat_lab.gd)


func _ready() -> void:
	if multiplayer.is_server():
		Net.player_joined.connect(func(pid):
			_names[pid] = str(Net.players.get(pid, {}).get("name", "?"))
			system("%s joined" % _names[pid]))
		Net.player_left.connect(func(pid):
			system("%s left" % _names.get(pid, "Someone"))
			_names.erase(pid)
			_sent.erase(pid))
		for pid in Net.players:
			_names[pid] = str(Net.players[pid].name)
	if not Net.dedicated and game.hud != null and not game.bot:
		box = ChatBox.new()
		box.name = "ChatBox"
		box.chat = self
		game.hud.add_child(box)
		if OS.get_cmdline_user_args().has("--chat-demo"):   # screenshots: a few lines, box open
			get_tree().create_timer(1.5).timeout.connect(_demo)
		# screenshots: --voice-settings-demo (Settings > Voice) or --settings-demo=Video|Audio|Voice|Controls|Profile
		var page := "Voice" if OS.get_cmdline_user_args().has("--voice-settings-demo") else ""
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--settings-demo="):
				page = str(a).get_slice("=", 1)
		if page != "":
			get_tree().create_timer(1.5).timeout.connect(func():
				var s = load("res://scripts/ui/settings.gd").open(game.hud)
				s._show(page))
	if Net.lab.begins_with("chat_") or Net.lab.begins_with("voice_"):
		lab = load("res://scripts/chat_lab.gd").new()
		lab.name = "Lab"
		lab.game = game
		lab.chat = self
		add_child(lab)


## Am I on a team right now? (-1 = not a team match)
func my_team() -> int:
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	return int(me.team) if me != null and is_instance_valid(me) else -1


## Client: send a line (team = only my team).
func send(text: String, team := false) -> void:
	text = clean(text)
	if text == "":
		return
	if multiplayer.is_server():
		_say(multiplayer.get_unique_id(), text, team)
	else:
		_s_say.rpc_id(1, text, team)


@rpc("any_peer", "call_remote", "reliable")
func _s_say(text: String, team: bool) -> void:
	if multiplayer.is_server():
		_say(multiplayer.get_remote_sender_id(), text, team)


## Strip control characters and bidi tricks, squash whitespace, cut to MAX_LEN.
static func clean(text: String) -> String:
	var out := ""
	for i in mini(text.length(), MAX_LEN * 4):
		var c := text.unicode_at(i)
		if c < 32 or c == 127 or (c >= 0x200B and c <= 0x200F) or (c >= 0x202A and c <= 0x202E) or (c >= 0x2066 and c <= 0x2069):
			c = 32
		out += String.chr(c)
	while out.contains("  "):
		out = out.replace("  ", " ")
	return out.strip_edges().substr(0, MAX_LEN)


func team_of_peer(pid: int) -> int:
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p) and int(p.team) >= 0:
		return int(p.team)
	if game.mode != null and game.mode.teams.has(pid):
		return int(game.mode.teams[pid])
	return -1


func color_of(pid: int) -> Color:
	var t := team_of_peer(pid)
	if t >= 0 and t < Mode.TEAM_COLORS.size():
		return Mode.TEAM_COLORS[t]
	return Net.players.get(pid, {}).get("color", Color.WHITE)


## Server.
func _say(pid: int, text: String, team: bool) -> void:
	if not Net.players.has(pid) and not Net.spectators.has(pid):
		return
	text = clean(text)
	if text == "":
		return
	var now := Time.get_ticks_msec() / 1000.0
	var times: Array = _sent.get(pid, []).filter(func(t): return now - t < RATE_T)
	if times.size() >= RATE_N:
		_deliver(pid, [SYSTEM, 0, "", Color.WHITE, "Slow down: too many messages."])
		return
	times.append(now)
	_sent[pid] = times
	var t := team_of_peer(pid)
	var kind := TEAM if team and t >= 0 else ALL
	var who: String = str(Net.players[pid].name) if Net.players.has(pid) else "%s (watching)" % str(Net.spectators[pid].get("name", "?"))
	var line := [kind, pid, who, color_of(pid), text]
	Net.log_line("[%s] %s: %s" % ["team %d" % t if kind == TEAM else "all", line[2], text])
	for to in Net.audience():   # spectators read chat too
		if kind == TEAM and team_of_peer(to) != t:
			continue
		_deliver(to, line)


## Server: a grey line for everyone ("X joined").
func system(text: String) -> void:
	if not multiplayer.is_server():
		return
	for to in Net.audience():
		_deliver(to, [SYSTEM, 0, "", Color.WHITE, text])


func _deliver(to: int, line: Array) -> void:
	if to == multiplayer.get_unique_id():
		if not Net.dedicated:
			_c_line(line[0], line[1], line[2], line[3], line[4])
	elif multiplayer.get_peers().has(to):
		_c_line.rpc_id(to, line[0], line[1], line[2], line[3], line[4])


@rpc("authority", "call_remote", "reliable")
func _c_line(kind: int, pid: int, pname: String, color: Color, text: String) -> void:
	text = clean(text)
	log_line_add([kind, pid, pname, color, text])


func log_line_add(line: Array) -> void:
	log_lines.append(line)
	if log_lines.size() > 100:
		log_lines.pop_front()
	if box != null and bool(VoicePrefs.pref("chat_on")):
		box.add_line(line)


func _demo() -> void:
	for l in [[SYSTEM, 0, "", Color.WHITE, "Bob joined"], [ALL, 2, "Ann", Mode.TEAM_COLORS[0], "who put the couch on the roof"],
			[TEAM, 3, "Bob", Mode.TEAM_COLORS[0], "go left, I'll grab the fridge"], [ALL, 4, "Cat", Mode.TEAM_COLORS[1], "[gg] already"]]:
		log_line_add(l)
	box.open(true)
	box._edit.text = "on my way"


# ------------------------------------------------------------------ labs (scripts/chat_lab.gd)

@rpc("authority", "call_remote", "reliable")
func _c_lab(cmd: String, arg: Variant) -> void:
	if lab != null:
		lab.client_cmd(cmd, arg)


@rpc("any_peer", "call_remote", "reliable")
func _s_lab(d: Dictionary) -> void:
	if lab != null and multiplayer.is_server():
		lab.server_report(multiplayer.get_remote_sender_id(), d)
