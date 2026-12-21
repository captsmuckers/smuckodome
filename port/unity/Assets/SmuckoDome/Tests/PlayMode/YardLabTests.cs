using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// THE YARD's labs (P4-YARD-10, 18, 19): the level audits walls_lobby (scripts/wall_audit.gd), hitbox_trees_lobby
    /// (scripts/hitbox_audit.gd _trees), unstuck_lobby (scripts/bugs_lab.gd) and the toy labs of scripts/lobby/yard_lab.gd
    /// (hoop, bowl, cornhole, cans, kart, cleanup), on a hand-ticked host with the real yard (ModeRegistry "lobby").
    /// Each prints a PCLAB line with Godot's LAB numbers next to it. LabPort +17.
    /// </summary>
    public class YardLabTests
    {
        static readonly ushort Port = LabPort.At(17);

        sealed class Lab
        {
            public double T, Prev;
            public bool At(double s) => Prev < s && T >= s;
            public readonly Dictionary<string, object?> M = new Dictionary<string, object?>();
            public bool Done;
            public bool Ok;
        }

        /// <summary>A host in the yard, ticked by hand at 60 Hz; step(lab, session, yard, me) runs before each tick.</summary>
        static IEnumerator Run(string name, double maxSecs, Action<Lab, GameSession, LobbyMode, PlayerBody> step, string godot)
        {
            using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            var lab = new Lab();
            int ticks = 0;
            while (!lab.Done && ticks < maxSecs * 60)
            {
                for (int i = 0; i < 60 && !lab.Done; i++, ticks++)
                {
                    if (gs.Mode is LobbyMode y && gs.PlayersByPeer.TryGetValue(1, out var ip) && ip is PlayerBody me)
                    {
                        lab.Prev = lab.T;
                        lab.T += 1.0 / 60.0;
                        gs.Inputs[1] = new InputFrame { Aim = me.Aim, CamOrigin = GdVec.Inf };
                        step(lab, gs, y, me);
                    }
                    else if (gs.ModeId != "lobby")
                        step(lab, gs, null!, null!);
                    gs.Tick();
                }
                yield return null;
            }
            lab.M["ok"] = lab.Ok;
            Debug.Log("PCLAB " + name + " " + GdJson.Stringify(Gd(lab.M)) + "   (Godot: " + godot + ")");
            Assert.IsTrue(lab.Done, name + ": timed out");
            Assert.IsTrue(lab.Ok, name + " failed: " + GdJson.Stringify(Gd(lab.M)));
        }

        static GdDict<string, object?> Gd(Dictionary<string, object?> m)
        {
            var d = new GdDict<string, object?>();
            foreach (var kv in m)
                if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                    d[kv.Key] = kv.Value is float f ? Math.Round(f, 2) : kv.Value is double x ? Math.Round(x, 2) : kv.Value;
            return d;
        }

        static void Put(IEntity e, Vec3 pos, Vec3? rotDeg = null)
        {
            e.Position = pos;
            e.Rotation = rotDeg == null ? Quat.Identity : GdSpace.EulerDegToUnity(rotDeg.Value).ToGd();
            e.Velocity = Vec3.Zero;
            e.AngularVelocity = Vec3.Zero;
            e.LastV = Vec3.Zero;
        }

        /// <summary>yard_lab.gd:72-74 _hold: put it in front of me and grab it.</summary>
        /// <summary>yard_lab.gd:67-69 _hold: the thing put in front of you and grabbed in the same frame. Godot's grab ray
        /// (player.gd _grab: chest to the thing, the grip where it hits) runs on the physics state from before the put,
        /// so it misses and the grip is the thing's centre (grab_local (0, 0, 0), probed); Unity's ray sees the moved
        /// collider and grips its near skin, which held the hoop ball a radius (0.2 m) further out and lower than
        /// Godot's. The labs grip the centre like Godot's.</summary>
        static void Hold(PlayerBody me, IEntity e, Vec3 off)
        {
            Put(e, me.Position + off);
            me.DoGrab((EntityBase)e);
            me.GrabLocal = Vec3.Zero;
        }

        // ------------------------------------------------------------------ level audits

        /// <summary>hitbox_trees_lobby: the yard's 5 trees are solid on every peer and as thick as the drawn trunk: rays
        /// from 8 sides at knee and chest height hit the tree's own collider no further out than the mesh (+5 cm).</summary>
        [UnityTest]
        public IEnumerator HitboxTrees() => Run("hitbox_trees_lobby", 2, (lab, gs, y, me) =>
        {
            if (!lab.At(0.5))
                return;
            float[] meshR = { 0.33f, 0.30f };
            var bad = new List<string>();
            double rMin = 9, rMax = 0;
            foreach (var c in YardLayout.Trees)
                for (int hi = 0; hi < 2; hi++)
                {
                    float h = hi == 0 ? 0.8f : 1.5f;
                    for (int k = 0; k < 8; k++)
                    {
                        var d = new Vec3((float)Math.Cos(Math.PI * 2 * k / 8), 0, (float)Math.Sin(Math.PI * 2 * k / 8));
                        var from = c + new Vec3(0, h, 0) + d * 3.0f;
                        var buf = new RaycastHit[16];
                        int nh = gs.PhysicsScene.Raycast(from.ToUnity(), (-d).ToUnity(), buf, 3.0f);
                        double r = -1;
                        float best = 9;
                        for (int hx = 0; hx < nh; hx++)
                            if (buf[hx].collider.name == "tree" && buf[hx].distance < best)
                            {
                                best = buf[hx].distance;
                                var p = buf[hx].point.ToGd();
                                r = new System.Numerics.Vector2(p.X - c.X, p.Z - c.Z).Length();
                            }
                        rMin = Math.Min(rMin, r);
                        rMax = Math.Max(rMax, r);
                        if (r < 0.02 || r > meshR[hi] + 0.05)
                            bad.Add(GdFormat.F("(%.1f,%.1f) y%.1f dir%d r=%.2f", (double)c.X, (double)c.Z, (double)h, (long)k, r));
                    }
                }
            lab.M["trees"] = (long)YardLayout.Trees.Length;
            lab.M["trunk_r"] = new List<object?> { Math.Round(rMin, 2), Math.Round(rMax, 2) };
            lab.M["bad"] = string.Join(" ", bad);
            lab.Ok = bad.Count == 0;
            lab.Done = true;
        }, "trees 5, trunk_r [0.21, 0.31], mesh_r [0.33, 0.30], bad []");

        /// <summary>walls_lobby (scripts/wall_audit.gd): the host flung outward in 16 directions at 32 m/s and 15 m/s up,
        /// from its spawn and from the middle of the yard: nobody gets out of the walled yard (-32..32 x -20..28).</summary>
        [UnityTest]
        public IEnumerator Walls()
        {
            using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 60; i++)
                gs.Tick();
            yield return null;
            var m = (LobbyMode)gs.Mode!;
            var host = (PlayerBody)gs.PlayersByPeer[1];
            var starts = new List<Vec3> { host.Position, new Vec3(0, 1.5f, 4) };
            int outN = 0, fell = 0, flings = 0;
            double maxD = 0;
            var esc = new List<string>();
            foreach (var st in starts)
                for (int k = 0; k < 16; k++)
                {
                    double a = Math.PI * 2.0 * k / 16;
                    m.Respawn(host, st);
                    host.Velocity = new Vec3((float)(Math.Cos(a) * 32.0), 15f, (float)(Math.Sin(a) * 32.0));
                    flings++;
                    bool gone = false;
                    for (int i = 0; i < 192 && !gone; i++)   // (FLING_T 3.2 s)
                    {
                        gs.Inputs[1] = InputFrame.Of(System.Numerics.Vector2.Zero, Buttons.None);
                        gs.Tick();
                        var p = host.Position;
                        maxD = Math.Max(maxD, new System.Numerics.Vector2(p.X - Y.Center.X, p.Z - Y.Center.Z).Length());
                        if (p.X < Y.X0 - 0.3 || p.X > Y.X1 + 0.3 || p.Z < Y.Z0 - 0.3 || p.Z > Y.Z1 + 0.3)
                        {
                            outN++;
                            esc.Add(GdFormat.F("%d@%.1f,%.1f", (long)k, (double)p.X, (double)p.Z));
                            gone = true;
                        }
                        else if (p.Y < m.KillY)
                        {
                            fell++;
                            gone = true;
                        }
                    }
                    yield return null;
                }
            Debug.Log(GdFormat.F("PCLAB walls_lobby: flings %d, out %d, fell %d, max_d %.1f, esc [%s]   (Godot: out 0, fell 12 of 32 (inside the walls), max_d 41.2)",
                (long)flings, (long)outN, (long)fell, maxD, string.Join(" ", esc)));
            Assert.AreEqual(0, outN, "nobody leaves the yard");
        }

        /// <summary>unstuck_lobby (bugs_lab.gd): stuck far out of bounds in the air, unstuck puts you back in the yard
        /// on the nearest spot with floor and room (Godot: (20, 1, 3)), standing on a floor a second later.</summary>
        [UnityTest]
        public IEnumerator Unstuck() => Run("unstuck_lobby", 6, (lab, gs, y, me) =>
        {
            if (lab.At(2.0))
            {
                lab.M["from"] = Arr(me.Position);
                y.Respawn(me, new Vec3(260, 6, 260));
                var to = y.UnstuckPoint(me);
                y.Unstuck(me, to);
                lab.M["to"] = Arr(to);
            }
            else if (lab.At(3.0))
            {
                var now = me.Position;
                var hit = gs.Physics.Ray(now, now - new Vec3(0, 5, 0), 1, new[] { me.Eid });
                double gap = hit != null ? now.Y - hit.Value.Position.Y : 99;
                lab.M["now"] = Arr(now);
                lab.M["floor_gap"] = gap;
                var to = (List<object?>)lab.M["to"]!;
                bool near = new System.Numerics.Vector2(now.X - (float)(double)to[0]!, now.Z - (float)(double)to[2]!).Length() < 2.0;
                lab.Ok = near && gap < 1.6 && now.Y > y.KillY + 1.0 && Math.Abs((double)to[0]! - 20.0) < 0.01 && Math.Abs((double)to[2]! - 3.0) < 0.01;
                lab.Done = true;
            }
        }, "to [20, 1, 3], floor_gap 0.85, ok");

        static List<object?> Arr(Vec3 v) => new List<object?> { Math.Round(v.X, 2), Math.Round(v.Y, 2), Math.Round(v.Z, 2) };

        // ------------------------------------------------------------------ yard_lab.gd

        /// <summary>yard_hoop (yard_lab.gd:236-268): a ball dropped through the hoop counts (SWISH, streak 1, best 1);
        /// then three real throws from around the free-throw line, each aimed by searching camera pitch and wind-up
        /// for an arc that drops through the rim (_swish_err), make at least 2.</summary>
        [UnityTest]
        public IEnumerator Hoop() => HoopLab(false);

        /// <summary>yard_hoop's real throws (three from the line, a searched pitch + wind-up each; Godot: throw_make 2).
        /// Was ignored: the ball rode 18 cm further / 6 cm lower than Godot's because the lab's grab gripped its skin,
        /// not its centre (see Hold).</summary>
        [UnityTest]
        public IEnumerator HoopThrows() => HoopLab(true);

        static IEnumerator HoopLab(bool throws) => Run(throws ? "yard_hoop" : "yard_hoop (drop)", 20, (lab, gs, y, me) =>
        {
            var cg = y.Courts.R;
            var b0 = gs.Entities.TryGetValue(cg.Balls[0], out var e0) ? e0 : null;
            var b1 = gs.Entities.TryGetValue(cg.Balls[1], out var e1) ? e1 : null;
            if (b0 == null || b1 == null)
                return;
            var hoop = Y.Hoop;
            // (diagnostics: where ball 1 crosses the rim plane going down)
            if (lab.M.TryGetValue("_py", out var pyo) && (double)pyo! >= hoop.Y && b1.Position.Y < hoop.Y)
            {
                if (!lab.M.ContainsKey("cross"))
                    lab.M["cross"] = new List<object?>();
                ((List<object?>)lab.M["cross"]!).Add(Math.Round(new System.Numerics.Vector2(b1.Position.X - hoop.X, b1.Position.Z - hoop.Z).Length(), 2));
            }
            lab.M["_py"] = (double)b1.Position.Y;

            if (lab.At(0.3))
            {
                y.Respawn(me, new Vec3(hoop.X, 1.0f, hoop.Z + 4.6f));
                Put(b0, hoop + new Vec3(0, 0.9f, 0));
                b0.Velocity = new Vec3(0, -1.0f, 0);
                b0.Meta["last_toucher"] = 1L;
                cg.Shot[b0.Eid] = 1;
            }
            else if (lab.At(1.5))
            {
                lab.M["drop_make"] = (long)cg.Makes;
                lab.M["swish"] = (long)cg.Swishes;
                lab.M["streak"] = (long)cg.Streak.Get(1, 0);
                lab.M["best"] = (long)cg.BestN;
            }
            if (!throws && lab.At(1.6))
            {
                lab.Ok = (long)lab.M["drop_make"]! == 1 && (long)lab.M["swish"]! == 1 && (long)lab.M["streak"]! == 1 && (long)lab.M["best"]! == 1;
                lab.Done = true;
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                double t0 = 1.6 + i * 3.0;
                if (lab.At(t0))
                {
                    y.Respawn(me, new Vec3(hoop.X + new[] { 0.0f, -2.5f, 2.0f }[i], 1.0f, hoop.Z + new[] { 4.6f, 4.0f, 5.5f }[i]));
                    Hold(me, b1, new Vec3(0, 0.45f, -0.9f));
                }
                else if (lab.At(t0 + 0.6))
                {
                    lab.M["held" + i] = me.GrabTarget != null;
                    if (me.GrabTarget == null)
                        continue;
                    double bestE = 1e9, bestC = 0;
                    var bestAim = me.Aim;
                    var to = hoop - me.Position;
                    var flat = Vec3.Normalize(new Vec3(to.X, 0, to.Z));
                    me.AimFlat = flat;
                    for (int pi = 0; pi < 60; pi++)
                    {
                        double pitch = Math.Min(-0.3 + pi * 0.02, 40.0 * Math.PI / 180.0);
                        me.Aim = Vec3.Normalize(flat * (float)Math.Cos(pitch) + Vec3.UnitY * (float)Math.Sin(pitch));
                        for (int ci = 0; ci < 101; ci++)
                        {
                            double e = SwishErr(b1.Position, me.ThrowVelocity(ci / 100.0, (EntityBase)b1));
                            if (e < bestE)
                            {
                                bestE = e;
                                bestAim = me.Aim;
                                bestC = ci / 100.0;
                            }
                        }
                    }
                    me.Aim = bestAim;   // (no input frame, like yard_lab.gd: one with an aim turns a carrier to face it, player.gd:415, and the next throw would start facing this one's way)
                    lab.M["err" + i] = bestE;
                    lab.M["c" + i] = bestC;
                    me.Throw(bestC);
                }
            }
            if (lab.At(15.0))
            {
                lab.M["throw_make"] = (long)(cg.Makes - (long)lab.M["drop_make"]!);
                lab.M["streak_after"] = (long)cg.Streak.Get(1, 0);
                lab.M["thrown_swishes"] = (long)(cg.Swishes - (long)lab.M["swish"]!);
                lab.Ok = (long)lab.M["drop_make"]! == 1 && (long)lab.M["swish"]! == 1 && (long)lab.M["streak"]! == 1 && (long)lab.M["best"]! == 1
                    && (long)lab.M["throw_make"]! >= 2;
                lab.Done = true;
            }
        }, "drop_make 1, swish 1, streak 1, best 1, throw_make 2, ok");

        /// <summary>yard_lab.gd:272-288 _swish_err: how far from the rim centre an arc crosses the rim plane going down
        /// (+1 for a flat shot that clangs; 1e9 = never).</summary>
        static double SwishErr(Vec3 p0, Vec3 v0)
        {
            var p = p0;
            var v = v0;
            for (int i = 0; i < 400; i++)
            {
                var nv = (v + new Vec3(0, -9.8f / 120f, 0)) * (float)(1.0 - 0.15 / 120.0);
                var np = p + (v + nv) * (0.5f / 120f);
                if (p.Y >= Y.Hoop.Y && np.Y < Y.Hoop.Y)
                {
                    double steep = -nv.Y / Math.Max(new System.Numerics.Vector2(nv.X, nv.Z).Length(), 0.1);
                    return new System.Numerics.Vector2(np.X - Y.Hoop.X, np.Z - Y.Hoop.Z).Length() + (steep > 1.3 ? 0.0 : 1.0);
                }
                if (np.Z < Y.BackboardZ)
                    return 1e9;
                p = np;
                v = nv;
            }
            return 1e9;
        }

        static int Standing(LobbyMode y)
        {
            var cg = y.Courts.R;
            int n = 0;
            for (int i = 0; i < cg.Pins.Count; i++)
            {
                var b = y.World.Alive(cg.Pins[i]);
                if (b != null && !b.Freeze && !SmuckoDome.Core.Yard.CourtRules.PinDown(b, cg.PinSpots[i]))
                    n++;
            }
            return n;
        }

        /// <summary>yard_bowl (yard_lab.gd:291-319): a rolled ball knocks pins down, the frame is scored, the pins reset
        /// (also after a hand knock), the ball goes back to the return.</summary>
        [UnityTest]
        public IEnumerator Bowl() => Run("yard_bowl", 22, (lab, gs, y, me) =>
        {
            var cg = y.Courts.R;
            var ball = gs.Entities.TryGetValue(cg.BowlBall, out var bb) ? bb : null;
            if (ball == null)
                return;
            if (lab.At(0.3))
                y.Respawn(me, new Vec3((float)Y.LaneX + 1.8f, 1.0f, (float)Y.FoulZ + 1.0f));
            if (lab.At(0.5) || (lab.At(7.0) && cg.BowlLog.Count == 1 && cg.BowlRoll == 1))
            {
                Put(ball, new Vec3((float)Y.LaneX + (lab.T < 1.0 ? 0.55f : 0f), 0.3f, (float)Y.FoulZ - 1.0f));
                ball.Velocity = new Vec3(0, 0, -9.0f);
                ball.Meta["last_toucher"] = 1L;
            }
            if (lab.At(13.0))
            {
                var rolls = new List<object?>();
                foreach (var r in cg.BowlLog)
                    rolls.Add(new List<object?> { r.What, (long)r.Down });
                lab.M["rolls"] = rolls;
                lab.M["first_down"] = (long)(cg.BowlLog.Count > 0 ? cg.BowlLog[0].Down : 0);
                lab.M["resets"] = (long)cg.Resets;
                lab.M["standing"] = (long)Standing(y);
                var p0 = gs.Entities[cg.Pins[0]];
                Put(p0, p0.Position + new Vec3(0.3f, 0, 0), new Vec3(90, 0, 0));   // knocked by hand
            }
            else if (lab.At(19.0))
            {
                lab.M["standing_after_knock"] = (long)Standing(y);
                lab.M["ball_home"] = Vec3.Distance(ball.Position, Y.BallHome) < 0.6f;
                long total = 0;
                foreach (var r in cg.BowlLog)
                    total += r.Down;
                lab.M["frame_down"] = total;
                lab.Ok = (long)lab.M["first_down"]! >= 1 && cg.BowlLog.Count >= 1 && (long)lab.M["resets"]! >= 1 && (long)lab.M["standing"]! == cg.Pins.Count
                    && (long)lab.M["standing_after_knock"]! == cg.Pins.Count && (bool)lab.M["ball_home"]!;
                lab.Done = true;
            }
        }, "rolls [[2 pins, 2], [SPARE!, 4]], first_down 2, resets 1, standing 6, standing_after_knock 6, ball_home, ok");

        static void ThrowBag(Lab lab, LobbyMode y, PlayerBody me, int i, Vec3 target, Vec3 from, double t0)
        {
            var th = y.Throws.R;
            if (lab.At(t0))
            {
                y.Respawn(me, from);
                var b = y.World.Entity(th.Bags[i % th.Bags.Count]);
                if (b != null)
                    Hold(me, b, new Vec3(0, 0.3f, -0.7f));
            }
            else if (lab.At(t0 + 0.5) && me.GrabTarget != null)
                me.ThrowAt(target);
        }

        /// <summary>yard_cornhole (yard_lab.gd:334-357): a bag dropped in the hole scores 3; four real throws from the line
        /// land on the board / in the hole; the bags walk themselves back to the line.</summary>
        [UnityTest]
        public IEnumerator Cornhole() => Run("yard_cornhole", 18, (lab, gs, y, me) =>
        {
            var th = y.Throws.R;
            var line = new Vec3(Y.Hole.X, 1.0f, (float)Y.ThrowLineZ + 0.3f);
            if (lab.At(0.3))
            {
                var b = y.World.Entity(th.Bags[0])!;
                th.Thrown[b.Eid] = new SmuckoDome.Core.Yard.ThrowRules.Throw { By = 1, T = 0.0, Cans = 0 };
                Put(b, Y.Hole + new Vec3(0, 0.8f, 0));
            }
            else if (lab.At(2.0))
            {
                lab.M["drop_hole"] = (long)th.Holes;
                lab.M["pts_after_drop"] = (long)th.Points.Get(1, 0);
            }
            for (int i = 0; i < 4; i++)
                ThrowBag(lab, y, me, i + 1, i % 2 == 0 ? Y.Hole : Y.HoleBoard + new Vec3(0, (float)Y.BoardH, 0.4f), line, 2.2 + i * 3.0);
            if (lab.At(15.0))
            {
                lab.M["holes"] = (long)th.Holes;
                lab.M["on_board"] = (long)th.OnBoardN;
                lab.M["points"] = (long)th.Points.Get(1, 0);
                lab.M["thrown_scores"] = (long)(th.Holes - (long)lab.M["drop_hole"]! + th.OnBoardN);
                long home = 0;
                foreach (int id in th.Bags)
                {
                    var b = y.World.Entity(id);
                    if (b != null && Vec3.Distance(b.Position, th.Homes[id]) < 0.6f)
                        home++;
                }
                lab.M["bags_home"] = home;
                lab.Ok = (long)lab.M["drop_hole"]! == 1 && (long)lab.M["pts_after_drop"]! == 3 && (long)lab.M["thrown_scores"]! >= 1 && home >= 3;
                lab.Done = true;
            }
        }, "drop_hole 1, pts_after_drop 3, holes 3, on_board 2, thrown_scores 4, bags_home 4, ok");

        /// <summary>yard_cans (yard_lab.gd:360-379): real throws knock cans off the plank; all down = the moment, then they
        /// stand back up.</summary>
        [UnityTest]
        public IEnumerator Cans() => Run("yard_cans", 20, (lab, gs, y, me) =>
        {
            var th = y.Throws.R;
            var from = new Vec3(Y.CanPlank.X, 1.0f, (float)Y.ThrowLineZ + 0.3f);
            for (int i = 0; i < 4; i++)
            {
                var c = th.CanSpots[new[] { 2, 0, 4, 1 }[i]];
                if (th.AllDown < 0.0 || lab.T < 2.0)
                    ThrowBag(lab, y, me, 2 + (i % 2), c + new Vec3(0, 0.05f, 0), from, 0.5 + i * 2.5);
            }
            if (lab.At(10.5))
            {
                lab.M["knocked"] = (long)th.CansDown();
                lab.M["clears_by_throws"] = (long)th.Clears;
                for (int i = 0; i < th.Cans.Count; i++)   // finish the job by hand so the all-down moment and the reset run
                {
                    var e = y.World.Alive(th.Cans[i]);
                    if (e != null && !SmuckoDome.Core.Yard.ThrowRules.CanDown(e, th.CanSpots[i]))
                        Put(y.World.Entity(th.Cans[i])!, e.Pos + new Vec3(0, -0.5f, 0.6f), new Vec3(90, 0, 0));
                }
            }
            else if (lab.At(12.0))
                lab.M["clears"] = (long)th.Clears;
            else if (lab.At(17.0))
            {
                lab.M["standing_after"] = (long)(th.Cans.Count - th.CansDown());
                lab.M["resets"] = (long)th.CanResets;
                lab.Ok = ((long)lab.M["knocked"]! >= 1 || (long)lab.M["clears_by_throws"]! >= 1) && (long)lab.M["clears"]! >= 1
                    && (long)lab.M["standing_after"]! == th.Cans.Count && th.CanResets >= 1;
                lab.Done = true;
            }
        }, "knocked 4, clears_by_throws 0, clears 1, standing_after 5, resets 1, ok");

        /// <summary>yard_kart (yard_lab.gd:79-104): hop in a kart (Use), drive it, flip it upside down with the driver in
        /// (it comes home, the driver is out), leave it out away from its bay (abandon timer shortened as the lab does).</summary>
        [UnityTest]
        public IEnumerator Kart() => Run("yard_kart", 14, (lab, gs, y, me) =>
        {
            var tg = y.Toys.R;
            var kart = y.Toys.SlotEntity("kart");
            if (kart == null)
                return;
            var home = tg.Slots[(int)GdVar.Int(kart.Meta["slot"])].Home;
            if (lab.At(0.2))
                y.Respawn(me, home + new Vec3(0, 0.4f, -1.6f));
            else if (lab.T > 0.6 && lab.T < 0.75)
                gs.Inputs[1] = new InputFrame { Aim = me.Aim, CamOrigin = GdVec.Inf, Held = Buttons.Use };
            else if (lab.At(0.9))
            {
                lab.M["entered"] = me.Vehicle == kart;
                lab.M["_x"] = kart.Position;
            }
            else if (lab.T > 0.9 && lab.T < 3.4)
                gs.Inputs[1] = new InputFrame { Move = new System.Numerics.Vector2(0, -1), Raw = new System.Numerics.Vector2(0, -1), Human = true,
                    Aim = Vec3.Normalize(new Vec3(0, -0.3f, -1)), CamOrigin = GdVec.Inf };
            else if (lab.At(3.5))
            {
                var x = (Vec3)lab.M["_x"]!;
                lab.M["drove"] = (double)new System.Numerics.Vector2(kart.Position.X - x.X, kart.Position.Z - x.Z).Length();
                Put(kart, kart.Position + Vec3.UnitY * 1.0f, new Vec3(0, 0, 180));   // upside down, driver still in
            }
            else if (lab.At(8.0))
            {
                lab.M["flip_home"] = Vec3.Distance(kart.Position, home) < 1.0f && Vec3.Transform(Vec3.UnitY, kart.Rotation).Y > 0.9f;
                lab.M["driver_out"] = me.Vehicle == null;
                tg.AbandonV = 2.0;
                Put(kart, new Vec3(-15, 0.6f, 12));
            }
            else if (lab.At(11.5))
            {
                lab.M["abandon_home"] = Vec3.Distance(kart.Position, home) < 1.0f;
                lab.M["returns"] = (long)tg.Returns;
                var m = lab.M;
                lab.Ok = (bool)m["entered"]! && (double)m["drove"]! > 6.0 && (bool)m["flip_home"]! && (bool)m["driver_out"]! && (bool)m["abandon_home"]!;
                lab.Done = true;
            }
        }, "entered, drove 29.58, flip_home, driver_out, abandon_home, returns 2, ok");

        /// <summary>yard_rpg (yard_lab.gd:164-189): hold the foam rocket launcher, hold Slap: one rocket (the cooldown),
        /// it blasts a dummy back and knocks it over.</summary>
        [UnityTest]
        public IEnumerator Rpg() => Run("yard_rpg", 6, (lab, gs, y, me) =>
        {
            var rpg = y.Toys.SlotEntity("rpg");
            if (rpg == null)
                return;
            var f = new Vec3(0, 0, -1);
            var a = Vec3.Normalize(f * (float)Math.Cos(22.0 * Math.PI / 180.0) + new Vec3(0, -1, 0) * (float)Math.Sin(22.0 * Math.PI / 180.0));
            if (lab.At(0.2))
            {
                y.Respawn(me, new Vec3(20, 1.0f, 3));
                gs.SpawnAt("player", new Vec3(20, 1.0f, -2.5f), Quat.Identity, new GdDict<string, object?> { ["peer"] = 902L, ["name"] = "Dummy" });
            }
            var dummy = gs.PlayersByPeer.TryGetValue(902, out var dp) ? dp : null;
            if (dummy == null)
                return;
            if (lab.At(0.5))
            {
                Hold(me, rpg, new Vec3(0, 0.3f, -0.9f));
                lab.M["_x"] = dummy.Position;
                lab.M["moved"] = 0.0;
                lab.M["knocked"] = false;
            }
            else if (lab.T > 0.6 && lab.T < 4.0)
                gs.Inputs[1] = new InputFrame { Aim = a, CamOrigin = GdVec.Inf, Held = lab.T >= 1.2 && lab.T < 1.8 ? Buttons.Slap : Buttons.None };
            if (lab.T > 1.2 && lab.T < 4.0)
            {
                var x = (Vec3)lab.M["_x"]!;
                lab.M["moved"] = Math.Max((double)lab.M["moved"]!, new System.Numerics.Vector2(dummy.Position.X - x.X, dummy.Position.Z - x.Z).Length());
                lab.M["knocked"] = (bool)lab.M["knocked"]! || dummy.Knocked > 0.0;
            }
            if (lab.At(1.8))
                lab.M["rockets_in_hold"] = (long)y.Toys.Rockets;
            else if (lab.At(4.0))
            {
                lab.M["blasts"] = (long)y.Toys.R.Blasts;
                lab.M["holding"] = me.GrabTarget == rpg;
                lab.Ok = (long)lab.M["rockets_in_hold"]! == 1 && (long)lab.M["blasts"]! >= 1 && (double)lab.M["moved"]! > 2.0 && (bool)lab.M["knocked"]!;
                lab.Done = true;
            }
        }, "rockets_in_hold 1, blasts 1, moved 16.33, knocked, holding false, ok");

        /// <summary>yard_paint (yard_lab.gd:196-234): hold a paint marker and Slap for 1.5 s at a dummy 6 m away: the shots
        /// hit and nudge it and the paint sticks (the host draws it); back on the rack the marker refills; empty, it fires
        /// nothing and says OUT OF PAINT.</summary>
        [UnityTest]
        public IEnumerator Paint() => Run("yard_paint", 8, (lab, gs, y, me) =>
        {
            var tg = y.Toys;
            var gun = tg.SlotEntity("paintgun");
            if (gun == null)
                return;
            var f = new Vec3(0, 0, -1);
            var a = Vec3.Normalize(f * (float)Math.Cos(22.0 * Math.PI / 180.0) + new Vec3(0, -1, 0) * (float)Math.Sin(22.0 * Math.PI / 180.0));
            int slot = (int)GdVar.Int(gun.Meta["slot"]);
            var off = new Vec3(0, 0.3f, -0.9f);
            if (lab.At(0.2))
            {
                y.Respawn(me, new Vec3(20, 1.0f, 3));
                gs.SpawnAt("player", new Vec3(20, 1.0f, -3), Quat.Identity, new GdDict<string, object?> { ["peer"] = 902L, ["name"] = "Dummy",
                    ["color"] = new List<object?> { 0.5, 0.5, 0.5 } });
            }
            var dummy = gs.PlayersByPeer.TryGetValue(902, out var dp) ? dp : null;
            if (dummy == null)
                return;
            if (lab.At(0.5))
            {
                Hold(me, gun, off);
                lab.M["_x"] = dummy.Position;
            }
            else if (lab.T > 1.0 && lab.T < 2.5)
                gs.Inputs[1] = new InputFrame { Aim = a, CamOrigin = GdVec.Inf, Held = Buttons.Slap };
            else if (lab.At(3.0))
            {
                lab.M["shots"] = (long)tg.PaintShots;
                lab.M["hits"] = (long)tg.PaintHits;
                lab.M["splats"] = (long)tg.Splats;
                long blobs = 0;
                foreach (var kv in tg.Paint)
                    blobs += kv.Value.Count;
                lab.M["paint_blobs_drawn"] = blobs;   // (the host's own copy: blobs stuck on the dummy)
                lab.M["ammo_after"] = (long)tg.R.Ammo[slot];
                var x = (Vec3)lab.M["_x"]!;
                lab.M["nudge"] = (double)new System.Numerics.Vector2(dummy.Position.X - x.X, dummy.Position.Z - x.Z).Length();
                y.Respawn(me, Y.Rack + new Vec3(-2.5f, 1.0f, 1.6f));
                Hold(me, gun, off);   // (teleporting drops it: hand it back)
            }
            else if (lab.At(5.5))
            {
                lab.M["ammo_refilled"] = (long)tg.R.Ammo[slot];
                tg.R.Ammo[slot] = 0.0;
                y.Respawn(me, new Vec3(20, 1.0f, 3));
                Hold(me, gun, off);
            }
            else if (lab.T > 6.0 && lab.T < 6.5)
                gs.Inputs[1] = new InputFrame { Aim = a, CamOrigin = GdVec.Inf, Held = Buttons.Slap };
            else if (lab.At(6.6))
            {
                var m = lab.M;
                m["dry_warned"] = tg.DryT.ContainsKey(1);
                m["shots_dry"] = (long)tg.PaintShots - (long)m["shots"]!;
                lab.Ok = (long)m["shots"]! >= 6 && (long)m["hits"]! >= 1 && (long)m["ammo_after"]! <= Y.PaintMax - 6 && (long)m["ammo_refilled"]! == Y.PaintMax
                    && (bool)m["dry_warned"]! && (long)m["shots_dry"]! == 0 && (double)m["nudge"]! > 0.3;
                lab.Done = true;
            }
        }, "ammo_after 15, ammo_refilled 25, dry_warned, hits 10, nudge 1.39, paint_blobs_drawn 10, shots 10, shots_dry 0, splats 0, ok");

        /// <summary>yard_balloon (yard_lab.gd:108-161): 1 then 3 balloons lift you, never above the ceiling; a 4th is
        /// refused; letting go one by one (Use) = a gentle fall; they float back to the post; a slap pops one.</summary>
        [UnityTest]
        public IEnumerator Balloon() => Run("yard_balloon", 24, (lab, gs, y, me) =>
        {
            var tg = y.Toys.R;
            var bs = new IEntity?[4];
            for (int i = 0; i < 4; i++)
                bs[i] = y.Toys.SlotEntity("balloon", i);
            if (Array.IndexOf(bs, null) >= 0 && lab.T < 12.0)
                return;
            var off = new Vec3(0, 0.3f, -0.9f);
            if (lab.At(0.2))
            {
                y.Respawn(me, Y.BalloonPost + new Vec3(0, 1.0f, 1.5f));
                lab.M["max_y"] = 0.0;
                lab.M["min_vy"] = 0.0;
            }
            if (lab.T > 0.3)
                lab.M["max_y"] = Math.Max((double)lab.M["max_y"]!, me.Position.Y);
            if (lab.At(0.5))
                Hold(me, bs[0]!, off);
            else if (lab.At(2.2))
            {
                lab.M["n1"] = (long)tg.BalloonsOf(1);
                lab.M["rise1"] = (double)me.Velocity.Y;
                Hold(me, bs[1]!, off);
            }
            else if (lab.At(2.4))
                Hold(me, bs[2]!, off);
            else if (lab.At(3.6))
            {
                lab.M["n3"] = (long)tg.BalloonsOf(1);
                lab.M["rise3"] = (double)me.Velocity.Y;
                Hold(me, bs[3]!, off);
            }
            else if (lab.At(4.0))
                lab.M["n_after_4th"] = (long)tg.BalloonsOf(1);
            else if (lab.At(11.0))
                lab.M["hover_y"] = (double)me.Position.Y;
            else if (lab.T > 11.2 && lab.T < 13.2)
            {
                int k = (int)((lab.T - 11.2) / 0.25);
                gs.Inputs[1] = new InputFrame { Aim = me.Aim, CamOrigin = GdVec.Inf, Held = k % 2 == 0 ? Buttons.Use : Buttons.None };   // let go, one by one
            }
            if (lab.T > 11.2 && lab.T < 22.0 && me.Ground() == null)
                lab.M["min_vy"] = Math.Min((double)lab.M["min_vy"]!, me.Velocity.Y);
            if (lab.At(13.4))
                lab.M["n_left"] = (long)tg.BalloonsOf(1);
            else if (lab.At(21.0))
            {
                lab.M["landed"] = me.Ground() != null;
                long homeOk = 0;
                foreach (var b in bs)
                    if (b != null && b.Valid && Vec3.Distance(b.Position, tg.Slots[(int)GdVar.Int(b.Meta["slot"])].Home) < 1.5f)
                        homeOk++;
                lab.M["back_on_post"] = homeOk;
                Hold(me, bs[0]!, off);
            }
            else if (lab.At(21.5))
            {
                lab.M["n_before_slap"] = (long)tg.BalloonsOf(1);
                y.OnSlapBalloons(902, me);
                lab.M["pops"] = (long)tg.Pops;
                lab.M["n_after_slap"] = (long)tg.BalloonsOf(1);
                var m = lab.M;
                lab.Ok = (long)m["n1"]! == 1 && (double)m["rise1"]! > 0.5 && (long)m["n3"]! == 3 && (double)m["rise3"]! > (double)m["rise1"]! + 0.5
                    && (long)m["n_after_4th"]! == 3 && (double)m["max_y"]! <= Y.MaxH + 0.05 && (double)m["hover_y"]! > Y.MaxH - 0.8
                    && (long)m["n_left"]! == 0 && (double)m["min_vy"]! > -(Y.FallV + 0.8) && (bool)m["landed"]! && (long)m["back_on_post"]! == 4
                    && (long)m["n_before_slap"]! == 1 && (long)m["n_after_slap"]! == 0 && (long)m["pops"]! == 1;
                lab.Done = true;
            }
        }, "n1 1, rise1 0.73, n3 3, rise3 2.55, n_after_4th 3, max_y 8.0, hover_y 8.0, n_left 0, min_vy -2.66, landed, back_on_post 4, pops 1, ok");

        /// <summary>yard_cleanup (yard_lab.gd:400-427): toys everywhere, then a match loads: no toy, ball, pin or garage
        /// vehicle survives the yard.</summary>
        [UnityTest]
        public IEnumerator Cleanup() => Run("yard_cleanup", 8, (lab, gs, y, me) =>
        {
            static long Toys(GameSession g)
            {
                long n = 0;
                foreach (var kv in g.Entities)
                    if (kv.Value != null && kv.Value.Valid && (kv.Value is IVehicle || (kv.Value is PropBody pb && pb.Data.ContainsKey("toy"))))
                        n++;
                return n;
            }
            if (gs.ModeId != "lobby")
            {
                if (lab.M.ContainsKey("_asked") && !lab.M.ContainsKey("_after_t"))
                    lab.M["_after_t"] = lab.T;
                lab.T += 1.0 / 60.0;
                if (lab.M.ContainsKey("_after_t") && lab.T - (double)lab.M["_after_t"]! > 2.0)
                {
                    lab.M["mode"] = gs.ModeId;
                    lab.M["toys_after"] = Toys(gs);
                    lab.Ok = (long)lab.M["balloons"]! == 2 && (long)lab.M["toys_before"]! > 25 && (long)lab.M["toys_after"]! == 0 && gs.ModeId == "tug";
                    lab.Done = true;
                }
                return;
            }
            if (lab.At(0.3))
                y.Respawn(me, Y.BalloonPost + new Vec3(0, 1.0f, 1.5f));
            else if (lab.At(0.5))
                Hold(me, y.Toys.SlotEntity("balloon", 0)!, new Vec3(0, 0.3f, -0.9f));
            else if (lab.At(0.8))
                Hold(me, y.Toys.SlotEntity("balloon", 1)!, new Vec3(0, 0.3f, -0.9f));
            else if (lab.At(1.5))
            {
                lab.M["balloons"] = (long)y.Toys.R.BalloonsOf(1);
                lab.M["toys_before"] = Toys(gs);
                lab.M["_asked"] = true;
                gs.RequestMode("tug");
            }
        }, "balloons 2, toys_before 37, toys_after 0, mode tug, ok");
    }
}
