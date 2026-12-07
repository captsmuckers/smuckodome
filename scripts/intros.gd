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
		"goal": "The yard. Mess around, then press {vote} to vote for the next game.",
		"how": [
			"Move with {move}; the camera follows. {camera} looks around, {zoom} zooms, {sprint} sprints.",
			"Walk into the MIRROR next to where you spawned and press {use} to change your look.",
			"Hop in the karts, mower or hot tub ({use}) while you wait. When everyone has voted, the winner starts in 5 s.",
			"The cellar doors by the house ({use}) lead down to SMUCKO'S casino: free chips daily, more at the CASHIER. Too wobbly? Settings > Video > Screen effects.",
		],
		"tip": "{grab} grabs, {slap} slaps. The trash cans are load-bearing comedy.",
		"team": "The yard",
	},
	"moving": {
		"goal": "RED vs BLUE movers: get the most stuff to the new houses in YOUR truck. Steal from theirs.",
		"how": [
			"LOAD (2:00): {grab} furniture from your house (or theirs, or their truck) into your truck. Heavy things need friends.",
			"Done early? Sit in your cab ({use}) and hold gas to LEAVE: they get 30 s more to load.",
			"DRIVE: the driver races to the new houses ({drive}); the crew rides in the back holding the furniture down.",
			"Paid for what's in your truck when it arrives, +$2000 for arriving first. A truck that never arrives pays half.",
		],
		"tip": "Grandma is worth a lot, and less every time you wake her up. She wakes up angry.",
		"team": "Teams",
	},
	"elevator": {
		"goal": "Be the LAST ONE ON the elevator as it falls, faster every floor.",
		"score": "Last rider on wins, over {floors}. Fall off = out; 2 pie hits put you back on (once).",
		"controls": [["{move}", "Move (the floor tips)"], ["{jump}", "Jump the low beam"], ["{slap}", "Shove / throw a pie"],
			["{grab}", "Out: pick up a pie, press DOOM"]],
		"how": [
			"It tips toward the weight and you slide downhill: crowd a side to tip a rival off, {slap} to shove them over the edge.",
			"Step off cracked and glowing tiles, {jump} the low beam, stay out of the middle when the trap door shakes.",
			"Out? {grab} a pie, {slap} throws it: 2 hits on riders and you're back on (once). Aim at a DOOM button and {grab} to send a hijink down.",
			"Ends when one rider is left. Still a crowd at G: SUDDEN DEATH, the floor falls apart until one is left.",
		],
		"tip": "If everyone runs one way, go the other: the whole floor tips them off for you.",
		"team": "Free-for-all",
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
		"goal": "RED (left) vs BLUE (right): bridge the storm drain, then get your whole team, grill and cooler to your BBQ first.",
		"how": [
			"{grab} junk from your pile and carry it to your lane: the ghost shows where it goes (green = both ends). {use} tapes it.",
			"The drain is too wide to jump and the post in the middle won't hold you: build. The grill and cooler can't be thrown, carry them.",
			"The middle wall drops for 15 s every 30 s: raid their pile, {use} on their bridge rips it. Caught on their side when it rises: sent home.",
			"At 4:00 the team with the bigger share across wins (grill and cooler: half a point each).",
		],
		"tip": "Water rises, then floods at 2:30: soggy tape lets go.",
		"team": "Teams",
		"score": "Everyone + grill + cooler across first wins. On their side when the wall rises: sent home.",
		"controls": [["{move}", "Move"], ["{grab}", "Pick up / carry junk"], ["{use}", "Tape it / rip their tape"],
			["{slap}", "Throw what you hold"], ["{jump}", "Jump"], ["{sprint}", "Sprint"]],
	},
	"fire": {
		"goal": "RED vs BLUE across the fence: burn their house, save yours.",
		"how": [
			"Aim at your MOLOTOVS crate and {grab} for bottles (hold: up to 3). {slap} lobs one where you look; look up = further.",
			"{use} by your hose takes it, hold {slap} to spray (look up for upstairs). Water knocks their throwers flat.",
			"Cats jump out of burning windows: get one into the cat lady's basket for +3%.",
			"Most house left when the clock runs out wins. A house at 0% loses on the spot.",
		],
		"tip": "Fires grow and spread: a room left burning eats the house. Hitting your own house is an OWN GOAL.",
		"team": "Teams",
		"score": "Most house left after {round_time} wins; a house at 0% loses. Your own house: OWN GOAL.",
		"controls": [["{move}", "Move"], ["{grab}", "Bottles at your crate (hold: 3)"], ["{slap}", "Lob a molotov (look up: further)"],
			["{use}", "Take / drop your hose"], ["{slap}", "Hose: spray (hold)"], ["{grab}", "Carry a cat to the basket"]],
	},
	"tug": {
		"goal": "RED vs BLUE: pull the flag past your line.",
		"how": [
			"Hold {grab} on the rope and walk away from the middle: your legs do the pulling.",
			"{slap} = HEAVE. Hit it on the drum's BOOM, all together, for a huge yank.",
			"Each round has a clock; in its last 15 s the lines slide in, and at 0 the flag's side takes it.",
		],
		"tip": "Water balloons by your stump soak their pullers off the rope. {use} by your stump tapes the rope down.",
		"team": "Teams",
		"score": "{rounds}: flag past your line, or on your side at {round_time}. Mud halves your heaves.",
		"controls": [["{move}", "Walk away: your legs pull"], ["{grab}", "Hold the rope"], ["{slap}", "HEAVE (on the BOOM)"],
			["{slap}", "Throw a water balloon"], ["{use}", "Tape the rope (by your stump)"], ["{jump}", "Jump"]],
	},
	"siege": {
		"goal": "RED vs BLUE: knock their TOWER down to 0 HP.",
		"how": [
			"First 20 s (the catapults are locked): carry boxes, doors and planks to your tower, {use} snaps them into a hut.",
			"GUNNER: aim at MAN IT on the post and {grab}. {aim} slides the ring onto their tower, {slap} FIRES. Heavy, fast junk hurts more.",
			"Defend: {grab} as junk arrives, facing it, to catch it (specials burst in your hands). The SHOP and UPGRADES counters and the BRACE plunger are buttons too.",
			"At the bell the tower with more HP wins; equal HP is a draw.",
		],
		"tip": "Nobody crosses the fence: get over somehow and you're sent home. A trash-can lid bats incoming junk away.",
		"team": "Teams",
		"score": "Their TOWER to 0 HP wins, else more HP at the bell ({round_time}). Cross the fence: sent home.",
		"controls": [["{move}", "Move / slide the catapult ring"], ["{grab}", "Carry junk; hold to catch it"], ["{use}", "Snap it onto your tower / load"],
			["{grab}", "MAN IT: take the catapult"], ["{jump}", "Catapult: FIRE"], ["{use}", "Catapult: get off"], ["{slap}", "Knock their gunner off"]],
	},
	"lunch": {
		"goal": "Red vs Blue MOBA: take a lane's 2 towers, break their clubhouse walls, steal their LUNCH BOX and carry it to your PICNIC BLANKET.",
		"how": [
			"First 45 s: aim at a HERO LOCKER behind your clubhouse and {grab} PICK (RANDOM = +$50). Toy waves leave your TOY CHESTS every 30 s, down the MAIN ROAD and the BACK ALLEY.",
			"{slap} (hold) attacks. {rotate} {use} [R] abilities, [F] ultimate. A level gives a skill point: Ctrl + the key learns it (the signature from level 3, the ultimate at 6 / 11 / 15).",
			"Gold: allowance, toys broken near you (+25% for the last hit), KOs and assists, towers. SNACK SHACK (home only, [P]): items with recipes, actives on [1-6].",
			"TOY CHEST buttons = SENDS: toys join that lane's next wave and your allowance grows for good. [B] = go home (3 s); napping, [B] = wake up now ($).",
			"Towers shoot toys first, but switch to you if you hit a kid under them. Inner towers after the outer; walls and the roof sprinkler after a lane is BROKEN.",
		],
		"tip": "The corner by your NAP TENT heals you fast. [G] or middle click pings the spot under your crosshair for your team (bots come). Hold Alt for the mouse and tooltips. After the pick, hold {scores} for the scoreboard (this card: pause menu). Controller: LT / X / B abilities, Y ultimate (in an end-match vote the first Y agrees), LB + the button learns (LB + R3 pings), D-pad right picks an item and R3 uses it, L3 goes home (in your yard: the shop; in it, D-pad down to your items and R3 sells). No steal by the bell: more walls, then more towers, then more KOs.",
		"team": "Teams",
		"score": "Carry their LUNCH BOX to your PICNIC BLANKET. No steal by {match_time}: walls, towers, KOs.",
		"controls": [["{move}", "Move"], ["{slap}", "Attack (hold)"], ["{rotate}", "Ability 1"], ["{use}", "Ability 2"], ["[R]", "Ability 3"],
			["[F]", "Ultimate (Ctrl + key: learn)"], ["[B]", "Go home (3 s)"], ["[P]", "SNACK SHACK (at home)"]],
		"controls_pad": [["{move}", "Move"], ["{slap}", "Attack (hold)"], ["{rotate}", "Ability 1"], ["{use}", "Ability 2"], ["[B]", "Ability 3"],
			["[Y]", "Ultimate (LB + button: learn)"], ["[L3]", "Go home"], ["[D-pad right]", "Pick an item (R3: use)"]],
	},
	"tltw": {
		"goal": "Red vs Blue, to the last team standing: every player owns a BACKYARD. Pests that reach your patio knock over your team's FLAMINGOS. Out of flamingos = you lose.",
		"how": [
			"First pick a BUILDER RACE on the race card (A / D or arrows, Enter or click; controller D-pad, A; R / Y = random): BACKYARD, GREEN THUMB, GARAGE, KITCHEN or POOL PARTY. Each has its own towers, damage types, specials and branches.",
			"The mouse is free here, RTS style. Pick a tower on the command card (bottom right, or keys 1-5): its ghost follows the cursor. Click a square of any yard on your team to build it (Shift+click keeps building, right click cancels).",
			"Pests walk the shortest way round your stuff: build a MAZE. The ghost turns red where a tower would close the path. Click a tower to select it: the card upgrades it (anyone on the team) or sells it (yours only). At level 3 it can become one of two level-4 towers if you RESEARCH it (the card's 6th button).",
			"The bottom row SENDS pests (keys 7-0, -) into the enemy yard across from the yard you stand in. Costs gold now, raises your INCOME (every 12 s) for good. Each send has a STOCK (the corner number) that refills; a pest that gets in stands one of YOUR team's flamingos back up. The last button opens the HOA BOARD: team buys everyone chips in for.",
			"Send TIERS: the I / II / III tabs on the card (or `) switch the sends. Tier II opens at 7:00, tier III at 10:00: bigger pests, more income. No clock: BLOCK PARTY from 14:00, and from 20:00 the waves bring big pests that get tougher every minute.",
			"Hover anything (a tower, a pest, a button, the minimap) for what it is. Mouse wheel zooms, middle-drag turns the view, the screen edges pan, F1 comes back. {move} still walks your kid; {slap} smacks pests in your yards.",
		],
		"tip": "Controller: the right stick moves the cursor (push it against a screen edge to pan), {grab} clicks, {slap} cancels; D-pad left/right walks the card, {use} presses it, LB switches send tier, D-pad up/down zooms, R-stick click comes back. Warcraft 3 grid hotkeys (QWER / ASDF / ZXCV): Settings > Controls. Drones fly over your maze: only towers marked air reach them (BACKYARD: hoses and sprinklers). Water shorts metal, fire roasts fur, impact cracks gnomes.",
		"team": "Teams",
		"score": "Last team with FLAMINGOS standing wins. Every pest that reaches a patio knocks one over.",
		"controls": [["[LMB]", "Build / select (Shift: keep going)"], ["[RMB]", "Cancel"], ["[1-5]", "Pick a tower"],
			["[7-0] [-]", "Send pests"], ["[`]", "Send tier I / II / III"], ["[Wheel]", "Zoom"], ["[F1]", "Back to your yard"],
			["{move}", "Walk your kid"]],
		"controls_pad": [["[R-stick]", "Move the cursor (edge: pan)"], ["{grab}", "Click"], ["{slap}", "Cancel"],
			["[D-pad ◀ ▶]", "Walk the card"], ["{use}", "Press the card"], ["{sprint}", "Send tier"], ["[D-pad ▲ ▼]", "Zoom"],
			["[R3]", "Back to your yard"]],
	},
	"ltw": {
		"goal": "Every player owns a backyard. Pests walk in your GATE and try to get in your BACK DOOR. Last yard standing wins.",
		"how": [
			"First pick a BUILDER RACE on the race card (A / D or arrows, Enter or click; controller D-pad, A; R / Y = random): BACKYARD, GREEN THUMB, GARAGE, KITCHEN or POOL PARTY. Each has its own five gadgets, damage types, specials and branches.",
			"The mouse is free here, RTS style. Pick a gadget on the command card (bottom right, or keys 1-5): its ghost follows the cursor. Click your lawn to build it (Shift+click keeps building, right click cancels).",
			"Gadgets block the lawn: build a MAZE so pests walk past more of them. The ghost turns red where a gadget would close the path (the white dots show it).",
			"Click one of your gadgets to select it: the card upgrades it in place or sells it (75%). At level 3 it can become one of two level-4 gadgets once you RESEARCH it (the card's 6th button: gold + 20 s).",
			"The bottom row SENDS pests (keys 7-=) to the NEXT yard: gold now, INCOME forever (every 12 s). Each send has a STOCK (the corner number) that refills over time. A pest that gets in STEALS its lives for its sender.",
			"Send TIERS: the I / II / III tabs on the card (or `) switch the bottom row. Tier II opens at 7:00, tier III at 10:00: bigger pests, more income. Late gold is for sending: spend it and knock yards out. No clock: RUSH HOUR from 13:00 grows every wave, and from 20:00 pests double their HP every 5 minutes.",
			"Damage types vs armour: water shorts metal, impact cracks ceramic, fire roasts fur, zap fries metal and fur, toxic eats fur and plain (not ceramic). Hover anything (a gadget, a pest, a button, the minimap) for what it is. Wheel zooms, middle-drag turns, the screen edges pan, F1 comes back.",
		],
		"tip": "Controller: the right stick moves the cursor (push it against a screen edge to pan), {grab} clicks, {slap} cancels; D-pad left/right walks the card, {use} presses it, LB switches send tier, D-pad up/down zooms, R-stick click comes back. Warcraft 3 hotkeys (a 4x3 card on QWER / ASDF / ZXCV): Settings > Controls. If your attacker is knocked out and the next one is richer, you get the difference as gold.",
		"team": "Free-for-all",
		"score": "Last yard standing wins. A pest that gets in your BACK DOOR steals your lives for its sender.",
		"controls": [["[LMB]", "Build / select (Shift: keep going)"], ["[RMB]", "Cancel"], ["[1-5]", "Pick a gadget"],
			["[7 - =]", "Send pests"], ["[`]", "Send tier I / II / III"], ["[Wheel]", "Zoom"], ["[F1]", "Back to your yard"],
			["{move}", "Walk your kid"]],
		"controls_pad": [["[R-stick]", "Move the cursor (edge: pan)"], ["{grab}", "Click"], ["{slap}", "Cancel"],
			["[D-pad ◀ ▶]", "Walk the card"], ["{use}", "Press the card"], ["{sprint}", "Send tier"], ["[D-pad ▲ ▼]", "Zoom"],
			["[R3]", "Back to your yard"]],
	},
	"kart": {
		"goal": "Race round the neighbourhood in a go-kart: the best-placed human across the line wins (alone with the CPU neighbours, only 1st place counts).",
		"how": [
			"{drive}. Grass is slow; the shortcuts and the orange arrow pads aren't.",
			"Hop into a turn with {sprint} or {jump} and hold it to DRIFT: blue, orange, purple sparks. Let go for a boost.",
			"Floor it just as the 1 shows for a rocket start (too early floods it). Tuck in behind a kart to slipstream.",
			"Drive through a YARD SALE box for an item, {slap} to use it. The further back you are, the better the item.",
		],
		"tip": "Ends 30 s after the first human finishes, or when the clock runs out: then the furthest along wins.",
		"team": "Free-for-all",
		"score": "Best-placed human after {laps} wins. Fall off and you're back at the last checkpoint.",
		"controls": [["{drive}", "Gas / brake / steer"], ["{grab}", "Full gas (rev on the grid)"], ["{sprint}", "Drift (hold), let go: boost"],
			["{jump}", "Drift too"], ["{slap}", "Use your item"]],
		"controls_pad": [["{drive}", "Gas / brake / steer"], ["{sprint}", "Drift (hold), let go: boost"], ["{jump}", "Drift too"],
			["{slap}", "Use your item"]],
	},
	"paintball": {
		"goal": "Red vs Blue, round by round: paint the whole other team out (and every round, something goes wrong).",
		"how": [
			"{grab} fires, {slap} or {rotate} aims down the sights, {reload} reloads, {crouch} crouches (sprint + crouch slides).",
			"100 paint health, back after 4.5 s without a hit. More paint: hold {grab} on your base's PAINT BUCKET, or grab a jug.",
			"Out? Up on the deck: {grab} a water balloon, {slap} to throw. It heals your team and flattens theirs.",
		],
		"tip": "Clock out with both teams standing: OVERTIME, everyone's paint drips away for 20 s, then the most damage dealt wins the round.",
		"team": "Teams",
		"score": "{rounds}: paint their whole team out. Clock runs out: OVERTIME, then most damage wins.",
		"controls": [["{move}", "Move"], ["{grab}", "Fire"], ["{slap}", "Aim down sights"], ["{reload}", "Reload"],
			["{crouch}", "Crouch (sprinting: slide)"], ["{sprint}", "Sprint"], ["{jump}", "Jump"], ["{slap}", "Out, on the deck: throw a balloon"]],
	},

}
