extends RefCounted
## Client side of the loss-proof buttons (sent every frame with the input, see game.gd `_send_local_input`):
##   pc: press counters, 4 bits each (wrap mod 16): grab | throw << 4 | use << 8 | jump << 12 | rotate << 16
##   d:  gd | td << 8: how many frames the current (or last) grab / throw press lasted, saturating at 255
## A lost or merged packet can't hide a tap any more (the counter still moved), and tap-vs-hold and the
## throw wind-up are timed here, where the button is, not on the server from jittery packets.
## Also used by the human-path labs (scripts/modes/lab.gd), so they send exactly what a real client sends.

const BITS := [2, 4, 8, 1, 96]   # grab, throw (slap), use, jump, rotate (Q / LT; brake shares LT)

var pc := [0, 0, 0, 0, 0]
var prev := 0
var gd := 0
var td := 0


## Call once per physics frame with that frame's button bits.
func step(b: int) -> void:
	for i in BITS.size():
		var m: int = BITS[i]
		if (b & m) and not (prev & m):
			pc[i] = (pc[i] + 1) & 15
			if i == 0:
				gd = 0
			elif i == 1:
				td = 0
	if b & 2:
		gd = mini(gd + 1, 255)
	if b & 4:
		td = mini(td + 1, 255)
	prev = b


func packed_pc() -> int:
	return pc[0] | (pc[1] << 4) | (pc[2] << 8) | (pc[3] << 12) | (pc[4] << 16)


func packed_d() -> int:
	return gd | (td << 8)
