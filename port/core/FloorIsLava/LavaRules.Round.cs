// games/floor_is_lava/game.gd 1797-1975 (round_tick's real path, _last_in, _floor_tick, _parkour_sfx), 2092-2111
// (perches), 2460-2595 (bounds, the end, voice, hud lines, prompt, results, records), 4966-4982 (unstuck)
// (card P4-FIL-11). See LavaRules.cs.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>perches(): {"p": top centre, "r": rough radius, "pc": piece or null}.</summary>
    public sealed record LavaPerch(Vector3 P, double R, LavaPiece? Pc);

    public sealed partial class LavaRules
    {
        /// <summary>game.gd:1797-1885 round_tick, the play path (no lab: the lab dispatch is the PlayMode cards'):
        /// _lava_tick, _lurk_tick, _touch_tick, _floor_tick, _bounds_tick, the end. LAVA_DEBUG printing is not ported.</summary>
        public void RoundTick(double dt)
        {
            Clock += dt;
            FellNow.Clear();
            FellY.Clear();
            LavaTick(dt);
            LurkTick(dt);
            TouchTick(dt);
            FloorTick();
            BoundsTick();
            var alive = AliveIds();
            int n = Players().Count;
            if (n >= 2 && alive.Count <= 1)
            {
                RoundLen = Clock;
                EndRound(alive.Count > 0 ? alive : LastIn(FellNow));
            }
            else if (n == 1 && alive.Count == 0)
            {
                RoundLen = Clock;
                EndRound(new List<int>());
            }
        }

        /// <summary>game.gd:1888-1901 _last_in</summary>
        public List<int> LastIn(List<int> ids)
        {
            if (ids.Count < 2)
                return new List<int>(ids);
            double hi = double.NegativeInfinity;
            foreach (var pid in ids)
                hi = Math.Max(hi, FellY.Get(pid, double.NegativeInfinity));
            var top = ids.FindAll(pid => FellY.Get(pid, double.NegativeInfinity) > hi - 0.05);
            if (top.Count < 2)
                return top;
            double first = double.PositiveInfinity;
            foreach (var pid in top)
                first = Math.Min(first, BestT.Get(pid, double.PositiveInfinity));
            return top.FindAll(pid => BestT.Get(pid, double.PositiveInfinity) <= first + 0.001);
        }

        /// <summary>game.gd:1904-1935 _floor_tick</summary>
        public void FloorTick()
        {
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (Toast.Has(pid))
                    continue;
                double feet = p.Pos.Y - 0.85;
                if (feet < LavaY + 0.1 || p.Ground == null)
                    continue;
                int f = LavaBuild.FloorOf(feet);
                if (f > Best.Get(pid, 0))
                {
                    for (int ff = Best.Get(pid, 0) + 1; ff < f + 1; ff++)
                    {
                        if (!Arr.Has(ff))
                            Arr[ff] = new List<double>();
                        Arr[ff].Add(Clock);
                    }
                    Best[pid] = f;
                    BestT[pid] = Clock;
                    RecHi[pid] = Math.Max(RecHi.Get(pid, 0), f + 1);
                    if (f == LavaBuild.NF)
                    {
                        RecRoof[pid] = Math.Min(RecRoof.Get(pid, double.PositiveInfinity), Clock);
                        Sfx("fil_roof", p.Pos, 1.4);   // made it to the roof
                    }
                    if (!FirstOn.Has(f))
                    {
                        FirstOn[f] = pid;
                        Firsts[pid] = Firsts.Get(pid, 0) + 1;
                    }
                    if (Fire.Has(pid))
                    {
                        Fire.Remove(pid);
                        Fx("steam", p.Pos + GdVec.Up * 0.5f, 0.8);
                        Fx("poof", p.Pos + GdVec.Up * 1.2f, 0.5);
                        SendState();
                    }
                }
                else if (!Best.Has(pid))
                {
                    Best[pid] = f;
                    RecHi[pid] = Math.Max(RecHi.Get(pid, 0), f + 1);
                }
            }
        }

        /// <summary>game.gd:1940-1975 _parkour_sfx</summary>
        public void ParkourSfx(double dt)
        {
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (!p.Parkour || Toast.Has(pid) || p.CollisionLayer == LurkLayer)
                {
                    PkSnd.Remove(pid);
                    continue;
                }
                var st = PkSnd.Get(pid, null!);
                if (st == null)
                {
                    st = new LavaPkSnd { Air = false, Vy = 0.0, M = p.Mantles, Clb = false, Ct = 0.0 };
                    PkSnd[pid] = st;
                }
                Vector3 pos = p.Pos;
                if (p.Mantles > st.M)
                    Sfx("fil_mantle", pos + GdVec.Up * 0.4f, 1.0);
                st.M = p.Mantles;
                bool clb = p.Climbing;
                if (clb && !st.Clb)
                {
                    Sfx("fil_climb", pos + GdVec.Up * 0.6f, 1.0);
                    st.Ct = 0.38;
                }
                else if (clb)
                {
                    st.Ct = st.Ct - dt;
                    if (st.Ct <= 0.0 && p.LinearVelocity.LengthGd() > 0.8)
                    {
                        Sfx("fil_climb", pos + GdVec.Up * 0.6f, 0.65);
                        st.Ct = 0.38;
                    }
                }
                st.Clb = clb;
                if (clb || p.Mantling || p.Knocked > 0.0)
                {
                    st.Air = false;
                    st.Vy = 0.0;
                }
                else if (p.AirT > 0.12)
                {
                    st.Air = true;
                    st.Vy = Math.Min(st.Vy, p.LinearVelocity.Y);
                }
                else if (p.AirT <= 0.0 && st.Air)
                {
                    if (st.Vy < -4.0)
                        Sfx("fil_land", pos + GdVec.Down * 0.8f, GdMath.Clamp(0.45 + (-st.Vy - 4.0) / 8.0, 0.45, 1.4));
                    st.Air = false;
                    st.Vy = 0.0;
                }
            }
        }

        /// <summary>game.gd:2092-2111 perches</summary>
        public List<LavaPerch> Perches()
        {
            var output = new List<LavaPerch>();
            foreach (var pc in Pieces)
            {
                if (pc.E.Dead)
                    continue;
                var e = pc.E;
                Vector3 s = pc.S;
                var ext = new List<Vector3> { new Vector3(e.BX.X, 0f, e.BX.Z) * s.X, new Vector3(e.BY.X, 0f, e.BY.Z) * s.Y, new Vector3(e.BZ.X, 0f, e.BZ.Z) * s.Z };
                GdSort.Custom(ext, (u, v) => u.LengthGd() > v.LengthGd());
                double r = GdMath.Clamp(ext[1].LengthGd() * 0.5, 0.2, 1.0);
                if (ext[1].LengthGd() < 0.4)
                    continue;
                output.Add(new LavaPerch(new Vector3(e.Pos.X, (float)TopOfPiece(pc), e.Pos.Z), r, pc));
            }
            foreach (var f in Tower.Fixtures)
            {
                Vector3 s = f.S;
                output.Add(new LavaPerch(f.P, GdMath.Clamp(Math.Min(s.X, s.Z) * 0.5, 0.2, 1.0), null));
            }
            return output;
        }

        /// <summary>game.gd:2460-2475 _bounds_tick</summary>
        public void BoundsTick()
        {
            int topOpen = -1;
            for (int f = 0; f < LavaBuild.NF; f++)
                if (Lk[f] == 1)
                    topOpen = f;
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (Toast.Has(pid))
                    continue;
                Vector3 pos = p.Pos;
                // above the highest floor whose way up is open: something launched them through a slab
                if (LavaBuild.FloorOf(pos.Y - 0.85) > topOpen + 1 && Clock > 1.0)
                {
                    WallBad += 1;
                    Respawn(p, DrySpotNear(new Vector3(pos.X, (float)((topOpen + 1) * LavaBuild.FH + 1.0), pos.Z)));
                }
                else if (Math.Abs(pos.X) > LavaBuild.HX + 0.6 || Math.Abs(pos.Z) > LavaBuild.HZ + 0.8)
                {
                    Respawn(p, DrySpotNear(new Vector3((float)GdMath.Clamp(pos.X, -LavaBuild.HX + 1, LavaBuild.HX - 1), pos.Y,
                        (float)GdMath.Clamp(pos.Z, -LavaBuild.HZ + 1, LavaBuild.HZ - 1))));
                }
            }
        }

        /// <summary>game.gd:2478-2480 timeout_winners</summary>
        public List<int> TimeoutWinners()
        {
            RoundLen = Clock;
            return AliveIds();
        }

        /// <summary>game.gd:2483-2489 on_player_fell (the spawn slot: G.Randi() % 8)</summary>
        public void OnPlayerFell(LavaPlayer p)
        {
            if (Phase == "play" && !Toast.Has(p.PeerId))
                ToastPlayer(p, "lost");
            else if (Toast.Has(p.PeerId))
                ToLurker(p, Vector3.Zero);
            else
                Respawn(p, RoundSpawn(p.PeerId, (int)(G.Randi() % 8)) + GdVec.Up * 0.5f);
        }

        /// <summary>game.gd:2492-2496 on_slap</summary>
        public void OnSlap(LavaPlayer? a, LavaPlayer? b)
        {
            if (a != null && b != null)
            {
                LastShove[b.PeerId] = (a.PeerId, Clock);
                PkOff(b);   // a slap knocks you off a ladder or out of a mantle
            }
        }

        /// <summary>game.gd:2499-2504 voice_fx (super: "")</summary>
        public string VoiceFx(int pid)
        {
            if ((Phase == "play" || Phase == "post") && Toast.Has(pid))
                return "muffled";
            if (Phase == "play" && Fire.Has(pid))
                return "panic";
            return "";
        }

        /// <summary>game.gd:2518-2522 round_lines</summary>
        public List<string> RoundLines()
        {
            if (Phase != "play")
                return new List<string>();
            int f = LavaBuild.FloorOf(Math.Max(LavaY, 0.0));
            return new List<string>
            {
                "LAVA " + (f >= LavaBuild.NF ? "ROOF" : GdFormat.F("F%d", f + 1)),
                GdFormat.F("DRY %d/%d", AliveIds().Count, Players().Count),
            };
        }

        /// <summary>game.gd:2525-2531 prompt_for (reads ClO / ClSw / ClF)</summary>
        public string PromptFor(int pid)
        {
            if (ClO.Contains(pid))
                return "={grab} drag under    {slap} splash    swap " + (ClSw.Contains(pid) ? "used" : "READY");
            if (ClF.Contains(pid))
                return "PANTS ON FIRE";
            return "";
        }

        /// <summary>game.gd:2534-2539 results_rank (inRoster: Net.players.has or players_by_peer.has)</summary>
        public SmuckoDome.Core.Gd.GdDict<int, int> ResultsRank()
        {
            var d = new GdDict<int, int>();
            foreach (var pid in Best.Keys())
                if (Roster.InRoster(pid) || Roster.HasBody(pid))
                    d[pid] = Best[pid] + 1;
            return d;
        }

        /// <summary>game.gd:2542-2543 results_unit</summary>
        public static string ResultsUnit() => "FLOOR";

        /// <summary>game.gd:2552-2567 extra_results (awards through Scoring)</summary>
        public List<string> ExtraResults()
        {
            var lines = new List<string>();
            foreach (var pid in Best.Keys())
                if (Best[pid] >= LavaBuild.NF)
                    Scoring.Note(pid, "Made it to the roof");
            Scoring.AwardTop(lines, Firsts, "First up: %s (%d floors first)");
            var deep = new GdDict<int, long>();
            foreach (var pid in Swaps.Keys())
                deep[pid] = deep.Get(pid, 0) + Swaps[pid] * 2;
            foreach (var pid in LurkerToasts.Keys())
                deep[pid] = deep.Get(pid, 0) + LurkerToasts[pid];
            Scoring.AwardTop(lines, deep, "Lurker of the deep: %s (%d points of dragging people in)");
            Scoring.AwardTop(lines, PushedIn, "Pushed a friend in: %s (%d toasts)", SmuckoDome.Core.Modes.AwardKind.Shame);
            Scoring.AwardTop(lines, FirstIn, "First one in: %s (%d times)", SmuckoDome.Core.Modes.AwardKind.Shame);
            lines.Add(TowerName());
            return lines;
        }

        /// <summary>game.gd:2575-2576 clip_skip</summary>
        public bool ClipSkip(int pid) => Toast.Has(pid);

        /// <summary>game.gd:2580-2581 tower_name: LevelSeed.label(tower_seed, "Tower") ("Classic tower" / "Tower N").</summary>
        public string TowerName()
        {
            long s = Tower.TowerSeed;
            if (s < 0)
                return "";
            return s == 0 ? "Classic tower" : "Tower " + s.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>game.gd:4966-4972 unstuck_point (super: where they are)</summary>
        public Vector3 UnstuckPoint(LavaPlayer p)
        {
            if (Phase == "play" && !Toast.Has(p.PeerId))
            {
                Vector3 at = LastPerch.Get(p.PeerId, p.Pos);
                if (at.Y - 0.85 < LavaY + 0.1 || LavaBuild.FloorOf(at.Y - 0.85) > LavaBuild.FloorOf(p.Pos.Y - 0.85))
                    at = DrySpotNear(p.Pos);
                return at + GdVec.Up * 0.1f;
            }
            return p.Pos;
        }

        /// <summary>game.gd:4975-4982 unstuck_allowed</summary>
        public string UnstuckAllowed(LavaPlayer p)
        {
            int pid = p.PeerId;
            if (Phase == "play" && Toast.Has(pid))
                return "You're a lurker: swim around under there!";
            if (ImmuneT.Get(pid, 0.0) > 0.0)
                return "Wait a second...";
            return "";
        }
    }
}
