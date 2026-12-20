using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One how-to-play entry of scripts/lobby/casino/help.gd (CASINO or a TABLES row): name (CASINO's "title"),
    /// goal, steps ("how"), tip. Placeholders as in scripts/intros.gd ({grab}, {use}, {jump}...).</summary>
    public sealed record HelpTable
    {
        public string Name { get; init; } = "";
        public string Goal { get; init; } = "";
        public List<string> How { get; init; } = new List<string>();
        public string Tip { get; init; } = "";
    }

    /// <summary>The card help.gd card() returns: {"id", "title", "team", "goal", "how", "tip"}.</summary>
    public sealed record HelpCard
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public string Team { get; init; } = "";
        public string Goal { get; init; } = "";
        public List<string> How { get; init; } = new List<string>();
        public string Tip { get; init; } = "";
    }

    /// <summary>
    /// scripts/lobby/casino/help.gd: the casino's how-to-play cards (casino.gd tab_card()). The table you're at (its
    /// goal, its steps) with one casino line at the end, or the casino itself when you're not at a table.
    /// Data generated from golden/casino (help_data, help_card); checked by tests/Casino/CasinoHelpTests.cs.
    /// </summary>
    public static class Help
    {
        /// <summary>help.gd:7-17 CASINO: the casino's own card.</summary>
        public static readonly HelpTable Casino = new HelpTable
        {
            Name = "SMUCKO'S",
            Goal = "The basement casino. Win chips at the tables; spend them at the PRIZE COUNTER.",
            How = new List<string>
            {
                "Aim at a game and press {grab} to PLAY: the camera moves in and its buttons wake up. {jump} (or walking away) leaves.",
                "Lilith hands out free chips once a day. The CASHIER trades Smuckbucks for chips (10 a buck) and back (20 chips a buck, above the free 1,000).",
                "Wins light up the table and your wallet (top right). LILITH'S bar (and its cigars) is on the east wall; THE REC ROOM is through the archway; craps and the SNAIL DERBY are in THE BACK ROOM, by the stairs.",
                "Hold {scores} at a game for its rules. Stuck? {menu} > UNSTUCK.",
            },
            Tip = "Drunk karaoke on the stage carries to the whole room.",
        };

        /// <summary>help.gd:20 FOOT: the casino line added under a table's own steps.</summary>
        public const string Foot = "In a game {grab} presses the button you aim at; {jump} leaves. Your chips and wins: top right.";

        /// <summary>help.gd:22-153 TABLES, in source order (table id -&gt; card data).</summary>
        public static readonly GdDict<string, HelpTable> Tables = new GdDict<string, HelpTable>
        {
            ["roulette"] = new HelpTable
            {
                Name = "ROULETTE",
                Goal = "Bet on where the ball lands. A number pays 17:1; RED / BLACK, ODD / EVEN, 1-9 / 10-18 pay 1:1. 0 takes the even bets.",
                How = new List<string>
                {
                    "Type a bet on a console's keypad (10 to 100), then press a bet button: each press puts that bet there (up to 1,000 on the table).",
                    "The first bet starts a 20 s clock; once everyone with chips down has pressed SPIN NOW it's cut to 3 s.",
                    "The ball drops, the stacks pay: a win lights up over the wheel.",
                },
                Tip = "Nobody can touch the wheel or your stacks: the ball decides. Aunt Dot just runs the clock.",
            },
            ["slots"] = new HelpTable
            {
                Name = "SLOTS",
                Goal = "Line up three of a kind on the middle row. Three golden toilets win the progressive jackpot.",
                How = new List<string>
                {
                    "Type a bet on the keypad (10 to 100), then press SPIN or pull the lever.",
                    "PLAY takes the machine; walking away frees it.",
                    "A hot dog pays 2x; the bigger the win, the louder the machine.",
                },
                Tip = "Bet 100 to win the whole jackpot pot.",
            },
            ["spin"] = new HelpTable
            {
                Name = "THE BIG SPIN",
                Goal = "Bet on where the carnival wheel stops: 2x, 4x, 6x, GRANDMA 12x or SMUCK 24x.",
                How = new List<string>
                {
                    "Type a bet (10 to 250), then press a segment button to put it there (up to 500 riding).",
                    "Press SPIN once your chips are down: it spins when everyone riding has pressed it, or 8 s after the first press. The speed is random.",
                    "A win pays the segment's multiple. GRANDMA also buys everyone at the wheel a drink.",
                },
                Tip = "Blowing on the wheel does nothing. Everyone does it anyway.",
            },
            ["craps"] = new HelpTable
            {
                Name = "CRAPS",
                Goal = "Bet with the shooter (PASS) or against them (DON'T PASS). Bets go down on the come-out roll.",
                How = new List<string>
                {
                    "Come-out: 7 or 11 = PASS wins; 2 or 3 = DON'T wins; 12 = PASS loses, DON'T pushes; anything else is the POINT.",
                    "Point: roll it again and PASS wins; a 7 first and DON'T wins.",
                    "Press ROLL to be the SHOOTER: Cousin Dale throws the dice at the back wall for you.",
                },
                Tip = "A die that ends up leaning is NO ROLL.",
            },
            ["derby"] = new HelpTable
            {
                Name = "THE SNAIL DERBY",
                Goal = "Bet on one of 6 wind-up snails racing down the Back Room's track. Odds 2:1 to 8:1 on the tote board.",
                How = new List<string>
                {
                    "PLAY at one of the 4 consoles. Type a bet (10 to 100), then press a snail's button (up to 500 a race). Its odds are over the button; your chips and what they'd pay under it.",
                    "A race every minute or so: the race LED counts down to post time, then calls the race. The camera rides along with the leader.",
                    "A win pays the snail's odds plus your stake: 10 on a 4:1 snail pays 50.",
                },
                Tip = "Nobody can touch the snails: the race is the race.",
            },
            ["pachinko"] = new HelpTable
            {
                Name = "PACHINKO",
                Goal = "Shoot little steel balls into the pins. The tulips pay 5 balls; the centre pocket starts FEVER.",
                How = new List<string>
                {
                    "The keypad sets how many balls a FIRE loads (1 to 40; a ball is 1 chip). Hold {grab} on FIRE to keep it going.",
                    "POWER - / POWER + set the launch knob; NUDGE shakes the cabinet.",
                    "FEVER: 15 s of wide-open tulips, every catch pays 15.",
                },
                Tip = "Three nudges in 10 s = TILT. Lights out.",
            },
            ["pegdrop"] = new HelpTable
            {
                Name = "THE PEG DROP",
                Goal = "Drop a bowling ball down the 9 m peg board. The slots pay 0x 1x 3x 10x 3x 1x 0x.",
                How = new List<string>
                {
                    "Type a bet (25 to 100) and pick where it goes in (DROP AT 1-5).",
                    "Press DROP: the camera follows your ball down.",
                    "It pays when it lands.",
                },
                Tip = "Where you drop it doesn't change the odds. It just feels like it does.",
            },
            ["blackjack"] = new HelpTable
            {
                Name = "BLACKJACK",
                Goal = "Beat Grandma's hand without going over 21. Blackjack pays 3:2; she stands on all 17s.",
                How = new List<string>
                {
                    "PLAY at a console takes that place (6 places round the table; a taken one gives you the next free one).",
                    "Type a bet (10 to 250), press PLAY. The deal comes 20 s after the first bet, or once everyone has bet.",
                    "HIT, STAND and DOUBLE light up when you can use them.",
                },
                Tip = "No splits: a pair just plays as a hand.",
            },
            ["poker"] = new HelpTable
            {
                Name = "POKER",
                Goal = "No-limit Texas Hold'em against the other players. Blinds 10 / 20; no rake: the house takes nothing.",
                How = new List<string>
                {
                    "PLAY at a console takes that place. Type a buy-in (200 to 2,000), press BUY IN.",
                    "On your turn FOLD / CHECK / CALL / RAISE / ALL IN light up; MIN / HALF / POT / MAX set the raise.",
                    "CASH OUT puts your stack back with your chips. Free chips (the daily 1,000) stay free when they change hands: they play, they don't cash.",
                },
                Tip = "Hands start by themselves once two players have chips down.",
            },
            ["cashier"] = new HelpTable
            {
                Name = "THE CASHIER",
                Goal = "Trade Smuckbucks for chips, or chips back for Smuckbucks.",
                How = new List<string>
                {
                    "Press an amount (BUY $10 to $100, or CASH OUT $5 to $50), then CONFIRM.",
                    "Buying: $1 = 10 chips. Cashing out: 20 chips = $1, and only chips above the free daily 1,000 (free chips won at poker don't cash either).",
                    "There's a daily limit both ways.",
                },
                Tip = "A round trip loses half. Lilith was very firm about that.",
            },
            ["cage"] = new HelpTable
            {
                Name = "PRIZE COUNTER",
                Goal = "Spend chips on wearables you can only get here.",
                How = new List<string>
                {
                    "Press BUY under a prize to trade the chips for it; you put it on straight away.",
                    "Once it's yours, WEAR / OFF puts it on or takes it off.",
                },
                Tip = "Chips buy nothing else, ever.",
            },
            ["bar"] = new HelpTable
            {
                Name = BarRules.BarName,
                Goal = "Lilith's bar. Drinks cost chips; the BUZZ mugs on your wallet show how drunk you are.",
                How = new List<string>
                {
                    "Order by talking to Lilith (push-to-talk or chat at the counter): name a drink from the board on the wall. She makes it and slides it down the counter to you. You can order one more while she makes it; past that she tells you to wait.",
                    "{grab} picks it up, {use} takes a sip (3 sips a mug).",
                    "Water and coffee sober you up. The BELL buys a round of SUDS for everyone at the counter.",
                    "The HUMIDOR at the south end sells cigars (20 chips or $2): {use} with empty hands takes a puff.",
                },
                Tip = "Lilith cuts you off eventually. Shouting your order at her jumps the queue.",
            },
            ["cigar"] = new HelpTable
            {
                Name = "THE HUMIDOR",
                Goal = "A good cigar for the lounge: just for the look and the mood. It changes nothing at the tables.",
                How = new List<string>
                {
                    "Press CIGAR 20 (chips) or CIGAR $2 (Smuckbucks): it's lit and in your mouth.",
                    "It puffs by itself; {use} with empty hands (away from a game) takes a puff. It burns down in about 3 minutes.",
                    "OUT puts it out. One at a time.",
                },
                Tip = "The smoke never gets into anyone's game view.",
            },
            ["lounge"] = new HelpTable
            {
                Name = "THE LOUNGE",
                Goal = "Take a load off: Lilith's bar stools, the leather booth in THE SNUG, the club chairs by the jukebox and in THE BACK ROOM.",
                How = new List<string>
                {
                    "Aim at a seat and {grab}: you sit down. {jump} stands you up.",
                    "Seated at the bar you can still order from Lilith, pick up your drink and sip it, and smoke a cigar.",
                    "The JUKEBOX by the club chairs: {grab} it and the music moves on to another song.",
                },
                Tip = "Nobody's guarded in a lounge seat: a slap knocks you off your stool.",
            },
            ["stage"] = new HelpTable
            {
                Name = "KARAOKE",
                Goal = "Step up on the stage and your voice fills the room, with echo.",
                How = new List<string>
                {
                    "Stand on the stage and talk ({talk}): everyone in the casino hears you.",
                    "While someone sings, a tomato bucket fills up by the stage for the audience.",
                },
                Tip = "Drunk karaoke is the headline act.",
            },
            ["hilo"] = new HelpTable
            {
                Name = "HI-LO",
                Goal = "Guess if the next card is HIGHER or LOWER. Every right guess grows the multiplier.",
                How = new List<string>
                {
                    "Type a bet, press DEAL.",
                    "Press HIGHER or LOWER (each shows what you'd hold and your chance). The same rank again is a push.",
                    "CASH OUT any time; a wrong guess loses the stake.",
                },
                Tip = "Ace is low, king is high.",
            },
            ["balloon"] = new HelpTable
            {
                Name = "BALLOON POP",
                Goal = "Cash out before the balloon pops. The multiplier climbs while it inflates.",
                How = new List<string>
                {
                    "Type a bet, press PLAY: a 6 s window lets everyone in.",
                    "The balloon inflates from x1.00 (x2 in about 6 s, x10 in 19 s).",
                    "Press CASH OUT before it pops. Walking away cashes you out.",
                },
                Tip = "One round in twenty pops at x1.00 straight away.",
            },
            ["keno"] = new HelpTable
            {
                Name = "KENO",
                Goal = "Pick up to 10 of the 40 numbers; 10 balls are drawn. More hits pay more.",
                How = new List<string>
                {
                    "Press numbers to pick them (press again to un-pick), or QUICK PICK / CLEAR.",
                    "Type a bet, press PLAY: the machine blows out 10 balls.",
                    "The pay table on the cabinet shows what each number of hits pays.",
                },
                Tip = "Walking away still pays the draw.",
            },
            ["climb"] = new HelpTable
            {
                Name = "TREEHOUSE CLIMB",
                Goal = "Climb the treehouse a board at a time. A rotten board drops you in the leaves.",
                How = new List<string>
                {
                    "Pick EASY / MEDIUM / HARD, type a bet, press CLIMB.",
                    "Press a BOARD button to step up a row; the multiplier climbs.",
                    "CASH OUT any time after the first row; the top row cashes out for you.",
                },
                Tip = "HARD's top row pays x243.",
            },
            ["cross"] = new HelpTable
            {
                Name = "CROSS THE STREET",
                Goal = "Hop the kid across 8 lanes of toy traffic. Every lane pays more.",
                How = new List<string>
                {
                    "Type a bet, press GO.",
                    "STEP hops one lane; each lane is busier and pays more.",
                    "CASH OUT any time after the first lane. A car means BONK: the stake is gone.",
                },
                Tip = "Nobody gets hurt. The ice cream truck waits on the far side.",
            },
            ["pinball"] = new HelpTable
            {
                Name = "COSMIC COOKOUT",
                Goal = "Pinball, 3 balls. Your score pays by the PAYTABLE on the apron: 115,000 x1, 270,000 x2, 625,000 x3.",
                How = new List<string>
                {
                    "Press PLAY 10, 25 or 50 on the front rail. Flippers: {grab} / A / Left Shift and RMB / D / Right Shift (pad LB/LT and RB/RT).",
                    "Hold S (pad: L-stick down) to pull the plunger, let go to launch: the flashing top lane is the SKILL SHOT. W (L-stick up) nudges: 3 quick nudges = TILT.",
                    "Missions light on the lamps between the flippers; finish them to rank up. B-B-Q lanes raise the bonus x; the SKY RAMP lights LOCK; 2 locks in the GRILL = MULTIBALL, ramp JACKPOTS.",
                    "The drop targets light the KICKBACK, then EXTRA BALL. {jump} leaves (a game ends where it stands and pays its score).",
                },
                Tip = "Nobody else can touch your game: the ball is all yours.",
            },
        };


        /// <summary>help.gd:151-162 card(tid): the card for a table id (an unknown id, "" included = the casino itself).</summary>
        public static HelpCard Card(string tid)
        {
            if (!Tables.TryGetValue(tid, out var t))
            {
                return new HelpCard
                {
                    Id = "casino",
                    Title = Casino.Name,
                    Team = "Casino",
                    Goal = Casino.Goal,
                    How = new List<string>(Casino.How),
                    Tip = Casino.Tip,
                };
            }
            var how = new List<string>(t.How) { Foot };
            return new HelpCard
            {
                Id = "casino:" + tid,
                Title = "SMUCKO'S  ·  " + t.Name,
                Team = "Casino",
                Goal = t.Goal,
                How = how,
                Tip = t.Tip,
            };
        }
    }
}
