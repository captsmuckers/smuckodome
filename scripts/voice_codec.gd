extends RefCounted
## Voice codec: 16 kHz mono, IMA ADPCM (4 bits a sample = 8 KB/s). Plain GDScript, no GDExtension.
## One frame = FRAME samples (40 ms). Each encoded frame carries its own start state
## (predictor int16 + step index), so a lost packet never breaks the next one:
##   [pred lo, pred hi, index, 320 bytes of nibbles (low nibble first)]
##
##   var enc := VoiceCodec.new()            # one per sender (keeps state between frames)
##   var bytes := enc.encode(samples)        # PackedFloat32Array of FRAME samples in -1..1
##   var pcm := VoiceCodec.decode(bytes)     # PackedFloat32Array

const RATE := 16000
const FRAME := 640                   # 40 ms
const BYTES := 3 + FRAME / 2         # 323 bytes a frame

const STEPS := [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
	50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
	337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707,
	1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845,
	8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767]
const INDEX := [-1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8]

var _pred := 0
var _index := 0


func encode(pcm: PackedFloat32Array) -> PackedByteArray:
	var out := PackedByteArray()
	out.resize(BYTES)
	var pred := _pred
	var index := _index
	var p16 := pred & 0xFFFF
	out[0] = p16 & 0xFF
	out[1] = (p16 >> 8) & 0xFF
	out[2] = index
	var n := mini(pcm.size(), FRAME)
	for i in FRAME:
		var s := 0
		if i < n:
			s = clampi(int(pcm[i] * 32767.0), -32768, 32767)
		var step: int = STEPS[index]
		var diff := s - pred
		var code := 0
		if diff < 0:
			code = 8
			diff = -diff
		var dq := step >> 3
		if diff >= step:
			code |= 4
			diff -= step
			dq += step
		if diff >= (step >> 1):
			code |= 2
			diff -= step >> 1
			dq += step >> 1
		if diff >= (step >> 2):
			code |= 1
			dq += step >> 2
		pred = clampi(pred - dq if code & 8 else pred + dq, -32768, 32767)
		index = clampi(index + INDEX[code], 0, 88)
		var b := 3 + (i >> 1)
		if i & 1:
			out[b] = out[b] | (code << 4)
		else:
			out[b] = code
	_pred = pred
	_index = index
	return out


static func decode(data: PackedByteArray) -> PackedFloat32Array:
	var pcm := PackedFloat32Array()
	if data.size() < 3:
		return pcm
	var pred := data[0] | (data[1] << 8)
	if pred >= 32768:
		pred -= 65536
	var index := clampi(data[2], 0, 88)
	var n := mini((data.size() - 3) * 2, FRAME)
	pcm.resize(n)
	for i in n:
		var byte := data[3 + (i >> 1)]
		var code := (byte >> 4) if i & 1 else (byte & 15)
		var step: int = STEPS[index]
		var dq := step >> 3
		if code & 4:
			dq += step
		if code & 2:
			dq += step >> 1
		if code & 1:
			dq += step >> 2
		pred = clampi(pred - dq if code & 8 else pred + dq, -32768, 32767)
		index = clampi(index + INDEX[code], 0, 88)
		pcm[i] = pred / 32768.0
	return pcm


## Loudness (RMS, 0..1) of an encoded frame, from its first `n` samples only (each frame carries its
## own start state, so this is a quarter of a full decode). The server uses it for voice_level().
static func level(data: PackedByteArray, n := 160) -> float:
	if data.size() < 3:
		return 0.0
	var pred := data[0] | (data[1] << 8)
	if pred >= 32768:
		pred -= 65536
	var index := clampi(data[2], 0, 88)
	n = mini(n, (data.size() - 3) * 2)
	var s := 0.0
	for i in n:
		var byte := data[3 + (i >> 1)]
		var code := (byte >> 4) if i & 1 else (byte & 15)
		var step: int = STEPS[index]
		var dq := step >> 3
		if code & 4:
			dq += step
		if code & 2:
			dq += step >> 1
		if code & 1:
			dq += step >> 2
		pred = clampi(pred - dq if code & 8 else pred + dq, -32768, 32767)
		index = clampi(index + INDEX[code], 0, 88)
		var v := pred / 32768.0
		s += v * v
	return sqrt(s / maxi(n, 1))


## Resample stereo frames at `from_rate` to 16 kHz mono (a box filter: averages the input samples
## inside each output sample, which is a cheap low-pass against aliasing). Keeps state between calls.
class Resampler:
	var ratio := 3.0
	var _acc := 0.0
	var _n := 0
	var _pos := 0.0

	func _init(from_rate: float) -> void:
		ratio = maxf(1.0, from_rate / float(RATE))

	func push(frames: PackedVector2Array, gain: float, out: PackedFloat32Array) -> void:
		for f in frames:
			_acc += (f.x + f.y) * 0.5
			_n += 1
			_pos += 1.0
			if _pos >= ratio:
				_pos -= ratio
				out.append(clampf(_acc / _n * gain, -1.0, 1.0))
				_acc = 0.0
				_n = 0


static func rms(pcm: PackedFloat32Array) -> float:
	if pcm.is_empty():
		return 0.0
	var s := 0.0
	for v in pcm:
		s += v * v
	return sqrt(s / pcm.size())


## Test tone (lab + --voice-test-tone): a 440 Hz sine with a slow 3 Hz wobble, at 16 kHz.
static func tone(start: int, n: int, amp := 0.5) -> PackedFloat32Array:
	var out := PackedFloat32Array()
	out.resize(n)
	for i in n:
		var t := float(start + i) / RATE
		out[i] = amp * sin(TAU * 440.0 * t) * (0.75 + 0.25 * sin(TAU * 3.0 * t))
	return out
