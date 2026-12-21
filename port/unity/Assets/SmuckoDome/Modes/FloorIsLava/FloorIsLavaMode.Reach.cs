using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-26 (reach_lab.gd half): lava_pk_reach as written: binary searches, one trial at a time on pieces
    /// built for each trial (z 90 beyond the moves rig), for the rows that set the generator's Core Reach.Best() (the
    /// gate: the brackets round Reach.Measured, 6 halvings); FAIL when a body reaches further than Best() allows (the
    /// tower generator's dead-end proof) or a search finds nothing.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        const double ReachH = 6.0;
        static Vec3 ReachO => Rig + new Vec3(0, 0, 90);
        Transform? _reachRoot;
        int _reachClimb = 20000;

        sealed class Trial
        {
            public Action Setup = null!;
            public Vec3 Start;
            public double Dur;
            public Func<double, Dictionary<string, double>, PlayerBody, (Vec2, int)> Input = null!;
            public Func<Dictionary<string, double>, PlayerBody, bool> Ok = null!;
            public Func<Dictionary<string, double>, PlayerBody, bool>? Bad;
            public Dictionary<string, double> S = new Dictionary<string, double>();
            public double V;
        }

        sealed class Search
        {
            public string Name = "";
            public double Lo, Hi;
            public Func<double, Trial> Make = null!;
            public int Steps = 8;
            public int Step;
            public string Phase = "lo";
        }

        readonly List<Search> _rq = new List<Search>();
        Search? _rcur;
        Trial? _rtr;
        double _rt;
        int _rTrials;
        bool _rStarted;
        readonly GdDict<string, double> _rres = new GdDict<string, double>();

        void ReachBuild()
        {
            Build.Box(transform, new Vec3(80, 1, 30), ReachO + new Vec3(0, -0.5f, 0), new Rgba(0.5f, 0.6f, 0.45f));
        }

        Transform ReachRoot()
        {
            if (_reachRoot == null)
            {
                _reachRoot = new GameObject("reach").transform;
                _reachRoot.SetParent(transform, false);
            }
            return _reachRoot;
        }

        void RBox(Vec3 size, Vec3 c) => Build.Box(ReachRoot(), size, ReachO + c, new Rgba(0.9f, 0.9f, 0.88f));
        void RClimb(Vec3 size, Vec3 c, Vec3 n) => ClimbVolume.Make(ReachRoot(), _reachClimb++, ReachO + c, size, n, ReachO.Y + c.Y + size.Y * 0.5);
        void RRope(double x, double z, double y0, double y1) => RClimb(new Vec3(0.3f, (float)(y1 - y0), 0.3f), new Vec3((float)x, (float)((y0 + y1) * 0.5), (float)z), Vec3.Zero);
        void RWall(double fx, double z0, double z1, double y0, double y1)
        {
            RBox(new Vec3(1.0f, (float)(y1 - y0 + 0.5), (float)(z1 - z0)), new Vec3((float)(fx + 0.5), (float)((y0 + y1) * 0.5), (float)((z0 + z1) * 0.5)));
            RClimb(new Vec3(0.45f, (float)(y1 - y0), (float)(z1 - z0)), new Vec3((float)(fx - 0.2), (float)((y0 + y1) * 0.5), (float)((z0 + z1) * 0.5)), new Vec3(-1, 0, 0));
        }

        void RClear()
        {
            if (_reachRoot != null)
            {
                for (int i = _reachRoot.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(_reachRoot.GetChild(i).gameObject);
            }
            Physics.SyncTransforms();
        }

        static double Feet(PlayerBody h) => h.Position.Y - 0.85 - ReachO.Y;
        static double Lx(PlayerBody h) => h.Position.X - ReachO.X;
        bool Grounded(PlayerBody h) => OnGround(h) || (h.Mover != null && h.Mover.FeetGround(h.Position));
        static bool Climbing(PlayerBody h) => h.Mover != null && h.Mover.Climbing;
        static bool Mantling(PlayerBody h) => h.Mover != null && h.Mover.Mantling;

        static readonly Vec2 RFwd = new Vec2(1, 0);
        const int RJ = 1, RS = 16;

        Trial GapTrial(double g, double dy, bool sprint, string need, double back = 9.0, double jx = -0.1)
        {
            double top = ReachH + dy;
            return new Trial
            {
                Setup = () =>
                {
                    RBox(new Vec3(10, (float)ReachH, 3), new Vec3(-5, (float)(ReachH * 0.5), 0));
                    RBox(new Vec3(14, (float)top, 3), new Vec3((float)(g + 7.0), (float)(top * 0.5), 0));
                },
                Start = new Vec3((float)-back, (float)(ReachH + 0.95), 0),
                Dur = 3.0 + back / 6.0,
                Input = (t, s, h) =>
                {
                    if (!s.ContainsKey("jt") && Lx(h) > jx)
                        s["jt"] = t;
                    int jb = s.ContainsKey("jt") && t < s["jt"] + 0.6 ? RJ : 0;
                    return (t > 0.05 ? RFwd : Vec2.Zero, (sprint ? RS : 0) | jb);
                },
                Ok = (s, h) =>
                {
                    if (need == "feet" && h.PkStats.Mantles > (int)s["m0"])
                        return false;
                    return Grounded(h) && Math.Abs(Feet(h) - top) < 0.12 && Lx(h) > g - 0.1 && !Mantling(h);
                },
                Bad = (s, h) => Feet(h) < Math.Min(ReachH, top) - 2.0 || (h.PkStats.Mantles > (int)s["m0"] && need == "feet"),
            };
        }

        Trial RopeTrial(double g, bool sprint) => new Trial
        {
            Setup = () =>
            {
                RBox(new Vec3(10, (float)ReachH, 3), new Vec3(-5, (float)(ReachH * 0.5), 0));
                RRope(g, 0.0, 0.3, 9.0);
            },
            Start = new Vec3(-9.0f, (float)(ReachH + 0.95), 0),
            Dur = 4.5,
            Input = (t, s, h) =>
            {
                if (!s.ContainsKey("jt") && Lx(h) > -0.1)
                    s["jt"] = t;
                int jb = s.ContainsKey("jt") && t < s["jt"] + 0.6 ? RJ : 0;
                return (t > 0.05 ? RFwd : Vec2.Zero, (sprint ? RS : 0) | jb);
            },
            Ok = (s, h) => Climbing(h),
            Bad = (s, h) => Feet(h) < ReachH - 3.0,
        };

        Trial LungeTrial(double d, bool rope)
        {
            double top = 4.0;
            return new Trial
            {
                Setup = () =>
                {
                    if (rope)
                    {
                        RRope(0.0, 0.0, 0.3, top);
                        RRope(0.0, 0.0, top + d, top + d + 4.0);
                    }
                    else
                    {
                        RWall(0.0, -1.0, 1.0, 0.3, top);
                        RWall(0.0, -1.0, 1.0, top + d, top + d + 4.0);
                    }
                },
                Start = new Vec3(-0.45f, 0.95f, 0),
                Dur = 4.5,
                Input = (t, s, h) =>
                {
                    if (Climbing(h) && h.Position.Y - ReachO.Y + 0.25 >= top - 0.05 && !s.ContainsKey("at"))
                        s["at"] = t;
                    int jb = s.ContainsKey("at") && t > s["at"] + 0.3 && t < s["at"] + 0.45 ? RJ : 0;
                    if (jb != 0)
                        s["jt"] = t;
                    if (rope && s.ContainsKey("jt") && jb == 0)
                    {
                        double a = GdMath.Clamp((-0.3 - Lx(h)) * 3.0, -1.0, 1.0);
                        if (Math.Abs(a) < 0.32)
                            a = a >= 0.0 ? 0.32 : -0.32;
                        return (new Vec2((float)a, 0), 0);
                    }
                    return (RFwd, jb);
                },
                Ok = (s, h) => Climbing(h) && h.Position.Y - ReachO.Y + 0.25 > top + d + 0.2,
                Bad = (s, h) => Feet(h) < -0.5,
            };
        }

        Trial SideTrial(double g) => new Trial
        {
            Setup = () =>
            {
                RWall(0.0, -1.0, 1.0, 0.3, 7.0);
                RWall(0.0, 1.0 + g, 4.0 + g, 0.3, 7.0);
            },
            Start = new Vec3(-0.45f, 0.95f, 0.4f),
            Dur = 4.0,
            Input = (t, s, h) =>
            {
                if (Climbing(h) && h.Position.Y - ReachO.Y > 2.6 && !s.ContainsKey("at"))
                    s["at"] = t;
                var mv = RFwd;
                if (s.ContainsKey("at"))
                    mv = t < s["at"] + 0.2 ? Vec2.Zero : new Vec2(0, 1);
                int jb = s.ContainsKey("at") && t > s["at"] + 0.25 && t < s["at"] + 0.4 ? RJ : 0;
                if (jb != 0)
                    s["jt"] = t;
                return (mv, jb);
            },
            Ok = (s, h) => s.ContainsKey("jt") && Climbing(h) && h.Position.Z - ReachO.Z > 1.0 + g,
            Bad = (s, h) => Feet(h) < -0.5,
        };

        Trial TopUpTrial(double u)
        {
            double top = 4.0;
            return new Trial
            {
                Setup = () =>
                {
                    RRope(0.0, 0.0, 0.3, top);
                    RBox(new Vec3(3, (float)(top + u), 3), new Vec3(0.45f + 1.5f, (float)((top + u) * 0.5), 0));
                },
                Start = new Vec3(-0.45f, 0.95f, 0),
                Dur = 4.5,
                Input = (t, s, h) =>
                {
                    if (Climbing(h) && h.Position.Y - ReachO.Y + 0.25 >= top - 0.05 && !s.ContainsKey("at"))
                        s["at"] = t;
                    int jb = s.ContainsKey("at") && t > s["at"] + 0.3 && t < s["at"] + 0.6 ? RJ : 0;
                    return (RFwd, jb);
                },
                Ok = (s, h) => Grounded(h) && Math.Abs(Feet(h) - (top + u)) < 0.12 && !Mantling(h),
                Bad = (s, h) => s.ContainsKey("at") && Feet(h) < top - 3.0,
            };
        }

        Trial TopOutTrial(double g, double u)
        {
            double top = 4.0;
            return new Trial
            {
                Setup = () =>
                {
                    RRope(0.0, 0.0, 0.3, top);
                    RBox(new Vec3(3, (float)(top + u), 3), new Vec3((float)(g + 1.5), (float)((top + u) * 0.5), 0));
                },
                Start = new Vec3(0.45f, 0.95f, 0),
                Dur = 4.5,
                Input = (t, s, h) =>
                {
                    if (Climbing(h) && h.Position.Y - ReachO.Y + 0.25 >= top - 0.05 && !s.ContainsKey("at"))
                        s["at"] = t;
                    if (!s.ContainsKey("at"))
                        return (-RFwd, 0);
                    int jb = t > s["at"] + 0.3 && t < s["at"] + 0.9 ? RJ : 0;
                    return (t < s["at"] + 0.25 ? Vec2.Zero : RFwd, jb);
                },
                Ok = (s, h) => Grounded(h) && Math.Abs(Feet(h) - (top + u)) < 0.12 && !Mantling(h) && Lx(h) > g - 0.2,
                Bad = (s, h) => s.ContainsKey("at") && Feet(h) < Math.Min(top, top + u) - 2.5,
            };
        }

        /// <summary>reach_lab.gd:269-285 _gate_searches: the rows that set best(), bracketed round Reach.Measured.</summary>
        List<Search> GateSearches()
        {
            var o = new List<Search>();
            void Br(string name, double v, Func<double, Trial> make) => o.Add(new Search { Name = name, Lo = v * 0.8, Hi = v * 1.2 + 0.2, Make = make, Steps = 6 });
            foreach (double dy in new[] { -2.0, 0.0, 1.5, 3.0 })
            {
                double d = dy;
                Br(GdFormat.F("gap_sprint_any_%+.1f", d), Reach.Measured.SprintAny[d], g => GapTrial(g, d, true, "any", 5.0, 0.0));
            }
            o.Add(new Search { Name = "gap_sprint_any_+3.5", Lo = 1.0, Hi = 1.05, Make = g => GapTrial(g, 3.5, true, "any", 5.0, 0.0), Steps = 0 });
            Br("gap_walk_feet_+0.0", Reach.Measured.WalkFeet[0.0], g => GapTrial(g, 0.0, false, "feet", 5.0, 0.0));
            Br("rope_sprint", Reach.Measured.RopeSprint, g => RopeTrial(g, true));
            Br("lunge_rope", Reach.Measured.LungeRope, d => LungeTrial(d, true));
            Br("side_leap", Reach.Measured.SideLeap, g => SideTrial(g));
            Br("top_out_+0", Reach.Measured.TopOut[0.0], g => TopOutTrial(g, 0.0));
            Br("top_up", Reach.Measured.TopUp, u => TopUpTrial(u));
            return o;
        }

        void ReachTick(double dt)
        {
            var host = Host;
            if (host == null || host.Mover == null)
                return;
            R.LabSafe[1] = true;
            R.LavaY = -20.0;
            if (_rq.Count == 0 && _rcur == null)
            {
                if (!_rStarted)
                {
                    _rStarted = true;
                    _rq.AddRange(GateSearches());
                }
                else
                {
                    ReachReport();
                    return;
                }
            }
            if (_rcur == null)
            {
                _rcur = _rq[0];
                _rq.RemoveAt(0);
                _rcur.Step = 0;
                _rcur.Phase = "lo";
                ReachStart(host, _rcur.Lo);
                return;
            }
            if (_rtr == null)
                return;
            _rt += dt;
            var io = _rtr.Input(_rt, _rtr.S, host);
            Inp(1, io.Item1, io.Item2);
            bool ok = _rt > 0.1 && _rtr.Ok(_rtr.S, host);
            bool bad = !ok && _rtr.Bad != null && _rtr.Bad(_rtr.S, host);
            if (ok || bad || _rt > _rtr.Dur)
            {
                _rTrials++;
                ReachDone(host, ok);
            }
        }

        void ReachStart(PlayerBody host, double v)
        {
            RClear();
            var tr = _rcur!.Make(v);
            tr.Setup();
            Physics.SyncTransforms();
            host.Parkour = true;
            host.Mover!.S.Parkour = true;
            LabRespawn(host, ReachO + tr.Start);
            host.Facing = new Vec3(1, 0, 0);
            host.Mover.Facing = host.Facing;
            Inp(1, Vec2.Zero, 0);
            tr.S["m0"] = host.PkStats.Mantles;
            tr.V = v;
            _rtr = tr;
            _rt = 0.0;
        }

        void ReachDone(PlayerBody host, bool ok)
        {
            var c = _rcur!;
            if (c.Phase == "lo")
            {
                if (!ok)
                {
                    _rres[c.Name] = -1.0;
                    _rcur = null;
                    _rtr = null;
                    RClear();
                    return;
                }
                c.Phase = "bin";
            }
            else
            {
                double mid = (c.Lo + c.Hi) * 0.5;
                if (ok)
                    c.Lo = mid;
                else
                    c.Hi = mid;
                c.Step++;
            }
            if (c.Step >= c.Steps)
            {
                _rres[c.Name] = Math.Round(c.Lo, 2);
                Debug.Log(GdFormat.F("REACH %s %.2f (%d trials)", c.Name, c.Lo, (long)_rTrials));
                _rcur = null;
                _rtr = null;
                RClear();
                return;
            }
            ReachStart(host, (c.Lo + c.Hi) * 0.5);
        }

        void ReachReport()
        {
            RClear();
            LabM.Clear();
            foreach (var kv in _rres)
            {
                string key = kv.Key.Split('/')[0];
                LabM[key] = Math.Max(LabM.Has(key) ? GdVar.Float(LabM[key]) : -1.0, kv.Value);
            }
            var miss = new List<string>();
            foreach (var kv in LabM)
                if (GdVar.Float(kv.Value) < 0.0 && !kv.Key.EndsWith("_+3.5", StringComparison.Ordinal))
                    miss.Add(kv.Key);
            LabM["trials"] = (long)_rTrials;
            var f = new List<string>();
            if (miss.Count > 0)
                f.Add("nothing found (even the easy end failed): " + string.Join(", ", miss));
            var B = Reach.Best();
            foreach (var kv in LabM)
            {
                if (kv.Key == "trials")
                    continue;
                double v = GdVar.Float(kv.Value);
                if (v < 0.0 || !kv.Key.StartsWith("gap_", StringComparison.Ordinal))
                    continue;
                double dy = double.Parse(kv.Key.Substring(kv.Key.LastIndexOf('_') + 1), System.Globalization.CultureInfo.InvariantCulture);
                double allowed = Reach.JumpGap(B, dy);
                if (v > allowed + 0.05)
                    f.Add(GdFormat.F("%s %.2f m: best() allows %.2f", kv.Key, v, allowed));
            }
            double L(string k) => LabM.Has(k) ? GdVar.Float(LabM[k]) : 0.0;
            double lun = Math.Max(L("lunge_rope"), L("lunge_wall"));
            if (lun > (B.HopUp ?? 0.0) + 0.05)
                f.Add(GdFormat.F("a lunge catches %.2f m up: best() hop_up %.2f", lun, B.HopUp ?? 0.0));
            if (L("side_leap") > B.Hop + 0.05)
                f.Add(GdFormat.F("a side leap crosses %.2f m: best() hop %.2f", L("side_leap"), B.Hop));
            if (L("rope_sprint") > B.GrabFar + 0.05)
                f.Add(GdFormat.F("a rope caught %.2f m out: best() grab_far %.2f", L("rope_sprint"), B.GrabFar));
            if (L("top_out_+0") > B.OffGap + 0.05)
                f.Add(GdFormat.F("off a rope's top %.2f m: best() off %.2f", L("top_out_+0"), B.OffGap));
            if (L("top_up") > B.OffUp + 0.05)
                f.Add(GdFormat.F("off a rope's top %.2f m up: best() off_up %.2f", L("top_up"), B.OffUp));
            if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
            Report();
        }
    }
}
