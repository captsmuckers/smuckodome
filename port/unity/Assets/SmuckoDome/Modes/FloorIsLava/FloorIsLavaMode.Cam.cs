using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-23: game.gd:3800-3889 lava_cam: the orbit camera (CameraRig + this mode's CamRoom) never ends up
    /// outside the room the player is in: in the corners, on every perch of every route, half-way up every climb
    /// (against the wall), under every hatch, looking down, level and up, all round. A headless host has no rig: the lab
    /// makes one and steps it by hand (CameraRig.Frame), as Godot's headless host steps its own.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        static readonly double[] CamYaws = { 0.0, 90.0, 180.0, 270.0, 45.0 };
        static readonly double[] CamPitches = { -70.0, -25.0, 10.0, 40.0 };
        sealed class CamRun
        {
            public List<(int K, Vec3 Feet, string What)> Pts = new List<(int, Vec3, string)>();
            public int I, A = -1, F, N, Short;
            public double Worst;
            public List<string> Bad = new List<string>();
        }
        CamRun? _cm;
        CameraRig? _labRig;

        /// <summary>game.gd:3805-3823 _lab_cam_points.</summary>
        List<(int, Vec3, string)> LabCamPoints()
        {
            var o = new List<(int, Vec3, string)>();
            for (int k = 0; k < LB.NF; k++)
            {
                double B = LB.B(k);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        o.Add((k, new Vec3(sx * (float)(LB.HX - 0.5), (float)B, sz * (float)(LB.HZ - 0.5)), "corner"));
                var holes = Tower.Holes[k];
                for (int i = 0; i < holes.Count; i++)
                    o.Add((k, new Vec3((float)holes[i][0], (float)B, (float)holes[i][1]), "under hatch " + i));
                for (int r = 0; r < Tower.Routes[k].Count; r++)
                    foreach (var w in Tower.Routes[k][r])
                    {
                        if (w.A == "go" || w.A == "jump")
                            o.Add((k, w.P, "perch r" + r));
                        else if (w.A == "climb")
                        {
                            double y = Math.Clamp(((w.B ?? 0.0) + (w.T ?? 0.0)) * 0.5, B + 1.0, B + LB.Clear - 1.9);
                            o.Add((k, new Vec3(w.P.X, (float)y, w.P.Z) + (w.N ?? Vec3.Zero) * 0.35f, "climbing r" + r));
                        }
                    }
            }
            return o;
        }

        /// <summary>game.gd:3826-3889 _lab_cam_tick.</summary>
        void LabCamTick(double dt)
        {
            var host = Host;
            if (host == null || LabDone)
                return;
            var rig = Gs.RigImpl ?? _labRig;
            if (rig == null)
            {
                _labRig = rig = CameraRig.Create(Gs, null);
                rig.transform.SetParent(transform, false);
                rig.ResetFor(this);
            }
            _cm ??= new CamRun { Pts = LabCamPoints() };
            R.LabSafe[1] = true;
            R.LavaY = -20.0;
            var pts = _cm.Pts;
            int i = _cm.I;
            if (i >= pts.Count)
            {
                LabM.Clear();
                LabM["positions"] = (long)pts.Count;
                LabM["views"] = (long)_cm.N;
                LabM["outside"] = (long)_cm.Bad.Count;
                LabM["worst_m"] = Math.Round(_cm.Worst, 2);
                LabM["arm_cut"] = (long)_cm.Short;
                if (_cm.Bad.Count > 0)
                    LabM["FAIL"] = "camera outside the room: " + string.Join(", ", _cm.Bad.GetRange(0, Math.Min(6, _cm.Bad.Count)));
                host.GravityScale = 1.0;
                Report();
                return;
            }
            var (k, feet, what) = pts[i];
            host.Position = feet + new Vec3(0, 0.85f, 0);
            host.Velocity = Vec3.Zero;
            host.GravityScale = 0.0;
            int f = _cm.F, a = _cm.A;
            int na = CamYaws.Length * CamPitches.Length;
            if (a < 0)
            {
                rig.Frame(dt, false);
                if (f >= 6)
                {
                    _cm.A = 0;
                    _cm.F = 0;
                }
                else
                    _cm.F = f + 1;
                return;
            }
            if (f == 0)
            {
                rig.Yaw = (float)GdMath.DegToRad(CamYaws[a % CamYaws.Length]);
                rig.PitchDeg = (float)CamPitches[a / CamYaws.Length];
            }
            rig.Frame(dt, false);
            if (f >= 4)
            {
                var cp = rig.CamPosition;
                double B = LB.B(k);
                double outm = Math.Max(Math.Max(Math.Abs(cp.X) - LB.HX, Math.Abs(cp.Z) - LB.HZ), Math.Max(B - cp.Y, cp.Y - (B + LB.Clear)));
                _cm.N++;
                if (rig.ArmLength < rig.Distance * 0.95f)
                    _cm.Short++;
                if (outm > 0.0)
                {
                    _cm.Worst = Math.Max(_cm.Worst, outm);
                    _cm.Bad.Add(GdFormat.F("F%d %s yaw %d pitch %d (%.2f m out)", (long)(k + 1), what, (long)CamYaws[a % CamYaws.Length], (long)CamPitches[a / CamYaws.Length], outm));
                }
                a++;
                _cm.F = 0;
                if (a >= na)
                {
                    _cm.A = -1;
                    _cm.I = i + 1;
                    host.GravityScale = 1.0;
                }
                else
                    _cm.A = a;
                return;
            }
            _cm.F = f + 1;
        }
    }
}
