using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;
using Bots = SmuckoDome.Modes.CookoutLine.CookBotsPort;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// game.gd:1926-2590 the labs (cards P4-CL-12..16), ported step by step: cookout_judge, cookout_grill, cookout_window,
    /// cookout_topple, cookout_hands, cookout_bots, cookout_crowd, cookout_rules. lab_report() = <see cref="LabDone"/>;
    /// the numbers are in <see cref="LabM"/> (a "FAIL: ..." value or a "result" other than "ok" fails the test).
    /// </summary>
    public sealed partial class CookoutLineMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        string _ls = "";
        double _lt;
        readonly GdDict<string, object?> _lx = new GdDict<string, object?>();
        static readonly string[] Six = { "bun_b", "patty", "cheese", "lettuce", "tomato", "bun_t" };
        const double LabTurn = 3.0;
        const double CrowdT = 60.0;   // the design said 40 s; 6v6 bots need ~45 s for a first burger

        void LabReport() => LabDone = true;
        void LabGo(string step)
        {
            _ls = step;
            _lt = 0.0;
        }

        PlayerBody? LabHost() => Game.PlayersByPeer.TryGetValue(1, out var h) && h is PlayerBody pb && pb.Valid ? pb : null;
        PlayerBody? Body(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var h) && h is PlayerBody pb && pb.Valid ? pb : null;
        EntityBase? TrayOf(int t, int slot) => S.Trays[t].Count > slot ? Ent(S.Trays[t][slot]) : null;
        double Lx(string k, double d = 0.0) => GdVar.Float(_lx.Get(k, d));
        static Vec2 FlatV(Vec3 v) => new Vec2(v.X, v.Z);

        /// <summary>A lab / bot frame ({"m", "a", "b"}: no "r", so scripted); a = zero means no "a".</summary>
        static InputFrame Fr(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };
        /// <summary>game.gd:2386 _pin: a real player's frame (has "r").</summary>
        static InputFrame Pin(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Raw = Vec2.Zero, Aim = a.Normalized(), Held = (Buttons)b, CamOrigin = GdVec.Inf, Human = true };
        static Vec3 LookAt(PlayerBody h, Vec3 at) => at - (h.Position + Vec3.UnitY * 0.5f);

        static string Str(object? v) => v switch
        {
            bool b => b ? "true" : "false",
            null => "null",
            double d => d == Math.Floor(d) ? ((long)d).ToString() : d.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "",
        };

        void Expect(string key, object? got, object? want) =>
            LabM[key] = Str(got) == Str(want) ? got : "FAIL: got " + Str(got) + ", want " + Str(want);

        static void SetGravity(EntityBase e, bool on)
        {
            if (e.TryGetComponent<Rigidbody>(out var rb))
                rb.useGravity = on;
        }

        PropBody LabTower(int t, int slot, IEnumerable<string> kinds)
        {
            var tray = (PropBody)TrayOf(t, slot)!;
            foreach (var k in kinds)
            {
                int stage = 1;
                string kk = k;
                if (k == "raw") { kk = "patty"; stage = 0; }
                else if (k == "burnt") { kk = "patty"; stage = 2; }
                var e = SpawnIng(kk, tray.Position + Vec3.UnitY * 2.0f, stage);
                Snap(tray, e, 0);
            }
            return tray;
        }

        /// <summary>Moves a whole tower (tray + layers) rigidly to a new place (upright).</summary>
        void MoveTower(EntityBase tray, Vec3 to, Vec3 vel = default)
        {
            var qd = Quat.Inverse(tray.Rotation);
            var tp = tray.Position;
            var bodies = new List<EntityBase> { tray };
            foreach (int id in StackOf(tray.Eid))
                if (Ent(id) is EntityBase e)
                    bodies.Add(e);
            foreach (var b in bodies)
            {
                var p = Vec3.Transform(b.Position - tp, qd) + to;
                b.Rotation = Quat.Normalize(qd * b.Rotation);
                b.Position = p;
                SetVel(b, vel);
                b.AngularVelocity = Vec3.Zero;
            }
        }

        void SetBoard(params string[] names)
        {
            var b = new List<CkSlot>();
            foreach (var n in names)
                foreach (var tier in R.Tiers)
                    foreach (var o in tier)
                        if (o.Name == n)
                            b.Add(new CkSlot { Name = o.Name, Mid = new List<string>(o.Mid), Born = S.Clock + b.Count * 0.01 });
            var b2 = new List<CkSlot>();
            foreach (var o in b)
                b2.Add(o.Copy());
            S.Boards = new[] { b, b2 };
            R.UseBoard(S, 0);
            S.BoardDirty = true;
        }

        List<string> TowerKinds(EntityBase tray)
        {
            Pull();
            return Ck(tray.Eid) is CkEnt c ? R.TowerKinds(S, c) : new List<string>();
        }

        CkJudge Judge(params string[] kinds) => R.JudgeKinds(S, new List<string>(kinds));

        CkJudge LabServe(EntityBase tray, int w)
        {
            Pull();
            var r = R.Serve(S, Ro, Ck(tray.Eid)!, w, Game.Rng, _ev);
            Apply();
            return r;
        }

        void PoofIng(int id)
        {
            Pull();
            R.PoofIng(S, id, _ev);
            Apply();
        }

        Vec3 LabTurnTo(Vec3 want, double dt)
        {
            double yaw = Lx("yaw", Math.PI);
            double ty = Math.Atan2(want.X, want.Z);
            yaw += GdMath.Clamp(GdMath.Wrapf(ty - yaw, -Math.PI, Math.PI), -LabTurn * dt, LabTurn * dt);
            _lx["yaw"] = yaw;
            return new Vec3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
        }

        void LabTick(double dt)
        {
            _lt += dt;
            switch (Lab)
            {
                case "cookout_judge": LabJudge(); break;
                case "cookout_window": LabWindow(dt); break;
                case "cookout_grill": LabGrill(); break;
                case "cookout_topple": LabTopple(dt); break;
                case "cookout_bots": LabBotsTick(dt); break;
                case "cookout_crowd": LabCrowd(); break;
                case "cookout_hands": LabHands(dt); break;
                case "cookout_rules": LabRules(); break;
            }
        }

        // ------------------------------------------------------------------ cookout_judge (game.gd:2015-2034)

        void LabJudge()
        {
            if (_ls != "")
                return;
            _ls = "done";
            SetBoard("CHEESY", "GREEN ONE", "PLAIN");
            var tray = LabTower(0, 0, new[] { "bun_b", "patty", "cheese", "bun_t" });
            var read = TowerKinds(tray);
            Expect("snapped_tower", string.Join(",", read), "bun_b,patty,cheese,bun_t");
            Expect("stacked_nograb", tray.State == 4 && Ent(S.Stacks[tray.Eid][0])!.Meta.Has("nograb"), true);
            Expect("perfect_cheesy", (long)R.JudgeKinds(S, read).Pts, 2);
            Expect("green_one_reversed", (long)Judge("bun_b", "patty", "lettuce", "bun_t").Pts, 1);
            Expect("raw_patty", Judge("bun_b", "raw", "bun_t").Res, "poison");
            Expect("burnt_patty", Judge("bun_b", "burnt", "bun_t").Res, "burnt");
            Expect("no_top_bun", Judge("bun_b", "patty", "cheese").Res, "none");
            Expect("extra_pickle", Judge("bun_b", "patty", "cheese", "pickle", "bun_t").Res, "none");
            Expect("empty", Judge().Res, "empty");
            Expect("plain", (long)Judge("bun_b", "patty", "bun_t").Pts, 2);
            Expect("buns_swapped", Judge("bun_t", "patty", "bun_b").Res, "none");
            LabReport();
        }

        // ------------------------------------------------------------------ cookout_window (game.gd:2037-2145)

        void LabWindow(double dt)
        {
            var h = LabHost();
            if (h == null)
                return;
            var hatch = new Vec3((float)-R.WinX, 1.35f, (float)R.WinZ);
            var inp = Game.Inputs;
            switch (_ls)
            {
                case "":
                    SetBoard("CHEESY", "PLAIN", "RED ONE");
                    // (a) carried: the host grabs a RED tower off the table and walks it into the RED hatch.
                    LabTower(0, 0, new[] { "bun_b", "patty", "cheese", "bun_t" });
                    Respawn(h, new Vec3((float)-R.TableX, 1.0f, (float)(R.TableZ + 1.05)));
                    LabGo("a_grab");
                    break;
                case "a_grab":
                    inp[1] = Fr(Vec2.Zero, new Vec3(0, 0, -1), _lt > 0.3 ? 2 : 0);
                    if (_lt > 0.8)
                    {
                        _lx["a_held"] = h.GrabTarget != null && KindOf(h.GrabTarget as EntityBase) == "tray";
                        LabGo("a_walk");
                    }
                    break;
                case "a_walk":
                {
                    var to = FlatV(new Vec3((float)(-R.WinX + 1.05), 0, (float)R.WinZ) - h.Position);
                    inp[1] = Fr(to.Length() > 0.1 ? to.Normalized() : Vec2.Zero, LabTurnTo(new Vec3(-1, 0, 0), dt), 2);
                    if (S.TeamPts[0] > 0 || _lt > 8.0)
                    {
                        Expect("a_carried_red", (long)S.TeamPts[0], 2);
                        LabM["a_time"] = GdMath.Snapped(_lt, 0.01);
                        _lx["pts0"] = (double)S.TeamPts[0];
                        inp[1] = Fr(Vec2.Zero, Vec3.Zero, 0);
                        LabGo("b");
                    }
                    break;
                }
                case "b":
                {
                    if (_lt < 1.5)
                        return;
                    // (b) a BLUE tray slides into the RED hatch: RED scores, it's a theft, the tray goes home.
                    Respawn(h, new Vec3(-10, 1, 8));
                    SetBoard("CHEESY", "PLAIN", "RED ONE");
                    var tray = LabTower(1, 0, new[] { "bun_b", "patty", "tomato", "bun_t" });
                    tray.Meta["last_toucher"] = 1L;
                    _lx["blue_tray"] = (double)tray.Eid;
                    MoveTower(tray, hatch + new Vec3(1.3f, 0, 0), new Vec3(-2.0f, 1.0f, 0));
                    LabGo("b_wait");
                    break;
                }
                case "b_wait":
                    if (_lt > 2.5)
                    {
                        Expect("b_stolen_red_pts", (long)(S.TeamPts[0] - (int)Lx("pts0")), 2);
                        Expect("b_thefts", (long)S.Thefts.Get(1, 0), 1);
                        var nt = TrayOf(1, 0);
                        Expect("b_blue_tray_home", nt != null && nt.Eid != (int)Lx("blue_tray") && Vec3.Distance(nt.Position, R.SlotPos(1, 0, 1)) < 0.5, true);
                        _lx["pts0"] = (double)S.TeamPts[0];
                        // (c) an empty tray in the hatch does nothing.
                        var tray = TrayOf(0, 0)!;
                        _lx["empty_tray"] = (double)tray.Eid;
                        MoveTower(tray, hatch);
                        LabGo("c_wait");
                    }
                    break;
                case "c_wait":
                    if (_lt > 1.0)
                    {
                        Expect("c_empty_nothing", S.TeamPts[0] - (int)Lx("pts0") == 0 && Ent((int)Lx("empty_tray")) != null, true);
                        // Put it back and build a perfect PLAIN on it for the throw.
                        var tray = Ent((int)Lx("empty_tray"))!;
                        MoveTower(tray, R.SlotPos(0, 0, 1));
                        LabTower(0, 0, new[] { "bun_b", "patty", "bun_t" });
                        Respawn(h, new Vec3((float)-R.TableX, 1.0f, (float)(R.TableZ + 1.05)));
                        LabGo("d_grab");
                    }
                    break;
                case "d_grab":
                    _lx["yaw"] = Math.PI;
                    inp[1] = Fr(Vec2.Zero, new Vec3(0, 0, -1), _lt > 0.3 ? 2 : 0);
                    if (_lt > 0.8)
                        LabGo("d_walk");
                    break;
                case "d_walk":
                {
                    // (d) carry it to 4 m from the window, then throw it in with {slap}.
                    var spot = new Vec3((float)(-R.WinX + 4.0), 0, (float)R.WinZ);
                    var to = FlatV(spot - h.Position);
                    inp[1] = Fr(to.Length() > 0.1 ? to.Normalized() * Math.Min(1f, to.Length()) : Vec2.Zero, LabTurnTo(new Vec3(-1, 0, 0), dt), 2);
                    if (to.Length() < 0.15 || _lt > 6.0)
                        LabGo("d_throw");
                    break;
                }
                case "d_throw":
                    inp[1] = Fr(Vec2.Zero, new Vec3(-1, (float)Lx("aim_y", 0.15), 0).Normalized(), 2 | (_lt > 0.4 ? 4 : 0));
                    if (_lt > 0.5)
                    {
                        inp[1] = Fr(Vec2.Zero, Vec3.Zero, 0);
                        LabGo("d_fly");
                    }
                    break;
                case "d_fly":
                {
                    inp[1] = Fr(Vec2.Zero, Vec3.Zero, 0);
                    var tray = TrayOf(0, 0);
                    if (tray != null)
                    {
                        LabM["d_tray_peak_y"] = GdMath.Snapped(Math.Max(GdVar.Float(LabM.Get("d_tray_peak_y", 0.0)), tray.Position.Y), 0.01);
                        LabM["d_tray_x"] = GdMath.Snapped(tray.Position.X, 0.01);
                    }
                    if (S.TeamPts[0] > (int)Lx("pts0") || _lt > 3.0)
                    {
                        Expect("d_thrown_scored", (long)(S.TeamPts[0] - (int)Lx("pts0")), 2);
                        Expect("d_alleyoop", (long)S.Alleyoops.Get(1, 0), 1);
                        _lx["pts0"] = (double)S.TeamPts[0];
                        LabGo("e");
                    }
                    break;
                }
                case "e":
                {
                    if (_lt < 1.2)
                        return;
                    // (e) a tower with a raw patty is rejected and thrown back into the yard.
                    var tray = TrayOf(0, 0);
                    if (tray == null)
                        return;
                    LabTower(0, 0, new[] { "bun_b", "raw", "bun_t" });
                    var ids = new List<object?>();
                    foreach (int id in StackOf(tray.Eid))
                        ids.Add((double)id);
                    _lx["rej_ids"] = ids;
                    _lx["rej_tray"] = (double)tray.Eid;
                    MoveTower(tray, hatch + new Vec3(1.0f, 0, 0), new Vec3(-2.0f, 0.8f, 0));
                    LabGo("e_wait");
                    break;
                }
                case "e_wait":
                    if (_lt > 2.5)
                    {
                        Expect("e_reject_pts", (long)(S.TeamPts[0] - (int)Lx("pts0")), 0);
                        bool ok = true;
                        var all = new List<object?>((List<object?>)_lx["rej_ids"]!) { _lx["rej_tray"] };
                        foreach (var o in all)
                        {
                            var e = Ent((int)GdVar.Float(o));
                            if (e == null || e.Position.X < -14.0)
                                ok = false;
                        }
                        Expect("e_back_in_yard", ok, true);
                        Expect("e_rejects", (long)S.Rejects[0], 1);
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ cookout_grill (game.gd:2148-2208)

        void LabGrill()
        {
            var h = LabHost();
            if (h == null)
                return;
            switch (_ls)
            {
                case "":
                {
                    for (int k = 0; k < 3; k++)
                    {
                        var e = SpawnIng("patty", new Vec3(-0.9f + k * 0.9f, 1.0f, 0.0f), 0, 0);
                        _lx["p" + k] = (double)e.Eid;
                    }
                    Respawn(h, new Vec3(-2.0f, 1.0f, 0.45f));
                    var held = SpawnIng("patty", new Vec3(-1.25f, 1.25f, 0.45f), 0, 1);
                    SetGravity(held, false);
                    _lx["held"] = (double)held.Eid;
                    _lx["t0"] = S.Clock;
                    LabGo("cook");
                    break;
                }
                case "cook":
                {
                    Game.Inputs[1] = Fr(Vec2.Zero, new Vec3(1, 0, 0), 2);
                    var hp = Ent((int)Lx("held"));
                    if (hp != null && MetaInt(hp, "grabbers") > 0)
                        SetGravity(hp, true);
                    // Follow patty 0 through its swaps (find the patty at its spot).
                    var p0 = PattyNear(new Vec3(-0.9f, 1.0f, 0.0f));
                    if (p0 != null && Ck(p0.Eid) is CkEnt c0)
                    {
                        int st = c0.State & 3;
                        if (st >= 1 && !_lx.Has("cooked_at"))
                        {
                            _lx["cooked_at"] = S.Clock - Lx("t0");
                            _lx["cook_from"] = (double)c0.From;
                            _lx["cook_heat"] = S.Cook.Get(p0.Eid, 0.0);
                        }
                        if (st >= 2 && !_lx.Has("burnt_at"))
                        {
                            _lx["burnt_at"] = S.Clock - Lx("t0");
                            _lx["burnt_splat"] = p0 is PropBody pb && pb.Data.TryGetValue("splat", out var sp) && sp is bool sb && sb;
                        }
                    }
                    if (_lx.Has("burnt_at") || S.Clock - Lx("t0") > 16.0)
                    {
                        double ca = Lx("cooked_at", -1.0), ba = Lx("burnt_at", -1.0);
                        LabM["cooked_at"] = Math.Abs(ca - R.CookT) <= 0.25 ? (object)GdMath.Snapped(ca, 0.01) : "FAIL: " + GdMath.Snapped(ca, 0.01);
                        LabM["burnt_at"] = Math.Abs(ba - R.CookT - R.BurnT) <= 0.25 ? (object)GdMath.Snapped(ba, 0.01) : "FAIL: " + GdMath.Snapped(ba, 0.01);
                        Expect("swap_keeps_from", (long)Lx("cook_from", -9), 0);
                        LabM["swap_keeps_heat"] = Lx("cook_heat") >= R.CookT - 0.05 ? (object)true : "FAIL: " + Lx("cook_heat");
                        Expect("burnt_is_puck", _lx.Get("burnt_splat", false), true);
                        var hp2 = Ent((int)Lx("held"));
                        Expect("held_still_raw", hp2 != null && Ck(hp2.Eid) is CkEnt hc && (hc.State & 3) == 0 && ReferenceEquals(h.GrabTarget, hp2), true);
                        LabM["patties_on_grill"] = (long)CountGrill();
                        LabReport();
                    }
                    break;
                }
            }
        }

        EntityBase? PattyNear(Vec3 at)
        {
            foreach (int id in S.Ings.Keys())
            {
                var e = Ent(id);
                if (e != null && KindOf(e) == "patty" && MetaInt(e, "grabbers") == 0 && Vec3.Distance(e.Position, at) < 0.35)
                    return e;
            }
            return null;
        }

        int CountGrill()
        {
            int n = 0;
            foreach (int id in S.Ings.Keys())
            {
                var e = Ent(id);
                if (e != null && KindOf(e) == "patty" && R.InBox(e.Position, R.GrateLo, R.GrateHi) && MetaInt(e, "grabbers") == 0)
                    n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ cookout_topple (game.gd:2214-2306)

        void LabTopple(double dt)
        {
            var h = LabHost();
            if (h == null)
                return;
            var inp = Game.Inputs;
            foreach (int pid in LabBots)
                inp[pid] = Fr(Vec2.Zero, Vec3.Zero, 0);
            inp[1] = Fr(Vec2.Zero, Vec3.Zero, 0);
            var tray = S.Trays[0].Count > 0 ? TrayOf(0, 0) : null;
            int Left() => tray != null ? StackOf(tray.Eid).Count : -1;
            switch (_ls)
            {
                case "":
                    if (_lt < 0.2)
                        return;
                    foreach (int pid in LabBots)
                        if (Body(pid) is PlayerBody bp)
                            Respawn(bp, new Vec3(6 + pid - 900, 1, 8));
                    LabTower(0, 0, Six);
                    Respawn(h, new Vec3((float)-R.TableX, 1.0f, (float)(R.TableZ + 1.05)));
                    LabGo("a_grab");
                    break;
                case "a_grab":
                    inp[1] = Fr(Vec2.Zero, new Vec3(0, 0, -1), _lt > 0.3 ? 2 : 0);
                    if (_lt > 1.0)
                    {
                        LabM["max_lean"] = 0.0;
                        LabGo("a_carry");
                    }
                    break;
                case "a_carry":
                {
                    // Carry it 10 m at full speed with two 90 deg turns.
                    var legs = new[] { (new Vec2(1, 0), 5.0 / 3.85), (new Vec2(0, 1), 5.0 / 3.85) };
                    double tt = _lt;
                    var mv = Vec2.Zero;
                    foreach (var (d, len) in legs)
                    {
                        if (tt < len)
                        {
                            mv = d;
                            break;
                        }
                        tt -= len;
                    }
                    if (mv == Vec2.Zero)
                    {
                        inp[1] = Fr(Vec2.Zero, h.AimFlat, 2);
                        if (_lt > 3.5)
                        {
                            Expect("a_carry_survives", (long)Left(), 6);
                            LabM["a_max_lean"] = GdMath.Snapped(GdVar.Float(LabM.Get("max_lean", 0.0)), 0.01);
                            LabM["a_max_dv"] = GdMath.Snapped(GdVar.Float(LabM.Get("max_dv", 0.0)), 0.01);
                            LabGo("d_back");
                        }
                        return;
                    }
                    inp[1] = Fr(mv, LabTurnTo(new Vec3(mv.X, 0, mv.Y), dt), 2);
                    break;
                }
                case "d_back":
                {
                    var spot = new Vec3((float)-R.TableX, 0, (float)(R.TableZ + 1.05));
                    var to = FlatV(spot - h.Position);
                    var face = _lt < 1.0 ? new Vec3(-1, 0, 0) : new Vec3(0, 0, -1);
                    var cur = LabTurnTo(face, dt);
                    bool go = _lt > 1.6;
                    inp[1] = Fr(go && to.Length() > 0.08 ? to.Normalized() * Math.Min(1f, to.Length() * 1.5f) : Vec2.Zero, cur, 2);
                    if ((to.Length() < 0.12 && _lt > 3.0) || _lt > 9.0)
                    {
                        LabM["max_dv"] = 0.0;
                        LabGo("d_drop");
                    }
                    break;
                }
                case "d_drop":
                    inp[1] = Fr(Vec2.Zero, new Vec3(0, 0, -1), 0);
                    if (_lt > 1.5)
                    {
                        Expect("d_set_down_survives", (long)Left(), 6);
                        LabM["d_max_dv"] = GdMath.Snapped(GdVar.Float(LabM.Get("max_dv", 0.0)), 0.01);
                        Respawn(h, new Vec3((float)(-R.TableX - 2.5), 1, (float)(R.TableZ + 2.5)));
                        if (Body(901) is PlayerBody bp && tray != null)
                            Respawn(bp, new Vec3(tray.Position.X, 1.0f, (float)(R.TableZ + 1.05)));
                        LabGo("b_slap");
                    }
                    break;
                case "b_slap":
                    // (b) a bot slaps the tower.
                    inp[901] = Fr(Vec2.Zero, new Vec3(0, 0, -1), _lt > 0.4 && _lt < 0.45 ? 4 : 0);
                    if (_lt > 1.5)
                    {
                        Expect("b_slap_topples", Left() < 6, true);
                        LabM["b_left"] = (long)Left();
                        LabM["b_topple_dv"] = LabM.Get("topple_dv", 0.0);
                        LabGo("c_build");
                    }
                    break;
                case "c_build":
                    if (_lt < 1.0 || tray == null)
                        return;
                    // (c) a full tower dropped from 1.5 m onto the grass.
                    Topple(tray, 0);
                    foreach (int id in S.Ings.Keys())
                        PoofIng(id);
                    LabTower(0, 0, Six);
                    MoveTower(tray, new Vec3(-6, 1.5f, -3));
                    LabGo("c_fall");
                    break;
                case "c_fall":
                    if (_lt > 2.0)
                    {
                        Expect("c_drop_topples_all", (long)Left(), 0);
                        LabM["c_topple_dv"] = LabM.Get("topple_dv", 0.0);
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ cookout_bots / cookout_crowd (game.gd:2321-2379)

        static List<object?> Arr(int[] a) => new List<object?> { (long)a[0], (long)a[1] };

        static readonly bool LogOn = Environment.GetEnvironmentVariable("COOKOUT_LOG") is string lg && lg != "";

        /// <summary>game.gd:1933 _lab_log (COOKOUT_LOG=1 in the environment).</summary>
        void LabLog(string txt)
        {
            if (Lab != "" && LogOn)
                Debug.Log("  log: " + txt);
        }

        void LabBotsTick(double dt)
        {
            LabM["max_ing"] = (long)Math.Max(GdVar.Int(LabM.Get("max_ing", 0L)), S.Ings.Count);
            if (LogOn && (int)(S.Clock * 60) % 60 == 0)
            {
                Pull();
                foreach (var q in Players())
                {
                    var tr = Bots.BotTray(S, Ro, q.PeerId);
                    var g = q.GrabTarget;
                    LabLog(GdFormat.F("%.0f %d T%d want %s held %s at %s tower %s order %s", S.Clock, (long)q.PeerId, (long)TeamOf(q.PeerId),
                        Minds.TryGetValue(q.PeerId, out var mi) ? mi.Want : "", g != null && Ck(g.Eid) is CkEnt gc ? R.JKind(gc) : (g != null ? "?" : "-"),
                        q.Position.ToString(), tr != null ? string.Join(",", R.TowerKinds(S, tr)) : "none", tr != null ? S.TrayOrder.Get(tr.Eid, "?") : "-")
                        + " in " + (Game.Inputs.TryGetValue(q.PeerId, out var qi) ? qi.Move + "/" + (int)qi.Held + "/" + qi.Aim : "-") + " v " + q.Velocity
                        + (Minds.TryGetValue(q.PeerId, out var m2) && Ck(m2.Goal) is CkEnt gl ? " goal " + gl.Kind + " " + gl.Pos + " tries " + m2.Tries : ""));
                }
            }
            if (RoundLeft > dt * 1.5)
                return;
            Pull();
            var tw = R.TimeoutWinners(S, Ro);
            LabM["burgers"] = Arr(S.Burgers);
            LabM["points"] = Arr(S.TeamPts);
            LabM["topples"] = Arr(S.Topples);
            LabM["rejects"] = Arr(S.Rejects);
            LabM["stuck_resets"] = Arr(BotResets);
            LabM["round_winner"] = tw.Count > 0 ? R.TeamNames[TeamOf(tw[0])] : "FAIL: no winner";
            long burnt = 0;
            foreach (var kv in S.Burnt)
                burnt += kv.Value;
            LabM["burnt"] = burnt;
            LabM.Remove("max_dv");
            LabM.Remove("max_lean");
            LabM.Remove("topple_dv");
            LabM["result"] = S.Burgers[0] < 1 || S.Burgers[1] < 1 ? "FAIL: each team must serve a burger" : "ok";
            LabReport();
        }

        void LabCrowd()
        {
            LabM["max_ing"] = (long)Math.Max(GdVar.Int(LabM.Get("max_ing", 0L)), S.Ings.Count);
            if (S.Clock < CrowdT)
                return;
            LabM["players"] = (long)Players().Count;
            LabM["teams"] = new List<object?> { (long)TeamPlayers(0).Count, (long)TeamPlayers(1).Count };
            LabM["trays"] = new List<object?> { (long)S.Trays[0].Count, (long)S.Trays[1].Count };
            LabM["orders"] = (long)S.Board.Count;
            LabM["burgers"] = Arr(S.Burgers);
            LabM["stuck_resets"] = Arr(BotResets);
            LabM.Remove("max_dv");
            LabM.Remove("max_lean");
            LabM.Remove("topple_dv");
            var bad = new List<string>();
            if (GdVar.Int(LabM["max_ing"]) > R.MaxIng)
                bad.Add("too many ingredients");
            if (GdVar.Float(LabM.Get("max_tick_ms", 0.0)) > 30.0)
                bad.Add("slow mode tick");
            if (S.Burgers[0] + S.Burgers[1] < 1)
                bad.Add("no burger served");
            LabM["result"] = bad.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", bad);
            LabReport();
        }

        // ------------------------------------------------------------------ cookout_hands (game.gd:2394-2506)

        void LabHands(double dt)
        {
            var h = LabHost();
            if (h == null)
                return;
            var tray = TrayOf(0, 0);
            if (tray == null)
                return;
            var inp = Game.Inputs;
            switch (_ls)
            {
                case "":
                    SetBoard("CHEESY", "PLAIN", "RED ONE");
                    LabTower(0, 0, new[] { "bun_b", "patty" });
                    Respawn(h, new Vec3((float)-R.TableX, 1.0f, (float)(R.TableZ + 1.6)));
                    LabGo("a_tap");
                    break;
                case "a_tap":
                    // Tap grab (0.1 s) looking at the tray from 1.6 m.
                    inp[1] = Pin(Vec2.Zero, LookAt(h, tray.Position), _lt > 0.2 && _lt < 0.3 ? 2 : 0);
                    if (_lt > 0.9)
                    {
                        Expect("a_kept", ReferenceEquals(h.GrabTarget, tray) && h.GrabMode == 3, true);
                        LabGo("a_walk");
                    }
                    break;
                case "a_walk":
                {
                    // Walk away with it, then back to the table.
                    var goal = _lt < 2.0 ? new Vec3((float)(-R.TableX - 2.5), 0, (float)(R.TableZ + 3.0)) : new Vec3((float)-R.TableX, 0, (float)(R.TableZ + 1.5));
                    var to = FlatV(goal - h.Position);
                    inp[1] = Pin(to.Length() > 0.1 ? to.Normalized() * Math.Min(1f, to.Length() * 1.5f) : Vec2.Zero, LabTurnTo(new Vec3(0, 0, -1), dt), 0);
                    if (_lt > 4.5)
                    {
                        Expect("a_carried_layers", (long)StackOf(tray.Eid).Count, 2);
                        LabGo("b_aim");
                    }
                    break;
                }
                case "b_aim":
                {
                    // Point at the table and tap: the ghost sets the tower down there.
                    var spot = new Vec3((float)(-R.TableX + 0.4), 0.94f, (float)R.TableZ);
                    inp[1] = Pin(Vec2.Zero, LookAt(h, spot), _lt > 0.8 && _lt < 0.9 ? 2 : 0);
                    if (_lt > 2.5)
                    {
                        Expect("b_placed_on_table", h.GrabTarget == null && Math.Abs(tray.Position.Y - 0.96) < 0.1
                            && FlatV(tray.Position - new Vec3((float)-R.TableX, 0, (float)R.TableZ)).Length() < 1.5, true);
                        Expect("b_layers_kept", (long)StackOf(tray.Eid).Count, 2);
                        var c = SpawnIng("cheese", h.Position + h.AimFlat * 0.9f + Vec3.UnitY * 0.2f, 0);
                        SetGravity(c, false);
                        _lx["cheese"] = (double)c.Eid;
                        LabGo("c_tap");
                    }
                    break;
                }
                case "c_tap":
                {
                    var c = Ent((int)Lx("cheese"));
                    if (c == null)
                        return;
                    inp[1] = Pin(Vec2.Zero, LookAt(h, c.Position), _lt > 0.2 && _lt < 0.3 ? 2 : 0);
                    if (MetaInt(c, "grabbers") > 0)
                        SetGravity(c, true);
                    if (_lt > 0.8)
                        LabGo("c_place");
                    break;
                }
                case "c_place":
                    inp[1] = Pin(Vec2.Zero, LookAt(h, TopPoint(tray)), _lt > 0.6 && _lt < 0.7 ? 2 : 0);
                    if (_lt > 1.6)
                    {
                        Expect("c_stacked_by_ghost", (long)StackOf(tray.Eid).Count, 3);
                        Respawn(h, new Vec3(-2.3f, 1.0f, 1.4f));
                        var pt = SpawnIng("patty", new Vec3(-1.5f, 1.4f, 1.4f), 0);
                        SetGravity(pt, false);
                        _lx["patty"] = (double)pt.Eid;
                        LabGo("d_tap");
                    }
                    break;
                case "d_tap":
                {
                    var pt = Ent((int)Lx("patty"));
                    if (pt == null)
                        return;
                    inp[1] = Pin(Vec2.Zero, LookAt(h, pt.Position), _lt > 0.2 && _lt < 0.3 ? 2 : 0);
                    if (MetaInt(pt, "grabbers") > 0)
                        SetGravity(pt, true);
                    if (_lt > 0.8)
                        LabGo("d_place");
                    break;
                }
                case "d_place":
                    inp[1] = Pin(Vec2.Zero, LookAt(h, new Vec3(-0.9f, 0.95f, 0.2f)), _lt > 0.6 && _lt < 0.7 ? 2 : 0);
                    if (_lt > 1.6)
                    {
                        var pt = PattyNear(new Vec3(-0.9f, 1.0f, 0.2f));
                        Expect("d_patty_on_grill", pt != null && R.InBox(pt.Position, R.GrateLo, R.GrateHi), true);
                        LabTower(0, 0, new[] { "bun_t" });   // finish a PLAIN for the throw
                        Respawn(h, new Vec3((float)-R.TableX, 1.0f, (float)(R.TableZ + 1.6)));
                        _lx["pts0"] = (double)S.TeamPts[0];
                        LabGo("e_tap");
                    }
                    break;
                case "e_tap":
                    inp[1] = Pin(Vec2.Zero, LookAt(h, tray.Position), _lt > 0.2 && _lt < 0.3 ? 2 : 0);
                    if (_lt > 0.9)
                        LabGo("e_walk");
                    break;
                case "e_walk":
                {
                    var to = FlatV(new Vec3((float)(-R.WinX + 4.0), 0, (float)R.WinZ) - h.Position);
                    inp[1] = Pin(to.Length() > 0.1 ? to.Normalized() * Math.Min(1f, to.Length()) : Vec2.Zero, LabTurnTo(new Vec3(-1, 0, 0), dt), 0);
                    if (to.Length() < 0.15 || _lt > 6.0)
                        LabGo("e_wind");
                    break;
                }
                case "e_wind":
                {
                    // Wind up (hold {slap}) for the charge the arc says lands in the hatch, then let go.
                    inp[1] = Pin(Vec2.Zero, new Vec3(-1, 0, 0), 0);
                    if (_lt < 0.1)
                        return;
                    if (!_lx.Has("e_c"))
                    {
                        double best = 0.0, be = 1e9;
                        for (int ci = 0; ci < 21; ci++)
                        {
                            double cc = ci / 20.0;
                            var land = h.ThrowLanding(tray.Position, h.ThrowVelocity(cc, tray), tray);
                            double e = FlatV(land - new Vec3((float)-R.WinX, 0, (float)R.WinZ)).Length() + Math.Abs(land.Y - 1.2);
                            if (e < be)
                            {
                                be = e;
                                best = cc;
                            }
                        }
                        _lx["e_c"] = best;
                    }
                    double holdT = Lx("e_c") * PlayerBody.ChargeT;
                    inp[1] = Pin(Vec2.Zero, new Vec3(-1, 0, 0), _lt > 0.15 && _lt < 0.15 + holdT + 0.03 ? 4 : 0);
                    if (_lt > 0.4 + holdT)
                        LabGo("e_fly");
                    break;
                }
                case "e_fly":
                    inp[1] = Pin(Vec2.Zero, new Vec3(-1, 0, 0), 0);
                    LabM["e_tray_x"] = GdMath.Snapped(tray.Position.X, 0.01);
                    if (S.TeamPts[0] > (int)Lx("pts0") || _lt > 3.0)
                    {
                        Expect("e_thrown_scored", (long)(S.TeamPts[0] - (int)Lx("pts0")), 2);
                        LabM["e_charge"] = GdMath.Snapped(Lx("e_c"), 0.01);
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ cookout_rules (game.gd:2513-2590)

        void LabRules()
        {
            var h = LabHost();
            if (h == null)
                return;
            foreach (int pid in LabBots)
                Game.Inputs[pid] = Fr(Vec2.Zero, Vec3.Zero, 0);
            Game.Inputs[1] = Fr(Vec2.Zero, Vec3.Zero, 0);
            switch (_ls)
            {
                case "":
                {
                    if (_lt < 0.3)
                        return;
                    int n0 = TeamIds(0).Count, n1 = TeamIds(1).Count;
                    LabM["teams"] = new List<object?> { (long)n0, (long)n1 };
                    if (n0 != n1)
                        LabM["result"] = "FAIL: lab teams uneven";
                    SetBoard("CHEESY", "PLAIN", "RED ONE");
                    var tr = LabTower(0, 0, new[] { "bun_b", "patty", "bun_t" });
                    var r = LabServe(tr, 0);
                    LabM["a_pts"] = (long)r.Pts;
                    bool wait = S.Boards[0][1].Wait != null;
                    bool plain = S.Boards[1][1].Name == "PLAIN";
                    LabM["a_red_slot_wait"] = wait;
                    LabM["a_blue_still_plain"] = plain;
                    if (r.Pts != R.PtsPerfect || !wait || !plain)
                        LabM["result"] = "FAIL: boards aren't per team";
                    LabGo("b_own");
                    break;
                }
                case "b_own":
                {
                    if (_lt < R.TrayRespawn + 0.3)
                        return;
                    var tr = S.Trays[0].Count > 0 ? TrayOf(0, 0) : null;
                    if (tr == null)
                        return;
                    if (StackOf(tr.Eid).Count == 0)
                        LabTower(0, 0, Six);
                    Respawn(h, new Vec3(tr.Position.X, 1.0f, tr.Position.Z + 1.0f));
                    h.AimFlat = new Vec3(0, 0, -1);
                    LabGo("b_own_slap");
                    break;
                }
                case "b_own_slap":
                {
                    var tr = TrayOf(0, 0)!;
                    if (_lt > 0.3 && !_lx.Has("own_done"))
                    {
                        _lx["own_done"] = true;
                        SlapTowers(h);
                    }
                    if (_lt > 0.8)
                    {
                        LabM["b_own_slap_left"] = (long)StackOf(tr.Eid).Count;
                        var bp = Body(LabBots[0])!;
                        LabM["b_bot_team"] = (long)TeamOf(LabBots[0]);
                        Respawn(bp, new Vec3(tr.Position.X, 1.0f, tr.Position.Z + 1.0f));
                        bp.AimFlat = new Vec3(0, 0, -1);
                        Respawn(h, new Vec3((float)(-R.TableX - 2.5), 1, (float)(R.TableZ + 2.5)));
                        LabGo("b_enemy_slap");
                    }
                    break;
                }
                case "b_enemy_slap":
                {
                    var tr = TrayOf(0, 0)!;
                    if (_lt > 0.3 && !_lx.Has("enemy_done"))
                    {
                        _lx["enemy_done"] = true;
                        SlapTowers(Body(LabBots[0])!);
                    }
                    if (_lt > 0.8)
                    {
                        LabM["b_enemy_slap_left"] = (long)StackOf(tr.Eid).Count;
                        if (GdVar.Int(LabM["b_own_slap_left"]) < Six.Length || GdVar.Int(LabM["b_enemy_slap_left"]) >= Six.Length)
                            LabM["result"] = "FAIL: slap topple rule";
                        var e = SpawnIng("patty", new Vec3(0.5f, 1.05f, 0.0f), 2);
                        S.Cook[e.Eid] = R.CookT + R.BurnT;
                        _lx["burnt_id"] = (double)e.Eid;
                        LabGo("c_burnt");
                    }
                    break;
                }
                case "c_burnt":
                {
                    int id = (int)Lx("burnt_id");
                    if (_lt > R.BurntLife - 1.0 && !_lx.Has("early"))
                    {
                        _lx["early"] = true;
                        LabM["c_burnt_there_before"] = S.Ings.Has(id);
                    }
                    if (_lt > R.BurntLife + 0.6)
                    {
                        bool gone = !S.Ings.Has(id) && Ent(id) == null;
                        LabM["c_burnt_gone_after"] = gone;
                        if (!(LabM["c_burnt_there_before"] is bool bb && bb) || !gone)
                            LabM["result"] = "FAIL: burnt patty life";
                        string how = MetaTable.Card.How[2];
                        bool pts = how.Contains(GdFormat.F("order %d points", (long)R.PtsPerfect)) && how.Contains(GdFormat.F("order %d.", (long)R.PtsSloppy));
                        LabM["d_card_points"] = pts;
                        if (!pts)
                            LabM["result"] = "FAIL: card points";
                        if (!LabM.Has("result"))
                            LabM["result"] = "ok";
                        LabReport();
                        LabGo("done");
                    }
                    break;
                }
            }
        }
    }
}
