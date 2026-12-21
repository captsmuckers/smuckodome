using System;
using System.Collections.Generic;
using System.Linq;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;
using Vec3 = System.Numerics.Vector3;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/labs.gd sentai_mech (:783-952: once the robot has stood whole 2.5 s the lab drives its pilots: a punch,
    /// a claw the left arm guards, the EMBLEM BUSTER, a walk; the drawn fist goes forward, a hit / parry / bust land, the
    /// robot has weight) and sentai_face (:1186-1254: two kaiju, one driven like a person, one by its bot; the drawn model
    /// faces where it walks on the street and as a giant).
    /// </summary>
    public sealed partial class SentaiMode
    {
        double _mechT0 = -1.0;
        readonly GdDict<string, object?> _mech = new GdDict<string, object?>();

        static readonly Dictionary<string, (double From, double To, int B, Vec2 M)[]> MechPlan = new Dictionary<string, (double, double, int, Vec2)[]>
        {
            ["arm_r"] = new[] { (0.0, 0.05, 4, Vec2.Zero) },
            ["arm_l"] = new[] { (2.3, 2.8, 2, Vec2.Zero) },
            ["head"] = new[] { (4.0, 4.05, 8, Vec2.Zero) },
            ["leg_l"] = new[] { (7.0, 9.0, 0, new Vec2(0, -1)) },
            ["leg_r"] = new[] { (7.0, 9.0, 0, new Vec2(0, -1)) },
        };

        static (int B, Vec2 M) ScriptAt((double From, double To, int B, Vec2 M)[] steps, double t)
        {
            int b = 0;
            var mv = Vec2.Zero;
            foreach (var e in steps)
                if (t >= e.From && t < e.To)
                {
                    b |= e.B;
                    if (e.M != Vec2.Zero) mv = e.M;
                }
            return (b, mv);
        }

        /// <summary>labs.gd:844-858 _mech_tick: the kaiju stands 7.6 m in front of the robot.</summary>
        void MechTick()
        {
            var s = S.SQ[0];
            int kp = Kp();
            if (s.St != 2 || kp == 0 || S.K[kp].St != 2)
                return;
            if (_mechT0 < 0.0)
                _mechT0 = S.Now + 2.5;
            var fwd = new Vec3((float)-Math.Sin(s.Yaw), 0, (float)-Math.Cos(s.Yaw));
            var k = S.K[kp];
            k.Pos = s.Pos + fwd * 7.6f;
            k.Yaw = s.Yaw + Math.PI;
            k.Hp = Math.Max(k.Hp, 200.0);
            k.Cd = new[] { 0.5, 9.0, 9.0 };
        }

        /// <summary>labs.gd:861-882 _mech_input.</summary>
        SentaiInput MechInput(int pid)
        {
            var s = S.SQ[0];
            string slot = "";
            foreach (var kv in s.Slots)
                if (kv.Value == pid) slot = kv.Key;
            var aim = SR.Pl(S, pid)?.AimFlat ?? new Vec3(0, 0, -1);
            if (_mechT0 < 0.0 || S.Now < _mechT0)
                return new SentaiInput { M = Vec2.Zero, A = aim, B = 0 };
            double t = S.Now - _mechT0;
            var st = ScriptAt(MechPlan.TryGetValue(slot, out var plan) ? plan : Array.Empty<(double, double, int, Vec2)>(), t);
            var mv = st.M;
            if (mv.Length() > 0.1f)
            {
                var f = new Vec2((float)-Math.Sin(s.Yaw), (float)-Math.Cos(s.Yaw));
                mv = f * -mv.Y;
            }
            return new SentaiInput { M = mv, R = mv, A = aim, B = st.B };
        }

        SentaiInput? MechOverride(int pid, bool kaiju)
        {
            if (S.SQ.Count == 0 || S.SQ[0].St != 2)
                return null;
            if (kaiju)
                return new SentaiInput { M = Vec2.Zero, A = SR.Pl(S, pid)?.AimFlat, B = 0 };
            if (SR.PilotSq(S, pid) >= 0)
                return MechInput(pid);
            return null;
        }

        /// <summary>How far in front of the shoulder the drawn right fist is.</summary>
        double FistFwd()
        {
            var r = View!.RobotNode(0)!;
            var fore = r.Find("Body/Torso/ArmR/Fore");
            var sh = r.Find("Body/Torso/ArmR");
            var fist = fore.TransformPoint(new Vec3(0, -2.1f, 0).ToUnity()).ToGd();
            var d = fist - sh.position.ToGd();
            return GdMath.Snapped(Vec3.Dot(d, r.forward.ToGd()), 0.01);
        }

        double MechD(string k, double d) => _mech.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;

        /// <summary>labs.gd:886-920 _mech_lab.</summary>
        void LabMech()
        {
            MechTick();
            if (_labT > 90.0)
            {
                Finish(false, "the robot never came up");
                return;
            }
            if (_mechT0 < 0.0 || S.Now < _mechT0)
                return;
            double tt = S.Now - _mechT0;
            var s = S.SQ[0];
            int kp = Kp();
            if (View != null && View.RobotNode(0) != null)
            {
                if (!_mech.ContainsKey("fist_rest") && tt < 0.02)
                    _mech["fist_rest"] = FistFwd();
                if (!_mech.ContainsKey("fist_wind") && tt >= 0.3)
                    _mech["fist_wind"] = FistFwd();
                if (!_mech.ContainsKey("fist_punch") && tt >= SR.ArmLand + 0.2)
                    _mech["fist_punch"] = FistFwd();
            }
            if (tt >= 2.0 && tt < 2.05 && !_mech.ContainsKey("claw_sent"))
            {
                _mech["claw_sent"] = true;
                SR.Wind(S, kp, 1, SR.ClawWind, "claw");
                _mech["claw_from"] = GdMath.Snapped(S.Now, 0.01);
            }
            if (tt >= 4.0 && !_mech.ContainsKey("hp_before_bust"))
                _mech["hp_before_bust"] = S.K[kp].Hp;
            if (tt >= 3.9 && tt < 4.0)
                s.Gauge = 1.0;
            if (tt >= 6.5 && !_mech.ContainsKey("bust_dmg"))
                _mech["bust_dmg"] = GdMath.Snapped(MechD("hp_before_bust", 0.0) - S.K[kp].Hp, 0.1);
            if (tt >= 7.25 && !_mech.ContainsKey("v_early"))
                _mech["v_early"] = GdMath.Snapped(s.Vel.Length(), 0.01);
            if (tt >= 8.6 && !_mech.ContainsKey("v_late"))
                _mech["v_late"] = GdMath.Snapped(s.Vel.Length(), 0.01);
            if (tt >= 9.0)
            {
                foreach (var kv in _mech)
                    if (kv.Key != "claw_sent") LabM[kv.Key] = kv.Value;
                LabM["robot_hp"] = GdMath.Snapped(s.Hp, 0.1);
                bool ok = MechD("fist_punch", 0.0) > 3.0 && MechD("fist_punch", 0.0) > MechD("fist_rest", 9.0) + 1.0
                    && MechD("fist_wind", 9.0) < MechD("fist_rest", 0.0) && LabInt("arm_hits") >= 1
                    && LabInt("parries") >= 1 && LabInt("busts") >= 1 && MechD("bust_dmg", 0.0) >= 20.0
                    && MechD("v_early", 9.0) < 2.2 && MechD("v_late", 0.0) > 3.0;
                Finish(ok, "the punch didn't go forward (fist_*), or no hit / parry / EMBLEM BUSTER, or no weight (v_early / v_late)");
            }
        }

        // ------------------------------------------------------------ sentai_face

        readonly Dictionary<string, (int N, int Ahead, double Dots)> _face = new Dictionary<string, (int, int, double)>();
        readonly Dictionary<int, Vec3> _faceLast = new Dictionary<int, Vec3>();

        int FaceHuman() => S.K.Count > 0 ? S.K.Keys().Min() : 0;

        SentaiInput? FaceOverride(int pid, bool kaiju)
        {
            if (!kaiju)
                return new SentaiInput();
            if (pid == FaceHuman())
            {
                double a = S.Now * 0.45;
                var d = new Vec2((float)Math.Cos(a), (float)Math.Sin(a));
                return new SentaiInput { M = d, R = d, A = Vec3.Normalize(new Vec3(1, 0, 0.3f)), B = 0 };
            }
            return null;
        }

        /// <summary>labs.gd:1200-1217 _face_server.</summary>
        void LabFace()
        {
            if (S.K.Count < 2)
            {
                if (_labT > 10.0)
                    Finish(false, "expected 2 kaiju");
                return;
            }
            if (_labT > 25.0 && !LabM.ContainsKey("grown"))
            {
                LabM["grown"] = true;
                foreach (var k in S.K.Values()) k.Grow = 1.0;
            }
            if (_labT > 55.0)
            {
                bool ok = true;
                foreach (var key in new[] { "human_1", "bot_1", "human_2", "bot_2" })
                {
                    var e = _face.TryGetValue(key, out var v) ? v : (0, 0, 0.0);
                    double share = e.Item2 / Math.Max((double)e.Item1, 1.0);
                    LabM[key] = GdFormat.F("%d/%d ahead, mean dot %.2f", (long)e.Item2, (long)e.Item1, e.Item3 / Math.Max((double)e.Item1, 1.0));
                    if (e.Item1 < 30 || share < 0.85)
                        ok = false;
                }
                Finish(ok, "a kaiju's drawn model didn't face where it walks (or too few samples)");
            }
        }

        /// <summary>labs.gd:1221-1254 _face_view (the host's screen, every frame).</summary>
        void FaceView(double dt)
        {
            if (LabDone || dt <= 0.0 || View == null)
                return;
            foreach (var kv in S.K)
            {
                int pid = kv.Key;
                var node = View.KaijuNode(pid);
                if (node == null || !(PlayerOf(pid) is PlayerBody p))
                    continue;
                var k = kv.Value;
                if (k.St != 0 && k.St != 2)
                {
                    _faceLast.Remove(pid);
                    continue;
                }
                var at = k.St == 0 ? p.Position : k.Pos;
                bool had = _faceLast.TryGetValue(pid, out var last);
                _faceLast[pid] = at;
                if (!had)
                    continue;
                var v = (at - last) / (float)dt;
                v.Y = 0;
                if (v.Length() < (k.St == 0 ? 2.0f : 1.5f) || k.Wind != 0)
                    continue;
                var f = node.forward.ToGd();
                f.Y = 0;
                if (f.Length() < 0.1f)
                    continue;
                double d = Vec3.Dot(Vec3.Normalize(f), Vec3.Normalize(v));
                string key = (pid == FaceHuman() ? "human" : "bot") + "_" + (k.St == 0 ? 1 : 2);
                var e = _face.TryGetValue(key, out var ev) ? ev : (0, 0, 0.0);
                _face[key] = (e.Item1 + 1, e.Item2 + (d > 0.5 ? 1 : 0), e.Item3 + d);
            }
        }
    }
}
