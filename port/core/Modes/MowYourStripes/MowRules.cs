using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.MowYourStripes
{
    /// <summary>
    /// games/mow_your_stripes/game.gd, the pure parts (cards 96 and 97): the lawn grid, spawns and parking spots,
    /// the gnome layout (Seeded, mirrored), mowing, the team counts and credit, rams, gnome hits, the sprinkler and
    /// the dog, the HUD bars and the timeout.
    /// Engine side (phase 4, on RoundModeBase): build_static / _build_lawn / _set_cell (the lawn multimesh), mowers
    /// as vehicles (_seat, _drop_mower, _mower_deco, _cleanup's re-seat and reset), setup_round's entities (gnome
    /// props at GnomeSpots, the dog, the sprinkler prop's state), _balance / filler bots, the dog's pose
    /// (Basis.looking_at; DogPos is its position), fx, _send_lawn / _c_lawn, drive_prompt_for, extra_results, bots,
    /// labs, level_key.
    /// </summary>
    public static class MowRules
    {
        /// <summary>game.gd:50</summary>
        public const double RoundT = 60.0;
        /// <summary>game.gd:51 lawn cells along x.</summary>
        public const int NX = 32;
        /// <summary>game.gd:52 lawn cells along z.</summary>
        public const int NZ = 20;
        /// <summary>game.gd:53 m per cell.</summary>
        public const double Cell = 1.0;
        /// <summary>game.gd:54</summary>
        public const double HX = NX * Cell * 0.5;
        /// <summary>game.gd:55</summary>
        public const double HZ = NZ * Cell * 0.5;
        /// <summary>game.gd:56</summary>
        public const int N = NX * NZ;
        /// <summary>game.gd:57 cells whose centre is this close to the deck get mown.</summary>
        public const double CutR = 0.85;
        /// <summary>game.gd:58 deck centre, m ahead of the mower's centre.</summary>
        public const double DeckFwd = 0.15;
        /// <summary>game.gd:59</summary>
        public const double MowerSpeed = 5.5;
        /// <summary>game.gd:60 mowers closer than this (flat, centres) are touching.</summary>
        public const double RamR = 2.0;
        /// <summary>game.gd:61 closing speed that counts as a ram.</summary>
        public const double RamV = 3.2;
        /// <summary>game.gd:62 both ramming within this of each other: both stall.</summary>
        public const double HeadonDv = 0.9;
        /// <summary>game.gd:63 s a rammed mower is stalled.</summary>
        public const double StallT = 2.2;
        /// <summary>game.gd:64 s after a stall ends when it can't be stalled again.</summary>
        public const double StallImmune = 1.4;
        /// <summary>game.gd:65 m/s shove on the victim.</summary>
        public const double RamKnock = 3.5;
        /// <summary>game.gd:66</summary>
        public const double GnomeHitR = 1.45;
        /// <summary>game.gd:67 m/s toward the gnome to count as hitting it.</summary>
        public const double GnomeV = 1.4;
        /// <summary>game.gd:68</summary>
        public const double GnomeStall = 2.0;
        /// <summary>game.gd:69</summary>
        public const double SprinkFirst = 12.0;
        /// <summary>game.gd:70 SPRINK_EVERY = Vector2(13, 17).</summary>
        public static readonly Vector2 SprinkEvery = new Vector2(13.0f, 17.0f);
        /// <summary>game.gd:71</summary>
        public const double SprinkWarn = 2.0;
        /// <summary>game.gd:72</summary>
        public const double SprinkT0 = 4.0;
        /// <summary>game.gd:73</summary>
        public const double SprinkR = 3.2;
        /// <summary>game.gd:74</summary>
        public const double DogFirst = 22.0;
        /// <summary>game.gd:75 DOG_EVERY = Vector2(17, 23).</summary>
        public static readonly Vector2 DogEvery = new Vector2(17.0f, 23.0f);
        /// <summary>game.gd:76</summary>
        public const double DogWarn = 1.5;
        /// <summary>game.gd:77</summary>
        public const double DogV = 7.5;
        /// <summary>game.gd:78</summary>
        public const double DogHitR = 1.3;
        /// <summary>game.gd:79</summary>
        public const double DogStall = 1.8;
        /// <summary>game.gd:80</summary>
        public const double SyncDt = 0.15;
        /// <summary>game.gd:81 a cell credits whoever takes it at most once per this many s.</summary>
        public const double CreditCd = 5.0;
        /// <summary>game.gd:82</summary>
        public const int MaxPlayers = 16;
        /// <summary>game.gd:83</summary>
        public static readonly string[] BotNames = { "Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal" };
        /// <summary>game.gd:89 m between gnomes.</summary>
        public const double GnomeGap = 5.0;
        /// <summary>game.gd:375 m between parked mowers.</summary>
        public const double SpotGap = 2.0;
        /// <summary>game.gd:148 _init round_time.</summary>
        public const double RoundTime = RoundT;

        // ------------------------------------------------------------------ card 96 (A)

        /// <summary>game.gd:156-157 side: RED (0) on -x.</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>game.gd:167-168 cell_center</summary>
        public static Vector3 CellCenter(int i) => new Vector3((float)(-HX + (i % NX + 0.5) * Cell), 0.0f, (float)(-HZ + (i / NX + 0.5) * Cell));

        /// <summary>game.gd:171-176 cell_at: the cell under pos, -1 off the lawn.</summary>
        public static int CellAt(Vector3 pos)
        {
            int ix = (int)Math.Floor((pos.X + HX) / Cell);
            int iz = (int)Math.Floor((pos.Z + HZ) / Cell);
            if (ix < 0 || iz < 0 || ix >= NX || iz >= NZ)
                return -1;
            return iz * NX + ix;
        }

        /// <summary>game.gd:241-242 _hash: a cell's grass shade.</summary>
        public static double Hash(int i) => GdMath.FPosMod(Math.Sin((double)i * 12.9898 + 78.233) * 43758.5453, 1.0);

        /// <summary>game.gd:362-363 bench_spot</summary>
        public static Vector3 BenchSpot() => new Vector3(0.0f, 1.0f, (float)(HZ + 3.0));

        /// <summary>game.gd:407-408 home_dir: toward the middle of the lawn.</summary>
        public static Vector3 HomeDir(Vector3 from) => Vector3.Zero - from;

        /// <summary>game.gd:421-422 _spawn_yaw: facing the middle.</summary>
        public static double SpawnYaw(int t) => t == 0 ? -Math.PI * 0.5 : Math.PI * 0.5;

        /// <summary>game.gd:495-496 _dog_park</summary>
        public static Vector3 DogPark() => new Vector3((float)(HX - 3.0), 0.45f, (float)(-HZ - 3.2));

        /// <summary>game.gd:411-418 round_spawn: a line on your team's edge, by your place among the sorted team ids.</summary>
        public static Vector3 RoundSpawn(MwRoster r, int pid)
        {
            int t = r.TeamOf(pid);
            var mates = r.TeamIds(t);
            GdSort.Custom(mates, (a, b) => a < b);
            int k = Math.Max(mates.IndexOf(pid), 0);
            int n = Math.Max(mates.Count, 1);
            double z = (k - (n - 1) * 0.5) * Math.Min(2.8, (HZ * 2.0 - 3.0) / n);
            return new Vector3((float)(Side(t) * (HX - 1.6)), 0.7f, (float)z);
        }

        /// <summary>game.gd:395-404 _spot_free: no other mower within SPOT_GAP and nobody on foot within 1.2 (flat).</summary>
        public static bool SpotFree(MwState s, MwRoster r, Vector3 at, int pid)
        {
            foreach (var kv in s.Mowers)
                if (kv.Key != pid && new Vector2(kv.Value.Pos.X - at.X, kv.Value.Pos.Z - at.Z).LengthGd() < SpotGap)
                    return false;
            foreach (var p in r.Bodies.Values())
                if (p.Pid != pid && !p.InVehicle && !p.Benched && new Vector2(p.Pos.X - at.X, p.Pos.Z - at.Z).LengthGd() < 1.2)
                    return false;
            return true;
        }

        /// <summary>game.gd:378-392 _free_spot: your slot if clear, else the nearest clear slot on your start lines.</summary>
        public static Vector3 FreeSpot(MwState s, MwRoster r, int pid)
        {
            Vector3 want = RoundSpawn(r, pid);
            if (SpotFree(s, r, want, pid))
                return want;
            int t = r.TeamOf(pid);
            Vector3 best = want;
            double bd = double.PositiveInfinity;
            for (int row = 0; row < 3; row++)
            {
                for (int k = 0; k < 13; k++)
                {
                    var c = new Vector3((float)(Side(t) * (HX - 1.6 - row * 2.4)), 0.7f, (float)(-HZ + 1.5 + k * (HZ * 2.0 - 3.0) / 12.0));
                    double d = c.DistanceTo(want);
                    if (d < bd && SpotFree(s, r, c, pid))
                    {
                        bd = d;
                        best = c;
                    }
                }
            }
            return best;
        }

        /// <summary>game.gd:515-538 _gnome_spots: [position, yaw] pairs, mirrored across x = 0 (an odd one on the
        /// axis), GNOME_GAP apart; up to 6 Seeded attempts, keeping the fullest.</summary>
        public static List<(Vector3 Pos, double Yaw)> GnomeSpots(long seed, int rnd, int want)
        {
            var best = new List<(Vector3 Pos, double Yaw)>();
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var r = new Seeded(seed, new object[] { "gnomes", rnd, want, attempt });
                var o = new List<(Vector3 Pos, double Yaw)>();
                for (int k = 0; k < 60; k++)
                {
                    if (o.Count >= want / 2 * 2)
                        break;
                    double x = r.OnGrid(-HX + 5.0, -GnomeGap * 0.5, 0.1);
                    double z = r.OnGrid(-HZ + 2.0, HZ - 2.0, 0.1);
                    var c = new Vector3((float)x, 0f, (float)z);
                    double yaw = r.F((float)-Math.PI, (float)Math.PI);
                    Vector3 mc = Seeded.MirrorX(c);
                    bool ok = true;
                    foreach (var gg in o)
                        if (!(gg.Pos.DistanceTo(c) >= GnomeGap && gg.Pos.DistanceTo(mc) >= GnomeGap))
                            ok = false;
                    if (ok)
                    {
                        o.Add((c, yaw));
                        o.Add((mc, Seeded.YawMirrorX(yaw)));
                    }
                }
                if (want % 2 == 1)
                {
                    for (int k = 0; k < 30; k++)
                    {
                        var c = new Vector3(0f, 0f, (float)r.OnGrid(-HZ + 2.0, HZ - 2.0, 0.1));
                        bool ok = true;
                        foreach (var gg in o)
                            if (!(gg.Pos.DistanceTo(c) >= GnomeGap))
                                ok = false;
                        if (ok)
                        {
                            o.Add((c, r.Chance(0.5) ? 0.0 : Math.PI));
                            break;
                        }
                    }
                }
                if (o.Count > best.Count)
                    best = o;
                if (best.Count >= want)
                    break;
            }
            return best;
        }

        /// <summary>game.gd:736-737 share: team t's part of the lawn.</summary>
        public static double Share(MwState s, int t) => (double)s.Counts[t] / N;

        /// <summary>game.gd:727-733 recount</summary>
        public static int[] Recount(MwState s)
        {
            var c = new[] { 0, 0 };
            for (int i = 0; i < N; i++)
            {
                int o = s.Grid[i] & 3;
                if (o > 0)
                    c[o - 1] += 1;
            }
            return c;
        }

        /// <summary>game.gd:740-743 timeout_winners: the team with more lawn, level = nobody.</summary>
        public static List<int> TimeoutWinners(MwState s, MwRoster r)
        {
            if (s.Counts[0] == s.Counts[1])
                return new List<int>();
            return r.TeamIds(s.Counts[0] > s.Counts[1] ? 0 : 1);
        }

        /// <summary>game.gd:1034-1040 hud's two bars: ("RED 40%", share) then BLUE.</summary>
        public static List<(string Text, double V)> HudBars(MwState s)
        {
            return new List<(string Text, double V)>
            {
                (GdFormat.F("RED %d%%", GdMath.RoundI(Share(s, 0) * 100.0)), Share(s, 0)),
                (GdFormat.F("BLUE %d%%", GdMath.RoundI(Share(s, 1) * 100.0)), Share(s, 1)),
            };
        }

        /// <summary>game.gd:160-164 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(MwRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            if (r.Bodies.TryGetValue(pid, out var p))
                return p.PName;
            return "someone";
        }

        // ------------------------------------------------------------------ card 97 (B)

        /// <summary>game.gd:642-662 _mowers_tick: stall and immunity timers, locks (not playing or stalled), the gnome
        /// cooldowns.</summary>
        public static void MowersTick(MwState s, string phase, double dt)
        {
            foreach (var kv in s.Mowers)
            {
                int pid = kv.Key;
                var v = kv.Value;
                double st = s.Stall.Get(pid, 0.0);
                if (st > 0.0)
                {
                    st -= dt;
                    s.Stall[pid] = st;
                    if (st <= 0.0)
                    {
                        s.Stall.Remove(pid);
                        s.Immune[pid] = StallImmune;
                    }
                    v.ActionCd = Math.Max(v.ActionCd, 0.2);
                }
                if (s.Immune.Has(pid))
                {
                    s.Immune[pid] = s.Immune[pid] - dt;
                    if (s.Immune[pid] <= 0.0)
                        s.Immune.Remove(pid);
                }
                v.Locked = phase != "play" || s.Stall.Has(pid);
                s.GnomeCd[pid] = Math.Max(s.GnomeCd.Get(pid, 0.0) - dt, 0.0);
            }
        }

        /// <summary>game.gd:665-675 round_tick: driven mowers mow, then rams, gnomes, the sprinkler, the dog.</summary>
        public static void RoundTick(MwState s, MwRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.Clock += dt;
            foreach (var kv in s.Mowers)
                if (!s.Stall.Has(kv.Key) && kv.Value.Driver)
                    Mow(s, r, kv.Key, kv.Value);
            Rams(s, r);
            GnomesTick(s, r);
            SprinkTick(s, dt, g, spawnEid);
            DogTick(s, r, dt, g);
        }

        /// <summary>game.gd:678-699 _mow: paint the cells within CUT_R of the deck in the team's colour (the cross-stripe
        /// shade when driving along x).</summary>
        public static void Mow(MwState s, MwRoster r, int pid, MwMower v)
        {
            int t = r.TeamOf(pid);
            Vector3 fwd = -v.BZ;
            fwd.Y = 0f;
            if (fwd.LengthGd() < 0.1)
                return;
            fwd = fwd.Normalized();
            Vector3 deck = v.Pos + fwd * (float)DeckFwd;
            int shade = Math.Abs(fwd.X) > Math.Abs(fwd.Z) ? 4 : 0;
            int val = (t + 1) | shade;
            int ix0 = (int)Math.Floor((deck.X - CutR + HX) / Cell);
            int ix1 = (int)Math.Floor((deck.X + CutR + HX) / Cell);
            int iz0 = (int)Math.Floor((deck.Z - CutR + HZ) / Cell);
            int iz1 = (int)Math.Floor((deck.Z + CutR + HZ) / Cell);
            for (int iz = Math.Max(iz0, 0); iz < Math.Min(iz1, NZ - 1) + 1; iz++)
            {
                for (int ix = Math.Max(ix0, 0); ix < Math.Min(ix1, NX - 1) + 1; ix++)
                {
                    int i = iz * NX + ix;
                    Vector3 c = CellCenter(i);
                    if (new Vector2(c.X - deck.X, c.Z - deck.Z).LengthGd() > CutR)
                        continue;
                    PaintCell(s, i, val, pid);
                }
            }
        }

        /// <summary>game.gd:702-724 paint_cell: set a cell, keep the counts; credit pid for a cell taken from the other
        /// team, or for grass at most once per CREDIT_CD per cell.</summary>
        public static void PaintCell(MwState s, int i, int val, int pid = 0)
        {
            int old = s.Grid[i];
            if (old == val)
                return;
            int o = old & 3;
            int nw = val & 3;
            if (o != nw)
            {
                if (o > 0)
                    s.Counts[o - 1] -= 1;
                if (nw > 0)
                {
                    s.Counts[nw - 1] += 1;
                    if (pid != 0)
                    {
                        if (s.CreditT == null)
                        {
                            s.CreditT = new float[N];
                            for (int k = 0; k < N; k++)
                                s.CreditT[k] = -99.0f;
                        }
                        if (o > 0 || s.Clock - s.CreditT[i] >= CreditCd)
                        {
                            s.CreditT[i] = (float)s.Clock;
                            s.CellsBy[pid] = s.CellsBy.Get(pid, 0) + 1;
                        }
                    }
                }
            }
            s.Grid[i] = (byte)val;
            s.Dirty = true;
        }

        /// <summary>game.gd:759-791 _rams: two mowers of different teams touching and closing at RAM_V: the faster one
        /// rams (StallBy), both fast = head-on, both stall.</summary>
        public static void Rams(MwState s, MwRoster r)
        {
            var ids = s.Mowers.Keys();
            for (int a = 0; a < ids.Count; a++)
            {
                for (int b = a + 1; b < ids.Count; b++)
                {
                    int pa = ids[a];
                    int pb = ids[b];
                    if (r.TeamOf(pa) == r.TeamOf(pb))
                        continue;
                    var va = s.Mowers[pa];
                    var vb = s.Mowers[pb];
                    Vector3 d = vb.Pos - va.Pos;
                    d.Y = 0f;
                    if (d.LengthGd() > RamR || d.LengthGd() < 0.01)
                        continue;
                    Vector3 n = d.Normalized();
                    double sa = va.Vel.Dot(n);
                    double sb = -vb.Vel.Dot(n);
                    double closing = sa + sb;
                    bool aHits = closing > RamV && sa > sb + HeadonDv && sa > 0.5;
                    bool bHits = closing > RamV && sb > sa + HeadonDv && sb > 0.5;
                    if (aHits)
                        StallBy(s, r, pb, pa, n);
                    else if (bHits)
                        StallBy(s, r, pa, pb, -n);
                    else if (sa > RamV && sb > RamV)
                    {
                        StallBy(s, r, pb, pa, n);
                        StallBy(s, r, pa, pb, -n);
                    }
                }
            }
        }

        /// <summary>game.gd:794-806 _stall_by: the victim stalls, is shoved along dir and spun; the rammer is credited.</summary>
        public static bool StallBy(MwState s, MwRoster r, int victim, int by, Vector3 dir)
        {
            if (!StallMower(s, victim, StallT))
                return false;
            var v = s.Mowers[victim];
            v.Vel = new Vector3(dir.X, 0f, dir.Z) * (float)RamKnock + GdVec.Up * 1.5f;
            v.AngVel = new Vector3(0f, victim % 2 == 0 ? 6.0f : -6.0f, 0f);
            if (by != 0)
            {
                s.Rams[by] = s.Rams.Get(by, 0) + 1;
                s.Log.Add(new MwCall("say", Text: GdFormat.F("%s RAMMED %s!", PNameOf(r, by), PNameOf(r, victim))));
            }
            return true;
        }

        /// <summary>game.gd:809-816 stall_mower: not already stalled or immune: stall for secs, locked.</summary>
        public static bool StallMower(MwState s, int pid, double secs)
        {
            if (!s.Mowers.TryGetValue(pid, out var v) || s.Stall.Has(pid) || s.Immune.Has(pid))
                return false;
            s.Stall[pid] = secs;
            s.StalledN[pid] = s.StalledN.Get(pid, 0) + 1;
            v.Locked = true;
            return true;
        }

        /// <summary>game.gd:823-846 _gnomes_tick: driving into a gnome (within GNOME_HIT_R, toward it at GNOME_V)
        /// stalls you and bounces you off it (3 s cooldown).</summary>
        public static void GnomesTick(MwState s, MwRoster r)
        {
            foreach (var kv in s.Mowers)
            {
                int pid = kv.Key;
                var v = kv.Value;
                if (s.GnomeCd.Get(pid, 0.0) > 0.0)
                    continue;
                foreach (var gp in s.Gnomes)
                {
                    Vector3 d = gp - v.Pos;
                    d.Y = 0f;
                    if (d.LengthGd() > GnomeHitR)
                        continue;
                    if (v.Vel.Dot(d.Normalized()) < GnomeV)
                        continue;
                    s.GnomeCd[pid] = 3.0;
                    if (StallMower(s, pid, GnomeStall))
                    {
                        s.GnomeHits[pid] = s.GnomeHits.Get(pid, 0) + 1;
                        v.Vel = -d.Normalized() * 2.5f + GdVec.Up * 1.0f;
                        s.Log.Add(new MwCall("say", Text: GdFormat.F("%s hit a garden gnome!", PNameOf(r, pid))));
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:849-879 _sprink_tick: off -&gt; (a spot) warn -&gt; on (the wet circle grows to SPRINK_R in
        /// 1 s and turns cells back to grass) -&gt; off, the next one in randf_range(SPRINK_EVERY).</summary>
        public static void SprinkTick(MwState s, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.SprinkT -= dt;
            switch (s.SprinkState)
            {
                case "off":
                    if (s.SprinkT <= 0.0)
                        StartSprinkler(s, SprinkSpot(s, g), false, spawnEid);
                    break;
                case "warn":
                    if (s.SprinkT <= 0.0)
                    {
                        s.SprinkState = "on";
                        s.SprinkOnT = 0.0;
                        s.SprinkT = SprinkT0;
                    }
                    break;
                case "on":
                {
                    s.SprinkOnT += dt;
                    double rr = SprinkR * GdMath.Clamp(s.SprinkOnT / 1.0, 0.25, 1.0);
                    for (int i = 0; i < N; i++)
                    {
                        if (s.Grid[i] == 0)
                            continue;
                        Vector3 c = CellCenter(i);
                        if (new Vector2(c.X - s.SprinkPos.X, c.Z - s.SprinkPos.Z).LengthGd() <= rr)
                        {
                            PaintCell(s, i, 0);
                            s.Regrown += 1;
                        }
                    }
                    if (s.SprinkT <= 0.0)
                    {
                        SprinkStop(s);
                        s.SprinkT = g.RandfRange(SprinkEvery.X, SprinkEvery.Y);
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:882-894 _sprink_spot: a random cell of the leading team's (when it leads by more than N /
        /// 40), else anywhere; kept off the edges.</summary>
        public static Vector3 SprinkSpot(MwState s, GodotGlobalRandom g)
        {
            int lead = s.Counts[0] > s.Counts[1] ? 0 : 1;
            var pick = new List<int>();
            if (Math.Abs(s.Counts[0] - s.Counts[1]) > N / 40)
                for (int i = 0; i < N; i++)
                    if ((s.Grid[i] & 3) == lead + 1)
                        pick.Add(i);
            Vector3 c;
            if (pick.Count == 0)
            {
                float x = (float)g.RandfRange(-HX, HX);
                float z = (float)g.RandfRange(-HZ, HZ);
                c = new Vector3(x, 0f, z);
            }
            else
                c = CellCenter(pick[(int)(g.Randi() % (uint)pick.Count)]);
            return new Vector3((float)GdMath.Clamp(c.X, -HX + 3.0, HX - 3.0), 0f, (float)GdMath.Clamp(c.Z, -HZ + 2.5, HZ - 2.5));
        }

        /// <summary>game.gd:897-917 start_sprinkler: a sprinkler prop at `at` ("spawn"); now = spraying at once, else
        /// a warning first ("SPRINKLER!").</summary>
        public static void StartSprinkler(MwState s, Vector3 at, bool now, Func<int> spawnEid)
        {
            SprinkStop(s);
            s.SprinkPos = at;
            s.Sprinkles += 1;
            s.Sprinkler = spawnEid();
            s.Log.Add(new MwCall("spawn", s.Sprinkler, at + new Vector3(0f, 0.15f, 0f)));
            if (now)
            {
                s.SprinkState = "on";
                s.SprinkOnT = 0.0;
                s.SprinkT = SprinkT0;
            }
            else
            {
                s.SprinkState = "warn";
                s.SprinkT = SprinkWarn;
                s.Log.Add(new MwCall("say", Text: "SPRINKLER! The grass is growing back!", Big: true));
            }
        }

        /// <summary>game.gd:920-924 _sprink_stop</summary>
        public static void SprinkStop(MwState s)
        {
            s.SprinkState = "off";
            if (s.Sprinkler != 0)
                s.Log.Add(new MwCall("despawn", s.Sprinkler));
            s.Sprinkler = 0;
        }

        /// <summary>game.gd:929-978 _dog_tick: off -&gt; (a random run across the lawn: x0, x1, side) warn -&gt; run
        /// (weaving at DOG_V; any mower it touches swerves: a stall) -&gt; off, back to its park, the next run in
        /// randf_range(DOG_EVERY).</summary>
        public static void DogTick(MwState s, MwRoster r, double dt, GodotGlobalRandom g)
        {
            if (!s.HasDog)
                return;
            s.DogT -= dt;
            switch (s.DogState)
            {
                case "off":
                    if (s.DogT <= DogWarn)
                    {
                        s.DogState = "warn";
                        double x0 = g.RandfRange(-HX + 3.0, HX - 3.0);
                        double x1 = GdMath.Clamp(x0 + g.RandfRange(-8.0, 8.0), -HX + 2.0, HX - 2.0);
                        double sd = g.Randf() < 0.5 ? 1.0 : -1.0;
                        s.DogFrom = new Vector3((float)x0, 0.45f, (float)(-sd * (HZ + 3.0)));
                        s.DogTo = new Vector3((float)x1, 0.45f, (float)(sd * (HZ + 3.0)));
                        s.DogPos = s.DogFrom;
                        s.Log.Add(new MwCall("say", Text: "WOOF! The dog got out!", Big: true));
                    }
                    break;
                case "warn":
                    if (s.DogT <= 0.0)
                    {
                        s.DogState = "run";
                        s.DogS = 0.0;
                        s.DogHit.Clear();
                        s.DogRuns += 1;
                    }
                    break;
                case "run":
                {
                    double len = s.DogFrom.DistanceTo(s.DogTo);
                    s.DogS += DogV * dt;
                    double k = GdMath.Clamp(s.DogS / len, 0.0, 1.0);
                    Vector3 dir = (s.DogTo - s.DogFrom).Normalized();
                    var sideV = new Vector3(-dir.Z, 0f, dir.X);
                    Vector3 p = s.DogFrom.Lerp(s.DogTo, k) + sideV * (float)Math.Sin(s.DogS * 0.9) * 1.6f
                        + GdVec.Up * (float)Math.Abs(Math.Sin(s.DogS * 3.0)) * 0.15f;
                    s.DogPos = p;
                    foreach (var kv in s.Mowers)
                    {
                        int pid = kv.Key;
                        var v = kv.Value;
                        if (s.DogHit.Contains(pid))
                            continue;
                        Vector3 d = v.Pos - p;
                        d.Y = 0f;
                        if (d.LengthGd() < DogHitR)
                        {
                            s.DogHit.Add(pid);
                            if (StallMower(s, pid, DogStall))
                            {
                                s.DogHits[pid] = s.DogHits.Get(pid, 0) + 1;
                                v.Vel = d.Normalized() * 3.0f + GdVec.Up * 1.0f;
                                s.Log.Add(new MwCall("say", Text: GdFormat.F("%s swerved for the dog!", PNameOf(r, pid))));
                            }
                        }
                    }
                    if (k >= 1.0)
                    {
                        s.DogState = "off";
                        s.DogT = g.RandfRange(DogEvery.X, DogEvery.Y);
                        s.DogPos = DogPark();
                    }
                    break;
                }
            }
        }
    }
}
