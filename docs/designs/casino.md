# SMUCKO'S: the basement casino (design only)

Status: built through M4 (2026-11-29; see DESIGN.md, lobby section, for what shipped and where it differs). Written 2026-11-28 against master `be04359`, the
`claude/lobby-toys` worktree (`scripts/lobby/yard.gd` layout) and the voice-effects work in progress
(`scripts/voice.gd` in the text+voice worktree: `EFFECTS`, `mode.voice_fx(pid)`, range boosts, `echo_zone()`).

The user's ask: a casino in the lobby with poker, blackjack, slots, roulette, craps, pachinko and more, plus
a bar where drinking makes your character drunk, which affects your vision, your voice and your movement.

---

## 0. Decisions in one screen

| Question | Recommendation |
|---|---|
| Where | **A separate interior, "Smucko's", in Grandma's basement**, reached through cellar doors on the front of the house. It is not part of the yard. |
| Currency | **Casino chips**, a separate balance. Everyone gets a **daily top-up to 1,000**. Winnings buy **casino-only cosmetics at a prize counter**, and the night's **High Rollers board pays a small, capped Smuckbucks prize**. **Changed 2026-11-28 (the owner's call): the CASHIER window** buys chips with Smuckbucks (10:1, 500 a day) and cashes chips above the free 1,000 back out (20:1, 100 a day), so you can now lose Smuckbucks here, but only ones you chose to bring in. See section 2, "The cashier". |
| Poker / Blackjack | **Keep both match games as they are.** Add a drop-in **casino blackjack table** that reuses `games/blackjack/rules.gd`. A drop-in poker table comes last (M5), reusing `games/poker/cards.gd`. Don't merge them: a match game has a clock, a winner and hijinks, while a casino table is something you idle at. |
| Games (in build order) | Bar (+ Scratchers), Slots, Roulette (walk-on layout, real ball), Craps (you throw real dice), the Big Spin wheel, the Snail Derby on the bar top, Pachinko, the Peg Drop, Blackjack, then Poker. |
| Drunk | A server-side **Buzz** meter from 0 to 100 with 4 levels. Vision effects are client-only and capped, with a Full / Reduced / Off setting. Voice uses 2 new voice effects heard by everyone. Movement gets sway, input lag, overshoot and stumbles through one small player hook. Buzz wears off by itself; water and coffee speed that up. |
| Carry into matches | **No.** Buzz resets to 0 when a match loads. The only leftover: a player who was Wasted gets hiccups (sound + a tiny hop, no control effect) for the first 20 s of the next match. |

---

## 1. Where it goes, and why

The lobby yard is already full: the lobby-toys layout runs x -32..32, z -20..28, with the grab school (NW),
kart track (W), garage (SW), toy rack, trampoline, basketball (NE) and bowling (E). A casino needs about
30 x 24 m of tables. Squeezing it into the yard would break both.

**The entrance:** a pair of slanted cellar doors (bulkhead doors) against the house, between the Hall of Fame board and the
basketball court, at about **(6, 0, -18.5)**. Above them goes a neon marquee, **SMUCKO'S**, with a flashing arrow and a
little chaser-light frame. (The orchestrator owns `lobby.gd`; the lobby-toys session should check that spot is free.)
~~Walk onto the doors and press {use}~~ (2026-12-05: no walk-on spots) Aim at the brass **SMUCKO'S handle** on the doors
and LEFT-CLICK (a world button, `scripts/world_buttons.gd`): the screen fades to black and you appear at the foot of the
basement stairs. The exit is the green **EXIT push bar** on the door at the top of the inside stairs, the same way. An
LED on the doors' frame says OPEN, or 86'D and the seconds left.

**The interior is built far away from the yard, at `CASINO = Vector3(0, 0, -160)`:**
- **Voice:** proximity voice reaches 28 m, so the casino becomes its own voice room for free. Karaoke doesn't blast
  the kart track, and a table can hear its own trash talk. An `echo_zone()` gives the room a little reverb.
- **Lighting:** the room can be moody without changing the yard. See "Look" below.
- **The camera:** the room is a **toy diorama box with an open top** (walls about 3.2 m high, no ceiling collider). The
  orbit camera never fights a ceiling, and it matches the "toy diorama" art direction. Hanging lamps on cables and a
  ceiling-fan prop hang from an invisible rig, as visual-only meshes with no collision.
- **Teardown:** like the lobby toys, the casino is a child part of the lobby (the `scripts/lobby/part.gd` pattern), so it is
  freed with the lobby when a match loads, and nothing leaks into a game.

### Its own area (as built 2026-12-05)
A PC run (RTX 5080, 12 players) had the yard at 55 FPS: of its 18,450 nodes, 16,530 were the casino's, built and drawn
(~9.7k draw calls) on every client while nobody was in it, and every return from a match rebuilt them all (a ~1.2 s
freeze). The owner: "make the casino its own separate area ... It can be offline until someone goes in there". It is
now an **on-demand sub-level in the same server room** (no second process: wallets, chat, voice and the vote stay one).
- **`scripts/lobby/casino_area.gd`** (the yard part `CasinoArea`, always there, small): the cellar doors and their
  buttons, who is where (zones), and when the `Casino` node exists.
- **Server:** builds the casino when the first player goes down, frees it 45 s after the last one left once no table
  holds chips (180 s at the latest; teardown pays back what is still held, the same rule as a match start). Its scripts
  load in the background while the yard is up and stay loaded, so a build is ~70 ms on the server.
- **Client:** builds its own casino only while the player it watches (you, or whoever you spectate) is down there,
  behind the black fade, then tells the server (`s_ready`) and gets every table's state (`on_join`). Up the stairs: the
  casino is hidden and stops at once, and is freed 1.5 s later. A yard client has ~1.9k nodes, not ~18.4k.
- **Lasting state** (`casino/store.gd`, per process): 86'd timers, the High Rollers callout and night rows, the derby
  tally, leavers' wallet keys. Chips are in the server wallets; a bet's chips are in a table's escrow only while held.
- **Chips when you leave mid-hand:** as before. Walking away from a table stands a blackjack hand and folds/cashes out a
  poker seat; a bet already riding (a spin, a race) settles into your wallet; the casino stays up while any table holds
  chips. A match start, or the empty casino closing, pays every held bet back first (`casino.gd teardown()`).
- **Interest management:** a player is in zone `casino` while inside the walls (or seated), else `yard`. Snapshots go by
  zone (`mode.gd net_zones` / `net_zone` / `peer_zone`, `game.gd _send_snapshot`); spectators get everything. Each
  client hides bodies in the other zone (they don't get updates there). The casino's RPCs go only to clients that have
  it built (`part.gd _peer_ok`). Chat is global; proximity voice already can't cross (160 m apart, 28 m range).
- **Votes and matches:** the vote menu is on the HUD and works down here; a match pulls everyone in as before; after it
  everyone is in the new yard with the casino closed. Late joiners and spectators start in the yard.
- **Labs:** `casino_area`, `casino_area_net` (`scripts/lobby/casino_area_lab.gd`), the yard's `perf_yard` / `perf_return`, and manual
  probes in `scripts/lobby/perf_area_lab.gd` (`--lab=areaprobe_yard`: a real yard client's nodes, CPU, draw calls and
  rebuild time; `--lab=areaprobe_casino`: per-frame draw calls in the casino). The older
  casino labs build the casino with the yard (`CasinoArea.prebuilt_lab()`) and stand the host in it as before.

**Votes:** the vote menu (V / Y) works from anywhere, so casino players vote as usual. When a vote locks, a **last-call
bell** rings in the casino and the bartender shouts "LAST CALL!" (one HUD line, no popup). When the match loads,
every open bet is **refunded**: chips held by a table go back to their owners first, so a lobby teardown never eats a bet.

---

## 2. The money question

### What we're protecting
Smuckbucks are earned by playing matches and spent on wearables. If a friend loses the 400 Smuckbucks they were saving
for the jetpack at a roulette wheel, they'll hate the casino and stop going in. Gambling is only fun here if
**the downside is play money and the upside is bragging rights plus a small treat.**

### The options considered
1. **Smuckbucks directly.** Rejected: losing them hurts, which is the problem above.
2. **Smuckbucks to chips one way (buy chips), chips never back.** Rejected: it's the same loss with an extra step.
3. **Free chips with a conversion cap** (for example 100 chips = 1 Smuckbuck, up to 50 a day). It works, but it turns the casino into a
   grind ("farm slots for 50 bucks"), and a grind is the opposite of fun.
4. **Free chips + a prize counter + a capped nightly leaderboard prize.** **Recommended.**

### The design
- **Casino chips** are a second balance in the same server wallet file (`chips`, `chips_day`, `chip_stats`). They are
  saved and signed exactly like coins (`Wallet.signed_copy` gains the `chips` field), so the backup/restore flow covers them.
- **The daily top-up:** the first time you walk into the casino each server day (the day resets at 06:00 server time), a
  balance below 1,000 is topped up to 1,000. A balance above 1,000 is left alone, so a big winner keeps their pile. The
  bartender slides your stack across the bar ("Morning, sunshine").
- **The pity stack:** bust out, and Grandma hands you 100 chips at most once every 10 minutes ("Don't tell your mother.").
  Going broke never locks you out of the fun for long.
- **What chips buy:**
  - **Drinks and Scratchers** at the bar (cheap: 10 to 50).
  - **The prize counter** (a wire cage by the stage with prizes on pegboards): casino-only wearables priced in chips,
    for example a green **dealer visor** (5k), **fuzzy dice necklace** (10k), **gold chain** (25k), **sequin jacket** (50k)
    and **golden toilet hat** (250k, the "you are a legend" item). They're added to `scripts/cosmetics.gd` with
    `"currency": "chips"`. They show in the mirror shop as "Prize counter only", and the mirror can still wear them.
  - **Chips can't be given to another player.** (The original design also said they can't be bought with Smuckbucks
    or turned into Smuckbucks. The owner reversed both on 2026-11-28: see "The cashier" below.)
- **The nightly High Rollers payout:** at the 06:00 reset the server pays, straight into wallet
  files whether players are online or not:
  - +40 for the biggest stack of the night, +25 for 2nd, +15 for 3rd;
  - +20 for "**DOWN BAD**", the most chips lost in one night ("chaos pays", like shame awards);
  - +15 for "**THE HOUSE THANKS YOU**", the most drinks bought.

  That's at most 115 Smuckbucks a night across the whole group, about one match's worth. The board on the casino wall shows
  the night so far (stack, biggest single win, most lost, most drinks). It needs at least 2 players who played that
  night, so nobody can farm it solo.
- **The daily stack only goes to profiles that have finished at least one match**, so a fresh profile code can't farm it.

### The cashier (the owner's call, 2026-11-28)
The owner asked for "a way to buy casino chips with smuckbucks", then "and vice versa". That knowingly reverses option 2's
rejection above: a player can now lose Smuckbucks in the casino, but only ones they walk up and hand over, with a cap.
- **Where:** a booth window on the north wall between the prize cage and the karaoke stage (`Layout.CASHIER`,
  `scripts/lobby/casino/cashier.gd`), with a teller behind brass bars and a green CASHIER sign.
- **How:** walk up and the prompt shows your Smuckbucks and chips. {use} steps up to the window (a casino seat, so the
  buttons belong to it). The picker is the menu board on the counter: BUY 10 / 25 / 50 / 100 Smuckbucks and CASH OUT
  5 / 10 / 25 / 50 Smuckbucks' worth, each with its chip amount. {grab} moves the highlight, {slap} asks "SURE?", {slap}
  again within 4 s does it. {use} steps away. A "+N chips" (or "+N Smuckbucks") pops out of the window with a ka-ching.
- **Buying:** 1 Smuckbuck = 10 chips, at most **500 Smuckbucks a day** per player. Bought chips are normal chips.
- **Cashing out:** 20 chips = 1 Smuckbuck, at most **100 Smuckbucks a day**, and **only chips above 1,000** (since
  2026-12-03, 1,000 + your `chips_gift`: free chips won at the poker table; see "Fair play" below).
  - **Why the floor:** everyone gets a free top-up to 1,000 chips every day. If those could be cashed out, every player
    could turn the free stack into 50 free Smuckbucks a day without playing. Chips above 1,000 were won or bought, so
    those can go. (Cashing out below 1,000 also wouldn't help: the next top-up only fills you back to 1,000.)
  - **Why 20:1 against 10:1:** a round trip loses half, so the cashier is never a money printer, and a big casino night
    pays at most 100 Smuckbucks a player (about the same as two matches' awards).
- **Days:** the same server day as the chips top-up (`Chips.day_id`, turning over at 06:00). The wallet file keeps
  `chips_bought` / `chips_bought_day` and `chips_cashed` / `chips_cashed_day`, and `Wallet.signed_copy` signs them, so
  a backup restore can't reset the day's caps.
- **Server authority:** every exchange goes through `cashier.exchange()` on the server (from the window's buttons, or
  the `cashier_buy` / `cashier_cash_out` RPCs). It checks the wallet (no bots or watchers), the amount (one of the
  picker's), range (at the window), a rate limit, the balance, the floor and the day's cap, then `Wallet.buy_chips` /
  `Wallet.cash_out_chips` change both balances in one step; the wallet is saved, re-signed and sent back. Anything
  refused changes nothing and is logged once. Tunables are one block at the top of `cashier.gd`.
  Lab: `./lab.sh casino_cashier`.

### Server authority and anti-cheat (all games)
- **Every outcome is made on the server:** RNG from a `RandomNumberGenerator` seeded with `Crypto.generate_random_bytes`,
  physics results read from server bodies; the pachinko and Peg Drop balls follow a deterministic sim whose outcome the
  server rolls first (clients replay the same sim to draw it).
- **Bets go through one RPC:** `casino_bet(table_id, kind, amount)`. The server checks that:
  - the table exists and is taking bets right now (in its betting window);
  - the player is in range of the table (inside its zone);
  - `kind` is a legal bet for that table and `amount` is one of the table's chip steps;
  - the total is at or below the player's balance and the table limit;
  - the player sends no more than 8 bet RPCs a second.

  Anything else is dropped silently and logged once. The chips leave your balance **at the moment you bet**, into that
  table's **escrow**; payouts come from the resolution. Teardown or a crashed table refunds the escrow.
- **Hidden information** reuses the existing no-leak rules: the blackjack hole card is never sent, and poker hole cards
  are only sent to their owner. The labs `bj_holecard` and `poker_noleak` are reused for the casino tables.
- **Physical outcomes have validity rules** (dice must be thrown and must tumble, the roulette ball must settle in a
  pocket), so you can't just place a die on a 6. (Superseded 2026-12-03 by "Fair play" below: nobody can touch anyone's game any
  more, the dice included.) Interfering was **legal and encouraged** (it's the blame engine), as long as it
  happens through physics. See each game below.
- **Wallet writes:** after every resolution, plus a 5 s debounce for the busy tables (slots, pachinko), so 12 people
  spamming slots don't write 12 files a second.

---

## 3. The games

Every game follows the house rules: **no new buttons** ({grab} {slap} {use} {jump} {sprint} {choose}), the prompt line
says what to press, the table state is shown **on a world board above the table** (not a popup), and only big wins (20x
and up) get a single casino-wide line, at most one every 10 s.

### Cast (NPCs; simple Kenney character dummies with a few animations)
**As built, 2026-12-04: only Earl is in the room.** The owner: "the npcs in here are just standing around and it's
weird, just remove them", then "leave Earl, he's the bartender so it's fine". The standing figures of Grandma (behind
blackjack), Aunt Dot (by the wheel), Cousin Dale (behind the craps pit), the cashier, Uncle Rick (at the Back Room
door) and the Regulars (the slot watcher, the bar fly, the sleeper slumped over the bar with his "Z z z") are gone.
Nothing hung off them: the games, buttons and labels are on the tables, so no function moved. Their names live on
where they're words, not people (Grandma's pity stack, "Dale rolls" for a shooter who sits on the dice, Uncle Rick
throwing a troublemaker out). Earl stands in the aisle behind his counter by the taps (casino/decor.gd `_earl`).
(The plan below is the original cast.)
- **Grandma**: the house. She deals blackjack (and poker later), hands out the pity stack, and glares.
- **Grandpa Earl**: the bartender. He's half deaf: press {use} at the bar to order, **or just shout** (the server's voice
  `level(pid)` above a threshold while you're at the bar) to jump the queue. "WHAT? OH, A SUDS."
- **Aunt Dot**: the croupier at roulette and the Big Spin. She has a long rake and a whistle, and calls "No more bets!"
- **Cousin Dale**: the craps stickman. He has a hook stick, fetches dice that flew off the table, and trash-talks the shooter.
- **Uncle Rick**: the bouncer at the door. He throws troublemakers out (see Bar fights).
- **The Regulars**: 3 ambient patrons so the room feels alive with 2 players. One never leaves slot machine #4,
  one cheers at craps, one is asleep at the bar. They can be slapped, they get drunk, and they cheer at big wins. They
  never bet real chips.

### 3.1 Slots ("ONE-ARMED BANDITS")
*Rebuilt 2026-11-28 after the playtest ("they don't feel fun or intuitive"). This is what's built.*
- **The look:** a row of 8 candy-coloured cabinets on the west wall. Each has three big picture reels behind a window
  (one red payline across the middle row), a ring of chasing bulbs round the reels and the paytable, a ball-topped
  lever on the right, a SPIN button on the ledge, BET / WIN read-outs, and a beacon on top. A mat on the floor in front
  says "stand here".
- **Symbols (pictures, no words):** HOT DOG, DONUT, PIE, BURGER, CAKE (Kenney food models) and the GOLDEN TOILET, each on
  its own coloured strip so they read at a glance.
- **Play:** walk onto the mat, the prompt says `{use} PLAY SLOTS (bet 25)`. {use} steps you up to the machine (you're
  held on the mat and the camera frames the machine) and spins. Then `{use} SPIN · {grab} bet 50 · {jump} leave`:
  {use} or {slap} (the lever) spins again, {grab} cycles the bet 10 / 25 / 50 / 100, and {jump} or pushing the stick
  walks you off and gives the camera back. A slap from someone else knocks you off the machine.
- **A spin:** the lever yanks, the reels spin with motion blur and land left to right at 0.7 / 1.1 / 1.5 s with a
  clunk each. If reels 1 and 2 show a pair worth 10x or more, reel 3 crawls, ticking, and lands at 2.3 s (the tease).
- **The paytable** sits on the machine, in chips at your current bet: 3 golden toilets = the jackpot share, 3 cakes 30x,
  3 burgers 15x, 3 hot dogs 10x, 3 pies 8x, 3 donuts 5x, any 2 hot dogs 4x, any hot dog 2x.
- **Wins are loud:** the payline lights, the winning symbols bounce, the bulbs flash, `+50` pops up over the machine and
  coins fly out. 5x+ = `WIN!` and a coin burst; 15x+ = `BIG WIN!`, a coin fountain, a fanfare, the beacon spins a beam
  round the room and a callout to the room; the jackpot = all of that, bigger. A miss with the third symbol just above or
  below the line says `SO CLOSE!` (sad trombone for cakes and toilets).
- **The maths:** real 20-stop strips per reel (reel 3 is stocked differently: few cakes, more burgers, so cake pairs tease
  often). 90.6% from the paytable (exact), plus the jackpot (3% of every bet, plus seed top-ups) ~= 94.6% back, a win on
  31% of spins (mostly a 2x hot dog). `--lab=casino_slots` checks it over 400k spins and plays 12 real spins.
- **The progressive jackpot:** starts at 5,000, 3% of every slot bet goes in, shown on the wall above the row. 3 golden
  toilets (1 in 8,000) pay **bet/100 of the pot** (bet 100 wins all of it; the paytable shows your share).
- **Network:** the server picks the stops and sends one ~44-byte event per spin; clients animate and work out the win
  themselves from the same pure functions.
- **Physical comedy:**
  - **The jackpot sprays.** 80% goes straight to the winner, the other 20% sprays across the floor as chips anyone can
    walk over to bank.
  - **Kicking the machine.** {slap} next to someone else's machine while it spins re-rolls a reel that hasn't landed
    (neutral on average, great for arguments). The machine shakes and shows "BUMPED BY ALEX".
  - **Drunk players** sometimes miss the button.

### 3.2 Roulette ("THE BIG WHEEL OF MAYBE")
- **The look:** in the middle of the room, a **giant 4 m wheel** on a raised platform, so everyone can watch it from anywhere,
  with a bowling-ball-sized ball. In front of it, **the betting table** (as built, 2026-11-29: it replaced the walk-on floor
  mat): a 6 m felt layout with a square for every number, RED, BLACK, ODD, EVEN, 1-9 and 10-18, and four **betting consoles**
  on its south rail (`casino/buttons.gd` machine buttons).
- **Simplified rules:** 19 pockets, 0 and 1 to 18, so the pockets are bigger and the physics more reliable. Bets: a single number
  pays 17:1, red/black, odd/even and the halves pay 1:1, and 0 takes the even-money bets.
- **Betting is buttons:** each console has the bet keypad (10 to 100, with its LED), a 19-button number pick (0 tall and green,
  1-9 over 10-18 in the wheel's red and black), the six outside bets (RED BLACK ODD EVEN 1-9 10-18), a SPIN NOW bar and a
  clock LED. Type a bet, press where it goes: each press puts the keypad's bet there (press again for more, up to 1,000 on the
  table). Your chips appear on the felt as a **stack in your colour** in that square (one spot per player, a chip per 10), so
  the whole room sees every bet. **Nobody can touch anyone else's bets:** only your own presses bet your chips, and walking
  away leaves your bets riding.
- **The clock:** the first bet starts Aunt Dot's 20 s clock, counted down on every console's clock LED ("SPIN IN 12", then
  "NO MORE BETS", then "17 RED"; plus "YOURS 75" while you have chips down). SPIN NOW (lit only while you have a bet down)
  cuts the clock to 3 s, so the others get a moment. Wins flash on your console's LED ("WIN +180"); the board over the wheel
  keeps the last 10 numbers.
- **The spin:** the server picks the pocket with its own RNG and sends one event; every client spins the wheel and drops the
  ball into that pocket (the network review replaced the Jolt ball). (Slapping the platform to shake it is gone since
  2026-12-03, fair play.) SPIN NOW (since 2026-12-03) only cuts the clock once everyone with chips down has pressed it.
- **Camera:** entering a console (PLAY) puts the camera at your eyes over it (the felt and the stacks beyond); while the
  wheel spins it looks down on the wheel from over the table.

### 3.3 Craps ("BACKYARD CRAPS")
- **Where (2026-12-03):** in THE BACK ROOM (3.17), its north half (`Layout.PIT` (-9.4, 16.9)): the owner, "The craps table
  is still in the way. Make a new room and move that and the snail race in there." Nothing else about it changed.
- **The look:** a sunken felt pit (6 x 3 m), with a padded back wall covered in rubber pyramids, **oversized fuzzy dice** (0.3 m) and
  Dale's hook stick. A POINT puck on the felt (OFF on the come-out).
- **Simplified rules:** come-out roll: 7 or 11 wins, 2, 3 or 12 loses, anything else becomes the POINT (a big puck on the felt).
  Then roll the point again before a 7 to win; a 7 first is "seven out", and the dice pass to the next shooter. Only 2 bets, both 1:1.
  Everyone shows up to bet **on the shooter**, so the whole table cheers or groans together: one person, everyone's fate.
- **As built (2026-11-29, machine buttons; the PASS / DON'T PASS floor pads and the SHOOTER pad are gone):** two consoles on
  the north rail, each with the bet keypad (10 to 100) and its LED, **PASS**, **DON'T PASS** (lit only on the come-out), a big
  **ROLL** and the table LED (COME OUT / "6 POINT IS 6" / "7 PASS WINS" / "7 SEVEN OUT" / NO ROLL, your bets, who's shooting).
  Wins flash on your bet LED.
- **Shooting:** whoever presses ROLL on the come-out is the shooter and keeps the dice (nobody else's ROLL is lit) until they
  seven out or walk away from the consoles. ROLL makes Dale's tray at the west end **throw both dice hard at the back wall**:
  real Jolt dice with a random speed, spread and spin from the server; about 1 throw in 33 sails off the table (1 in 4 when
  the shooter is buzzed or worse: "drunk shooters get aim jitter"). The dice can't be picked up any more.
  - **A roll counts if:** both dice left at 3 m/s or more, hit the back wall, and each turned at least 360°. Then the server
    reads each die's up face once both are asleep (or after 4 s).
  - **A cocked die** (no face within 15° of up) means "NO ROLL", and Dale hands them back.
  - **Off the table** ("DICE OFF THE TABLE!") means Dale walks over, hooks them and hands them back.
- **No more legal chaos (2026-12-03, fair play):** the dice pass through players and props and nobody can slap or grab them;
  a shooter who sits on the dice with a point on gets Dale rolling for them after 25 s. (It used to be: anything that knocks
  them still counts.)
- **Camera:** entering a console (PLAY) puts the camera at your eyes over the console (the pit beyond it); while the dice fly everyone
  near the pit watches from behind Dale's tray.

### 3.4 The Big Spin (a money-wheel game, also called Big Six)
- **The look:** a 3.5 m upright carnival wheel on the east wall, with pegs and a leather flapper that clacks.
- **Segments:** 1x (lots), 2x, 5x, 10x, 20x, two **SMUCK** segments (40x) and one **GRANDMA** segment: it pays 10x, and
  Grandma buys everyone at the wheel a drink.
- **Betting:** 7 coloured floor pads, one per symbol; stand on one and press {use} to add 25.
- **The spin:** any player may be the spinner. Grab the handle and do a hold-{slap} throw: the wind-up strength sets the spin
  speed, **plus a random 0-35% from the server**, so a skilled spinner can't aim it. The wheel is a server-side 1D sim
  (angle, speed, friction, peg ticks), sent to clients as start state + seed, so every client animates it exactly. A drunk
  spinner may fall into the wheel.

### 3.5 Snail Derby (horse-race betting; on its own track in THE BACK ROOM since 2026-12-03)
- **As built, round 3 (2026-12-03, the owner: "the snail race needs work and it needs to be moved somewhere else"):**
  - **The track** (`casino/derby.gd`, constants `Layout.TRACK_*`): a raised 10 m table along the Back Room's south half,
    6 lanes of 0.3 m (felt tinted with each snail's colour, its number at the gate), brass rails, 1/4 1/2 3/4 posts, a
    checkered finish with one post and a FINISH sign on the far rail. The snails run east to west: left to right for
    someone at the consoles. They're 3x the old bar-top size: a shell in their colour with the number on it, eye stalks.
    They wobble while they crawl; a resting snail stops (one in three tips over).
  - **The tote board** (7 m on the far wall, facing the consoles): POST TIME IN n / AND THEY'RE OFF! / "TURBO WINS 4:1
    10 PAYS 50"; a row per snail (colour, number, name, odds, and its form between races or its place 1ST..6TH during
    the race); under it the race call.
  - **Four consoles** (DERBY 1-4, east to west) in front of the track: console 1 keeps the old ids ("s3", "k5": shared,
    like before), 2-4 are places "c1." "c2." "c3." (one player each), so four people bet at once without crowding. Each
    has the keypad (10-100), its LED, six snail buttons with the odds over them, and under each your chips **and what
    they'd pay** ("25 / PAYS 125"; after the race the winner's label says "PAID 125"). A bet flashes "25 ON TURBO /
    PAYS 125" on the LED; the race LED counts down, then calls the race, then the winner.
  - **Pacing:** 32 s of betting (was 50, before that 80), a 20 s race, 8 s of result: a race every ~60 s (owner 2026-12-04: "cut it to about 60").
  - **The show** (the winner is still drawn at post time at the posted odds; the curves are made up round it): the winner
    is a closer about half the time (slow out of the gate, flies down the stretch), another snail goes out in front and
    fades, and about 4 races in 10 are a **photo finish** (the runner-up under 0.45 s behind). The race call (every client
    makes the same one from the curves): "GARY GETS AWAY FIRST", "TURBO TAKES THE LEAD", "NUGGET STOPS FOR A NAP",
    "THE STRETCH: TURBO, GARY", "NECK AND NECK...", "PHOTO FINISH!" (a camera flash at the line), "TURBO BY A SHELL!".
  - **Camera:** at a console between races, your eyes over it; during the race it rides along the near rail with the
    leader, and for the last 18% of the track sits low past the finish looking back up the lanes.
  - **Late joiners:** someone who comes in mid-race gets the race from where it is (was: replayed from the gate), and the
    state carries the race clock, so a client that hitches snaps back in step (lab `casino_derby_net`).
  - **Odds unchanged:** ~88% a card, never over 95% (`casino_fair`, `casino_games`).
- **The look:** a little 6-lane racetrack inlaid down the length of the 12 m bar top. **Wind-up toy snails** with numbered shells
  race every 2 minutes. A tote board above the bar shows the odds (2:1 to 8:1, each snail with a "form" line:
  "Gary: hates loud noises").
- **Betting (as built, 2026-11-29, machine buttons; the coasters are gone):** the DERBY CONSOLE stands against the bar front by
  the finish line: the bet keypad (10 to 100) and its LED, six round snail buttons in the shells' colours, each with its odds
  on a little LED over it and your chips under it, and the race LED ("OFF IN 45", "THEY'RE OFF!", "TURBO WINS"). Type a bet,
  press a snail (again for more, up to 500 a race). Wins flash on the bet LED. Races still run on their own ~60 s clock.
- **The race:** server random-walk speeds, plus events: a snail tips over and spins, Biscuit jumps onto the bar and licks one, a snail
  just stops to "rest". It's sent as seed + event list; clients play it out.
- **No rigging (2026-12-03, fair play):** the snails aren't entities (the race is a server curve the clients play), and
  slapping the bar next to one used to make it stop for a rest; that's gone, so nothing anyone does touches a race. (The
  original plan below had physics snails you could knock: superseded.)
- *(Original plan)* **Rigging is legal.** Snails are light physics props on the bar top. Slide a mug into the favourite, slap the bar, throw a pie.
  Grandpa Earl sighs. The tote board lists "Interference: 3 (Alex x2)" after the race. Friends who bet against each other sit
  at the same bar. Perfect.

### 3.6 Pachinko ("PEGGY'S PACHINKO")
- **The look:** 3 tall upright toy pinball-style cabinets (2.6 m, with a glass front, brass pegs, flashing tulip pockets and a little
  spinning windmill), at the end of the slot row.
- **Play (as built, 2026-11-29, machine buttons; no stepping up, no stool):** each cabinet has a control deck under the glass:
  a keypad for how many balls a FIRE loads (1 to 40, 1 chip a ball) with its LED, a big round **FIRE** (press: those balls
  shoot one every 0.5 s; hold {use} on it and it keeps firing), the launch knob as **POWER - / POWER +** (5% a press; the
  power, FEVER, TILT and the balls left in the tray on the second LED) and **NUDGE**. PLAY takes the cabinet
  (everyone else's presses there are refused); walking away frees it and empties its tray. The camera stands at your eyes in
  front of the glass. Balls ping down the pegs; most fall out the bottom; the **side tulips** pay 5 balls' worth; the **centre start
  pocket** opens a gate for **FEVER**: 15 s where the tulips stay wide open and every catch pays 15. Payout about 92%.
- **Physics without lag:** the balls are a **deterministic 2D circle simulation on the cabinet's board plane** (pins as circles,
  gravity along the leaning board, bounces), not Jolt bodies, and the same code runs on every peer. **As built (2026-11-28 playtest:
  "use a ball not a player"):** big 6 cm steel balls shoot up the left rail, over the top and rattle down 13 rows of brass pins. The
  server deals each ball's pocket with its own RNG (so the 92% return stays exact), picks a launch from a cache of simulated launches
  that really end in that pocket (per knob bin), and sends that launch as one packed int; every client re-runs the sim and watches
  the ball land there. Chips are paid when the ball lands. No positions are synced. Seated, the camera frames the cabinet.
  `--lab=casino_pachinko` checks it (determinism, pockets reachable, pays on landing, client sim agrees, camera set and cleared).
- **Comedy:**
  - **Nudging:** NUDGE shakes your cabinet. 3 nudges within 10 s = **TILT**: the lights die, 10 s lockout (no FIRE), and a
    sad trombone.
  - Nobody can touch someone else's cabinet (the owner's call, 2026-11-29: no messing with other people's bets).

### 3.7 The Peg Drop (a giant peg board you drop a bowling ball down, the room's spectacle)
- **The look:** a 9 m peg board in the north-east corner, past the diorama wall height so it shows from the yard-side
  stairs. Pink padded pegs, a glass front, a brass dropper rail along the top, and 7 prize slots at the bottom: 0x, 1x, 3x,
  **10x**, 3x, 1x, 0x.
- **As built (2026-11-29, playtest 2026-11-28: "should use a ball not a player"):** it used to launch *you* down the
  board (knocked/limp, a padded boot when stuck, popped out at the end). Now you drop a **big glossy bowling ball**
  (0.64 m, in your colour, with finger holes and a dark outline so it reads against the board):
  - **The stand (as built, 2026-11-29, machine buttons; the floor pad and the game card are gone):** a console in front
    of the board's middle: the bet keypad (25 to 100) and its LED, five DROP AT buttons (<< < | > >>: where the ball goes
    in along the top, a ghost ball in your colour marks it on the dropper rail), a big DROP and a second LED ("DROP AT 4",
    "ROLLING...", "10x +1,000"). DROP calls `drop(pid, bet, x)`. The ball rattles down 9 staggered peg rows (a clunk per
    hit) and lands in a slot; the slot pays stake x 0 / 1 / 3 / 10 (the odds don't depend on where it goes in). Payment
    happens when the ball lands (it rides in escrow until then).
  - **The camera** frames the board face on and follows your ball down while it falls; it lets go when the ball
    lands or you walk away from the stand (`focus_xf`); between balls it's at your eyes over the stand.
  - **Several balls at once:** anyone can drop while other balls fall (0.8 s between your own drops, the table limit 400
    in the air). Balls don't knock each other: each rolls in its own lane through the 1.1 m deep glass box (4 lanes),
    so they pass by each other instead of overlapping. (Knocking would break the pre-rolled outcome; see below.)
  - **Drunk** (level 2+): your hand wobbles the drop point by up to 1.3 m (sober: 0.15 m).
  - **Fair and synced, the pachinko way:** a small deterministic 2D sim on the board plane (pegs as circles, slot dividers
    as round-topped segments, gravity 9, bounces with a seeded rattle; `sim()` in `pegdrop.gd`), the same code on every
    peer. The server rolls the slot with its own RNG at fixed odds that don't depend on where you stand (0x 28.5%,
    1x 14%, 3x 6%, 10x 3% each side as listed: **94% back**), then picks a launch from a cache of launches simulated from
    that part of the top (12 start bins) that really end in that slot, and sends it as **one packed int per ball**
    (`_c_drop(pid, code)`: slot, lane, start, sideways speed, rattle seed). Every client re-runs the sim and watches the ball
    land there. No ball positions are synced, no Jolt bodies. Why not real Jolt: a 0.64 m ball synced through the
    snapshots would jitter on clients, the slot odds would follow the physics (the natural board pays ~200%), and
    tuning would mean changing the board, not a table of odds.
  - **The board** is laid out so the sim looks honest: every peg sits over a slot divider (or is a half-peg in a side
    wall), 1.71 m apart, so a ball coming off a peg drops into the slot either side of it. Left to itself (no server
    roll) it spreads 27/9/10/10/10/10/24% over the slots, so every slot is a real place for a ball to end up.
  - The server function `drop(pid, bet, x)` buys and drops a ball (every check is `casino.try_bet`); the DROP button calls it.
  - `--lab=casino_pegdrop` checks it: the sim is deterministic and never sticks, every start bin reaches every slot,
    200k rolls give 92-96% back, 3000 full drops (roll, cached launch, sim) all land where the server said, then a real
    drop holds the stake, takes the camera, lands, pays stake x slot and lets the camera go; a forced 10x at bet 100 pays
    1,000; two players drop at once and both get paid; walking off mid-drop gives the camera back.

### 3.8 Blackjack (the casino table)
- One drop-in table near the door, **dealt by Grandma**, reusing `games/blackjack/rules.gd` (pure functions, already unit-tested)
  and the same seated controls as the match game: {grab} hit, {slap} stand, {jump} double, {sprint} split.
- **Differences from the match:** no hand count or clock. Hands run continuously, every 25 s or once everyone seated has
  locked a bet. Casino chips, with table steps of 10 / 25 / 50 / 100 / 250. No loans (that's the pity stack). It keeps the
  light hijinks (slap a chair, dozing-Grandma peek) but drops the hot seat and double-or-nothing so it plays fair over time.
- **Real cards on the felt** (playtest: "needs actual cards not just numbers on a screen"): Grandma deals 3D cards
  (`scripts/cards.gd`: big rank and pips, red/black) from a shoe to each seat's spot and her own, hole card face down until
  she turns it; hits slide out, busted hands grey out, small floating totals (BUST / BLACKJACK! / WIN / PUSH / LOSE), and the
  next betting round sweeps the cards into her discard rack. Seated, the camera frames the table. All client-side from the
  same compact state (no extra bytes); `--lab=casino_cards` checks it, `--lab=casino_bj_show` stages a hand for screenshots.
- The match game **BACKYARD BLACKJACK stays in the vote list unchanged**: it's a competitive 10 minute event with a winner and
  awards, which a drop-in table can't be.

### 3.9 Poker (later, M5)
- A **back room** off the main floor (through a beaded curtain) with one 6-seat table, reusing `games/poker/cards.gd`.
  It's a drop-in cash game: sit with a 1,000 buy-in, blinds 10/20 that never rise, and stand up whenever you like.
- It needs 2+ humans. Bots don't play for casino chips (bots taking a friend's chips is no fun, and bots losing them is a
  printing press).
- **Chip dumping is closed (2026-12-03):** free chips stay free when they change hands at the table (see "Fair play" below).
- *(Original plan)* **Chip-dumping risk** (an alt profile losing to a main): small blinds, a 2,000 cap on a buy-in, and the leaderboard prizes being
  small make it not worth it.
- **BACKYARD POKER the match game also stays.** Same reasons.
- **As built (2026-11-29, `casino/poker.gd`):** not a back room: the table stands in the free floor south of the slots
  (centre (-12, 3.2), its places reach x -14..-10, z 0.5..5.9). An oval table with six places, each with a button
  console on the rail (the wave A framework): a keypad (the buy-in and raise amounts) with MIN / HALF / POT / MAX
  presets, an LED, FOLD / CHECK / CALL / RAISE / ALL IN lit only when legal, BUY IN and CASH OUT.
  - **Rules:** no-limit Texas Hold'em, blinds **10 / 20** (never rise), buy-in **200 to 2,000** (keypad default 1,000),
    **no rake** (player against player; the house takes nothing). 20 s to act (the LED counts down, a ring glows at
    your place); a time out checks or folds; two in a row and you sit out until you press something at your console.
    Hands start by themselves with 2+ players; a lone player's LED says WAITING FOR PLAYERS. A new buy-in is dealt in
    from the next hand. Ranking, side pots and split pots are the match game's (`games/poker/cards.gd`), the betting
    rules are ported from its `game.gd` (min raise = the last raise, a short all-in doesn't reopen the betting,
    heads-up the dealer posts the small blind).
  - **Money:** BUY IN goes through `casino.try_bet` into the table's escrow, and the escrow always equals your stack,
    so a disconnect or the lobby closing gives the stack back (an unfinished pot goes back to whoever put it in).
    Walking out of reach of your console (or CASH OUT) folds a live hand and pays your stack into your chips.
  - **The felt:** the community cards in the middle (turned to face your place, on your screen), your hole cards
    face up at your place and face down for everyone else until the showdown; chip stacks for the pot (+ its number)
    and each bet; a dealer button that moves; at the showdown the cards flip, the hand's name goes up over the pot
    ("FULL HOUSE", the winner and +chips) and the chips slide to the winner. POKER and the blinds in neon on the wall (the brass
    rules plaques on the felt went 2026-11-29: the rules are on the {scores} card).
  - **Network:** one packed public state on change (about 200 bytes; no hole card until shown), each player's hole
    cards to them only, the turn clock counted down on the clients. `./lab.sh casino_poker` checks the RPC payloads
    and chip conservation; screenshots: `--lab=casino_show --poker-demo=mid|show`.

### 3.10 Scratchers (pull tabs; a tiny bar impulse buy)
- Grandpa Earl sells a scratch card for 10. It's a held card prop with 3 silver panels; {use} while holding it scratches one panel
  (a scrape sound, and the panel's symbol appears on the card's label). 3 matching = win (2x to 50x, about 90% return). It's
  quick, social ("scratch it for me") and cheap to build. Litter the floor with losing tickets.

### 3.11 THE REC ROOM (the annex, as built 2026-11-29)
Wave C2 of the owner's "typical casino games" list: five machines in a new wing, all on machine buttons (no floor
pads, no screen text: the LEDs, signs and pop-ups over each machine carry the info; the only screen text is the
hover label of the aimed button).
- **The room:** a wood-panelled basement rec room behind the main room's south wall (x 2.6..15, z 12.4..28.4 in casino
  space; `casino/wing.gd`, constants in `layout.gd`), through a 5.5 m open **archway** east of the stairs (x 4.5..10,
  3 m high). The same closed box: panelling, wallpaper, dark plaster up to the pressed-tin ceiling at 10.6 m, so
  nobody sees the yard or the sky. "THE REC ROOM" in green neon over the archway (with chaser bulbs and
  "v MORE GAMES v"), again on the far wall; pennants, a dartboard, plants, hanging lamps and warm pools of light.
  `Layout.inside()` covers it, so the casino's lighting, zone, HUD and camera rules all reach it; the lobby's
  hard walls (`Layout.wall_box()`) take in both rooms.
- **Every machine** (`casino/wing_machine.gd`, except Balloon Pop's stations): a cabinet against a wall and a
  slanted console in front of it with the keypad bet (10-100) + its LED + MIN / 1/4 / 1/2 / ALL on the left, the
  game's own buttons on the right; a status LED on the cabinet (BET / the multiplier / CASH OUT n, then WIN +n
  or BUSTED); results pop up over the machine with coins and the slot sounds. One player at a time: your first
  press takes it, walking out of reach frees it (and cashes out what you had: the stake back before your first
  step). PLAY takes the bet through `casino.try_bet`; a win pays `floor(bet x multiplier)` (the multiplier
  floored to 0.01) through `casino.settle`. Outcomes are rolled on the server when you press. The camera goes to
  your eyes in front of the machine once you enter it (PLAY; `focus_xf`).
- **The maths, once for the step games** (HI-LO, the climb, the street): every step is a fair bet and the house
  takes 5% once, so the multiplier after k steps is 0.95 / (the chance of getting there): **every way of
  playing returns 95%**, less the rounding down to whole chips. Measured over 200k simulated rounds in each lab.
- **Labs:** `casino_hilo`, `casino_balloon`, `casino_keno`, `casino_climb`, `casino_cross` (`casino/wing_lab.gd`): the
  RTP, a full round played only with buttons that pays exactly, a bust, walking off mid-round (cashes out, gives
  the camera back), someone else's machine is hands off. `casino_cross` also checks the room: the casino zone
  covers it and the archway, UNSTUCK from it goes to the foot of the stairs, and a player flung hard 8 ways from
  its middle stays inside. `casino_buttons` (each machine's vantage picks its buttons), `casino_pay` (a winning
  round at each, server chips + HUD + wallet copy + file) and `casino_layout` (the walk-up zones) cover them too.

### 3.12 HI-LO (west wall)
- A red card cabinet with one big playing card (`scripts/cards.gd`) in a green window, the last cards along the
  bottom, and two big buttons on the face either side of the card: **HIGHER** (left, under an up arrow) and
  **LOWER** (right). Each shows what you'd hold if you're right and your chance ("HIGHER x3.42 38%"); the hover
  label says the same. On the console: keypad, **DEAL**, **CASH OUT**.
- Ace low, king high; every card comes from a fresh 52-card deck. The same rank again is a push ("SAME!"). A
  guess that can't lose (HIGHER on an ace, LOWER on a king) just turns the next card; one that can't win is dark.
- A right guess on rank r multiplies by 12/(13-r) (HIGHER) or 12/(r-1) (LOWER); x0.95 once; cap x500.
  RTP measured: **94.5%** (`casino_hilo`, 200k rounds of mostly-the-likely-side play cashing out after 1-5).

### 3.13 BALLOON POP (south wall, the room's big one)
- A striped helium tank with a giant pink balloon on its nozzle, a scoreboard and "BALLOON POP" in neon on the
  wall over it, and **4 stations** in an arc in front, each a steep console (keypad 10-250, LED, **PLAY**,
  **CASH OUT**) you look over to watch the balloon.
- **One shared round:** someone presses PLAY, a 6 s betting window opens (the board counts down, anyone can PLAY
  in), then the balloon inflates and the multiplier climbs from x1.00 (e^(0.12 t): x2 in ~6 s, x10 in ~19 s),
  written on the balloon and the board, the balloon squeaking bigger. CASH OUT pays your bet x the multiplier
  right then, and your name and multiplier pop up over the balloon for everyone. At the pop point: BANG,
  confetti, a scrap of rubber on the nozzle, and everyone still in loses their bet.
- The server picks the pop point as the balloon starts (P(pop > x) = 0.95 / x, 5% pop at x1.00 at once, cap
  x100) and never sends it before the pop: clients get only "it's going up" and play the same curve.
  RTP measured: **93.9%** (`casino_balloon`, 200k rounds of random cash-out targets x1.01-x20).

### 3.14 KENO (west wall)
- A blue cabinet with a slanted board of **40 number buttons** (8 x 5), a ball tray and a glass bubble on top, the
  pay table on a sign beside the board (it follows how many you've picked), and **QUICK PICK**, **CLEAR**,
  **PLAY** on the console. Pick up to 10 (press again to un-pick). PLAY blows 10 numbered balls into the tray one
  by one (0.38 s apart, a bell on each hit); your picks light blue, hits gold, other drawn numbers purple; the
  draw stays lit until you change your picks. The server draws all 10 when you press PLAY; the stake is paid
  when the last ball lands (walking away pays it at once).
- Pays (x bet) by picks: 1: 1 hit 3.8 | 2: 1 1.2, 2 8.5 | 3: 1 0.5, 2 2.6, 3 30 | 4: 2 2, 3 8, 4 85 | 5: 2 1,
  3 4, 4 25, 5 300 | 6: 2 0.5, 3 2.5, 4 12, 5 80, 6 500 | 7: 2 0.5, 3 1.6, 4 6, 5 25, 6 150, 7 1000 | 8: 3 1.5,
  4 4.6, 5 12, 6 60, 7 400, 8 2000 | 9: 3 1, 4 3, 5 8, 6 40, 7 200, 8 1000, 9 2500 | 10: 3 0.5, 4 2.3, 5 5,
  6 25, 7 120, 8 500, 9 1500, 10 3000.
- Exact return per pick count (hypergeometric, `lab_exact`): 95.0, 95.2, 94.0, 93.9, 94.9, 94.9, 93.3, 92.9,
  95.9, 94.5%. Simulated (random pick counts, whole chips): **93.0%** (`casino_keno`).

### 3.15 TREEHOUSE CLIMB (east wall)
- A sky-blue backdrop with a tree trunk, 8 rows of plank boards up it, a hut with a red roof at the top, leaves,
  and a little kid in a cap on the deck at the foot. The multiplier for each row is painted beside it; the
  status LED is on the left. The **BOARD 1-4** buttons are on a sign under the deck, facing you; **EASY /
  MEDIUM / HARD**, **CLIMB** and **CASH OUT** on the console.
- EASY: 4 boards a row, 1 rotten (top row x9.48). MEDIUM: 3 boards, 1 rotten (x24). HARD: 4 boards, 2 rotten
  (x243). The server picks every row's rotten boards when you start and shows a row's only once you've stepped
  on it. A good board: the kid hops up, the row lights; a rotten one snaps, the kid tumbles into the leaf pile
  (BUSTED). CASH OUT after the first row; the top row cashes out for you. RTP measured: **95.6%** (`casino_climb`;
  HARD's long tail makes 200k rounds noisy, the true figure is 95% less rounding).

### 3.16 CROSS THE STREET (east wall)
- An orange cabinet with a toy suburban street under glass, tilted toward you: a sidewalk with a mailbox and a
  hedge, 8 lanes of little cars driving up and down (the kid's lane stays clear), the far sidewalk with an ice
  cream truck. Each lane's multiplier is painted at its top. **GO** starts (the kid steps up to the curb),
  **STEP** hops one lane, **CASH OUT** (the STEP button's hover: "STEP · LANE 4 x1.72 · 82% SAFE").
- Bonk chance by lane: 10, 12, 15, 18, 20, 25, 30, 35%; after k lanes x0.95 / (the chance of getting there):
  x1.05, 1.20, 1.41, 1.72, 2.15, 2.87, 4.10, 6.30. A bonk: a car zooms in, BONK!, a poof, the kid spins up and
  lies down with stars round his head (nobody's hurt). The far curb cashes out for you.
  RTP measured: **94.6%** (`casino_cross`).

### 3.17 THE BACK ROOM (as built 2026-12-03)
- **Why:** the owner, after a playtest: "The craps table is still in the way. Make a new room and move that and the snail
  race in there." The north-east floor where the pit stood is open again (`casino_layout` walks a 2 m lane across it).
- **The room** (`casino/back_room.gd`, constants in `layout.gd`): the Rec Room's mirror, behind the main room's south
  wall WEST of the stairs (x -15..-2.6, z 12.4..30.4), through a 3.6 m **doorway** between Grandma's blackjack table and
  the foot of the stairs (x -6.6..-3.0, 3 m high), so it's the first thing on your left as you come down. A dim,
  smoky sports-book lounge: darker panelling, oxblood wallpaper, the same plaster and pressed tin up to the ceiling,
  "THE BACK ROOM" in red neon over the door with "v CRAPS & SNAIL DERBY v" and chaser bulbs, "< BACK TO THE FLOOR"
  inside. (Uncle Rick minded the door until the standing NPCs went, 2026-12-04.) A plum runner from the door down the east side
  and across the room between the games; club chairs with a standing ashtray in two corners, framed snail champions on
  the west wall, green lamp shades, warm pools of light.
- **Inside:** craps in the north half (consoles on its north rail facing the door side, Dale behind the padded east wall),
  a 4 m walkway, then the Snail Derby: its 4 consoles, the track, the tote board on the far wall.
- `Layout.inside()` covers it (`in_back()`), so the casino's lighting, zone, music, HUD, camera and veil rules all reach
  it; `Layout.wall_box()` takes in all three rooms; UNSTUCK from it goes to the foot of the stairs, like the Rec Room.
- **Labs:** `casino_layout` (no overlaps, the "back_room" and "ne_floor" walkways), `walls_lobby`, `unstuck_casino`,
  `casino_derby_net`, `casino_dice` (the pit works where it is).

- **The sign, fixed 2026-12-04** (the owner's playtest screenshot: the neon ran off its board, a dark post cut through
  the "H" and the chaser bulbs ran through the subtitle). The post was the Back Room's own east wall: it started at
  z 11.6 and stuck 0.4 m out of the main room's south wall, full height, right by the stairs (the Rec Room's west wall
  did the same by the stairs' other side). Both annexes' side walls now start inside the main wall (z 12.2). The sign
  is a 4.6 x 1.3 m board in a brass frame (`back_room.gd` SIGN_W / SIGN_H / SIGN_Y), both lines sized to fit inside it
  with `Build.fit_font`, and 30 chaser bulbs round the frame (`sign_bulbs()`), none on the text. Lab `casino_sign`.
- **The club chairs** are lounge seats now (section 3.19): you can sit in them.

### 3.19 THE LOUNGE: seats you can sit in, and the jukebox (as built 2026-12-04)
- **Why:** the owner, "i see these chairs in the casino back room but i cant sit". Every chair, stool and bench in the
  casino is a seat now (`casino/lounge.gd`, table id `lounge`; the furniture is `casino/decor.gd`); nothing that looks
  sittable is left that isn't. (The slot machines' stools are part of the machines' placeholder cabinets: you play
  standing at the console, as before.)
- **19 seats:** EARL'S 8 bar stools (5 along the drink rail, 3 at the counter's north return), THE SNUG's booth (4
  places on two high-backed benches), 3 club chairs in the jukebox corner, and 4 club chairs in THE BACK ROOM (two
  watching the derby, two by the craps pit, each pair with a standing ashtray).
- **Sitting** is the casino's own seat (`casino.sit` / `stand`, like the pinball's lockdown bar), so there's no floor
  pad: each seat is a machine-button PLAY zone. Aim at it and LEFT-CLICK ("[LMB] Sit" under the crosshair: tables
  can say what the click does, `play_label(place)` in buttons.gd); you're put in the seat in the sit pose (everyone
  sees it: the server sends who sits where and each peer plays player.gd's sit animation on that player). **{jump}
  stands you up** (beside the stool away from the counter, out of the booth's open end, beside a chair at a table,
  else in front of the chair); clicking another free seat moves you over. A taken seat refuses (`owner_of`).
- **Seated, your hands are your own:** you can click the drink rail from a stool (its camera, its buttons; the first
  {jump} leaves the rail, the next stands you up), pick up the mug Earl slides to you and sip it with {use} (a lounge
  seat doesn't take {use}), and smoke: {use} with empty hands puffs your cigar in any lounge seat.
- **Fair play:** nobody's gambling in a lounge seat, so it isn't guarded (`fair.gd` OPEN_TABLES has "lounge"): a slap
  knocks you off your stool. Hijinks at the side spots, as the owner asked.
- **The jukebox** (south of the bar, against the east wall): a rounded wood cabinet with neon tubes, records behind
  the glass and one big NEXT button; LEFT-CLICK it and the casino's music moves on to another track for everyone
  inside (`Audio.skip_track()` on each client), at most once every 6 s whoever clicks. Light hijinks, and the room's
  music is everyone's anyway.
- **Labs:** `casino_lounge` (every seat: sit, pose, facing, not guarded, stand up clear of anything solid; taken; moving
  over; order from a stool, the mug stops by you, three sips seated; slapped off; a cigar puffed in a chair; the
  jukebox and its cooldown).

### 3.18 COSMIC COOKOUT (pinball; Rec Room, north wall east of the archway; as built 2026-12-04)
The owner (2026-12-04): "a pinball game in the casino... like an actual pinball game with lights and sounds".
Space Cadet and classic tables were the reference for the MECHANICS only; theme, layout, names, art and sounds
are original. Theme: Dad's backyard barbecue has gone to space (a starry board, a lawn and picket fence at the
flipper end, a meatball planet, a moon barbecue on the backglass).
- **Where / how:** a real-size cabinet (`casino/pinball.gd`, one table entry in `casino.gd`; placement is one
  constant, `SPOT`) against the Rec Room's north wall, facing into the room. Aim at it, [LMB] Play, then press
  **PLAY 10 / PLAY 25 / PLAY 50** on the front of the cabinet: that many chips for a 3-ball game. You're stood at
  the lockdown bar (seated and frozen like a stool: your keys are the machine's) and the camera looks down the
  playfield with the backbox's dot-matrix score at the top. Between games the camera is a vantage over the bar
  so you can aim at PLAY again.
- **Keys:** flippers LMB / A / Left / Left Shift / Z and RMB / D / Right / Right Shift / slash; pad LB or LT and
  RB or RT. Plunger: hold S / Down (pad: L-stick down or B), let go to launch (the pull sets the power). Nudge:
  W / Up (pad: L-stick up). {jump} / {use} leave. Everything but the mouse buttons, Z, slash and the shifts goes
  through the rebindable actions (any pad, device -1). The key chips are the HUD prompt while you're at it.
- **The table** (`casino/pinball_sim.gd`): shooter lane + plunger -> the arch -> 3 rollover lanes **B-B-Q** (the
  flashing one is the **SKILL SHOT**, 50,000; the flippers move the lit lanes), 3 **pop bumpers**, a centre bank of
  3 **drop targets** (B-U-N), the **GRILL** saucer, the left **ORBIT** (a one-way gate at its top), the **SKY RAMP**
  (a chrome wireform over the top that drops the ball into the left inlane), 2 **slingshots**, inlanes and
  outlanes, a **KICKBACK** in the left outlane.
- **Rules:** a **mission** starts with each ball (LIGHT THE COALS 12 bumpers, FLIP THE BUNS 5 drop targets, ORBIT
  THE YARD 2 orbits, SKY RAMP RUN 2 ramps, HIT THE LANES 4 lanes; the slingshots pick the next one; the five mission
  lamps between the flippers show it); each one done is 25,000 x rank and a **rank** (BACKYARD ROOKIE ... COSMIC
  GRILLMASTER, six rank lamps). B-B-Q complete = bonus multiplier +1 (to 5x) and lights LOCK. The SKY RAMP lights
  **LOCK**; two balls locked in the GRILL = 3-ball **MULTIBALL** (12 s ball save) with the ramp lit for **JACKPOTS**
  (100,000, +50,000 each). The drop bank lights the **KICKBACK**, the second bank **EXTRA BALL** (at the GRILL).
  **Ball save** 8 s after each launch. **Nudge**: the 2nd quick nudge (within 1.6 s) is DANGER, the 3rd is
  **TILT** (flippers dead, lamps out, no bonus; the next ball is clean). **End-of-ball bonus** x multiplier,
  counted on the display. A ball left on the plunger launches itself after 15 s; a ball stuck anywhere gets a
  ball-search kick after 4 s.
- **Lights and sounds:** 44 playfield lamps (inserts, bumper caps, arrows) that light, flash and chase from the
  game state (the same on every screen), 26 chaser bulbs round the backglass, a GI light and a flasher for the big
  moments, an attract mode (a chase up the table, the display cycling title / paytable / top score / last game).
  28 sounds made for it from scratch (`tools/gen_pinball_sfx.py`, CC0): flipper clack, bumper pop, sling snap,
  drop thud, rollover ding, plunger spring, ramp whoosh, saucer clunk, drain wah, ball save, jackpot and multiball
  fanfares, the replay knocker, tilt buzz, bonus ticks...
- **Physics:** a deterministic 2D sim on the playfield plane, not Jolt: a real-size table (0.52 x 1.09 m, 27 mm
  ball), gravity along the board 1.9 m/s^2, segments / posts / bumpers in a 5 cm grid, tapered flippers with
  their surface velocity (38 rad/s up, 15 down), ball-to-ball contacts. Every tick is split into substeps so
  nothing moves more than 5.5 mm relative to anything (ball at the 4.6 m/s cap plus a flipper tip at full swing:
  ~23 substeps) -> no tunnelling (`casino_pinball` tunnel: 0 of 240 cap-speed balls through a rising flipper).
  Only + - * / and sqrt and our own polynomial sine, so every peer computes the same bits. ~0.04 ms of server
  CPU per tick.
- **Network (server-authoritative, responsive):** the player's own client runs the same sim from the server's
  start state and steps it at once with their input (no round trip before a flipper moves), sending the input bits
  per tick. The server steps the authoritative game with those bits at those ticks: it waits for them (up to 0.5 s
  behind its clock, then steps on with the last bits, so a stalled client can't hold the game), never runs ahead of
  its clock, and sends its state back 10 times a second; where the prediction differs (a late input, a lost packet)
  the client rewinds to the server's state and replays its own inputs. The client also keeps its game just ahead
  of the server's clock (it holds a frame when far ahead, steps twice when behind). The client can only send
  flipper / plunger / nudge bits: the score, the drains and the payout are the server's. Everyone else near the
  cabinet gets a ~70-byte view packet 20 times a second (balls, flippers, plunger, lamps, sound events, the
  display), interpolated. `casino_pinball_net`: a real client playing with 100 ms extra lag each way and a
  watcher agree with the server on the final score (2 rewinds in ~980 syncs).
- **Paytable** (x the price, on the apron and the Tab card): **115,000 x1** (a replay), **270,000 x2**,
  **625,000 x3**. A skill game, so the return depends on the player; measured with bot players (`casino_pinball`,
  `tools/pinball_tune.gd`): an average player (bot skill 0.6, ~68 s games) **~91-93%**; a weak one (0.3) ~52%; a
  strong one (0.9, ~95 s games) ~150%. The knocker fires (and REPLAY / PRIZE shows) when you pass a level.
  Leaving mid-game ends the game and pays what the score has reached.
- **High scores:** the top 5 (GRILLMASTERS) on the backbox's side panel and in attract mode, saved on the server
  (`user://pinball_scores.json`). A big win (x3) goes on the High Rollers board.
- **Fair play:** one player at a time (owner_of / button_enabled); nobody else can enter it, press its buttons or
  feed it inputs (input packets from anyone but the player are dropped); the player is guarded (casino/fair.gd).

### Parked (not in the plan)
- **A coin pusher**: great physics, but it's dozens of coin bodies with a big network cost; if wanted, use the pachinko 2D-sim
  approach. Park it until the room proves popular.
- **Bingo, keno, baccarat**: they're slow or just menus, with no physics hook. Skip them.

---

## 4. The bar ("EARL'S")

### The 2026-12-04 redesign (as built)
- **Why:** the owner, "now that the snail race has moved from the bar, EARL'S is way too long. we should redesign this
  bar and make better use of the space." The counter was 16 m along the east wall, built for the derby track; with the
  derby in the Back Room it was mostly empty length. And the art direction: off the kids' / toys' look toward "stylized
  and chunky with real detail and shading" (docs/designs/art_direction.md), so a real dive / cocktail bar.
- **The shape:** an L (`Layout` BAR_Z0 -1.4 .. BAR_Z1 6.8, RET_X1 14.4; built by `casino/decor.gd bar()`). The counter
  runs 8.2 m along the east side, its drink rail and 5 stools facing west; at its north end it turns east to the back
  bar as a 2.4 m return with 3 more stools and THE CORNER, a short second rail (an LED, SUDS, PACIFICO, WATER, COFFEE;
  buttons `k0.r<drink>`, a place of its own with its own PLAY zone that anyone may share, buttons.gd `shared_place`)
  because the main rail is round the corner out of their sight. Earl slides a corner order across
  the return to you. Mahogany with raised panels between pilasters, a dark kick plate, brass foot rails on brackets, a
  padded leather bumper along the return, a slick varnished top (mugs still slide).
- **The back bar** (against the east wall, x 14.3..15): a lower cabinet with doors and brass pulls, three bays of smoky
  mirror in gilt frames between wood columns, three lit glass shelves of bottles in each (mixed shapes and colours,
  labels, caps; amber strip lights under the shelves), a cornice with a glow under it, and EARL'S in big amber neon on
  the dark wall above with a pink tube under it. On the counter: a four-handle beer tap tower with a drip tray, the tip
  jar; a brass till on the back bar; four brass pendant lamps over the counter. Earl stands in the aisle by the taps.
- **The drink rail** is the same machine buttons, packed tighter (14 items 0.46 m apart, two LEDs) so it fits the
  shorter counter; the humidor moved up to the counter's new south end (z 6.0).
- **The freed floor:** north of the bar, **THE SNUG**: a leather booth against the east wall (two high-backed channel-
  tufted benches facing over a long table, a low pendant lamp, a framed print, a candle in red glass, "THE SNUG" in
  neon). South of it, **the jukebox corner**: three club chairs round a low brass-rimmed table and the JUKEBOX. Why:
  the casino had nowhere to just hang out. Every other spot is a game; the owner plays this with friends on a weekend
  while drinking, so a place to sit with a drink and a cigar between games, next to the bar, is what the room lacked.
  It's also where the side-spot hijinks belong (a slap off a stool, a song changed on everyone), away from the
  gambling. A dartboard or another mini-game was the alternative; it would be one more game to stand at, not a place
  to sit, and the Rec Room already has those.
- **Labs:** `casino_bar` (the counter's length, the rail on it, the humidor, every drink orders from its spot and is
  served, the bell, the mug reaches a west stool and a return stool, every stool is "at the counter", Earl in the
  aisle in nothing solid), `casino_lounge`, `casino_drinks`, `drunk`, `casino_layout`.
- **A grab bug it found:** with the rail packed tighter and stools beside it, a real client couldn't pick up the mug
  Earl slid to them (`casino_drinks`): player.gd's grab query takes the first 32 bodies round you, and the buttons' and
  PLAY zones' picking-only bodies (physics layers 22-23) filled them before the mug. The query now skips those layers.

### Ordering and drinking
- *(The original bar, before the 2026-12-04 redesign above:)* A 12 m counter along the east wall (with the Snail Derby track inlaid), 8 stools that are seats like the blackjack chairs, a
  back shelf of glowing bottles (generic toy bottles: **no real brands, no real drink names**), a neon "EARL'S" sign and
  a tip jar.
- **The drink rail (as built, 2026-11-29, machine buttons; the order spots painted on the floor are gone):** a slanted ledge
  along the counter front with a button per drink (its name over it, its price on the cap; WATER is FREE, COFFEE 5), the BELL
  at the south end (a round of SUDS for everyone at the counter, 10 a head) and three LEDs showing your own buzz level and
  your **tab** (chips spent at the bar), or CUT OFF 45. Refusals and "POURING SUDS" flash on them; while Earl has cut you
  off the boozy buttons aren't lit. Or just shout (the drink whose button is nearest you). Earl slides the drink down the bar: the mug is a **real prop that slides along the slippery counter** and stops
  near you, or sometimes, if Earl is "having a day", flies off the end.
- **Drinking:** pick the mug up ({grab}), then {use} = a sip (3 sips a mug, each adds a third of the drink's effect, with a
  hand-to-mouth animation and a gulp sound). Empty mugs can be thrown like any prop.
- **Sliding a drink to a friend:** set a full mug on the counter and slap it, and it slides down the bar. Whoever grabs it owns it.
  **Buy a round** (in the picker, 10 chips times the number of people at the bar): Earl slides one to everyone.

- **The drinking bug (fixed 2026-12-03; the owner: "I wasn't able to drink anything I bought at the bar"):** after you
  press a drink, the rail's camera looks down at the drink buttons; with the mug in your hands the crosshair sat on a
  button, and {use} on a hovered button is that button's: it **bought another drink** instead of a sip (the labs
  never saw it: they grabbed and sipped from the server, not by aiming). Now with something in your hands {use} is
  always the thing's (a sip, a scratch), on the client (`buttons.gd holding_now`) and the server (casino.gd only
  takes {use} for a button when your hands are empty); {grab} still clicks the buttons. Holding a drink shows one
  key chip, "{use} sip" ("{use} scratch" for a scratcher). Earl's 8% "having a day" slide that flies off the end
  now pours you a free one (it's paid for). Lab `casino_drinks`: a real client (a `--join` child of the host, no
  --bot, only Input actions and the camera) orders every item on the rail by aiming and clicking, picks the mug up,
  sips 3 times with the crosshair on the rail (where the owner's was), and nothing else gets bought.
- **THE HUMIDOR (cigars, 2026-12-03; the owner: "add a way to get cigars in the casino for the characters to smoke
  (including the smoke graphics) so it can match the music in the casino"):** `casino/cigars.gd`, a glass-topped
  humidor on a stand at the south end of the bar front (where the derby console stood), an open box of cigars on the
  counter behind it, "CIGARS" in neon. Buttons: **CIGAR 20** (chips, on your bar tab), **CIGAR $2** (Smuckbucks, saved
  and re-signed), **OUT**; its LED shows your own cigar's time left, else the prices. One at a time.
  - **On you:** the cigar sits in your mouth on the head bone (it moves with every animation): a tapered brown cigar
    with a gold band, an ember tip that pulses, grey ash, a thin smoke trail curling off the tip. Every 8-14 s it
    puffs by itself (the ember flares, then a soft cloud from your mouth, a quiet puff sound); {use} with empty
    hands, away from any game, the exit and a seat, takes a puff (the "{use} puff" chip shows then). It burns down
    over 3.5 minutes, getting shorter, then it's out (OUT or leaving puts it out too).
  - **Networking:** no entity: the server keeps who has one and how long, and sends the set when someone lights, puffs
    or puts out (plus a 5 s refresh); late joiners get it. Every client draws everyone's.
  - **Fair:** cosmetic only. The smoke is light (small, mostly see-through, gone in ~2.5 s) and drawn on its own render
    layer (19) that the casino's close camera leaves out while any machine or table has the camera, so it can never
    cloud someone's reels, cards, dice or race. Labs `casino_cigar` (buy, refusals, puffs, burn-out, the layer) and
    `casino_cigar_net` (a real client buys by clicking and puffs with {use}; the host sees it on the client's head).
- **Coming in** (2026-12-03, the owner: "it looks like 2 things are layered on top of each other when you enter the
  casino"): Earl's daily stack popped "+1,000 CHIPS" over your head, which from the foot of the stairs sat right on the
  SMUCKO'S / KARAOKE neon. The pop is gone: the wallet card counts the chips up and pops "+700" by CHIPS. (Grandma's
  pity stack pops just "GRANDMA" over your head; the number is on the wallet card.)

### The drinks
| Drink | Price | Buzz | Extra |
|---|---|---|---|
| **Suds** (a foamy mug) | 10 | +18 | You get a foam moustache for 20 s |
| **Pacifico** (a clear lager bottle, yellow label) | 10 | +26 | Added at the owner's request (2026-11-28 playtest); the one real drink name on the menu |
| **Bubbly** (a fizzy flute) | 15 | +22 | Giggly hiccups for a while |
| **Swamp Juice** (green, glowing) | 20 | +5 to +30, random | "Earl's mystery recipe" |
| **Hot Sauce Shot** | 25 | +30 | You breathe a puff of fire 5 s later (cosmetic, plus a small shove to whoever's in front of you) |
| **Moon Milk** (it floats) | 30 | +22 | Floaty jumps (low gravity) for 15 s |
| **The Grandma** (her punch, in a teapot) | 50 | +50 | Only sold if Grandma likes you (you didn't get caught cheating today) |
| **Water** | free | -20 over 10 s | Clears hiccups |
| **Coffee** | 5 | -40 over 15 s | Jitters: the "panic" voice effect and a little faster turning for 15 s |

(As built, 2026-11-28 playtest "make the drinks stronger": the buzz numbers above are about 1.5x the first
version, buzz wears off at 1 per 4 s instead of 1 per 3 s, the tipsy / buzzed movement is a bit wobblier
(still inside the sway 0.35 / lag 0.2 s caps), and the screen caps are roll 4 deg, double vision 1.2%,
FOV 3 deg, reached earlier.)
| **Pickle juice** | 5 | 0 | Cures hiccups right away. Disgusting face. |

### The Buzz meter (server-side, per player)
`buzz` from 0 to 100, kept on the server in the casino part and synced as one byte per player (only when it changes by 1 or more).

| Level | Buzz | Vision (only your screen) | Voice (everyone hears it) | Movement (server) | Others see |
|---|---|---|---|---|---|
| Sober | 0-19 | nothing | dry | normal | |
| **Tipsy** | 20-44 | warm tint, saturation +10% | `tipsy`: pitch 0.96, faint chorus | slight drift while moving (sway 0.10) | rosy-cheek glow, a little bubble trail |
| **Buzzed** | 45-69 | + gentle camera roll ±1.5°, slow colour drift, light double vision (offset 0.4% of the screen) | `drunk`: pitch wobbling slowly 0.90-0.98, chorus, low-pass at 3 kHz (mushy) | sway 0.22, 0.10 s input lag, less grip (overshoot), slower turning | visibly wobbly, "hic!" bubbles |
| **Wasted** | 70-89 | + roll ±3°, double vision 0.9%, edge blur, a slow FOV "breathing" ±2° | `drunk` turned up: pitch 0.86-0.97, more chorus, a slight slapback | sway 0.35, 0.20 s lag, a weak self-righting spring (big wobble), **sprinting can trip you** (15% a second → you fall over for 1.2 s) | stumbling, swirly eyes on the name tag |
| **Legless** | 90+ | the screen fades to black for the nap | snoring (others hear a snore loop from you) | **you pass out**: you fall over for 8 s and wake at buzz 60 | you're a limp body; others can carry you (and will) |

**Caps** (what keeps this fun and not nauseating):
- Camera roll is never more than 3°. Double vision is never more than 0.9% of the screen. The FOV change is never more than 2°.
- Every wobble uses smooth, irregular noise (no strong single rhythm) at low amplitude.
- There is **no forced camera yaw/pitch drift**, so your aim stays yours. The only aim effect is a little jitter added to throws.
- Input lag is never more than 0.2 s, and sway never more than 0.35 of stick strength.
- Passing out is the hard ceiling: you can't drink past Legless; Earl cuts you off ("You're done, pal.") for 60 s afterwards.

**Sobering up:** buzz drops by 1 every 3 s on its own (Wasted to sober in about 3.5 minutes, roughly one match's lobby gap).
Water and coffee speed it up (see the table). A nap (passing out) resets you to 60.

**Hiccups:** at Tipsy and above, every 6-20 s: a hiccup sound from you (3D), a tiny 0.25 m hop, and a "hic!" bubble. At Wasted, a hiccup
in the middle of a sentence also adds a 0.3 s pitch jump to your voice. Water or pickle juice clears them.

**Accessibility:** a new setting, **Settings > Video > Screen effects: Full / Reduced / Off** (default **Full**, already capped
as above). Reduced = only the tint and vignette, with no roll, no double vision, no FOV change. Off = nothing on screen except a small mug
icon. The same setting quiets any future screen shake. It only changes **your own screen**: others still hear your voice and see you
stumble, and the movement effects always apply (they're the game, not a camera effect).

### How each effect is built
- **Vision** (client only, never networked): a full-screen `ColorRect` with a `canvas_item` shader on the HUD canvas layer,
  sampling `hint_screen_texture`. It adds a tint plus hue drift, a vignette, double vision (the screen sampled again at a noise-driven
  offset, 35% blend) and a 5-tap edge blur. The roll and FOV breathing come from a small `extra_roll` / `extra_fov` pair added to
  `scripts/camera_rig.gd`. That's a shared file, so it's a two-line hook for the orchestrator. Every value is driven by your own buzz
  byte (smoothed).
- **Voice** (the voice-effects API, listener side): add `tipsy` and `drunk` to `Voice.EFFECTS`. The lobby's
  `voice_fx(pid)` hook returns `tipsy` / `drunk` / `""` from the casino's buzz table (Legless = the snore loop plays instead).
  The pitch wobble is a `_process` that moves `AudioEffectPitchShift.pitch_scale` on the shared `drunk` bus. Everyone who is
  drunk shares the bus, so they wobble in sync, which is honestly funnier. If Voice effects are off in a player's settings,
  they hear everyone dry, as designed.
- **Movement** (server): one small hook in `scripts/entities/player.gd` (a shared file, so it's for the orchestrator/grab-overhaul
  owner): a generic `p.mods` dictionary `{"sway": 0.0, "lag": 0.0, "grip": 1.0, "upright": 1.0}` that `_server_step`
  applies to `mv` (a lag ring buffer + a perpendicular noise wander, even while standing still), to `accel` (grip), to the
  self-righting torque (upright: 1400 down to 800 at Wasted, which makes the built-in wobble bigger), and to the yaw lerp. The casino
  part writes `p.mods` from buzz; anything else that wants "dizzy" or "slippery" later can reuse it. Trips and passing out
  use the existing `p.knock(t)`.
- **Grab/slap/throw:** at Buzzed and above, a grab misses 20% of the time ("grabs the air"), throws get aim jitter up to 8°, and
  slaps turn into haymakers (below).

### Bar comedy
- **Bar fights:** at Wasted, your {slap} becomes a **haymaker**: 1.5x the knockback, a slower wind-up, and a 35% chance to whiff,
  spin around and fall over yourself.
- **Uncle Rick (the bouncer):** knock 3 different people over within 20 s, or pass out **on the craps table**, and Rick
  walks over, grabs you, carries you up the stairs and **throws you out into the yard**. You're "86'd" for 60 s: the cellar doors won't open
  for you and they show a little sign with your name. It's clear, it's fair, and it's very funny to watch.
- **Toasts:** when 3 or more people within 3 m take a sip within 2 s of each other: **CHEERS!** A clink sound, confetti, and the house gives
  each of them 10 chips (once a minute each). No new button: everyone just presses {use} together, and voice chat does the
  counting ("one, two, three...").
- **Karaoke:** a little stage on the north wall with a mic stand, a spotlight and a disco ball. Step on the stage mark and you
  get a **voice range boost to the whole room** plus a dedicated echo zone. No lyrics on screen (no copyright problems, no popups);
  people sing whatever. A **tomato bucket** by the stage stocks pies (`stock_pies`) for the audience. Drunk karaoke with the
  slur effect is the headline feature of the whole casino.
- **Carrying the passed-out:** a Legless player is a limp body, so friends can carry them onto the Human Peg Drop ladder. (Gone: the Peg Drop drops a ball now, 3.7.)

### Does drunk carry into the next match?
**No, apart from a tiny bit.** Buzz is set to 0 when a match loads (the lobby part is freed, and the matches never read
buzz). Movement, vision and voice are all sober. The tiny bit: anyone who was Wasted or worse when the vote locked
gets **hiccups for the first 20 s of the match**: a sound and a hop, no control effect, and a "hic!" bubble everyone sees.
It's a callback joke, and it can't decide anyone's match. (Carrying real effects into matches would make the casino a way
to sabotage yourself or, worse, a reason to avoid it before an important game.)

### Tone
This is cartoon party drinking among adult friends: mugs of foam, a glowing green swamp drink, a teapot of Grandma's punch.
No real brands, no real drink names, no realistic bottles or labels, no drink counts on the scoreboard beyond the jokey "THE HOUSE
THANKS YOU". Water and coffee are on the menu and free or cheap.

---

## 5. The look and the layout

### The floor plan (interior 30 x 24 m, centred on `CASINO = (0, 0, -160)`; north at the top)
```
 +-----------------------------------------------------------------------------+
 | PRIZE CAGE    [  KARAOKE STAGE  ]   HIGH ROLLERS board            PEG DROP  |
 |  (chips ->                (disco ball)                         (9 m board,  |
 |   wearables)                         CRAPS PIT (Dale)        bowling ball)  |
 |   (as built 2026-11-29: craps moved here, between the wheel and the bar's north end)  |
 | S                                                                         B |
 | L   PACHINKO x3          +-----------+                                    A |
 | O                        |  ROULETTE |                                    R |
 | T                        |  wheel on |                 SNAIL DERBY tote   | |
 | S   (8 machines,         |  platform |                                    E |
 |  jackpot counter)        +-----------+                 stools  stools     A |
 |                         [ walk-on bet mat ]            Earl's back shelf  R |
 |                                                                           L |
 |   BLACKJACK (Grandma)       (open floor: the way to the Rec Room)  bead curtain -> '|
 |                                                          POKER back room S |
 |  Uncle Rick  [STAIRS up to the yard / cellar doors]       (M5)             |
 |  (as built: BIG SPIN on the west wall south of the slots, SW corner)       |
 +---------------------------------+ ARCHWAY "THE REC ROOM" +----------------+
                                   |                                          |
                                   |  HI-LO                  TREEHOUSE CLIMB  |
                                   |                                          |
                                   |  KENO                 CROSS THE STREET   |
                                   |                                          |
                                   |     ( 4 stations )   BALLOON POP         |
                                   +------------------------------------------+
   THE REC ROOM (as built 2026-11-29): x 2.6..15, z 12.4..28.4, through the archway in the south wall (x 4.5..10).
   (2026-12-03: craps and the Snail Derby moved to THE BACK ROOM, x -15..-2.6, z 12.4..30.4, through a doorway in the
   south wall at x -6.6..-3.0, west of the stairs; the humidor stands where the derby console was. Section 3.17.)
```
- **Walking lines:** you come down the stairs at the south and see the wheel straight ahead, the neon bar on the right, and the
  blinking slots on the left. Everything is visible from the door, so there's no confusion about what's in here.
  (2026-11-29, the owner: "Craps needs to move, it's blocking access to the other room": the pit stood between the
  stairs and the Rec Room archway. It's in the open north-east floor now (`Layout.PIT` (6.5, -7)), and the Peg Drop
  moved 0.3 m west (its right post was flush with the east wall and z-fought). `casino_layout` checks a clear 2 m
  lane from the foot of the stairs to the Rec Room archway, along the bar, to the cashier and to the stairs.)
- **The style:** the same toy diorama look as the yard, with a casino palette: deep green felt, burgundy carpet with a gold
  pattern (one tiled texture), warm brass, candy-coloured machines. Kenney furniture models for stools, the bar counter,
  lamps and plants; everything new (wheels, slot cabinets, pachinko) is built from simple shapes with the project's toon materials,
  so it fits next to the Kenney pieces. Neon signs are emissive text labels with glow.
- **Lighting** (client side, coordinated with the look-lighting owner): when your character is inside the casino zone, your
  camera gets a **casino `Environment` override** (`Camera3D.environment`: darker ambient light, stronger glow, a warm grade) and the sun's
  energy is turned down on your machine. Warm `OmniLight3D`s hang over each table. Outside, nothing changes. It costs nothing
  on the dedicated server.
- **Sound:** a quiet lounge loop (own track, low volume, only inside), slot jingles, the roulette ball rattle, the dice clatter,
  Earl's grumbles. Every sound is 3D at its table so the room has a soundscape, not a wall of noise.

### Your own labels (as built, 2026-12-04)
The owner: your own CHAMPION / LOSER title "covers signs" in the normal view, not only on the machine cameras. Anywhere
in the casino (or seated at one of its seats) your own floating labels (the title, the name tag, your buzz marks) are
on render layer 20 (`SELF_LAYER`), which neither the orbit camera nor the close camera draws while you're down here;
everyone else still sees them, your body is drawn as usual, and up in the yard it all comes back. Lab `casino_selftag`;
`casino_enter` checks your body comes back after a machine.

### The game camera (as built, 2026-11-28 playtest: "camera should focus on the game when active")
Every table frames its game while you play it and gives the orbit camera back the moment you stop:
slots and blackjack (while you play / sit), pachinko (at the cabinet), the cashier (at the window), roulette
(top-down on the wheel while it spins, if you're at the table), the Big Spin (face on while it spins, if
you're at the pads), the Snail Derby (the whole track during the race, if you have a bet down or are at its console), craps
(from behind Dale's tray while the dice are in the air), the Peg Drop (the board, following your ball down). Each table answers
`focus_xf(p)`; casino.gd pulls it every frame, so nobody can be left in a fixed camera, and `--cam`
screenshots keep theirs. `--lab=casino_camera` checks every table takes and gives back the camera.

### Enter to play (as built, 2026-11-29, evening)
The owner: "In the casino, if I aim at the buttons for a machine it gives me the control info for each button...
Looking at a game the only prompt should be 'Play' or something to enter the game, and only then should I be able
to look closer at the buttons. Also, I don't like all the remaining floating text."
- **Places:** every table is made of places, taken from its button ids: a console / machine / station with a
  prefix ("s2.hit" is blackjack place s2, "m1.spin" slot machine m1, "c0.red" roulette console c0); a table without
  prefixes is one place (the Big Spin's stand, the Snail Derby console, the Peg Drop stand, the bar rail, the prize
  counter, the cashier, each Rec Room machine).
- **Outside a game:** the crosshair picks a place's PLAY zone (`buttons.gd`: an invisible box round its buttons,
  tilted with the console, plus anything the table adds in `play_zone()`, e.g. the Big Spin's whole wheel), within
  3 m of you. The only label is the chip "[LMB] Play   ROULETTE" (the game's name from its {scores} card). No
  button names, no "not now", no outlines; your grab is masked so the click never grabs the stool next to it.
- **Entering:** the click asks the server (`s_enter`); it puts you at that place, or the nearest free place of the
  same table within reach when it's taken (a prefixed place holds one player; one-place tables are shared, the
  table decides as before), else refuses with a clunk. Then the table's focus camera takes over (`focus_xf`, as
  before), and only that place's buttons hover (name + "[LMB] press") and press.
- **The server knows who's in what** (`btn.inside`): a press on a machine you haven't entered is refused
  ("outside"). Bots and labs go through `btn.use(pid, tid, bid)`, which enters that exact place first.
- **Leaving:** {jump}, walking away (more than 4.6 m from your place's buttons; the server drops you past 5.6 m),
  UNSTUCK or any teleport. You're back to "[LMB] Play"; a table you left keeps its watch views to itself until you
  enter it again. `[LMB] press  [Space] leave` shows while you're in.
- **No floating text:** the floating key-hint signs over every table ("THE BIG SPIN: aim at a button..."), the
  status boards floating over the Big Spin, roulette, craps and blackjack, the rules plaques on the blackjack and
  poker felt, and the how-to lines printed on consoles ("TYPE A BET, PICK A SEGMENT, SPIN", "BETS ON THE COME-OUT
  ROLL ONLY", ...) are gone; the {scores} card says it all. Kept: LEDs, prices and pay lines on buttons and
  consoles, table names on marquees and neon (the Big Spin's name is a flat plate over the wheel now), blackjack's
  hand totals (lying flat on the felt now), the craps POINT puck, the High Rollers board, the bar rail, NPC name tags.
- **Your own labels:** while a machine has your camera, your floating CHAMPION / LOSER title is hidden from it (on
  your screen only), watch views included; your body is hidden in the eyes-over-the-console views as before.
- Lab: `casino_enter` (outside only Play, also at the Big Spin's wheel; presses refused until you enter; enter by
  the client path; the buttons then hover and press, other consoles / tables still refused; {jump}, walking away and
  UNSTUCK take you out; a taken place gives you the next one, a strict enter is refused).

### Machine buttons (as built, 2026-11-29)
The owner: "I want the casino machines/games to have interactive buttons. I don't want to walk into some space on
the floor... we should be interacting with the machines themselves."
- **What:** the slots, the Big Spin, blackjack and the cashier are played with chunky 3D buttons that are part of the
  machine (`casino/buttons.gd`): a cap on a dark bezel with its glyph, a small collider on physics layer 23 that only
  button picking looks at (it blocks nothing). Wave B converts the rest (roulette, craps, derby, pachinko, the Peg
  Drop, the bar, the prize cage) with the same framework.
- **Hover** (once you've entered the machine, see "Enter to play"): the ray from the current camera through the
  crosshair, up to 3 m from your body, not behind a wall:
  the button gets a glowing outline and the label under the crosshair says "SPIN BUTTON" and "[LMB] press" (the key
  for the device you're on). The server is told what you aim at, so that {use} isn't also read by a stool or a door.
- **Press:** {use} sends (table, button) to the server; `btn.press()` checks reach, line of sight from your head,
  that the table says it's enabled, and 8 presses a second; then everyone sees it dip in with a click and the
  table's `on_button` runs. Bots and labs press by id through the same function.
- **The bet keypad** (`casino/keypad.gd`): 1-9, C, 0, 000, an LED with MIN / MAX, and MIN 1/4 1/2 ALL. Your pending
  bet lives on the server, per player per machine, mirrored to you; typing appends (capped at MAX; the first digit
  after a preset or a bet starts a new number), C clears, 1/4 and 1/2 take that share of your chips or the table
  max, ALL is your chips capped at MAX; under MIN or over your chips the LED says "Invalid" and the machine won't
  take it. Bets: slots 10-100, Big Spin 10-250 (500 riding), blackjack 10-250.
- **No screen text at these tables** (the owner, same day: "I don't like reading a random text line on my screen"):
  the LED says your bet, NOT ENOUGH CHIPS, IN USE, YOUR TURN 14, WIN +50; wins pop up over the machine; the game
  card is not shown. The only screen text is the hover label. (The world hints that used to fade in over each
  table are gone since the enter-to-play change.)
- **Camera:** entering takes the machine and moves the camera to your eyes in front of it (your own body is
  hidden from that camera, on your screen only); you still look round with the mouse / stick, so the crosshair aims
  at the buttons. Walking out of reach frees the machine and gives the orbit camera back. Nothing holds you in place.
- **Per table:** slots (4 machines now): a slanted console with the keypad, a big green SPIN, and the lever's ball
  is a button too. Big Spin: a stand in front of the wheel, a button per segment puts your keypad bet on it (each
  segment still returns 96%), a long SPIN (since 2026-12-03: pressed by players with chips riding; see "Fair play"). Blackjack: six places, each with a console on the rail
  (keypad, PLAY / HIT / STAND / DOUBLE lit only when legal; PLAY takes the place, walking away gives
  it up and stands a live hand). Cashier: BUY $10-$100 and CASH OUT $5-$50 pick an
  amount (shown on the counter's LED), CONFIRM does it.
- **Wave B (as built, 2026-11-29):** roulette (3.2), craps (3.3), the Snail Derby (3.5), pachinko (3.6), the Peg Drop
  (3.7), Earl's drink rail (section 4) and the prize counter (below) got the same treatment: no floor pad, mat or
  step-up is left in the room, and no table shows a game card or a prompt line.
- **The prize counter:** a counter ledge along the outside of the cage's wire, under each prize its name and price
  and one button: BUY (trade the chips, wear it), then WEAR / OFF once it's yours; BUY is lit only when you have the
  chips. An LED on the counter front shows your chips; PRIZE! and refusals flash on it.
- Labs: `casino_buttons` (hover from real camera poses, refusals for range / sight / disabled / rate, the keypad,
  a Big Spin and a blackjack hand played only with buttons, then a stage per wave B table: roulette, craps, derby,
  pachinko, the Peg Drop, the bar, the prize counter); the table labs press by id.

### HUD and prompts (placeholders only; no new buttons, no popups; superseded 2026-11-29 by the machine buttons: no table shows the card any more)
- **As built (2026-11-28 playtest: "Overall UI change for how the casino games work would help"):** at any casino
  game the prompt line becomes one **game card**, the same at every table (bottom centre, like the Team LTW prompt
  pill): the game's name and your bet / what's riding on top, how to play in one line, then what the buttons do
  right now (highlighted when something's happening: NO MORE BETS, FEVER, THEY'RE OFF). Each table's `panel(p)`
  fills it; casino.gd draws it and hides the HUD's own prompt line under it. `--lab=casino_ui` visits every game.
  The per-table prompt strings below still exist (bots, labs) and match the card's button line.
- **The top-right wallet** shows the chip count next to Smuckbucks, but **only inside the casino** (`chip` icon + number).
- **The buzz indicator:** a small mug icon under the chip count that fills with foam (4 steps), with bubbles when you have hiccups.
- **Prompts** (from the casino part's `prompt(p)`, using the device-following placeholders):
  - `{use} go down to SMUCKO'S` (cellar doors) / `{use} back up to the yard`
  - Slots, Big Spin, blackjack, cashier, roulette, craps, the Snail Derby, pachinko, the Peg Drop: none (machine buttons, above)
  - Bar: none at the rail (machine buttons); holding a drink, {use} sips (the mug's own label says FULL / 2 SIPS LEFT...)
  - Prize counter: none (machine buttons)
- **The world boards** carry the table state: the craps POINT puck, the Snail Derby odds, the jackpot counter, High Rollers
  (2026-11-29: the floating status boards are gone; see "Enter to play"). Results show as win effects and a chip-count change.
- **Casino-wide callouts:** only wins of 20x or more, the jackpot, and the bouncer throwing someone out. One line in the HUD's
  event feed, at most one every 10 s.

### Bug pass and odds audit (as built, 2026-12-03)
**Chips of people who leave are never lost or paid twice** (friends lost chips to bugs before):
- A Rec Room round (Hi-Lo, Keno, Climb, Cross) and BALLOON POP cash out at the multiplier you had when you
  disconnect or the lobby closes, like walking off (they gave back only the stake).
- A result or refund in the ~0.5 s between a disconnect and the leaver refund lands in the wallet that refund saves;
  one after it pays only what's still owed (escrow short of the stake = already given back). `casino.credit()` pays
  someone who has gone straight into their wallet file (or their new session if they're back).
- Poker: an all-in player who walks off or drops stays in the hand (nothing left to decide); what it wins is credited
  to them, even if someone else has sat down at the place.
**Nothing farms Smuckbucks** (chips above 1,000 cash out at 20:1):
- CHEERS paid 10 chips a minute each to three people sipping free WATER: it pays once per drink and never more than
  the drink cost.
- Grandma's pity stack paid 100 chips every 10 minutes to someone whose whole stack sat at the poker table: bust =
  wallet + every table's escrow. The daily top-up counts bets riding too (bet it all on roulette, run up the stairs
  and back down before the spin: the top-up came on top).
- Snail Derby: slapping the bar could change the winner (a long shot + slapping every leader back: about +4,000 a
  race). The winner is drawn at post time at the posted odds and never changes: a slapped winner rests, then sprints
  to its old finish time. No race card returns over 95% (rounding and the 2..8 clamp posted up to 107%).
- Blackjack reshuffles at half the shoe (counting cards with a 10-250 spread could beat its ~0.9% edge at 75%).
**The odds, game by game** (what a bet returns on average; labs in brackets):

| Game | Return | Notes |
|---|---|---|
| Slots | 94.6% (90.6% paytable + ~4% jackpot) | progressive pot: at a huge pot a max bet is +EV for a while, like a real one; bounded by the cashier's 100/day (`casino_slots`) |
| Roulette | 94.7% every bet | 19 pockets, a number pays 17:1, even bets lose on 0 (`casino_odds`) |
| Big Spin | 96% every segment | (`casino_games`) |
| Snail Derby | ~88% a card, never over 95% | nobody can touch a race (`casino_fair`, `casino_games`) |
| Craps | 98.6% pass, 98.6% don't (12 pushes) | real dice; bets on the come-out only (`casino_dice`) |
| Blackjack | ~99.1% with basic strategy | 6 decks, S17, 3:2, peek, double any two, no splits; reshuffle at 50% (`casino_fair`) |
| Poker | 100% (player against player, no rake) | free chips stay free across the table (`casino_poker`, `casino_fair_poker`) |
| Pachinko | 92% | (`casino_pachinko`) |
| Peg Drop | 92% | (`casino_pegdrop`) |
| Hi-Lo / Balloon / Keno / Climb / Cross | 94.5% / 93.9% / 92.9-95.9% / 95.6% / 94.6% | (each game's lab) |
| Scratchers | ~90% | (`casino_odds`) |

Closed 2026-12-03 (see "Fair play"): poker chip dumping. Friends could lose their free daily 1,000 to one player at the poker table,
who can then cash chips above 1,000 out (at most 100 Smuckbucks a day, the cashier cap). Chips moving between friends is
what poker is; stopping it would mean poker winnings that can't be cashed out.
**No screen text:** every casino message that used to be a line on the screen (the daily stack, Grandma's chips, TIPSY,
CUT OFF, EMPTY, CHEERS, SING!, 86'd, LAST CALL, a round, Grandma's round, JACKPOT) pops up in the room over the bar,
the machine or a head (`casino.pop`, `win_fx.word`); big-win callouts go on the High Rollers board for 30 s ("JUST
NOW"). LEDs: "WIN 125" is what a machine paid, the floating "+100" what you gained. Labs: `casino_fair`,
`casino_gone`, `casino_quiet` (`casino/fix_lab.gd`).

---

### Bug pass 2 (as built, 2026-12-03, evening)
- **Quitting can't beat the house.** A player who dropped got their escrow back within half a second, and the table
  still paid any win on top (settle pays what's owed past the refund), so quitting once the ball was away, the cards
  were dealt, the snails were off or the Peg Drop ball was in the air turned every loss into a refund. Now each table
  says (`table.gd on_gone(pid)`) whether anything of theirs is decided: roulette, the Big Spin, the derby, craps and
  blackjack give bets back only before the spin / the bell / the come-out roll / the deal (and take them off the felt);
  slots, pachinko, the Peg Drop, the Rec Room and BALLOON POP always settle. A riding bet settles as usual and
  `casino.credit` puts a win in their wallet file (or their new session). Chips still riding from before a reconnect
  count as theirs (`held_total`), so no pity stack or top-up lands on top of them. Lab `casino_ride`.
- **Roulette stacks reach everyone.** They rode in the unreliable state packet; 20-odd stacks went over the MTU (a
  6-bot smoke showed it) and a fragmented unreliable packet is lost when any piece is, so the felt and YOURS went stale.
  They now go packed (3 ints a stack), reliably, when they change. Lab `casino_net`.
- **Big Spin late joiners** saw the wheel on segment 0 whatever the last result; the state carries the resting angle and
  someone joining mid-spin gets the spin that far along. Lab `casino_net`.
- **The casino smoke** only ever ran ~15 s of casino: its bots voted a match in. They don't vote now (`--bot-vote=none`).
- **Framing (screenshots of every game, `--lab=casino_show --play=tid:bid`):** the Big Spin, pachinko, Peg Drop and
  Treehouse Climb console cameras put the lower keypad rows and some game buttons (GRANDMA / SMUCK, NUDGE, DROP,
  CLIMB) under the key chips at the bottom of the screen (the close camera is a 50 degree lens). Each camera now sits back / up a little or
  looks a little lower, so the whole console clears the chips. The Rec Room machines' bet LED ran 5 cm under the keypad
  (it hid "BET 10-100" and half the number): narrower, between the keys and the presets. The roulette tip still told
  you to slap the platform (gone with fair play).

### Fair play (as built, 2026-12-03)
The owner: "Nothing in the casino should be open to be messed with by others. I want them to actually be able to gamble
fairly here. We'll find a way to add hijinks on the side like the bar or something." So **no player can affect another
player's game, bet, camera, buttons, chips or outcome**, and everything below is checked on the server.
`scripts/lobby/casino/fair.gd` (owned by the casino), labs in `casino/fair_lab.gd`.

| Hole | Closed by | Lab |
|---|---|---|
| Slapping, shoving, grabbing / carrying someone at a game; throwing a mug, a scratcher or a person at them; a ragdoll or a walker bumping them off their place | **The guard:** everyone in a place (buttons.gd `inside`, every table but Earl's drink rail) gets meta `touch_only` = their own id, which `player.gd` honours (grab candidates and slaps skip a body whose `touch_only` is somebody else; 3 checks, the only core change), and collision exceptions with every other player and loose casino prop within 4.5 m, so nothing hits them and they can't be pushed off. Anyone already carrying them drops them. Step out ({jump}, walk away) and you're touchable again. | `casino_fair_touch` (slap, grab, shove, a thrown mug and a thrown player at someone spinning a slot: no movement, no knock, still in, still theirs, the reels pay what was rolled; then the control: stepped out, a slap knocks them) |
| Someone standing in front of your machine camera, a mug on the cabinet in front of the reels | **The veil (client):** while a machine's camera is yours, any other player or loose prop in a cone in front of it is hidden from it, on your screen only: at your eyes over a console out to just past the console (so the players across a poker or blackjack table stay in sight: they're the game), in a table's watch view (the spinning wheel, the race, the Peg Drop board, the dice) 8 m out. | `casino_fair_view` |
| A crate or a mug on your console, someone at your elbow, blocking your presses | Button line of sight (`buttons.gd` `solid_hit`) looks through players and every loose body: only the room blocks it | `casino_fair_touch` |
| Knocking the craps dice in flight (a slap to the rail, a thrown mug, a dive into the pit) | The dice are `touch_only` -1 (nobody grabs or slaps them) and pass through every player and every other prop: only Dale's throw, the felt and the padded wall decide a roll | `casino_fair_dice` |
| Slapping the bar to make a snail rest (Snail Derby) | Gone. A slap on the bar is a slap on the bar | `casino_games`, `casino_fair` |
| Slapping the roulette platform to shake the wheel | Gone (it was cosmetic, but it shook everyone's view) | |
| Stepping into someone's place while they step back (their slot machine, their blackjack or poker place, their pachinko cabinet, their BALLOON POP station with chips riding) or in beside someone at a one-player Rec Room machine | `table.owner_of(place)`: `buttons.gd` won't put anyone else in a place that's somebody's (the Rec Room machines are one player's from the moment they step up) | `casino_fair_places` |
| Pressing someone else's buttons | Already closed: a press needs you to be in that place, and every table checks it's yours (`button_enabled`) | `casino_enter`, `casino_fair_places` |
| A bystander spinning the Big Spin while you're still betting; one bettor's SPIN NOW cutting everyone's roulette clock | Big Spin: SPIN needs your chips riding; it spins when everyone riding has pressed it, else the first press starts 8 s of last bets (the riders' LEDs say SPIN IN 8). Roulette: SPIN NOW is "ready"; the clock is cut to 3 s once everyone riding pressed it | `casino_fair_shared` |
| A craps shooter sitting on the dice with a point on (everyone's bets stuck) | After 25 s, Dale rolls for the shooter | `casino_fair_shared` |
| Someone grabbing your scratcher and scratching it (the win went to whoever scratched) | A scratcher is `touch_only` its buyer until it's scratched (then it's litter); only the buyer scratches it, and the win is theirs | `casino_fair_touch` |
| Walking over a jackpot winner's sprayed chips (anyone could bank them) | Only the winner banks them; what they don't pick up is credited to them when the lobby closes | `casino_slots` |
| Hole cards | Already closed: the blackjack hole card never leaves the server until it's turned, poker hole cards only go to their owner | `casino_poker`, `casino_cards` |
| Poker chip dumping (friends lose their free daily 1,000s to one player, who cashes them out) | **Free chips stay free** (below) | `casino_fair_poker` |

**The poker rule (the least intrusive one we found):** the house gives chips away (the daily 1,000, Grandma's pity
stack), and the cashier already refused the free 1,000 (only chips above it cash). Poker is the only place chips move
between players, so it's the only place that needs anything: **free chips stay free when they change hands.**
- A buy-in takes your cashable chips first, then your free ones (the first 1,000 always count as free, plus your
  `chips_gift`); the stack remembers how many are free. Every chip into the pot carries its owner's share, a pot pays
  out at the pot's share, and whatever you stand up with brings its free part home: `chips_gift` (`casino/chips.gd`
  `take_free` / `receive`; the wallet field is signed with the backup). Disconnects, refunds, an all-in that ran out
  after you walked off and the lobby closing all carry it (`casino.free_held` follows the stacks like the escrow).
- The cashier's floor is 1,000 + `chips_gift`. The High Rollers board's stack doesn't count it (dumped chips don't win
  a night prize either).
- Free chips play like any other chip: bets, drinks, prizes, more poker. What they **win at a house game** is yours to
  cash, exactly like the daily stack's winnings always were; losses eat the gift first.
- So: three friends dumping their 1,000s on D give D 2,000 chips that won't cash (D's cashable stays 0); chips someone
  **bought** with Smuckbucks and lost to you at the table do cash. Dumping is now worth exactly what each friend could
  have made by free-rolling their own 1,000 at a house game, under their own daily cap: nothing extra.
- Why not the alternatives: blocking poker winnings from the cashier altogether punishes honest winners of bought chips;
  per-day caps on poker winnings can be split over days; tracking every chip's origin through the house games too would
  stop the daily stack's winnings from cashing, which the cashier rules always allowed.

**Kept as they are (decisions):**
- **Drinks:** buzz only comes from your own sips (a round from the bell or GRANDMA's round puts a mug in front of you; you
  don't have to drink it), so nobody forces a drink on anyone. Drunk controls are your own doing. Mugs on the bar are
  fair game (the bar is the hijinks corner): a stolen drink is a bar gag, and a mug thrown at someone playing passes through.
- **Shared tables stay shared:** blackjack deals from one shoe (another player's HIT changes which card you get next, as in
  any casino; it doesn't change the odds), BALLOON POP is one balloon for everyone, the craps shooter picks when to roll
  (as in a real casino). None of these let anyone steer an outcome.
- **Poker collusion** between players at the same table (two friends talking hole cards over voice) can't be stopped by
  code; with no rake and free chips staying free, it can't print Smuckbucks either.
- **Earl's drink rail isn't guarded** (you can be slapped while ordering), the bar, the karaoke stage and the floor stay open.

**Hijinks on the side (ideas, not built):** the owner wants the chaos somewhere that doesn't touch anyone's bets.
- **Snail heckling at the bar:** a seventh "house" snail nobody can bet on that people *can* slap and trip (the old
  meddling gag, moved out of the betting).
- **Bar brawl ring:** a taped square by Earl's where slaps hit harder and Uncle Rick doesn't count knock-downs.
- **Mug sliding:** shuffleboard with empty mugs down the slick counter, a free points board (no chips).
- **Tomato bucket at the karaoke stage** (in the original plan, M4): throw at the singer, never at the tables.
- **Prank drinks:** buy a SWAMP JUICE that only appears in someone's hands when they *leave* a game (never mid-game), and they
  choose whether to sip.
- **Peanut gallery:** spectators heckle a table with emotes / thrown confetti that the players can switch off (veil).

## 6. Networking

- **The shape:** `scripts/lobby/casino.gd` is one lobby part (the `part.gd` pattern from lobby-toys: `build()` on every peer,
  `server_start()`, `tick(dt)`, `prompt(p)`, with the part's own RPC helper). Each game is a small class in
  `scripts/lobby/casino/` (`slots.gd`, `roulette.gd`, `craps.gd`, `wheel.gd`, `derby.gd`, `pachinko.gd`, `pegdrop.gd`,
  `bar.gd`, `blackjack.gd`), owned by the casino part. `build()` is deterministic (no `randf()`), like every level.
- **State:** each table keeps a small dictionary and sends it **reliably when it changes** (phase, timer end time, bets as
  `[pid, kind, amount]`, results). Joiners get every table's state once.
- **Physics bodies** (the roulette ball, the dice, chip props, mugs, roulette tokens, derby snails) are
  normal entities through `game.spawn`, synced by the existing snapshots. Chip props are capped at 60 in the room; any extra are
  paid out directly.
- **Simulated on the server, drawn on clients:** the pachinko and Peg Drop balls (one packed int per ball: the launch, which
  every peer replays through the same deterministic sim), the Big Spin and the Snail Derby (start state + seed + an event list, played back the same way on every client).
- **Wallet:** the new `chips` fields and two RPCs, `casino_bet` and `casino_order` (a drink), both validated as in section 2.
  The `_c_wallet` message gets the chip count.
- **Bandwidth goal:** under 8 KB/s extra per player with 12 people in the casino (checked by `casino_load`).

---

## 7. Labs (headless, `./lab.sh <name>`)

1. **`casino_wallet`**:
   - The daily top-up: to 1,000, only once a day, and never lowering a balance above 1,000.
   - Pity stack timing.
   - Bets come out of the balance into escrow; a teardown refunds them.
   - **Rejected bets:** over the balance, outside the betting window, out of range, a negative or odd amount, a bad table id, too many in a second.
   - A signed backup restores chips; an edited one is ignored.
   - The nightly payout pays the right people the right amounts, once.
2. **`casino_odds`**: 200k slot spins, 50k Scratchers and 20k pachinko balls (sim only, fast) land inside their
   target returns (±1.5%). 300 real Jolt roulette spins at 4x physics speed: every spin resolves within 20 s, and a chi-square test
   over the 19 pockets passes. 200 Big Spin sims match the segment weights.
3. **`casino_dice`**: a bot shooter throws 300 times. Every throw resolves to a valid total, a NO ROLL or OFF THE TABLE within 6 s. Placed
   dice never count. A forced cocked die gets re-rolled. The pass/don't-pass maths for a scripted sequence of rolls is right.
4. **`drunk`**: a scripted drink sequence hits each level at the right buzz. Decay, water and coffee rates are right. Legless knocks you out for 8 s,
   wakes you at 60 and starts the 60 s cut-off. `voice_fx` returns the right effect. `p.mods` is right for each level. A match load
   resets buzz to 0, and Wasted players get the 20 s hiccups only. Screen effects Off draws nothing.
5. **`casino_load`**: 12 bots spread over every table, slots and pachinko on auto-fire, 3 dropping Peg Drop balls, for 5 minutes. Checks the entity count,
   the bytes per player per second (goal under 8 KB/s extra), no stuck pachinko balls, no stuck Peg Drop balls, and
   wallet writes per second.
6. **Fair play** (`casino/fair_lab.gd`): `casino_fair_touch`, `casino_fair_dice`, `casino_fair_places`,
   `casino_fair_shared`, `casino_fair_poker`, `casino_fair_view` (see "Fair play" in section 5).
7. **Real clients** (`casino/client_lab.gd`, 2026-12-03): the host starts one headless `--join` child with no --bot,
   driven only through Input actions and its camera, for what labs with the host as the player can't see:
   `casino_drinks` (every bar item ordered, picked up and drunk), `casino_cigar_net`, `casino_derby_net`.
   `casino_cigar` is the humidor's own lab.
8. **2026-12-04 pass** (`casino/lounge_lab.gd`): `casino_lounge` (section 3.19), `casino_bar` (section 4),
   `casino_sign` (the Back Room sign fits its board, no bulb on the text, nothing drawn between it and the main floor,
   the foot of the stairs, the stairs or the landing, and the doorway is a clear 2 m lane), `casino_selftag` (below).
9. **The pinball** (`casino/pinball_lab.gd`): `casino_pinball` (the flippers hit all along, no tunnelling at the speed
   cap, plunger + skill shot, every feature scores in bot games, multiball + jackpot, tilt, drain + ball save, the
   paytable's return at three bot skills, keyboard and pad bits, a whole game through the server path, fair play,
   leaving mid-game); `casino_pinball_net` (two real clients over ENet: the player's prediction, a watcher's view and
   the server agree; on the serial list: ~150 s of wall clock). `tools/pinball_tune.gd` runs bot games and draws the
   table to a PNG; `tools/gen_pinball_sfx.py` rebuilds the sounds.

---

## 8. Build plan (each milestone is playable and shippable on its own)

| Milestone | What's in it | Labs |
|---|---|---|
| **M0: the room** | Cellar doors + marquee, the interior diorama, the casino lighting override, NPC placeholders, chips in the wallet + daily top-up + pity stack, the chip HUD, High Rollers board (display only), last-call bell, teardown refunds | `casino_wallet` (partly) |
| **M1: Earl's bar** | Ordering + shouting, sliding mugs, sips, the drink list, Buzz + levels, the vision shader + **Screen effects setting**, the `camera_rig` and `player.gd` hooks, `tipsy`/`drunk` voice effects, hiccups, passing out, haymakers, Uncle Rick, toasts, Scratchers | `drunk` |
| **M2: the classics** | Slots (incl. jackpot spray and kicking), Roulette (walk-on mat, real ball, kicking tokens), the prize counter (casino-only wearables), the nightly payout | `casino_odds`, `casino_wallet` (full) |
| **M3: the loud ones** | Craps (real dice, Dale), the Big Spin, the Snail Derby on the bar | `casino_dice` |
| **M4: spectacle** | Pachinko (2D sim), the Peg Drop (a bowling ball, 2D sim), the casino blackjack table, karaoke stage + tomato bucket, the Regulars | `casino_load`, `bj_holecard` re-run on the casino table |
| **M5: the back room** | Drop-in poker table, chip-dumping caps, polish from playtests | `casino_poker` (built 2026-11-29: the poker table, no back room) |

M1 comes before the games on purpose: the user called the bar out by name, and it's the part that makes the whole room
funny even with only 2 people in it.

---

## 9. Risks and open questions (each with a recommended answer)

1. **Will friends feel cheated losing chips?** It can't hurt much: chips are free daily, the pity stack exists, and Smuckbucks only ever go
   *up* from the casino. **Recommendation:** ship as designed. If someone still feels bad, add a "Grandma's loan" one-tap refill.
2. **Should anyone be able to buy chips with Smuckbucks?** **No, never.** That's the one door that brings real loss back.
3. **Is drunk vision nauseating?** It might be for some people, even capped. **Recommendation:** keep the caps above, keep the default
   **Full**, and put the Screen effects setting where it's easy to find (Settings > Video, and mentioned once on the casino's
   how-to-play card). If anyone in a playtest feels sick, switch the default to Reduced.
4. **Isn't a lot of drinking a bad look?** It's cartoon and generic by design (section 4, Tone). Water and coffee are on the menu.
   **Recommendation:** fine for this group as designed. No real brands, ever.
5. **Should physical meddling count in the outcomes?** **No (the owner, 2026-12-03):** "Nothing in the casino should be open
   to be messed with by others." See "Fair play" in section 5. The original answer was: Yes. Kicking roulette tokens, knocking dice and rigging snail races is the
   game: chips are play money, and the meddler gets blamed by name on the board. The only hard rules are the validity
   checks (thrown dice, a settled ball) that stop *placing* an outcome. **Recommendation:** keep it legal.
6. **Will people hide in the casino and slow down votes?** The 30 s vote window already caps it, and the last-call bell tells
   them. **Recommendation:** nothing more is needed. If it's a problem, add "the casino closes" (the lights go up) 10 s before the
   match loads.
7. **Roulette physics reliability (Jolt).** The ball could hop out or stall. **Recommendation:** the big wheel and big ball, the invisible
   dome, the timed taps and the fallback call, all proven by `casino_odds` before M2 ships. If it can't pass,
   fall back to a 2D sim like pachinko and draw it on the 3D wheel.
8. **Do the shared files need touching?** Yes, but only small hooks: `player.gd` (`p.mods`), `camera_rig.gd` (`extra_roll`/`extra_fov`),
   `wallet.gd`/`net.gd` (the `chips` fields, two RPCs), `voice.gd` (two effects), `cosmetics.gd` (the chip-priced items), the settings
   page (one option), `lobby.gd` (create the casino part + the door). **Recommendation:** the orchestrator lands the hooks in one small
   commit before M0/M1, and everything else lives in `scripts/lobby/casino*`.
9. **Lobby-toys overlap.** The door spot (6, 0, -18.5) is between the Hall of Fame and the basketball court on the lobby-toys map.
   **Recommendation:** the lobby-toys session confirms it's clear. If not, the door can go on the side of the house
   instead.
10. **A shared drunk-voice bus means everyone wobbles in sync.** **Recommendation:** keep it (it's funnier and cheaper). Per-speaker
    buses only if it sounds bad in a playtest.
11. **Bots at money tables?** **No.** Bots don't play for casino chips anywhere (no printing press, no robot stealing your chips).
    The Regulars are ambiance only. Lab bots use a lab-only chip account.
12. **Hidden scams** (alt profiles feeding a main through poker). **Recommendation:** the small poker caps, no chip gifting, a daily stack
    only after a finished match, and small nightly prizes. Among friends, that's enough.

---

## 10. The pitch (5 lines, for a phone)

1. **SMUCKO'S**: a basement casino under Grandma's house, down the cellar doors in the lobby.
2. Slots that spray jackpot chips onto the floor, a giant roulette wheel with your chip stacks on its felt, and craps with fuzzy dice you actually throw.
3. Pachinko, a carnival wheel, snail races on the bar top, and a 9 m peg board you drop a bowling ball down.
4. Earl's bar: drinks make your screen wobble, your voice slur for everyone, and your legs give out. Uncle Rick throws out the brawlers, and there's karaoke with tomatoes.
5. Free chips every day, so nobody loses Smuckbucks, and winners get bragging rights, casino-only hats and a small nightly prize.
