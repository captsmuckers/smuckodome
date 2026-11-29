# Roadmap: grab feel + networking (from the two outside reviews)

Sources: `fable_grab_review_answer.md` (grab changes G1-G16, phases A-D) and `fable_network_review_answer.md`
(network changes N1-N15). Bandwidth is NOT a constraint (host has multi-gigabit), so the network work is about lag,
stutter, load hitches and server CPU. Order below is the reviewer's merged order.

| Step | Contents | Status |
|---|---|---|
| 1. Phase A | G1 fake lag + human-path lab, G2 loss-proof taps, G3 crosshair + camera origin, G4 bug fixes + hooks, G5 red never drops / hold to drop, G6 holder/held collision | **building** |
| 2. Net 1 | N1 counters + F3 overlay + CSV + test scenarios T1-T9 (extend fake lag with rate/burst), N2 server hygiene (max_fps 120, idle rooms stop simulating, no sound/anim on server, sleep early-out, tick counter, Above Normal priority), N3 points 3-4 only (voice seq number, unreliable, listener jitter buffer), N8 binary 21-byte input with seq | next |
| 3. Net 2 | N4 13-byte binary snapshots with tick stamps (unreliable, newest-tick wins), N5 rest rules + staggered refresh + 2-packet cap, N7 six channels + batched/paced spawns + paced late join + `mode.sync_to` + reliable RPC audit | |
| 4. Phase B | G8 query-only puppet collision, G9 client pick, G10 client ghost + optimistic place, G12 local feel, **including N6** own-set 60 Hz packet (player, held object, vehicle) + riders drawn at the seat | |
| 5. Playtest | Friends, real internet, overlay on, CSV logs kept | |
| 6. Phase C | N9 server clock + adaptive 50-150 ms buffer for remote entities, smoothing on render frames (move earlier if stutter is the top complaint), G7 carry by weight class, G11 throw rework + knocks from thrown objects, G13, G16 teaching | |
| 7. As logs justify | N10 HUD on change + end-tick timer, N11 throttle experiment (skip compression), N12 per-client congestion, N13 zone relevancy (casino), N14 server step diet, N15 rejoin within 30 s | |
| 8. Phase D | G14 unified snap module, then the mech game | |

New modes follow the review's "Upcoming features" patterns: thrown food/ammo as launch + impact events; zombies as
a shared `crowd.gd` (not entities, 10 Hz 7-byte records); casino outcomes as server events animated on clients;
boss = one entity + attack events with start ticks; mechs = one record per mech, parts from the attach tree.

Hosting checklist for the owner (review section 5.1): confirm the upload speed once; host PC on wired Ethernet;
High performance power plan, no sleep; Windows Update active hours away from game night; firewall rule for UDP
9961-9979; when playing on the host PC, connect to 127.0.0.1 and use `--fake-lag` to feel what friends feel.
