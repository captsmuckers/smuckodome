# Cul-de-sac Cup: tracks, cups, previews (2026-12-05)

Owner playtest asks: boost arrows backwards; an animated preview when picking a map; more tracks and a Mario
Kart style cup. Owner follow-ups the same day: no suburban limit, every track its own setting (fantastical is
fine), easier cup first; a real go-kart model instead of the squashed toy kart.

## Tracks (12, all hand-made; `scripts/modes/kart/`)
| Cup | Track | id | Setting | Feature |
|---|---|---|---|---|
| PICNIC (easy) | Maple Court | court | the cul-de-sac (original) | hedge jump, Dad's van |
| | Sunny Boardwalk | beach | seaside promenade, pier, Ferris wheel | lagoon, crab crossing, SANDBAR shortcut |
| | Jungle Ruins | jungle | stone causeway round a stepped pyramid | sliding stone block, COURTYARD shortcut |
| | Gizmo Works | factory | toy factory floor, roof off | wide hairpin aisles, forklift |
| THUNDER | Pinecone Park | park | the hillside (original) | pond jump, BMX trail |
| | Pirate Cove | harbour | harbour town round a bay, galleon, lighthouse | drawbridge over the channel, cannon cart |
| | Frostbite Pass | snow | ploughed mountain road, pines, ski lodge | plough, SKI RUN shortcut |
| | Neon City | neon | downtown street circuit at night | plaza roundabout, delivery van |
| INFERNO (hard) | Back Alley 500 | alley | alleys (original) | garage doors, pool deck |
| | Ghoul Manor | haunted | haunted estate at midnight | graveyard bends, coffin crossing |
| | Mount Kaboom | volcano | basalt road round a live volcano at dusk | ramp jump over a lava channel, boulder |
| | Star Station | space | walled corridors on an orbital deck | walls everywhere, no grass to save you |

- New tracks extend `kit.gd` (on `track.gd`): flat ground with water/lava holes (`water`, `lava`), `bridge()`,
  scenery helpers that keep `CLEAR` (3 m) off the road edge (`spot_ok`), `crossers` (a frozen prop sliding half
  across the road and back; CPU karts steer round them, box rows keep away), `look` (the track's sky/light:
  `kart_race.gd _apply_look`, put back on exit), `night` (lamp lights, neon).
- Rule found the hard way: **no checkpoint strictly inside a shortcut** (from < cp < to): the lap can't count
  (kart_procgen now fails on it).
- Labs: `kart_track_<id>` (one lap, 6 CPU-driven karts, half take the shortcuts; ok = all finish, unstuck <= 4)
  for each new track; `kart_procgen` also checks pad arrows, pads present, checkpoints vs shortcuts.

## Cups (`kart_race.gd` CUPS)
- The pre-game map vote's cards are the cups (+ RANDOM = a random cup). A single track stays available as the
  host's DEFAULT MAP (`map_vote.gd default_choices`), `--track=` and every lab. Nothing asked for = a random cup.
- Each race is its own load of the mode (like practice -> match): the server keeps `static var cup`
  ({id, race, pts, names, cpu, places, play}); `level_key()` = the cup id on race 1, `<cup>@<n>` after.
- Race over: points by place (15 12 10 9 8 7 6 5 4 3 2 1, 0 past 12th), state `standings` for 10 s with the
  board on every screen (`standings_ui.gd`: cup, race n/4, per racer +points and total, the next track's clip),
  then the next race loads (pregame `switching`: no second pre-game). Races 2-4 grid in reverse standings.
- The 4th race ends the match: `results_text` = final standings (points and each race's place), the cup to the
  best human on points (alone with CPUs: only 1st overall), podium fame, the last race's awards. The play time
  of all four races is carried into the last load, so `match_pay` pays for the whole cup.
- Practice rounds play race 1 and restart; the real cup starts fresh after.
- Lab `kart_cup`: the PICNIC CUP end to end, one lap each, 6 CPU-driven karts: 4 races scored, every racer has
  4 places, the points add up, the host's play time covers the cup.

## Previews (`scripts/ui/level_clip.gd`)
- A pre-rendered fly-over per level: `tools/level_clips.sh` runs the game under xvfb with `--clip=OUT.jpg`
  (`scripts/clip_render.gd`): the pre-game fly-over camera (along the course; round other levels) is stepped
  through one loop and 24 frames go into one 6 x 4 JPG sheet (`ui/clips/<mode>_<level>.jpg`, 256 x 144 a frame,
  lossy import). It also makes the new tracks' card pictures and the cup cards (2 x 2 of its tracks).
- LevelClip plays the sheet as a flipbook at 6 fps with a crossfade: two TextureRects, no 3D, nothing while
  hidden. A cup plays its four tracks in turn. API in the file's header.
- Where: the pre-game map vote (a big preview over the card row of the card you're on, a cup's tracks named
  under it, the one showing lit), the vote menu's details card for any mode with maps (the host's DEFAULT MAP,
  or every map on ROTATION), the standings board (the next track). Paintball's five maps have clips too.
- Regenerate after changing a track: `LAB_PORT=78xx tools/level_clips.sh kart:<id>` (or `kart`, `paintball`).

## Kart model
"Kart" by scaranto (poly.pizza, CC0, 5992 tris), `models/car/gokart.glb`, drawn at its own proportions
(`vehicle.gd` data `model_len`, `model_yaw`) over the unchanged physics box; frame and rims take the racer's
colour (`tint`, `Models.tint`). Handling untouched.
