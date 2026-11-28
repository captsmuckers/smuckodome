extends RefCounted
## How-to-play cards shown before each round (and from the pause menu).
## {grab} {slap} {use} {jump} {sprint} {vote} become the player's own buttons; {drive} the driving controls.

const CARDS := {
	"lobby": {
		"goal": "The backyard. Mess around, then press {vote} to vote for the next game.",
		"how": [
			"Move with WASD / left stick; the camera follows. Mouse / right stick looks around, wheel / D-pad zooms, {sprint} sprints.",
			"Walk into the MIRROR next to where you spawned and press {use} to change your look.",
			"Hop in the karts, mower or hot tub ({use}) while you wait. When everyone has voted, the winner starts in 5 s.",
		],
		"tip": "{grab} grabs, {slap} slaps. The trash cans are load-bearing comedy.",
		"team": "Lobby",
	},
	"moving": {
		"goal": "Red vs Blue movers: load your truck, then race it across town. Paid for what's still in the back.",
		"how": [
			"LOAD: carry everything from your two-story house into your truck ({grab}). Pivot the couch through the doors together.",
			"DRIVE: your driver races to the new houses ({drive}). Crew: ride in the back and hold the furniture down!",
			"First truck to arrive gets a bonus. Grandma is worth a lot, and less every time you wake her up.",
		],
		"tip": "The other team's house (and truck) is right across the street. Their stuff counts if it's in YOUR truck.",
		"team": "Teams",
	},
	"elevator": {
		"goal": "Ride the open elevator all the way down without falling off.",
		"how": [
			"The floor tilts toward where everyone stands. Spread out to keep it level!",
			"Every few floors something goes wrong: bees, a piano, an earthquake...",
			"Fell off? Throw pies at the survivors from the balcony ({grab}, then aim and {slap}).",
		],
		"tip": "One person running to a railing can tip the whole group.",
		"team": "Co-op",
	},
	"bombs": {
		"goal": "Bombs are falling on a birthday party. Dunk them in the pool before they blow.",
		"how": [
			"Hold {grab} to pick up a bomb. {slap} throws it where the camera aims (look up to lob).",
			"A bomb burns your hands after a couple of seconds. Pass it along!",
			"The big MEGA BOMB near the end needs two carriers.",
		],
		"tip": "Passing a bomb to someone who isn't looking is technically teamwork.",
		"team": "Co-op",
	},
	"derby": {
		"goal": "Last cart rolling wins. Knock everyone off the roof.",
		"how": [
			"You start in a cart: W/S (RT/LT) gas and brake, A/D (stick) steer, {jump} boost, {slap} ram.",
			"Big crashes throw you out. {use} near an empty cart (or mower) to hop in.",
			"Three lives. Out of lives? Throw pies from the balcony.",
		],
		"tip": "Mowers are heavier. Heavier wins arguments.",
		"team": "Free-for-all",
	},
	"hottub": {
		"goal": "Race a hot tub on wheels down the hill. 3 heats each, your best time counts.",
		"how": [
			"The driver steers like a car ({drive}, {jump} boost). The driver changes every heat.",
			"Crew: tap {grab} to paddle. Together = much faster. Everyone still aboard at the finish takes 1.5 s off.",
			"Watch out: cars backing across the road, giant sprinklers, and bins rolling down the hill.",
		],
		"tip": "{slap} shoves a crewmate overboard. Mutiny is a valid strategy.",
		"team": "Crews",
	},
	"bridge": {
		"goal": "Build a bridge over the canal to the BBQ, then get everyone (and the grill) across.",
		"how": [
			"Hold junk against a stake, rock, or other junk and press {use} to tape it.",
			"Tape both ends! A plank taped at one end snaps when someone stands on it.",
			"The grill is heavy: carry it together. Don't forget the cooler.",
		],
		"tip": "Press {use} on taped junk to rip the tape off. Your friends will love that.",
		"team": "Co-op",
	},
	"fire": {
		"goal": "The house is on fire. Put it out and rescue the cats.",
		"how": [
			"Grab a hose ({grab}) and hold {slap} to spray where the camera aims. Two on one hose = steady.",
			"Look up to reach the upstairs windows.",
			"Cats jump out of burning windows. Catch them and bring them to the cat lady.",
		],
		"tip": "Water knocks people over. Hosing your friends is a hobby here.",
		"team": "Co-op",
	},
	"tug": {
		"goal": "Red vs Blue: pull the flag past your line. Best of 3.",
		"how": [
			"Hold {grab} on the rope and walk away from the middle.",
			"Press {jump} while holding = HEAVE. Teammates heaving on the same beat get a big bonus.",
			"{use} tapes the rope to your stump. Final round: tow trucks.",
		],
		"tip": "Slap the other team off the rope. Rip their tape off their stump.",
		"team": "Teams",
	},
	"siege": {
		"goal": "Red vs Blue: knock the other team's gnome off its birdbath. First to 3.",
		"how": [
			"First 45 s: build a fort round your gnome. Hold junk against junk + {use} to tape.",
			"Then load junk into your catapult bucket and stomp the pad together ({jump}).",
			"One stomper = short. Two in sync = on target. Three = way long.",
		],
		"tip": "Stand in the bucket yourself to get launched into their yard.",
		"team": "Teams",
	},
	"kart": {
		"goal": "3 laps round the neighbourhood in a go-kart. First across the line wins the Cul-de-sac Cup.",
		"how": [
			"W/S or RT/LT: gas / brake. A/D or the stick: steer. Grass is SLOW; the backyard shortcut isn't.",
			"Hold Shift (pad: LB) or {jump} while turning to DRIFT. Keep turning, then let go for a boost (longer = bigger).",
			"Drive through the YARD SALE boxes for an item, {slap} to use it: pies, sprinklers, gnomes, leaf blowers, coupons.",
		],
		"tip": "The further back you are, the better the yard sale. Mind Dad's minivan on Elm St.",
		"team": "Free-for-all",
	},
}
