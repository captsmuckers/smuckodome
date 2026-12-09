using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.HoseDown
{
    /// <summary>
    /// games/hose_down/game.gd, the pure parts: the yard layout, the water arc, the pressure tank, balloons, soaking,
    /// the trampoline, the doorbell and the crowd's target, the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static (house, fences, cover), server_start (the pen barrier,
    /// lab / screenshot bots), the prop and nozzle entities of setup_round, _pick_its / _ensure_its, the aim ray
    /// (_aim_target: passed in as <c>aimTarget</c>), _spray (ray-traces the arc and calls <see cref="Wet"/>), spawning
    /// the balloon (<see cref="HdCallKind.Balloon"/>), end_round's side-win count, extra_results award lines, the
    /// client water / reticle, prompts, labs. Global randomness comes in as a GodotGlobalRandom.
    /// </summary>
    public static class HoseRules
    {
        /// <summary>game.gd:57</summary>
        public const double RoundTime = 50.0;
        /// <summary>game.gd:58 seconds of spray in a full tank.</summary>
        public const double Tank = 5.0;
        /// <summary>game.gd:59 tank seconds back per second while not spraying.</summary>
        public const double Refill = 0.8;
        /// <summary>game.gd:60 an empty tank sputters until it's back to this fraction.</summary>
        public const double DryResume = 0.35;
        /// <summary>game.gd:61 horizontal speed of the water (m/s): flight time to the target.</summary>
        public const double StreamSpeed = 17.0;
        /// <summary>game.gd:62 aim ray length.</summary>
        public const double Range = 30.0;
        /// <summary>game.gd:63 the stream snaps onto a runner this close to where you look.</summary>
        public const double AssistR = 1.3;
        /// <summary>game.gd:64 N on a runner in the stream (toward the gate).</summary>
        public const double HoseForce = 2400.0;
        /// <summary>game.gd:65</summary>
        public const double HoseLift = 250.0;
        /// <summary>game.gd:66 the landing spot wets people around it too.</summary>
        public const double SplashR = 1.0;
        /// <summary>game.gd:67 seconds in the stream before you fall over.</summary>
        public const double KoAfter = 0.25;
        /// <summary>game.gd:68</summary>
        public const double KoT = 1.0;
        /// <summary>game.gd:69 seconds of water (balloons count BAL_SOAK) before you're sent to the gate.</summary>
        public const double SoakMax = 1.6;
        /// <summary>game.gd:70 per second while dry.</summary>
        public const double SoakDecay = 0.2;
        /// <summary>game.gd:71</summary>
        public const int BalMax = 2;
        /// <summary>game.gd:72 one balloon back every this many seconds.</summary>
        public const double BalRegen = 5.0;
        /// <summary>game.gd:73</summary>
        public const double BalCd = 0.6;
        /// <summary>game.gd:74 splash radius.</summary>
        public const double BalR = 2.2;
        /// <summary>game.gd:75</summary>
        public const double BalSoak = 0.6;
        /// <summary>game.gd:76</summary>
        public const double BalKo = 0.8;
        /// <summary>game.gd:77</summary>
        public const double TrampVy = 7.5;
        /// <summary>game.gd:78</summary>
        public const double RingR = 1.6;
        /// <summary>game.gd:81</summary>
        public const double HalfX = 10.5;
        /// <summary>game.gd:82</summary>
        public const double GateZ = 14.0;
        /// <summary>game.gd:83 start pen line (closed during the countdown).</summary>
        public const double PenZ = 10.6;
        /// <summary>game.gd:84 front wall.</summary>
        public const double HouseZ = -12.0;
        /// <summary>game.gd:85</summary>
        public const double HouseBack = -20.0;
        /// <summary>game.gd:86</summary>
        public const double HouseHalf = 8.0;
        /// <summary>game.gd:87 roof deck top.</summary>
        public const double RoofY = 3.6;
        /// <summary>game.gd:88 player barrier along the roof's front edge.</summary>
        public const double RoofFront = -11.75;
        /// <summary>game.gd:89</summary>
        public static readonly Vector3 Bell = new Vector3(0, 0, -9.6f);
        /// <summary>game.gd:90</summary>
        public static readonly Vector3 Tramp = new Vector3(0, 0, 5.5f);
        /// <summary>game.gd:91</summary>
        public const double TrampR = 1.5;
        /// <summary>game.gd:92</summary>
        public const double TrampTop = 0.3;
        /// <summary>game.gd:93 IT x slots on the roof, by IT count (1, 2).</summary>
        public static readonly double[][] ItSlots = { new[] { 0.0 }, new[] { -4.0, 4.0 } };
        /// <summary>game.gd:105 balloon colours (r, g, b; alpha 1).</summary>
        public static readonly float[][] BalloonCols =
        {
            new[] { 1.0f, 0.35f, 0.55f }, new[] { 0.35f, 0.6f, 1.0f }, new[] { 1.0f, 0.85f, 0.25f }, new[] { 0.5f, 0.9f, 0.4f },
        };

        /// <summary>One bot route waypoint (game.gd:108-112): x, z, cover?</summary>
        public readonly struct Waypoint
        {
            public readonly double X;
            public readonly double Z;
            public readonly bool Cover;
            public Waypoint(double x, double z, bool cover) { X = x; Z = z; Cover = cover; }
        }

        /// <summary>game.gd:108-112 bot routes: [x, z, cover?] from the gate to the bell. Cover stops wait while the
        /// hose looks their way.</summary>
        public static readonly Waypoint[][] Lanes =
        {
            new[] { new Waypoint(-6.5, 7.7, true), new Waypoint(-6.8, 2.3, true), new Waypoint(-3.75, 1.0, false), new Waypoint(-4.6, -4.2, true), new Waypoint(-0.7, -9.4, false) },
            new[] { new Waypoint(5.5, 7.0, true), new Waypoint(7.6, 2.3, true), new Waypoint(3.75, 1.0, false), new Waypoint(5.0, -3.3, true), new Waypoint(0.7, -9.4, false) },
            new[] { new Waypoint(0.0, 9.0, false), new Waypoint(0.0, 5.5, false), new Waypoint(0.0, -3.0, false), new Waypoint(0.0, -9.3, false) },
        };

        /// <summary>game.gd:149-156 _init (round_time, camera, spawn centre, kill_y).</summary>
        public const double CamDist = 9.0;
        /// <summary>game.gd:153</summary>
        public const double CamPitch = -26.0;
        /// <summary>game.gd:154</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(0, 1.0f, 12.0f);
        /// <summary>game.gd:155</summary>
        public const double KillY = -6.0;

        // ------------------------------------------------------------ helpers

        static HdBody? Player(HdRoster r, int pid) => r.Bodies.Get(pid, null!);

        /// <summary>mode.gd:283 pname_of: the roster name, else a filler bot's body name, else "someone".</summary>
        public static string PNameOf(HdRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            var b = Player(r, pid);
            return b != null && b.PName != "" ? b.PName : "someone";
        }

        /// <summary>game.gd:278 _nm: the body's name when there is a body (even an empty one), else pname_of.</summary>
        public static string Nm(HdRoster r, int pid)
        {
            var p = Player(r, pid);
            return p != null ? p.PName : PNameOf(r, pid);
        }

        /// <summary>game.gd:283 _present_its: ITs with a body.</summary>
        public static List<int> PresentIts(HdState s, HdRoster r)
        {
            var out_ = new List<int>();
            foreach (int x in s.Its)
                if (Player(r, x) != null)
                    out_.Add(x);
            return out_;
        }

        /// <summary>game.gd:287 _runners: bodies (players() order) that are not an IT.</summary>
        public static List<HdBody> Runners(HdState s, HdRoster r)
        {
            var out_ = new List<HdBody>();
            foreach (var kv in r.Bodies)
                if (!s.Its.Contains(kv.Key))
                    out_.Add(kv.Value);
            return out_;
        }

        /// <summary>round_mode.gd:282 crowd_ids: everyone() minus the ITs.</summary>
        public static List<int> CrowdIds(HdState s, HdRoster r)
        {
            var out_ = new List<int>();
            foreach (int pid in r.Everyone)
                if (!s.Its.Contains(pid))
                    out_.Add(pid);
            return out_;
        }

        /// <summary>game.gd:295 _flat: distance on the floor plane.</summary>
        public static double Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        /// <summary>game.gd:320 _gate_spot: 8 across, two rows.</summary>
        public static Vector3 GateSpot(int i) => new Vector3((float)(-7.0 + (i % 8) * 2.0), 1.0f, (float)(12.0 + (double)(i / 8 % 2) * 1.1));

        static double ArcT(Vector3 d) => GdMath.Clamp(new Vector2(d.X, d.Z).LengthGd() / StreamSpeed + 0.05, 0.12, 1.8);

        /// <summary>game.gd:326-334 arc_points: the water's path from nozzle n to target t (20 points; lands on t at
        /// point 16).</summary>
        public static List<Vector3> ArcPoints(Vector3 n, Vector3 t)
        {
            Vector3 d = t - n;
            double tt = ArcT(d);
            Vector3 v = d / (float)tt + GdVec.Up * 4.9f * (float)tt;
            var out_ = new List<Vector3>();
            for (int i = 1; i < 21; i++)
            {
                double s = tt * i / 16.0;
                out_.Add(n + v * (float)s + GdVec.Down * 4.9f * (float)s * (float)s);
            }
            return out_;
        }

        /// <summary>game.gd:337-340 arc_vel: the water's start velocity.</summary>
        public static Vector3 ArcVel(Vector3 n, Vector3 t)
        {
            Vector3 d = t - n;
            double tt = ArcT(d);
            return d / (float)tt + GdVec.Up * 4.9f * (float)tt;
        }

        /// <summary>game.gd:379-382 _push_dir: mostly toward the gate (+z).</summary>
        public static Vector3 PushDir(Vector3 v)
        {
            var f = new Vector3(v.X, 0, v.Z);
            f = f.LengthGd() > 0.01 ? f.Normalized() : GdVec.Back;
            return (f * 0.5f + GdVec.Back).Normalized();
        }

        /// <summary>game.gd:422-427 round_spawn: ITs on the roof slots, everyone else at the gate.</summary>
        public static Vector3 RoundSpawn(IReadOnlyList<int> its, int pid, int i)
        {
            int k = IndexOf(its, pid);
            if (k >= 0)
            {
                double[] slots = ItSlots[Math.Min(its.Count, 2) - 1];
                return new Vector3((float)slots[Math.Min(k, slots.Length - 1)], (float)(RoofY + 1.0), -13.0f);
            }
            return GateSpot(i);
        }

        static int IndexOf(IReadOnlyList<int> l, int x)
        {
            for (int i = 0; i < l.Count; i++)
                if (l[i] == x)
                    return i;
            return -1;
        }

        /// <summary>game.gd:418 timeout_winners: the ITs still here (the IT wins on the clock, on purpose).</summary>
        public static List<int> TimeoutWinners(HdState s, HdRoster r) => PresentIts(s, r);

        /// <summary>game.gd:430 / 434 on_player_spawned: respawn at round_spawn(pid, players().size()).</summary>
        public static void OnPlayerSpawned(HdState s, HdRoster r, int pid, HdEvents ev) =>
            Respawn(ev, pid, RoundSpawn(s.Its, pid, r.Bodies.Count));

        /// <summary>game.gd:438 on_player_fell: respawn at round_spawn(pid, randi() % 8).</summary>
        public static void OnPlayerFell(HdState s, int pid, GodotGlobalRandom g, HdEvents ev) =>
            Respawn(ev, pid, RoundSpawn(s.Its, pid, (int)(g.Randi() % 8)));

        // ------------------------------------------------------------ round setup

        /// <summary>game.gd:442-461 setup_round (state; the shields are engine side) and game.gd:464-486 _setup_its
        /// (hoses; the nozzle entities are engine side).</summary>
        public static void SetupRound(HdState s, HdRoster r)
        {
            s.Soak.Clear();
            s.Cont.Clear();
            s.Bs.Clear();
            s.TrampCd.Clear();
            s.Rang.Clear();
            SetupIts(s, r);
        }

        /// <summary>game.gd:464-486 _setup_its: one hose per IT at its roof slot.</summary>
        public static void SetupIts(HdState s, HdRoster r)
        {
            s.Hs.Clear();
            double[] slots = ItSlots[(int)GdMath.ClampI(s.Its.Count, 1, 2) - 1];
            for (int k = 0; k < s.Its.Count; k++)
            {
                double sx = slots[Math.Min(k, slots.Length - 1)];
                var at = new Vector3((float)sx, 0, 0);
                s.Hs[s.Its[k]] = new HdHose { Tank = Tank, Bal = BalMax, Tgt = at, End = at, Slot = sx };
            }
            CalcTarget(s, r);
        }

        /// <summary>game.gd:493-496 _calc_target (also recompute_target): rings needed.</summary>
        public static void CalcTarget(HdState s, HdRoster r)
        {
            int crowd = r.Everyone.Count - PresentIts(s, r).Count;
            s.Target = crowd <= 1 ? 1 : (int)Math.Max(2, GdMath.CeilI(crowd * 0.4));
        }

        // ------------------------------------------------------------ the game

        /// <summary>game.gd:542-559 _it_inputs: the IT's buttons belong to the hose. Remember them (raw, new presses),
        /// then hand the engine an input without grab, slap or use.</summary>
        public static void ItInputs(HdState s, HdRoster r)
        {
            foreach (var kv in s.Hs)
            {
                int pid = kv.Key;
                var h = kv.Value;
                var p = Player(r, pid);
                if (p == null)
                    continue;
                var inp = s.Inputs.Get(pid, null!) ?? new HdInput();
                if (!inp.Hd)
                    h.Raw = inp;
                var raw = h.Raw;
                int b = raw.B;
                h.Pressed = h.Pressed | (b & ~h.Prev);
                h.Prev = b;
                var o = raw.Copy();
                o.B = b & ~(2 | 4 | 8);
                o.Hd = true;
                s.Inputs[pid] = o;
                p.SlapCd = Math.Max(p.SlapCd, 0.2);
            }
        }

        /// <summary>game.gd:576-588 round_tick: hoses, drying off, runners. <paramref name="aimTarget"/> = _aim_target
        /// (body, aim, assist) (a ray: engine side).</summary>
        public static void RoundTick(HdState s, HdRoster r, double dt, Func<HdBody, Vector3, bool, Vector3> aimTarget,
            GodotGlobalRandom g, HdEvents ev)
        {
            s.WetNow.Clear();
            foreach (int pid in s.Hs.Keys())
                TickIt(s, r, pid, dt, aimTarget, g, ev);
            foreach (var b in Runners(s, r))
            {
                int pid = b.Pid;
                if (!s.WetNow.Has(pid))
                {
                    s.Cont[pid] = 0.0;
                    s.Soak[pid] = Math.Max(0.0, s.Soak.Get(pid, 0.0) - SoakDecay * dt);
                }
            }
            foreach (var b in Runners(s, r))
                TickRunner(s, r, b, dt, g, ev);
        }

        /// <summary>game.gd:591-637 _tick_it: aim, the nozzle, the pressure tank, the spray, balloons.</summary>
        public static void TickIt(HdState s, HdRoster r, int pid, double dt, Func<HdBody, Vector3, bool, Vector3> aimTarget,
            GodotGlobalRandom g, HdEvents ev)
        {
            var h = s.Hs[pid];
            var p = Player(r, pid);
            if (p == null)
                return;
            var raw = h.Raw;
            int b = raw.B;
            int pressed = h.Pressed;
            h.Pressed = 0;
            Vector3 a = raw.A ?? p.Aim;
            Vector3 tgt = aimTarget(p, a, true);
            h.Tgt = tgt;
            var flat = new Vector3(tgt.X - p.Pos.X, 0, tgt.Z - p.Pos.Z);
            flat = flat.LengthGd() > 0.1 ? flat.Normalized() : GdVec.Back;
            p.Facing = flat;
            Vector3 npos = p.Pos + flat * 0.55f + GdVec.Up * 0.15f;
            h.NozPos = npos;
            bool want = (b & 4) != 0;
            if (want && !h.Dry && h.Tank > 0.0)
            {
                h.On = true;
                h.Tank = h.Tank - dt;
                if (h.Tank <= 0.0)
                {
                    h.Tank = 0.0;
                    h.Dry = true;
                    Sound(ev, "steam", npos, 0.5, 1.6);
                }
            }
            else
            {
                h.On = false;
                h.Tank = Math.Min(Tank, h.Tank + Refill * dt);
                if (h.Dry && h.Tank >= Tank * DryResume)
                    h.Dry = false;
            }
            h.End = tgt;
            if (h.On)
                ev.Calls.Add(new HdCall(HdCallKind.Spray, pid, npos, tgt, dt, 0, "", 0, null));
            h.Cd = Math.Max(0.0, h.Cd - dt);
            if (h.Bal < BalMax)
            {
                h.BalT = h.BalT + dt;
                if (h.BalT >= BalRegen)
                {
                    h.BalT = 0.0;
                    h.Bal = h.Bal + 1;
                }
            }
            if ((pressed & 2) != 0 && h.Bal > 0 && h.Cd <= 0.0)
            {
                h.Bal = h.Bal - 1;
                h.Cd = BalCd;
                ThrowBalloon(s, pid, npos + GdVec.Up * 0.3f, aimTarget(p, a, false), g, ev);
            }
        }

        /// <summary>game.gd:694-710 _wet: a runner caught by the stream (f = 1) or its splash (f = 0.6). The engine's
        /// _spray decides who.</summary>
        public static void Wet(HdState s, HdRoster r, HdBody c, Vector3 v, double dt, double f, int by, GodotGlobalRandom g, HdEvents ev)
        {
            int pid = c.Pid;
            if (s.Its.Contains(pid) || c.InVehicle || c.Pos.Z > PenZ)
                return;   // (the start pen behind the gate line is safe)
            Vector3 push = PushDir(v);
            Vector3 hv = c.Vel;
            if (hv.Dot(push) < 9.0)
                Force(ev, pid, push * (float)HoseForce * (float)f + GdVec.Up * (float)HoseLift * (float)f);
            s.WetNow[pid] = true;
            s.Cont[pid] = s.Cont.Get(pid, 0.0) + dt * f;
            s.Soak[pid] = s.Soak.Get(pid, 0.0) + dt * f;
            if (s.Cont[pid] >= KoAfter && c.Knocked <= 0.0)
            {
                Knock(ev, c, KoT);
                s.Cont[pid] = 0.0;
                s.Hosed[by] = s.Hosed.Get(by, 0) + 1;
            }
            if (s.Soak[pid] >= SoakMax)
                ToGate(s, r, c, by, g, ev);
        }

        /// <summary>game.gd:713-726 _to_gate: soaked through, back to the gate.</summary>
        public static void ToGate(HdState s, HdRoster r, HdBody c, int by, GodotGlobalRandom g, HdEvents ev)
        {
            int pid = c.Pid;
            s.Soak[pid] = 0.0;
            s.Cont[pid] = 0.0;
            s.SoakedN[pid] = s.SoakedN.Get(pid, 0) + 1;
            s.TotSoaks += 1;
            ev.Calls.Add(new HdCall(HdCallKind.Fx, pid, c.Pos + GdVec.Up * 0.5f, default, 1.4, 0, "splash", 0, null));
            Sound(ev, "oof", c.Pos, 1.0, 1.0);
            Knock(ev, c, 0.05);
            Respawn(ev, pid, GateSpot((int)(g.Randi() % 16)) + GdVec.Up * 0.3f);
            ev.Said.Add((GdFormat.F("%s got SOAKED by %s! Back to the gate.", Nm(r, pid), Nm(r, by)), false));
            if (s.Bs.TryGetValue(pid, out var br))
                br.Wp = 0;
            s.LabM["soaked"] = (int)s.LabM.Get("soaked", 0) + 1;
        }

        /// <summary>game.gd:729-740 _throw_balloon: a lob that lands on tgt (the entity is engine side: see
        /// <see cref="HdCallKind.Balloon"/>).</summary>
        public static void ThrowBalloon(HdState s, int pid, Vector3 from, Vector3 tgt, GodotGlobalRandom g, HdEvents ev)
        {
            Vector3 d = tgt - from;
            double fl = new Vector2(d.X, d.Z).LengthGd();
            double tt = 0.9 + fl / 22.0;
            Vector3 vel = d / (float)tt + GdVec.Up * 4.9f * (float)tt;
            int col = (int)(g.Randi() % (uint)BalloonCols.Length);
            ev.Calls.Add(new HdCall(HdCallKind.Balloon, pid, from, vel, 0, 0, "", col, null));
            Sound(ev, "grab", from, 0.6, 1.4);
            s.LabM["balloons"] = (int)s.LabM.Get("balloons", 0) + 1;
        }

        /// <summary>game.gd:743-767 on_splat: a balloon thrown by <paramref name="by"/> burst at <paramref name="pos"/>
        /// (<paramref name="isBalloon"/> = the prop has the "balloon" meta).</summary>
        public static void OnSplat(HdState s, HdRoster r, bool isBalloon, int by, Vector3 pos, GodotGlobalRandom g, HdEvents ev)
        {
            if (!isBalloon)
                return;
            ev.Calls.Add(new HdCall(HdCallKind.Fx, 0, pos, default, 1.3, 0, "splash", 0, null));
            bool hit = false;
            foreach (var b in Runners(s, r))
            {
                double d = (b.Pos - pos).LengthGd();
                if (d > BalR || b.InVehicle || b.Pos.Z > PenZ)
                    continue;
                Vector3 away = b.Pos - pos;
                away.Y = 0.0f;
                Vector3 push = away.LengthGd() > 0.05 ? (away.Normalized() * 0.4f + GdVec.Back).Normalized() : GdVec.Back;
                ev.Calls.Add(new HdCall(HdCallKind.Impulse, b.Pid, default, (push * 4.5f + GdVec.Up * 2.5f) * (float)b.Mass, 0, 0, "", 0, null));
                Knock(ev, b, BalKo);
                int pid = b.Pid;
                s.Soak[pid] = s.Soak.Get(pid, 0.0) + BalSoak;
                s.WetNow[pid] = true;
                hit = true;
                s.LabM["balloon_knocked"] = true;
                if (s.Soak[pid] >= SoakMax)
                    ToGate(s, r, b, by, g, ev);
            }
            if (hit)
                s.BalloonHits[by] = s.BalloonHits.Get(by, 0) + 1;
        }

        /// <summary>game.gd:770-799 _tick_runner: the trampoline and the doorbell.</summary>
        public static void TickRunner(HdState s, HdRoster r, HdBody b, double dt, GodotGlobalRandom g, HdEvents ev)
        {
            int pid = b.Pid;
            var inp = s.Inputs.Get(pid, null!);
            int bt = inp != null ? inp.B : 0;
            int pressed = bt & ~s.PrevB.Get(pid, 0);
            s.PrevB[pid] = bt;
            Vector3 pos = b.Pos;
            // Trampoline.
            s.TrampCd[pid] = Math.Max(0.0, s.TrampCd.Get(pid, 0.0) - dt);
            double feet = pos.Y - 0.85;
            if (Flat(pos, Tramp) < TrampR - 0.1 && feet > TrampTop - 0.2 && feet < TrampTop + 0.35
                && b.Vel.Y < 1.5 && s.TrampCd[pid] <= 0.0 && !b.InVehicle)
            {
                b.Vel = new Vector3((float)(b.Vel.X * 1.1), (float)TrampVy, (float)(b.Vel.Z * 1.1));
                s.TrampCd[pid] = 0.6;
                s.Bounces[pid] = s.Bounces.Get(pid, 0) + 1;
                Sound(ev, "jump", pos, 1.0, 0.7);
            }
            // Doorbell.
            if ((pressed & 8) != 0 && Flat(pos, Bell) < RingR && pos.Y < 2.6 && b.Knocked <= 0.0)
            {
                if (s.Rang.Contains(pid))
                    return;
                s.Rang.Add(pid);
                s.RingsBy[pid] = s.RingsBy.Get(pid, 0) + 1;
                s.TotRings += 1;
                ev.Calls.Add(new HdCall(HdCallKind.Points, pid, default, default, 1.0, 0, "", 0, null));
                Sound(ev, "jingle", Bell + GdVec.Up * 1.3f, 1.5, 1.0);
                ev.Said.Add((GdFormat.F("DING DONG! %s rang the doorbell (%d/%d)", Nm(r, pid), s.Rang.Count, s.Target), true));
                Respawn(ev, pid, GateSpot((int)(g.Randi() % 16)) + GdVec.Up * 0.3f);
                if (s.Bs.TryGetValue(pid, out var br))
                    br.Wp = 0;
                if (s.Rang.Count >= s.Target)
                    ev.Calls.Add(new HdCall(HdCallKind.End, 0, default, default, 0, 0, "", 0, CrowdIds(s, r)));
            }
        }

        /// <summary>game.gd:802-809 round_lines: the ring count and who rang.</summary>
        public static List<string> RoundLines(HdState s, HdRoster r)
        {
            var out_ = new List<string> { GdFormat.F("DOORBELL: %d / %d rings", s.Rang.Count, s.Target) };
            if (s.Rang.Count > 0)
            {
                var n = new List<string>();
                foreach (int pid in s.Rang)
                    n.Add(Nm(r, pid));
                out_.Add("Rang: " + string.Join(", ", n));
            }
            return out_;
        }

        // ------------------------------------------------------------ bots

        /// <summary>game.gd:963-969 bot_input. <paramref name="blocked"/> = the hose bot's line-of-sight ray from its
        /// head to its target hit something (game.gd:992-995, engine side; only read by an IT bot with a target).</summary>
        public static InputFrame? BotInput(HdState s, HdRoster r, int pid, double t, bool blocked, GodotGlobalRandom g)
        {
            var p = Player(r, pid);
            if (p == null)
                return null;
            if (s.Its.Contains(pid))
                return BotIt(s, r, pid, p, t, blocked, g);
            return BotRunner(s, r, pid, p, t);
        }

        static InputFrame Frame(Vector2 m, Vector3 a, int b) => new InputFrame { Move = m, Aim = a, Held = (Buttons)b };

        /// <summary>game.gd:974-1019 _bot_it: picks the runner nearest the house, leads him a little, sprays while the
        /// tank lasts, lobs a balloon at anyone hiding behind cover. Shuffles along the roof toward its target.</summary>
        public static InputFrame BotIt(HdState s, HdRoster r, int pid, HdBody p, double t, bool blocked, GodotGlobalRandom g)
        {
            var br = s.Bs.Get(pid, null!);
            if (br == null || !br.IsIt)   // (a runner last round has a runner brain)
            {
                br = new HdBrain { IsIt = true, Tgt = 0, Re = 0.0, Jit = Vector3.Zero };
                s.Bs[pid] = br;
            }
            br.Re = br.Re - 0.0167;
            var cur = Player(r, br.Tgt);
            if (br.Re <= 0.0 || cur == null || s.Its.Contains(br.Tgt))
            {
                br.Re = 1.4;
                float jx = (float)g.RandfRange(-1, 1);
                float jz = (float)g.RandfRange(-1, 1);
                br.Jit = new Vector3(jx, 0, jz) * 1.2f;
                HdBody? best = null;
                double bd = double.PositiveInfinity;
                foreach (var q in Runners(s, r))
                {
                    double d = q.Pos.DistanceTo(p.Pos) + (q.Knocked > 0.0 ? 6.0 : 0.0) + (q.Pos.Z > PenZ ? 40.0 : 0.0);
                    if (d < bd)
                    {
                        bd = d;
                        best = q;
                    }
                }
                br.Tgt = best != null ? best.Pid : 0;
                cur = best;
            }
            var h = s.Hs.Get(pid, null!);
            if (cur == null || h == null)
                return Frame(Vector2.Zero, new Vector3(0, -0.4f, 1).Normalized(), 0);
            Vector3 aimAt = cur.Pos + cur.Vel * 0.25f + br.Jit;
            Vector3 head = p.Pos + GdVec.Up * 0.9f;
            Vector3 a = (aimAt - head).Normalized();
            int b = 0;
            if (cur.Pos.Z > PenZ)
            {
                // nobody out yet: save the water
            }
            else if (blocked || h.Dry)
            {
                if (h.Bal > 0 && GdMath.FMod(t + pid * 0.37, 0.5) < 0.1)
                    b |= 2;
            }
            else
            {
                b |= 4;
            }
            double slot = h.Slot;
            double span = s.Its.Count < 2 ? 7.5 : 3.8;
            double wantX = GdMath.Clamp(cur.Pos.X, slot - span, slot + span);
            double mx = GdMath.Clamp((wantX - p.Pos.X) * 0.5, -1.0, 1.0);
            double mz = GdMath.Clamp((-12.6 - p.Pos.Z) * 0.8, -1.0, 1.0);
            return Frame(new Vector2((float)mx, (float)mz), a, b);
        }

        /// <summary>game.gd:1022-1079 _bot_runner: follows a lane of cover spots to the bell, waits behind cover while
        /// the hose looks its way, sidesteps when it's getting wet, mashes {use} at the bell, then runs decoy laps.</summary>
        public static InputFrame BotRunner(HdState s, HdRoster r, int pid, HdBody p, double t)
        {
            var br = s.Bs.Get(pid, null!);
            if (br == null || br.IsIt)   // (or an IT brain from last round)
            {
                br = new HdBrain { IsIt = false, Lane = (pid * 7 + s.RoundN) % Lanes.Length, Wp = 0, Wait = 0.0, Last = p.Pos,
                    Stuck = 0.0, Side = pid % 2 == 0 ? 1.0 : -1.0 };
                s.Bs[pid] = br;
            }
            if (s.Phase != "play")
                return Frame(Vector2.Zero, GdVec.Forward, 0);
            var lane = Lanes[br.Lane];
            int wi = Math.Min(br.Wp, lane.Length - 1);
            var wp = lane[wi];
            var goal = new Vector3((float)wp.X, p.Pos.Y, (float)wp.Z);
            Vector3 to = goal - p.Pos;
            to.Y = 0.0f;
            const double dt = 0.0167;
            bool threatened = false;
            foreach (var kv in s.Hs)
                if (kv.Value.On && Flat(kv.Value.Tgt, p.Pos) < 4.0)
                    threatened = true;
            int b = 16;
            Vector2 m = Vector2.Zero;
            if (to.LengthGd() < 0.8 && wi < lane.Length - 1)
            {
                // At a waypoint: at cover, hold while the hose is pointed this way (but never forever).
                if (wp.Cover && threatened && br.Wait < 2.5)
                {
                    br.Wait = br.Wait + dt;
                }
                else
                {
                    br.Wait = 0.0;
                    br.Wp = wi + 1;
                }
            }
            else
            {
                m = new Vector2(to.X, to.Z).Normalized();
                if (s.WetNow.Get(pid, false) || (threatened && wi > 0))
                {
                    Vector2 side = new Vector2(-m.Y, m.X) * (float)br.Side;
                    m = (m * 0.6f + side).Normalized();
                    if (GdMath.FMod(t + pid, 3.0) < 0.05)
                        br.Side = -br.Side;
                }
            }
            // Stuck on something: wiggle.
            br.Stuck = br.Stuck + dt;
            if (br.Stuck > 1.5)
            {
                if (p.Pos.DistanceTo(br.Last) < 0.6 && m.LengthGd() > 0.1)
                {
                    m = new Vector2(-m.Y, m.X) * (float)br.Side;
                    b |= 1;
                }
                br.Stuck = 0.0;
                br.Last = p.Pos;
            }
            if (Flat(p.Pos, Bell) < RingR - 0.2 && !s.Rang.Contains(pid))
            {
                b |= (long)(t * 6.0) % 2 == 0 ? 8 : 0;
                m = Vector2.Zero;
            }
            else if (s.Rang.Contains(pid) && wi >= lane.Length - 1)
            {
                br.Wp = 0;   // decoy laps
            }
            return Frame(m, new Vector3(m.X, -0.2f, m.LengthGd() > 0.1 ? m.Y : -1.0f).Normalized(), b);
        }

        // ------------------------------------------------------------ calls

        static void Respawn(HdEvents ev, int pid, Vector3 where) =>
            ev.Calls.Add(new HdCall(HdCallKind.Respawn, pid, where, default, 0, 0, "", 0, null));

        static void Sound(HdEvents ev, string e, Vector3 pos, double size, double pitch) =>
            ev.Calls.Add(new HdCall(HdCallKind.Sound, 0, pos, default, size, pitch, e, 0, null));

        static void Force(HdEvents ev, int pid, Vector3 f) =>
            ev.Calls.Add(new HdCall(HdCallKind.Force, pid, default, f, 0, 0, "", 0, null));

        /// <summary>player.gd:296 knock: knocked = maxf(knocked, t) (and the engine releases the grip).</summary>
        static void Knock(HdEvents ev, HdBody b, double t)
        {
            b.Knocked = Math.Max(b.Knocked, t);
            ev.Calls.Add(new HdCall(HdCallKind.Knock, b.Pid, default, default, t, 0, "", 0, null));
        }
    }
}
