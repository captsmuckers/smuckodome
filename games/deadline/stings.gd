extends RefCounted
## DEADLINE: little synthesized sounds (client), so the mode carries its own CoD cues without new files in
## audio/: the round-start and round-end music stings, hit-marker ticks, the Secret Santa's music-box tune
## and THE BIG COPIER's whirr and ding. Each is made once (a few ms) and cached. Test and screenshot runs
## are muted by scripts/audio.gd (the master bus), so these are too.

const RATE := 22050

static var _cache := {}


## The named sound as a 16-bit mono AudioStreamWAV.
static func get_sound(name: String) -> AudioStreamWAV:
	if _cache.has(name):
		return _cache[name]
	var notes: Array = []   # [freq, start s, length s, amp, wave]
	var total := 1.0
	match name:
		"round_start":
			# low and ominous: a drone and a slow minor figure (D minor), a bell on top
			total = 3.6
			notes = [[73.4, 0.0, 3.4, 0.35, "organ"], [110.0, 0.0, 3.4, 0.18, "organ"],
				[146.8, 0.15, 0.7, 0.3, "bell"], [174.6, 0.85, 0.7, 0.3, "bell"], [220.0, 1.55, 0.7, 0.3, "bell"],
				[207.7, 2.25, 1.3, 0.32, "bell"], [587.3, 2.25, 1.3, 0.08, "bell"]]
		"round_end":
			# the hour's over: a falling figure that settles on an open fifth
			total = 3.2
			notes = [[293.7, 0.0, 0.5, 0.28, "bell"], [277.2, 0.45, 0.5, 0.28, "bell"], [261.6, 0.9, 0.5, 0.28, "bell"],
				[220.0, 1.35, 1.8, 0.3, "bell"], [146.8, 1.35, 1.8, 0.25, "organ"], [110.0, 1.35, 1.8, 0.22, "organ"]]
		"hit":
			total = 0.06
			notes = [[2300.0, 0.0, 0.05, 0.35, "click"]]
		"kill":
			total = 0.12
			notes = [[1500.0, 0.0, 0.06, 0.32, "click"], [2100.0, 0.04, 0.07, 0.3, "click"]]
		"head":
			total = 0.25
			notes = [[2600.0, 0.0, 0.22, 0.3, "bell"], [1300.0, 0.0, 0.05, 0.3, "click"]]
		"headhit":
			# a headshot that didn't kill: a bright metallic tink over the tick (its own cue, owner 2026-12-06)
			total = 0.18
			notes = [[3400.0, 0.0, 0.16, 0.26, "bell"], [1900.0, 0.0, 0.04, 0.3, "click"]]
		"box":
			# the Secret Santa's music box, 4 s (the roll's length)
			total = 4.0
			var tune := [659.3, 784.0, 880.0, 784.0, 659.3, 587.3, 659.3, 523.3, 587.3, 659.3, 784.0, 659.3, 587.3, 523.3, 587.3, 659.3]
			for k in tune.size():
				notes.append([tune[k] * 2.0, k * 0.24, 0.5, 0.18, "bell"])
		"copier":
			# the copier warming up and running: a rising hum, rollers clacking
			total = 4.8
			notes = [[0.0, 0.0, 4.8, 0.22, "whirr"]]
			for k in 10:
				notes.append([900.0, 0.6 + k * 0.4, 0.04, 0.18, "click"])
		"copier_done":
			# the COPY is out: a bright ding and a major chord swell (CoD's Pack-a-Punch fanfare, office-sized)
			total = 1.8
			notes = [[1046.5, 0.0, 1.2, 0.3, "bell"], [523.3, 0.1, 1.6, 0.16, "organ"], [659.3, 0.1, 1.6, 0.14, "organ"],
				[784.0, 0.1, 1.6, 0.14, "organ"], [1568.0, 0.25, 1.2, 0.12, "bell"]]
	var n := int(total * RATE)
	var buf := PackedFloat32Array()
	buf.resize(n)
	for nt in notes:
		_add(buf, float(nt[0]), float(nt[1]), float(nt[2]), float(nt[3]), str(nt[4]))
	var data := PackedByteArray()
	data.resize(n * 2)
	var peak := 0.0
	for i in n:
		peak = maxf(peak, absf(buf[i]))
	var g := 0.9 / peak if peak > 0.9 else 1.0
	for i in n:
		data.encode_s16(i * 2, clampi(int(buf[i] * g * 32767.0), -32768, 32767))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.stereo = false
	w.data = data
	_cache[name] = w
	return w


static func _add(buf: PackedFloat32Array, f: float, t0: float, len: float, amp: float, wave: String) -> void:
	var i0 := int(t0 * RATE)
	var cnt := int(len * RATE)
	var ph := 0.0
	for k in cnt:
		var i := i0 + k
		if i >= buf.size():
			break
		var t := float(k) / RATE
		var env := minf(1.0, t / 0.008)
		var s := 0.0
		match wave:
			"bell":
				env *= exp(-t * 3.2)
				s = sin(TAU * f * t) + 0.35 * sin(TAU * f * 2.76 * t) * exp(-t * 6.0)
			"organ":
				env *= minf(1.0, (len - t) / 0.4)
				s = sin(TAU * f * t) + 0.5 * sin(TAU * f * 2.0 * t) + 0.25 * sin(TAU * f * 3.0 * t)
			"click":
				env *= exp(-t * 90.0)
				s = sin(TAU * f * t) + 0.3 * (randf() * 2.0 - 1.0)
			"whirr":
				env *= minf(1.0, t / 0.6) * minf(1.0, (len - t) / 0.3)
				var fw := 70.0 + 60.0 * minf(1.0, t / 1.2)
				ph += TAU * fw / RATE
				s = sin(ph) + 0.6 * sin(ph * 2.0) + 0.15 * (randf() * 2.0 - 1.0) * (0.6 + 0.4 * sin(t * 30.0))
		buf[i] += s * env * amp
