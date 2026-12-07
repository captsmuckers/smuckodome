extends RefCounted
## RECORDS: STUB. Another agent is building the records store (personal best, server record, last match MVP
## per mode); this file only holds the API the pre-match screen calls, so the screen works before it lands.
## Replace this whole file with the real store; keep the signature.
##
## Called by the pre-match screen's MORE panel (scripts/ui/prematch_hud.gd _fill_records), on the CLIENT,
## for the mode on screen and the local peer:
##   Records.summary(mode_id: String, peer: int) -> Dictionary
## Keys it reads (each a short display string; missing or "" shows as a dash):
##   "best"    the peer's personal best in this mode     e.g. "3 WINS IN A ROW" / "1:42.3"
##   "server"  the server record for this mode           e.g. "1:38.9  ·  ANN"
##   "mvp"     last match's MVP in this mode             e.g. "BOB  ·  12 OUTS"


static func summary(_mode_id: String, _peer: int) -> Dictionary:
	return {}
