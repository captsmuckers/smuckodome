extends RefCounted
## The casino's lasting state (2026-12-05, the casino as its own area): what must outlive the Casino node. The
## server builds SMUCKO'S only while somebody is down there and frees it a while after the last one leaves
## (scripts/lobby/casino_area.gd), so nothing that has to last may live in the scene. Here, per process (it also
## outlives the yard being rebuilt after every match), the server keeps:
##   banned   pid -> seconds before the cellar doors open again for them (86'd by Uncle Rick; the yard's
##            CasinoArea counts it down, so it runs out with the casino freed too)
##   keys     pid -> wallet key, kept after they've gone (casino.gd credit(): chips owed to a leaver)
##   hot      the High Rollers board's latest callout, and until when (unix time)
##   derby    the Snail Derby's tally (races run, wins per snail) and the next race number
##   night    the night's High Rollers rows (the file casino/chips.gd writes is the real copy; this saves a reload)
##   jackpot  the slots' progressive pot (slots.gd: read in server_start, written on every bet and win; -1 = never
##            built yet, the seed). It is the players' 3% cuts, so it must not reset when the room closes.
## Chips themselves never live here: they are in the server wallets (Net._wallets, saved to the wallet files),
## and a bet's chips sit in the Casino node's escrow only while a table holds them. casino.gd teardown() pays
## every escrow back (or settles it) before the node goes.

static var banned := {}
static var keys := {}
static var hot := ""
static var hot_until := 0.0
static var derby := {}
static var night := {}
static var jackpot := -1
static var builds := 0          # (labs) how many times the server built SMUCKO'S in this process
static var teardowns := 0       # (labs) and freed it
