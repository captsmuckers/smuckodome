> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every citation was read against the
> code in this clone; verify before relying on a detail.

# Pre-match — Unity Port Notes

## Summary

The pre-match screen is the server-authoritative state machine that runs between a mode loading and the
match starting (`game._state == "intro"`). It owns: the READY flow and countdowns, the host START, the
soft/hard clocks, per-mode SETTINGS (host-edited, some rows votable), the MAP vote, the PRACTICE warm-up
(including ending into the real match), AWAY handling for people who weren't ready when the clock ran
out, and the host-away "take over settings" offer (`scripts/prematch.gd:2-41`).

It is **server-only logic**: `game.gd` owns one instance (`game.prematch`, `scripts/game.gd:555-556`) and
ticks it only on the server (`scripts/game.gd:372-374`). Clients never run it; they draw the screen from
the HUD dictionary key `"prematch"` (built by `prematch.hud()`, `scripts/game.gd:401-402`) and the
practice badge from key `"practice"` (`scripts/game.gd:408-409`), pushed to clients over the HUD RPC at
5 Hz (`scripts/game.gd:48`, `:397-422`, `:1177-1180`). Client input goes back as one string command per
request through `game.pregame_local()` → `pregame_ask` RPC → `prematch.ask()` (`scripts/game.gd:585-596`).

The screen is skipped for the lobby, modes without a how-to-play card, `--short` rounds and `--no-intro`
(`scripts/prematch.gd:122-125`); labs named `prematch*` force it on (`scripts/prematch.gd:41`, `:125`).

## Files

| File | Role |
|------|------|
| `scripts/prematch.gd` (972 lines) | The server-side state machine (`extends RefCounted`, `:1`). Clocks, ready, countdowns, practice, AWAY, acting host, suggestions. Holds one `MapVote` (`:108`) and one `PrematchStore` (`:109`). |
| `scripts/prematch_store.gd` (284 lines) | The per-screen SETTINGS state: values, votes, locks, flashes, the values the loaded level was built with; request handling (`ask()`), head-count refit, `apply_level()` before a mode loads, `level_changed()` check at match start (`:22-30`, `:97-179`, `:248-272`). |
| `scripts/prematch_settings.gd` (465 lines) | Static, shared by server and client: the row schema (mode `settings()` / META `"settings"` / shared rows), choices, validation, value parsing, the command line (`--set=` + old flag aliases), and the remembered values in `user://prematch.cfg` (`:9-29`, `:37-56`, `:306-353`, `:356-465`). |
| `scripts/ui/prematch_hud.gd` (1355 lines) | The client screen (title bar, clip / map picture, goal/score lines, CONTROLS / SETTINGS / TEAMS tabs, ready bar, MATCH IN / PRACTICE IN centre, take-over panel) and the practice badge. Pure drawing from the HUD dictionary; every action is a `_send()` → `game.pregame_local()` (`:567-570`). |

Supporting files the port must know about:

| File | What prematch uses |
|------|--------------------|
| `scripts/game.gd` | Owner: creates `prematch` (`:555-556`), calls `before_load`/`wanted`/`begin`/`tick`/`lab_tick`/`practice_tick`/`hud`/`practice_hud`/`ask`/`abort_practice` (`:184-185`, `:209-210`, `:372-374`, `:384`, `:402`, `:409`, `:520`, `:588`, `:594`); the RPCs (`:585-596`, `:1177-1180`); `replay_level` handshake (`:557`, `:196`). |
| `scripts/map_vote.gd` | The MAP row's vote: cards per mode, head-count fit, RANDOM, host lock, leader/winner (`:26-29`, `:114-216`, `hud()` `:220-225`). Owned by `prematch.maps` (`scripts/prematch.gd:108`). |
| `scripts/modes/mode.gd` | `setting(id)` reads the settled value on the server, schema default elsewhere (`:107-111`); `is_away(pid)` (`:116-117`); `practice_time()` cap, default 300 s (`:100-101`); `practicing` flag (`:56`). |
| `scripts/modes/round_mode.gd` | `static var it_turns` (session IT credit) saved/restored around practice (`scripts/prematch.gd:709`, `:802`, `:851`, `:876`); AWAY people rank last for IT (`round_mode.gd:393-394`); practice "win" restarts at round 1 (`round_mode.gd:472-474`). |
| `scripts/bots.gd` | `set_match_override()` — the BOTS row's per-match override (`bots.gd:47-53`, applied in `prematch_store.gd:257-260`). |
| `scripts/intros.gd` | How-to-play cards: `has_card()` gates the screen (`prematch.gd:123`); `card()` feeds the HUD's goal/score/controls/records text (`prematch_hud.gd:632-635`, `:721-729`, `:950-979`). |
| `scripts/teams.gd` | `plan_peers()` for the AWAY rebalance (`prematch.gd:672`). |
| `scripts/ui/hud.gd` | Hosts the screen (`:141-144`), calls `show_hud()` (`:756`), tracks `_pregame_on`/`_practice_on` (`:757-761`), routes the `{vote}` key (`:988-1004`) and the pause-menu buttons (`:372-381`). |
| `scripts/net.gd` | Roster (`players` `:27`), `host_id`/`is_host`/`i_am_host` (`:306`, `:324-330`), `is_bot` (`:419-420`), `my_id` (`:215-224`), `lab` (`:39`), `log_line` (`:588-593`), records request/reply (`:735-788`). |
| `scripts/wallet.gd` | `lab_tag()` — per-lab-port suffix on the settings file (`wallet.gd:32-38`, used at `prematch_settings.gd:366`). |
| Labs | `scripts/prematch_lab.gd`, `scripts/practice_lab.gd`, `scripts/prematch_settings_lab.gd`, `scripts/map_vote_lab.gd`, `games/sentai/practice_lab.gd`; runner `lab.sh:29-40`, `:91-94`. |

## Public API

`prematch.gd` declares **no signals** — everything is polling from `game.gd`'s `_physics_process`.

### `scripts/prematch.gd` (called by `game.gd` unless noted)

| Member | Called from | What it does |
|--------|-------------|--------------|
| `_init(g)` (`:115-118`) | `game.gd:556` | Stores the game; disables practice for `--no-practice` / `--lab=prematch_off` (`:117-118`). |
| `wanted(id) -> bool` (`:122-125`) | `game.gd:209` | Should this mode load get the screen? False for lobby, no-card modes, `Net.short_rounds`, `--no-intro`; labs only when `prematch*` and not `*_client`. |
| `keeps_plan() -> bool` (`:129-130`) | `game.gd:184` | True while a practice in/out, restart or level switch reloads the same mode: keep the team plan. |
| `begin()` (`:133-165`) | `game.gd:210` | The screen opens — or a pending reload branch runs instead: `restarting` (practice goes on, `:135-140`), `switching` (a level setting won: straight to `_go_now`, `:141-145`), `after_practice` (practice ended into the match: reload same level, real match at once, `:146-156`), `returning` (host's Back to settings: screen again, `:157-162`). Otherwise `_open()` (`:168-198`). |
| `tick(dt)` (`:238-306`) | `game.gd:374` (every physics tick while `_state == "intro"`) | All screen logic: prune left peers, refit maps/store, host idle, take offers, suggestion expiry, practice-vote timer, PRACTICE IN countdown, soft clock, MATCH IN countdown, hard cap, most-ready logic, all-ready → countdown. |
| `lab_tick(dt)` (`:943-957`) | `game.gd:372` | Creates and ticks the lab object for `--lab=prematch*` (dispatch `:946-956`). |
| `practice_tick(dt) -> bool` (`:747-781`) | `game.gd:384` | Every play tick during practice: AWAY-return check, practice cap countdown, end-practice vote, warnings, BACK IN, MATCH IN; `mode.is_over()` → `restart_practice()`. Returns true while practice owns the match (game.gd then skips `finish_match`, `game.gd:384-387`). |
| `hud() -> Dictionary` (`:909-927`) | `game.gd:402` | The HUD `"prematch"` entry (see Data formats). |
| `practice_hud() -> Dictionary` (`:897-905`) | `game.gd:409` | The HUD `"practice"` entry. |
| `ask(pid, what)` (`:373-485`) | `game.gd:588` (RPC), `game.gd:594` (local host) | The one input entry point: parses the string command (see Flow / Data formats). |
| `is_away(pid) -> bool` (`:682-683`) | `mode.gd:117` | Was this person not READY when the match started on the clock? |
| `value(id)` (`:739-740`) | `mode.gd:109` | The settled value of a settings row (`store.value`). |
| `abort_practice()` (`:868-880`) | `game.gd:520` (`_end_early`) | "Back to the yard" from practice: stops everything, restores IT turns, no screen, no match. |
| `allowed` (`:76`) | `game.gd:410` (`h["practice_ok"]`) | Practice enabled at all. |
| `practicing` (`:87`) | `game.gd:408`, `:518` | A practice round is running. |
| `t` (`:65`) | `game.gd:563-568` (`_intro_t` property) | The soft clock; the setter also resets `open_t` (wall_audit.gd holds it up). |
| `store` (`:109`) | `mode.gd:108`, labs | The `PrematchStore` instance. |
| `played` (`static`, `:70`) | internal | mode id → settings signature last played with (repeat detection). |

### `scripts/prematch_store.gd` (called by `prematch.gd` and `mode.gd`)

| Member | Called from | What it does |
|--------|-------------|--------------|
| `open(id, players)` (`:38-46`) | `prematch.gd:734` | Fresh screen for a mode: `S.resolve()` (default → remembered → command line), clears votes/locks/flashes. |
| `apply_level(game, players)` (`:248-263`) | `prematch.gd:735` | Before a mode loads: MAP base value into `game.replay_level` (RANDOM rolled), BOTS override into `Bots.set_match_override`, records the `applies: "level"` rows in `loaded`. |
| `ask(pid, what, editor, players, cur_map) -> String` (`:97-104`) | `prematch.gd:428` | One request; returns `""` (nothing changed), `"ok"`, `"game"` (game-changing) or `"reject: <why>"`; logs and appends to `log` (capped 50, `:101-103`). |
| `value(id, humans, cur_map)` (`:58-83`) | `prematch.gd:740`, `:258`, `:263`, `:270` | The value the game uses: MAP → map-vote leader; votable → lock or vote winner; else `values`. |
| `settled(humans, cur_map) -> Dictionary` (`:87-91`) | `hud()` path (`:283`) | Every row's current value. |
| `refit(players) -> bool` (`:206-210`) | `prematch.gd:249` | Head count changed: values/votes that no longer fit fall back (flash "CHANGED: ..."). |
| `tick(dt)` (`:238-242`) | `prematch.gd:251` | Ages the flashes. |
| `level_changed(humans) -> String` (`:268-272`) | `prematch.gd:626` | An `applies: "level"` row differs from what the level was built with → the mode must reload. |
| `hud(humans, cur_map) -> Dictionary` (`:276-284`) | `prematch.gd:926` | The HUD `"set"` entry. |
| `rows()` / `has_row(id)` (`:49-54`) | `prematch.gd:422`, `:503`; internal | Schema access. |
| `mode_id` (`:22`) | `mode.gd:108` | Which mode the store is open for. |

### `scripts/prematch_settings.gd` (static; used by server and client)

| Member | Called from | What it does |
|--------|-------------|--------------|
| `schema(mode_id, scr) -> Array` (`:66-99`) | `store.rows()` (`prematch_store.gd:50`), `prematch_hud.gd:1019`, `:1173` | A mode's rows, expanded: shared rows (`{"use": "bots"}`) filled in, `ROW_DEFAULTS` merged, cached in `_schemas` (`:58`). |
| `row(mode_id, id) -> Dictionary` (`:132-136`) | `prematch.gd:422`, `:503`; `prematch_store.gd:59`; `prematch_hud.gd:715`, `:1040`, `:1080`, `:1141`; `mode.gd:110` | One row, `{}` if unknown. |
| `defaults(mode_id) -> Dictionary` (`:139-143`) | `store._ask` reset (`prematch_store.gd:111`), `resolve` (`:340`) | Schema defaults. |
| `resolve(mode_id, players) -> Dictionary` (`:339-353`) | `store.open` (`prematch_store.gd:40`) | default → remembered (cfg) → host DEFAULT MAP → command line. |
| `choices(mode_id, r, players) -> Array` (`:166-196`) | `prematch_hud.gd:1149`; `fit_reason`, `label_of`, `parse`, `check` | `[[value, label, why_not], ...]` in order. |
| `parse(mode_id, r, text)` (`:239-267`) | `prematch.gd:506`; `store._ask` (`:134`, `:167`); `resolve` (`:347`); `cmdline` (`:330`) | Text → typed value or `null`. |
| `check(mode_id, id, value, players, values) -> String` (`:283-300`) | `store._ask` (`:139`, `:170`), `_vote` (`:195`) | `""` if fine, else a reject reason. |
| `fit_reason(mode_id, r, value, players) -> String` (`:200-216`) | `store._fit_all` (`:219`, `:221-223`), `prematch_hud.gd:1061` | `""` or e.g. `"NEEDS 6+"`; runs the row's `fits` func (Callable or static on the mode script). |
| `label_of(mode_id, r, value) -> String` (`:220-227`) | `prematch.gd:395` path, `prematch_store.gd:147`, `:226`; `prematch_hud.gd:716`, `:1046-1058`, `:1084`, `:1176` | Display label ("BEST OF 3", "SEED 41207"). |
| `shown(r, values) -> bool` (`:271-278`) | `store.value` (`:62`), `_ask` (`:128`); `prematch_hud.gd:1020`, `:1175` | `show_if` gate. |
| `_same(a, b) -> bool` (`:230-235`) | `store` (`:142`, `:270`); `prematch_hud.gd:1154`, `:1175` | Loose equality (string-coerce, float approx). |
| `remember` / `forget` / `remembered` (`:391-411`, `:381-387`) | `store._ask` (`:145`, `:112`, `:177`) | Persist / erase a row in `user://prematch.cfg`. |
| `map_default` / `set_map_default` (`:416-432`) | `resolve` (`:350-351`); `store._ask` (`:175`); `map_vote.gd:92-97` | The MAP row's remembered default (host DEFAULT MAP). |
| `import_old(old) -> Array` / `old_host_values() -> Dictionary` (`:437-465`) | `prematch.gd:393`; `game.gd:579` | One-time import of the host's old `user://settings.cfg` `[host] map_<mode>` values. |
| `cmdline(mode_id, args)` (`:306-335`) | `resolve` (`:352`) | `--set=id=value` + aliases (`--pb-map`, `--track`, `--cup`, `--deadline-perks`, `--fil-seed`, `--level-seed`, `--team-size`; `:54-55`). |
| `reload_cfg()` (`:377-378`) | remember lab | Drops the in-memory ConfigFile ("server restart"). |
| `clear_cache()` (`:111-112`) | tests | Drops `_schemas`. |
| `lab_schema` (`:59`) | `prematch_settings_lab.gd` | A lab's own rows injected into a mode's schema (`:70-71`). |
| `SHARED` / `ROW_DEFAULTS` / `NO_SCREEN` / `OLD_CFG` (`:37-56`, `:34`) | — | The shared rows (map, level, bots, rounds, teams, it), per-row defaults, modes without a screen, the old config path. |

### `scripts/ui/prematch_hud.gd` (client)

| Member | Called from | What it does |
|--------|-------------|--------------|
| `show_hud(h: Dictionary)` (`:574-596`) | `hud.gd:756` | Shows/hides the screen from the HUD dictionary; `"prematch"` key → screen, else `"practice"` key → badge; raises `hud.layer` (`:594-596`, see Port risks). |
| `hud` (var, `:39`) | `hud.gd:142` | Back-reference to the HUD (token filling, `cap_of`, `fill_prompt`, `fill_chips`, `layer`). |
| `step_row(rid, d)` (`:1140-1164`) | internal (`_row_input` `:1122-1136`) | Step a settings row: MAP → `set:map:step±1`; editor → `set:<id>:<value>`; anyone else → `suggest:<id>:<value>`. |
| `_send(what)` (`:567-570`) | all buttons | `game.pregame_local(what)`. |
| `_process(dt)` (`:1312-1316`) | Godot | Lab hooks: `prematch_net_client` / `prematch_map_client` drive a real client. |
| `_set_tab` / `_set_left` / `_toggle_more` | labs (`prematch_lab.gd:732-736`) | Tab/view switching (public in practice, underscore-private). |

Signals: none declared. The screen listens to `Net.records_received` (`prematch_hud.gd:308-310`;
declared `net.gd:735`, emitted `net.gd:786`) to refresh the RECORDS panel after `Net.request_records`
(`prematch_hud.gd:795`; `net.gd:741-745`).

## State

### Server (all of `prematch.gd` — never runs on a client)

Timers/clocks (`prematch.gd:65-75`): `t` soft clock (60 s, `:48`), `open_t` screen age (hard cap 180 s,
`:49`), `most`/`most_t` the 20 s most-ready clock (`:50`, `:67-68`), `go_t`/`go_why` the MATCH IN
countdown and its reason `"ready"`/`"host"`/`"time"`/`"auto"` (`:73-74`), `how` how the screen ended
(`:75`), `auto` a repeat's self-running STARTING IN 10 (`:69`).

People (`:71-72`): `ready` and `away` are `peer -> true` dictionaries; `roster()` is `Net.players.keys()`
(`:214-215`), `humans()` filters bots (`:218-219`); bots are force-ready every tick (`:239-241`).

Practice (`:84-100`): `prac_in_t`/`prac_why` (PRACTICE IN 3..1), `practicing`, `practice_t` (cap from
`mode.practice_time()`, default 300 s, `mode.gd:100-101`), `restarting`/`restarts`, `_warned` (the 60/10 s
warnings, `:62`), `_it_turns` (saved `RoundMode.it_turns`), `back_t`/`back_why` (BACK IN 3..1),
`after_practice`, `returning`, `post_practice`, `practices`.

Practice vote (`:78-83`): `pv_t`, `pv_by`, `pv_yes`/`pv_no` (peer dicts), `pv_used` (one per screen
visit), `pv_last` (`"passed"`/`"failed"`, labs). End-practice vote: `ep_yes`, `ep_t` (`:96-97`).

Host/acting host (`:102-106`): `acting_host` (peer id or 0), `host_idle`, `take` (peer → offer seconds
left), `suggest` (chips `{"pid","row","value","t"}`, max 3 + 10 s cooldown `_sug_cool`, `:499-515`).

Reload handshake (`:110-112`): `switching`, `carry` (1 practice / 0 match), `switched_from`; plus
`game.replay_level` (`game.gd:557`).

Repeat memory (`:70`): `static var played := {}` — mode id → `_sig()` (JSON of sorted `[key, value]`
pairs, `:202-205`). Static = whole session, survives screens and mode loads.

Store state (`prematch_store.gd:22-30`): `mode_id`, `values` (row → value), `votes` (row → peer → value,
votable rows other than MAP), `locks` (row → locked value), `flash` (row → `[seconds, why]`), `loaded`
(the level rows' values the built level used), `maps` (the MapVote), `n_fit`, `log`.

Map vote state (`map_vote.gd:26-29`, `:110-111`): `votes` (peer → map id or `"random"`), `lock`,
`choices` (cards for this head count), `rolled`, `mode`, `n_fit`.

### Client

The client keeps **no prematch state of its own** — only what the last HUD dictionary said:
`prematch_hud._h` (`prematch_hud.gd:99`), plus drawing caches keyed by signatures: `_mode`, `_clip_sig`,
`_ctl_sig`, `_rows_sig`, `_teams_sig`, `_faces_sig`, `_sug_sig`, `_prow_sig`, `_pkeys_sig`, `_bg_id`,
`_seen_flash`, `_badge`, `_show_adv`, `_preview_pad`, `_rtab`, `_left_view`, `_rec_level` (`:42-105`,
`:782`). It reads the schema locally from `prematch_settings.gd` (same statics as the server:
`prematch_hud.gd:1019`, `:1040`, `:1141`) and the roster from `Net.players`. `mode.setting()` on a
client returns the schema default, not the settled value (`mode.gd:106-111`) — anything a client must
build from (e.g. a seed) has to be sent explicitly by the mode.

## Flow

1. **Mode load.** The yard's vote picks a game → `game.request_mode(id)` sets `_pending_mode`
   (`game.gd:177-178`), handled next physics tick (`game.gd:360-364`). `server_load_mode()` (`:181-210`):
   keeps the team plan if `prematch.keeps_plan()` and it's the same mode (`:184`), then
   `prematch.before_load(id)` (`:185` → `prematch.gd:729-735`: fresh mode → `store.open()`; then
   `store.apply_level()` puts MAP/BOTS/level rows in place), the mode loads and spawns, `Bots.fill()`,
   and finally `if prematch.wanted(id): prematch.begin()` (`game.gd:209-210`).
2. **Screen opens.** `_open()` (`prematch.gd:168-198`) resets clocks/state, marks bots ready, starts the
   map vote (`maps.begin`, `:195`), and if this mode was played this session with the same settings
   (`played[mode_id] == _sig()`, `:196-198`) sets `auto` and a 10 s self-running STARTING IN countdown
   (`REPEAT`, `:53`).
3. **Tick.** While `_state == "intro"`, `game._physics_process` calls `prematch.tick(dt)` every physics
   tick (`game.gd:373-374`): prune peers that left (`prematch.gd:242-247`), refit map/store to the head
   count (`:248-250`), age flashes/offers/suggestions (`:251-264`), run the practice-vote timer (`:265-270`),
   reset `host_idle` while the host is READY (`:271-272`), then the PRACTICE IN countdown (`:273-278`),
   soft clock + hard cap (`:279-290`), most-ready logic — starts when more than half (not all) are ready,
   stops only when the count falls to a third (`:291-302`) — and the triggers: everyone ready →
   `_countdown("ready")`; soft clock or most-clock at zero → `_countdown("time")` (`:303-306`).
   While the screen is up, clients send zero movement (`game.gd:662-664`).
4. **Requests.** A client button / `{vote}` key / pause menu → `game.pregame_local(what)` (`game.gd:592-596`;
   sources: `prematch_hud.gd:567-570`, `hud.gd:988-1004`, `hud.gd:372-381`, `vote_menu.gd:108`, `:355`) →
   `pregame_ask` RPC → `prematch.ask(sender_id, what)` (`game.gd:585-588`). `ask()` (`prematch.gd:373-485`)
   dispatches in order:
   - `practice_on`/`practice_off` ignored (`:377-378`).
   - `map_default:<mode>:<id>` — host only, sets the remembered DEFAULT MAP (`:379-388`).
   - `import:<json>` — host's client, one-time old-settings import (`:389-396`).
   - During practice (`practicing and _state == "play"`): `practice_end` / `start` / `back` (`:397-409`).
   - Otherwise the screen must be up (`:410-411`); a host request resets `host_idle` and takes the acting
     host role back (`:412-416`).
   - `map...` → `maps.ask()` (`:417-419`; `map_vote.gd:161-179`: `map:<id>`, `map_step:±1`, `map_lock`).
   - `set:`/`lock:`/`default:`/`reset` → editor check (host or acting host, `:362-363`). A non-editor's
     `set:` on a **votable** row is their vote (`prematch_store.gd:135-136` → `_vote` `:183-201`); a
     non-editor's `set:` on a host-only (non-votable) row instead raises a take-over offer and a suggestion
     chip (`:420-427`). `store.ask()` validates; a host change tops the soft clock up to `HOST_KEEP` 30 s
     (`:428-433`); a `"game"` result → `_settings_changed()` (`:434-435` → `:336-349`: cancels a running
     countdown, restarts it at 10 s `RESTART` if its reason still holds; nobody is un-readied).
   - `suggest:<id>:<value>` (`:437-441` → `_suggest` `:499-515`, 10 s cooldown, max 3 chips).
   - `ready` (toggle) / `ready_on` / `unready` / `hold` (stops a repeat's auto countdown) / `start` (host:
     `_countdown("host")`) / `practice` (host: go; guest: start/cast the vote) / `practice_yes` /
     `practice_no` / `take_over` (`:442-485`).
5. **Countdown → go.** `_countdown(why, secs)` (`:309-331`) settles a running practice vote first, then
   sets `go_t`. At zero, `_go(practice)` (`:614-655`): checks the map vote winner (`maps.winner`, `:621-625`)
   and `store.level_changed()` (`:626-629`); if the loaded level isn't what won, sets `switching`,
   `carry`, `game.replay_level` and calls `game.request_mode()` — the reload comes back through `begin()`'s
   `switching` branch (`:141-145`) and starts at once. On a `"time"` start, everyone not ready is marked
   AWAY (`:632-635`); for team/1-vs-All games the team plan is rebalanced with AWAY players added last
   (`:637-645` → `_plan_with_away` `:667-678` using `teams.gd:86`). Then `_go_now()` (`:696-718`):
   `_state = "play"`, practice setup (cap, saved IT turns, `mode.practicing = true`, "PRACTICE!" announce)
   or "GO!" announce.
6. **AWAY.** `_away_tick()` (`:687-693`) runs from the first lines of `practice_tick()` (`:748-749`), and
   `game.gd` calls `practice_tick` on every play tick (`game.gd:384`) — so it also runs during the real
   match: an AWAY peer is cleared on their first real input (a button bit or move > 0.3, `:690`). Modes ask
   `mode.is_away()` (`mode.gd:116-117`); round_mode ranks AWAY last for IT (`round_mode.gd:393-394`).
7. **Practice.** Host `practice` → `_practice_in("host")`; a guest → `_pv_vote()` opens a 15 s vote
   (`PVOTE`, one per screen visit, `:520-540`); it passes early on >half yes with ≥2 yes, settles on a
   majority of votes cast with ≥2 yes (`:558-575`); the host's PRACTICE during a vote passes it (`:317-323`
   via `_countdown`). PRACTICE IN 3..1 (`:594-609`) clears READYs, then `_go(true)`. During practice
   (`practice_tick`, `:747-781`): the cap counts down with 1:00 / 0:10 warnings (`:858-864`); at
   `COUNTDOWN` left → `start_now("time")` (`:776-778`, `:785-793`); `mode.is_over()` → `restart_practice()`
   (`:885-891`: reload the same level, practice goes on; round_mode instead restarts at round 1 in place,
   `round_mode.gd:472-474`); anyone's `{vote}`/pause "Start match" → `_ep_vote()` end-practice vote
   (`:811-831`, 30 s `EPVOTE`, passes on >half); host "Back to settings" → `back_to_screen()` (`:835-843`)
   → BACK IN 3..1 → `_return_to_screen()` (`:847-855`). Ending into the match: `end_practice()` (`:797-808`)
   → reload → `begin()`'s `after_practice` branch (`:146-156`) → the real match on the same level/teams.
   "Back to the yard" → `game._end_early` → `abort_practice()` (`game.gd:518-520`).
8. **HUD sync.** Every 0.2 s (`HUD_INTERVAL`, `game.gd:48`, `:397-398`) the server builds the mode's HUD
   dictionary, adds `"prematch"` (+ `title`, cleared timer/lines/center/bars) while `_state == "intro"`,
   or `"practice"` while practicing, plus `"practice_ok"` (`game.gd:400-410`), sends it to its own HUD
   (`hud.set_hud`, `game.gd:420-421`) and broadcasts `_c_hud` (`:422`). `hud.set_hud` calls
   `prematch_hud.show_hud(h)` (`hud.gd:756`), which shows the screen or the badge and redraws from the
   dictionary; every button press goes back through step 4.

## Networking

`prematch.gd` itself has **no `@rpc`** — it's a `RefCounted`. All traffic goes through `game.gd` and
`net.gd`:

| RPC | Direction | Reliability | Payload | Where |
|-----|-----------|-------------|---------|-------|
| `game.pregame_ask(what: String)` | client → server | `"any_peer", "call_remote", "reliable"` | one string command (see Data formats) | `game.gd:585-588`; sender resolved with `multiplayer.get_remote_sender_id()`; server calls `prematch.ask()` |
| `game._c_hud(h: Dictionary)` | server → all clients | `"authority", "call_remote", "unreliable_ordered", 1` (channel 1) | the whole HUD dictionary, incl. `"prematch"` / `"practice"` / `"practice_ok"`; sent every 0.2 s | `game.gd:48`, `:397-422`, `:1177-1180`; drawn by `hud.gd:735-761` → `prematch_hud.gd:574-596` |
| `game._c_load_mode(id: String)` | server → all clients | `"authority", "call_remote", "reliable"` | mode id | `game.gd:213-214`; used by every reload (switching, practice restart/return, `after_practice`) via `request_mode` (`game.gd:177-178`, `:360-364`) |
| `game._c_announce(text, big)` | server → all clients | `"authority", "call_remote", "reliable"` | string + bool | `game.gd:1126-1129`; prematch announces "PRACTICE!" / "GO!" (`prematch.gd:711`, `:716`), practice warnings (`:863`), end-vote banner (`:817`), "Not enough votes" (`:763`), "PRACTICE AGAIN" (`:889`) |
| `net.records_ask(mode_id, level)` | client → server | `"any_peer", "call_remote", "reliable"` | two strings (≤64 chars each, `net.gd:751`) | `net.gd:749-753`; the screen's RECORDS panel asks via `Net.request_records` (`prematch_hud.gd:795`) |
| `net._c_records(mode_id, summary)` | server → client | `"authority", "call_remote", "reliable"` | mode id + summary Dictionary | `net.gd:783-788`; stores into `Net.records[mode_id]`, emits `records_received` (`net.gd:735`, `:786`); rate-limited 1/peer/s (`net.gd:757-770`) |

Indirectly: the roster (`Net.players`, incl. the `"bot"` and `"host"` flags) is replicated by `net.gd`'s
`_sync`/`_c_players` (`net.gd:340-344`); `prematch` reads it every tick (`prematch.gd:214-215`,
`:242-247`). `Net.log_line` (`net.gd:588-593`) prints and forwards to a dedicated server's GUI — prematch
logs every countdown, refusal, vote and AWAY event through it (e.g. `prematch.gd:330`, `:459`, `:608`,
`prematch_store.gd:100`).

Note the asymmetry: **commands are reliable, state is unreliable.** A dropped `_c_hud` just means a stale
frame (the next one lands 0.2 s later); a dropped command would be a lost click, so commands are reliable
and the client's panel "snaps back on the next HUD" when a request is rejected (`prematch_store.gd:11`).

## Data formats

### The command string (client → server)

Grammar documented at `prematch.gd:366-372` and `prematch_store.gd:6-10`; parsed in `ask()`
(`prematch.gd:373-485`) and `store._ask()` (`prematch_store.gd:107-179`). Fields are `:`-separated;
`store` splits with `split(":", true, 2)` so the value keeps any colons (`prematch_store.gd:122`).

- `ready` (toggle), `ready_on`, `unready`, `hold`
- `start` (host), `practice`, `practice_yes`, `practice_no`, `take_over`
- `set:<id>:<value>` — host/acting host sets a row; on a votable row it's the sender's vote
- `lock:<id>` — host locks/unlocks a votable row on their own pick
- `default:<id>:<value>` — host sets a votable row's base value (MAP: `""` → `"rotation"`, `prematch_store.gd:168-169`)
- `reset` — host: schema defaults + forget remembered values
- `suggest:<id>:<value>` — non-editor's request (chip on the host's panel)
- `map:<id>`, `map_step:+1` / `map_step:-1`, `map_lock` (map vote; `map_vote.gd:160-179`; MAP steps ride
  through `set:map:step±1`, `prematch_store.gd:188-190`, `prematch_hud.gd:1144-1146`)
- `map_default:<mode>:<id>` (host, from the vote menu, `vote_menu.gd:355`)
- `import:<json>` — host's client, once: `{mode id: map id}` from the old `settings.cfg` (`game.gd:575-581`)
- `practice_end`, `back` (practice phase), `practice_on`/`practice_off` (ignored, `prematch.gd:377-378`)

### The settings row dictionary (`prematch_settings.gd:9-21`, shared rows `:37-50`)

```
{"id": "rounds", "label": "ROUNDS", "type": "choice",     # choice | toggle | int | map | seed | team_mode
 "choices": [[1, "ONE ROUND"], ...],                      # choice / team_mode: [value, label]
 "min": 0, "max": 0, "step": 0,                           # int only
 "default": 3, "help": "...",
 "applies": "match",                                      # match: read at match start | level: level rebuilds when it differs
 "remember": true,                                        # kept in user://prematch.cfg
 "votable": false,                                        # everyone votes, host can lock (MAP is true)
 "advanced": false,                                       # folded under MORE OPTIONS
 "cosmetic": false,                                       # true: a host change doesn't restart the countdown
 "show_if": {"team_mode": "teams"},                       # conditional visibility
 "fits": "fits_rounds"}                                   # static func(value, players) -> "" | "NEEDS 6+"
```

Shared rows: `map`, `level`, `bots`, `rounds`, `teams`, `it` (`:37-50`); a mode references one with
`{"use": "bots"}` and may override any key (`:87-90`). Defaults for a mode without its own `settings()`:
MAP (where `MapVote.has_maps`) + BOTS (`:103-108`).

### The HUD `"prematch"` dictionary (`prematch.gd:909-927`)

```
{"t": int,                 # clock shown (soft or most-ready), seconds, ceiled
 "ready": [pid...], "people": [pid...], "bots": [pid...], "n": int,
 "go": int,                # MATCH IN seconds (-1 none)
 "why": String,            # "ready" | "host" | "time" | "auto"
 "most": bool, "pin": int, # PRACTICE IN (-1 none)
 "offer": bool,            # practice allowed
 "acting": int,            # acting host pid (0 none)
 "take": [pid...],         # take-over offers live
 "after": bool, "pv_used": bool, "auto": bool,
 "pv": {"by": pid, "yes": [pid...], "no": [pid...], "t": int},   # only while a practice vote runs
 "sug": [{"pid", "row", "value"}...],                            # only when suggestions exist
 "teams": {pid: 0|1},                                            # team games only (mode's teams win, :918-923)
 "maps": {...},                                                  # map-vote modes (below)
 "set": {...}}                                                   # the store's HUD entry (below)
```

`"maps"` (`map_vote.gd:220-225`): `{"c": [cards], "v": {pid: map id}, "lock": String, "cur": String,
"lead": String, "n": {map id: count}}`; a card is `{"id","name","pic","lo","hi","ok","clip"}`
(`map_vote.gd:49-64`).

`"set"` (`prematch_store.gd:276-284`): `{"mode": String, "v": {row: value}, "s": {row: settled value},
"votes": {row: {pid: value}}, "lock": {row: value}, "flash": {row: why}, "np": int}`.

The HUD `"practice"` dictionary (`prematch.gd:897-905`): `{"t": int, "n": int, "back": int, "go": int,
"why": String, "ep": {"yes": [pid...], "y": int, "t": int}}`.

### Saved file: `user://prematch.cfg`

`ConfigFile` (INI-style), path `"user://prematch%s.cfg" % Wallet.lab_tag()` (`prematch_settings.gd:365-366`;
lab tag per `--port`, `wallet.gd:32-38`). Sections are mode ids, keys are row ids, values are strings
(`remember`, `:391-401`; a typed seed > 0 is stored as `-1`/GENERATED, `:397-398`). `forget` erases a
section (`:405-411`). A `_import` section holds `done=true` after the one-time old-settings import
(`:437-453`). The old file is `user://settings.cfg`, section `[host]`, keys `map_<mode>` (`OLD_CFG`,
`:34`; read by `old_host_values()`, `:457-465`). Labs skip the file entirely except
`prematch_settings_remember` (`:361-362`), which gets a per-port file via the lab tag.

### Misc

- Repeat signature `_sig()`: `JSON.stringify` of sorted `[key, value]` pairs (`prematch.gd:202-205`).
- `store.log`: `[pid, what, result]` triples, capped at 50 (`prematch_store.gd:101-103`).
- Team plan: `{pid: 0|1}` (`prematch.gd:667-678`, `teams.gd:86`).
- Peer-keyed dicts (`ready`, `away`, `pv_yes`, `pv_no`, `ep_yes`, `take`, map `votes`): keys are ints in
  memory; the HUD reader defensively accepts string keys too because JSON round-trips stringify them
  (`prematch_hud.gd:803`, `:911`, `:1044`).

## Labs that test it

Runner: `lab.sh` — `mode_of()` maps each lab to its mode (`lab.sh:29-40`), the suite list and the
headless invocation are at `:91-94` (`--headless --fixed-fps 60`). Dispatch inside the game:
`prematch.lab_tick()` picks the lab object by name (`prematch.gd:943-957`); labs observe moments through
`_lab_event()` (`:970-972`: `"go"`, `"countdown"`, `"cancel"`, `"cd_restart"`, `"hold"`, `"most"`,
`"most_off"`, `"practice_in"`, `"pvote"`, `"pvote_fail"`, `"back_in"`, `"back"`, `"ep_vote"`, `"ep_fail"`,
`"over"`, `"restart"`, `"warn60"`, `"warn10"`, `"yard"`, `"acting"`, `"refit"`, `"away_back"`) and
`_lab_go()` (`:961-964`).

| Lab file | Labs | Covers |
|----------|------|--------|
| `scripts/prematch_lab.gd` (header `:2-47`) | `prematch_timer`, `prematch_ready`, `prematch_most_ready`, `prematch_force`, `prematch_off`, `prematch_repeat`, `prematch_hold`, `prematch_away` (tug), `prematch_cap`, `prematch_pv_settle`, `prematch_restart`, `prematch_join`, `prematch_afk`, `prematch_pad`, `prematch_net` (+ real `--join` client `prematch_net_client`), `prematch_practice_host`, `prematch_practice_vote`, `prematch_practice_return` | The screen's flow: clocks, ready/most-ready, host start vs guest start, HOLD, AWAY + team rebalance, hard cap, repeats, AFK take-over, pad-only input, real-network client (spawns a child process, `:838-848`; client hook `client_tick` `:800-835`, driven from `prematch_hud.gd:1313-1314`). |
| `scripts/practice_lab.gd` (header `:2-26`) | `prematch_practice`, `prematch_practice_rounds` (lawn_chairs), `prematch_practice_cap`, `prematch_practice_yard`, `prematch_practice_yardvote`, `prematch_replay` (kart), `prematch_practice_keys` (deadline), `prematch_practice_soak` (not in lab.sh), `prematch_practice_shot` | The practice warm-up: votes, mode-end restarts, the cap and warnings, back-to-yard (host and vote), same-track replay, key routing in a mode that uses `{vote}` itself. |
| `scripts/prematch_settings_lab.gd` (header `:2-19`) | `prematch_settings_sync`, `prematch_settings_reject`, `prematch_settings_remember`, `prematch_settings_fit` (+ real client `prematch_settings_client`, `:139-151`) | Settings sync to a real client, rejects (guest changes, unknown rows, bad values), the remembered cfg surviving a restart, head-count refit; injects lab rows via `S.lab_schema` (`prematch_settings.gd:59`, used at `:70-71`). |
| `scripts/map_vote_lab.gd` (header `:2-23`) | `prematch_map_keys`, `prematch_map_host`, `prematch_map_random`, `prematch_map_default`, `prematch_map_6v6`, `prematch_map_kart` (kart), `prematch_map_nopreview`, `prematch_map_net` (+ `prematch_map_client`), `prematch_map_shot` | The MAP row: stepping with real input, host lock/unlock, RANDOM fitting, the host DEFAULT MAP, 12-player greying, kart cups, no-preview modes, real-network voting. |
| `games/sentai/practice_lab.gd` (header `:2-19`) | `prematch_sentai_2`, `prematch_sentai_4`, `prematch_sentai_2_off`, `prematch_sentai_4_off`, `prematch_sentai_leave` (mode `lobby`) | The full practice → screen → real-match chain with real `--join` clients on the dedicated server, incl. role picks surviving dropouts. |

`--lab=prematch*` is also what forces the screen on when other skips would (`prematch.gd:125`), and
`prematch_off` / `--no-practice` disable practice (`:117-118`).

## Port risks (Godot-specific behaviour)

1. **RPC semantics.** `pregame_ask` is `@rpc("any_peer", "call_remote", "reliable")` with the sender taken
   from `multiplayer.get_remote_sender_id()` (`game.gd:585-588`) — in Unity Netcode this is a
   `[ServerRpc(RequireOwnership = false)]` (or a server message with sender identity). The HUD push is
   `unreliable_ordered` on channel 1 (`game.gd:1177`): out-of-order packets are dropped, so the client can
   miss frames — the port must not assume every 0.2 s frame arrives, and must not put anything
   state-critical on that channel.
2. **Server-only simulation, dt-driven.** All timers are `dt` accumulators in `_physics_process`
   (`game.gd:355`, `:373-374`), not wall-clock timers; labs run at `--fixed-fps 60` (`lab.sh:93`). A
   Unity port should keep prematch on the fixed-update loop to preserve lab determinism.
3. **Stringly-typed protocol.** Every request is one string with `:` separators, parsed by
   `split(":", true, 2)` (`prematch_store.gd:122`) and prefix checks (`what.begins_with("set:")`,
   `prematch.gd:420`). Values may contain `:` (the value part keeps the remainder). Typed structs would be
   cleaner in C#, but the wire format and the reject-string results (`"reject: <why>"`,
   `prematch_store.gd:99-100`) are part of the contract (labs read them).
4. **Untyped dictionaries everywhere.** `store.values` mixes ints, floats, bools and strings per row type;
   `_same()` does loose comparison with string coercion and float approx (`prematch_settings.gd:230-235`);
   `_sig()` stringifies to JSON (`prematch.gd:202-205`). Godot Dictionaries keep int keys in memory but
   JSON round-trips stringify them — the HUD reader accepts both (`prematch_hud.gd:803`, `:911`, `:1044`).
   In C# this needs a deliberate value model (e.g. `JsonElement`-style or a typed row union).
5. **Static / process-wide state.** `Prematch.played` (`prematch.gd:70`), `PrematchSettings._schemas` /
   `_cfg` / `_lab_defaults` (`prematch_settings.gd:58-59`, `:358`, `:423`), `RoundMode.it_turns`
   (`round_mode.gd:61`), `Bots.match_override` (`bots.gd:49`), `MapVote._base_cache` (`map_vote.gd:45`).
   These survive scene loads for the process lifetime; Unity domain reloads and scene management will
   break equivalents unless explicitly kept (e.g. `DontDestroyOnLoad` or a static session service).
6. **`user://` ConfigFile.** `user://prematch.cfg` with a lab-tag suffix (`prematch_settings.gd:365-366`,
   `wallet.gd:32-38`) and the one-time import from `user://settings.cfg` (`:34`, `:437-465`). Unity needs
   an equivalent persistent path + INI-ish parsing; note values are stored as strings and re-parsed with
   `S.parse` on load (`:347`).
7. **`hud.layer = 20 if on else 1`** (`prematch_hud.gd:594-596`) assigns a property that `hud.gd` never
   declares (grep finds no `layer` member in `scripts/ui/hud.gd`; only `_results_layer.layer = 8`,
   `hud.gd:112`) and nothing reads. It works in Godot only as a dynamic property on the node. Looks like a
   leftover — do not port the behaviour without checking intent; the real layering is done by node order
   (`hud.gd:141-144`, the screen under the pause menu).
8. **Node-path lookups.** `get_node_or_null("/root/Main/Game")` (`prematch_hud.gd:563-564`,
   `hud.gd:374`, `net.gd:758`) and `Engine.get_main_loop()` scene-tree walks (`prematch_settings.gd:122-129`)
   couple the systems to the scene layout. Unity equivalents: DI or a service locator.
9. **Runtime `load()` of scripts by path.** `load("res://scripts/modes/lobby.gd").type_of(...)`
   (`prematch.gd:660-662`, `:931`), `load("res://scripts/teams.gd").plan_peers(...)` (`:672`),
   `load("res://scripts/modes/kart_race.gd")` (`prematch_hud.gd:806`), `preload` for labs
   (`prematch.gd:936-939`, `prematch_hud.gd:576`, `:1314`). In Unity these are just type references —
   simpler, but note the dynamic dispatch (`has_method` checks, `get("quiet_go")` at `prematch.gd:715`,
   `scr is Script and _has_static(...)` at `prematch_settings.gd:115-119`, `:214-215`) implies interfaces
   or duck typing that C# must model (e.g. `IFitsFunc`, optional `settings()` via an interface).
10. **Input plumbing.** Buttons swallow `ui_accept`/`jump` via `gui_input` + `accept_event()`
    (`prematch_hud.gd:158-161`); `{vote}` is handled in `hud.gd:988-1004` and routed by `_pregame_on` /
    `_practice_on`; pad focus navigation uses `focus_neighbor_top` (`prematch_hud.gd:753-765`);
    `get_viewport().set_input_as_handled()` (`:1300`, `:1303`, `:1306`, `:1309`). Unity UI/Input System
    event propagation differs; the "never Space/Enter for READY/START/PRACTICE" rule
    (`prematch_hud.gd:21-23`) is a real requirement, not an accident.
11. **`call_deferred` ordering.** `grab_focus.call_deferred()` (`prematch_hud.gd:604`, `:1030`),
    `pregame_local.call_deferred("import:...")` (`game.gd:581`) — the import must not race the mode load.
12. **Command-line args.** `OS.get_cmdline_user_args()` (`prematch.gd:117`, `:123`;
    `prematch_settings.gd:307-308`) for `--no-practice`, `--no-intro`, `--set=`, the aliases (`:54-55`).
    Unity's `Environment.GetCommandLineArgs()` works but the `--` separator convention differs.
13. **`JSON.stringify` / `JSON.parse_string`** (`prematch.gd:205`, `:391`; `game.gd:581`) — the repeat
    signature and the import payload. Key order in Godot's stringify of the sorted array is deterministic
    because keys are sorted first (`:203-205`); keep that or repeats will misfire.
14. **`PackedStringArray` joins** (`prematch.gd:395`, `:638`; `prematch_hud.gd:708`, `:777`, `:1344`) —
    cosmetic. The code writes `", ".join(PackedStringArray(...))` (Godot 4's `String.join(parts)`); the
    C# equivalent is `string.Join(", ", parts)`.
15. **Spectators.** `Net.spectating` makes the screen read-only (`prematch_hud.gd:622`, `:652`,
    `:674-684`); the server still counts them out of `humans()` (roster is `Net.players`,
    `prematch.gd:214-215`; spectators live in `Net.spectators`, `net.gd:372-373`).
16. **The reload handshake is async.** `_go()` sets `switching`/`carry`/`game.replay_level` and calls
    `game.request_mode()` (`prematch.gd:646-654`); the actual reload happens on a later physics tick
    (`game.gd:360-364`) and comes back through `begin()` (`prematch.gd:141-145`). `replay_level` is reset
    by `server_load_mode` after the mode reads it (`game.gd:196`). A Unity port must keep this
    "request now, act next frame" ordering or the team-plan keep (`game.gd:184`, `prematch.keeps_plan()`)
    breaks.
17. **Practice restores static IT turns** by swapping `RoundMode.it_turns` around every practice exit
    (`prematch.gd:709`, `:802`, `:851`, `:876`) — practice IT turns must never count. If the port stores
    IT turns per-session in a service, gate writes on `!practicing` instead of the swap.
18. **Records rate limiting** uses `SceneTree.create_timer` (`net.gd:766`) — one answer per peer per
    second; the screen re-asks whenever the MAP pick changes (`prematch_hud.gd:788-796`), so the port
    needs the same throttle or the server will answer every HUD frame.