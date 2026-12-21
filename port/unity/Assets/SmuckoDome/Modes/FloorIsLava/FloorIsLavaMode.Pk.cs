using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// The net labs, server side as written (the client side is the test's: an in-process FishNet client, as
    /// GrandmasNapLabTests.GnSeedNet): lava_jump_net (game.gd:4342-4430, card P4-FIL-25), lava_seed_net (4812-4878,
    /// FIL-24), lava_pk_net (pk_lab.gd:492-580, FIL-26) and the pk rig (pk_lab.gd build 47). A client of these labs
    /// reports through LavaLabMsg (702).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        // pk_lab.gd lanes (local to the rig)
        public const float ZVault = 26.0f, ZKnee = 30.0f, ZStep7 = 34.0f, ZHead = 38.0f, ZL26 = 42.0f, ZDrop = 46.0f, ZWall = 53.0f, ZWall2 = 59.75f, NetX = 40.0f;
        public static readonly Vec3 NetTower = new Vec3(40.0f, 2.25f, 27.0f);
        public static readonly Vec3 NetRope = new Vec3(40.0f, 2.6f, 31.7f);
        public static readonly Vec3 NetStart = new Vec3(40.0f, 0.95f, 40.0f);

        /// <summary>pk_lab.gd:47-66 build.</summary>
        void PkBuild()
        {
            var W = new Rgba(0.92f, 0.92f, 0.9f);
            var WOOD = new Rgba(0.55f, 0.38f, 0.22f);
            Build.Box(transform, new Vec3(90, 1, 44), Rig + new Vec3(15, -0.5f, 44), new Rgba(0.5f, 0.6f, 0.45f));
            Build.Box(transform, new Vec3(2, 1.0f, 2), Rig + new Vec3(1, 0.5f, ZVault), WOOD);
            Build.Box(transform, new Vec3(2, 0.4f, 2), Rig + new Vec3(1, 0.2f, ZKnee), WOOD);
            Build.Box(transform, new Vec3(2, 0.7f, 2), Rig + new Vec3(1, 0.35f, ZStep7), WOOD);
            Build.Box(transform, new Vec3(2, 1.8f, 2), Rig + new Vec3(1, 0.9f, ZHead), W);
            Build.Box(transform, new Vec3(2, 2.6f, 3), Rig + new Vec3(1, 1.3f, ZL26), W);
            Build.Box(transform, new Vec3(8, 3.0f, 2), Rig + new Vec3(-4, 1.5f, ZDrop), WOOD);
            Build.Box(transform, new Vec3(1, 8, 6), Rig + new Vec3(1.5f, 4, ZWall), W);
            RigClimb(Rig + new Vec3(0.78f, 4, ZWall), new Vec3(0.45f, 8, 6), new Vec3(-1, 0, 0), 8.0);
            Build.Box(transform, new Vec3(1, 8, 3.5f), Rig + new Vec3(1.5f, 4, ZWall2), W);
            RigClimb(Rig + new Vec3(0.78f, 4, ZWall2), new Vec3(0.45f, 8, 3.5f), new Vec3(-1, 0, 0), 8.0);
            Build.Box(transform, new Vec3(3, 1.0f, 1), Rig + new Vec3(NetX, 0.5f, 36.5f), WOOD);
            Build.Box(transform, new Vec3(2, 4.5f, 8), Rig + NetTower, W);
            RigClimb(Rig + NetRope, new Vec3(0.3f, 2.8f, 0.3f), Vec3.Zero, 4.8);
            if (Lab == "lava_pk_reach")
                ReachBuild();
        }

        void PkTick(double dt)
        {
            if (Lab == "lava_pk_net")
                PkNetTick(dt);
            else if (Lab == "lava_pk_feel")
                PkFeelTick(dt);
            else if (Lab == "lava_pk_reach")
                ReachTick(dt);
        }

        // ------------------------------------------------------------------ lava_jump_net (game.gd:4342-4430)

        static readonly double[] JnSeq = { 0.6, 0.05, 0.6, 0.05, 0.3, 0.6 };
        /// <summary>The client's jump schedule (JN_SEQ): how long it holds jump, jump by jump, one every 1.5 s.</summary>
        public static IReadOnlyList<double> JumpNetSeq => JnSeq;
        sealed class Jn { public double T; public int Pid, J0; public double TIn, TJ = -1.0; public readonly List<double[]> Jumps = new List<double[]>(); public double[]? Cur; }
        readonly Jn _jn = new Jn();

        void LabJnetTick(double dt)
        {
            _jn.T += dt;
            R.LavaY = -20.0;
            RoundLeft = 999.0;
            if (Game.PlayersByPeer.Has(1))
                R.LabSafe[1] = true;
            if (_jn.Pid == 0)
            {
                foreach (var kv in Game.PlayersByPeer)
                    if (kv.Key != 1 && kv.Value is PlayerBody pb)
                    {
                        _jn.Pid = kv.Key;
                        pb.Parkour = true;
                        LabRespawn(pb, Rig + new Vec3(-20, 0.95f, 14));
                        _jn.J0 = pb.PkStats.Jumps;
                        _jn.TIn = _jn.T;
                        break;
                    }
            }
            else if (PlayerOf(_jn.Pid) is PlayerBody p)
            {
                R.LabSafe[_jn.Pid] = true;
                bool held = Game.Inputs.TryGetValue(_jn.Pid, out var f) && (f.Held & Buttons.Jump) != 0;
                if (p.PkStats.Jumps > _jn.J0)
                {
                    _jn.J0 = p.PkStats.Jumps;
                    if (_jn.Cur != null)
                        _jn.Jumps.Add(_jn.Cur);
                    _jn.Cur = new[] { (double)p.Position.Y, p.Position.Y, 0.0 };   // y0, max, held_s
                    _jn.TJ = _jn.T;
                }
                if (_jn.Cur != null)
                {
                    _jn.Cur[1] = Math.Max(_jn.Cur[1], p.Position.Y);
                    if (held)
                        _jn.Cur[2] += dt;
                }
            }
            bool done = _jn.Jumps.Count >= JnSeq.Length - 1 && _jn.Cur != null && _jn.T - _jn.TJ > 1.4;
            if (!done && _jn.T < 200.0)
                return;
            if (_jn.Cur != null)
                _jn.Jumps.Add(_jn.Cur);
            var rises = new List<object?>();
            var heldS = new List<object?>();
            foreach (var c in _jn.Jumps)
            {
                rises.Add(Math.Round(c[1] - c[0], 2));
                heldS.Add(Math.Round(c[2] / 0.02) * 0.02);
            }
            var fl = new List<string>();
            if (rises.Count < JnSeq.Length)
                fl.Add(GdFormat.F("only %d of %d jumps arrived", (long)rises.Count, (long)JnSeq.Length));
            else
            {
                int nHold = 0, nTap = 0;
                for (int i = 0; i < rises.Count; i++)
                {
                    double r = (double)rises[i]!, hs = (double)heldS[i]!;
                    if (hs >= 0.4)
                    {
                        nHold++;
                        if (r < 1.3) fl.Add(GdFormat.F("jump %d held %.2f s: only %.2f m", (long)(i + 1), hs, r));
                    }
                    else if (hs <= 0.08)
                    {
                        nTap++;
                        if (r > 0.6) fl.Add(GdFormat.F("jump %d tapped (%.2f s): %.2f m (the release didn't cut it)", (long)(i + 1), hs, r));
                    }
                }
                if (nHold == 0 || nTap == 0)
                    fl.Add(GdFormat.F("no clean hold / tap arrived (%d / %d)", (long)nHold, (long)nTap));
            }
            LabM.Clear();
            LabM["rises"] = rises;
            LabM["held_s"] = heldS;
            LabM["client_peer"] = Game.Roster.Players.Has(_jn.Pid);
            if (fl.Count > 0) LabM["FAIL"] = string.Join("; ", fl);
            Report();
        }

        // ------------------------------------------------------------------ lava_pk_net (pk_lab.gd:492-580)

        sealed class PkN { public int Pid; public bool Placed; public double TopT0 = -1.0, MaxY, T0 = -1.0; public int Mantles0, Climbs0; public Vec2? Dir; }
        readonly PkN _pn = new PkN();
        /// <summary>The client's last log line (x, y, z drawn, max step, big steps, frames), from LavaLabMsg "pkc".</summary>
        public double[]? PkClient;

        void PkNetTick(double dt)
        {
            R.LavaY = -20.0;
            RoundLeft = 999.0;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_pn.T0 < 0.0)
                _pn.T0 = now;
            if (PlayerOf(1) is PlayerBody host)
            {
                R.LabSafe[1] = true;
                if (host.Position.DistanceTo(LavaRules.Bench) > 6.0 && _lp.TryGetValue(1, out var hl))
                    R.ToBench(hl);
            }
            PlayerBody? p = null;
            if (_pn.Pid == 0)
            {
                foreach (var kv in Game.PlayersByPeer)
                    if (kv.Key != 1)
                    {
                        _pn.Pid = kv.Key;
                        break;
                    }
            }
            else
                p = PlayerOf(_pn.Pid);
            var f = new List<string>();
            if (p != null)
            {
                R.LabSafe[_pn.Pid] = true;
                p.Parkour = true;
                p.Eliminated = false;
                var inp = Game.Inputs.TryGetValue(_pn.Pid, out var fi) ? fi : default;
                if (!_pn.Placed)
                {
                    LabRespawn(p, Rig + NetStart);
                    _pn.Placed = true;
                    _pn.Mantles0 = p.PkStats.Mantles;
                    _pn.Climbs0 = p.PkStats.Climbs;
                }
                else if (inp.Move.Length() > 0.5f && _pn.Dir == null)
                    _pn.Dir = inp.Move;
                _pn.MaxY = Math.Max(_pn.MaxY, p.Position.Y);
                double feet = p.Position.Y - 0.85;
                if (feet > 4.3 && OnGround(p) && p.Velocity.Length() < 0.3f)
                {
                    if (_pn.TopT0 < 0.0)
                        _pn.TopT0 = now;
                }
                else
                    _pn.TopT0 = -1.0;
            }
            bool settled = _pn.TopT0 >= 0.0 && now - _pn.TopT0 > 2.5;
            if (!settled && now - _pn.T0 < 100.0)
                return;
            LabM.Clear();
            if (p != null)
            {
                LabM["server_pos"] = new List<object?> { Math.Round(p.Position.X - Rig.X, 2), Math.Round((double)p.Position.Y, 2), Math.Round(p.Position.Z - Rig.Z, 2) };
                LabM["mantles"] = (long)(p.PkStats.Mantles - _pn.Mantles0);
                LabM["climbs"] = (long)(p.PkStats.Climbs - _pn.Climbs0);
            }
            LabM["dir"] = _pn.Dir.HasValue ? GdFormat.F("(%.1f, %.1f)", (double)_pn.Dir.Value.X, (double)_pn.Dir.Value.Y) : "-";
            if (!settled)
                f.Add(GdFormat.F("the client never ended up standing on the rope tower (max y %.2f)", _pn.MaxY));
            if (PkClient == null)
                f.Add("no client position log");
            else
            {
                var a = PkClient;
                var cp = new Vec3((float)a[0], (float)a[1], (float)a[2]);
                LabM["client_pos"] = new List<object?> { Math.Round(cp.X - Rig.X, 2), Math.Round((double)cp.Y, 2), Math.Round(cp.Z - Rig.Z, 2) };
                LabM["client_max_step_m"] = Math.Round(a[3], 2);
                LabM["client_big_steps"] = (long)a[4];
                LabM["client_frames"] = (long)a[5];
                if (p != null)
                {
                    double off = cp.DistanceTo(p.Position);
                    LabM["client_off_m"] = Math.Round(off, 2);
                    if (off > 0.25)
                        f.Add(GdFormat.F("the client draws itself %.2f m from where the server has it", off));
                }
                if (a[3] > 0.6)
                    f.Add(GdFormat.F("the client's own body snapped %.2f m in one frame", a[3]));
            }
            if (p != null && GdVar.Int(LabM.Get("climbs", 0L)) < 1)
                f.Add("never grabbed the rope");
            if (p != null && GdVar.Int(LabM.Get("mantles", 0L)) < 1)
                f.Add("never mantled");
            LabM["wall_s"] = Math.Round(now - _pn.T0, 1);
            if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
            Report();
        }

        // ------------------------------------------------------------------ lava_seed_net (game.gd:4812-4878)

        /// <summary>Client reports: pid -> (seed, layout_hash, built_hash).</summary>
        public readonly GdDict<int, (long Seed, string Layout, string Built)> SeedRep = new GdDict<int, (long, string, string)>();
        bool _seedSent;

        void OnLabMsg(int pid, LavaLabMsg m)
        {
            if (m.Tag == "seed")
            {
                var a = m.Json.Split(' ');
                if (a.Length == 3 && long.TryParse(a[0], out long s))
                    SeedRep[pid] = (s, a[1], a[2]);
            }
            else if (m.Tag == "pkc")
            {
                var a = m.Json.Split(' ');
                var d = new double[a.Length];
                for (int i = 0; i < a.Length; i++)
                    double.TryParse(a[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d[i]);
                PkClient = d;
            }
        }

        /// <summary>game.gd:4875-4880 _seed_client_tick: a client of lava_seed_net tells the server its tower once built.</summary>
        void SeedClientTick()
        {
            if (_seedSent || Game.IsServer || Lab != "lava_seed_net" || TowerSeed < 0)
                return;
            _seedSent = true;
            Game.Net.ToServer(new LavaLabMsg { Tag = "seed", Json = TowerSeed + " " + LayoutHash + " " + BuiltHash }, Delivery.Reliable);
        }

        /// <summary>A client of lava_pk_net sends its drawn position log (the test's client calls this).</summary>
        public void SendPkClientLog(Vec3 at, double maxStep, int big, int frames) =>
            Game.Net.ToServer(new LavaLabMsg
            {
                Tag = "pkc",
                Json = GdFormat.F("%.3f %.3f %.3f %.3f %d %d", (double)at.X, (double)at.Y, (double)at.Z, maxStep, (long)big, (long)frames),
            }, Delivery.Reliable);

        /// <summary>lava_seed_net's round tick on the server: everyone safe, the lava out of the way (the test reads SeedRep).</summary>
        void SeedNetTick()
        {
            R.LavaY = -20.0;
            RoundLeft = 999.0;
            foreach (var p in R.PlayersByPeer.Keys())
                R.LabSafe[p] = true;
        }

        // ------------------------------------------------------------------ lava_pk_feel: FloorIsLavaMode.PkFeel.cs
    }
}
