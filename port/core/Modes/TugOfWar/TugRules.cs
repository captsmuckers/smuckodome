using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.TugOfWar
{
    /// <summary>
    /// scripts/modes/tug_of_war.gd, the pure parts (cards 84 and 85): win lines, the drum beat, heaves and crews,
    /// the rope's yanks (impulses), tapes, the round clock and scoring.
    /// Engine side (phase 4, on ModeBase): build_static, the rope (_make_rope: segments + pin joints; a "rope" call),
    /// stumps, drum and mallet (_swing_mallet, MalletAngle gives the pose), win-line markers (at +-WinX), balloons
    /// (_stock_balloons, on_splat's knock and soak credit, _on_rope_t), _leash (legs-to-rope spring forces),
    /// _freeze_round (a "freeze" call), settings() rows, server_start (setting values into RoundTimeSetting /
    /// RoundLeft / WinsNeeded, stumps, drum), on_player_fell / on_prop_fell, on_tape / on_untape credits,
    /// results_text (award lines), the client beat bar and prompt_for, labs.
    /// </summary>
    public static class TugRules
    {
        /// <summary>tug_of_war.gd:12</summary>
        public const int Segs = 25;
        /// <summary>tug_of_war.gd:13</summary>
        public const double SegLen = 0.8;
        /// <summary>tug_of_war.gd:14</summary>
        public const double WinX0 = 5.0;
        /// <summary>tug_of_war.gd:15 the win lines slide in to here by the end of a round...</summary>
        public const double SdWinX = 2.5;
        /// <summary>tug_of_war.gd:16 ...starting this many seconds before its end.</summary>
        public const double SdFrom = 15.0;
        /// <summary>tug_of_war.gd:17 per round.</summary>
        public const double RoundTime = 50.0;
        /// <summary>tug_of_war.gd:18 before every round: players and rope frozen.</summary>
        public const double Countdown = 3.0;
        /// <summary>tug_of_war.gd:19 rope to stump for a tape.</summary>
        public const double TapeReach = 3.0;
        /// <summary>tug_of_war.gd:20 mud from -3 to +3: no footing, heaves count half.</summary>
        public const double MudHalf = 3.0;
        /// <summary>tug_of_war.gd:21 the stumps beside the rope.</summary>
        public static readonly Vector3[] Stumps = { new Vector3(-11.5f, 0.5f, -1.6f), new Vector3(11.5f, 0.5f, -1.6f) };
        /// <summary>tug_of_war.gd:22</summary>
        public static readonly Vector3 Drum = new Vector3(0f, 0f, -6.5f);
        /// <summary>tug_of_war.gd:23 seconds per drum beat (75 BPM).</summary>
        public const double Beat = 0.8;
        /// <summary>tug_of_war.gd:24 a heave this early still counts as on the beat...</summary>
        public const double Early = 0.12;
        /// <summary>tug_of_war.gd:25 ...or this late.</summary>
        public const double Late = 0.2;
        /// <summary>tug_of_war.gd:26 share of an on-beat heave that lands at once.</summary>
        public const double HeaveNow = 0.4;
        /// <summary>tug_of_war.gd:27 off-beat heave: a feeble tug.</summary>
        public const double OffBeat = 0.08;
        /// <summary>tug_of_war.gd:28 the whole team (2+) on the beat: x1.3 on top.</summary>
        public const double FullCrew = 1.3;
        /// <summary>tug_of_war.gd:29 metres a full beat moves an evenly-pulled rope.</summary>
        public const double Yank0 = 1.0;
        /// <summary>tug_of_war.gd:30</summary>
        public const double YankTime = 0.25;
        /// <summary>tug_of_war.gd:31 N per m/s: how hard a player's legs resist being dragged.</summary>
        public const double LegDamp = 840.0;
        /// <summary>tug_of_war.gd:32 N/m: legs-to-rope spring...</summary>
        public const double LeashK = 5000.0;
        /// <summary>tug_of_war.gd:33</summary>
        public const double LeashSlack = 0.5;
        /// <summary>tug_of_war.gd:34 ...capped above what legs can push.</summary>
        public const double Grip = 4000.0;
        /// <summary>tug_of_war.gd:35 rope tension tops out at this many pullers a side.</summary>
        public const double BigCrew = 3.0;
        /// <summary>tug_of_war.gd:36 on-beat heaves (per enemy player) it takes to tear a tape loose.</summary>
        public const int TapeHp = 3;
        /// <summary>tug_of_war.gd:37 balloons kept in each team's pile.</summary>
        public const int Balloons = 3;
        /// <summary>tug_of_war.gd:38 balloon splash radius.</summary>
        public const double Splash = 1.8;
        /// <summary>tug_of_war.gd:39 mallet swing (radians).</summary>
        public const double MalletUp = 1.2;
        /// <summary>tug_of_war.gd:43 flag_idx = SEGS / 2.</summary>
        public const int FlagIdx = Segs / 2;
        /// <summary>tug_of_war.gd:77 title.</summary>
        public const string Title = "TUG OF WAR";

        // ------------------------------------------------------------------ card 84 (A)

        /// <summary>tug_of_war.gd:154-155 _side: RED pulls to -x, BLUE to +x.</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>tug_of_war.gd:159-160 win_x: WIN_X, sliding in to SD_WIN_X over the last SD_FROM s.</summary>
        public static double WinX(double roundLeft) =>
            GdMath.Lerp(WinX0, SdWinX, GdMath.Clamp((SdFrom - roundLeft) / SdFrom, 0.0, 1.0));

        /// <summary>tug_of_war.gd:186-190 mallet_angle: up over 70% of the beat, then down.</summary>
        public static double MalletAngle(double ph)
        {
            if (ph < 0.7)
                return MalletUp * Math.Sin(ph / 0.7 * GdMath.PI * 0.5);
            double f = (ph - 0.7) / 0.3;
            return MalletUp * (1.0 - f * f);
        }

        /// <summary>tug_of_war.gd:236-237 _pile_spot: balloon n of team t's pile.</summary>
        public static Vector3 PileSpot(int t, int n) => new Vector3(
            (float)(Side(t) * (12.6 + (n % 2) * 0.5)),
            0.3f,
            (float)(2.2 + n * 0.55));

        /// <summary>tug_of_war.gd:89-94 spawn_point: pairs along the rope; one randf_range draw for the jitter.</summary>
        public static Vector3 SpawnPoint(int team, int idx, GodotGlobalRandom g)
        {
            double side = Side(team);
            int i = idx / 2;
            double x = side * (5.0 + (i / 2 % 4) * 1.1);
            double z = (i % 2 == 0 ? 0.9 : -0.9) + g.RandfRange(-0.1, 0.1);
            return new Vector3((float)x, 1.3f, (float)z);
        }

        /// <summary>mode.gd:651-656 team_players: the players of team t, in players() order.</summary>
        public static List<TgBody> TeamPlayers(IReadOnlyList<TgBody> players, int t)
        {
            var outList = new List<TgBody>();
            foreach (var p in players)
                if (p.Team == t)
                    outList.Add(p);
            return outList;
        }

        /// <summary>tug_of_war.gd:279-281 _slot_of: twice your place among your team.</summary>
        public static int SlotOf(IReadOnlyList<TgBody> players, TgBody p) =>
            Math.Max(0, TeamPlayers(players, p.Team).IndexOf(p)) * 2;

        /// <summary>tug_of_war.gd:452-457 _anchor_near: team t's stump if it exists (<paramref name="stumps"/> =
        /// how many) and is within TAPE_REACH (flat) of at; -1 = none.</summary>
        public static int AnchorNear(int t, Vector3 at, int stumps)
        {
            if (t >= 0 && t < stumps && t < Stumps.Length)
            {
                Vector3 s = Stumps[t];
                if (new Vector2(at.X - s.X, at.Z - s.Z).LengthGd() < TapeReach)
                    return t;
            }
            return -1;
        }

        /// <summary>tug_of_war.gd:318-320 _yank: queue a lurch toward team t (power &gt; 0 only).</summary>
        public static void Yank(TgState s, int t, double power)
        {
            if (power > 0.0)
                s.Yanks.Add((Side(t) * power, YankTime));
        }

        /// <summary>tug_of_war.gd:323-351 _apply_yanks: this tick's share of every queued yank, as one x impulse
        /// per segment then per holder ("imp" calls: dv * mass, float).</summary>
        public static void ApplyYanks(TgState s, double dt, TgRope rope, IReadOnlyList<TgBody> players)
        {
            if (s.Yanks.Count == 0)
                return;
            var bodies = new List<(int Kind, int Id, double Mass)>();
            double m = 0.0;
            int holders = 0;
            for (int i = 0; i < rope.Pos.Count; i++)
            {
                bodies.Add((0, i, rope.Mass[i]));
                m += rope.Mass[i];
            }
            foreach (var p in players)
            {
                if (p.HeldSeg >= 0)
                {
                    bodies.Add((1, p.Pid, p.Mass));
                    m += p.Mass;
                    holders++;
                }
            }
            double pw = 0.0;
            for (int i = 0; i < s.Yanks.Count; i++)
            {
                var y = s.Yanks[i];
                double step = Math.Min(dt, y.Left);
                pw += y.Power * step / YankTime;
                y.Left -= step;
                s.Yanks[i] = y;
            }
            s.Yanks.RemoveAll(y => y.Left <= 0.0);
            if (m <= 0.0)
                return;
            // Every player's legs damp the rope by LEG_DAMP; this total impulse moves it about YANK * power metres.
            double dv = pw * Yank0 * LegDamp * Math.Max(2, holders) / m;
            foreach (var b in bodies)
                s.Log.Add(new TgCall("imp", b.Id, b.Kind, X: (float)(dv * b.Mass)));
        }

        /// <summary>tug_of_war.gd:354-383 _resolve_crews: when a beat's window has closed, the crew bonus (share
        /// squared, x FULL_CREW for the whole team) lands, tears at the other team's tape, credits full crews.</summary>
        public static void ResolveCrews(TgState s, IReadOnlyList<TgBody> players)
        {
            for (int t = 0; t < 2; t++)
            {
                var c = s.Crew[t];
                foreach (long k in c.Keys())
                {
                    if (s.Clock < k * Beat + Late + 0.02)
                        continue;
                    var on = c[k];
                    c.Remove(k);
                    int size = Math.Max(1, TeamPlayers(players, t).Count);
                    int n = on.Count;
                    double share = 0.0;
                    foreach (var kv in on)
                        share += kv.Value;
                    share /= size;
                    bool full = size >= 2 && n >= size;
                    double power = share * share * (full ? FullCrew : 1.0) - HeaveNow * share;
                    s.CrewLast[t] = GdFormat.F("%d/%d on the beat%s", n, size, full ? "  FULL CREW!" : "");
                    Yank(s, t, power);
                    TearTape(s, 1 - t, n, on.Keys()[0]);
                    if (full)
                    {
                        foreach (var kv in on)
                            s.Crews[kv.Key] = s.Crews.Get(kv.Key, 0) + 1;
                        // (the "boom" fx at the flag is dropped)
                        if (s.Clock - s.CrewAnn[t] > 3.0)
                        {
                            s.CrewAnn[t] = s.Clock;
                            s.Log.Add(new TgCall("say", Text: "FULL CREW!"));
                        }
                    }
                }
            }
        }

        /// <summary>tug_of_war.gd:410-421 _tear_tape: n on-beat heaves tear at team t's tape; at 0 it rips.</summary>
        public static void TearTape(TgState s, int t, int n, int by)
        {
            var tp = s.Tape[t];
            if (tp == null || n <= 0)
                return;
            tp.Hp -= n;
            if (tp.Hp <= 0)
            {
                s.Tape[t] = null;
                s.Log.Add(new TgCall("untape", tp.Seg, C: 0));
                s.Rips[by] = s.Rips.Get(by, 0) + 1;
                s.Log.Add(new TgCall("say", Text: "*RRRIP*"));
            }
        }

        /// <summary>tug_of_war.gd:424-449 _use: holding a taped bit rips it off; next to their stump rips theirs;
        /// near your stump tapes the held segment there (hp TAPE_HP per enemy player). <paramref name="stumps"/> = how
        /// many stumps exist.</summary>
        public static void Use(TgState s, TgBody p, int seg, Vector3 segPos, IReadOnlyList<TgBody> players, int stumps)
        {
            int t = p.Team;
            // Holding a taped bit of rope: rip it off (yours or theirs).
            for (int tt = 0; tt < 2; tt++)
            {
                var tp = s.Tape[tt];
                if (tp != null && tp.Seg == seg)
                {
                    s.Tape[tt] = null;
                    s.Log.Add(new TgCall("untape", seg, C: p.Pid));
                    return;
                }
            }
            // Next to their anchor? Rip whatever they taped there.
            var theirs = s.Tape[1 - t];
            if (theirs != null && p.Pos.DistanceTo(Stumps[theirs.Anchor]) < TapeReach)
            {
                s.Tape[1 - t] = null;
                s.Log.Add(new TgCall("untape", theirs.Seg, C: p.Pid));
                return;
            }
            int anchor = AnchorNear(t, segPos, stumps);
            if (anchor < 0)
                return;
            if (s.Tape[t] != null)
                s.Log.Add(new TgCall("untape", s.Tape[t].Seg, C: 0));
            s.Log.Add(new TgCall("tape", seg, anchor, p.Pid));
            int size = Math.Max(1, TeamPlayers(players, 1 - t).Count);
            s.Tape[t] = new TgTape { Seg = seg, Anchor = anchor, Hp = TapeHp * size };
        }

        // ------------------------------------------------------------------ card 85 (B)

        /// <summary>tug_of_war.gd:266-276 _start_round: a new rope ("rope" call; tapes gone: _make_rope:212), everyone
        /// back to their slot (SpawnPoint draws, players() order), the beat bookkeeping and clock reset, the countdown,
        /// a "freeze" true call, "ROUND n".</summary>
        public static void StartRound(TgState s, IReadOnlyList<TgBody> players, GodotGlobalRandom g)
        {
            s.Log.Add(new TgCall("rope"));   // _make_rope: a new rope, and its one state line (:212): the tapes are gone
            s.Tape[0] = null;
            s.Tape[1] = null;
            foreach (var p in players)
            {
                Vector3 where = SpawnPoint(p.Team, SlotOf(players, p), g);
                s.Log.Add(new TgCall("respawn", A: p.Pid, V: where));
            }
            s.Heaved.Clear();
            s.Crew[0] = new GdDict<long, GdDict<int, double>>();
            s.Crew[1] = new GdDict<long, GdDict<int, double>>();
            s.RoundLeft = s.RoundTimeSetting;
            s.RoundBeats[0] = 0;
            s.RoundBeats[1] = 0;
            s.Countdown = Countdown;
            s.Log.Add(new TgCall("freeze", Big: true));
            s.Log.Add(new TgCall("say", Text: GdFormat.F("ROUND %d", s.RoundN), Big: true));
        }

        /// <summary>tug_of_war.gd:293-315 _heave: one heave per beat; on the beat (EARLY..LATE) it counts for the crew
        /// and lands HEAVE_NOW at once, off the beat a feeble tug. Half in the mud. Per head of the team.</summary>
        public static void Heave(TgState s, TgBody p, IReadOnlyList<TgBody> players)
        {
            int t = p.Team;
            long k = GdMath.RoundI(s.Clock / Beat);
            double off = s.Clock - k * Beat;
            if (s.Heaved.Get(p.Pid, -99) == k)
                return;   // one heave per beat: mashing doesn't help
            s.Heaved[p.Pid] = k;
            int size = Math.Max(1, TeamPlayers(players, t).Count);
            double w = Math.Abs(p.Pos.X) < MudHalf ? 0.5 : 1.0;   // no footing in the mud
            if (off >= -Early && off <= Late)
            {
                s.Beats[p.Pid] = s.Beats.Get(p.Pid, 0) + 1;
                s.RoundBeats[t] += 1;
                var c = s.Crew[t];
                if (!c.Has(k))
                    c[k] = new GdDict<int, double>();
                c[k][p.Pid] = w;
                Yank(s, t, HeaveNow * w / size);
                // (the "poof" fx at the segment is dropped)
            }
            else
            {
                Yank(s, t, OffBeat * w / size);
                // (the "tape" fx at the segment is dropped)
            }
        }

        /// <summary>tug_of_war.gd:462-527 server_tick without the mallet, labs, win-line markers, _leash and balloon
        /// stocking: the pause and next round, the countdown, the clock, heaves ({slap} presses) and Use ({use}) by
        /// whoever holds the rope, crews, yanks, then scoring by the flag segment (past a win line, or at 0 the flag's
        /// side / more on-beat heaves / a randi() coin).</summary>
        public static void ServerTick(TgState s, double dt, IReadOnlyList<TgBody> players, Func<int, int> buttonsOf, TgRope rope, int stumps, GodotGlobalRandom g)
        {
            // (super.server_tick, the mallet and the labs are engine side / not ported)
            s.Clock += dt;
            if (s.Winner >= 0)
                return;
            if (s.Pause > 0.0)
            {
                s.Pause -= dt;
                if (s.Pause <= 0.0)
                    StartRound(s, players, g);
                return;
            }
            if (s.Countdown > 0.0)
            {
                s.Countdown -= dt;
                s.Log.Add(new TgCall("freeze", Big: s.Countdown > 0.0));
                if (s.Countdown <= 0.0)
                    s.Log.Add(new TgCall("say", Text: "PULL!", Big: true));
                return;
            }
            s.RoundLeft = Math.Max(0.0, s.RoundLeft - dt);
            // (the win-line markers sliding in and _leash are engine side)
            foreach (var p in players)
            {
                int b = buttonsOf(p.Pid);
                int pressed = b & ~s.PrevB.Get(p.Pid, 0);
                s.PrevB[p.Pid] = b;
                int seg = p.HeldSeg;
                if (seg < 0 || p.Team < 0)
                    continue;
                if ((pressed & 4) != 0)
                    Heave(s, p, players);
                if ((pressed & 8) != 0)
                    Use(s, p, seg, rope.Pos[seg], players, stumps);
            }
            ResolveCrews(s, players);
            ApplyYanks(s, dt, rope, players);
            // (the balloon stocking is engine side)
            if (FlagIdx < rope.Pos.Count)
            {
                float fx = rope.Pos[FlagIdx].X;
                int t = -1;
                double wx = WinX(s.RoundLeft);
                if (fx < -wx)
                    t = 0;
                else if (fx > wx)
                    t = 1;
                else if (s.RoundLeft <= 0.0)
                {
                    // the clock: the side the flag is on; dead centre: more on-beat heaves this round, then a coin
                    if (Math.Abs(fx) > 0.02)
                        t = fx < 0.0 ? 0 : 1;
                    else if (s.RoundBeats[0] != s.RoundBeats[1])
                        t = s.RoundBeats[0] > s.RoundBeats[1] ? 0 : 1;
                    else
                        t = (int)(g.Randi() % 2);
                }
                if (t >= 0)
                {
                    s.Points[t] += 1;
                    s.Log.Add(new TgCall("say", Text: GdFormat.F("%s TAKES ROUND %d", TeamRules.TeamNames[t], s.RoundN), Big: true));
                    // (the "boom" fx at the flag is dropped)
                    s.RoundN += 1;
                    if (s.Points[t] >= s.WinsNeeded)
                        s.Winner = t;
                    else
                        s.Pause = 2.0;
                }
            }
        }

        /// <summary>tug_of_war.gd:590-594 hud: the countdown number in the centre, the round clock, the score chips.
        /// Returns (center, timer, chips); title TITLE, no lines.</summary>
        public static (string Center, double Timer, string Chips) Hud(TgState s)
        {
            string center = s.Countdown > 0.0 && s.Winner < 0 && s.Pause <= 0.0
                ? GdFormat.F("%d", GdMath.CeilI(s.Countdown))
                : "";
            double timer = s.Winner < 0 ? s.RoundLeft : -1.0;
            string chips = GdFormat.F("RED %d - %d BLUE", s.Points[0], s.Points[1]);
            return (center, timer, chips);
        }
    }
}
