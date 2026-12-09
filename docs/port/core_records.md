> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by a text-only model (unreviewed line by line). Every claim cites `file:line` from reading the
> code only; no Godot run. Re-read the code before porting.

# Records — Unity Port Notes

Abbreviations: **R** = `scripts/records.gd`, **N** = `scripts/net.gd`, **G** = `scripts/game.gd`,
**W** = `scripts/wallet.gd`, **RES** = `scripts/results.gd`, **LAB** = `scripts/records_lab.gd`,
**HUD** = `scripts/ui/prematch_hud.gd`, **MODE** = `scripts/modes/mode.gd`,
**PB** = `scripts/modes/paintball.gd`, **KART** = `scripts/modes/kart_race.gd`.

---

## Summary

Per-game records, kept **only on the server**: personal bests, the server's all-time top-5 table per
stat, and the last match's MVP, for every mode (`R:2-3`). The pre-match screen's MORE panel shows them
(`R:3`, `HUD:785-796`).

Key properties:

- **Identity is the wallet key**, not the peer id or the typed name: a hash of the player's own random
  token (`W:41-42`, sha256 of the token, first 32 chars; the token is 16 random bytes in
  `user://settings.cfg`, `W:45-53`). So a reconnect or a rename keeps your records, and a typed name
  can't take them (`R:33-35`). Players with no wallet (server-made bots, `--bot` test clients) are
  never recorded (`R:35`, `R:140-142`).
- **Recording is automatic** — no mode has to do anything: `G.finish_match()` calls
  `Records.record_match()` with the results card (`G:437`, `R:21-27`). A mode *may* also expose
  `records_stats()` for real bests (`MODE:485-489`, optional, default `{}`), and may post stats
  mid-match with `Records.record_stats()` (kart cup races, `KART:868-874`). Practice never records
  (`R:27`; practice skips the over-check in `G:384-387`, and `record_stats` checks `mode.practicing`,
  `R:248`).
- **Storage**: one JSON file per mode in `user://records/<mode>.json` (a `_lab_<port>` tag in labs),
  written via a temp file and swapped in (`R:37-39`, `R:108-121`). Kept in memory after the first read
  (`R:39`, `R:54`).
- **Clients never touch the store.** They ask the server (`Net.request_records`) and receive a
  display-ready summary dictionary (`R:18-19`, `N:741-745`). All formatting happens server-side.

---

## Files

| File | Role |
|---|---|
| `scripts/records.gd` | The store itself: a `RefCounted` subclass used entirely statically (`R:1`). Loading/saving (`R:61-121`), recording (`R:178-301`), summary building (`R:304-340`), ranking/formatting helpers (`R:343-398`). |
| `scripts/net.gd:730-801` | The request/answer plumbing: `request_records`, the two RPCs, rate limiting, the client-side cache `Net.records`, the `records_received` signal, and the `--records-print` test hook. Also calls `Records.remember(id)` when a player disconnects (`N:495`). |
| `scripts/game.gd:186` | Calls `Records.match_start(id)` when the server loads a mode (remembers everyone's wallet key). |
| `scripts/game.gd:427-438` | `finish_match()` (server-only, see `G:366`, `G:386-387`) builds the results card (`RES.build`, `G:436`) then calls `Records.record_match(self, mode, card)` (`G:437`). |
| `scripts/wallet.gd` | Identity source: `key_of(token)` (`W:41-42`), `lab_tag()` (`W:32-38`). The per-peer wallet (with the key) lives in `Net._wallets`, set in `_wallet_open` (`N:617-630`, key at `N:627`). |
| `scripts/modes/mode.gd:485-489` | The optional mode contract: `records_stats() -> Dictionary`, default `{}`. |
| `scripts/modes/paintball.gd:1918-1921` | Example mode stats: `outs` ("Most outs in a match") and `hits`, both int counters with suffixes. |
| `scripts/modes/kart_race.gd:2497-2514` | Example with per-level stats: `lap` (fastest lap, note = track title) and `race` (best race time, `"level": track_id`). Mid-match posting at `KART:868-874` (cup races 1–2, not in practice). |
| `scripts/results.gd:10-13, 68-72, 94` | The card data `record_match` consumes: `unit` and `rows[]` with `pid`, `name`, `bot`, `win`, `mvp`, `val`. |
| `scripts/ui/prematch_hud.gd` | The only UI consumer: connects `records_received` (`HUD:308-310`), asks on MORE/level change (`HUD:788-796`), kart track-level logic (`HUD:799-807`), renders the panel from `Net.records` (`HUD:810-839`). |
| `scripts/records_lab.gd` | The end-to-end lab test (see "Labs"). |
| `scripts/main.gd:335-336` | `--records-print=<mode>[@level]` client option → `Net.records_print` (test hook). |
| `lab.sh:66` | `records` lab entry (runs against paintball). |

---

## Public API

Everything in `records.gd` is `static`; callers do
`const Records = preload("res://scripts/records.gd")` (`N:734`, `LAB:12`).

### Called by other code (outside records.gd)

| API | What it does | Callers |
|---|---|---|
| `Records.summary(mode_id: String, peer_id: int, level := "") -> Dictionary` | Builds the display summary for one player: personal bests, top-`TOP` server tables, last MVP (`R:306-340`). `level` selects per-level stats (kart track id); `""` leaves per-level stats out (`R:15-17`, `R:314-317`). | `N:743` (host path, peer 1), `N:780` (server answer) |
| `Records.record_match(game, mode, card: Dictionary)` | Match over: +1 PLAYED per human on the card, +1 WINS if won, +1 MVP if MVP, applies `mode.records_stats()` (or a generic "Best score" from the card's value column when the mode has none and the card has a unit), sets `last_mvp`, saves (`R:182-242`). | `G:437` |
| `Records.record_stats(game, mode)` | Post `mode.records_stats()` now, mid-match. No generic counters, no MVP. Skips practice (`R:246-252`). | `KART:874` |
| `Records.match_start(mode_id: String)` | A mode loaded: remember every current player's wallet key for this game; a new mode id clears the old list (`R:153-158`). | `G:186` |
| `Records.remember(pid: int)` | Keep this player's key + name (called when they leave, before the wallet is dropped) (`R:162-169`). | `N:495` |
| `Records.SKIP_MODES` | `["lobby", "lab"]` — never recorded, never answered (`R:52`). | `N:759` |
| `Records.lab_keys` | (labs only) peer → key for fake players with no wallet (`R:55`). | `LAB:29, 46, 98, 142` |

### Used internally / by the lab (public but not called by game code)

- `Records.key_of(pid) -> String` — wallet key of a person in this match, or `""` for bots/no wallet;
  falls back to the key remembered at match start (`R:140-148`).
- `Records.data(mode_id) -> Dictionary` — load (and cache) a mode's file; falls back to the `.tmp`
  file; an unreadable file is kept aside as `.bad` (`R:82-105`).
- `Records.save(mode_id)` — atomic-ish write: `.tmp` → delete old → rename (`R:108-121`).
- `Records.forget()` — clear the in-memory cache (`R:125-126`).
- `Records.wipe()` — (labs) delete this lab's record files (`R:130-136`).
- `Records.dir() -> String` — `"user://records%s/" % Wallet.lab_tag()` (`R:61-62`).
- `Records.clean_id(mode_id) -> String` — lowercase, keep `[a-z0-9_]`, max 48 chars (`R:66-71`).
- `Records.fmt(def, v) -> String` — display formatting (`R:370-384`); `Records.ago(secs)` (`R:391-398`).
  Both exercised by `LAB:116-117`.
- Constants: `TOP := 5` (`R:45`), `GENERIC` = wins/mvps/played counters with `order` 100/101/102
  (`R:47-51`).

### Net-side API used by UI

- `Net.request_records(mode_id: String, level := "")` — ask for a summary (`N:741-745`). Host gets it
  synchronously; clients send the `records_ask` RPC.
- `signal Net.records_received(mode_id: String, summary: Dictionary)` (`N:735`).
- `Net.records` — client cache, mode id → last summary (`N:736`).
- `Net.records_ask_from(pid, mode_id, level)` — the server-side entry split out so the lab can call it
  without a real peer (`N:756-757`).
- `Net.records_print(what)` — (tests) re-ask every 5 s and print each answer (`N:791-801`).

### Mode contract

- `mode.records_stats() -> Dictionary` — optional; `{stat_id: {...}}`, see "Data formats"
  (`MODE:485-489`). Checked with `has_method` (`R:191`, `R:248`).
- `mode.practicing` (`MODE:56`) — checked by `record_stats` (`R:248`).

---

## State

**All authoritative state is server-side.** Clients only hold the last summary they were sent.

Server (`records.gd` statics):

| Var | What it is |
|---|---|
| `_cache` (`R:54`) | mode id → its data exactly as in the file. Filled on first `data()` read, never invalidated except by `forget()` (`R:125-126`). |
| `lab_keys` (`R:55`) | (labs) peer → fake wallet key. |
| `_match_keys` (`R:56-57`) | peer → `[wallet key, name]` for everyone seen in the current mode's matches, so a player who leaves before the results still gets recorded. Cleared when the mode id changes (`R:154-156`). |
| `_match_mode` (`R:58`) | the mode id `_match_keys` belongs to. |

Server (`net.gd`):

| Var | What it is |
|---|---|
| `_wallets` (`N:627`) | peer → `{"key": wallet key, "w": wallet}`; the identity source for `key_of` (`R:145`). Erased on disconnect (`N:497`), after `remember` (`N:495`). |
| `_records_asked` (`N:737`) | peer → msec of last answer; the 1-per-second rate limit. Erased on disconnect (`N:498`). |
| `_records_late` (`N:738`) | peer → `[mode, level]` waiting for the rate-limit second to pass. |

Client:

| Var | What it is |
|---|---|
| `Net.records` (`N:736`) | mode id → last summary received. Keyed by mode id only — a request with a different `level` overwrites the entry (`N:785`); the UI re-asks when the level changes (`HUD:788-796`). |

Disk: one JSON file per mode, `user://records/<clean_id>.json` (`R:74-75`), plus `.tmp` (mid-save),
`.bad` (unreadable) variants (`R:87-103`).

---

## Flow

### Asking for records (the MORE panel)

1. UI asks: `Net.request_records(mode, level)` (`HUD:795`; kart passes the selected track as `level`,
   `HUD:799-807`).
2. Host: `_c_records` is called directly with `Records.summary(mode_id, 1, level)` — peer 1 is the
   server itself (`N:742-743`). Client: `records_ask.rpc_id(1, mode_id, level)` (`N:745`).
3. Server validates: not a server, or `mode_id`/`level` longer than 64 chars → drop (`N:751-752`).
   Then `records_ask_from` (`N:753`): the mode must exist (`G.has_mode`, `G:169-170`) and not be in
   `SKIP_MODES`, else drop — "a made-up id would cost two file opens and a cache entry" (`N:757-760`).
4. Rate limit: one answer per peer per second. If answered within the last second, the latest ask is
   stored in `_records_late` and a SceneTree timer re-fires `_records_send` after the wait (`N:761-768`).
5. `_records_send`: drops the ask if the peer left (`N:776`), stamps `_records_asked` (`N:778`), and
   RPCs `_c_records` only if the peer is a real connected peer (`N:779-780`).
6. `Records.summary` builds the dictionary (`R:306-340`): stat ids filtered by level and sorted by
   `order` then id (`R:313-318`); per stat, the top-`TOP` table plus the asker's own row if they have
   one (`R:319-334`); `last_mvp` with an `ago` string (`R:335-339`).
7. Client `_c_records`: store in `Net.records[mode_id]`, emit `records_received` (`N:784-786`).
   The pre-match HUD refills the panel (`HUD:308-310`, `HUD:811-839`).

### Recording a match (server)

1. Mode loads: `G.server_load_mode` → `Records.match_start(id)` snapshots everyone's wallet key
   (`G:186`, `R:153-158`).
2. (Optional, mid-match) a mode posts stats: kart cup races 1–2 call `Records.record_stats(game, self)`
   (`KART:868-874`) → `_apply` + `save`, nothing else (`R:246-252`).
3. A player disconnects mid-match: `Net._on_peer_disconnected` calls `Records.remember(id)` **before**
   erasing their wallet and player entry (`N:495-497`), so `key_of` can still resolve them via
   `_match_keys` (`R:148`).
4. Match over: `G.finish_match()` (server-only: `G:366`, `G:386-387`) builds the card
   (`RES.build`, `G:436`) and calls `Records.record_match(self, mode, card)` (`G:437`).
5. `record_match` (`R:182-242`):
   - clean the mode id; skip `""`, `SKIP_MODES`, null mode (`R:183-185`);
   - load data, ensure the three `GENERIC` defs exist (`R:186-188`);
   - stats: `mode.records_stats()` if it has the method; else if the card has a `unit` (PTS, $,
     FLOOR...), build a generic `"score"` stat from the card's `val` column, higher is better
     (`R:189-199`);
   - generic counters: per card row that is not a bot and has a wallet key (deduped by key — a player
     who left and came back has two rows, `R:201-209`): PLAYED +1, WINS +1 if `row.win`, MVP +1 if
     `row.mvp` (`R:210-215`);
   - `_apply` the mode stats (`R:216`, `R:271-301`): per-level stats get id `"stat@level"` (`R:276`);
     `add` stats accumulate (`R:291-293`); best-value stats keep the better value, `low` meaning lower
     is better; `v <= 0` (unless `low`), NaN and inf are skipped (`R:294-301`);
   - `last_mvp`: the MVP row(s); if none (solo vs bots), the best-placed human with label
     `"TOP PLAYER"` (`R:217-227`). Value: the mode's first non-level stat value if > 0 (or any, for a
     `low` stat), else the card's `val` + unit (`R:228-239`);
   - `save(mid)` (`R:242`).

### Reading back

`data()` (`R:82-105`): cache hit → return; else try `<mode>.json` then `<mode>.json.tmp`
(`R:87-93`); a file that exists but can't be parsed is renamed to `.bad` so the next save can't write
over it (`R:99-103`); the result is cached even when empty (`R:104`).

---

## Networking

Two RPCs, both in `net.gd`; `records.gd` itself has none and is never called on clients.

| RPC | Direction | Reliability | Payload | Notes |
|---|---|---|---|---|
| `records_ask(mode_id, level)` (`N:749-753`) | client → server | `@rpc("any_peer", "call_remote", "reliable")` | two Strings | Server checks `multiplayer.is_server()`, length ≤ 64 each, then `records_ask_from(get_remote_sender_id(), ...)` (`N:751-753`). |
| `_c_records(mode_id, summary)` (`N:783-788`) | server → client | `@rpc("authority", "call_remote", "reliable")` | String + nested Dictionary | Stores `records[mode_id]`, emits `records_received`, optionally prints (`N:785-788`). |

- The host never goes over the wire: `request_records` calls `_c_records` directly with peer id 1
  (`N:742-743`); `_records_send` only RPCs when `multiplayer.get_peers().has(pid)` (`N:779`).
- Rate limiting is server-side: one answer per peer per second, latest ask wins via a
  `get_tree().create_timer(...).timeout` callback (`N:762-768`).
- The summary payload contains only display-ready strings (values already run through `fmt`,
  `R:327`, `R:332`) — clients do no formatting. It does include other players' names (`R:327`).
- Nothing about records is ever sent to clients except this one summary; wallet keys stay server-side
  (the lab comment at `LAB:29` notes a fake key "would" be sent to a peer otherwise).

---

## Data formats

### 1. Save file (one JSON per mode)

`{"v": 1, "defs": {...}, "players": {...}, "last_mvp": {...}}` (`R:40-41`, `R:78-79`), written with
`JSON.stringify(_cache[mode_id], " ")` (`R:117`).

- `defs`: stat id → definition, the `records_stats()` entry minus `by`/`notes`, plus `order`
  (`R:277-283`). Per-level stats are stored under id `"stat@level"` (`R:276`).
- `players`: wallet key → `{"name": String, "s": {stat id: {"v": float, "note": String, "t": unix int}}}`
  (`R:255-263`, `R:301`). `name` is refreshed on every record (`R:259-260`).
- `last_mvp`: `{"label": "MVP" | "TOP PLAYER", "name": "A / B", "value": String, "when": unix int}`
  (`R:240-241`).

### 2. `records_stats()` (mode → records)

`{stat_id: {"label", "fmt": "time"|"int", "low": bool (lower better), "prefix", "suffix",
"names": {int-like key: word}, "level": "" (per-level), "order"?, "add"?, "by": {peer: value},
"notes": {peer: note}}}` (`R:29-31`, fields read at `R:271-301`). Examples: `PB:1919-1921` (outs/hits),
`KART:2500-2514` (lap with notes, per-track race). `add: true` makes it a counter (`R:291-293`,
`GENERIC` at `R:47-51`).

### 3. Results card (input to `record_match`)

`{"unit": String, "rows": [{"pid", "name", "bot", "win", "mvp", "val", ...}]}` (`RES:10-13`,
`RES:68-72`, `RES:94`). `val` is `-1.0` when the player has no value (`RES:13`, `RES:72`); rows with
`val < 0` are skipped for the generic score stat (`R:196`).

### 4. Summary (server → client, and the shape the UI reads)

`{"mode", "level", "personal": [{"id", "label", "value", "note", "rank"}],
"server": [{"id", "label", "rows": [{"rank", "name", "value", "note", "you"}]}],
"last_mvp": {"label", "name", "value", "when", "ago"}}` (`R:6-14`, built at `R:306-340`).
`rank` 0 never appears here (personal entries always carry their table rank, `R:333`); the doc comment
mentions 0 = not ranked (`R:9`). Lists are in display order: mode stats first (insertion `order`,
`R:281-282`), then WINS/MVP/PLAYED (`order` 100-102, `R:48-50`).

### 5. Ranking rules (`_table`, `R:345-366`)

Best first (`low` → ascending, else descending), ties share a rank ("1, 1, 3") and are listed by who
got there first (`t`), then by key (`R:358-365`). Counter stats at 0 are left out (`R:354-355`).

---

## Labs that test it

- **`./lab.sh records`** (`lab.sh:66`) runs `scripts/records_lab.gd` against paintball. It fakes two
  wallet-keyed players plus the host, ends a match through `game.finish_match()`, and checks
  (`LAB:2-10`, `LAB:66-144`):
  - personal bests, ranks, display order (`LAB:67-77`);
  - the server table with `you` flags, and PLAYED summed across players (`LAB:73-81`);
  - `last_mvp` set, `ago == "just now"` (`LAB:76`);
  - the host request path (`Net.request_records` answers at once, `LAB:83-85`);
  - restart: `forget()` then re-read from disk gives the same summary (`LAB:87-88`);
  - a save cut short between delete and rename: the `.tmp` file is read back (`LAB:90-93`), and a
    later save produces the real file and no `.tmp` (`LAB:94-95`);
  - reconnect with a new peer id but the same wallet key keeps the bests; a late joiner gets an empty
    personal list; a bot gets nothing (`LAB:96-105`);
  - a worse value never replaces a best, a better one does (`LAB:106-114`);
  - `fmt` time/name formatting, `clean_id("../../etc/x") == "etcx"` (`LAB:116-118`);
  - an unreadable file is kept as `.bad` and not written over (`LAB:119-129`);
  - a made-up mode id gets nothing (no cache entry), and a second request in the same second is
    rate-limited (`LAB:130-139`).
- **`--records-print=<mode>[@level]`** (`main.gd:335-336` → `N:791-801`): on a joined client, asks
  every 5 s and prints each answer as one `RECORDS <json>` line — for hand checks over the real network.

---

## Port risks (Godot-specific behaviour)

1. **`user://` virtual filesystem** and the `FileAccess` / `DirAccess` / `JSON` APIs (`R:61-62`,
   `R:87-102`, `R:112-121`). Unity needs `Application.persistentDataPath` and plain file IO.
2. **The save is not a true atomic replace**: write `.tmp` → *delete* the old file → rename
   (`R:113-121`). There is a window where neither file exists; a crash mid-save loses the old data,
   mitigated by the `.tmp` fallback on load (`R:87-93`). Godot's `DirAccess.rename_absolute` also
   fails across volumes. Keep the same file layout so existing server files load (the port plan says
   exactly that, `docs/designs/unity_port_plan.md:151`).
3. **Tight coupling to the `Net` autoload**: `records.gd` reaches into `Net.is_bot`, `Net.players`,
   `Net._wallets`, `Net.lab` directly (`R:141`, `R:145`, `R:157`, `R:166-167`, `R:173`, `R:175`).
   The port needs an injected identity/player provider (the plan sketches `IWalletKeys`,
   `docs/designs/unity_port_plan.md:135`).
4. **Wallet-key compatibility**: the key is `token.sha256_text().substr(0, 32)` (`W:41-42`), token =
   16 random bytes hex-encoded (`W:45-53`). A Unity port must reproduce the same hash or it cannot
   read existing record files.
5. **Duck typing / Variant coercion everywhere**: `mode.has_method("records_stats")` (`R:191`,
   `R:248`); card rows read as dictionaries with implicit casts `float(r.val)`, `int(r.pid)`,
   `bool(r.get("bot", false))` (`R:196-197`, `R:203-204`); `int(cur.get("v", 0))` truncates
   (`R:268`). C# needs typed DTOs or explicit parsing; GDScript's silent Variant conversions have no
   direct equivalent.
6. **JSON key types**: JSON object keys are always strings. `fmt` compares `int(k) == int(v)` against
   the `names` map (`R:371-374`); `_apply` iterates `by` with `int(pid)` (`R:286-287`). C# dictionaries
   from JSON will have string keys — parse explicitly.
7. **Time sources**: `Time.get_unix_time_from_system()` (wall clock) for `t`/`when` (`R:241`, `R:268`,
   `R:301`, `R:338`) — tie-breaks by `t` can misbehave if the clock jumps; `Time.get_ticks_msec()`
   (monotonic) for the rate limit (`N:763`, `N:778`). Also `get_tree().create_timer(...).timeout` for
   the delayed answer (`N:766`) — needs a Unity-side timer.
8. **Integer division**: `ago()` uses `secs / 60`, `secs / 3600`, `secs / 86400` (`R:395-398`) —
   GDScript 4 integer division floors; C# `/` on ints does too, but be deliberate.
9. **Godot string/array idioms**: `String.join(PackedStringArray)` (`R:229`, `R:240`), `substr(0, 48)`
   (`R:71`), `to_lower()` (`R:68`), the `mini()` builtin (`R:325`), `Dictionary.duplicate()` is a
   shallow copy (`R:336`).
10. **Static-only class as global state**: `extends RefCounted` with all-static members (`R:1`) —
    process-lifetime state (`_cache`, `_match_keys`). A C# `static class` matches, but note labs
    isolate state via `Wallet.lab_tag()` from `--port=` command-line args (`W:32-38`, using
    `OS.get_cmdline_user_args()`), and `_cache` is only cleared by `forget()` (`R:125-126`). Two
    server processes sharing one directory would race; nothing prevents it today.
11. **RPC serialization**: the summary is a nested Dictionary/Array sent as a Godot Variant over a
    reliable channel (`N:783-786`). Unity needs an equivalent (JSON or a custom serializer). The
    payload is display-ready strings only, which keeps the client side simple.
12. **Host shortcut assumes peer 1 is the server** (`N:743` passes peer id 1 as "me"); Godot's
    multiplayer convention. Don't hardcode it differently in Unity.
13. **NaN/inf guards**: best-value stats skip NaN/inf and non-positive values unless `low`
    (`R:297-298`). C# `float.NaN`/`Infinity` behave the same numerically, but note JSON cannot
    represent them — the guard is what keeps files clean.
14. **`sort_custom` with lambdas** (`R:318`, `R:358-363`): the exact tie-break order (value → time →
    key) and shared-rank logic (`R:364-365`) are part of the observable behaviour the lab checks
    (`LAB:74-75`).
15. **`push_warning`** for the `.bad` case (`R:103`) — map to Unity logging.
16. **Client cache keyed by mode id only** (`N:736`, `N:785`): a `level` request overwrites the
    previous summary for that mode; the UI re-asks when the level changes (`HUD:788-796`). Preserve
    this or the kart per-track panel will show stale data.