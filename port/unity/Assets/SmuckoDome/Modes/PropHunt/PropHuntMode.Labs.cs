using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.PropHunt;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.PropHunt.PhRules;
using Pg = SmuckoDome.Core.PropHunt.PropHuntProcgen;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.PropHunt
{
    /// <summary>
    /// game.gd:2102-2361, 2374-2581 the labs (cards P4-PH-12..16): ph_disguise, ph_step, ph_wrong, ph_tag, ph_hide, ph_taunt,
    /// ph_rules, ph_match / ph_bots (round ends; they need the PH-05 / PH-06 bots), ph_procgen (the generator sweep). The
    /// metrics live in the rules' own <see cref="PhState.LabM"/>; lab_report sets <see cref="LabDone"/>. find_slot /
    /// auto_hide (game.gd:1713-1780, part of the bot props card PH-05) are here for the labs.
    /// </summary>
    public sealed partial class PropHuntMode
    {
        public GdDict<string, object> LabM => S.LabM;
        public bool LabDone;
        void LabReport() => LabDone = true;

        static InputFrame Fr(Vec2 m, int b, Vec3? a = null) => new InputFrame { Move = m, Raw = m, Held = (Buttons)b, Aim = a ?? Vec3.Zero, CamOrigin = GdVec.Inf };
        static readonly InputFrame Idle = Fr(Vec2.Zero, 0);
        static double Flat(Vec3 a, Vec3 b) => R.Flat(a, b);
        static double Snap(double x, double s) => GdMath.Snapped(x, s);
        double LF(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) ? Convert.ToDouble(v) : d;
        int LI(string k, int d = 0) => LabM.TryGetValue(k, out var v) ? Convert.ToInt32(v) : d;
        static string KindId(int k) => R.Kinds[k].Id;

        // ------------------------------------------------------------ rules entry points for the labs

        public void LabDisguise(int pid, int k, int srcEid = 0) => Rules(ro =>
        {
            var b = BodyOf(pid);
            if (b != null) R.Disguise(S, ro, b, k, srcEid != 0 ? S.Ents.Get(srcEid, null!) : null, Game.Rng, _ev);
        });
        public void LabLock(int pid, bool on) => Rules(ro => { var b = BodyOf(pid); if (b != null) R.SetLock(S, b, on, _ev); });
        public void LabUndisguise(int pid) => Rules(ro => { var b = BodyOf(pid); if (b != null) R.Undisguise(S, b, _ev); });
        public void LabTag(int pid, int by) => Rules(ro => R.Tag(S, ro, pid, by, _ev));

        /// <summary>game.gd:1713-1765 find_slot: a free spot next to a cluster (3+ within 3.5 m) of one kind.</summary>
        public (int Src, int Kind, Vec3 Pos)? FindSlot(int pid, int wantKind = -1, Vec3? near = null, bool away = false)
        {
            var ds = new List<EntityBase>();
            foreach (int id in S.Decoys)
                if (Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid)
                    ds.Add(eb);
            var cands = new List<EntityBase>();
            foreach (var e in ds)
            {
                int k = KindOf(e);
                if (wantKind >= 0 && k != wantKind)
                    continue;
                int n = 0;
                foreach (var o in ds)
                    if (o != e && KindOf(o) == k && Flat(o.Position, e.Position) < 3.5)
                        n++;
                if (n >= 2)
                    cands.Add(e);
            }
            var g = Game.Rng;
            for (int i = cands.Count - 1; i > 0; i--)   // Array.shuffle
            {
                int j = (int)(g.Randi() % (uint)(i + 1));
                (cands[i], cands[j]) = (cands[j], cands[i]);
            }
            if (near is Vec3 nv && away)
                cands = cands.FindAll(c => Flat(c.Position, nv) > 6.0);
            else if (near is Vec3 nv2)
                cands.Sort((a, b) => Flat(a.Position, nv2).CompareTo(Flat(b.Position, nv2)));
            foreach (var e in cands)
            {
                int k = KindOf(e);
                var size = R.Kinds[k].Size;
                double r = Math.Max(size.X, size.Z) + 0.25;
                double a0 = g.Randf() * Math.PI * 2.0;
                for (int i = 0; i < 10; i++)
                {
                    double a = a0 + Math.PI * 2.0 * i / 10.0;
                    var pos = e.Position + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)r;
                    pos.Y = 0f;
                    if (pos.X < R.X0 + 0.6 || pos.X > R.X1 - 0.6 || pos.Z < R.ZB + 0.6 || pos.Z > R.ZY - 0.6 || Math.Abs(pos.Z - R.ZF) < 0.7)
                        continue;
                    bool taken = false;
                    foreach (var q in S.Slots)
                        if (q.Key != pid && Flat(q.Value, pos) < 1.1)
                            taken = true;
                    if (taken || SlotBlocked(pos, size))
                        continue;
                    S.Slots[pid] = pos;
                    return (e.Eid, k, pos);
                }
            }
            return null;
        }

        readonly Collider[] _overlap = new Collider[8];

        /// <summary>find_slot's shape query: a box of the thing (+0.1, -0.1 tall) on the world layer hits anything but a player.</summary>
        bool SlotBlocked(Vec3 pos, Vec3 size)
        {
            var c = pos + new Vec3(0, size.Y * 0.5f + 0.08f, 0);
            var half = new Vector3(size.X + 0.1f, size.Y - 0.1f, size.Z + 0.1f) * 0.5f;
            int n = Gs.PhysicsScene.OverlapBox(new Vector3(c.X, c.Y, -c.Z), half, _overlap, Quaternion.identity, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (_overlap[i].GetComponentInParent<PlayerBody>() == null)
                    return true;
            return false;
        }

        /// <summary>game.gd:1767-1780 auto_hide: become k next to a cluster of k right now, and lock.</summary>
        public bool AutoHide(int pid, int wantKind = -1, Vec3? near = null)
        {
            var p = PlayerOf(pid);
            var s = FindSlot(pid, wantKind, near);
            if (p == null || s == null)
                return false;
            Respawn(p, s.Value.Pos + Vec3.UnitY * 0.9f);
            Sync();
            LabDisguise(pid, s.Value.Kind, s.Value.Src);
            LabLock(pid, true);
            if (!S.Bs.Has(pid)) S.Bs[pid] = new PhBotBrain();
            S.Bs[pid].Slot = new PhBotSlot(s.Value.Src, s.Value.Kind, s.Value.Pos);
            return true;
        }

        // ------------------------------------------------------------ drive (game.gd:2102-2186)

        void LabDrive(double dt)
        {
            if (!Lab.StartsWith("ph_", StringComparison.Ordinal))
                return;
            var host = PlayerOf(1);
            double ht = S.PlayT - S.Headstart;
            switch (Lab)
            {
                case "ph_rules":
                    LabRules(host, ht);
                    break;
                case "ph_step":
                    LabStep(host);
                    break;
                case "ph_disguise":
                {
                    var inp = Idle;
                    if (Phase == RoundPhase.Play && host != null)
                    {
                        double t = S.PlayT;
                        var chair = new Vec3(-1.4f, 0, -5.55f);
                        if (t < 0.6)
                            Respawn(host, new Vec3(-1.4f, 0.95f, -3.6f));
                        else if (t < 1.4)
                            inp = Fr(Vec2.Zero, t > 1.0 ? 8 : 0, Vec3.Normalize(chair - host.Position));
                        else if (t > 3.0 && t < 3.1)
                            Respawn(host, new Vec3(1.6f, 0.95f, -2.4f));
                        else if (t > 3.3 && t < 4.2)
                            inp = Fr(Vec2.Zero, t > 3.8 ? 8 : 0, Vec3.Normalize(new Vec3(2.4f, 0, -1.8f) - host.Position));
                        else if (t > 5.0 && t < 5.6)
                            inp = Fr(t < 5.5 ? new Vec2(-1, 0) : Vec2.Zero, 0);
                        else if (t > 5.6 && t < 6.0)
                            inp = Fr(Vec2.Zero, t < 5.8 ? 2 : 0);
                        else if (t > 6.2)
                            inp = Fr(new Vec2(0, 1), 0);   // locked: this should do nothing
                    }
                    Game.Inputs[1] = inp;
                    break;
                }
                case "ph_wrong":
                case "ph_tag":
                {
                    Game.Inputs[900] = Idle;
                    var bot = PlayerOf(900);
                    if (Phase == RoundPhase.Play && bot != null && !S.Disg.Has(900) && !S.Found.Contains(900))
                    {
                        Respawn(bot, Lab == "ph_wrong" ? new Vec3(-8.0f, 0.95f, 4.0f) : new Vec3(-2.0f, 0.95f, -4.75f));
                        Sync();
                        LabDisguise(900, Pg.Chair);
                        LabLock(900, true);
                    }
                    var inp = Idle;
                    if (S.Released && host != null)
                    {
                        if (ht < 0.1)
                            Respawn(host, new Vec3(-2.0f, 0.95f, -3.6f));
                        else
                        {
                            var target = Lab == "ph_wrong" ? new Vec3(-2.6f, 0, -5.55f) : (bot != null ? bot.Position : host.Position);
                            var to = target - host.Position;
                            to.Y = 0f;
                            var m = to.Length() > 1.0f ? Vec2.Normalize(new Vec2(to.X, to.Z)) * 0.4f : Vec2.Zero;
                            inp = Fr(m, ht > 0.6 && ht < 0.9 ? 2 : 0, to.Length() > 0.001f ? Vec3.Normalize(to) : Vec3.Zero);
                        }
                    }
                    Game.Inputs[1] = inp;
                    break;
                }
                case "ph_taunt":
                {
                    Game.Inputs[1] = Idle;
                    Game.Inputs[900] = Idle;
                    Game.Inputs[901] = Idle;
                    if (Phase == RoundPhase.Play && host != null && !S.Disg.Has(1) && !S.Found.Contains(1))
                    {
                        AutoHide(1, Pg.Chair);
                        if (PlayerOf(900) != null)
                            AutoHide(900, Pg.Gnome);
                    }
                    if (S.Released && ht > 42.0 && !S.Found.Contains(900) && PlayerOf(900) != null)
                    {
                        Sync();
                        LabTag(900, 901);
                        LabM["tagged_at"] = Snap(S.PlayT, 0.01);
                    }
                    break;
                }
                case "ph_hide":
                {
                    Game.Inputs[1] = Idle;
                    if (Phase == RoundPhase.Play && host != null && !S.Disg.Has(1))
                    {
                        AutoHide(1, Pg.Chair, R.PatioTable);
                        LabM["host_kind"] = KindId(S.Disg.Get(1, 0));
                    }
                    var bot = PlayerOf(900);
                    if (bot != null && S.Released && host != null && !LabM.Has("_moved_in"))
                    {
                        LabM["_moved_in"] = true;
                        Respawn(bot, new Vec3(host.Position.X, 0.95f, host.Position.Z + 3.2f));
                    }
                    if (bot != null && S.Released && host != null)
                    {
                        var c = new Vec3(host.Position.X, 0, host.Position.Z);
                        var rel = bot.Position - c;
                        double ang = Math.Atan2(rel.Z, rel.X) + 0.6;
                        var goal = c + new Vec3((float)Math.Cos(ang), 0, (float)Math.Sin(ang)) * 3.0f;
                        var to = goal - bot.Position;
                        var m = new Vec2(to.X, to.Z);
                        if (m.Length() > 1.0f) m = Vec2.Normalize(m);
                        Game.Inputs[900] = Fr(m, 0, new Vec3(m.X, 0, m.Y));
                    }
                    else if (bot != null)
                        Game.Inputs[900] = Idle;
                    break;
                }
            }
        }

        // ------------------------------------------------------------ ph_step (game.gd:2186-2215)

        static readonly int[] StepKinds = { Pg.Gnome, Pg.Bucket, Pg.Microwave, Pg.Box, Pg.Cone };
        const double StepT = 3.5;

        void LabStep(PlayerBody? host)
        {
            if (Phase != RoundPhase.Play || host == null || LabM.Has("result"))
                return;
            double t = S.PlayT - 0.5;
            if (t < 0.0)
                return;
            int k = (int)(t / StepT);
            if (k >= StepKinds.Length)
            {
                bool ok = true;
                foreach (int kk in StepKinds)
                    ok = ok && LF(KindId(kk) + "_z", 99.0) < 3.5;
                LabM["result"] = ok ? "ok" : "FAIL";
                if (!ok)
                    LabM["FAIL"] = "a small disguise didn't get from the grass onto the patio";
                LabReport();
                return;
            }
            double tk = t % StepT;
            if (LI("_k", -1) != k)
            {
                LabM["_k"] = k;
                Sync();
                LabUndisguise(1);
                Respawn(host, new Vec3(-12.0f, 1.0f, 6.2f));
                Sync();
                LabDisguise(1, StepKinds[k]);
            }
            bool go = tk > 0.4 && tk < StepT - 0.15;
            Game.Inputs[1] = Fr(go ? new Vec2(0, -1) : Vec2.Zero, 0, new Vec3(0, 0, -1));
            if (tk >= StepT - 0.15)
                LabM[KindId(StepKinds[k]) + "_z"] = Snap(host.Position.Z, 0.01);
        }

        // ------------------------------------------------------------ measure (game.gd:2217-2275)

        static string Gv(double x)
        {
            double s = Snap(x, 0.001);
            return s == Math.Floor(s) ? s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                : s.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>game.gd:933-940 _shape_size: the hull's points' extent (snapped to 1 mm), or "capsule".</summary>
        static string ShapeSize(PlayerBody p)
        {
            if (p.HullPoints == null)
                return "capsule";
            var lo = new Vec3(float.MaxValue);
            var hi = new Vec3(float.MinValue);
            foreach (var q in p.HullPoints) { lo = Vec3.Min(lo, q); hi = Vec3.Max(hi, q); }
            var d = hi - lo;
            return "(" + Gv(d.X) + ", " + Gv(d.Y) + ", " + Gv(d.Z) + ")";
        }

        void LabMeasure(double dt)
        {
            if (!Lab.StartsWith("ph_", StringComparison.Ordinal))
                return;
            var host = PlayerOf(1);
            double ht = S.PlayT - S.Headstart;
            switch (Lab)
            {
                case "ph_disguise":
                {
                    if (host == null)
                        return;
                    var look = LookState.TryGetValue(1, out var lk) ? lk : (false, false, -1);
                    if (S.PlayT > 2.6 && !LabM.Has("first"))
                    {
                        LabM["first"] = S.Disg.Has(1) ? KindId(S.Disg[1]) : "none";
                        LabM["collider"] = ShapeSize(host);
                        LabM["body_hidden"] = look.Item1;
                        LabM["look_built"] = look.Item2;
                        LabM["synced_kind"] = ClKind(1);
                    }
                    if (S.PlayT > 4.8 && !LabM.Has("second"))
                    {
                        LabM["second"] = S.Disg.Has(1) ? KindId(S.Disg[1]) : "none";
                        LabM["synced_kind2"] = ClKind(1);
                        LabM["collider2"] = ShapeSize(host);
                    }
                    if (S.PlayT > 5.45 && !LabM.Has("plant_walk_mps"))
                        LabM["plant_walk_mps"] = Snap(new Vec2(host.Velocity.X, host.Velocity.Z).Length(), 0.01);
                    if (S.PlayT > 6.2 && !LabM.Has("locked"))
                    {
                        LabM["locked"] = S.Locked.Has(1) && host.AxisLock;
                        LabM["_p1x"] = (double)host.Position.X;
                        LabM["_p1z"] = (double)host.Position.Z;
                    }
                    if (S.PlayT > 7.5)
                    {
                        LabM["moved_while_locked_m"] = Snap(new Vec2(host.Position.X - (float)LF("_p1x"), host.Position.Z - (float)LF("_p1z")).Length(), 0.001);
                        bool ok = (string)LabM["first"] == "chair" && (string)LabM["second"] == "plant" && (bool)LabM["body_hidden"] && (bool)LabM["look_built"]
                            && LI("synced_kind") == Pg.Chair && LI("synced_kind2") == Pg.Plant && (bool)LabM["locked"]
                            && LF("moved_while_locked_m") < 0.15 && LF("plant_walk_mps") > 3.5 && LF("plant_walk_mps") < 5.2;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        if (!ok)
                            LabM["FAIL"] = "disguise / sync / lock didn't work";
                        LabReport();
                    }
                    break;
                }
                case "ph_wrong":
                    if (S.Released && ht > 2.2 && host != null)
                    {
                        LabM["host_found_anything"] = S.Found.Count;
                        LabM["holding"] = host.GrabTarget != null;
                        bool ok = LI("wrong") == 1 && LabM.Has("_stunned") && S.Found.Count == 0;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        if (!ok)
                            LabM["FAIL"] = "grabbing a real chair should stun the hunter once and tag nobody";
                        LabReport();
                    }
                    else if (S.Released && host != null && host.Knocked > 0.5)
                    {
                        LabM["_stunned"] = true;
                        LabM["stunned_s"] = Math.Max(LF("stunned_s"), Snap(host.Knocked, 0.01));
                    }
                    break;
                case "ph_tag":
                    if (S.Released && ht > 6.0 && !LabDone)
                    {
                        LabM["result"] = "FAIL";
                        LabM["FAIL"] = "the hunter never tagged the disguised prop";
                        LabReport();
                    }
                    break;
                case "ph_hide":
                {
                    var bot = PlayerOf(900);
                    if (host == null || bot == null || !S.Released)
                        return;
                    if (ht > 2.0)
                        LabM["closest_m"] = Snap(Math.Min(LF("closest_m", 99.0), Flat(bot.Position, host.Position)), 0.01);
                    if (!LabM.Has("_p0x"))
                    {
                        LabM["_p0x"] = (double)host.Position.X;
                        LabM["_p0z"] = (double)host.Position.Z;
                    }
                    double moved = new Vec2(host.Position.X - (float)LF("_p0x"), host.Position.Z - (float)LF("_p0z")).Length();
                    LabM["host_moved_m"] = Snap(Math.Max(LF("host_moved_m"), moved), 0.001);
                    break;
                }
            }
        }

        // ------------------------------------------------------------ round ends (game.gd:2277-2357)

        List<object> Taunts() => LabM.TryGetValue("_taunts", out var v) && v is List<object> l ? l : new List<object>();
        static int TPid(object x) => Convert.ToInt32(((object[])x)[0]);
        static double TAt(object x) => Convert.ToDouble(((object[])x)[1]);

        void LabRoundEnd(List<int> winners, bool itWon)
        {
            var tl = Taunts();
            switch (Lab)
            {
                case "ph_tag":
                {
                    if (LabDone)
                        return;
                    LabM["winner"] = itWon ? "hunter" : "props";
                    LabM["found"] = S.Found.Count;
                    LabM["tag_s_after_release"] = Snap(S.PlayT - S.Headstart, 0.01);
                    bool ok = itWon && S.Found.Count == 1 && LI("wrong") == 0 && !S.Disg.Has(900);
                    LabM["result"] = ok ? "ok" : "FAIL";
                    if (!ok)
                        LabM["FAIL"] = "a grab on the disguised prop didn't tag it / win the round";
                    LabReport();
                    break;
                }
                case "ph_hide":
                {
                    LabM["winner"] = itWon ? "hunter" : "props";
                    LabM["host_won"] = winners.Contains(1);
                    LabM["scrapes"] = LI("scrapes");
                    int hostTaunts = 0;
                    foreach (var x in tl) if (TPid(x) == 1) hostTaunts++;
                    LabM["host_taunts"] = hostTaunts;
                    bool ok = winners.Contains(1) && LI("scrapes") == 0 && hostTaunts >= 1 && LF("closest_m", 99.0) <= 4.0 && LF("host_moved_m") <= 0.3;
                    LabM["result"] = ok ? "ok" : "FAIL";
                    if (!ok)
                        LabM["FAIL"] = "a still, locked prop should survive a close hunter (and stay silent apart from taunts)";
                    LabReport();
                    break;
                }
                case "ph_taunt":
                {
                    double tagT = LF("tagged_at", 999.0);
                    var mine = new List<double>();
                    var bot = new List<double>();
                    foreach (var x in tl)
                    {
                        if (TPid(x) == 1) mine.Add(TAt(x));
                        if (TPid(x) == 900) bot.Add(TAt(x));
                    }
                    LabM["host_taunts_at"] = "[" + string.Join(", ", mine.ConvertAll(Gv)) + "]";
                    LabM["bot_taunts_at"] = "[" + string.Join(", ", bot.ConvertAll(Gv)) + "]";
                    var before = mine.FindAll(x => x < tagT);
                    var after = mine.FindAll(x => x > tagT);
                    var gb = new List<double>();
                    for (int i = 1; i < before.Count; i++) gb.Add(Snap(before[i] - before[i - 1], 0.01));
                    var ga = new List<double>();
                    for (int i = 1; i < after.Count; i++) ga.Add(Snap(after[i] - after[i - 1], 0.01));
                    LabM["gaps_before"] = "[" + string.Join(", ", gb.ConvertAll(Gv)) + "]";
                    LabM["gaps_after"] = "[" + string.Join(", ", ga.ConvertAll(Gv)) + "]";
                    bool ok = before.Count >= 1 && bot.Count >= 1 && after.Count >= 2 && winners.Contains(1);
                    foreach (double gp in gb) ok = ok && Math.Abs(gp - R.TauntT) < 0.3;
                    foreach (double gp in ga) ok = ok && Math.Abs(gp - R.TauntFast) < 0.3;
                    LabM["result"] = ok ? "ok" : "FAIL";
                    if (!ok)
                        LabM["FAIL"] = GdFormat.F("taunts should fire every %d s, every %d s for the last prop", (long)R.TauntT, (long)R.TauntFast);
                    LabReport();
                    break;
                }
                case "ph_bots":
                {
                    // game.gd:2320-2339: bots only, generated houses, every round played out
                    int n = Rounds.RoundN;
                    LabM["players"] = Everyone().Count;
                    LabM["r" + n] = GdFormat.F("%s %d/%d found, %d wrong, %d balls, %d s", itWon ? "HUNTERS" : "props", (long)S.Found.Count,
                        (long)(S.Found.Count + R.Props(S, Sync()).Count), (long)LI("wrong"), (long)LI("bot_balls"), (long)S.PlayT);
                    LabM["found_total"] = LI("found_total") + S.Found.Count;
                    LabM["wrong_total"] = LI("wrong_total") + LI("wrong");
                    LabM["balls_total"] = LI("balls_total") + LI("bot_balls");
                    LabM["hunter_rounds"] = LI("hunter_rounds") + (itWon ? 1 : 0);
                    LabM["wrong"] = 0;
                    LabM["bot_balls"] = 0;
                    LabM["_taunts"] = new List<object>();
                    if (n >= Rounds.RoundCount())
                    {
                        var w = Rounds.MatchWinners();
                        LabM["match_winners"] = w.Count;
                        LabM["houses"] = "[" + string.Join(", ", S.RoundSeeds) + "]";
                        bool ok = w.Count > 0 && LI("found_total") >= 3 && LI("wrong_total") <= 15 * n && LI("balls_total") >= 1;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        if (!ok)
                            LabM["FAIL"] = "bot hunters should find props (3+ a match) with few wrong grabs and use balls";
                        LabReport();
                    }
                    break;
                }
                case "ph_match":
                {
                    // game.gd:2340-2356
                    int n = Rounds.RoundN;
                    LabM["players"] = Everyone().Count;
                    LabM["hunters"] = Rounds.Its.Count;
                    LabM["r" + n] = GdFormat.F("%s (%d found, %d left, %d wrong grabs, %d taunts)", itWon ? "hunters" : "props", (long)S.Found.Count,
                        (long)R.Props(S, Sync()).Count, (long)LI("wrong"), (long)tl.Count);
                    LabM["wrong"] = 0;
                    LabM["_taunts"] = new List<object>();
                    LabM["hunter_rounds"] = LI("hunter_rounds") + (itWon ? 1 : 0);
                    LabM["prop_rounds"] = LI("prop_rounds") + (itWon ? 0 : 1);
                    LabM["layout_" + n] = S.RoundSeeds.Count > 0 ? S.RoundSeeds[S.RoundSeeds.Count - 1] : -1L;
                    LabM["pieces_r" + n] = S.Layout.Count;
                    if (n >= Rounds.RoundCount())
                    {
                        var w = Rounds.MatchWinners();
                        LabM["match_winners"] = w.Count;
                        bool ok = w.Count > 0 && Rounds.Its.Count == 2 && LI("disguises") >= 6;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        if (!ok)
                            LabM["FAIL"] = "no match winner (or not two hunters with 8 players, or bots never disguised)";
                        LabReport();
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------ ph_rules (game.gd:2374-2454)

        void LabRules(PlayerBody? host, double ht)
        {
            Game.Inputs[1] = Idle;
            Game.Inputs[900] = Idle;
            Game.Inputs[901] = Idle;
            var b0 = PlayerOf(900);
            var b1 = PlayerOf(901);
            if (host == null || b0 == null || b1 == null || !S.Released || LabM.Has("result"))
                return;
            if (!LabM.Has("_a"))
            {
                LabM["_a"] = true;
                Respawn(host, new Vec3(-2.0f, 0.95f, 3.0f));
                Respawn(b0, new Vec3(-4.0f, 0.95f, 5.0f));
                Respawn(b1, new Vec3(-1.0f, 0.95f, 5.0f));
                double m0 = b0.Mass;
                Sync();
                LabDisguise(900, Pg.Chair);
                LabM["chair_mass"] = (double)b0.Mass;
                Sync();
                LabDisguise(900, Pg.Fridge);
                LabM["fridge_mass"] = (double)b0.Mass;
                // (b) a fresh move, then the same input again (no new packet): scaled once.
                Game.Inputs[900] = Fr(new Vec2(1, 0), 0);
                FilterInputs();
                FilterInputs();
                LabM["stale_move_x"] = Snap(Game.Inputs[900].Move.X, 0.001);
                Game.Inputs[900] = Idle;
                Sync();
                LabUndisguise(900);
                LabM["back_mass"] = (double)b0.Mass;
                LabM["_m0"] = m0;
                // (c) a still, talking prop 2-3 m from the hunter.
                Sync();
                LabDisguise(901, Pg.Chair);
                LabLock(901, true);
                S.ScrapeCd.Remove(901);
                LabM["_s0"] = LI("scrapes");
                LabTalk[901] = true;
                LabM["_t0"] = ht;
                return;
            }
            double t = ht - LF("_t0");
            if (t > 0.5 && !LabM.Has("talk_scraped"))
            {
                LabTalk.Remove(901);
                LabM["talk_scraped"] = LI("scrapes") > LI("_s0");
                // (d) a hunter's ball flying through a real chair.
                EntityBase? e = null;
                foreach (int id in S.Decoys)
                    if (Game.Entities.TryGetValue(id, out var d) && d is EntityBase db && db.Valid && KindOf(db) == Pg.Chair)
                    {
                        e = db;
                        break;
                    }
                if (e != null && S.Balls.Count > 0 && Game.Entities.TryGetValue(S.Balls[0], out var be) && be is EntityBase ball)
                {
                    var size = R.Kinds[Pg.Chair].Size;
                    ball.Position = e.Position + new Vec3(0, size.Y * 0.5f + 0.08f, 0);
                    ball.Velocity = new Vec3(8, 0, 0);
                    ball.Meta["last_toucher"] = 1L;
                    if (S.Ents.TryGetValue(ball.Eid, out var pe)) pe.HitCd = 0.0;
                }
                return;
            }
            if (t > 0.8 && !LabM.Has("ball_stunned"))
            {
                LabM["ball_stunned"] = host.Knocked > 0.0 || LI("ball_misses") > 0;
                // (e) the found prop 900 grabs prop 901.
                Sync();
                LabLock(901, false);
                LabTag(900, 1);
                b0.Grab(b1);
                Rules(ro => R.TickChecks(S, ro, _ev));
                LabM["helper_tags"] = HelperTags.Get(900, 0);
                LabM["card_taunt"] = MetaTable.Card.How[1].Contains(GdFormat.F("every %d s", (long)R.TauntT));
                var bad = new List<string>();
                if (Math.Abs(LF("chair_mass") - R.Kinds[Pg.Chair].Mass) > 0.01 || Math.Abs(LF("fridge_mass") - R.Kinds[Pg.Fridge].Mass) > 0.01
                    || Math.Abs(LF("back_mass") - LF("_m0")) > 0.01)
                    bad.Add("disguise mass");
                if (Math.Abs(LF("stale_move_x") - R.Kinds[Pg.Fridge].Speed) > 0.01)
                    bad.Add("move scaled twice");
                if (!(bool)LabM["talk_scraped"])
                    bad.Add("talking prop");
                if (!(bool)LabM["ball_stunned"])
                    bad.Add("ball on scenery");
                if (LI("helper_tags") != 1)
                    bad.Add("helper credit");
                if (!(bool)LabM["card_taunt"])
                    bad.Add("card");
                foreach (var k in new[] { "_a", "_t0", "_s0", "_m0", "_taunts" })
                    LabM.Remove(k);
                LabM["result"] = bad.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", bad);
                LabReport();
            }
        }

        // ------------------------------------------------------------ ph_procgen (game.gd:2461-2581, a lighter sweep)

        public static int ProcgenSweepN = 200;

        /// <summary>The generator + validator on N seeds (nothing spawned): validity, determinism (a seed twice, and on a
        /// second generator), fallbacks, variety, seed 0 = LAYOUT and valid.</summary>
        void LabProcgen()
        {
            if (LabDone)
                return;
            int n = ProcgenSweepN;
            var g = Procgen();
            var sizes = new List<Vec3>();
            foreach (var k in R.Kinds) sizes.Add(k.Size);
            var g2 = new PropHuntProcgen(Layout, sizes, R.WalkPoints());
            static string Hash(List<PieceRow> rows)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var r in rows) sb.Append(GdFormat.F("%d,%.3f,%.3f,%.2f,%.3f;", (long)r.K, r.X, r.Z, r.Yaw, r.BaseY));
                return sb.ToString();
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int first = 0, fb = 0, groupsMoved = 0;
            var bad = new List<string>();
            var nondet = new List<long>();
            var hashes = new HashSet<string>();
            var plans = new HashSet<string>();
            double piecesSum = 0;
            for (int i = 0; i < n; i++)
            {
                long s = 1000 + i * 7919L;
                var L = g.Generate(s);
                string h = Hash(L.Rows);
                if (i < 20 && (h != Hash(g.Generate(s).Rows) || h != Hash(g2.Generate(s).Rows)))
                    nondet.Add(s);
                hashes.Add(h);
                plans.Add(string.Join(",", L.Plan));
                for (int gi = 0; gi < Pg.Groups.Length; gi++)
                    if (L.Plan[gi] != 0) groupsMoved++;
                if (L.Attempt == 0) first++;
                if (L.Fallback) { fb++; continue; }
                string v = g.Validate(L.Rows, L.Plan);
                if (v != "") bad.Add(GdFormat.F("%d %s", s, v));
                piecesSum += L.Rows.Count;
            }
            int okN = Math.Max(n - fb, 1);
            var c0 = g.Generate(0);
            bool classicSame = Hash(c0.Rows) == Hash(g2.Classic);
            string classicValid = g.Validate(c0.Rows, c0.Plan);
            LabM["seeds"] = n;
            LabM["first_try_pct"] = (int)Math.Round(100.0 * first / n);
            LabM["fallbacks"] = fb;
            LabM["invalid"] = bad.Count;
            LabM["nondeterministic"] = nondet.Count;
            LabM["variety"] = hashes.Count;
            LabM["distinct_plans"] = plans.Count;
            LabM["pieces_classic"] = Layout.Length;
            LabM["pieces_mean"] = Snap(piecesSum / okN, 0.1);
            LabM["groups_moved_mean"] = Snap((double)groupsMoved / okN, 0.01);
            LabM["classic_is_layout"] = classicSame;
            LabM["classic_valid"] = classicValid != "" ? classicValid : "ok";
            LabM["sweep_s"] = Snap(sw.Elapsed.TotalSeconds, 0.1);
            var f = new List<string>();
            if (nondet.Count > 0) f.Add("nondeterministic seeds");
            if (bad.Count > 0) f.Add("invalid layouts " + string.Join("; ", bad.GetRange(0, Math.Min(5, bad.Count))));
            if (fb > n * 0.02) f.Add(GdFormat.F("%d fallbacks to LAYOUT (max 2%%)", (long)fb));
            if (!classicSame) f.Add("seed 0 is not LAYOUT");
            if (hashes.Count < n - fb) f.Add(GdFormat.F("only %d distinct layouts", (long)hashes.Count));
            if ((double)groupsMoved / okN < 2.0) f.Add("the furniture barely moves");
            LabM["result"] = f.Count == 0 ? "ok" : "FAIL: " + string.Join("; ", f);
            LabReport();
        }
    }
}
