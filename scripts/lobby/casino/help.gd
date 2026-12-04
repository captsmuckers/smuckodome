extends RefCounted
## The casino's how-to-play cards (hold {scores}, or pause > How to play), 2026-11-29, the owner: "the Help menu
## is for the lobby. It should be Casino info and then specific Info for the game i'm on." casino.gd tab_card()
## builds one card: the table you're at (its goal, its steps) with one casino line at the end, or the casino
## itself when you're not at a table. Placeholders as in scripts/intros.gd ({grab}, {use}, {jump}...).

const CASINO := {
	"title": "SMUCKO'S",
	"goal": "The basement casino. Win chips at the tables; spend them at the PRIZE COUNTER.",
	"how": [
		"Aim at a game and press {grab} to PLAY: the camera moves in and its buttons wake up. {jump} (or walking away) leaves.",
		"Earl hands out free chips once a day. The CASHIER trades Smuckbucks for chips (10 a buck) and back (20 chips a buck, above the free 1,000).",
		"Wins light up the table and your wallet (top right). EARL'S bar is on the east wall; THE REC ROOM is through the archway.",
		"Hold {scores} at a game for its rules. Stuck? {menu} > UNSTUCK.",
	],
	"tip": "Drunk karaoke on the stage carries to the whole room.",
}

## The casino line added under a table's own steps.
const FOOT := "In a game {grab} presses the button you aim at; {jump} leaves. Your chips and wins: top right."

const TABLES := {
	"roulette": {"name": "ROULETTE",
		"goal": "Bet on where the ball lands. A number pays 17:1; RED / BLACK, ODD / EVEN, 1-9 / 10-18 pay 1:1. 0 takes the even bets.",
		"how": ["Type a bet on a console's keypad (10 to 100), then press a bet button: each press puts that bet there (up to 1,000 on the table).",
			"The first bet starts a 20 s clock; once everyone with chips down has pressed SPIN NOW it's cut to 3 s.",
			"The ball drops, the stacks pay: a win lights up over the wheel."],
		"tip": "Nobody can touch the wheel or your stacks: the ball decides. Aunt Dot just runs the clock."},
	"slots": {"name": "SLOTS",
		"goal": "Line up three of a kind on the middle row. Three golden toilets win the progressive jackpot.",
		"how": ["Type a bet on the keypad (10 to 100), then press SPIN or pull the lever.",
			"PLAY takes the machine; walking away frees it.",
			"A hot dog pays 2x; the bigger the win, the louder the machine."],
		"tip": "Bet 100 to win the whole jackpot pot."},
	"spin": {"name": "THE BIG SPIN",
		"goal": "Bet on where the carnival wheel stops: 2x, 4x, 6x, GRANDMA 12x or SMUCK 24x.",
		"how": ["Type a bet (10 to 250), then press a segment button to put it there (up to 500 riding).",
			"Press SPIN once your chips are down: it spins when everyone riding has pressed it, or 8 s after the first press. The speed is random.",
			"A win pays the segment's multiple. GRANDMA also buys everyone at the wheel a drink."],
		"tip": "Blowing on the wheel does nothing. Everyone does it anyway."},
	"craps": {"name": "CRAPS",
		"goal": "Bet with the shooter (PASS) or against them (DON'T PASS). Bets go down on the come-out roll.",
		"how": ["Come-out: 7 or 11 = PASS wins; 2 or 3 = DON'T wins; 12 = PASS loses, DON'T pushes; anything else is the POINT.",
			"Point: roll it again and PASS wins; a 7 first and DON'T wins.",
			"Press ROLL to be the SHOOTER: Cousin Dale throws the dice at the back wall for you."],
		"tip": "A die that ends up leaning is NO ROLL."},
	"derby": {"name": "THE SNAIL DERBY",
		"goal": "Bet on one of 6 wind-up snails racing down the bar. Odds 2:1 to 8:1 on the tote board.",
		"how": ["Type a bet (10 to 100), then press a snail's button (up to 500 a race). Each snail's odds are on the LED by its button.",
			"The race LED counts down to post time; the camera watches the race.",
			"A win pays the snail's odds."],
		"tip": "Nobody can touch the snails: the race is the race."},
	"pachinko": {"name": "PACHINKO",
		"goal": "Shoot little steel balls into the pins. The tulips pay 5 balls; the centre pocket starts FEVER.",
		"how": ["The keypad sets how many balls a FIRE loads (1 to 40; a ball is 1 chip). Hold {grab} on FIRE to keep it going.",
			"POWER - / POWER + set the launch knob; NUDGE shakes the cabinet.",
			"FEVER: 15 s of wide-open tulips, every catch pays 15."],
		"tip": "Three nudges in 10 s = TILT. Lights out."},
	"pegdrop": {"name": "THE PEG DROP",
		"goal": "Drop a bowling ball down the 9 m peg board. The slots pay 0x 1x 3x 10x 3x 1x 0x.",
		"how": ["Type a bet (25 to 100) and pick where it goes in (DROP AT 1-5).",
			"Press DROP: the camera follows your ball down.",
			"It pays when it lands."],
		"tip": "Where you drop it doesn't change the odds. It just feels like it does."},
	"blackjack": {"name": "BLACKJACK",
		"goal": "Beat Grandma's hand without going over 21. Blackjack pays 3:2; she stands on all 17s.",
		"how": ["PLAY at a console takes that place (6 places round the table; a taken one gives you the next free one).",
			"Type a bet (10 to 250), press PLAY. The deal comes 20 s after the first bet, or once everyone has bet.",
			"HIT, STAND and DOUBLE light up when you can use them."],
		"tip": "No splits: a pair just plays as a hand."},
	"poker": {"name": "POKER",
		"goal": "No-limit Texas Hold'em against the other players. Blinds 10 / 20; no rake: the house takes nothing.",
		"how": ["PLAY at a console takes that place. Type a buy-in (200 to 2,000), press BUY IN.",
			"On your turn FOLD / CHECK / CALL / RAISE / ALL IN light up; MIN / HALF / POT / MAX set the raise.",
			"CASH OUT puts your stack back with your chips. Free chips (the daily 1,000) stay free when they change hands: they play, they don't cash."],
		"tip": "Hands start by themselves once two players have chips down."},
	"cashier": {"name": "THE CASHIER",
		"goal": "Trade Smuckbucks for chips, or chips back for Smuckbucks.",
		"how": ["Press an amount (BUY $10 to $100, or CASH OUT $5 to $50), then CONFIRM.",
			"Buying: $1 = 10 chips. Cashing out: 20 chips = $1, and only chips above the free daily 1,000 (free chips won at poker don't cash either).",
			"There's a daily limit both ways."],
		"tip": "A round trip loses half. Earl was very firm about that."},
	"cage": {"name": "PRIZE COUNTER",
		"goal": "Spend chips on wearables you can only get here.",
		"how": ["Press BUY under a prize to trade the chips for it; you put it on straight away.",
			"Once it's yours, WEAR / OFF puts it on or takes it off."],
		"tip": "Chips buy nothing else, ever."},
	"bar": {"name": "EARL'S",
		"goal": "Grandpa Earl's bar. Drinks cost chips; the BUZZ mugs on your wallet show how drunk you are.",
		"how": ["Press a drink on the rail (or just SHOUT at Earl): he slides the mug down the counter.",
			"{grab} picks it up, {use} takes a sip (3 sips a mug).",
			"Water and coffee sober you up. The BELL buys a round of SUDS for everyone at the counter."],
		"tip": "Earl cuts you off eventually. Shouting at him jumps the queue."},
	"stage": {"name": "KARAOKE",
		"goal": "Step up on the stage and your voice fills the room, with echo.",
		"how": ["Stand on the stage and talk ({talk}): everyone in the casino hears you.",
			"While someone sings, a tomato bucket fills up by the stage for the audience."],
		"tip": "Drunk karaoke is the headline act."},
	"hilo": {"name": "HI-LO",
		"goal": "Guess if the next card is HIGHER or LOWER. Every right guess grows the multiplier.",
		"how": ["Type a bet, press DEAL.",
			"Press HIGHER or LOWER (each shows what you'd hold and your chance). The same rank again is a push.",
			"CASH OUT any time; a wrong guess loses the stake."],
		"tip": "Ace is low, king is high."},
	"balloon": {"name": "BALLOON POP",
		"goal": "Cash out before the balloon pops. The multiplier climbs while it inflates.",
		"how": ["Type a bet, press PLAY: a 6 s window lets everyone in.",
			"The balloon inflates from x1.00 (x2 in about 6 s, x10 in 19 s).",
			"Press CASH OUT before it pops. Walking away cashes you out."],
		"tip": "One round in twenty pops at x1.00 straight away."},
	"keno": {"name": "KENO",
		"goal": "Pick up to 10 of the 40 numbers; 10 balls are drawn. More hits pay more.",
		"how": ["Press numbers to pick them (press again to un-pick), or QUICK PICK / CLEAR.",
			"Type a bet, press PLAY: the machine blows out 10 balls.",
			"The pay table on the cabinet shows what each number of hits pays."],
		"tip": "Walking away still pays the draw."},
	"climb": {"name": "TREEHOUSE CLIMB",
		"goal": "Climb the treehouse a board at a time. A rotten board drops you in the leaves.",
		"how": ["Pick EASY / MEDIUM / HARD, type a bet, press CLIMB.",
			"Press a BOARD button to step up a row; the multiplier climbs.",
			"CASH OUT any time after the first row; the top row cashes out for you."],
		"tip": "HARD's top row pays x243."},
	"cross": {"name": "CROSS THE STREET",
		"goal": "Hop the kid across 8 lanes of toy traffic. Every lane pays more.",
		"how": ["Type a bet, press GO.",
			"STEP hops one lane; each lane is busier and pays more.",
			"CASH OUT any time after the first lane. A car means BONK: the stake is gone."],
		"tip": "Nobody gets hurt. The ice cream truck waits on the far side."},
}


## The card for a table id ("" = the casino itself).
static func card(tid: String) -> Dictionary:
	if not TABLES.has(tid):
		var c: Dictionary = CASINO.duplicate(true)
		c["id"] = "casino"
		c["team"] = "Casino"
		return c
	var t: Dictionary = TABLES[tid]
	var how: Array = (t.how as Array).duplicate()
	how.append(FOOT)
	return {"id": "casino:" + tid, "title": "SMUCKO'S  ·  " + str(t.name), "team": "Casino", "goal": t.goal, "how": how, "tip": t.tip}
