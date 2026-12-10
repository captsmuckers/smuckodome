using System;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-03 (group A1, PHASE4 "BrRules.Course.cs"): courses, HP, spawns, the round machine hooks, the win.
    public static partial class RickRules
    {
        /// <summary>game.gd:463 _wide: the pose's mouth is WIDE OPEN (&gt;= 0.5).</summary>
        public static bool Wide(RickState s) => RickPoses.PoseMouth(s.Pose) >= 0.5;

        /// <summary>game.gd:467 _mouth_r.</summary>
        public static double MouthRadius(RickState s) => Wide(s) ? WideR : MouthR;

        /// <summary>game.gd:471 mouth_pos: the mouth socket (RickRig).</summary>
        public static Vector3 MouthPos(RickState s) => RickRig.Mouth(s);

        /// <summary>game.gd:552 spawn_point.</summary>
        public static Vector3 SpawnPoint(int idx) => RoundSpawn(idx);

        static bool LabIs(RickState s, string prefix) => s.Lab.StartsWith(prefix, StringComparison.Ordinal);

        /// <summary>game.gd:556-617 setup_round: the course's clock and HP, fresh food (tables, cooler melons), Rick home,
        /// nobody held or eaten, the kegs' hoses from MAIN COURSE on.</summary>
        public static void SetupRound(RickWorld w, int n)
        {
            var s = w.S;
            int ci = (int)GdMath.ClampI(n - 1, 0, 2);
            s.RoundTime = CourseTime[ci];
            if (s.ShortRounds)
                s.RoundTime = Math.Min(s.RoundTime, 12.0);
            if (LabIs(s, "boss_") && s.Lab != "boss_run" && !LabIs(s, "boss_scale"))
                s.RoundTime = 600.0;
            if (n == 1 || s.Total == 100.0 && s.MatchT == 0.0)
            {
                double crew = Math.Max(w.CrewN, 2.0);
                s.Total = HpFor(s.Difficulty, crew);
                if (LabIs(s, "boss_mouth"))
                    s.Total = 100000.0;
                s.Awake = s.Total * (n == 1 ? 1.0 : Notch[ci - 1]);
                s.MatchT = 0.0;
            }
            else if (!LabIs(s, "boss_mouth"))
                ResizeHp(s, HpFor(s.Difficulty, Math.Max(w.CrewN, 2.0)));   // people who joined (or left) between courses
            // Fresh food every course: clear what's lying around, stock the tables and the cooler.
            foreach (int id in s.Food.Keys())
                Despawn(w, id);
            s.Food.Clear();
            s.FoodOrder.Clear();
            s.Decals.Clear();
            FxAll(w.Ev, "_c_clear");
            s.Down.Clear();
            s.Aggro.Clear();
            s.St = "idle";
            s.StT = 0.0;
            s.Atk = new RickAtk();
            s.Cool = 3.0;
            s.LaughPending = false;
            s.Yaw = 0.0;
            s.RickPos = RickHome;
            s.RigYaw = 0f;
            if (!LabIs(s, "boss_mouth"))
            {
                foreach (var t in Tables)
                    StockTable(s, w.CrewN, t, 4, w.NewEid, w.G, w.Ev);
                for (int k = 0; k < 2; k++)
                    SpawnFood(s, w.CrewN, "melon", Cooler + new Vector3((float)(-0.35 + k * 0.7), 1.2f, 0), Vector3.Zero, false, w.NewEid, w.G, w.Ev);
            }
            s.FlipT = 4.0;
            s.TableT = TableEvery;
            // Nobody stays in his hand or mouth between courses.
            foreach (int pid in new[] { s.HeldPid, s.EatenPid })
            {
                var hp = w.Player(pid);
                if (hp != null)
                    Freeze(w, hp, false);
            }
            s.HeldPid = 0;
            s.EatenPid = 0;
            s.Spat.Clear();
            s.Wobble = 0.0;
            s.Psi = new[] { 0.0, 0.0 };
            s.PumpT = new[] { -9.0, -9.0 };
            s.UnmannedT = 0.0;
            s.CannonDone = false;
            s.Wave = null;
            s.Finale = false;
            if (s.Cake != null)
                Despawn(w, s.Cake.Eid);
            s.Cake = null;
            if (ci >= 1 && !LabIs(s, "boss_mouth"))
                SpawnHoses(w);
            else
                DespawnHoses(w);
        }

        /// <summary>game.gd:620-652 round_tick: every rules tick of a course in play, then the course's end (a notch:
        /// end_round([]); DESSERT at 0: the win; at FINISH_AT: the cake finale). The labs' ticks (boss_mouth, boss_keg,
        /// boss_tells, boss_snack) are LabTick, the engine's (PC lab cards); the debug flags are the engine side's.</summary>
        public static void RoundTick(RickWorld w, double dt)
        {
            var s = w.S;
            s.MatchT += dt;
            RescaleHp(s, w.CrewN);
            TickRick(w, dt);
            TickFood(w, dt);
            TickSupply(s, w.CrewN, dt, w.NewEid, w.G, w.Ev);
            TickPlayers(w, dt);
            TickDowns(s, w.R, dt, w.G, w.Ev);
            TickKegs(w, dt);
            TickSpat(w);
            CheckSnacks(w);
            TickFaceSlaps(w);
            s.LabTick?.Invoke(dt);
            foreach (var p in w.R.Bodies.Values())
                s.PrevB[p.Pid] = s.InputB.TryGetValue(p.Pid, out int b) ? b : 0;
            int ci = CourseI(s.RoundN);
            if (ci < 2 && s.Awake <= s.Total * Notch[ci] + 0.001)
            {
                s.NotchHit[ci] = GdMath.Snapped(s.MatchT, 0.1);
                w.Ev.Calls.Add(new RickCall(RickCallKind.EndRound, 0, 0, "", null, 0, null, new object[0]));
            }
            else if (ci == 2 && s.Awake <= 0.0)
                Win(w, "food");
            else if (ci == 2 && !s.Finale && s.Awake <= s.Total * FinishAt && s.St != "lift" && s.St != "chew")
                StartFinale(w);
        }

        /// <summary>game.gd:751-761 _win: out cold (once).</summary>
        public static void Win(RickWorld w, string how)
        {
            var s = w.S;
            if (s.Won)
                return;
            s.Won = true;
            s.WonT = s.Now;
            s.Finish = how;
            s.Awake = 0.0;
            Shake(w.Ev, 0.8, s.RickPos);
            Sound(w.Ev, "impact_heavy", s.RickPos, 2.5, 0.4);
            SetPose(s, "out", true);
            w.Ev.Calls.Add(new RickCall(RickCallKind.EndRound, 0, 0, "", null, 0, null, w.R.Everyone.Cast<object>().ToArray()));
        }

        /// <summary>game.gd:784-789 _set_pose (again: replay the clip).</summary>
        public static void SetPose(RickState s, string n, bool again = false)
        {
            if (n != s.Pose || again)
            {
                if (again)
                    s.Restart += 1;
                s.Pose = n;
            }
        }

        /// <summary>game.gd:3560-3562 _cake_needed: hands the cake needs for this crew.</summary>
        public static int CakeNeeded(int crewN) => crewN < 6 ? 2 : (crewN < 10 ? 3 : 4);

        /// <summary>game.gd:3701-3714 _spawns_ok: every start spot for n is on the lawn, inside the fence, clear of the
        /// grill, the pool, the trampoline and each other.</summary>
        public static bool SpawnsOk(int n)
        {
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                Vector3 q = RoundSpawn(i);
                if (Math.Abs(q.X) > Half.X - 1.0 || Math.Abs(q.Z) > Half.Y - 1.0 || Flat(q - Grill).LengthGd() < 3.0
                    || Flat(q - Pool).LengthGd() < PoolR + 0.5 || Flat(q - Tramp).LengthGd() < TrampR + 0.5)
                    return false;
                foreach (var o in pts)
                    if (Flat(q - o).LengthGd() < 1.5)
                        return false;
                pts.Add(q);
            }
            return true;
        }

        /// <summary>game.gd:3004-3016 _spawn_hoses: a beer hose prop at each keg (Spawn calls named "Beer Hose": mass 6,
        /// tool "hose", anchor KEGS[i] + (0, 1.5, 0), nograb, beer; the parts are game.gd:3009-3011).</summary>
        public static void SpawnHoses(RickWorld w)
        {
            var s = w.S;
            DespawnHoses(w);
            s.Jobs.Clear();
            for (int i = 0; i < Kegs.Length; i++)
            {
                Vector3 k = Kegs[i];
                double a = k.X < 0 ? Math.PI : 0.0;
                int eid = w.NewEid();
                var h = new RickEnt
                {
                    Eid = eid, Pos = HoseHome(i), Fwd = new Vector3(0, 0, -1).Rotated(GdVec.Up, a), Mass = 6.0, Keg = i,
                    Anchor = k + new Vector3(0, 1.5f, 0),
                };
                s.Ents[eid] = h;
                w.Ev.Calls.Add(new RickCall(RickCallKind.Spawn, eid, a, "Beer Hose", h.Pos));
                s.Hoses.Add(h);
            }
            s.HoseBy = new[] { 0, 0 };
        }

        /// <summary>game.gd:3019-3024 _despawn_hoses.</summary>
        public static void DespawnHoses(RickWorld w)
        {
            foreach (var h in w.S.Hoses)
                Despawn(w, h.Eid);
            w.S.Hoses.Clear();
            w.S.HoseBy = new[] { 0, 0 };
        }

        /// <summary>game.gd:3027-3029 _hose_home: where keg i's hose hangs.</summary>
        public static Vector3 HoseHome(int i)
        {
            Vector3 k = Kegs[i];
            return k + new Vector3(0, 1.0f, 0) + new Vector3((float)(GdMath.Sign(-k.X) * 0.9), 0, 0.5f);
        }

        /// <summary>game.gd:2843-2851 _freeze: kinematic in his hand / mouth (knocked 0.5), or let go (still).</summary>
        public static void Freeze(RickWorld w, RickBody p, bool on)
        {
            if (on)
            {
                Knock(p, 0.5, w.Ev);
                p.Freeze = true;
            }
            else
            {
                p.Freeze = false;
                p.Vel = Vector3.Zero;
                p.LastV = Vector3.Zero;
            }
        }
    }
}
