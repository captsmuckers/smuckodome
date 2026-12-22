using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>
    /// A how-to-play card (scripts/intros.gd:20-231 CARDS rows, and an add-on's META.card). The GDScript Dictionary
    /// only has the keys a card wrote: an absent key is null here ("" is a present, empty text).
    /// Controls rows are [key token, text] pairs, e.g. ("{grab}", "Hold the rope").
    /// </summary>
    public sealed record IntroCard
    {
        public string? Goal { get; init; }
        public IReadOnlyList<string>? How { get; init; }
        public string? Tip { get; init; }
        public string? Team { get; init; }
        public string? Score { get; init; }
        public IReadOnlyList<(string Key, string Text)>? Controls { get; init; }
        public IReadOnlyList<(string Key, string Text)>? ControlsPad { get; init; }

        /// <summary>The empty Dictionary <c>{}</c> (no card).</summary>
        public static readonly IntroCard Empty = new IntroCard();

        /// <summary>Godot <c>is_empty()</c> on the card Dictionary: no key at all.</summary>
        public bool IsEmpty => Goal == null && How == null && Tip == null && Team == null && Score == null
            && Controls == null && ControlsPad == null;
    }

    /// <summary>
    /// scripts/intros.gd: how-to-play cards shown before each round. Built-in cards are the CARDS table; add-on games
    /// bring theirs in META.card, which the caller passes in (Core does not see the mode registry). Card L1-34.
    /// </summary>
    public static class Intros
    {
        /// <summary>intros.gd:20 CARDS, built once in insertion order (the test checks the order).</summary>
        static readonly GdDict<string, IntroCard> _cards = BuildCards();

        /// <summary>
        /// intros.gd:20-231 CARDS: built-in id -&gt; card, in the GDScript order (lobby, moving, elevator, bombs, derby,
        /// hottub, bridge, fire, tug, siege, lunch, tltw, ltw, kart, paintball). Every string exactly as written.
        /// </summary>
        public static GdDict<string, IntroCard> Cards => _cards;

        /// <summary>
        /// intros.gd:9-13 card(id): the built-in card if CARDS has the id, else the add-on's META.card
        /// (metaCard(id); null = the registry has no such id or its META has no "card"), else IntroCard.Empty.
        /// </summary>
        public static IntroCard Card(string id, Func<string, IntroCard?> metaCard)
        {
            if (_cards.Has(id))
                return _cards[id];
            var m = metaCard(id);
            return m ?? IntroCard.Empty;
        }

        /// <summary>intros.gd:16-17 has_card: not card(id).is_empty().</summary>
        public static bool HasCard(string id, Func<string, IntroCard?> metaCard) => !Card(id, metaCard).IsEmpty;

        static GdDict<string, IntroCard> BuildCards()
        {
            var d = new GdDict<string, IntroCard>();
            d["lobby"] = new IntroCard
            {
                Goal = "The yard. Mess around, then press {vote} to vote for the next game.",
                How = new[]
                {
                    "Move with {move}; the camera follows. {camera} looks around, {zoom} zooms, {sprint} sprints.",
                    "Walk into the MIRROR next to where you spawned and press {use} to change your look.",
                    "Hop in the karts, mower or hot tub ({use}) while you wait. When everyone has voted, the winner starts in 5 s.",
                    "The cellar doors by the house ({use}) lead down to SMUCKO'S casino: free chips daily, more at the CASHIER. Too wobbly? Settings > Video > Screen effects.",
                },
                Tip = "{grab} grabs, {slap} slaps. The trash cans are load-bearing comedy.",
                Team = "The yard",
            };
            d["moving"] = new IntroCard
            {
                Goal = "RED vs BLUE movers: get the most stuff to the new houses in YOUR truck. Steal from theirs.",
                How = new[]
                {
                    "LOAD (2:00): {grab} furniture from your house (or theirs, or their truck) into your truck. Heavy things need friends.",
                    "Done early? Sit in your cab ({use}) and hold gas to LEAVE: they get 30 s more to load.",
                    "DRIVE: the driver races to the new houses ({drive}); the crew rides in the back holding the furniture down.",
                    "Paid for what's in your truck when it arrives, +$2000 for arriving first. A truck that never arrives pays half.",
                },
                Tip = "Grandma is worth a lot, and less every time you wake her up. She wakes up angry.",
                Team = "Teams",
            };
            d["elevator"] = new IntroCard
            {
                Goal = "Be the LAST ONE ON the elevator as it falls, faster every floor.",
                Score = "Last rider on wins, over {floors}. Fall off = out; 2 pie hits put you back on (once).",
                Controls = new[]
                {
                    ("{move}", "Move (the floor tips)"),
                    ("{jump}", "Jump the low beam"),
                    ("{slap}", "Shove / throw a pie"),
                    ("{grab}", "Out: pick up a pie, press DOOM"),
                },
                How = new[]
                {
                    "It tips toward the weight and you slide downhill: crowd a side to tip a rival off, {slap} to shove them over the edge.",
                    "Step off cracked and glowing tiles, {jump} the low beam, stay out of the middle when the trap door shakes.",
                    "Out? {grab} a pie, {slap} throws it: 2 hits on riders and you're back on (once). Aim at a DOOM button and {grab} to send a hijink down.",
                    "Ends when one rider is left. Still a crowd at G: SUDDEN DEATH, the floor falls apart until one is left.",
                },
                Tip = "If everyone runs one way, go the other: the whole floor tips them off for you.",
                Team = "Free-for-all",
            };
            d["bombs"] = new IntroCard
            {
                Goal = "Bombs are falling on a birthday party. Throw them in the POOL before they blow up. Keep the PARTY meter (top of the screen) above zero for 2 minutes.",
                How = new[]
                {
                    "Red rings show where bombs will land. Hold {grab} to pick one up, {slap} throws it where you look (look up to lob farther).",
                    "Don't hold on: after 2 s it burns your hands. Every bomb that goes off on the deck drains the PARTY; dunks refill it.",
                    "New bombs and party guests show up as the clock runs. A big message tells you what each one does.",
                },
                Tip = "Throwing from far away and landing it in the pool is a SWISH: extra party.",
                Team = "Co-op",
            };
            d["derby"] = new IntroCard
            {
                Goal = "Last cart rolling wins. Knock everyone off the garage roof.",
                How = new[]
                {
                    "{drive}, {jump} boost, {slap} ram. Big crashes throw you out: {use} to hop back in.",
                    "Drive through a ? crate for a power-up, fire it with {sprint}: OIL SLICK, ROCKET, SHOCKWAVE or PIE CANNON.",
                    "The edge crumbles away (yellow slabs are about to go), the lift rises and drops, and Security never brakes.",
                    "ONE life: off the roof and you're out for the round (throw pies from the balcony). Last cart rolling wins the round. Best of 3.",
                },
                Tip = "Mowers are heavier. Rockets are heavier still.",
                Team = "Free-for-all",
            };
            d["hottub"] = new IntroCard
            {
                Goal = "RED tub vs BLUE tub, side by side down the hill. First tub to the bottom wins the run. Best of 3. A different course every match: MAPLE HILL, STORM DRAIN or THE BACK NINE.",
                How = new[]
                {
                    "Your hat and your tub are your team's colour. One of you is the DRIVER: {drive}, {jump} boost, {slap} rams the other tub.",
                    "Everyone else is CREW: tap {grab} to PADDLE when the bar hits STROKE. The whole crew on the same beat = a huge surge.",
                    "Thrown out? You climb back into your tub after 2 s. The driver changes every run.",
                },
                Tip = "STORM DRAIN: the RAMP or the PIPE, your call. BACK NINE: stay out of the sand, the pond and the rough. {slap} as crew shoves a crewmate overboard.",
                Team = "Teams",
            };
            d["bridge"] = new IntroCard
            {
                Goal = "RED (left) vs BLUE (right): bridge the storm drain, then get your whole team, grill and cooler to your BBQ first.",
                How = new[]
                {
                    "{grab} junk from your pile and carry it to your lane: the ghost shows where it goes (green = both ends). {use} tapes it.",
                    "The drain is too wide to jump and the post in the middle won't hold you: build. The grill and cooler can't be thrown, carry them.",
                    "The middle wall drops for 15 s every 30 s: raid their pile, {use} on their bridge rips it. Caught on their side when it rises: sent home.",
                    "At 4:00 the team with the bigger share across wins (grill and cooler: half a point each).",
                },
                Tip = "Water rises, then floods at 2:30: soggy tape lets go.",
                Team = "Teams",
                Score = "Everyone + grill + cooler across first wins. On their side when the wall rises: sent home.",
                Controls = new[]
                {
                    ("{move}", "Move"),
                    ("{grab}", "Pick up / carry junk"),
                    ("{use}", "Tape it / rip their tape"),
                    ("{slap}", "Throw what you hold"),
                    ("{jump}", "Jump"),
                    ("{sprint}", "Sprint"),
                },
            };
            d["fire"] = new IntroCard
            {
                Goal = "RED vs BLUE across the fence: burn their house, save yours.",
                How = new[]
                {
                    "Aim at your MOLOTOVS crate and {grab} for bottles (hold: up to 3). {slap} lobs one where you look; look up = further.",
                    "{use} by your hose takes it, hold {slap} to spray (look up for upstairs). Water knocks their throwers flat.",
                    "Cats jump out of burning windows: get one into the cat lady's basket for +3%.",
                    "Most house left when the clock runs out wins. A house at 0% loses on the spot.",
                },
                Tip = "Fires grow and spread: a room left burning eats the house. Hitting your own house is an OWN GOAL.",
                Team = "Teams",
                Score = "Most house left after {round_time} wins; a house at 0% loses. Your own house: OWN GOAL.",
                Controls = new[]
                {
                    ("{move}", "Move"),
                    ("{grab}", "Bottles at your crate (hold: 3)"),
                    ("{slap}", "Lob a molotov (look up: further)"),
                    ("{use}", "Take / drop your hose"),
                    ("{slap}", "Hose: spray (hold)"),
                    ("{grab}", "Carry a cat to the basket"),
                },
            };
            d["tug"] = new IntroCard
            {
                Goal = "RED vs BLUE: pull the flag past your line.",
                How = new[]
                {
                    "Hold {grab} on the rope and walk away from the middle: your legs do the pulling.",
                    "{slap} = HEAVE. Hit it on the drum's BOOM, all together, for a huge yank.",
                    "Each round has a clock; in its last 15 s the lines slide in, and at 0 the flag's side takes it.",
                },
                Tip = "Water balloons by your stump soak their pullers off the rope. {use} by your stump tapes the rope down.",
                Team = "Teams",
                Score = "{rounds}: flag past your line, or on your side at {round_time}. Mud halves your heaves.",
                Controls = new[]
                {
                    ("{move}", "Walk away: your legs pull"),
                    ("{grab}", "Hold the rope"),
                    ("{slap}", "HEAVE (on the BOOM)"),
                    ("{slap}", "Throw a water balloon"),
                    ("{use}", "Tape the rope (by your stump)"),
                    ("{jump}", "Jump"),
                },
            };
            d["siege"] = new IntroCard
            {
                Goal = "RED vs BLUE: knock their TOWER down to 0 HP.",
                How = new[]
                {
                    "First 20 s (the catapults are locked): carry boxes, doors and planks to your tower, {use} snaps them into a hut.",
                    "GUNNER: aim at MAN IT on the post and {grab}. {aim} slides the ring onto their tower, {slap} FIRES. Heavy, fast junk hurts more.",
                    "Defend: {grab} as junk arrives, facing it, to catch it (specials burst in your hands). The SHOP and UPGRADES counters and the BRACE plunger are buttons too.",
                    "At the bell the tower with more HP wins; equal HP is a draw.",
                },
                Tip = "Nobody crosses the fence: get over somehow and you're sent home. A trash-can lid bats incoming junk away.",
                Team = "Teams",
                Score = "Their TOWER to 0 HP wins, else more HP at the bell ({round_time}). Cross the fence: sent home.",
                Controls = new[]
                {
                    ("{move}", "Move / slide the catapult ring"),
                    ("{grab}", "Carry junk; hold to catch it"),
                    ("{use}", "Snap it onto your tower / load"),
                    ("{grab}", "MAN IT: take the catapult"),
                    ("{jump}", "Catapult: FIRE"),
                    ("{use}", "Catapult: get off"),
                    ("{slap}", "Knock their gunner off"),
                },
            };
            d["lunch"] = new IntroCard
            {
                Goal = "Red vs Blue MOBA: take a lane's 2 towers, break their clubhouse walls, steal their LUNCH BOX and carry it to your PICNIC BLANKET.",
                How = new[]
                {
                    "First 45 s: aim at a HERO LOCKER behind your clubhouse and {grab} PICK (RANDOM = +$50). Toy waves leave your TOY CHESTS every 30 s, down the MAIN ROAD and the BACK ALLEY.",
                    "{slap} (hold) attacks. {rotate} {use} [R] abilities, [F] ultimate. A level gives a skill point: Ctrl + the key learns it (the signature from level 3, the ultimate at 6 / 11 / 15).",
                    "Gold: allowance, toys broken near you (+25% for the last hit), KOs and assists, towers. SNACK SHACK (home only, [P]): items with recipes, actives on [1-6].",
                    "TOY CHEST buttons = SENDS: toys join that lane's next wave and your allowance grows for good. [B] = go home (3 s); napping, [B] = wake up now ($).",
                    "Towers shoot toys first, but switch to you if you hit a kid under them. Inner towers after the outer; walls and the roof sprinkler after a lane is BROKEN.",
                },
                Tip = "The corner by your NAP TENT heals you fast. [G] or middle click pings the spot under your crosshair for your team (bots come). Hold Alt for the mouse and tooltips. After the pick, hold {scores} for the scoreboard (this card: pause menu). Controller: LT / X / B abilities, Y ultimate (in an end-match vote the first Y agrees), LB + the button learns (LB + R3 pings), D-pad right picks an item and R3 uses it, L3 goes home (in your yard: the shop; in it, D-pad down to your items and R3 sells). No steal by the bell: more walls, then more towers, then more KOs.",
                Team = "Teams",
                Score = "Carry their LUNCH BOX to your PICNIC BLANKET. No steal by {match_time}: walls, towers, KOs.",
                Controls = new[]
                {
                    ("{move}", "Move"),
                    ("{slap}", "Attack (hold)"),
                    ("{rotate}", "Ability 1"),
                    ("{use}", "Ability 2"),
                    ("[R]", "Ability 3"),
                    ("[F]", "Ultimate (Ctrl + key: learn)"),
                    ("[B]", "Go home (3 s)"),
                    ("[P]", "SNACK SHACK (at home)"),
                },
                ControlsPad = new[]
                {
                    ("{move}", "Move"),
                    ("{slap}", "Attack (hold)"),
                    ("{rotate}", "Ability 1"),
                    ("{use}", "Ability 2"),
                    ("[B]", "Ability 3"),
                    ("[Y]", "Ultimate (LB + button: learn)"),
                    ("[L3]", "Go home"),
                    ("[D-pad right]", "Pick an item (R3: use)"),
                },
            };
            d["tltw"] = new IntroCard
            {
                Goal = "Red vs Blue, to the last team standing: every player owns a BACKYARD. Pests that reach your patio knock over your team's FLAMINGOS. Out of flamingos = you lose.",
                How = new[]
                {
                    "First pick a BUILDER RACE on the race card (A / D or arrows, Enter or click; controller D-pad, A; R / Y = random): BACKYARD, GREEN THUMB, GARAGE, KITCHEN or POOL PARTY. Each has its own towers, damage types, specials and branches.",
                    "The mouse is free here, RTS style. Pick a tower on the command card (bottom right, or keys 1-5): its ghost follows the cursor. Click a square of any yard on your team to build it (Shift+click keeps building, right click cancels).",
                    "Pests walk the shortest way round your stuff: build a MAZE. The ghost turns red where a tower would close the path. Click a tower to select it: the card upgrades it (anyone on the team) or sells it (yours only). At level 3 it can become one of two level-4 towers if you RESEARCH it (the card's 6th button).",
                    "The bottom row SENDS pests (keys 7-0, -) into the enemy yard across from the yard you stand in. Costs gold now, raises your INCOME (every 12 s) for good. Each send has a STOCK (the corner number) that refills; a pest that gets in stands one of YOUR team's flamingos back up. The last button opens the HOA BOARD: team buys everyone chips in for.",
                    "Send TIERS: the I / II / III tabs on the card (or `) switch the sends. Tier II opens at 7:00, tier III at 10:00: bigger pests, more income. No clock: BLOCK PARTY from 14:00, and from 20:00 the waves bring big pests that get tougher every minute.",
                    "Hover anything (a tower, a pest, a button, the minimap) for what it is. Mouse wheel zooms, middle-drag turns the view, the screen edges pan, F1 comes back. {move} still walks your kid; {slap} smacks pests in your yards.",
                },
                Tip = "Controller: the right stick moves the cursor (push it against a screen edge to pan), {grab} clicks, {slap} cancels; D-pad left/right walks the card, {use} presses it, LB switches send tier, D-pad up/down zooms, R-stick click comes back. Warcraft 3 grid hotkeys (QWER / ASDF / ZXCV): Settings > Controls. Drones fly over your maze: only towers marked air reach them (BACKYARD: hoses and sprinklers). Water shorts metal, fire roasts fur, impact cracks gnomes.",
                Team = "Teams",
                Score = "Last team with FLAMINGOS standing wins. Every pest that reaches a patio knocks one over.",
                Controls = new[]
                {
                    ("[LMB]", "Build / select (Shift: keep going)"),
                    ("[RMB]", "Cancel"),
                    ("[1-5]", "Pick a tower"),
                    ("[7-0] [-]", "Send pests"),
                    ("[`]", "Send tier I / II / III"),
                    ("[Wheel]", "Zoom"),
                    ("[F1]", "Back to your yard"),
                    ("{move}", "Walk your kid"),
                },
                ControlsPad = new[]
                {
                    ("[R-stick]", "Move the cursor (edge: pan)"),
                    ("{grab}", "Click"),
                    ("{slap}", "Cancel"),
                    ("[D-pad ◀ ▶]", "Walk the card"),
                    ("{use}", "Press the card"),
                    ("{sprint}", "Send tier"),
                    ("[D-pad ▲ ▼]", "Zoom"),
                    ("[R3]", "Back to your yard"),
                },
            };
            d["ltw"] = new IntroCard
            {
                Goal = "Every player owns a backyard. Pests walk in your GATE and try to get in your BACK DOOR. Last yard standing wins.",
                How = new[]
                {
                    "First pick a BUILDER RACE on the race card (A / D or arrows, Enter or click; controller D-pad, A; R / Y = random): BACKYARD, GREEN THUMB, GARAGE, KITCHEN or POOL PARTY. Each has its own five gadgets, damage types, specials and branches.",
                    "The mouse is free here, RTS style. Pick a gadget on the command card (bottom right, or keys 1-5): its ghost follows the cursor. Click your lawn to build it (Shift+click keeps building, right click cancels).",
                    "Gadgets block the lawn: build a MAZE so pests walk past more of them. The ghost turns red where a gadget would close the path (the white dots show it).",
                    "Click one of your gadgets to select it: the card upgrades it in place or sells it (75%). At level 3 it can become one of two level-4 gadgets once you RESEARCH it (the card's 6th button: gold + 20 s).",
                    "The bottom row SENDS pests (keys 7-=) to the NEXT yard: gold now, INCOME forever (every 12 s). Each send has a STOCK (the corner number) that refills over time. A pest that gets in STEALS its lives for its sender.",
                    "Send TIERS: the I / II / III tabs on the card (or `) switch the bottom row. Tier II opens at 7:00, tier III at 10:00: bigger pests, more income. Late gold is for sending: spend it and knock yards out. No clock: RUSH HOUR from 13:00 grows every wave, and from 20:00 pests double their HP every 5 minutes.",
                    "Damage types vs armour: water shorts metal, impact cracks ceramic, fire roasts fur, zap fries metal and fur, toxic eats fur and plain (not ceramic). Hover anything (a gadget, a pest, a button, the minimap) for what it is. Wheel zooms, middle-drag turns, the screen edges pan, F1 comes back.",
                },
                Tip = "Controller: the right stick moves the cursor (push it against a screen edge to pan), {grab} clicks, {slap} cancels; D-pad left/right walks the card, {use} presses it, LB switches send tier, D-pad up/down zooms, R-stick click comes back. Warcraft 3 hotkeys (a 4x3 card on QWER / ASDF / ZXCV): Settings > Controls. If your attacker is knocked out and the next one is richer, you get the difference as gold.",
                Team = "Free-for-all",
                Score = "Last yard standing wins. A pest that gets in your BACK DOOR steals your lives for its sender.",
                Controls = new[]
                {
                    ("[LMB]", "Build / select (Shift: keep going)"),
                    ("[RMB]", "Cancel"),
                    ("[1-5]", "Pick a gadget"),
                    ("[7 - =]", "Send pests"),
                    ("[`]", "Send tier I / II / III"),
                    ("[Wheel]", "Zoom"),
                    ("[F1]", "Back to your yard"),
                    ("{move}", "Walk your kid"),
                },
                ControlsPad = new[]
                {
                    ("[R-stick]", "Move the cursor (edge: pan)"),
                    ("{grab}", "Click"),
                    ("{slap}", "Cancel"),
                    ("[D-pad ◀ ▶]", "Walk the card"),
                    ("{use}", "Press the card"),
                    ("{sprint}", "Send tier"),
                    ("[D-pad ▲ ▼]", "Zoom"),
                    ("[R3]", "Back to your yard"),
                },
            };
            d["kart"] = new IntroCard
            {
                Goal = "A grand prix for people who shouldn't be driving: the best-placed human across the line wins (alone with the CPU drivers, only 1st place counts).",
                How = new[]
                {
                    "{drive}. Grass is slow; the shortcuts and the orange arrow pads aren't.",
                    "Hop into a turn with {sprint} or {jump} and hold it to DRIFT: blue, orange, purple sparks. Let go for a boost.",
                    "Floor it on YELLOW for a rocket start (before the red light it floods). Tuck in behind a kart to slipstream.",
                    "Drive through a hook to snatch its weapon: red guns, orange bombs, green dirty tricks, blue speed. You carry two; the further back you are, the nastier.",
                    "{slap} fires. Pull back as you press, or look back with {look_back}, to fire behind you. Get wrecked and your weapon falls on the road for anyone.",
                },
                Tip = "Ends 30 s after the first human finishes, or when the clock runs out: then the furthest along wins.",
                Team = "Free-for-all",
                Score = "Best-placed human after {laps} wins. Fall off and you're back at the last checkpoint.",
                Controls = new[]
                {
                    ("{drive}", "Gas / brake / steer"),
                    ("{grab}", "Full gas (rev on the grid)"),
                    ("{sprint}", "Drift (hold), let go: boost"),
                    ("{jump}", "Drift too"),
                    ("{slap}", "Use your item"),
                    ("{look_back}", "Look behind (hold); fire that way"),
                },
                ControlsPad = new[]
                {
                    ("{drive}", "Gas / brake / steer"),
                    ("{sprint}", "Drift (hold), let go: boost"),
                    ("{jump}", "Drift too"),
                    ("{slap}", "Use your item"),
                    ("{look_back}", "Look behind (hold); fire that way"),
                },
            };
            d["paintball"] = new IntroCard
            {
                Goal = "Red vs Blue, round by round: paint the whole other team out (and every round, something goes wrong).",
                How = new[]
                {
                    "{grab} fires, {slap} or {rotate} aims down the sights, {reload} reloads, {crouch} crouches (sprint + crouch slides).",
                    "100 paint health, back after 4.5 s without a hit. More paint: hold {grab} on your base's PAINT BUCKET, or grab a jug.",
                    "Out? Up on the deck: {grab} a water balloon, {slap} to throw. It heals your team and flattens theirs.",
                },
                Tip = "Clock out with both teams standing: OVERTIME, everyone's paint drips away for 20 s, then the most damage dealt wins the round.",
                Team = "Teams",
                Score = "{rounds}: paint their whole team out. Out of time: OVERTIME, then most damage.",
                Controls = new[]
                {
                    ("{move}", "Move"),
                    ("{grab}", "Fire"),
                    ("{slap}", "Aim down sights"),
                    ("{reload}", "Reload"),
                    ("{crouch}", "Crouch (sprinting: slide)"),
                    ("{sprint}", "Sprint"),
                    ("{jump}", "Jump"),
                    ("{slap}", "Out, on the deck: throw a balloon"),
                },
            };
            return d;
        }
    }
}
