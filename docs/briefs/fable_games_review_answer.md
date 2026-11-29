# SmuckoDome: review of the 29 finished games

This answers `fable_games_review.md` in the output format from its section 5. It is the third review, after the grab review and the networking review, and refers to both where they overlap.

**How to read the marks.** I have not seen the game code, only the brief's description of it (plus the `player.gd` and `game.gd` excerpts from the two earlier briefs). So:

- **C** = I agree with the suspicion from the logic and numbers as described, and where there was arithmetic I re-did it. It still needs a reproduction in a run before it counts as a confirmed bug.
- **R** = I think the suspicion is wrong or not a problem.
- **?** = it depends on feel or on code I cannot see. A playtest or a lab has to decide.
- **N** = a new issue that was not in the brief.

Every proposed number is a starting value from reasoning, not from play. `S1`, `S2`... refer to the brief's numbered suspicions for that game.

**Owner decisions made after this review (these override the text below where they differ):**

| Topic | Decision |
|---|---|
| Line Tower Wars and Team Line Tower Wars | **Both stay.** They are separate game types. Preferred shape: one "Tower Wars" entry in the vote list, with the type (free-for-all or teams) chosen before the match starts, the way Yoga Ball Sumo picks an arena. Do not park either. All fixes in 3.11 and 3.12 apply. |
| Backyard Poker and Backyard Blackjack | **Move to the casino.** Remove both from the vote list. The bug fixes in 3.19/3.20 still apply. |
| Length of the long games (Lunch Wars, both Tower Wars) | **Not decided; will be settled by playing.** Do not change `MATCH_TIME` yet. Tower Wars may drop the timer entirely and run until elimination. If it does, the escalation (rush hour, HP growth, overtime waves) is the only thing that guarantees an end, so the rush-hour fixes in 3.11 (S1, S2) become required, and same-moment wipes need a tie-break that is not lane index. |
| Payouts | **Agreed:** fame 15 → 20, shame 20 → 10. |
| Hot Tub Rally; Driveway Avalanche vs Hose Down | No decision yet. The recommendations below stand as recommendations. |

With these, the vote list goes from 29 to 26 (two card games out, two tower games under one entry), or 24 if the two open recommendations are also taken.

---

## 1. Summary

1. The collection is broad and mostly sound in concept. The repeated problems are in shared systems, not in individual games, so a few central fixes improve many games at once.
2. The biggest risk is unsatisfying endings: three different round winners share a free-for-all match, a 1-1 team match is a draw, and most elimination games hand a timed-out round to every survivor.
3. The second is players being locked out of playing: repeated slaps keep someone knocked down in at least five games. One engine rule (1 s of knock immunity after a slap) fixes all of them.
4. The third is the group's own stated complaint, unclear goals. About a third of the how-to-play cards disagree with the code or leave out a rule that decides the game.
5. Several games have a strategy that beats playing the game: staying parked in Moving Day, jumping the drain in Duct Tape Bridge, sloshing in Bucket Brigade, defending in Fire Wars, holding a toy in Lunch Wars.
6. Two bugs make a feature dead on arrival: the Neighbor Siege robot never marches after a real shot, and humans cannot grab snapped fort pieces (I can confirm that one from the `player.gd` excerpt in the grab brief).
7. Timing games (Sprinkler Jump, Patio Panic, Lawn Chairs, the beat in Tug of War and Hot Tub Rally) are judged on the server while players see the hazard 150-200 ms late. They will feel unfair to remote friends until hazards are drawn on server time.
8. Scaling breaks mostly at 2 players (1-vs-All games with one runner, small-mode Lawn Chairs) and at 7 players (the jump from one IT to two).
9. Trim the vote list: Poker and Blackjack move to the casino, the two Tower Wars games share one entry, and I still recommend parking Hot Tub Rally (until its overhaul) and one of Driveway Avalanche or Hose Down after a back-to-back playtest.
10. Do first: the round-machine fixes (section 3), the knock-immunity rule, the two Siege bugs, and the card rewrite. All are small.

---

## 2. Per-game issue tables

Columns: # · Severity · Issue · Fix · Numbers (current → proposed) · Touches. Each game ends with one line on clarity, scaling and pacing (questions b, c, d).

### 3.1 Moving Day

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | A parked truck scores full cargo; driving only risks breakage for +$2000. | Cargo in a truck that did not arrive counts half. | unarrived cargo ×1.0 → ×0.5 | `_finish` |
| S2 **C** | balance | Piano is 1470 N; one player lifts 420 N, so it needs 4. Teams of 1-3 cannot lift it. | Scale strength by team size in this mode, and lower the heaviest items. | strength × `clamp(3.0 / team_size, 1, 2)`; piano 150 → 100 kg, fridge 80 → 60, Grandma 75 → 60 | `player.strength()`, prop data |
| S3 **C** | bug | An enemy in your cab blocks leave-early with no counter. | Only the truck's own team can take the driver seat. | — | vehicle `enter`, `_leave_tick` |
| S4 **C** | bug | An arrived truck can be emptied by the late team. | Record the truck's score at arrival and make its cargo ungrabbable. | — | arrival handler |
| S5 **?** | balance | Awake Grandma knocks crew out of a moving truck and can re-wake repeatedly. | Cap wakes per match; no knock while the truck is moving. | wakes uncapped → max 3 | Grandma tick |
| N1 | clarity | DESIGN.md says co-op; the game is team vs team with stealing. The card should say "steal from them" in its first line. | Rewrite card and doc. | — | card, DESIGN.md |
| N2 | polish | 150 s of loading is long for the first phase. | Shorten. | `LOAD_TIME` 150 → 120 | constant |

Clarity: good once the card says "team vs team". Scaling: breaks below 3 per team without S2. Pacing: 3.5-4 minutes is right.

### 3.2 Elevator of Doom

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** (mismatch) / **?** (feel) | clarity | Code tilt is a third of the documented value. Whether the gentler value is right needs play. | Keep the code, fix the doc, then tune once in a playtest. | doc 12 → 4 °/player·m | DESIGN.md, `TILT_PER_M` |
| S2 **C** | balance | Three DOOM buttons at 12 s each stack on top of scheduled events, and more fallen players means more pressers. | Add a shared cooldown across all buttons and cap active events. | shared cooldown none → 8 s; active events uncapped → 3 | DOOM handler |
| S3 **C** | bug | Teleporter moves riders who are already falling. | Teleport only riders standing on the floor. | — | teleporter event |
| S4 **C** | bug | Late joiners can pie their way on and win without riding. | Comeback only for players who started the round as riders. | — | comeback check |
| S5 **C** | bug | Slide still applies during the 2.5 s settle. | Turn slide and tilt off at SLAM. | — | settle state |
| S6 **C** | clarity | HUD promises a comeback below floor 3; ring, dot and HUD use three different "safe" angles. | Hide the comeback prompt when blocked; one constant for all three. | 8° / 10° → `SAFE_DEG` everywhere | HUD, floor markers |
| N1 | clarity | "Concept understood only by the end." The 9 s demo is the only teaching. | Card's first line: "Spread out. If the floor leans, you slide off." Show the lean arrow from second 0. | — | card, HUD |

Clarity: weak until the lean is explained up front. Scaling: handled by platform sizes. Pacing: 78 s is good.

### 3.3 Fire Wars

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | A room is hosed out in under a second and an answered hit costs 1-2%, so cats (+5%) decide rounds. | Make fire harder to remove and faster to grow; shrink the cat bonus. | spray 1.0 → 0.4 fire/s; `GROW` 0.04 → 0.08; `CAT_REPAIR` 5 → 3 | spray code, constants |
| S2 **C** | balance | Two hoses at every team size. | Scale hoses with team size. | 2 → `clamp(ceil(team / 2), 1, 3)` | yard setup |
| N1 | balance | Hose holders knock enemy throwers flat across the street after 0.3 s, which shuts down offence. This fits the earlier feedback that the game was not chaotic. | Longer soak before an enemy is knocked. | enemy knock 0.3 → 0.8 s | water-hit code |
| S3 **C** | clarity | Either pad heals the last toucher's team. | Keep the code, fix the doc and card. | — | DESIGN.md |
| S4 **C** | bug | `ceil` makes 50.1 vs 50.9 a draw; a same-tick double burn-down always goes against RED. | Compare unrounded HP; same-tick burn-down is a draw. | — | `_finish` |
| N2 | polish | Playtest said about 30 s too long. | Shorten. | `ROUND_TIME` 120 → 90 | constant |

Clarity: goal is clear since the fence was added. Scaling: fixed by S2. Pacing: 90 s.

### 3.4 Duct Tape Bridge

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | I re-did the arithmetic: jump air time is 1.06 s, so a walking jump covers 5.8 m and a sprint jump 8.5 m, against 2 m gaps. Even while carrying (3.85 m/s) a jump covers 4.1 m. The bridge is optional. | Make the pier a thin support post that cannot be stood on, widen the drain, and lower jump height in this mode. | pier 1.2 m wide → 0.3 m post; drain 5.2 → 6.0 m; mode jump scale 1.0 → 0.55 (sprint jump becomes 4.6 m) | level build, a per-mode jump multiplier |
| N1 | balance | The 20 kg cooler can be thrown across. | Cooler and grill cannot be thrown in this mode; the throw button drops them. | — | prop meta `no_throw` |
| S2 **C** | bug | Grill mass is set by match size, not team size. | Set per team. | 30 kg if that team has ≤ 2 players, else 55 | setup |
| S3 **C** | balance | Timeout points count heads, so the larger team wins uneven matches. | Use the fraction of the team across. | people across → people across / team size | timeout scoring |
| S4 **C** | polish | The flood matters only in the last few seconds. | Start it earlier. | flood start 192 → 150 s | water curve |
| S5 **?** | balance | Raiders can build on the enemy lane. Could be fun sabotage or could be confusing. | Leave, watch in playtest. | — | `sockets()` |
| S6 **C** | balance | A stolen grill is hostage for a full 30 s wall cycle. | When the wall closes, send grills and coolers home as it does players. | — | wall close handler |

Clarity: good. Scaling: fine after S2 and S3. Pacing: 240 s is the upper limit; consider 200.

### 3.5 Hot Tub Rally

The playtest verdict was "needs an overhaul". I agree with every suspicion, and the fixes below are a clarity pass, not the overhaul. **Recommendation: park it until it gets one** (see section 4, item 20).

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Driver can change mid-run on a join or leave. | Fix the driver at run start. | — | `driver_pid`, `_fix_seats` |
| S2 **C** | bug | Golf finish uses a 9 m radius on a 21 m wide surface. | Finish on progress along the track. | within 9 m → `progress() ≥ length − 9` | `_finish` |
| S3 **C** | balance | Un-wedge teleports slow tubs 6 m forward, including through sand and pond. | Only when nearly stopped, and less far. | < 1.5 m in 3 s → speed < 0.3 m/s for 5 s; lift 6 → 2 m | un-wedge check |
| S4 **C** | balance | Teams drift uneven after joins and leaves. | Run `_fill_cpus` between runs too. | — | run reset |
| S5 **C** | clarity | 1v1 has no crew, so the paddling the card teaches never happens. | Always give each tub at least 2 CPU paddlers. | — | `_fill_cpus` |
| S6 **C** | clarity | Run limit not shown; ties go to RED; doc numbers differ. | Show the 70 s run clock; a tie is a drawn run. | `p0 >= p1` → `>` with draw | HUD, timeout |
| N1 | clarity | "Goal, teams and driving unclear." | Team-coloured tubs and finish banner; a track progress bar with both tubs; a 3 s role banner ("YOU DRIVE" / "YOU PADDLE ON THE DRUM"). | — | HUD, visuals |

### 3.6 Tug of War

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | No countdown, and one 180 s clock across all rounds, so stalemates end on a 0.5 m tie-break. | 3 s countdown with the rope frozen; a clock per round; sudden death that narrows the win line. | clock 180 s shared → 50 s per round; from 35 s the win line moves ±5 → ±2.5 m | round flow |
| S2 **C** | bug | Tape reach (2.3 m) is shorter than the rope's resting distance from the stump (2.5 m). | Lengthen reach. | 2.3 → 3.0 m | tape check |
| S3 **C** | bug | Balloon splash knocks teammates; held balloons block restock. | Splash affects enemies only; restock counts balloons on the pile only. | — | splash, pile restock |
| S4 **C** | balance | Tow trucks in round 3 are untested and add a third rule set. | Remove trucks until a lab covers them. | — | round 3 setup |
| N1 | clarity | The heave formula, tape HP and trucks are a lot of rules for a tug of war. Nothing is playtested. | Card: "Grab the rope. Slap on the drum beat. Pull the flag past your line." Treat tape and balloons as discoverable extras. | — | card |
| N2 | balance | The beat window is judged on the server, so remote players are always late. See section 3, finding 7. | Judge with the client's time stamp. | — | heave handler |

Clarity: fine with the short card. Scaling: the small-team force bonus handles uneven teams. Pacing: three 50 s rounds.

### 3.7 Neighbor Siege

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | `robot_team` is never set, so after a real launch the robot's owner becomes the yard it landed in and it has no enemy. | Set `robot_team` when the robot is bought or loaded. Add a lab that fires it from the catapult. | — | shop buy, `_robot_tick`, new lab |
| S2 **C** | bug | Confirmed against the `player.gd` excerpt in the grab brief: `_grab_candidate` skips any body with `freeze` set, and snapped pieces are frozen. Humans cannot rip, move or sabotage them. | Allow frozen bodies that carry a `grab_frozen` meta (this is change 9 in the grab review). | — | `_grab_candidate`, snap code |
| S3 **C** | balance | +$5 to both teams leaves the gap unchanged. | Pay only the team that lost the gnome. | scorer +5 / loser +5 → scorer 0 / loser +10 | gnome-down handler |
| S4 **C** | clarity | Bell, draw and build lock are HUD-only; jumping in the build phase spams everyone. | Put them on the card; send the "unlocks in N s" line to the presser only, once. | — | card, announce call |
| S5 **C** | balance | Exact landings plus a 1.7 m catch radius let defenders catch nearly everything, toilets included. | Smaller radius, must face the shot, specials burst when caught. | catch 1.7 → 1.2 m; within 60° of facing | catch check |
| S6 **C** | balance | Toilet burst shoves gnomes within 4.5 m: a sure kill. | Burst smashes pieces but does not move gnomes beyond a short radius. | gnome shove radius 4.5 → 2.0 m | toilet burst |
| N1 | clarity | "The catapult was hard to work." Fire is on Jump, which nobody guesses. | Fire with the throw button. Always show the arc while on the gunner post. | Jump → Slap/throw | gunner input |
| N2 | clarity | "The upgrades weren't clear." Four shop items with hidden effects. | Each pad shows one line: "MELON $10: knocks people over." Consider cutting to three items. | — | pad labels |

Clarity: weak; the goal is fine but the tools are not. Scaling: catching dominates at 12 without S5. Pacing: 240 s is long for a game that can stall; try 180.

### 3.8 Cul-de-sac Cup

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | A lone human wins for finishing fourth. | With one human, the win needs first place overall. | — | `results_text` |
| S2 **C** | bug | Grid slots 8+ start 21 m back, and on one track in a corner. | Four columns at 9+ players. | 2 columns → 4 at 9+ | grid slot formula |
| S3 **C** | clarity | "CPU WINS!" starts the 30 s window and can leave no human winner. | Only a human finishing starts the window; announce the CPU as "crosses first". | — | finish handler |
| S4 **C** | clarity | Card disagrees on shortcuts and on who wins. | Fix the card. | — | card |
| S5 **C** | polish | HOA letter inflates Menace; lemonade counts toward Gnome magnet. | Count only direct hits. | — | award counters |
| S6 **C** | bug | Items still affect finished karts. | Finished karts are immune and removed from targeting. | — | item hit code |

Clarity: good. Scaling: good after S2. Pacing: about 3 minutes, good.

### 3.9 Backyard Paintball

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | Hecklers have unlimited balloons with instant refill. | Cooldown per heckler and a slower pile. | throw cooldown none → 4 s; refill instant → 1 per 3 s | heckler code |
| S2 **C** | bug | One team present at round start ends the whole match as a draw. | Fill the empty team with bots, or wait up to 10 s, before round 1. | — | round start |
| S3 **C** | bug | A forced single problem is started twice and orphans a dog. | Do not start a problem that is already active. | — | problem rotation |
| S4 **C** | bug | A balloon with no thrower knocks everyone and can break the award. | Ignore balloons with `last_toucher == 0`. | — | balloon splash, `award` |
| S5 **?** | bug | A trampoline bounce may clear the deck barrier. | Test in a lab; raise the barrier if so. | barrier top 5.1 → 7.0 m | level |
| S6 **C** | balance | Timeout tie-break on players alive rewards hiding at base. | Tie-break on hits dealt. | alive count → hits dealt | timeout |

Clarity: good. Scaling: hecklers dominate at 8+ without S1. Pacing: good.

### 3.10 Lunch Wars

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Holding a toy switches it off. | A held toy keeps attacking its holder and breaks free. | breaks free after 1 s | `_toys_tick` |
| S2 **C** | balance | The heist is close to impossible, so the wall count decides, and it ignores HP. | A defender must carry the lunch home (no instant return on touch); bell result uses total wall HP. | return on touch → carry; `_pieces_up` count → HP sum | lunch touch, bell |
| S3 **C** | balance | Send bonus and supply cap do not scale with team size. | Scale both. | `SEND_BONUS` 2 → `2 × 3 / team_size`; `SUPPLY_CAP` 30 → `10 × team_size` | constants |
| S4 **C** | bug | A send at the cap charges money and grants income but spawns nothing. | Refuse the send with a prompt. | — | `_send` |
| S5 **?** | balance | Reaching over a 2.2 m wall from a prop. | Test in a lab. | — | level |
| S6 **C** | clarity | Card overstates "no sprint" and the teddy hug. | Fix the card. | — | card |
| N1 | polish | 20 minutes in a night of 3-5 minute games. | Offer a short version as the default. | `MATCH_TIME` 1200 → 600; supers 8:00 → 4:00; recess 16:00 → 7:00 | constants |

Clarity: complex by design; needs the vote list to label it "long, strategy". Scaling: fixed by S3. Pacing: does not earn 20 minutes at a party.

### 3.11 Line Tower Wars

It stays (owner decision), ideally under one "Tower Wars" vote entry with the type picked before the match. The two games share no code, so each fix has to be made in both files where it applies.

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Rush-hour pests fill the same queue that blocks player sends. | Separate rush queue, not counted by `send()`. | — | `send`, rush spawn |
| S2 **C** | balance | Rush hour decides the match and causes simultaneous wipes. | Slower ramp; tie-break by time survived, not lane index. | — | rush batches, `_best_of` |
| S3 **C** | balance | Arithmetic checks: sprinkler 1.14 damage per second per $, launcher 0.67. | Raise sprinkler cost. | $10 → $15 | gadget table |
| S4 **C** | balance | With two humans, one is attacked by a human and the other by a bot. | Seat two humans opposite each other. | yards 0 and 1 → 0 and 2 | yard assignment |
| S5 **C** | bug | Two trampolines can stall a pest forever. | Bounce immunity per pest. | 0.6 → 3 s | trampoline |
| S6 **C** | clarity | Income text and spectator prompt are wrong. | Fix text. | — | card, prompt |

### 3.12 Team Line Tower Wars

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Towers are owned by a peer id that changes on takeover. | Own towers by slot index. | — | `towers[*].owner` |
| S2 **C** | balance | HOA prices are flat while effects scale with team size. | Scale price by team size. | price × `team_size / 3` | HOA board |
| S3 **C** | bug | Ghost uses body yaw; the server builds on `p.facing`. From the `player.gd` excerpt, `facing` follows move input when hands are empty, so they differ. | Both use the camera's flat aim. Give feedback on refused builds. | — | build handler, ghost, `_say` |
| S4 **C** | balance | Late yards start poor against grown waves. | Starting money scales with the clock. | $80 → `80 + 40 × minutes elapsed` | yard open |
| N1 | polish | 20 minutes. | Shorter default. | 1200 → 720 s; overtime 14:00 → 8:00 | constants |

Clarity: fair. Scaling: fixed by S2. Pacing: 12 minutes is the most a party night will take.

### 3.13 Sprinkler Jump

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Players can be soaked on the first tick, or shoved onto the arm in the countdown. | No hits until the arm has turned 90°; start the arm in the largest gap between players; freeze slaps in the countdown. | grace 0 → 90° of travel | `_hits_tick`, `setup_round` |
| S2 **C** | balance | Rounds 2-3 do not reach their cap before overtime, so many survive to a shared timeout. | Faster overtime steps. | overtime step +0.28/+0.3 → +0.5 rad/s every 2.5 s | `ROUNDS_CFG` |
| S3 **C** | polish | Bots mistime reversals. | Low priority; bots are lab-only. | — | bot |
| N1 | balance | I checked the round 3 timing: at the 3.0 rad/s cap the high arm arrives 1.05 s after the low arm, and a jump keeps the head above 1.9 m for 0.98 s. That leaves 70 ms, less than a remote player's lag. | Lower the round 3 cap or the high arm's hit height. | round 3 cap 3.0 → 2.6 rad/s | `ROUNDS_CFG` |
| N2 | balance | The arm is judged on the server but seen late. At 4.4 rad/s, 170 ms is 43° of arm travel. | Draw the arm from server time, ahead of the snapshot. See section 3, finding 7. | — | client arm drawing |

Clarity: excellent; the goal is visible in the world. Scaling: fine. Pacing: good.

### 3.14 Yoga Ball Sumo

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | The centre disc never falls, so timeouts are shared among survivors. | Sudden death: at 60 s the centre disc starts shrinking. | disc 3 m fixed → shrinks to 1 m between 60 and 75 s | crumble schedule |
| S2 **C** | bug | The survivor of a same-tick fall still gets the self-fall shame. | Pick the winner before calling `_knocked_out`. | — | `_outs_tick` |
| S3 **C** | bug | Pies are not despawned between rounds. | Despawn in `setup_round`. | — | `setup_round` |
| S4 **C** | bug | A ball that falls during the arena vote has no recovery. | Respawn in the hall. | — | `on_player_fell` |
| N1 | polish | A 15 s arena vote after the game vote and the card is a third wait. | Shorter vote, or rotate arenas with no vote. | 15 → 8 s | vote phase |

Clarity: good. Scaling: handled by ring counts. Pacing: good once the vote is shorter. Not playtested.

### 3.15 Lawn Chairs

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | With three players and two chairs, two score every stop and share the round. | Use real elimination at three players; keep points mode only for two. | `small_mode` roster < 4 → roster < 3; at 2 players first to 2 | `small_mode` |
| S2 **C** | clarity | Card is wrong for small mode. | Fix the card; with S1 it is only wrong at two players. | — | card |
| S3 **C** | bug | A late joiner in small mode is prompted to sit but rejected, and adds a chair. | Late joiners wait for the next round and are not counted. | — | `_try_sits`, `_wanted` |
| S4 **C** | clarity | Dragging someone off does nothing because the empty seat is given back to them. | Remove the rescue. An empty seat stays empty and its former sitter is out. | — | `_check` |
| S5 **C** | bug | Chairs lost during a stop cause extra eliminations. | Count chairs at the moment the music stops. | — | `_check` |
| N1 | balance | The 3 s sit window is judged on the server. | Add the player's lag to the window. | 3.0 s → 3.0 s + one-way delay (max 0.15) | sit check |

Clarity: the best in the collection; everyone knows musical chairs. Scaling: fixed by S1. Pacing: good.

### 3.16 Yard Sale

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Players who left keep scoring and can win. | Central fix in the round machine (section 3, finding 3). | — | `round_mode` |
| S2 **?** | balance | Guarding your blanket makes it ungrabbable. But a slap knocks the owner, which opens it, so there is a counter. | Leave it. If playtests show a stall, shrink the radius. | `GUARD_R` 1.5 → 1.0 if needed | constant |
| S3 **C** | balance | The TV is worth 1.5 times the guitar for far more effort. | Raise the TV. | TV $60 → $90 | item table |
| S4 **C** | bug | Late-joiner blankets can overlap. | Grow the ring when a gap is under 3 m. | ring 9 m → `max(9, 0.8 × players)` | blanket placement |
| S5 **C** | clarity | Barb can buy the Golden Flamingo. | Exclude it from her list. | — | Barb target list |

Clarity: excellent. Scaling: fine. Pacing: 60 s is right.

### 3.17 Patio Panic

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | The no-repeat check compares against a value that was just reset. | Keep the previous call in its own variable. | — | `_pick_call` |
| S2 **C** | bug | Jumping keeps a doomed player alive long enough to win alone. | Decide by position, not height: 0.5 s after the drop, anyone not over a called board is out, and all are judged together. | y < −0.4 → position check at drop + 0.5 s | out check |
| S3 **C** | balance | Every dry player shares a timeout. | Sudden death: from 40 s only two boards carry the called colour, then one. | — | colour spread |
| S4 **C** | clarity | Colour is the only cue. | Put a shape on each colour (circle, square, triangle...) on boards and flags. | — | board and flag visuals |
| N1 | polish | Soaked players have nothing to do. | Give them the pie-thrower role from Sumo. | — | out handler |

Clarity: excellent with shapes. Scaling: board sizes handle it. Pacing: good.

### 3.18 Fuse Box

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | Three different round winners share the match. | Central fix: tie-break round (section 3, finding 1). | — | `round_mode` |
| S2 **C** | balance | A player can be assigned a panel 16 m away with 3.5 s to act. | Assign the nearest free panel; start the turn clock on arrival. | clock starts at assignment → when within 2 m, or after 3 s | `_next_player` |
| S3 **C** | bug | Slaps run out the turn holder's clock and the victim gets the shame. | Pause the clock while knocked; blame a timeout on a slapper within 2 s. Also covered by knock immunity. | — | turn timer |
| S4 **C** | bug | A double zap leaves nobody as winner. | Same-tick zaps share the round. | — | `end_round` call |
| N1 | polish | At 12 players, nine people watch three take turns. | Give the waiting players something: let them bet a switch for a point, or shorten turns. | `TURN_T` 5.0 → 4.0 at 7+ | constant |

Clarity: good. Scaling: dull for onlookers at 12. Pacing: fair.

### 3.19 Backyard Poker and 3.20 Backyard Blackjack

**Recommendation: take both out of the vote list and put them in the casino** when it opens. They are 10-11 minute sit-down games that barely use the physics verbs, and they pay no Smuckbucks. Fix these regardless:

| # | Game | Severity | Issue | Fix | Touches |
|---|---|---|---|---|---|
| S1 **C** | Poker | bug | A stack knocked to zero mid-hand is folded after 18 s. | A live player at zero chips is treated as all-in. | spill and fine handlers, `act` |
| S2 **C** | Poker | bug | A card swap is allowed during the all-in runout. | Swaps only during betting. | swap check, `_hand_on` |
| S3 **C** | Poker | clarity | "STOLE THE POT" moves no chips. | Change the text, or really move 10% of the pot. | dog event |
| S4 **C** | Poker | balance | Folded players can peek and tell friends over voice. | Only players still in the hand can peek. | peek check |
| S5 **C** | Poker | bug | A rejoining player gets the wrong seat. | Remember seat by the wallet's stable id. | seat assignment |
| S1 **C** | Blackjack | balance | Joining late or never betting often wins. | To win you must have bet in at least half the hands. | winner pick |
| S2 **C** | Blackjack | balance | A player can be dumped out of every deal. | Chair dumps are allowed only during play, not during betting. | dump check |
| S3 **C** | Blackjack | balance | The hot seat always goes to the poorest of 2-3 seats and can land on an NPC. | Humans only. Keeping it as catch-up is a fair design choice. | hot seat pick |
| S4 **C** | Blackjack | bug | The bet lock toggles. | Jump locks, slap unlocks. | bet input |

### 3.21 Grandma's Nap

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | clarity | The floor wedge shows half her real sight range. | Make them equal, at a shorter range that reads better in a 22 m house. | wedge 8 m, `SIGHT_RANGE` 16 → both 12 | `_fan_mesh` call, constant |
| S2 **C** | clarity | Three card claims contradict the code. | Change the code to match the card: a kid knocked by a slap in the last 1.5 s is not "moving"; the cane never busts, it only knocks. Reword "wake" to "she hears it". | — | spot check, `_cane`, card |
| S3 **C** | balance | Target is 3 for one kid and 11 for ten kids through one jar. | Flatter target and a second jar at 7+. | `max(3, kids + 2)` → `clamp(round(kids × 0.8) + 2, 3, 8)` | target formula, level |
| S4 **C** | bug | A busted kid is knocked for 3 s in view and is busted again. | Busted kids cannot be seen until they stand up. | — | spot check |
| S5 **?** | balance | Sight lines from the recliner to the jar and fort. | Check in a lab with a ray from her seat. | — | level |
| S6 **C** | bug | The target is fixed at countdown. | Recompute when a kid leaves. | — | leave handler |

Clarity: good; "red light, green light" is known. Scaling: fixed by S3. Pacing: 60 s rounds are right.

### 3.22 Driveway Avalanche

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | The shove reaches 3.0 m, further than a tag (2.0 m), ignores immunity and is not scaled. One climber can never reach the IT. | Shorter shove, longer cooldown, respects immunity. | `SHOVE_R` 3.0 → 1.6; `SHOVE_CD` 1.5 → 3.0 | shove code |
| S2 **C** | balance | I checked `_rate()`: 2 players give 1.3, 6 give 0.52, 7 give 1.04. Balls every 0.2 s at 6, then half that at 7. | Raise the floor. | clamp 0.5-1.3 → 0.7-1.3 | `_rate` |
| S3 **C** | clarity | Any junk can be caught, and stays harmless. | Fix the card: "catch anything except the grill and fridge". | — | card |
| S4 **C** | clarity | "Safer lawn" and "clears the whole driveway" are not true. | Fix the card. | — | card |

Clarity: very good; the goal is visible. Scaling: unfair at 2-3 without S1. Pacing: 45 s is right.

### 3.23 Hose Down

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | A carried chair blocks the stream and the splash completely. | The stream pushes a shield carrier at half force and knocks the shield away after sustained water. | shield knocked from hands after 1.0 s | hose hit code |
| S2 **C** | balance | The target stays at 2 from 4 to 7 players. | Smoother formula. | `max(2, ceil(runners × 0.4))` → `clamp(ceil(runners × 0.45), 1, 5)` | target formula |
| S3 **C** | bug | Target fixed at countdown. | Recompute when a runner leaves. | — | leave handler |
| S4 **R** | polish | Instant hits despite a visible arc. With lag in the picture, instant is the fairer choice. | Leave. | — | — |
| S5 **C** | bug | The IT cannot aim at the bell from the spawn spot. | Move the spawn to the front edge. | — | IT spawn |

Clarity: good. Scaling: fixed by S2. Pacing: 50 s is right. Very close to Driveway Avalanche; see section 3, finding 12.

### 3.24 Ready or Not

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | Hiders can slap the seeker repeatedly. | Hiders' slaps do not knock seekers. | — | slap filter |
| S2, S3 **C** | balance | Round wins favour hiders; helpers get nothing. | Central fix: 1-vs-All scoring (section 3, finding 4). | — | `round_mode` |
| S4 **C** | polish | Bots ignore the tree house. | Add it to `SPOTS`. | — | `SPOTS` |
| S5 **C** | clarity | Card omits that talking rustles and that all must be found. | Add both. Talking giving you away is the best feature; lead with it. | — | card |
| S6 **C** | bug | A mid-hunt joiner spawns as a hider beside the seekers. | Make them a helper, as Just a Lamp does. | — | join handler |
| S7 **C** | bug | "Hidden" shows up to 1.2 m from a bush that is 1.0 m wide. | Shrink the radius. | 1.2 → 0.9 m | `cover_at` |

Clarity: excellent. Scaling: one hider at 2 players is not a game; minimum 3. Pacing: good.

### 3.25 Just a Lamp

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | balance | Balls and body-bumps are free tests for a fake. | A ball that hits real scenery stuns the thrower briefly; disguised players take on the mass of what they copy for collisions. | wrong ball hit: 0.75 s stun | ball hit, disguise setup |
| S2 **C** | balance | Talking props go unpunished though `voice_level()` exists. | Use it as Ready or Not does. | voice > 0.03 within 10 m → scrape cue | prop tick |
| S3 **C** | balance | Lopsided round credit. | Central fix. | — | `round_mode` |
| S4 **C** | bug | Speed is scaled twice on ticks with no fresh input, so remote props slow under jitter. | Scale from the raw input, never from the stored one. | — | `_filter_inputs` |
| S5 **C** | bug | Grab reach differs between a fake and a real object of the same kind. | `_size_of` uses the disguise's size. | — | `player._size_of` |

Clarity: good. Scaling: minimum 3. Pacing: 22 s of blackout for hunters is long; try 16.

### 3.26 Driveway Hockey

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Humans all join RED because bots are counted in the balance. | Balance on humans first, then fill with bots. Use one shared team-assignment helper across games. | — | `team_of`, `_balance` |
| S2 **C** | bug | Gary's hit cooldown carries across rounds. | Clear it in `setup_round`. | — | `setup_round` |
| S3 **C** | bug | Bots can take awards. | Central fix (section 3, finding 6). | — | `award` |
| S4 **C** | balance | Shame pays more than fame, so own goals pay. | Central fix (section 3, finding 5). | — | `wallet.gd` |
| S5 **C** | balance | The goal assist has no range limit; players are free in the countdown. | Limit the assist; freeze players at countdown and face-offs. | assist range ∞ → 9 m | shot code, countdown |
| S6 **?** | balance | Bodies can wall the 5 m mouth. | Watch in playtest; widen if it happens. | mouth 5 → 6.5 m | level |
| N1 | bug | Holding grab to stick-handle may grab a player instead. | Players cannot be grabbed in this mode. | — | mode grab filter |

Clarity: excellent. Scaling: broken by S1 until fixed. Pacing: good.

### 3.27 Cookout Line

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Patties on the grill never expire. | Burnt patties leave the grill after a few seconds. | burnt life ∞ → 4 s | `_tick_grill` |
| S2 **C** | balance | When one team serves an order, the other team's near-finished copy is rejected. | One board per team with the same orders. | — | order board |
| S3 **C** | polish | Bot sabotage can never trigger. | Low priority. | — | bot roles |
| S4 **C** | clarity | Card omits flare-up, last call, tie-breaks, swapped buns. | Add the swapped-bun rule; the rest can stay discoverable. | — | card |
| N1 | clarity | A slap near your own tower topples it. | Slaps topple enemy-built towers only, or shrink the radius. | 1.05 → 0.7 m | slap topple |

Clarity: fair; there is a lot to learn in 70 s. Scaling: handled. Pacing: round 1's single-filling orders make a good tutorial.

### 3.28 Mow Your Stripes

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | Repainting cells under the sprinkler farms the Lawn Pro award. | Credit a cell only when its owner changes to you from someone else, with a 5 s cooldown per cell. | — | `_mow` |
| S2 **C** | bug | The ram compares each mower's own speed, so tailgating stalls the leader with no impact. | Use closing speed along the line between them. | own speed > 3.2 → closing speed > 3.2 | `_rams` |
| S3 **C** | clarity | Bot teammates are not mentioned. | One line on the card. | — | card |

Clarity: excellent. Scaling: good. Pacing: good. It shares its vehicle kit with Hot Tub Rally (same boost and lunge numbers).

### 3.29 Bucket Brigade

| # | Severity | Issue | Fix | Numbers | Touches |
|---|---|---|---|---|---|
| S1 **C** | bug | The slap spill runs after the knock has already dropped the bucket. | Call `game.on_slap` before `knock()`, or pass the held object in. Fix the lab so it fails without the spill. | — | `player._slap`, lab |
| S2 **C** | balance | I checked: a carrier nets about 1.2 L/s, a slosher removes 3 L/s for free. | Weaker slosh. | `SLOSH_L` 3 → 1; `SLOSH_CD` 1 → 2 | constants |
| S3 **C** | balance | Sprinting loses about 4 L of 10 to save under a second. | Lower the sprint spill; a release over your own pool is a pour, not a throw. | `SPRINT_SPILL` 2.0 → 0.8 | constants, throw check |
| S4 **C** | balance | Steals bounce back and forth. | Lock after a steal, as Yard Sale does. | 0 → 1 s | steal handler |
| S5 **C** | clarity | Card omits the brim win and that any bucket over any pool pours. | Add both. | — | card |

Clarity: excellent. Scaling: handled. Pacing: good.

---

## 3. Cross-game findings

### Shared systems

1. **Shared wins and draws (`_match_decided`, `match_winners`, `timeout_winners`).** This is the most common bad outcome in the brief: Fuse Box, Sprinkler Jump, Sumo, Lawn Chairs and Patio Panic all report it.
   - Free-for-all: if more than one player is tied on round wins after round 3, play one **sudden-death round** between only the tied players, at 60% of `round_time`. Everyone else gets the heckler role. Still tied: share.
   - Teams: a 1-1 or 0-0 series plays one sudden-death round instead of ending as a draw.
   - Timeouts: no game should give a round to "everyone still alive". Each elimination game gets a sudden-death phase that guarantees an end (listed per game above).
   - Smoke test: fail the run if a match ends with zero winners or more than two.

2. **Stun-lock by slapping (engine).** Ready or Not, Fuse Box, Hockey, Yard Sale and Hose Down all have a version of it. Add one rule in `player.knock`: after a slap knock ends, the player cannot be knocked by another slap for 1.0 s (they are still shoved). One constant, `KNOCK_IMMUNE = 1.0`.

3. **Players who leave (`round_mode`).** Yard Sale keeps scoring them; Nap and Hose Down keep targets sized for them. Add `on_player_left(pid)` to the machine: remove the id from `round_points`, alive sets and winner lists; call an optional `recompute_target()`; filter every winners list to connected players.

4. **1-vs-All credit and IT rotation (`_pick_its`, round credit).**
   - Score points, not round wins: a crowd win gives each crowd member 1; an IT win gives the IT 2 and each helper who made a tag 1.
   - Remember who has been IT across the whole session, not just the match, so over a night everyone gets a turn.
   - Use two ITs from 8 players, not 7. At 7 the crowd per IT drops from 5 to 2.5 in one step, and Avalanche, Hose Down and Nap all show a balance jump there.

5. **Payouts (`wallet.gd`).** Shame paying 20 against fame's 15 makes own goals and standing in traffic the best-paid actions. Keep "chaos pays" but below fame: `fame` 15 → 20, `shame` 20 → 10.

6. **Bots and awards (`award`, `top_of`).** Skip bot ids when picking the top entry, so the title goes to the best human. Break ties by the higher value reached first, and say so.

7. **Timing judged on the server.** Any hazard with a rhythm (sprinkler arm, board drop, SIT window, drum beats, Gary's car) is seen 150-200 ms late by remote players, then their input takes more time to arrive. Two fixes, both resting on the server-time estimate from the networking review (its change 9):
   - Draw deterministic hazards from server time plus the player's one-way delay, so "jump when it looks right" is right.
   - For beat and window checks, accept the client's time stamp for the press, limited to 150 ms.

8. **Player ranges (`META.players`).** Enforce them in the vote menu: grey out games outside the range, with the reason. Suggested minimums: 3 for all 1-vs-All games and for Fuse Box; 4 for team games that only work with bot fill. Keep a host-only override for testing.

9. **Countdown rules.** Some games freeze players, some do not, Tug has no countdown. One machine flag, `countdown_freeze`, default on, with slaps disabled until GO.

10. **Mid-round joiners.** One rule everywhere: a joiner during a round becomes a heckler or helper until the next round and is never counted in targets or chairs.

11. **Team identity.** "Teams unclear" came up three times. In every team game: tint the whole body in the team colour, show a 3 s "YOU ARE RED" banner at the start, and turn the camera toward your own goal or base. Use one shared team-assignment helper that balances humans first.

### Patterns across games

12. **Similar games (question e).**

| Group | Verdict |
|---|---|
| Line Tower Wars / Team Line Tower Wars | Separate game types (owner decision). Offer them as one "Tower Wars" vote entry with the type chosen before the match. Rename the towers that share a name but differ (SPRINKLER) so players moving between the two are not misled. |
| Driveway Avalanche / Hose Down | The same shape: one IT on high ground stops a crowd crossing a yard through cover. Play them back to back once and keep the one that gets more laughs. My guess is Avalanche, because rolling a fridge down a driveway uses the physics. |
| Poker / Blackjack | Same slot. Move both to the casino. |
| Ready or Not / Just a Lamp | Same skeleton, different feel. Keep both; never offer them back to back in a random pick. |
| Grandma's Nap vs the other 1-vs-All games | Distinct. Keep. |
| Sumo / Patio Panic / Sprinkler Jump / Lawn Chairs / Fuse Box | Different to play, but all are "get eliminated, then watch". Give every one the same heckler kit so being out is still a role. |
| Kart / Hot Tub Rally / Mow Your Stripes | Three driving games; the group already cut one for "two driving games". Hot Tub and Mow share a vehicle kit. Parking Hot Tub solves it. |
| Moving Day / Bucket Brigade / Cookout Line | Distinct. Keep. |

13. **Cards.** Give every card the same three parts: one sentence for the goal, up to three verb lines, one line for how it ends. Fill numbers from the constants so cards cannot drift from the code. The mismatches listed per game above should all be fixed in one pass.

14. **Time before play.** Vote window 30 s, countdown 5 s, card up to 14 s, round countdown 3 s: close to a minute before a 60 s game. Suggested: `VOTE_WINDOW` 30 → 20, `INTRO_TIME` 14 → 10, and 5 s for a card everyone present has already seen this session.

15. **Long games.** Label length in the vote menu (Quick, Medium, Long) and exclude Long from plain "Random".

16. **Verbs that do nothing or collide.** Hockey's grab can pick up a player. Kart ignores grab. Siege fires on jump. Where a mode remaps a verb, the prompt row from the grab review should show the remapped meaning at all times.

### Cut, merge or park (question g)

| Game | Action | Why |
|---|---|---|
| Line Tower Wars, Team Line Tower Wars | Keep both under one vote entry (decided) | Separate game types; type picked before the match. |
| Backyard Poker, Backyard Blackjack | Move to the casino (decided) | Long, seated, no physics, no payout. |
| Hot Tub Rally | Park until overhauled (recommended, open) | The group already said so; third driving game. |
| Driveway Avalanche or Hose Down | Park one after a playtest (recommended, open) | Same shape. |
| Lunch Wars, both Tower Wars | Keep, label Long; length to be decided by playing | Good variety for the right night. |
| Tug of War | Keep, simplify | Remove trucks; fix the clock. |
| Everything else | Keep | — |

That takes the vote list from 29 to 26, or 24 with the two open recommendations.

---

## 4. Top 20, by fun gained per effort

1. Round machine — sudden-death round for tied matches and no shared timeouts — ends the most common flat finish — M
2. Engine — 1 s knock immunity after a slap — removes stun-locks in five games — S
3. Round machine — purge leavers, recompute targets, winners must be connected — stops ghost winners and unreachable goals — S
4. Neighbor Siege — set `robot_team`; allow grabbing snapped pieces; fire on the throw button — two dead features and the top complaint — S
5. All cards — one goal sentence, numbers from constants, fix every listed mismatch — the group's main complaint — M
6. Duct Tape Bridge — pier to a post, wider drain, lower jump, no-throw cooler — makes the bridge necessary — S
7. Bucket Brigade — fix slap-spill order; weaker slosh; lower sprint spill — carrying becomes the best play — S
8. Sprinkler Jump — hit grace and safe start angle — no deaths at GO — S
9. Patio Panic — fix no-repeat, judge by position, add shapes to colours — fair outs and readable calls — S
10. Fire Wars — slower spray, faster fire, smaller cat bonus, 90 s — offence matters — S
11. Wallet — fame 20, shame 10; no awards to bots — stops paying for own goals — S
12. 1-vs-All — 2 points for the IT, 1 for crowd, helpers credited, session-wide rotation, two ITs from 8 — fair credit for the seeker — S
13. Moving Day — half score if not arrived, team-scaled strength, own-team cab — removes the parking strategy — S
14. Driveway Hockey — human-first balance, freeze at face-offs, players not grabbable, assist range — fixes all-humans-on-RED — S
15. Team games — body tint, "YOU ARE RED" banner, camera turn — answers "teams unclear" — M
16. Vote menu — enforce player ranges, length labels, park list — fewer broken starts — S
17. Driveway Avalanche — shorter shove, longer cooldown, rate floor — playable at 2-3 — S
18. Timing games — draw hazards on server time, accept client-stamped presses — fair for remote friends (needs the networking review's clock) — M
19. Lawn Chairs — real elimination at 3 players, no seat rescue — steals mean something — S
20. Hot Tub Rally — park it, or lock the driver, show the run clock and a progress bar — stops a known bad experience — S to park, M to patch

**What a playtest must settle.** Every "?" above; whether the Fire Wars and Bucket Brigade numbers overshoot; whether sudden-death rounds feel like a climax or a chore; which of Avalanche and Hose Down stays; and whether any of the 10-12 minute versions of the long games still gets voted for.
