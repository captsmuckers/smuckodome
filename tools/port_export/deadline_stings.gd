extends RefCounted
## Golden cases: games/deadline/stings.gd (the synthesized cues; C#: port/core/Deadline/Stings.cs, which returns the
## 16-bit samples; test: port/tests/Deadline/DeadlineStingsTests.cs). Card P4-DL-02 (for P4-DL-08).
##   sounds: every named sting (and an unknown name) with the global generator seeded first (seed(s): "click" and
##           "whirr" draw randf() per sample), out = sample count, mix rate, the sum and the sum of |s|, a position-
##           weighted checksum, the peak, and every 251st sample (s16). The C# decodes nothing: it returns short[].
## Calls the real get_sound (its static cache is cleared before each call, so each one synthesizes afresh).

const Stings = preload("res://games/deadline/stings.gd")
const SRC := "games/deadline/stings.gd"
const NAMES := ["round_start", "round_end", "hit", "kill", "head", "headhit", "box", "copier", "copier_done", "nope"]


func run(w) -> void:
	var items: Array = []
	for k in NAMES.size():
		for s in [1, 77]:
			var nm: String = NAMES[k]
			var sd: int = s * 1000 + k
			Stings._cache.clear()
			seed(sd)
			var wav: AudioStreamWAV = Stings.get_sound(nm)
			var data: PackedByteArray = wav.data
			var n := data.size() / 2
			var total := 0
			var tabs := 0
			var weighted := 0
			var peak := 0
			var picks: Array = []
			for i in n:
				var v := data.decode_s16(i * 2)
				total += v
				tabs += absi(v)
				weighted = (weighted * 31 + v + 40000) % 1000000007
				peak = maxi(peak, absi(v))
				if i % 251 == 0:
					picks.append(v)
			items.append({"id": "%s seed %d" % [nm, sd], "in": {"name": nm, "seed": sd},
				"out": {"n": n, "rate": wav.mix_rate, "sum": total, "sum_abs": tabs, "check": weighted, "peak": peak,
					"picks": picks, "after": randi()}})
	w.write_case("sounds", SRC, items)
