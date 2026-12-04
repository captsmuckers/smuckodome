# Roadmap: grab feel + networking (from the two outside reviews)

Sources: `fable_grab_review_answer.md` (grab changes G1-G16, phases A-D) and `fable_network_review_answer.md`
(network changes N1-N15). Bandwidth is NOT a constraint (host has multi-gigabit), so the network work is about lag,
stutter, load hitches and server CPU. Order below is the reviewer's merged order.

| Step | Contents | Status |
|---|---|---|
| 1. Phase A | G1 fake lag + human-path lab, G2 loss-proof taps, G3 crosshair + camera origin, G4 bug fixes + hooks, G5 red never drops / hold to drop, G6 holder/held collision | **building** |
| 2. Net 1 | N1 counters + F3 overlay + CSV + test scenarios T1-T8 (extend fake lag with rate/burst), N2 server hygiene (max_fps 120, idle rooms stop simulating, no sound/anim on server, sleep early-out, tick counter), N3 points 3-4 only (voice seq number, unreliable, listener jitter buffer), N8 binary 21-byte input with seq | next |
| 3. Net 2 | N4 13-byte binary snapshots with tick stamps (unreliable, newest-tick wins), N5 rest rules + staggered refresh + 2-packet cap, N7 six channels + batched/paced spawns + paced late join + `mode.sync_to` + reliable RPC audit | |
| 4. Phase B | G8 query-only puppet collision, G9 client pick, G10 client ghost + optimistic place, G12 local feel, **including N6** own-set 60 Hz packet (player, held object, vehicle) + riders drawn at the seat | |
| 5. Playtest | Friends, real internet, overlay on, CSV logs kept | |
| 6. Phase C | N9 server clock + adaptive 50-150 ms buffer for remote entities, smoothing on render frames (move earlier if stutter is the top complaint), G7 carry by weight class, G11 throw rework + knocks from thrown objects, G13, G16 teaching | **G7 done 2026-12-03** (spring + speed by class, weight held up apart, drag mode; the review's speeds, owner-approved, sprint with light things; no carrier-count icons yet; lab `carry_class`). Render-frame smoothing: done as physics interpolation (v0.12.0). Rest open |
| 7. As logs justify | N10 HUD on change + end-tick timer, N11 throttle experiment (skip compression), N12 per-client congestion, N13 zone relevancy (casino), N14 server step diet, N15 rejoin within 30 s | |
| 8. Phase D | G14 unified snap module, then the mech game | |

New modes follow the review's "Upcoming features" patterns: thrown food/ammo as launch + impact events; zombies as
a shared `crowd.gd` (not entities, 10 Hz 7-byte records); casino outcomes as server events animated on clients;
boss = one entity + attack events with start ticks; mechs = one record per mech, parts from the attach tree.

Hosting: the server is a dedicated headless machine in a rack that only hosts game rooms (not the owner's
gaming PC), on a multi-gigabit line. So no CPU-contention work: no room priority change, no T9 scenario, no
hosting checklist. Server-side items that still matter: frame cap and idle rooms not simulating (N2).

## Game fixes (from `fable_games_review_answer.md`)

Owner decisions: both Tower Wars stay, as ONE vote entry with FFA/Teams picked before the match; Poker and
Blackjack leave the vote list for the casino; payouts fame 20 / shame 10; long-game lengths, Hot Tub parking and
Avalanche-vs-Hose are undecided (no change).
Already fixed before this review landed (dd721db): Bucket slap spill, Siege robot team, Hockey human balance +
car cooldown, Lunch Wars grabbed toys + bell wall-HP tiebreak, Poker zero-stack all-in.

| Agent | Scope |
|---|---|
| Shared: round machine + engine | sudden-death round for tied FFA/Teams matches, smoke fails on 0 or 3+ winners; `on_player_left` purge + `recompute_target`; 1-vs-All points (crowd 1, IT 2, helpers 1), two ITs from 8, session-wide IT rotation; 1 s slap-knock immunity; payouts 20/10; no awards to bots; `countdown_freeze`; mid-round joiners wait as hecklers |
| Shared: vote menu + lobby | enforce META player ranges (greyed out with reason, host override); Quick/Medium/Long labels, Random skips Long; vote 20 s, intro 10 s (5 s if seen this session); one Tower Wars entry with type picked first; Poker/Blackjack out of the list; team identity (body tint, YOU ARE RED banner, camera turn) |
| Games A | Moving Day, Elevator, Fire Wars, Duct Tape Bridge, Tug of War, Neighbor Siege (not S2 grab_frozen: that's grab Phase B) |
| Games B | Cul-de-sac Cup, Paintball, Lunch Wars (not MATCH_TIME), Line Tower Wars, Team LTW (not MATCH_TIME), Hot Tub clarity pass |
| Games C | Sprinkler Jump, Yoga Ball Sumo, Lawn Chairs, Yard Sale, Patio Panic, Fuse Box, Poker, Blackjack |
| Games D | Grandma's Nap, Driveway Avalanche, Hose Down, Ready or Not, Just a Lamp, Driveway Hockey, Cookout Line, Mow Your Stripes, Bucket Brigade |
Each games agent also rewrites its games' how-to-play cards (goal sentence, up to 3 verb lines, how it ends, numbers
from constants). Timing fairness (finding 7: hazards on server time, client-stamped presses) waits for the network
clock (Net step 2 / N9).

Owner decisions 2026-11-28 (later): **park Hot Tub Rally and Hose Down** (out of the vote list; code and labs stay),
keep Driveway Avalanche. **Champion crown:** the Hall of Fame leader (party ledger points) wears a gold crown
(earned only, not in the shop) plus a gold CHAMPION title over the name tag, **in the lobby only**; it moves to the
new leader live.
