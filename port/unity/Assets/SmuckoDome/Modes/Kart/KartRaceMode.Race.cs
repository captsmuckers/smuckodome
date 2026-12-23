using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-19 / 20: the racers on the server (kart_race.gd:742-755 _new_racer, :995-1115 _racer_tick, :1229-1281
    /// _respawn, :1300-1339 _human_drive, :1343-1419 vehicle_step, _flags, _kart_events, snd_x, :1525-1546 _grid_gas).
    /// The rules (progress, laps, pads, slipstream, bumps, boosts) are Core's KartRace; the handling is KartDrive.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>A kart as Core's rules see it (IKartBody over the VehicleBody, Godot space).</summary>
        sealed class KartBody : IKartBody
        {
            readonly VehicleBody _v;
            public KartBody(VehicleBody v) { _v = v; }
            public Vec3 Position => _v.Position;
            public Vec3 Velocity { get => _v.Velocity; set => _v.Velocity = value; }
            public Vec3 BasisZ => Vec3.Transform(GdVec.Back, _v.Rotation);
        }

        /// <summary>One racer on the server: Core's <see cref="KartRacer"/> (R) plus the engine side of kart_race.gd's racer
        /// dictionary (the body, the kart, the handling state, the surface, stuck timers, the input queue, lab flags).</summary>
        public sealed class Racer
        {
            public KartRacer R = null!;
            public PlayerBody P = null!;
            public VehicleBody Kart = null!;
            public KartDriveState D = null!;
            public KartInput Inp;
            public string Surface = "road";
            public int Sc = -1;
            public double StuckT, StuckProg, MaxV, DriftFx;
            public Vec2 StuckAt;
            /// <summary>kart_race.gd r.skill (_cpu_pace): a CPU's top-speed share.</summary>
            public double Skill;
            /// <summary>kart_race.gd kin_q / kin_seq / kin_rx / kin_done: a predicting client's numbered inputs.</summary>
            public readonly List<(int Seq, Vec2 Raw, int B, KartHelp.Did Did)> KinQ = new List<(int, Vec2, int, KartHelp.Did)>();
            /// <summary>What the help on their machine did with the input played now.</summary>
            public KartHelp.Did KinDid;
            public int KinSeq, KinRx, KinDone;
            /// <summary>The race time that input was played at (before the green: less than 0).</summary>
            public double KinRaceT;
            /// <summary>(tests) ticks played with the last input again, for want of the next; inputs left out to catch up. Each is a tick's travel between
            /// the client and here.</summary>
            public int KinLate, KinSkip;
            /// <summary>(tests) so many ticks as if nothing came from them.</summary>
            public int LabStall;
            // lab flags (kart_race.gd r["lab_*"])
            public bool LabAuto, LabRoad, LabHoldH, LabHold, LabDone, LabBoosted, ShotTp;
            public double? LabGas;
            public (double Steer, double Thr)? LabCtl;
            public double LabT;
        }

        /// <summary>kart_race.gd:742-755 _new_racer: a kart on the next grid slot with the body in it.</summary>
        Racer NewRacer(PlayerBody p, bool cpu)
        {
            var R = Race!;
            int idx = Racers.Count;
            var g = T!.GridPos(idx);
            var vd = new GdDict<string, object?>
            {
                ["kind"] = "kart", ["color"] = PlayerBody.ColorData(p.Color), ["no_exit"] = true, ["model"] = KartModel, ["model_len"] = KartLen,
                ["model_yaw"] = KartYaw,
            };
            var v = (VehicleBody)Gs.SpawnAt("vehicle", g, Quat.Identity, vd);
            v.Locked = R.State != "race";
            v.ModeOwnsStep = true;
            KartDrive.FitBody(v);
            foreach (var o in Racers)
                if (o.Kart != null && o.Kart.Valid)
                    IgnoreKart(v, o.Kart);   // kart-on-kart bumps are ours (_bumps): soft, never a pile-up
            if (p.SeatedIn != null && p.SeatedIn.Valid)
                p.SeatedIn.Remove(p, false);
            p.Position = g + GdVec.Up * 1.0f;
            p.Rotation = Quat.Identity;
            v.Enter(p);
            var kr = new KartRacer { Pid = p.PeerId, Name = p.PName, Cpu = cpu, Kart = new KartBody(v), LapT0 = R.RaceT, Rank = idx };
            var r = new Racer { R = kr, P = p, Kart = v };
            r.D = new KartDriveState(kr.C);
            v.KartState = r.D;
            // (the dictionary literal's draws, in order: lane, skill, bot_t, then bot_gas)
            kr.Lane = Game.Rng.RandfRange(-2.8, 2.8);
            r.Skill = CpuPace(p.PeerId);
            kr.BotT = Game.Rng.RandfRange(1.0, 3.0);
            bool gasLab = Lab == "kart_jump" || Lab == "kart_items" || Lab == "kart_drift";
            kr.BotGas = cpu && Game.Rng.Randf() < 0.5 && !gasLab ? Game.Rng.RandfRange(0.3, 1.0) : 0.0;
            R.Reroll(kr, Game.Rng);
            Racers.Add(r);
            ByPid[p.PeerId] = r;
            R.Add(kr);
            return r;
        }

        static void IgnoreKart(VehicleBody a, VehicleBody b)
        {
            foreach (var ca in a.GetComponentsInChildren<Collider>(true))
                foreach (var cb in b.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(ca, cb, true);
        }

        /// <summary>kart_race.gd:1788-1792 _cpu_pace: a CPU's top-speed share.</summary>
        double CpuPace(int pid)
        {
            if (!Race!.BotVary())
                return Game.Rng.RandfRange(0.88, 0.95);
            return KartRace.CpuPace(BotSkill(pid)) + Game.Rng.RandfRange(-0.005, 0.005);
        }

        /// <summary>kart_race.gd:996-1002 _hold_controls: no built-in jump-boost or ram in this mode (we own them).</summary>
        static void HoldControls(Racer r)
        {
            var v = r.Kart;
            if (v == null || !v.Valid)
                return;
            v.BoostCd = 99.0;
            v.ActionCd = 99.0;
        }

        static Vec2 Xz(Vec3 v) => new Vec2(v.X, v.Z);

        /// <summary>kart_race.gd:1005-1112 _racer_tick.</summary>
        void RacerTick(Racer r, double dt)
        {
            var R = Race!;
            var v = r.Kart;
            var p = r.P;
            if (v == null || !v.Valid)
                return;
            HoldControls(r);
            // Back in the seat if something knocked them out
            if (p.SeatedIn != v)
            {
                if (p.SeatedIn != null && p.SeatedIn.Valid)
                    p.SeatedIn.Remove(p, false);
                v.EjectAll(false);
                v.Enter(p);
            }
            var pos = Xz(v.Position);
            r.MaxV = Math.Max(r.MaxV, v.Velocity.LengthGd());
            // Surface: road, shortcut or grass
            double rd = T!.RoadDist(pos).D;
            var sd = T.ShortcutDist(pos);
            if (rd < T.W * 0.5 + 0.6 || r.LabRoad)
                r.Surface = "road";
            else if (sd.K >= 0 && sd.D < T.Shortcuts[sd.K].W * 0.5 + 0.4)
            {
                if (r.Surface != "shortcut" || r.Sc != sd.K)
                {
                    var sc = T.Shortcuts[sd.K];
                    if (pos.DistanceTo(sc.Pts[0]) < 10.0f || pos.DistanceTo(sc.Pts[1]) < 8.0f)
                    {
                        r.R.Shortcuts += 1;
                        string k = "sc_" + sc.Name;
                        R.LabM[k] = (R.LabM.TryGetValue(k, out var o) ? Convert.ToInt64(o) : 0L) + 1;
                    }
                }
                r.Surface = "shortcut";
                r.Sc = sd.K;
            }
            else if (!T.NoGrass(pos))
                r.Surface = "grass";
            // Fell in the water / off the world
            if (T.Fallen(pos, v.Position.Y))
            {
                Respawn(r, true);
                return;
            }
            R.Progress(r.R, pos);
            r.R.ShieldT = Math.Max(0.0, r.R.ShieldT - dt);
            var c = r.D;
            var b = r.R.C;
            if (r.R.Fin)
            {
                if (OffTrackOn(r) && R.OffTrack(r.R, pos, dt, T.OnRoof(pos, v.Position.Y)))
                {   // (home already, and off into the scenery: put back like anybody; its place is settled)
                    Rescue(r);
                    return;
                }
                c.SpinT = 0.0;
                b.Top = Tune.Top * 0.8;
                b.BaseTop = b.Top;
                c.BeltK = 1.0;
                c.GripK = 1.0;
                c.SteerK = 1.0;
                if (R.Ai(r.R))
                    BotDrive(r, dt);
                else
                    HumanDrive(r, dt, false);
                return;
            }
            // Off the course (across the infield, round the scenery): rescued back onto the road behind (Core's rule)
            if (OffTrackOn(r) && R.OffTrack(r.R, pos, dt, T.OnRoof(pos, v.Position.Y)))
            {
                Rescue(r);
                return;
            }
            // The track's timed hazards (Core KartHazards.cs; a kart in the air over the ramp's jump is over them)
            if (R.HazardTick(r.R, pos, dt, v.Position.Y - T.GroundH(pos)) && Lab != "")
                Debug.Log(GdFormat.F("HAZARD %s %s at %s t=%.1f", r.R.Name, r.R.Cpu || r.LabAuto ? "cpu" : "human", GdFormat.Str(new Vec2((float)Math.Round(pos.X), (float)Math.Round(pos.Y))), R.RaceT));
            // Speed: rubber band (back of the pack is a bit quicker), surface, spin-outs, what the items do to it (Core's EffectTick)
            int n = Racers.Count;
            double f = n > 1 ? (double)r.R.Rank / Math.Max(1, n - 1) : 0.5;
            double spd = Tune.Top * (1.0 + 0.06 * f);
            if (R.Ai(r.R))   // (a bot in a person's seat races at a CPU's pace too)
                spd = Tune.Top * r.Skill * R.CpuBand(r.R);
            var fx = R.EffectTick(r.R, dt);
            spd *= fx.Speed * R.DraftPull(r.R);
            b.BaseTop = spd;   // (boosts go over this, grass doesn't slow a boost)
            c.AccelK = r.R.KickT > 0.0 ? KartRace.KickAccel : 1.0;
            if (r.R.JetT <= 0.0)
            {
                if (r.Surface == "grass")
                {
                    spd *= T.Offroad;
                    c.AccelK = 0.55;   // sink into the lawn rather than hit a wall of glue
                }
                else if (r.Surface == "shortcut")
                    spd *= T.Shortcuts[r.Sc].Speed;
            }
            b.Top = spd;
            c.BeltK = T.BeltK(pos, R.RaceT);
            c.GripK = fx.Grip;
            c.SteerK = fx.Steer;
            r.R.JetT = Math.Max(0.0, r.R.JetT - dt);
            if (r.R.JetT > 0.0)
            {
                b.BoostT = Math.Max(b.BoostT, 0.15);
                b.BoostPow = KartRace.HufferPow;
                r.DriftFx -= dt;
                if (r.DriftFx <= 0.0)
                {
                    r.DriftFx = 0.1;
                    Sparks(v.Position + Vec3.Transform(GdVec.Back, v.Rotation) * 1.1f + GdVec.Up * 0.3f, -1, 1.2);
                }
            }
            r.R.SlickT = Math.Max(0.0, r.R.SlickT - dt);
            if (r.R.SpinT > 0.0)
            {
                r.R.SpinT -= dt;
                b.Drift = false;
                b.Charge = 0.0;
            }
            c.SpinT = Math.Max(r.R.SpinT, 0.0);   // (the mode's spin-out clock is the one that counts)
            View!.OnKart(r, pos);
            R.Pads(r.R, pos, dt);
            R.Draft(r.R, dt);
            if (R.Ai(r.R))
                BotDrive(r, dt);
            else
                HumanDrive(r, dt);
            // Stuck (wedged on a hedge, upside down in a flowerbed...): back to the road
            // (on a long shortcut the lap distance hardly moves: driving along it counts too, or it's put back as it comes out)
            if (r.R.Prog > r.StuckProg + 2.0 || (r.Surface == "shortcut" && pos.DistanceTo(r.StuckAt) > 8.0f))
            {
                r.StuckProg = Math.Max(r.StuckProg, r.R.Prog);
                r.StuckAt = pos;
                r.StuckT = 0.0;
            }
            else
                r.StuckT += dt;
            if (r.StuckT > (r.R.Cpu ? 5.0 : 7.0))
            {
                R.LabM["unstuck"] = (R.LabM.TryGetValue("unstuck", out var u) ? Convert.ToInt64(u) : 0L) + 1;
                if (Lab != "")
                    Debug.Log(GdFormat.F("STUCK %s %s %s y=%.1f", r.R.Name, r.Surface, GdFormat.Str(new Vec2((float)Math.Round(pos.X), (float)Math.Round(pos.Y))), (double)v.Position.Y));
                Respawn(r, false);
            }
        }

        /// <summary>The off-track rescue applies (not in the labs that place karts by hand off the course, or on the feel
        /// lab's test field).</summary>
        bool OffTrackOn(Racer r)
            => !r.LabRoad && Lab != "kart_jump" && Lab != "kart_items" && Lab != "kart_feel" && Lab != "kart_drift" && Lab != "kart_rules";

        /// <summary>The off-track rescue (port, Core KartOffTrack.cs): a cartoon poof where it left, back to the last road
        /// waypoint behind where it crossed the margin, a poof and a whoosh there; their screen dips
        /// their screen dips (KartMe.Off, sent now rather than with the next status).</summary>
        void Rescue(Racer r)
        {
            var R = Race!;
            var from = r.Kart.Position;
            if (Lab != "")
            {
                var rt = r.R.Route;
                string aim = rt.Count > 0 && r.R.RouteI >= 0 ? GdFormat.Str(rt[(r.R.RouteI + 1) % rt.Count]) : "-";
                Debug.Log(GdFormat.F("OFFTRACK %s off=%.1f at %s s=%.1f back_to=%.1f", r.R.Name, r.R.Off,
                    GdFormat.Str(new Vec2((float)Math.Round(from.X), (float)Math.Round(from.Z))), r.R.S, R.RescueS(r.R))
                    + GdFormat.F(" track=%s cp=%d v=%.1f spin=%.1f slick=%.1f jet=%.1f y=%.1f route_aim=%s", TrackId, (long)r.R.LastCp,
                        (double)r.Kart.Velocity.LengthGd(), r.R.SpinT, r.R.SlickT, r.R.JetT, (double)from.Y, aim));
            }
            Game.Fx("poof", from + GdVec.Up * 0.5f, 1.2);
            Respawn(r, false, R.RescueS(r.R));
            R.Rescued(r.R);
            if (R.Ai(r.R))
                Count("offtrack_ai");
            var at = r.Kart.Position;
            Game.Fx("poof", at + GdVec.Up * 0.5f, 0.9);
            Snd("whoosh", at, 0.8, 1.25);
            if (!r.R.Cpu)
                SendMe(r);
        }

        /// <summary>kart_race.gd:1115-1117 kart_grounded.</summary>
        public bool KartGrounded(VehicleBody v)
        {
            var r = RacerOf(v);
            return r != null && r.R.C.Gnd;
        }

        Racer? RacerOf(VehicleBody v)
        {
            foreach (var r in Racers)
                if (r.Kart == v)
                    return r;
            return null;
        }

        void Count(string k, long by = 1) => Race!.LabM[k] = (Race.LabM.TryGetValue(k, out var o) ? Convert.ToInt64(o) : 0L) + by;

        /// <summary>mode.gd reset_prop for a kart: put it there upright, still.</summary>
        static void ResetBody(IEntity e, Vec3 pos)
        {
            e.Position = pos;
            e.Rotation = Quat.Identity;
            e.Velocity = Vec3.Zero;
            e.AngularVelocity = Vec3.Zero;
        }

        /// <summary>kart_race.gd:1229-1281 _respawn: back to the shortcut's respawn point, or the last waypoint behind us on
        /// the main road (out of the water), staggered by rank; everything reset; bots find their place on the route again.</summary>
        void Respawn(Racer r, bool fell, double? s = null)
        {
            var R = Race!;
            var v = r.Kart;
            var pos = Xz(v.Position);
            Vec2 at, face;
            var wp = T!.Wp;
            int scI = r.Surface == "shortcut" ? r.Sc : -1;
            if (scI >= 0 && T.Shortcuts[scI].Respawn >= 0)
            {
                var pts = T.Shortcuts[scI].Pts;
                int k = T.Shortcuts[scI].Respawn;
                at = pts[k];
                face = (pts[k + 1] - at).Normalized();
            }
            else
            {
                // the last waypoint behind us on the main road (an off-track rescue: behind where it left the course)
                int i = R.BehindWp(r.R, s ?? r.R.S);
                int n = wp.Count;
                at = wp[i];
                face = (wp[(i + 1) % n] - at).Normalized();
                if (T.IsWater(at))
                    at -= face * 8.0f;
            }
            var lat = new Vec2(-face.Y, face.X) * (float)(((r.R.Rank % 3) - 1) * Math.Min(2.5, T.W * 0.25));
            var dest = T.G3(at + lat, 0.9);
            ResetBody(v, dest);
            v.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)KartTrack.YawOf(face));
            r.R.SpinT = 0.0;
            r.Surface = "road";
            v.Locked = false;
            r.D.Clear();
            r.StuckT = 0.0;
            r.StuckProg = r.R.Prog;
            r.R.Respawns += 1;
            r.R.RouteI = -1;   // bots: find our place on the route again
            if (r.R.Route.Count > 0)
            {
                var rt = r.R.Route;
                int k = KartRace.NearestSeg(rt, at + lat);
                if (KartTrack.Seg(at + lat, rt[k], rt[(k + 1) % rt.Count]).D > T.W * 0.75)
                    R.Reroll(r.R, Game.Rng, true);   // put back on the main road: forget the shortcut for the rest of this lap
            }
            R.HazardGrace(r.R);   // (no hazard for a moment where it's put down)
            Count("respawns");
            if (fell)
            {
                Count("fell");
                if (Lab != "")
                    Debug.Log(GdFormat.F("FELL %s at %s v=%.1f spin=%.1f t=%.1f", r.R.Name, GdFormat.Str(new Vec2((float)Math.Round(pos.X), (float)Math.Round(pos.Y))),
                        (double)v.Velocity.LengthGd(), r.R.SpinT, R.RaceT));
                Game.Fx("splash", new Vec3(pos.X, (float)(T.FallY + 0.5 + Math.Min(0.0, T.GroundH(pos))), pos.Y), 1.5);
            }
            if (r.P.SeatedIn != v)
                v.Enter(r.P);
        }

        /// <summary>kart_race.gd:1300-1322 _human_drive: a predicting client's numbered inputs one per tick (skipping
        /// ahead when it fell behind, keeping any presses), else game.inputs.</summary>
        void HumanDrive(Racer r, double dt, bool items = true)
        {
            if (r.LabAuto)
                return;
            var R = Race!;
            Vec2 raw;
            int b;
            bool theirs = false;   // (a joined player's steering help: done on their machine)
            if (R.Clock - r.R.KinT < 0.5)
            {
                var q = r.KinQ;
                if (r.LabStall > 0 ? r.LabStall-- < 0 : q.Count > 0)
                {
                    var e = q[0];
                    q.RemoveAt(0);
                    while (q.Count > 3)   // fell behind (a burst after a stall): skip ahead, keeping any button presses
                    {
                        var nx = q[0];
                        q.RemoveAt(0);
                        nx.Did.LetGo |= e.Did.LetGo;
                        e = (nx.Seq, nx.Raw, nx.B | e.B, nx.Did);
                        r.KinSkip++;
                    }
                    r.R.KinRaw = e.Raw;
                    r.R.KinB = e.B;
                    r.KinDid = e.Did;
                    r.KinSeq = e.Seq;
                }
                else
                    r.KinLate++;
                raw = r.R.KinRaw;
                b = r.R.KinB;
                theirs = (b & KartHelp.Bit) != 0;
            }
            else
            {
                if (Game.Inputs.TryGetValue(r.R.Pid, out var inp))
                {
                    b = (int)inp.Held;
                    raw = inp.Raw;
                }
                else
                {
                    b = 0;
                    raw = Vec2.Zero;
                }
            }
            int pressed = b & ~r.R.PrevB;
            r.R.PrevB = b;
            if (items && (pressed & KartRace.ItemBtn) != 0)
                R.UseFront(r.R, WantsBack(raw, b));
            r.Inp = theirs ? KartHelp.Given(r.D, raw, b, pressed, Tune, r.KinDid) : KartHelp.Drive(T, KartDrive.At(r.Kart), r.D, raw, b, pressed, Tune, dt);
            if (r.LabHoldH)
                r.Inp = default;
        }

        /// <summary>kart_race.gd:1833 _bot_drive (Core KartBot) with the feel lab's fixed controls (lab_ctl / lab_hold).</summary>
        void BotDrive(Racer r, double dt)
        {
            if (r.LabCtl != null || r.LabHold)
            {
                var lc = r.LabCtl ?? (0.0, 0.0);
                r.Inp = new KartInput { Steer = lc.Steer, Thr = lc.Thr };
                return;
            }
            Race!.BotDrive(r.R, dt, Game.Rng);
            r.Inp = KartInput.From(r.R.Inp);
        }

        /// <summary>kart_race.gd:1343-1366 vehicle_step: vehicle.gd hands us every kart's physics tick. The server drives all
        /// of them; a client only its own (predicted); everyone else's kart stays a puppet.</summary>
        public override bool VehicleStep(VehicleBody v, double dt)
        {
            if (!Game.IsServer)
            {
                if (v == Own)
                {
                    PredictStep(v, dt);
                    return true;
                }
                return false;
            }
            var r = RacerOf(v);
            if (r == null || Race == null)
                return false;
            var c = r.D;
            c.Locked = v.Locked || Race.State != "race";
            if (Race.State != "race" && Race.State != "grid")
                TakeLast(r);   // (it's over: nobody drives, but their inputs still count. Here: the session doesn't tick the mode any more)
            if (!r.R.Cpu && r.R.Pid != 1 && Game.Roster.Players.Has(r.R.Pid) && Race.Clock - r.R.KinT < 0.5)
                SendAck(r, v);   // (where the input we played last tick left the kart)
            KartDrive.Step(v, c, r.Inp, dt);
            (r.KinDone, r.KinRaceT) = (r.KinSeq, Race.State == "race" ? Race.RaceT : Race.State == "grid" ? -Race.GridT : NoTime);
            r.Inp.DriftP = false;   // (a press counts once)
            KartEvents(r, v, c);
            v.PoseRiders();
            v.NetFlags = KartRace.Flags(r.R.C, v.Driver != null, r.R.Draft > 0.35, Race.DraftShare(r.R));
            return true;
        }

        /// <summary>kart_race.gd:1389-1419 _kart_events: sounds (the driving client already played its own), counters.</summary>
        void KartEvents(Racer r, VehicleBody v, KartDriveState c)
        {
            int own = !r.R.Cpu && Race!.Clock - r.R.KinT < 0.5 ? r.R.Pid : 0;
            foreach (var e in c.Events)
            {
                switch (e.Name)
                {
                    case "tier":
                        SndX("kart_charge", v.Position, 0.6, 0.9 + (int)e.K * 0.2, own);
                        break;
                    case "boost":
                        r.R.Drifts += 1;
                        Count("drift_boosts");
                        Race.LabM["drift_level"] = Math.Max(Race.LabM.TryGetValue("drift_level", out var dl) ? Convert.ToInt64(dl) : 0L, (long)(int)e.K);
                        Count(GdFormat.F("boost_lvl%d", (long)(int)e.K));
                        SndX("kart_boost", v.Position, 0.8 + (int)e.K * 0.2, 1.0, own);
                        break;
                    case "drift":
                        Count("drift_starts");
                        break;
                    case "drift_end":
                        Count("drift_fizzles");
                        break;
                    case "hop":
                        Count("hops");
                        SndX("jump", v.Position, 0.45, 0.8, own);
                        break;
                    case "chain":
                        Count("chains");
                        SndX("kart_charge", v.Position, 0.9, 1.5, own);
                        break;
                    case "flick":
                        Count("flicks");
                        break;
                    case "trick":
                        Count("tricks");
                        SndX("whoosh", v.Position, 0.8, 1.3, own);
                        break;
                    case "trick_land":
                        Count("trick_boosts");
                        SndX("kart_boost", v.Position, 1.0, 1.25, own);
                        break;
                    case "wall":
                        Count("wall_hits");
                        SndX("impact_light", v.Position, 0.5 + e.K * 0.6, 1.1, own);
                        break;
                    case "land":
                        if (e.K > 0.35)
                            SndX("impact_light", v.Position, 0.4 + e.K * 0.4, 0.8, own);
                        break;
                }
            }
            c.Events.Clear();
        }

        /// <summary>The newest of a predicting client's inputs, the others left out: before the green, and when the race is over. (The answers name the last one played. After
        /// the race that stayed the same for good, and each time the client put what the server's kart had rolled since on top of what its own
        /// had: it shot ahead and was snapped back, at the end of every race; 2026-12-22.)</summary>
        static void TakeLast(Racer r)
        {
            if (r.KinQ.Count == 0)
                return;
            var e = r.KinQ[r.KinQ.Count - 1];
            r.R.KinRaw = e.Raw;
            r.R.KinB = e.B;
            r.KinDid = e.Did;
            r.KinSeq = e.Seq;
            r.KinQ.Clear();
        }

        /// <summary>kart_race.gd:1525-1546 _grid_gas: when did you floor it? (Core's rule with the predicting client's queue
        /// and the feel lab's scripted press.)</summary>
        void GridGas(Racer r)
        {
            var R = Race!;
            double thr;
            if (r.R.Cpu)
                thr = R.GridT < r.R.BotGas ? 1.0 : 0.0;
            else if (R.Clock - r.R.KinT < 0.5)
            {
                TakeLast(r);
                thr = KartRace.CtlFrom(r.R.KinRaw, r.R.KinB, 0).Thr;
            }
            else
            {
                Game.Inputs.TryGetValue(r.R.Pid, out var inp);
                thr = KartRace.CtlFrom(inp.Raw, (int)inp.Held, 0).Thr;
            }
            if (Lab == "kart_feel" && r.LabGas != null)
                thr = R.GridT <= r.LabGas.Value ? 1.0 : 0.0;
            if (thr > 0.5)
            {
                if (r.R.GasT < 0.0)
                    r.R.GasT = R.GridT;
            }
            else
                r.R.GasT = -1.0;
        }

        // ------------------------------------------------------------------ sounds (server -> everyone)

        /// <summary>kart_race.gd:384-390 snd: a 3D one-shot heard by everyone (the host's own window too).</summary>
        public void Snd(string ev, Vec3 pos, double size = 1.0, double pitch = 1.0) 
            => Game.Sfx(ev, pos, size * (ev.StartsWith("kart_fin", StringComparison.Ordinal) ? 1.0 : Items.KartMix.Level), pitch);   // (hits, bangs, crashes: under the same ceiling as the guns)

        /// <summary>kart_race.gd:400-408 snd_to: a 2D one-shot for one racer (lap chime, FINAL LAP); labs count them.</summary>
        public void SndTo(int pid, string ev, double vol = 1.0)
        {
            if (Lab != "")
                Race!.SndLog[ev] = Race.SndLog.Get(ev, 0L) + 1;
            if (pid == Game.Net.MyId)
            {
                if (!Game.Roster.Dedicated)
                    SmuckoDome.Game.Audio.AudioSystem.Ui(ev, vol);
            }
            else if (Game.Roster.Players.Has(pid))
                Game.Sfx(ev, Vec3.Zero, vol, 1.0, pid);
        }

        /// <summary>kart_race.gd:1424-1430 snd_x: a 3D one-shot for everyone but `skip` (the driver whose own client already
        /// played it, predicted).</summary>
        public void SndX(string ev, Vec3 pos, double size = 1.0, double pitch = 1.0, int skip = 0)
        {
            if (!Game.Roster.Dedicated)
                SmuckoDome.Game.Audio.AudioSystem.At(ev, pos, size, pitch);
            var m = new KartSndMsg { Ev = ev, Pos = pos, Size = (float)size, Pitch = (float)pitch };
            Game.Net.ToSome(pid => pid != 1 && pid != skip, m, Delivery.Unreliable);
        }

        /// <summary>kart_race.gd:428-434 sparks: drift sparks / boost flames (visual only), to everyone.</summary>
        public void Sparks(Vec3 pos, int lvl, double size = 1.0, Vec3 right = default)
        {
            var m = new KartSparksMsg { Pos = pos, Lvl = lvl, Size = (float)size, Right = right };
            if (!Game.Roster.Dedicated)
                OnSparks(m);
            Game.Net.ToSome(pid => pid != 1, m, Delivery.Unreliable);
        }
    }
}
