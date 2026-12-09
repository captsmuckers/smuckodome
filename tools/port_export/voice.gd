extends RefCounted
## Golden cases: scripts/voice_codec.gd (C#: port/core/Net/VoiceCodec.cs, tests: port/tests/Net/VoiceCodecTests.cs).
## Samples are float32 (PackedFloat32Array); JSON writes them at full precision, so they read back exactly.

const VoiceCodec = preload("res://scripts/voice_codec.gd")
const SRC := "scripts/voice_codec.gd"


func _arr(p) -> Array:
	var out: Array = []
	for v in p:
		out.append(v)
	return out


func _signal(g: RandomNumberGenerator, kind: int, n: int, start: int) -> PackedFloat32Array:
	match kind:
		0:
			return VoiceCodec.tone(start, n, 0.5)
		1:
			return VoiceCodec.tone(start, n, 1.3)   # clips at +-1 after * 32767
		2:
			var p := PackedFloat32Array()
			p.resize(n)
			for i in n:
				p[i] = g.randf_range(-1.0, 1.0)
			return p
		3:
			var p := PackedFloat32Array()
			p.resize(n)
			for i in n:
				p[i] = g.randf_range(-0.02, 0.02)
			return p
		4:
			var p := PackedFloat32Array()
			p.resize(n)
			for i in n:
				p[i] = 1.0 if (i / 7) % 2 == 0 else -1.0   # square wave: big steps
			return p
		_:
			var p := PackedFloat32Array()
			p.resize(n)
			return p


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1616
	var items: Array

	# encode: one encoder per stream, several frames in a row (state carries over); short and empty frames too.
	items = []
	for st in 12:
		var enc := VoiceCodec.new()
		var frames: Array = []
		var outs: Array = []
		var start := 0
		for f in 4:
			var kind := (st + f) % 6
			var n: int = [640, 640, 100, 0, 640, 1000, 1][(st * 3 + f) % 7]
			var pcm := _signal(g, kind, n, start)
			start += n
			frames.append(_arr(pcm))
			outs.append(_arr(enc.encode(pcm)))
		items.append({"id": "encode stream %d" % st, "in": {"frames": frames}, "out": outs})
	w.write_case("encode", SRC, items)

	# decode + level: frames produced by the encoder, plus raw random bytes, short buffers, odd header values.
	items = []
	var datas: Array = [PackedByteArray(), PackedByteArray([1]), PackedByteArray([1, 2]), PackedByteArray([0, 0, 0]),
		PackedByteArray([255, 255, 88, 0x77]), PackedByteArray([0, 128, 200, 0xF0, 0x0F]), PackedByteArray([0xFF, 0x7F, 89, 0x88, 0x88])]
	var enc2 := VoiceCodec.new()
	for k in 10:
		datas.append(enc2.encode(_signal(g, k % 6, 640, k * 640)))
	for k in 30:
		var b := PackedByteArray()
		b.resize(g.randi_range(3, 400))
		for i in b.size():
			b[i] = g.randi_range(0, 255)
		datas.append(b)
	for k in datas.size():
		var d: PackedByteArray = datas[k]
		var n: int = [160, 0, 1, 7, 640, 2000][k % 6]
		items.append({"id": "decode#%d (%d bytes)" % [k, d.size()], "in": {"data": _arr(d), "n": n},
			"out": {"pcm": _arr(VoiceCodec.decode(d)), "level": VoiceCodec.level(d, n), "level_default": VoiceCodec.level(d)}})
	w.write_case("decode", SRC, items)

	# rms, tone.
	items = []
	for k in 40:
		var n: int = [0, 1, 5, 640, 33][k % 5]
		var start := g.randi_range(0, 100000)
		var amp: float = [0.5, 1.0, 0.0, 0.25, 2.0][k % 5]
		var t := VoiceCodec.tone(start, n, amp)
		items.append({"id": "tone#%d" % k, "in": {"start": start, "n": n, "amp": amp},
			"out": {"tone": _arr(t), "rms": VoiceCodec.rms(t)}})
	w.write_case("tone", SRC, items)

	# Resampler: rates, gains, and several pushes in a row (state carries over).
	items = []
	for k in 16:
		var rate: float = [48000.0, 44100.0, 16000.0, 8000.0, 22050.0, 96000.0, 32000.0, 47999.0][k % 8]
		var r = VoiceCodec.Resampler.new(rate)
		var pushes: Array = []
		var outs: Array = []
		for p in 3:
			var frames := PackedVector2Array()
			var cnt := g.randi_range(0, 160)
			var flat: Array = []
			for i in cnt:
				var v := Vector2(g.randf_range(-1.0, 1.0), g.randf_range(-1.0, 1.0))
				frames.append(v)
				flat.append([v.x, v.y])
			var gain: float = [1.0, 2.5, 0.5][(k + p) % 3]
			var out := PackedFloat32Array()
			out.append(0.125)   # push appends to what is already there
			r.push(frames, gain, out)
			pushes.append({"frames": flat, "gain": gain})
			outs.append(_arr(out))
		items.append({"id": "resample#%d rate=%s" % [k, rate], "in": {"rate": rate, "pushes": pushes},
			"out": {"ratio": r.ratio, "outs": outs}})
	w.write_case("resample", SRC, items)
