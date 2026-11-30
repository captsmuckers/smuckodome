extends RefCounted
## How-to-play cards shown before each round (and from the pause menu).
## {grab} {slap} {use} {jump} {sprint} {vote} become the player's own buttons; {drive} the driving controls.

const Registry = preload("res://scripts/registry.gd")


## The card for a mode: built-ins below, add-on games from their META.card (games/<id>/game.gd).
static func card(id: String) -> Dictionary:
	if CARDS.has(id):
		return CARDS[id]
	var m := Registry.meta(id)
	return m.get("card", {})


static func has_card(id: String) -> bool:
	return not card(id).is_empty()


const CARDS := {
	"lobby": {
		"goal": "The backyard. Mess around, then press {vote} to vote for the next game.",
		"how": [
			"Move with {move}; the camera follows. {camera} looks around, {zoom} zooms, {sprint} sprints.",
			"Walk into the MIRROR next to where you spawned and press {use} to change your look.",
			"Hop in the karts, mower or hot tub ({use}) while you wait. When everyone has voted, the winner starts in 5 s.",
			"The cellar doors by the house ({use}) lead down to SMUCKO'S casino: free chips daily, more at the CASHIER. Too wobbly? Settings > Video > Screen effects.",
		],
		"tip": "{grab} grabs, {slap} slaps. The trash cans are load-bearing comedy.",
		"team": "Lobby",
	},
	"moving": {
		"goal": "Red vs Blue movers: load your truck, then race it across town. Paid for what's still in the back.",
		"how": [
			"LOAD: carry everything from your two-story house into your truck ({grab}). Pivot the couch through the doors together.",
			"DRIVE: your driver races to the new houses ({drive}). Crew: ride in the back and hold the furniture down!",
			"Done early? Sit in the driver's seat and hold gas to LEAVE: the other team gets 30 s more to load.",
			"First truck to arrive gets $2000. Grandma is worth a lot, and less every time you wake her up.",
		],
		"tip": "The other team's house (and truck) is right across the street. Their stuff counts if it's in YOUR truck.",
		"team": "Teams",
	},
	"elevator": {
		"goal": "Ride the open elevator down 10 floors to G without falling off. Everyone still on at G wins.",
		"how": [
			"It tilts toward the weight and you slide downhill. Keep the RED DOT on the floor inside the GREEN ring: spread out!",
			"The first floor is a safety demo: watch the crash-test dummy. Then something goes wrong every floor.",
			"Cracked tiles drop: step off them. Low beam: {jump}. Glowing tiles: get off. Trap door: leave the middle.",
			"The last floor is a free fall. Be on a tile when it slams.",
			"Fell off? Pies on the balcony ({grab}, aim, {slap}): 2 hits on riders and you're back on, once. {use} on a DOOM button sends a hijink down.",
		],
		"tip": "If the crowd runs one way, go the other way: you're the counterweight.",
		"team": "Co-op",
	},
	"bombs": {
		"goal": "Bombs are falling on a birthday party. Throw them in the POOL before they blow up. Keep the PARTY meter (top of the screen) above zero for 2 minutes.",
		"how": [
			"Red rings show where bombs will land. Hold {grab} to pick one up, {slap} throws it where you look (look up to lob farther).",
			"Don't hold on: after 2 s it burns your hands. Every bomb that goes off on the deck drains the PARTY; dunks refill it.",
			"New bombs and party guests show up as the clock runs. A big message tells you what each one does.",
		],
		"tip": "Throwing from far away and landing it in the pool is a SWISH: extra party.",
		"team": "Co-op",
	},
	"derby": {
		"goal": "Last cart rolling wins. Knock everyone off the garage roof.",
		"how": [
			"{drive}, {jump} boost, {slap} ram. Big crashes throw you out: {use} to hop back in.",
			"Drive through a ? crate for a power-up, fire it with {sprint}: OIL SLICK, ROCKET, SHOCKWAVE or PIE CANNON.",
			"The edge crumbles away (yellow slabs are about to go), the lift rises and drops, and Security never brakes.",
			"ONE life: off the roof and you're out for the round (throw pies from the balcony). Last cart rolling wins the round. Best of 3.",
		],
		"tip": "Mowers are heavier. Rockets are heavier still.",
		"team": "Free-for-all",
	},
	"hottub": {
		"goal": "RED tub vs BLUE tub, side by side down the hill. First tub to the bottom wins the run. Best of 3. A different course every match: MAPLE HILL, STORM DRAIN or THE BACK NINE.",
		"how": [
			"Your hat and your tub are your team's colour. One of you is the DRIVER: {drive}, {jump} boost, {slap} rams the other tub.",
			"Everyone else is CREW: tap {grab} to PADDLE when the bar hits STROKE. The whole crew on the same beat = a huge surge.",
			"Thrown out? You climb back into your tub after 2 s. The driver changes every run.",
		],
		"tip": "STORM DRAIN: the RAMP or the PIPE, your call. BACK NINE: stay out of the sand, the pond and the rough. {slap} as crew shoves a crewmate overboard.",
		"team": "Teams",
	},
	"bridge": {
		"goal": "RED (left half) vs BLUE (right half): bridge the storm drain, then get your whole team, grill and cooler to your BBQ first.",
		"how": [
			"Grab junk from YOUR pile ({grab}) and carry it to your lane. A ghost shows where it goes: green = both ends, solid.",
			"{use} tapes it down. Yellow (one end) snaps when someone stands on it. The water keeps rising.",
			"A wall splits the yard. Every 30 s it drops for 15 s: raid their pile or rip their bridge. Still on their side when it comes back up? Sent home.",
		],
		"tip": "Wall down: grab THEIR bridge + {use} rips the tape, then {slap} chucks it in the drain.",
		"team": "Teams",
	},
	"fire": {
		"goal": "FIRE WARS. RED vs BLUE across the fence: burn their house, save yours. Most house left after 2 min wins.",
		"how": [
			"Walk past your MOLOTOVS crate to stock up (3). {slap} throws one where the camera looks: look up = further. The ring shows where it lands.",
			"Your house on fire? {use} next to your HOSE takes it. Hold {slap} to spray (look up for upstairs). {use} puts it down.",
			"Each house has 100%. Every burning room drains it, and fires spread. Hit 0% and you lose on the spot.",
		],
		"tip": "Water goes through the fence: hose their throwers flat and their bottles smash at their feet. Cats from burning windows -> cat lady = +5%.",
		"team": "Teams",
	},
	"tug": {
		"goal": "Red vs Blue: pull the flag past your line. Best of 3.",
		"how": [
			"Hold {grab} on the rope and walk away from the middle. Your legs do the pulling.",
			"{slap} = HEAVE. Time it to the drum's BOOM (bar at the top). The whole team on the same BOOM = huge.",
			"Water balloons by your stump: let go, grab one, {slap} to throw. A soaked player drops the rope.",
			"{use} next to your stump tapes the rope down; next to theirs, rips their tape. Final round: tow trucks.",
		],
		"tip": "Don't get dragged into the mud: no footing there. {jump} just jumps.",
		"team": "Teams",
	},
	"siege": {
		"goal": "Red vs Blue: knock their TOWER down to 0 HP (or have more HP left at the bell).",
		"how": [
			"First 20 s: build a hut round your tower. Carry a box, door or plank to it and press {use}: it snaps on.",
			"Be the GUNNER: aim at MAN IT on the post and click ({grab}), {aim} slides the ring onto their tower, {jump} FIRES. Heavy, fast junk hurts more.",
			"SHOP counter: click BUY for one special shot each. UPGRADES counter: brick patch, quick reload, spiked junk (whole round).",
			"The BRACE plunger by your tower: every hut piece back to full strength (40 s cooldown).",
		],
		"tip": "Hold {grab} as junk lands on you to catch it. Nobody crosses the fence: get over somehow and you're sent home.",
		"team": "Teams",
	},
	"lunch": {
		"goal": "Red vs Blue, 15-20 min: break into their clubhouse, steal their LUNCH BOX and carry it to your PICNIC BLANKET.",
		"how": [
			"First 40 s: walk to your TOY STORE (behind your clubhouse) and press {use} on a toy box pad. It becomes your factory. Another pad later = switch (keeps your tier).",
			"Your factory sends toys down the MAIN ROAD and the BACK ALLEY. {use} on its UPGRADE pad = better toys (teammates can chip in).",
			"Allowance every 10 s: 70% your wallet, 30% the team pot. SEND pad = toys now + more allowance forever. The pot buys towers, walls, armor, vitamins, mercs, or SPLIT THE POT.",
			"{slap} toys and kids for batteries (walk over them). Bots fill empty slots; they're weaker, and worth more.",
			"Toys break walls; only a kid can grab the lunch ({grab}). It's heavy, and a slap drops it. Carry fallen walls back to the gap: they snap in.",
		],
		"tip": "No steal by the bell? The clubhouse with more walls standing wins. Touch your own dropped lunch to send it home.",
		"team": "Teams",
	},
	"tltw": {
		"goal": "Red vs Blue, about 12 min: every player owns a BACKYARD. Pests that reach your patio knock over your team's FLAMINGOS. Out of flamingos = you lose.",
		"how": [
			"The mouse is free here, RTS style. Pick a tower on the command card (bottom right, or keys 1-4): its ghost follows the cursor. Click a square of any yard on your team to build it (Shift+click keeps building, right click cancels).",
			"Pests walk the shortest way round your stuff: build a MAZE. The ghost turns red where a tower would close the path. Click a tower to select it: the card upgrades it (anyone on the team) or sells it (yours only).",
			"The bottom row SENDS pests (keys 7-0, -) into the enemy yard across from the yard you stand in. Costs gold now, raises your INCOME (every 12 s) for good. The last button opens the HOA BOARD: team buys everyone chips in for.",
			"Hover anything (a tower, a pest, a button, the minimap) for what it is. Mouse wheel zooms, middle-drag turns the view, the screen edges pan, F1 comes back. {move} still walks your kid; {slap} smacks pests in your yards.",
		],
		"tip": "Controller: the right stick moves the cursor, {grab} clicks, {slap} cancels; D-pad left/right walks the card and {use} presses it. Drones fly over your maze: only hoses and sprinklers reach them.",
		"team": "Teams",
	},
	"ltw": {
		"goal": "Every player owns a backyard. Pests walk in your GATE and try to get in your BACK DOOR. Last yard standing wins.",
		"how": [
			"The mouse is free here, RTS style. Pick a gadget on the command card (bottom right, or keys 1-5): its ghost follows the cursor. Click your lawn to build it (Shift+click keeps building, right click cancels).",
			"Gadgets block the lawn: build a MAZE so pests walk past more of them. The ghost turns red where a gadget would close the path (the white dots show it).",
			"Click one of your gadgets to select it: the card then upgrades it (3 levels) or sells it. The bottom row SENDS pests (keys 7-=) to the NEXT yard: gold now, INCOME forever (every 12 s).",
			"Hover anything (a gadget, a pest, a button, the minimap) for what it is. Only BALL LAUNCHERS hit drones. Mouse wheel zooms, middle-drag turns the view, the screen edges pan, F1 comes back.",
		],
		"tip": "Controller: the right stick moves the cursor, {grab} clicks, {slap} cancels; D-pad left/right walks the card and {use} presses it. Send early: income wins long games.",
		"team": "Free-for-all",
	},
	"kart": {
		"goal": "3 laps in a go-kart on one of three tracks: the cul-de-sac, the hillside park or the back alleys. First across the line wins.",
		"how": [
			"{drive}. Grass is SLOW; the shortcuts aren't (BMX trail, garage, pool deck, backyard).",
			"Hold {sprint} or {jump} while turning to DRIFT. Keep turning: blue, orange, pink sparks. Let go for a boost.",
			"YARD SALE boxes give items, {slap} to use: pies, runaway carts, sprinklers, lemonade, floaties, air horns, HOA letters...",
		],
		"tip": "The further back you are, the better the yard sale. The duck pond jump needs a boost.",
		"team": "Free-for-all",
	},
	"paintball": {
		"goal": "Red vs Blue paintball, a new map every match: the backyard, the cul-de-sac, the park, the building site, the mall lot. 100 paint health: a few hits and you're out. Best of 3 rounds.",
		"how": [
			"{grab} fires where the crosshair points, {slap} aims down the sights (zoom, tighter, slower). The crosshair opens up when you move or fire and goes red over an enemy.",
			"{reload} reloads (or it does it itself when you run dry). Refill paint at your base bucket or a paint jug. SLUGGER and SPLATTER pickups swap your marker.",
			"{crouch} crouches (steadier aim); crouch while sprinting to slide, jump mid-slide to dive. Paint health comes back after a few quiet seconds; the kiddie pool (or the duck pond) washes it off faster.",
			"Every round something goes wrong: sprinklers, a paint-stealing dog, a leaf blower, a robo-mower, a storm, supply drops.",
		],
		"tip": "Out? Lob water balloons from the deck ({grab}, then {slap}): they heal your teammates and flatten the enemy. Hold {scores} for the scoreboard.",
		"team": "Teams",
	},

}
