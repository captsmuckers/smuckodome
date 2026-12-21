using System;
using System.Collections.Generic;
using System.Linq;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// scripts/modes/paintball/pb_lab.gd (cards P4-PB-20..23): the dispatch (tick 42-56, run from the first engine hook of
    /// the server tick), the match labs (_match 96-176 with _track_stuck 180-197: bot teams play a whole match), the
    /// mechanic labs' set-up (_mechanic 227-282: two enemies and a mate) and spread / aim / lag / reload / elim /
    /// tramp_&lt;map&gt; / storm / bucket / overtime / fill. Results go to <see cref="LabM"/>; <see cref="LabDone"/> is
    /// lab_report. (hitbox_culdesac checks the van's model mesh, which the Unity port doesn't have; sfx / gunfeel are
    /// the client cards' labs.)
    /// </summary>
    public sealed partial class PaintballMode
    {
        public GdDict<string, object?> LabM => S.LabM;
        public bool LabDone;
        static readonly string[] MatchLabs = { "paintball", "paintball_1v1", "paintball_3v3", "paintball_bots", "paintball_bighead", "paintball_dog", "paintball_net" };
        readonly List<PlayerBody> _labD = new List<PlayerBody>();
        bool _labInit;
        int _ph, _n;
        double _t;
        double _adsT, _crouchT;
        readonly Dictionary<int, (Vec3 Pos, double T)> _trk = new Dictionary<int, (Vec3, double)>();
        readonly Dictionary<string, List<double>> _acc = new Dictionary<string, List<double>>();

        void LabReport() => LabDone = true;

        /// <summary>pb_lab.gd:27-30 quiet: mechanic labs run without problems and without a round end.</summary>
        public bool Quiet() => Lab.StartsWith("paintball", StringComparison.Ordinal) && !IsMatchLab() && Lab != "paintball_overtime";

        bool IsMatchLab() => Array.IndexOf(MatchLabs, Lab) >= 0 || Lab.StartsWith("paintball_map_", StringComparison.Ordinal);

        double L(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;
        long Li(string k) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        /// <summary>pb_lab.gd:42-56 tick.</summary>
        void LabTick(double dt)
        {
            if (LabDone || !Lab.StartsWith("paintball", StringComparison.Ordinal) || Lab == "paintball_settings")
                return;
            if (Lab == "paintball_fill")
            {
                LabFill(dt);
                return;
            }
            if (IsMatchLab())
                LabMatch(dt);
            else
                LabMechanic(dt);
        }

        int PerTeam()
        {
            if (Lab.StartsWith("paintball_map_", StringComparison.Ordinal))
                return Lab.EndsWith("_8v8", StringComparison.Ordinal) ? 8 : Lab.EndsWith("_6v6", StringComparison.Ordinal) ? 6 : 4;
            switch (Lab)
            {
                case "paintball": case "paintball_net": return 6;
                case "paintball_1v1": case "paintball_bighead": return 1;
                case "paintball_bots": return 4;
            }
            return 3;
        }

        /// <summary>pb_lab.gd:71-88 _spawn_dummies: pids 900+, alternating teams unless teamOfK says.</summary>
        List<PlayerBody> SpawnDummies(int per, Func<int, int>? teamOfK = null)
        {
            var o = new List<PlayerBody>();
            var me = PlayerOf(1);
            Teams[1] = 0;
            if (me != null)
                me.Team = 0;
            for (int k = 0; k < per * 2 - 1; k++)
            {
                int pid = 900 + k;
                int t = teamOfK != null ? teamOfK(k) : (k % 2 == 0 ? 1 : 0);
                Teams[pid] = t;
                var d = SpawnBot(pid, SpawnPoint(pid, k), GdFormat.F("D%d", (long)k), new Rgba(0.5f, 0.5f, 0.5f), t);
                R.Fresh(S, pid);
                if (d != null)
                    o.Add(d);
            }
            return o;
        }

        static long Sum(GdDict<int, long> d) { long s = 0; foreach (var kv in d) s += kv.Value; return s; }

        // ================================================================== whole matches with bot teams

        /// <summary>pb_lab.gd:96-176 _match.</summary>
        void LabMatch(double dt)
        {
            if (!_labInit)
            {
                _labInit = true;
                _labD.AddRange(SpawnDummies(PerTeam()));
                LabM["players"] = (long)(PerTeam() * 2);
            }
            var all = new List<PlayerBody>(_labD);
            var host = PlayerOf(1);
            if (host != null)
                all.Add(host);
            foreach (var p in all)
            {
                if (!p.Valid)
                    continue;
                int pid = p.PeerId;
                var inp = PbBots.Think(this, p, dt);
                int b = (int)inp.Held;
                if (!IsOut(pid))
                {
                    if ((b & 4) != 0) _adsT += dt;
                    if ((b & 256) != 0) _crouchT += dt;
                }
                if (Lab == "paintball_bighead" && pid == 1 && S.BigHeads == 0 && S.Crates.Count > 0 && !S.Crates[0].Dead)
                {
                    var tc = S.Crates[0].Pos - p.Position;
                    inp.Move = new Vec2(tc.X, tc.Z).Normalized();   // host runs for the crate
                    inp.Held = Buttons.Sprint;
                }
                if (Lab == "paintball_bighead" && S.BigHeads == 0 && pid != 1)
                    inp.Held &= ~Buttons.Grab;   // hold fire until the crate is grabbed
                if (Lab == "paintball_dog" && pid == 1 && Dog != null && Dog.Valid)
                {
                    LabM["host_dog_dist_min"] = Math.Min(L("host_dog_dist_min", 99.0), p.Position.DistanceTo(Dog.Position));
                    if (!IsOut(1))
                    {
                        var td = Dog.Position + Vec3.UnitY * 0.1f - (p.Position + Vec3.UnitY * 0.55f);
                        inp.Aim = td.Normalized();   // host hunts Biscuit
                        inp.Move = new Vec2(td.X, td.Z).Normalized() * (td.Length() < 6.0f ? 0f : 1f);
                        inp.Held = Buttons.Grab | Buttons.Slap;
                        Ps(1).Hp = 100.0;   // (nobody shoots the dog catcher in this lab)
                    }
                }
                Game.Inputs[pid] = inp;
                TrackStuck(p, inp);
            }
            LabM["shots"] = (long)S.ShotsFired;
            LabM["hits"] = (long)S.HitsLanded;
            LabM["outs"] = Sum(S.OutsBy);
            LabM["points"] = GdFormat.F("[%d, %d]", (long)S.Points[0], (long)S.Points[1]);
            LabM["t"] = GdMath.Snapped(S.Clock, 0.1);
            double cap = Math.Max(170.0, (RoundTime() + 5.0) * 5.0 + 10.0);
            if (S.Winner >= 0 || S.Clock > cap)
            {
                LabM["winner"] = (long)S.Winner;
                LabM["reloads"] = (long)S.Reloads;
                LabM["heads"] = Sum(S.Heads);
                LabM["ads_s"] = GdMath.Snapped(_adsT, 0.1);
                LabM["crouch_s"] = GdMath.Snapped(_crouchT, 0.1);
                LabM["cover_moves"] = Li("_cover_moves");
                LabM["slides"] = Sum(S.Dives);
                LabM["balloon_hits"] = Sum(S.BalloonHits);
                LabM["balloon_splats"] = (long)BalloonSplats;
                LabM["big_heads"] = (long)S.BigHeads;
                LabM["big_head_hits"] = (long)BigHeadHits;
                LabM["dog_steals"] = Sum(S.DogVictims);
                LabM["dog_hits_last"] = (long)DogHits;
                LabM["dog_sent_inside"] = Sum(S.DogCatchers);
                // Bytes per second per client: this mode's own messages + the HUD dictionary (5 Hz; Godot's var_to_bytes
                // of ["_c_hud", hud()] is ~180 bytes here)
                double hudB = (180.0 + 8.0) * 5.0;
                LabM["bps_per_client"] = GdMath.Snapped(S.NetBytes / Math.Max(S.Clock, 0.1) + hudB, 1.0);
                int nRounds = LabM.TryGetValue("rounds", out var rr) && rr is List<object?> rl ? rl.Count : 0;
                LabM["n_rounds"] = (long)nRounds;
                bool ok = (S.Winner == 0 || S.Winner == 1) && S.HitsLanded > 0 && nRounds >= 2;
                switch (Lab)
                {
                    case "paintball_dog":
                        bool dogOk = Li("dog_sent_inside") >= 1 && L("min_gap_same_player", 999.0) >= R.DogImmune;
                        LabM["dog_ok"] = dogOk;
                        ok = ok && dogOk;
                        break;
                    case "paintball_bighead":
                        ok = ok && S.BigHeads >= 1;
                        break;
                    case "paintball_bots":
                        ok = ok && S.Reloads >= 3 && Li("cover_moves") >= 1 && _adsT > 2.0;
                        break;
                    case "paintball_net":
                        ok = L("bps_per_client") < 4000.0 && S.HitsLanded > 0;
                        break;
                }
                if (Lab.StartsWith("paintball_map_", StringComparison.Ordinal))
                {
                    // A whole match on this map: it ends normally, the bots get to cover, nobody stays stuck.
                    LabM["map"] = MapId;
                    LabM["cover_reached"] = Li("_cover_reached");
                    LabM["unsticks"] = Li("_unsticks");
                    LabM["max_stuck_s"] = GdMath.Snapped(L("_max_stuck"), 0.1);
                    LabM["nav"] = (long)S.Map!.Nav.Count;
                    ok = S.Winner >= 0 && S.Clock <= (RoundTime() + 5.0) * 5.0 + 10.0 && S.HitsLanded > 0 && S.OutsBy.Count > 0
                        && nRounds >= 2 && Li("cover_reached") >= 2 && L("max_stuck_s") < 8.0;
                }
                LabM["ok"] = ok;
                foreach (var k in new[] { "_cover_reached", "_unsticks", "_max_stuck", "_cover_moves" })
                    LabM.Remove(k);
                LabReport();
            }
        }

        /// <summary>pb_lab.gd:180-197 _track_stuck: a living bot that wants to go somewhere (no enemy in sight) but stays
        /// within 1.5 m of the same spot. Keeps the longest.</summary>
        void TrackStuck(PlayerBody p, InputFrame inp)
        {
            var pos = p.Position;
            var e = _trk.TryGetValue(p.PeerId, out var x) ? x : (pos, S.Clock);
            bool fighting = BotMem.TryGetValue(p.PeerId, out var mem) && mem.Seen > 0.0;
            bool wants = inp.Move.Length() > 0.5f && !fighting && !IsOut(p.PeerId) && S.Pause <= 0.0;
            if (!wants || pos.DistanceTo(e.Item1) > 1.5f)
                e = (pos, S.Clock);
            else
            {
                double st = S.Clock - e.Item2;
                if (st > L("_max_stuck"))
                {
                    LabM["_max_stuck"] = st;
                    LabM["stuck_at"] = GdFormat.F("%.0f,%.1f,%.0f", (double)pos.X, (double)pos.Y, (double)pos.Z);
                }
            }
            _trk[p.PeerId] = e;
        }

        // ================================================================== mechanic labs

        /// <summary>pb_lab.gd:200-204 _host_input.</summary>
        void HostInput(Vec3 aim, int b, Vec3 cam, Vec2 mv = default)
            => Game.Inputs[1] = new InputFrame { Move = mv, Aim = aim.Normalized(), Held = (Buttons)b, CamOrigin = cam, Human = true };

        /// <summary>pb_lab.gd:208-214 _cam_at: the shoulder rig looking at pt (behind, right, a bit up).</summary>
        static (Vec3 Cam, Vec3 Aim) CamAt(PlayerBody p, Vec3 pt, double back = 3.2)
        {
            var eye = p.Position + Vec3.UnitY * 0.9f;
            var f = pt - eye;
            var flat = new Vec3(f.X, 0, f.Z).Normalized();
            var right = flat.Cross(Vec3.UnitY).Normalized();
            var cam = eye - flat * (float)back + right * 0.6f + Vec3.UnitY * 0.2f;
            return (cam, (pt - cam).Normalized());
        }

        static void Place(PlayerBody p, Vec3 pos)
        {
            p.Position = pos;
            p.Velocity = Vec3.Zero;
            p.AngularVelocity = Vec3.Zero;
            p.Rotation = System.Numerics.Quaternion.Identity;
        }

        /// <summary>pb_lab.gd:227-282 _mechanic.</summary>
        void LabMechanic(double dt)
        {
            var host = PlayerOf(1);
            if (host == null || S.RoundN < 1)
                return;
            if (!_labInit)
            {
                _labInit = true;
                _labD.AddRange(SpawnDummies(2, k => k < 2 ? 1 : 0));   // two enemies, one teammate
                S.Contested = true;
            }
            _t += dt;
            switch (Lab)
            {
                case "paintball_spread": LabSpread(host, dt); break;
                case "paintball_aim": LabAim(host, dt); break;
                case "paintball_lag": LabLag(host, dt); break;
                case "paintball_reload": LabReload(host, dt); break;
                case "paintball_elim": LabElim(host, dt); break;
                case "paintball_storm": LabStorm(host, dt); break;
                case "paintball_bucket": LabBucket(host, dt); break;
                case "paintball_overtime": LabOvertime(host, dt); break;
                default:
                    if (Lab.StartsWith("paintball_tramp_", StringComparison.Ordinal))
                        LabTramp(host, dt);
                    else
                        LabMechanicMore(host, dt);
                    break;
            }
        }

        partial void LabMechanicMoreImpl(PlayerBody host, double dt);
        void LabMechanicMore(PlayerBody host, double dt) => LabMechanicMoreImpl(host, dt);

        /// <summary>pb_lab.gd:440-447 _hold_dummies.</summary>
        void HoldDummies(Vec3?[] spots)
        {
            for (int i = 0; i < _labD.Count; i++)
            {
                var d = _labD[i];
                if (!d.Valid)
                    continue;
                if (i < spots.Length && spots[i] is Vec3 sp)
                    Place(d, sp);
                Game.Inputs[d.PeerId] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            }
        }

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);

        /// <summary>pb_lab.gd:451-508 _lab_spread: single shots at the shed for hip, ADS, crouched and moving.</summary>
        void LabSpread(PlayerBody host, double dt)
        {
            var wall = V(0, 1.2, -7.4);   // the shed's front
            HoldDummies(new Vec3?[] { V(-12, 1.0, 10), V(12, 1.0, 10), V(-10, 1.0, -11) });
            var modes = new[] { "hip", "ads", "crouch", "move" };
            if (_ph >= modes.Length)
            {
                LabM["ok"] = L("ads") < L("hip") * 0.45 && L("crouch") < L("hip") && L("move") > L("hip");
                LabReport();
                return;
            }
            string mode = modes[_ph];
            var pos = V(0, 1.0, 6.0);
            if (mode != "move")
                Place(host, pos);
            else if (_n == 0 && _t < 0.1)
                Place(host, V(-3, 1.0, 6.0));
            var ca = CamAt(host, wall);
            int b = 0;
            var mv = Vec2.Zero;
            if (mode == "ads") b |= 4;
            if (mode == "crouch") b |= 256;
            if (mode == "move") mv = new Vec2(GdMath.FMod(_t, 4.0) < 2.0 ? 1 : -1, 0);
            var s = Ps(1);
            s.Mag = 20;
            s.Res = 60;
            s.Bloom = 0.0;
            bool fireNow = _t > 0.6 && GdMath.FMod(_t, 0.35) < dt;
            if (fireNow)
            {
                b |= 2;
                LabEnds = new List<Vec3>();
            }
            HostInput(ca.Aim, b, ca.Cam, mv);
            // Read back last tick's splat
            if (LabEnds != null && LabEnds.Count > 0 && !fireNow)
            {
                var e = LabEnds[0];
                LabEnds = new List<Vec3>();
                double ang = GdMath.RadToDeg((e - ca.Cam).AngleTo(ca.Aim));
                if (!_acc.TryGetValue(mode, out var acc))
                    _acc[mode] = acc = new List<double>();
                acc.Add(ang);
                _n++;
            }
            if (_n >= 24)
            {
                var acc = _acc[mode];
                LabM[mode] = GdMath.Snapped(acc.Sum() / acc.Count, 0.01);
                LabM[mode + "_max"] = GdMath.Snapped(acc.Max(), 0.01);
                _ph++;
                _n = 0;
                _t = 0.0;
            }
        }

        /// <summary>pb_lab.gd:513-556 _lab_aim: ADS shots at a dummy 18 m away land; a splat lands on the crosshair point.</summary>
        void LabAim(PlayerBody host, double dt)
        {
            var target = _labD[0];
            Place(host, V(0, 1.0, 9.5));
            HoldDummies(new Vec3?[] { _ph == 0 ? V(0.6, 1.0, -5.6) : V(12, 1.0, 10), V(-12, 1.0, 10), V(-10, 1.0, -11) });
            var s = Ps(1);
            s.Mag = 20;
            s.Bloom = 0.0;
            foreach (var d in _labD)
                Ps(d.PeerId).Hp = 100.0;
            if (_ph == 0)
            {
                var pt = target.Position + Vec3.UnitY * 0.1f;
                var ca = CamAt(host, pt);
                bool fire = _t > 0.5 && GdMath.FMod(_t, 0.3) < dt;
                HostInput(ca.Aim, 4 | (fire ? 2 : 0), ca.Cam);
                if (fire) _n++;
                LabM["dist"] = GdMath.Snapped(host.Position.DistanceTo(target.Position), 0.1);
                if (_n >= 12 && _t > 4.5)
                {
                    LabM["body_hits"] = (long)S.HitsLanded;
                    _ph = 1;
                    _t = 0.0;
                    _n = 0;
                }
            }
            else
            {
                var pt = V(1.1, 1.6, -7.5);   // on the shed's front wall
                var ca = CamAt(host, pt);
                var xh = Game.Physics.Ray(ca.Cam, ca.Cam + ca.Aim * 200f, 1u, PlayerEids()) is RayHit h ? h.Position : ca.Cam + ca.Aim * 200f;
                bool fire = _t > 0.5 && _n == 0;
                if (fire)
                {
                    LabEnds = new List<Vec3>();
                    _n = 1;
                    LabM["xh"] = GdFormat.F("(%.2f, %.2f, %.2f)", (double)xh.X, (double)xh.Y, (double)xh.Z);
                    _xh = xh;
                }
                HostInput(ca.Aim, 4 | (fire ? 2 : 0), ca.Cam);
                if (_t > 1.0)
                {
                    double off = LabEnds != null && LabEnds.Count > 0 ? LabEnds[0].DistanceTo(_xh) : 99.0;
                    LabM["wall_off_m"] = GdMath.Snapped(off, 0.01);
                    LabM["ok"] = Li("body_hits") >= 11 && off < 0.25;
                    LabReport();
                }
            }
        }

        Vec3 _xh;

        /// <summary>pb_lab.gd:561-604 _lab_lag: a runner at 6 m/s, a 150 ms round trip, aimed where the host SAW it.</summary>
        void LabLag(PlayerBody host, double dt)
        {
            var runner = _labD[0];
            LabRttMs[1] = 150.0;
            Place(host, V(-6, 1.0, 9));
            HoldDummies(new Vec3?[] { null, V(-12, 1.0, -11), V(-10, 1.0, -11) });
            Ps(runner.PeerId).Hp = 100.0;
            // the runner sweeps x = -8..8 along z = -1
            double x = -8.0 + GdMath.FMod(_t * 6.0, 16.0);
            runner.Position = V(x, 1.0, -1.0);
            runner.Velocity = V(6, 0, 0);
            runner.AngularVelocity = Vec3.Zero;
            runner.Rotation = System.Numerics.Quaternion.Identity;
            var seen = S.Hist.Has(runner.PeerId) ? Guns.HistAt(S.Hist[runner.PeerId], S.Clock - Guns.RewindFor(150.0)) : null;
            var pt = (seen != null ? seen.Pos : runner.Position) + Vec3.UnitY * 0.1f;
            var ca = CamAt(host, pt);
            var s = Ps(1);
            s.Mag = 20;
            s.Bloom = 0.0;
            LagComp = _ph == 0;
            bool live = Math.Abs(x) < 6.0 && _t > 0.6;
            bool fire = live && GdMath.FMod(_t, 0.25) < dt;
            HostInput(ca.Aim, 4 | (fire ? 2 : 0), ca.Cam);
            if (fire) _n++;
            LabM["_hits_" + _ph] = (long)(S.HitsLanded - Li("_base_" + _ph));
            if (_n >= 10)
            {
                if (_ph == 0)
                {
                    _ph = 1;
                    _n = 0;
                    LabM["_base_1"] = (long)S.HitsLanded;
                }
                else
                {
                    LabM["hits_comp"] = Li("_hits_0");
                    LabM["hits_nocomp"] = Li("_hits_1");
                    LabM["rewind_ms"] = (long)(Guns.RewindFor(150.0) * 1000.0);
                    LabM["ok"] = Li("hits_comp") >= 8 && Li("hits_nocomp") <= 1;
                    LabReport();
                }
            }
        }

        string Pair(int a, int b) => GdFormat.F("[%d, %d]", (long)a, (long)b);

        /// <summary>pb_lab.gd:605-678 _lab_reload: mag / reserve through firing, R, an auto reload, dry, the bucket, a jug.</summary>
        void LabReload(PlayerBody host, double dt)
        {
            HoldDummies(new Vec3?[] { V(12, 1.0, 10), V(12, 1.0, -10), V(-10, 1.0, -11) });
            var s = Ps(1);
            var wd = Guns.W("marker");
            double t = _t;
            var aim = V(0, -0.1, -1).Normalized();
            var cam = host.Position + V(0.6, 1.1, 3.0);
            int b = 0;
            void Step(int next) { _ph = next; _t = 0.0; }
            switch (_ph)
            {
                case 0:   // away from base: fire 5
                    Place(host, V(-6, 1.0, -1));
                    if (t > 0.3 && t < 0.3 + 4.5 * wd.Cd)
                        b = 2;
                    if (t > 1.5)
                    {
                        LabM["after5"] = Pair(s.Mag, s.Res);
                        Step(1);
                    }
                    break;
                case 1:   // R: reload from the reserve
                    b = t < 0.1 ? 128 : 0;
                    if (t > 0.3 && t < 1.2)
                        LabM["reloading"] = (!LabM.TryGetValue("reloading", out var rv) || (bool)rv!) && s.Rl > 0.0;
                    if (t > wd.Reload + 0.4)
                    {
                        LabM["after_reload"] = Pair(s.Mag, s.Res);
                        Step(2);
                    }
                    break;
                case 2:   // hold the trigger: the magazine runs dry, it reloads itself
                    b = t < 3.0 ? 2 : 0;
                    if (t > 3.0 + wd.Reload + 0.3)
                    {
                        LabM["after_auto"] = Pair(s.Mag, s.Res);
                        LabM["client_state"] = C.St.Has(1) ? Pair(C.St[1].Mag, C.St[1].Res) : Pair(-1, -1);
                        Step(3);
                    }
                    break;
                case 3:   // dry: no reserve, empty magazine: nothing fires
                    if (t < 0.05)
                    {
                        s.Mag = 0;
                        s.Res = 0;
                    }
                    b = 2;
                    if (t > 1.0)
                    {
                        LabM["dry"] = Pair(s.Mag, s.Res);
                        LabM["dry_shots"] = (long)S.ShotsFired;
                        Step(4);
                    }
                    break;
                case 4:   // the base bucket refills the reserve: aim at it, hold LMB (a world button)
                {
                    var bk = S.Map!.Buckets[0];
                    var tb = S.Map.Bases[0] - bk;
                    tb.Y = 0f;
                    var stand = bk + tb.Normalized() * 1.3f + V(0, 1.0, 0);
                    Place(host, stand);
                    aim = (bk + Vec3.UnitY * 0.68f - (stand + Vec3.UnitY * 0.55f)).Normalized();
                    cam = stand + Vec3.UnitY * 0.55f - aim * 2.5f + Vec3.UnitY * 0.4f;
                    Gs.Buttons?.AimAt(1, "m|bucket0");
                    b = t > 0.15 ? 2 : 0;   // (a fresh press: the one held from the dry step isn't the bucket's)
                    if (t > 2.5)
                    {
                        Gs.Buttons?.AimAt(1, "");
                        LabM["at_base"] = Pair(s.Mag, s.Res);
                        LabM["_at_base_res"] = (long)s.Res;
                        Step(5);
                    }
                    break;
                }
                case 5:   // a paint jug fills it all the way
                {
                    if (t < 0.05)
                        s.Res = 3;
                    EntityBase? jug = null;
                    foreach (var pk in S.Pickups)
                        if (pk.Kind == "jug" && pk.Ent != null && EntOf(pk.Ent.Eid) is EntityBase je)
                            jug = je;
                    if (jug != null && t > 0.2 && t < 0.4)
                        Place(host, jug.Position + V(0, 0.3, 0));
                    if (t > 1.0)
                    {
                        LabM["after_jug"] = Pair(s.Mag, s.Res);
                        LabM["ok"] = (string)LabM["after5"]! == "[15, 60]" && (string)LabM["after_reload"]! == "[20, 55]"
                            && (string)LabM["after_auto"]! == "[20, 35]" && LabM.TryGetValue("reloading", out var rl) && rl is bool rb && rb
                            && (string)LabM["dry"]! == "[0, 0]" && Li("_at_base_res") > 20 && s.Res == 60
                            && (string)LabM["client_state"]! == (string)LabM["after_auto"]!;
                        LabReport();
                    }
                    break;
                }
            }
            HostInput(aim, b, cam);
        }

        /// <summary>pb_lab.gd:682-731 _lab_elim: 20 a body shot (5 to go out), a headshot does more, the deck, the feed, regen.</summary>
        void LabElim(PlayerBody host, double dt)
        {
            var e1 = _labD[0];
            var e2 = _labD[1];
            Place(host, V(-4, 1.0, 6));
            double t = _t;
            if (_ph == 0)
                HoldDummies(new Vec3?[] { V(4, 1.0, 6), V(4, 1.0, 2), V(-12, 1.0, -11) });
            else
                HoldDummies(new Vec3?[] { null, V(4, 1.0, 2), V(-12, 1.0, -11) });
            var s = Ps(1);
            s.Mag = 20;
            s.Bloom = 0.0;
            switch (_ph)
            {
                case 0:   // five body shots on e1
                {
                    var ca = CamAt(host, e1.Position);
                    bool fire = t > 0.4 && GdMath.FMod(t, 0.3) < dt && _n < 5;
                    HostInput(ca.Aim, 4 | (fire ? 2 : 0), ca.Cam);
                    if (fire) _n++;
                    if (!_acc.TryGetValue("hp", out var hp))
                        _acc["hp"] = hp = new List<double>();
                    double cur = GdMath.RoundI(Ps(e1.PeerId).Hp);
                    if (hp.Count == 0 || hp[hp.Count - 1] != cur)
                        hp.Add(cur);
                    if (t > 2.4)
                    {
                        LabM["hp_steps"] = "[" + string.Join(", ", hp.Select(v => ((long)v).ToString())) + "]";
                        LabM["e1_out"] = IsOut(e1.PeerId);
                        LabM["feed"] = (long)Feed.Count;
                        _ph = 1;
                        _t = 0.0;
                        _n = 0;
                    }
                    break;
                }
                case 1:   // a headshot on e2
                {
                    var ca = CamAt(host, e2.Position + Vec3.UnitY * 0.68f);
                    bool fire = t > 0.4 && _n == 0;
                    HostInput(ca.Aim, 4 | (fire ? 2 : 0), ca.Cam);
                    if (fire) _n = 1;
                    if (t > 0.8)
                    {
                        LabM["head_hp"] = GdMath.RoundI(Ps(e2.PeerId).Hp);
                        LabM["heads"] = S.Heads.Get(1, 0);
                        _ph = 2;
                        _t = 0.0;
                    }
                    break;
                }
                case 2:   // wait: e2's paint health comes back; e1 is on the deck by now
                    HostInput(V(0, -0.2, -1), 0, host.Position + V(0.6, 1.1, 3.0));
                    if (t > R.RegenDelay + 2.0)
                    {
                        LabM["regen_hp"] = GdMath.RoundI(Ps(e2.PeerId).Hp);
                        LabM["e1_on_deck"] = Math.Abs(e1.Position.Z) > S.Map!.DeckZ - 1.5;
                        LabM["ok"] = (string)LabM["hp_steps"]! == "[100, 80, 60, 40, 20, 0]" && (bool)LabM["e1_out"]! && Li("feed") >= 1
                            && Li("head_hp") <= 100 - 30 && Li("heads") == 1 && Li("regen_hp") > Li("head_hp") + 15 && (bool)LabM["e1_on_deck"]!;
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>pb_lab.gd:839-903 _lab_tramp: every trampoline, bounced off in 12 directions at two speeds and in place:
        /// never knocked down, never out of the arena cage, never at rest on a roof.</summary>
        void LabTramp(PlayerBody host, double dt)
        {
            HoldDummies(new Vec3?[] { V(0, 1.0, -2.0), V(2, 1.0, -2.0), V(-2, 1.0, -2.0) });
            var m = S.Map!;
            var tramps = m.Tramps;
            var cr = Map!.CageRect;
            var rect = cr.width > 0f && cr.height > 0f ? cr : new UnityEngine.Rect(-m.Half.X, -m.Half.Y, m.Half.X * 2f, m.Half.Y * 2f);
            if (tramps.Count == 0)
            {
                LabM["tramps"] = 0L;
                LabM["ok"] = false;
                LabM["why"] = "no trampolines on this map: don't list a tramp lab for it";
                LabReport();
                return;
            }
            int per = 12 * 2 + 1;
            int i = _n;
            if (i >= tramps.Count * per)
            {
                LabM["tramps"] = (long)tramps.Count;
                LabM["trials"] = (long)i;
                LabM["cage"] = GdFormat.F("[%.1f, %.1f, %.1f, %.1f]", (double)rect.xMin, (double)rect.yMin, (double)rect.xMax, (double)rect.yMax);
                LabM["bounces"] = (long)TrampBounces;
                LabM["ok"] = Li("outs") == 0 && Li("knocks") == 0 && L("min_up", 1.0) > 0.5 && Li("fell") == 0 && Li("high") == 0
                    && TrampBounces >= i && L("max_y") > 4.0;
                LabReport();
                return;
            }
            var tp = tramps[i / per];
            int k = i % per;
            bool still = k == per - 1;
            double a = Math.PI * 2.0 * (k % 12) / 12.0;
            var dir = V(Math.Cos(a), 0, Math.Sin(a));
            double spd = still ? 0.0 : (k < 12 ? 8.0 : 12.0);
            double t = _t;
            if (t < dt * 1.5)
            {
                Place(host, tp + V(0, m.TrampTop + 0.85 + 0.25, 0) - dir * (still ? 0f : 0.6f));
                host.Velocity = dir * (float)spd + V(0, -1.0, 0);
                host.LastV = host.Velocity;
                host.Knocked = 0.0;
                _tOut = false;
            }
            var mv = still ? Vec2.Zero : new Vec2(dir.X, dir.Z);
            HostInput(dir + V(0, -0.1, 0), still ? 0 : 16, host.Position - dir * 3.0f + Vec3.UnitY * 1.5f, mv);
            var pos = host.Position;
            LabM["max_y"] = Math.Max(L("max_y"), pos.Y);
            double upd = host.Up.Dot(Vec3.UnitY);
            if (upd < L("min_up", 1.0) && pos.Y > 1.7 && spd < 10.0)
            {
                LabM["min_up"] = upd;
                LabM["min_up_at"] = GdFormat.F("%d:%.1f,%.1f,%.1f t%.1f", (long)i, (double)pos.X, (double)pos.Y, (double)pos.Z, t);
            }
            if (host.Knocked > 0.0 && !_tKn)
            {
                _tKn = true;
                LabM["knocks"] = Li("knocks") + 1;
                LabM["knock_at"] = GdFormat.F("%d:%.0f,%.1f,%.0f", (long)i, (double)pos.X, (double)pos.Y, (double)pos.Z);
            }
            var g = new UnityEngine.Rect(rect.xMin - 0.4f, rect.yMin - 0.4f, rect.width + 0.8f, rect.height + 0.8f);
            if (!g.Contains(new UnityEngine.Vector2(pos.X, pos.Z)) && !_tOut)
            {
                _tOut = true;
                LabM["outs"] = Li("outs") + 1;
                LabM["out_at"] = GdFormat.F("%d:%.1f,%.1f,%.1f", (long)i, (double)pos.X, (double)pos.Y, (double)pos.Z);
            }
            if (pos.Y < KillY + 1.0)
                LabM["fell"] = Li("fell") + 1;
            if (t > (still ? 4.0 : 3.2))
            {
                if (pos.Y > 4.4 && Math.Abs(host.Velocity.Y) < 0.5f)
                {
                    LabM["high"] = Li("high") + 1;   // came to rest up high: a roof (upper floors are at 3 m)
                    LabM["high_at"] = GdFormat.F("%d:%.1f,%.1f,%.1f", (long)i, (double)pos.X, (double)pos.Y, (double)pos.Z);
                }
                _n = i + 1;
                _t = 0.0;
                _tKn = false;
            }
        }

        bool _tOut, _tKn;
        long _stormKn;
        double _maxShove;

        /// <summary>pb_lab.gd:909-961 _lab_storm: four players stand still for 150 s of storm.</summary>
        void LabStorm(PlayerBody host, double dt)
        {
            var spots = new[] { V(-8, 1.0, 4), V(8, 1.0, -4), V(0, 1.0, 8), V(-9, 1.0, -7) };
            var all = new List<PlayerBody> { host };
            all.AddRange(_labD);
            double t = _t;
            if (t < dt * 1.5)
                S.BoltT = 1.0;
            SyncIn();
            PaintballProblems.TickStorm(S, dt, Game.Rng);
            FlushOut();
            for (int k = 0; k < all.Count; k++)
            {
                var q = all[k];
                if (!q.Valid)
                    continue;
                if (GdMath.FMod(t, 1.0) < dt)
                    Place(q, spots[k]);   // back to the spot once a second (the shove moves them in between)
                Game.Inputs[q.PeerId] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
                _stormKn += q.Knocked > 0.0 ? 1 : 0;
                _maxShove = Math.Max(_maxShove, new Vec2(q.Velocity.X, q.Velocity.Z).Length());
            }
            if (t < 150.0)
                return;
            // Read the log: [clock, aimed pid, [struck pids]]
            int lastAimed = 0, twice = 0, aimed = 0, struckN = 0;
            var gaps = new Dictionary<int, double>();
            double minGap = 999.0;
            foreach (var e in S.BoltLog)
            {
                int who = Convert.ToInt32(e[1]);
                if (who != 0)
                {
                    aimed++;
                    if (who == lastAimed)
                        twice++;
                    lastAimed = who;
                }
                var evs = new List<int>();
                if (e.Count > 2 && e[2] is List<object?> hit)
                    foreach (var h in hit) evs.Add(Convert.ToInt32(h));
                if (who != 0 && !evs.Contains(who))
                    evs.Add(who);
                foreach (int pid in evs)
                {
                    struckN++;
                    if (gaps.TryGetValue(pid, out var g0))
                        minGap = Math.Min(minGap, Convert.ToDouble(e[0]) - g0);
                    gaps[pid] = Convert.ToDouble(e[0]);
                }
            }
            LabM["strikes"] = (long)S.BoltLog.Count;
            LabM["aimed"] = (long)aimed;
            LabM["aimed_twice_in_a_row"] = (long)twice;
            LabM["player_events"] = (long)struckN;
            LabM["min_gap_s"] = GdMath.Snapped(minGap, 0.1);
            LabM["warn_s"] = R.BoltWarn;
            LabM["knocked_ticks"] = _stormKn;
            LabM["max_shove"] = GdMath.Snapped(_maxShove, 0.01);
            LabM["ok"] = S.BoltLog.Count >= 20 && twice == 0 && minGap >= R.BoltPlayerCd - 2.6 - 0.05 && aimed <= S.BoltLog.Count * 0.6
                && _stormKn == 0 && _maxShove > 2.0 && R.BoltWarn >= 2.2 && struckN >= 4;
            LabReport();
        }

        /// <summary>pb_lab.gd:966-1027 _lab_bucket: the base bucket is a world button (hold LMB: the reserve refills, no shot).</summary>
        void LabBucket(PlayerBody host, double dt)
        {
            HoldDummies(new Vec3?[] { V(12, 1.0, 10), V(12, 1.0, -10), V(-10, 1.0, -11) });
            var s = Ps(1);
            double t = _t;
            var m = S.Map!;
            var bk = m.Buckets[0];
            var toBase = m.Bases[0] - bk;
            toBase.Y = 0f;
            var stand = bk + toBase.Normalized() * 1.3f + V(0, 1.0, 0);
            var eye = stand + Vec3.UnitY * 0.55f;
            var aim = (bk + Vec3.UnitY * 0.68f - eye).Normalized();
            var cam = eye - aim * 2.5f + Vec3.UnitY * 0.4f;
            var B = Gs.Buttons!;
            int b = 0;
            switch (_ph)
            {
                case 0:   // standing in the base, not aiming at the bucket: no refill (no zone)
                    Place(host, m.Bases[0] + V(0, 1.0, 0));
                    if (t < 0.05)
                    {
                        s.Mag = 20;
                        s.Res = 5;
                    }
                    B.AimAt(1, "");
                    if (t > 2.0)
                    {
                        LabM["zone_res"] = (long)s.Res;
                        _ph = 1;
                        _t = 0.0;
                    }
                    break;
                case 1:   // aim at our bucket, hold LMB
                    Place(host, stand);
                    B.AimAt(1, "m|bucket0");
                    if (t < 0.05)
                        LabM["_shots"] = (long)S.ShotsFired;
                    b = 2;
                    if (t > 0.6 && !LabM.Has("res_mid"))
                        LabM["res_mid"] = (long)s.Res;
                    if (t > 2.5)
                    {
                        LabM["res_full"] = (long)s.Res;
                        LabM["shots_while_dunking"] = S.ShotsFired - Li("_shots");
                        LabM["holds"] = (long)S.BucketFills;
                        _ph = 2;
                        _t = 0.0;
                    }
                    break;
                case 2:   // let go; full now: a press is refused
                    Place(host, stand);
                    B.AimAt(1, "m|bucket0");
                    b = t > 0.3 && t < 0.5 ? 2 : 0;
                    if (t > 0.4 && !LabM.Has("refused_full"))
                        LabM["refused_full"] = B.Press(1, "m", "bucket0");   // (what a click's RPC does)
                    if (t > 0.8)
                    {
                        _ph = 3;
                        _t = 0.0;
                    }
                    break;
                case 3:   // the other team's bucket: refused
                {
                    var bk1 = m.Buckets[1];
                    var tb1 = m.Bases[1] - bk1;
                    tb1.Y = 0f;
                    var st1 = bk1 + tb1.Normalized() * 1.3f + V(0, 1.0, 0);
                    Place(host, st1);
                    aim = (bk1 + Vec3.UnitY * 0.68f - (st1 + Vec3.UnitY * 0.55f)).Normalized();
                    cam = st1 + Vec3.UnitY * 0.55f - aim * 2.5f + Vec3.UnitY * 0.4f;
                    if (t < 0.05)
                        s.Res = 5;
                    B.AimAt(1, "m|bucket1");
                    b = t > 0.3 ? 2 : 0;
                    if (t > 0.4 && !LabM.Has("refused_team"))
                        LabM["refused_team"] = B.Press(1, "m", "bucket1");
                    if (t > 1.2)
                    {
                        LabM["res_enemy"] = (long)s.Res;
                        LabM["ok"] = Li("zone_res") == 5 && Li("res_mid") > 5 && Li("res_mid") < 60 && Li("res_full") == 60
                            && Li("shots_while_dunking") == 0 && (string)LabM["refused_full"]! == "disabled" && (string)LabM["refused_team"]! == "team"
                            && Li("res_enemy") == 5;
                        LabReport();
                    }
                    break;
                }
            }
            HostInput(aim, b, cam);
        }

        /// <summary>pb_lab.gd:1037-1072 _lab_overtime: a 1v1 where nobody shoots; the drip ends it inside OT_MAX.</summary>
        void LabOvertime(PlayerBody host, double dt)
        {
            var far = new[] { V(10, 1.0, 8), V(12, 1.0, -8), V(-12, 1.0, -9) };
            if (S.RoundN >= 1 && S.Pause <= 0.0 && !LabM.Has("_hit"))
            {
                LabM["_hit"] = true;
                SyncIn();
                R.Damage(S, S.Bodies[_labD[0].PeerId], S.Bodies[1], 10.0, V(1, 0, 0), false, Guns.W("marker"), Game.Rng);   // 10 damage dealt by RED
                FlushOut();
            }
            if (!LabM.Has("rounds_seen") && S.Pause <= 0.0)
            {
                Place(host, V(-10, 1.0, 0));
                for (int i = 0; i < _labD.Count; i++)
                    if (_labD[i].Valid && !IsOut(_labD[i].PeerId))
                    {
                        Place(_labD[i], far[i]);
                        Game.Inputs[_labD[i].PeerId] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
                    }
                HostInput(V(0, -0.3, -1).Normalized(), 0, host.Position + V(0.6, 1.1, 3.0));
            }
            if (S.Overtime && !LabM.Has("ot_at"))
            {
                LabM["ot_at"] = GdMath.Snapped(S.RoundT, 0.1);
                LabM["hud_ot"] = (long)R.Hud(S).Pb[11];
            }
            if (S.Overtime)
                LabM["ot_regen"] = (LabM.TryGetValue("ot_regen", out var orv) && orv is bool ob && ob) || Ps(1).Regen;
            if (S.RoundWinner >= 0 || (S.Pause > 0.0 && S.RoundN >= 1 && LabM.Has("ot_at")))
            {
                LabM["rounds_seen"] = true;
                LabM["round_winner"] = (long)S.RoundWinner;
                LabM["ot_len"] = S.Overtime ? GdMath.Snapped(S.OtT, 0.1) : GdMath.Snapped(S.RoundT - L("ot_at"), 0.1);
                // The card's numbers come from the constants (overtime length, regen delay)
                string card = MetaTable.Card.Tip + " " + string.Join(" ", MetaTable.Card.How);
                LabM["card_numbers"] = card.Contains(GdFormat.F("%d s", (long)R.OtMax)) && card.Contains(GdFormat.F("%s s", R.RegenDelay));
                LabM["ok"] = LabM.Has("ot_at") && Li("hud_ot") == 1 && S.RoundWinner == 0 && L("ot_len") <= R.OtMax + 0.5
                    && !(LabM.TryGetValue("ot_regen", out var or2) && or2 is bool ob2 && ob2) && (bool)LabM["card_numbers"]!;
                LabReport();
            }
            if (S.Clock > 120.0 && !LabDone)
            {
                LabM["ok"] = false;
                LabM["why"] = "no end";
                LabReport();
            }
        }

        /// <summary>pb_lab.gd:1076-1091 _lab_fill: alone in a match, a bot fills the other team and plays.</summary>
        void LabFill(double dt)
        {
            var host = PlayerOf(1);
            if (host == null || S.RoundN < 1)
                return;
            _t += dt;
            HostInput(V(0, -0.2, -1).Normalized(), 0, host.Position + V(0.6, 1.1, 3.0));
            if (!LabM.Has("bots"))
            {
                LabM["bots"] = (long)FillBots.Count;
                LabM["bot_team"] = FillBots.Count > 0 ? (long)FillBots[0].Team : -1L;
                LabM["host_team"] = (long)host.Team;
                LabM["contested"] = S.Contested;
            }
            if (_t > 20.0)
            {
                LabM["bot_shots"] = (long)S.ShotsFired;
                LabM["ok"] = Li("bots") == 1 && Li("bot_team") == 1 - Li("host_team") && (bool)LabM["contested"]! && S.ShotsFired > 0;
                LabReport();
            }
        }
    }
}
