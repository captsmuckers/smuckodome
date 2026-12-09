# GDScript to C#: cheat sheet for this codebase

Every row is a real line (`file:line`) and its C# under CONVENTIONS.md. Helpers named here exist: `GdMath`, `GdVec`,
`GdFormat`, `GdDict`, `GdSort`, `GdVar`, `GdJson`, `Rgba/Aabb/Rect2` (`port/core/Gd`), `GodotRng`, `GodotGlobalRandom`
(`port/core/Rng`), `Seeded` (`port/core/Procgen`), and the interfaces in `port/core/*` and
`port/unity/Assets/SmuckoDome/*`. Exact Godot behaviours were checked on godot 4.7.2 (see `port/tests/Gd/GdCompatTests.cs`).
Lessons from review get added at the bottom.

## Types and values

| GDScript (where) | C# |
| --- | --- |
| `var time_left := -1.0` (mode.gd:33) | `public double TimeLeft = -1.0;` (GDScript float = double) |
| `var round_n := 0` (round_mode.gd:65) | `int RoundN` (counts); `long` for seeds, hashes, ticks, money products |
| `var spawn_center := Vector3(0, 1.5, 0)` (mode.gd:32) | `Vec3 SpawnCenter = new Vec3(0, 1.5f, 0);` (`using Vec3 = System.Numerics.Vector3;`, Godot space) |
| `const GRASS := Color(0.36, 0.62, 0.28)` (mode.gd:6) | `public static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f);` |
| `AABB(lo, Vector3(sx, height, sz))` (mode.gd:244) | `new Aabb(lo, new Vec3(sx, (float)height, sz))` |
| `Vector3.UP`, `Vector3.BACK`, `Vector3.ZERO` (big_rick/game.gd:368) | `GdVec.Up`, `GdVec.Back` (= +Z), `Vec3.Zero`. Godot `FORWARD` is (0,0,-1): `GdVec.Forward` |
| `int(x)` on a float (bots.gd:107 `int(r[0])`) | `(long)x` / `(int)x` (truncates). On a loose value: `GdVar.Int(x)` |
| `float(d[k])` (mode.gd:322) | typed: just the value; loose: `GdVar.Float(d[k])` |
| `str(x)` (main.gd:57) | `GdFormat.Str(x)` (`str(2.0)` is `"2.0"`, `str(null)` is `"<null>"`) |
| `x is float` (mode.gd:366) | `x is double` (loose values only) |
| `INF` (model_hull.gd:56), `TAU` (hitbox_audit.gd:118), `PI` | `double.PositiveInfinity` / `GdMath.INF`, `GdMath.TAU`, `GdMath.PI` |
| `enum { PRED = 0, HIT = 1, ... }` (feel/hitmarker.gd:9) | `public enum HitMark { Pred = 0, Hit = 1, ... }` (keep the numbers) |
| `x in [2, 3, 4]` | `x == 2 \|\| x == 3 \|\| x == 4` |
| `a if cond else b` (mode.gd:210) | `cond ? a : b` (only one side runs: matters for random draws) |
| `match phase:` with string cases (round_mode.gd:449) | `switch (Phase) { case RoundPhase.Countdown: ... break; }` (phase strings become an enum: `RoundPhase`) |

## Dictionary

| GDScript (where) | C# |
| --- | --- |
| `var round_wins := {}  # peer -> rounds won` (round_mode.gd:67) | `GdDict<int, long> RoundWins = new GdDict<int, long>();` (iterated: GdDict) |
| `d.get(pid, 0.0) + n` (round_mode.gd:227) | `d.Get(pid, 0.0) + n` |
| `d.has(pid)` (mode.gd:284) | `d.Has(pid)` |
| `d.erase(pid)` (round_mode.gd:318) | `d.Remove(pid)` |
| `for pid in d:` (round_mode.gd:141) | `foreach (var kv in d) { int pid = kv.Key; ... }` |
| `for pid in votes.keys():` while erasing (map_vote.gd:130) | `foreach (int pid in votes.Keys())` (Keys() is a copy: safe) |
| `round_points.values().max()` (round_mode.gd:132) | loop over `d.Values()` keeping the max (no LINQ in ticks); empty = GDScript error, so guard as the GDScript does |
| `d.erase(pid); d[pid] = v` (mode.gd:329-332 bump) | `ModeScoring.Bump(d, pid, n)` or `d.Remove(pid); d[pid] = v;` (GdDict moves it to the end, like Godot) |
| `DEFAULT.duplicate(true)` (clips.gd:61) | a copy constructor / `Clone()` on the typed class (deep); `GdDict.Duplicate()` is shallow |
| `row.merge(SHARED[...], true)` (prematch_settings.gd:89) | `row.Merge(other, overwrite: true)` |
| `{"m": Vector2, "b": int}` input dicts (round_mode.gd:196) | `InputFrame` struct (`Core.Net`) |
| `{"title": .., "timer": .., "lines": ..}` HUD (round_mode.gd:656) | `HudData` (`Core.Modes`) |

## Array

| GDScript (where) | C# |
| --- | --- |
| `var out: Array = []` (mode.gd:291) | `var out = new List<IPlayer>();` (the element type it really holds) |
| `out.append(p)` / `append_array` (round_mode.gd:378) | `Add` / `AddRange` |
| `ids.slice(0, mini(want, ids.size()))` (round_mode.gd:377) | `ids.GetRange(0, Math.Min(want, ids.Count))` (slice end is exclusive) |
| `winners.filter(func(pid): return _live(pid) and in_round(pid))` (round_mode.gd:205) | `winners.FindAll(pid => Live(pid) && InRound(pid))` (outside ticks; in a tick write the loop) |
| `s.find(from)` (map_vote.gd:171) / `has` / `erase(x)` (first match) | `IndexOf` / `Contains` / `Remove` |
| `stack.pop_back()` (mode.gd:260) | `var n = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1);` |
| `var skip: Array[RID] = []` typed array (casino/buttons.gd:806) | `List<T>` of that type |
| `PackedInt32Array()` / `PackedFloat32Array()` (game.gd:738) | `List<int>` / `List<float>` (or `int[]` when fixed size) |
| `ids.sort_custom(func(a, b): return damage_by[a] > damage_by[b])` (mode.gd:305) | `GdSort.Custom(ids, (a, b) => damageBy[a] > damageBy[b]);` |
| `arr.sort()` | `GdSort.Natural(list)` (strings: ordinal) |
| `ids.shuffle()` (round_mode.gd:387, teams.gd:42) | `g.Shuffle(ids)` with the `GodotGlobalRandom g` passed in |
| `pool.pick_random()` (map_vote.gd:214) | `g.PickRandom(pool)` |
| `"   ".join(PackedStringArray(parts))` (mode.gd:557) | `string.Join("   ", parts)` |

## Strings and formatting

| GDScript (where) | C# |
| --- | --- |
| `"%s: $%d in damages" % [pname_of(pid), int(damage_by[pid])]` (mode.gd:308) | `GdFormat.F("%s: $%d in damages", PNameOf(pid), (long)damageBy[pid])` |
| `"PRACTICE  %d:%02d" % [w / 60, w % 60]` (prematch.gd:863) | `GdFormat.F("PRACTICE  %d:%02d", w / 60, w % 60)` (int division and % truncate like C#) |
| `"%s y%.1f dir%d r=%.2f" % [...]` (hitbox_audit.gd:130) | `GdFormat.F(...)`: `%.1f` rounds the exact binary value, ties to even (`"%.1f" % 2.25` = `"2.2"`); .NET `ToString("F1")` gives `"2.3"`: never use it |
| `"%d ms ... %s%% loss" % [...]` (fake_lag.gd:38) | `GdFormat.F("%d ms ... %s%% loss", ...)` (`%%` is a literal %) |
| `"[%s] %-14s %s" % [t, source, line]` (directory.gd:74) | `GdFormat.F("[%s] %-14s %s", t, source, line)` |
| `"%d" % 3.7` | `"3"` (GdFormat truncates floats for %d) |
| `"ROUND %d" % round_n` (round_mode.gd:191) | `GdFormat.F("ROUND %d", (long)RoundN)` (single value: pass it alone) |
| `fmt.get_slice(":", 0).strip_edges()` (mode.gd:372) | `GdStrings.StripEdges(GdStrings.GetSlice(fmt, ":", 0))` (get_slice gives "" past the end; strip_edges trims codes <= 32) |
| `rest.substr(rest.find("%s") + 2)` (mode.gd:376) | `GdStrings.Substr(rest, rest.IndexOf("%s", StringComparison.Ordinal) + 2)` (Godot substr never throws) |
| `fmt.contains(":")`, `fmt.count("%")` (mode.gd:375, 368) | `fmt.Contains(":")`, `GdStrings.Count(fmt, "%")` |
| `.trim_prefix("(").trim_suffix(")")` (mode.gd:379) | `GdStrings.TrimSuffix(GdStrings.TrimPrefix(s, "("), ")")` |
| `"x".repeat(n)` (mode.gd:556) | `new string('x', n)` / `string.Concat(Enumerable.Repeat(s, n))` |
| `what.begins_with("map:")` (map_vote.gd:164) | `what.StartsWith("map:", StringComparison.Ordinal)` |
| `title.capitalize()` (round_mode.gd:608) | Godot capitalize splits camelCase/underscores and title-cases words ("FIRE WARS" -> "Fire Wars"): `GdStrings.Capitalize(s)` (signature exists; body in card L1-00a with golden data) |
| `str(opts["model-info"]).split("\|")` (main.gd:81) | `s.Split('\|')` (Godot keeps empty parts too, like C#) |
| `s.to_upper()`, `to_lower()` | `ToUpperInvariant()`, `ToLowerInvariant()` |
| `s.length()`, `s.unicode_at(i)` (seeded.gd:37-38) | code points: `char.ConvertToUtf32`; ASCII-only text can use `Length` and `s[i]` |
| `_canon(v).md5_text()` (seeded.gd:102) | MD5 of UTF-8, lowercase hex (`Seeded.LayoutHash` already does it) |
| `token.sha256_text()` (wallet.gd:42) | `ICrypto.Sha256Hex(token)` |
| `hash(pname)` on a String (looks.gd:52) | `GdMath.HashString(pname)` (djb2; `absi(hash(x))` -> `Math.Abs((long)GdMath.HashString(x))`) |
| `hash(bytes)` / `hash(dict)` on anything else (artillery/terrain.gd:188, 235) | not reproducible: any stable C# hash; never golden-test it |

## Math helpers (exact equivalents)

| GDScript (where) | C# |
| --- | --- |
| `snappedf(r, 0.01)` (hitbox_audit.gd:128) | `GdMath.Snapped(r, 0.01)` |
| `move_toward(influence, 1.0, dt / BLEND_T)` (climb_pose.gd:194) | `GdMath.MoveToward(influence, 1.0, dt / BlendT)`; vectors: `v.MoveToward(to, d)` |
| `lerpf(0.75, 0.18, skill(pid))` (bot_brain.gd:36) | `GdMath.Lerp(0.75, 0.18, Skill(pid))` (unclamped) |
| `a.lerp(b, t)` on vectors (model_hull.gd:331) | `a.Lerp(b, t)` (GdVec) |
| `lerp_angle(yaw, want, 1.0 - exp(-2.5 * dt))` (camera_rig.gd:175) | `GdMath.LerpAngle(yaw, want, 1.0 - Math.Exp(-2.5 * dt))` |
| `wrapf(x, -PI, PI)` (modes/lab.gd:260) | `GdMath.Wrapf(x, -GdMath.PI, GdMath.PI)` |
| `wrapi(_focus + d, 0, _cards.size())` (ltw_race_card.gd:260) | `GdMath.Wrapi(focus + d, 0, cards.Count)` |
| `posmod(i + d, s.size())` (map_vote.gd:176) | `GdMath.PosMod(i + d, s.Count)` |
| `fposmod(ph, 1.0)` (climb_pose.gd:284) | `GdMath.FPosMod(ph, 1.0)` |
| `fmod(0.13 + k * 0.29, 1.0)` (bots.gd:115) | `GdMath.FMod(...)` (= C# `%` on doubles; NOT Math.IEEERemainder) |
| `clampf(..)`, `clampi(..)` (audio.gd:182, bots.gd:107) | `GdMath.Clamp`, `GdMath.ClampI` (or Math.Clamp: same) |
| `maxf/minf/maxi/mini/absf/absi` | `Math.Max/Min/Abs` |
| `round(x)` / `int(round(d.length() / seg))` (build.gd:309) | `GdMath.Round(x)` / `GdMath.RoundI(...)` (half away from zero) |
| `roundi(..)` (pegdrop.gd:290), `ceili(..)` (bugs.gd:317), `floori(p)` (slots.gd:837) | `GdMath.RoundI`, `GdMath.CeilI`, `GdMath.FloorI` |
| `ease(k, 0.3)` (results_card.gd:719) | `GdMath.Ease(k, 0.3)` |
| `smoothstep(0.0, 1.0, _sw)` (climb_pose.gd:239) | `GdMath.SmoothStep(0.0, 1.0, sw)` |
| `deg_to_rad(..)` (aim.gd:79), `rad_to_deg(atan2(-d.z, d.x))` (build.gd:310) | `GdMath.DegToRad`, `GdMath.RadToDeg(Math.Atan2(-d.Z, d.X))` |
| `signf(side_j)` (player.gd:1321) | `GdMath.Sign(sideJ)` (returns 0 for 0, a double) |
| `x.is_equal_approx(y)` (cards.gd:220) | `GdMath.IsEqualApprox` / `v.IsEqualApprox(w)` |
| `exp(-18.0 * dt)` (prop.gd:217) | `Math.Exp(-18.0 * dt)` |
| `v.normalized()` | `v.Normalized()` (GdVec: zero stays zero) |
| `v.length()`, `distance_to` (bot_brain.gd:149) | `v.LengthGd()`, `a.DistanceTo(b)` (GdVec) |
| `e.relative.limit_length(120.0)` (camera_rig.gd:127) | `v.LimitLength(120.0)` |
| `aim.rotated(Vector3.UP, a)` (player.gd:606) | `aim.Rotated(GdVec.Up, a)` |
| `fwd.signed_angle_to(facing, Vector3.UP)` (player.gd:423) | `fwd.SignedAngleTo(facing, GdVec.Up)` |
| `Vector2(d.x, d.z).length()` (round_mode.gd:161) | `new Vec2(d.X, d.Z).LengthGd()` |
| `Color.from_hsv(fmod(0.13 + k * 0.29, 1.0), 0.55, 0.9)` (bots.gd:115) | `Rgba.FromHsv(GdMath.FMod(0.13 + k * 0.29, 1.0), 0.55, 0.9)` |
| `col.darkened(0.55).lerp(Color(0.3, 0.3, 0.3), 0.5)` (world_buttons.gd:186) | `col.Darkened(0.55).Lerp(new Rgba(0.3f, 0.3f, 0.3f), 0.5)` |
| `Basis(Vector3.UP, yaw)`, `Transform3D(Basis(), pos)` (mode.gd:211, 349) | game logic passes `(pos, yaw)`; `IEntity.Teleport(pos, yaw)`, `IGame.Spawn(kind, pos, yaw, data)`. Full basis math stays in engine code (GdSpace) |

## Randomness

| GDScript (where) | C# |
| --- | --- |
| `Seeded.new(s, ["gn_safe"]).i(0, 2)` (grandmas_nap/procgen.gd:150) | `new Seeded(s, new object[] { "gn_safe" }).I(0, 2)` |
| `rng.seed = CLASSIC_RNG; rng.randf_range(2.6, 3.8)` (sentai/procgen.gd:87, 105) | `var rng = new GodotRng(ClassicRng); rng.RandfRange(2.6f, 3.8f)` (float math) |
| `randf_range(-e, e)` global (bot_brain.gd:42) | `g.RandfRange(-e, e)` on the `GodotGlobalRandom g` passed in (64-bit, 3 draws) |
| `randi() % 100000` (bot_brain.gd:29) | `g.Randi() % 100000` (uint) |
| `shot_rng(pid, n, k) -> RandomNumberGenerator` (weapon_feel.gd:154) | returns `GodotRng` |
| `LevelSeed.pick(game, SEED_PREFIX, {...})` (artillery/game.gd:215) | phase 2/3 engine helper (`Game` side); the seed then feeds `Seeded` |

Server code that used the global generator gets `GodotGlobalRandom` from the session (`Game.Rng`, phase 2). Tests seed it.

## Project helpers (by use count)

| Helper (uses) | Where it went |
| --- | --- |
| `Build.*` (2,455): `Build.box(self, Vector3(ARENA * 2, 1, ARENA * 2), Vector3(0, -0.5, 0), GRASS)` (_template/game.gd:46) | `Build.Box(transform, new Vec3(Arena * 2, 1, Arena * 2), new Vec3(0, -0.5f, 0), Grass)` (`Game.World.Build`, same arguments, Godot space) |
| `Net.*` autoload (542): `Net.players.has(pid)` (mode.gd:284), `Net.lab` (round_mode.gd:207), `Net.is_bot(pid)` (mode.gd:339), `Net.log_line` | `Game.Roster.Players.Has(pid)`, `Game.Roster.Lab`, `Game.Roster.IsBot(pid)`, `Game.Roster.LogLine` (`IRoster`); `Net.Wallet.length_pay` -> `WalletRules.LengthPay`; `Net.POINTS` -> `PartyLedger.Points` |
| `game.players_by_peer` (719), `game.inputs` (507), `game.spawn` (320), `game.announce` (317), `game.fx` (303) | `Game.PlayersByPeer`, `Game.Inputs`, `Game.Spawn(kind, pos, yaw, data)`, `Game.Announce(text, big)`, `Game.Fx(kind, pos, size)` (`IGame`) |
| `UI.*` theme (669, scripts/ui/theme.gd) | one USS file + `Game.UI.Theme` helpers (phase 2, Claude) |
| `Audio.at(event, pos, size, pitch)` (259; grandmas_nap/game.gd:1993) | server: `Game.Sfx(event, pos, size, pitch)`; client-only sound: `Audio.At(...)` (Game, phase 2) |
| `Seeded` (124) | `Core.Procgen.Seeded` |
| `Chips.*` (130): `Chips.top_up(w, day)` (casino_lab.gd:245) | `ChipsRules.TopUp(w, day)` |
| `Buttons` casino (111) / `buttons.add(self, "pump%d" % i, self, WorldButtons.face(...), {...})` (big_rick/game.gd:368) | `WorldBtns.Add(this, GdFormat.F("pump%d", i), transform, WorldButtonPose.Face(...), new ButtonOptions { ... })` |
| `WF` weapon feel (100) | `Core.Feel.WeaponFeel` (phase 1) |
| `Controls` (100) | `Game.Input` (new Input System) + prompt text helpers |
| `Wallet` (87) | `Core.Economy.WalletRules` / `WalletStore` |
| `LevelSeed` (79), `Reach` (79) | `Game` seed handshake; `Core.Procgen.Reach` |
| `BotBrain` (57): `BotBrain.steer(self, p, Vector3(spot.x, 0, z), 0.5)` (tug_of_war.gd:1075), `BotBrain.mem(self, pid)` (deadline/game.gd:6953) | `Game.Bots.Steer(this, p, new Vec3(spot.X, 0, z), 0.5)`, `Game.Bots.Mem(this, pid)` (`IBotDriver`; pure parts `Core.Bots.BotRules`) |
| `Interp.drawn(n)` / `drawn_pos(n)` (61; lunch_feel.gd:183) | `entity.DrawnPosition` (client visuals). In Unity: rigidbody interpolation on, `transform` in Update = drawn pose; `Interp.off(n)` = a plain child Transform, nothing to do |
| `award(lines, seated_total, "Musical Genius: %s (%d stops seated)", "fame")` (lawn_chairs/game.gd:1226) | `Award(lines, seatedTotal, "Musical Genius: %s (%d stops seated)", AwardKind.Fame)` (format string kept verbatim) |
| `game.announce("SIT!", true)` (lawn_chairs/game.gd:416) | `Game.Announce("SIT!", true)` |

## Godot language features

| GDScript (where) | C# |
| --- | --- |
| `extends "res://scripts/modes/round_mode.gd"` (_template/game.gd:1) | `public sealed class XMode : RoundModeBase` |
| `const Build = preload("res://scripts/build.gd")` (mode.gd:5) | a `using` of the namespace; static classes are called directly |
| `const RoundLab = preload(...)` then `RoundLab.new(self)` (round_mode.gd:88, 332) | `new RoundLab(this)` (labs become tests: usually not ported) |
| `static var it_turns := {}` (round_mode.gd:61) | `public static GdDict<string, long> ItTurns = new ...;` (process-wide: reset it in tests) |
| `func _init(): round_time = 45.0` (_template/game.gd:37-41) | `public override void Configure() { base.Configure(); RoundTime = 45.0; }` |
| `super(pid)` / `super.everyone()` (round_mode.gd:298, 259) | `base.VoiceFx(pid)` / `base.Everyone()` |
| `var buttons:` with `get:` (mode.gd:813-818) | a property (`public IWorldButtons WorldBtns => ...`) |
| `if has_method("recompute_target"): call("recompute_target")` (round_mode.gd:326) | a virtual with an empty default (`RecomputeTarget()`); duck typing becomes an interface or a virtual |
| `p.has_meta("is_player")`, `e.set_meta("nograb", true)` (mode.gd:682, casino/craps.gd:354) | `e is IPlayer`; `e.Meta["nograb"] = true` (shared keys) or a typed field (keys one mode owns) |
| `is_instance_valid(p.vehicle)` (mode.gd:208) | `p.Vehicle != null && p.Vehicle.Valid` |
| `signal player_joined(id: int)` + `player_joined.emit(id)` (net.gd:7, 301) | `public event Action<int>? PlayerJoined;` + `PlayerJoined?.Invoke(id);` |
| `Net.player_joined.connect(func(pid): ...)` (chat.gd:29) | `Game.Roster.PlayerJoined += OnJoined;` and `-=` in OnDestroy (avoid lambdas you cannot unsubscribe) |
| `await get_tree().create_timer(1.0).timeout` (main.gd:101) | a coroutine (`yield return new WaitForSeconds(1f)`) in engine code, or a countdown field in a tick (preferred in game logic) |
| `func_x.call_deferred()` (main.gd:53) | run it at the start of the next tick (a queued Action in GameSession) |
| `Time.get_ticks_msec()` (audio.gd:271) | `IClock.TicksMsec()` (Core) |
| `Engine.get_physics_frames()` (bot_brain.gd:115) | `Game.Net.Tick` (server ticks) |
| `OS.get_cmdline_user_args()` (boot.gd:18) | `IRunInfo.UserArgs` |
| `JSON.parse_string(text)` (browser.gd:117) | `GdJson.Parse(text)` (numbers come back as double) |
| `print("LAB %s %s" % [...])` (mode.gd:727) | labs are not ported; their checks become NUnit tests |

## Networking (how the project sends state)

The Godot build has four channels; the port keeps all four (`Net/INetFacade.cs`, `Game/Snapshots`):

1. **Input**, client to server, every physics tick, unreliable-ordered: `rpc_id(1, "_s_input_ex", m, r, aim, b, o, pc, d)`
   (game.gd:688, 698-709), stored in `game.inputs[pid]`. Port: GameSession sends an `InputFrame`; modes read `Game.Inputs`.
2. **Entities**: spawn/despawn reliable with a replay log for late joiners (game.gd:240-298); positions at 30 Hz in
   32-entity chunks, skipping still bodies, full refresh every 30th (game.gd:712-757); clients ramp between snapshots and
   jump on > 8 m (game.gd:778-819, prop.gd:217-221). Port: `ISnapshotSystem` (Claude). Modes only call `Game.Spawn` /
   `Game.Despawn` and set `NetFlags`.
3. **HUD** at 5 Hz, unreliable-ordered: `mode.hud()` dict broadcast by game.gd:397-422. Port: return `HudData` from `Hud()`.
4. **Mode messages**, the per-mode `@rpc` functions. Patterns and their port:

| GDScript (where) | C# |
| --- | --- |
| `@rpc("authority", "call_remote", "reliable") func _c_ping(text, pos, loud, room)` (grandmas_nap/game.gd:1984) | `sealed class GnPingMsg : INetMessage { public string Text = ""; public Vec3 Pos; public bool Loud; public string Room = ""; Write/Read }`, registered with an id from `MessageIds.GrandmasNap + n`; handler `Net.OnClient<GnPingMsg>(OnPing)` |
| `@rpc("authority", "call_remote", "unreliable_ordered") func _c_state(d: Dictionary)` sent every 0.1 s (grandmas_nap/game.gd:1979-1981, 854-857, 1495-1505) | a typed `GnStateMsg` with one field per key of `d` (`its`, `st`, `yaw`, ...), sent with `Delivery.UnreliableOrdered`; the client keeps the last one (`_cl` -> `_lastState`) and draws from it in `ClientFrame` |
| `@rpc("authority", "call_remote", "unreliable") func _c_sound(...)` (grandmas_nap/game.gd:1991) | prefer `Game.Sfx(...)`; a mode-specific one uses `Delivery.Unreliable` |
| `_fx_all(method, args)`: call locally unless dedicated, then `rpc_id` every other player (grandmas_nap/game.gd:601-607); game.gd `_bcast` (game.gd:1113-1117) | `Net.ToAll(msg, delivery)` (it also runs the local handler when this process has a player) |
| `_send_to(pid, method, args)` (grandmas_nap/game.gd:593-598) | `Net.ToPeer(pid, msg, delivery)` (pid 1 = local; bots get nothing) |
| `@rpc("any_peer", "call_remote", "reliable") func s_press(tid, bid)` + `multiplayer.get_remote_sender_id()` (world_buttons.gd:591-597) | client `Net.ToServer(new PressMsg{...}, Delivery.Reliable)`; server `Net.OnServer<PressMsg>((pid, m) => ...)`, re-check everything for that pid |
| `rpc_id(pid, "_c_snap", ...)` per zone (game.gd:760-771) | `Net.ToSome(pid => zoneOf(pid) == z, msg, ...)` |
| `if not Net.dedicated: Audio.ui(...)` (game.gd:1093-1095) | `if (Net.HasLocalPlayer) ...` |

Own-player prediction (feel guide tier 2) is `IPrediction` / `Core.Net.IPredictedMover<TState>` (port/PHASE2.md): off by default
(`ModeBase.PredictMovement`), Floor Is Lava first, designed in phase 2. Modes do not implement it.

## Lessons from review

(none yet: add one line per repeated mistake)
