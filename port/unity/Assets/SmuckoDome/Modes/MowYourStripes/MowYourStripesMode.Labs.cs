using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.MowYourStripes.MowRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.MowYourStripes
{
    /// <summary>
    /// game.gd:1217-1602 the labs, ported as written: mow_paint, mow_ram, mow_rules (scripted, no filler bots or hazards),
    /// mow_spawn (joins, leaves, a flip, team sizes changing) and mow_bots (a whole 4 v 4 match, server_tick 604-618).
    /// LabM is lab_m ("result" "ok" or "FAIL: ..."), LabDone ends the test's loop. mow_procgen is dotnet (P4-MOW-03).
    /// </summary>
    public sealed partial class MowYourStripesMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly GdDict<string, object?> _lab = new GdDict<string, object?>();
        readonly List<int> _park = new List<int>();

        static InputFrame Fr(Vec2 m, int b) => new InputFrame { Move = m, Held = (Buttons)b, CamOrigin = GdVec.Inf };
        double T => GdVar.Float(_lab.Get("t", 0.0));
        int Step => (int)GdVar.Int(_lab.Get("step", 0L));
        void Next() { _lab["step"] = (long)(Step + 1); _lab["t"] = 0.0; }
        long LI(GdDict<int, long> d, int k) => d.Get(k, 0L);

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            if (!Game.PlayersByPeer.ContainsKey(1) || !Mowers.ContainsKey(1))
                return;
            if (!_lab.Has("step"))
            {
                _lab["step"] = 0L;
                _lab["t"] = 0.0;
                LabM.Clear();
                _lab["blue"] = (long)AddBot(1);
                if (Lab == "mow_ram")
                    _lab["mate"] = (long)AddBot(0);
            }
            _lab["t"] = T + dt;
            foreach (int pid in MyBots)
                Game.Inputs[pid] = Fr(Vec2.Zero, 0);
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            if (!Mowers.ContainsKey((int)GdVar.Int(_lab["blue"])))
                return;
            if (Lab == "mow_paint")
                LabPaint();
            else if (Lab == "mow_rules")
                LabRules();
            else
                LabRam();
        }

        void Place(int pid, Vec3 pos, double yaw)
        {
            var v = Mowers[pid];
            ResetBody(v, pos);
            v.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw);
            S.Stall.Remove(pid);
            S.Immune.Remove(pid);
        }

        double RowOwner(int iz, double x0, double x1, int want)
        {
            int n = 0, ok = 0;
            for (int ix = 0; ix < R.NX; ix++)
            {
                double cx = -R.HX + (ix + 0.5) * R.Cell;
                if (cx < Math.Min(x0, x1) || cx > Math.Max(x0, x1))
                    continue;
                n++;
                if ((S.Grid[iz * R.NX + ix] & 3) == want)
                    ok++;
            }
            return (double)ok / Math.Max(n, 1);
        }

        void CheckCounts(string tag)
        {
            var rc = R.Recount(S);
            if (rc[0] != S.Counts[0] || rc[1] != S.Counts[1])
                LabM["result"] = GdFormat.F("FAIL: %s counts %d/%d, recount %d/%d", tag, (long)S.Counts[0], (long)S.Counts[1], (long)rc[0], (long)rc[1]);
        }

        void Finish()
        {
            if (!LabM.Has("result"))
                LabM["result"] = "ok";
            LabDone = true;
        }

        static double Sn(double v, double s) => GdMath.Snapped(v, s);

        /// <summary>game.gd:1274-1359 _lab_paint</summary>
        void LabPaint()
        {
            int blue = (int)GdVar.Int(_lab["blue"]);
            switch (Step)
            {
                case 0:
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-12.0f, 0.7f, 0.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3(12.0f, 0.7f, 7.0f), Math.PI * 0.5);
                        Array.Clear(S.Grid, 0, S.Grid.Length);
                        S.Counts = new[] { 0, 0 };
                        _park.Clear();
                        _park.Add(blue);
                    }
                    Game.Inputs[1] = Fr(new Vec2(1, 0), 0);
                    if (T > 2.2)
                    {
                        double x1 = Mowers[1].Position.X;
                        double redRows = Math.Min(RowOwner(9, -11.0, x1 - 1.0, 1), RowOwner(10, -11.0, x1 - 1.0, 1));
                        LabM["red_drove_m"] = Sn(x1 + 12.0, 0.1);
                        LabM["red_rows_painted"] = Sn(redRows, 0.01);
                        LabM["red_cells"] = (long)S.Counts[0];
                        bool clean = RowOwner(5, -12.0, 12.0, 0) == 1.0 && RowOwner(14, -12.0, 12.0, 0) == 1.0;
                        LabM["red_far_rows_clean"] = clean;
                        if (redRows < 0.99 || S.Counts[0] < 10 || S.Counts[1] != 0 || !clean)
                            LabM["result"] = "FAIL: the red mower's path isn't all RED (or paint leaked)";
                        _lab["x1"] = x1;
                        _lab["red0"] = (long)S.Counts[0];
                        CheckCounts("step 0");
                        Next();
                    }
                    break;
                case 1:
                {
                    double x1 = GdVar.Float(_lab["x1"]);
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-12.0f, 0.7f, -8.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3((float)x1 + 1.0f, 0.7f, 0.0f), Math.PI * 0.5);
                        _park.Clear();
                        _park.Add(1);
                    }
                    Game.Inputs[blue] = Fr(new Vec2(-1, 0), 0);
                    if (T > 2.2)
                    {
                        double bx = Mowers[blue].Position.X;
                        double blueRows = Math.Min(RowOwner(9, bx + 1.0, x1 - 0.5, 2), RowOwner(10, bx + 1.0, x1 - 0.5, 2));
                        LabM["blue_rows_repainted"] = Sn(blueRows, 0.01);
                        LabM["blue_cells"] = (long)S.Counts[1];
                        LabM["red_left"] = (long)S.Counts[0];
                        long redLost = GdVar.Int(_lab["red0"]) - S.Counts[0];
                        LabM["red_lost"] = redLost;
                        if (blueRows < 0.99 || S.Counts[1] < 8 || redLost < S.Counts[1] - 4)
                            LabM["result"] = "FAIL: the blue mower didn't take the red stripes";
                        CheckCounts("step 1");
                        Next();
                    }
                    break;
                }
                case 2:
                {
                    var w = R.TimeoutWinners(S, Sync());
                    int want = S.Counts[0] > S.Counts[1] ? 0 : 1;
                    LabM["timeout_winner"] = w.Count > 0 ? TeamRules.TeamNames[TeamOf(w[0])] : "none";
                    if (w.Count == 0 || TeamOf(w[0]) != want)
                        LabM["result"] = "FAIL: timeout winner isn't the team with more lawn";
                    Next();
                    break;
                }
                case 3:
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-14.0f, 0.7f, -9.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3(14.0f, 0.7f, 9.0f), Math.PI * 0.5);
                        _park.Clear();
                        _park.Add(1);
                        _park.Add(blue);
                        for (int i = 0; i < R.N; i++)
                            R.PaintCell(S, i, 1);
                        R.StartSprinkler(S, Vec3.Zero, true, Gs.ReserveEid);
                        Apply();
                    }
                    if (S.SprinkState == "off" && T > 0.5)
                    {
                        int inside = 0, insideGrass = 0, outsideRed = 0, outside = 0;
                        for (int i = 0; i < R.N; i++)
                        {
                            var c = R.CellCenter(i);
                            double d = new Vec2(c.X, c.Z).Length();
                            if (d < R.SprinkR - 0.3)
                            {
                                inside++;
                                insideGrass += S.Grid[i] == 0 ? 1 : 0;
                            }
                            else if (d > R.SprinkR + 0.3 && new Vec2(c.X + 14.0f, c.Z + 9.0f).Length() > 2.0f && new Vec2(c.X - 14.0f, c.Z - 9.0f).Length() > 2.0f)
                            {
                                outside++;
                                outsideRed += (S.Grid[i] & 3) == 1 ? 1 : 0;
                            }
                        }
                        LabM["sprinkler_regrown"] = GdFormat.F("%d/%d", (long)insideGrass, (long)inside);
                        LabM["outside_kept"] = GdFormat.F("%d/%d", (long)outsideRed, (long)outside);
                        if (insideGrass != inside || outsideRed != outside || inside < 20)
                            LabM["result"] = "FAIL: the sprinkler didn't regrow exactly its patch";
                        CheckCounts("sprinkler");
                        Finish();
                    }
                    else if (T > 8.0)
                    {
                        LabM["result"] = "FAIL: the sprinkler never finished";
                        Finish();
                    }
                    break;
            }
        }

        /// <summary>game.gd:1362-1432 _lab_ram</summary>
        void LabRam()
        {
            int blue = (int)GdVar.Int(_lab["blue"]);
            int mate = (int)GdVar.Int(_lab["mate"]);
            if (!Mowers.ContainsKey(mate))
                return;
            switch (Step)
            {
                case 0:
                {
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-8.0f, 0.7f, 0.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3(0.0f, 0.7f, 0.0f), 0.0);
                        Place(mate, new Vec3(-8.0f, 0.7f, 8.0f), -Math.PI * 0.5);
                    }
                    double d = Mowers[blue].Position.X - Mowers[1].Position.X;
                    Game.Inputs[1] = Fr(new Vec2(1, 0), d < 2.8 && !_lab.Has("lunged") ? 4 : 0);
                    if (d < 2.8)
                        _lab["lunged"] = true;
                    if (S.Stall.Has(blue))
                    {
                        // Stalled: BLUE floors it, but mustn't mow a single new cell.
                        Game.Inputs[blue] = Fr(new Vec2(0, 1), 2);
                        if (!_lab.Has("b0"))
                        {
                            _lab["b0"] = LI(S.CellsBy, blue);
                            _lab["bt"] = T;
                        }
                        else if (T - GdVar.Float(_lab["bt"]) > R.StallT - 0.3 && !_lab.Has("b1"))
                            _lab["b1"] = LI(S.CellsBy, blue);
                    }
                    if (_lab.Has("b1") || T > 6.0)
                    {
                        LabM["ram_stalled_blue"] = _lab.Has("b0");
                        LabM["host_stalled"] = LI(S.StalledN, 1);
                        LabM["rams_by_host"] = LI(S.Rams, 1);
                        long mowed = GdVar.Int(_lab.Get("b1", 0L)) - GdVar.Int(_lab.Get("b0", 0L));
                        LabM["stalled_mowed"] = mowed;
                        if (!_lab.Has("b1") || LI(S.Rams, 1) != 1 || LI(S.StalledN, 1) != 0 || mowed != 0)
                            LabM["result"] = "FAIL: the ram didn't stall BLUE (or the host stalled, or a stalled mower mowed)";
                        Next();
                    }
                    break;
                }
                case 1:
                {
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-8.0f, 0.7f, 5.0f), -Math.PI * 0.5);
                        Place(mate, new Vec3(0.0f, 0.7f, 5.0f), 0.0);
                        Place(blue, new Vec3(10.0f, 0.7f, -7.0f), 0.0);
                    }
                    double d = Mowers[mate].Position.X - Mowers[1].Position.X;
                    Game.Inputs[1] = Fr(new Vec2(1, 0), d < 2.8 && T < 3.0 && (int)(T * 10.0) % 4 == 0 ? 4 : 0);
                    if (T > 3.0)
                    {
                        LabM["teammate_stalled"] = LI(S.StalledN, mate);
                        if (LI(S.StalledN, mate) != 0 || LI(S.StalledN, 1) != 0)
                            LabM["result"] = "FAIL: a teammate bump stalled someone";
                        Next();
                    }
                    break;
                }
                case 2:
                    if (T < 0.05)
                    {
                        Place(1, new Vec3(-6.0f, 0.7f, -4.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3(-2.5f, 0.7f, -4.0f), 0.0);
                        Place(mate, new Vec3(-8.0f, 0.7f, 8.0f), 0.0);
                    }
                    Game.Inputs[1] = Fr(new Vec2(0.3f, 0), 0);
                    if (T > 3.0)
                    {
                        double gap = Mowers[blue].Position.X - Mowers[1].Position.X;
                        LabM["slow_bump_gap_m"] = Sn(gap, 0.01);
                        LabM["slow_bump_stalls"] = LI(S.StalledN, blue) - 1;
                        if (LI(S.StalledN, blue) != 1 || gap > 2.2)
                            LabM["result"] = "FAIL: a slow bump stalled BLUE (or never touched it)";
                        Next();
                    }
                    break;
                case 3:
                    if (T < 0.05)
                    {
                        Gnomes.Add(SpawnGnome(new Vec3(2.0f, 0, -6.0f)));
                        Place(1, new Vec3(-6.0f, 0.7f, -6.0f), -Math.PI * 0.5);
                        Place(blue, new Vec3(10.0f, 0.7f, 7.0f), 0.0);
                    }
                    Game.Inputs[1] = Fr(new Vec2(1, 0), 0);
                    if (S.Stall.Has(1) || T > 4.0)
                    {
                        LabM["gnome_stalled_host"] = S.Stall.Has(1);
                        LabM["gnome_hits"] = LI(S.GnomeHits, 1);
                        if (!S.Stall.Has(1) || LI(S.GnomeHits, 1) != 1)
                            LabM["result"] = "FAIL: hitting a gnome didn't stall the host";
                        Finish();
                    }
                    break;
            }
        }

        /// <summary>game.gd:1457-1500 _lab_rules</summary>
        void LabRules()
        {
            int blue = (int)GdVar.Int(_lab["blue"]);
            switch (Step)
            {
                case 0:
                {
                    int i = 5 * R.NX + 5;
                    R.PaintCell(S, i, 0);
                    long c0 = LI(S.CellsBy, 1);
                    R.PaintCell(S, i, 1, 1);      // RED cuts it: credit
                    R.PaintCell(S, i, 0);         // the sprinkler regrows it
                    R.PaintCell(S, i, 1, 1);      // RED cuts it again at once: no credit
                    long c1 = LI(S.CellsBy, 1);
                    R.PaintCell(S, i, 2, blue);   // BLUE takes it from RED: credit
                    LabM["recut_credit"] = c1 - c0;
                    LabM["take_credit"] = LI(S.CellsBy, blue);
                    if (c1 - c0 != 1 || LI(S.CellsBy, blue) != 1)
                        LabM["result"] = "FAIL: cell credit";
                    Next();
                    break;
                }
                case 1:
                {
                    Place(1, new Vec3(-4.0f, 0.7f, 0.0f), -Math.PI * 0.5);
                    Place(blue, new Vec3(-2.5f, 0.7f, 0.0f), -Math.PI * 0.5);
                    var ro = Sync();
                    S.Mowers[1].Pos = Mowers[1].Position; S.Mowers[1].Vel = new Vec3(5, 0, 0);
                    S.Mowers[blue].Pos = Mowers[blue].Position; S.Mowers[blue].Vel = new Vec3(5, 0, 0);
                    R.Rams(S, ro);
                    LabM["tailgate_stalls"] = (long)S.Stall.Count;
                    Place(1, new Vec3(-4.0f, 0.7f, 0.0f), -Math.PI * 0.5);
                    Place(blue, new Vec3(-2.5f, 0.7f, 0.0f), -Math.PI * 0.5);
                    S.Mowers[1].Vel = new Vec3(5, 0, 0);
                    S.Mowers[blue].Vel = Vec3.Zero;
                    R.Rams(S, ro);
                    Apply();
                    bool hit = S.Stall.Has(blue) && !S.Stall.Has(1);
                    LabM["hit_stalls_blue"] = hit;
                    if (GdVar.Int(LabM["tailgate_stalls"]) != 0 || !hit)
                        LabM["result"] = "FAIL: ram rule";
                    bool card = MetaTable.Card.How[3].Contains(GdFormat.F("%d s", (long)R.RoundT));
                    LabM["card_round_time"] = card;
                    if (!card)
                        LabM["result"] = "FAIL: card round time";
                    Finish();
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ mow_spawn (game.gd:1505-1602)

        void LabGap(int pid, Vec3 pos)
        {
            foreach (var kv in Mowers)
                if (kv.Key != pid && kv.Value.Valid)
                {
                    double g = new Vec2(kv.Value.Position.X - pos.X, kv.Value.Position.Z - pos.Z).Length();
                    LabM["min_seat_gap"] = Sn(Math.Min(GdVar.Float(LabM.Get("min_seat_gap", 99.0)), g), 0.01);
                }
            LabM["seats"] = GdVar.Int(LabM.Get("seats", 0L)) + 1;
        }

        void LabJoin(int k)
        {
            int pid = 2 + k;
            var col = Rgba.FromHsv(k * 0.21, 0.6, 0.9);
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Late" + k, ["color"] = new List<object?> { (double)col.R, (double)col.G, (double)col.B } };
            foreach (var kv in SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            var p = Gs.SpawnAt("player", SpawnPoint(pid, k), Quat.Identity, d);
            if (p is IPlayer ip)
                OnPlayerSpawned(ip);
            LabM["joins"] = GdVar.Int(LabM.Get("joins", 0L)) + 1;
        }

        void LabSpawn(double dt)
        {
            if (LabDone)
                return;
            if (!_lab.Has("t"))
            {
                _lab["t"] = 0.0;
                _lab["step"] = 0L;
                _lab["per_team"] = 2L;
                LabM.Clear();
                RoundTime = 14.0;
            }
            _lab["t"] = T + dt;
            double t = T;
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            var steps = new (double At, string What)[] { (0.5, "join"), (1.2, "join"), (2.0, "join"), (5.0, "join"), (6.0, "per3"), (8.0, "leave"),
                (9.0, "flip"), (10.0, "per1"), (11.0, "join") };
            int i = Step;
            if (i < steps.Length && t >= steps[i].At)
            {
                switch (steps[i].What)
                {
                    case "join":
                        LabJoin((int)GdVar.Int(LabM.Get("joins", 0L)));
                        break;
                    case "per3":
                        _lab["per_team"] = 3L;
                        Balance();
                        break;
                    case "per1":
                        _lab["per_team"] = 1L;
                        Balance();
                        break;
                    case "leave":
                        if (Game.PlayersByPeer.TryGetValue(3, out var q) && q != null)
                        {
                            DropMower(3);
                            Gs.Despawn(q.Eid);
                            OnPlayerLeft(3);
                        }
                        break;
                    case "flip":
                        if (Mowers.TryGetValue(1, out var fv) && fv.Valid)
                            fv.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitX, (float)Math.PI);
                        break;
                }
                _lab["step"] = (long)(i + 1);
            }
            // Checks: never two riders on one mower, never one mower for two players; parked mowers apart.
            var byV = new Dictionary<int, int>();
            foreach (var ip in Players())
                if (ip is PlayerBody p && p.Vehicle is VehicleBody pv && pv.Valid)
                {
                    byV[pv.Eid] = byV.TryGetValue(pv.Eid, out var c) ? c + 1 : 1;
                    if (byV[pv.Eid] > 1)
                        LabM["shared_mower"] = GdFormat.F("%d at %.1f s", (long)p.PeerId, t);
                }
            foreach (var ip in Players())
                if (Mowers.TryGetValue(ip.PeerId, out var v) && v.Valid && v.Driver != null && v.Driver != ip)
                    LabM["wrong_driver"] = GdFormat.F("%d at %.1f s", (long)ip.PeerId, t);
            if (Phase == RoundPhase.Countdown && Rounds.PhaseT < 0.3)
            {
                var ids = Mowers.Keys();
                for (int a = 0; a < ids.Count; a++)
                    for (int b = a + 1; b < ids.Count; b++)
                    {
                        var va = Mowers[ids[a]];
                        var vb = Mowers[ids[b]];
                        if (va.Valid && vb.Valid)
                        {
                            double g = new Vec2(va.Position.X - vb.Position.X, va.Position.Z - vb.Position.Z).Length();
                            LabM["min_parked_gap"] = Sn(Math.Min(GdVar.Float(LabM.Get("min_parked_gap", 99.0)), g), 0.01);
                        }
                    }
            }
            if (RoundN >= 2 && Phase == RoundPhase.Play && !_lab.Has("end"))
                _lab["end"] = t + 1.5;
            if (_lab.Has("end") && t >= GdVar.Float(_lab["end"]))
            {
                var unseated = new List<object?>();
                foreach (var ip in Players())
                    if (ip is PlayerBody p && !p.Benched && (p.Vehicle == null || !Mowers.TryGetValue(p.PeerId, out var mv) || p.Vehicle != mv))
                        unseated.Add((long)p.PeerId);
                LabM["unseated"] = unseated;
                LabM["players"] = (long)Players().Count;
                LabM["teams"] = new List<object?> { (long)TeamIds(0).Count, (long)TeamIds(1).Count };
                var bad = new List<string>();
                if (GdVar.Float(LabM.Get("min_seat_gap", 99.0)) < R.SpotGap - 0.05)
                    bad.Add("a mower spawned on another");
                if (GdVar.Float(LabM.Get("min_parked_gap", 99.0)) < R.SpotGap - 0.3)
                    bad.Add("parked mowers overlap");
                if (LabM.Has("shared_mower") || LabM.Has("wrong_driver"))
                    bad.Add("two riders on one mower");
                if (unseated.Count > 0)
                    bad.Add("someone without their mower");
                if (GdVar.Int(LabM.Get("joins", 0L)) < 5)
                    bad.Add("joins didn't run");
                LabM["result"] = bad.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", bad);
                LabDone = true;
            }
        }

        /// <summary>game.gd:604-618 the mow_bots report once the match is done.</summary>
        void LabBotsReport()
        {
            if (Lab != "mow_bots" || LabDone || !(Phase == RoundPhase.Done || IsOver()))
                return;
            LabDone = true;
            var w = Rounds.MatchWinners();
            long Sum(GdDict<int, long> d) { long s = 0; foreach (var v in d.Values()) s += v; return s; }
            var shares = new List<object?>();
            foreach (var (r, b) in RoundShare)
                shares.Add(new List<object?> { r, b });
            LabM["rounds"] = (long)RoundN;
            LabM["round_share"] = shares;
            LabM["rams"] = Sum(S.Rams);
            LabM["gnome_hits"] = Sum(S.GnomeHits);
            LabM["dog_hits"] = Sum(S.DogHits);
            LabM["sprinklers"] = (long)S.Sprinkles;
            LabM["regrown"] = (long)S.Regrown;
            LabM["dog_runs"] = (long)S.DogRuns;
            LabM["players"] = (long)Players().Count;
            LabM["winner"] = w.Count > 0 ? TeamRules.TeamNames[TeamOf(w[0])] : "none";
            if (w.Count == 0)
                LabM["result"] = "FAIL: no winner";
            else if (Sum(S.Rams) < 1)
                LabM["result"] = "FAIL: the bots never rammed anyone";
            else if (_lab.Has("bad_count"))
                LabM["result"] = "FAIL: " + GdVar.Str(_lab["bad_count"]);
            else if (RoundShare.Count == 0 || RoundShare[0].R + RoundShare[0].B < 0.5)
                LabM["result"] = "FAIL: the bots mowed less than half the lawn in round 1";
            else
                LabM["result"] = "ok";
        }
    }
}
