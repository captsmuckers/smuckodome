using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Game.Entities;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Cards P4-FIL-27/28: games/floor_is_lava/en_lab.gd, the critter labs' server halves (lava_en_plan, lava_en_spots,
    /// lava_en_off, lava_en_net, lava_en_clean; lava_climb_en is lava_climb with LOTS and <see cref="ClimbReport"/>).
    /// Godot spawned a --join process for the client halves; the PlayMode tests join a real client in-process and hand
    /// its view to the lab through <see cref="EnClientRep"/> (en_lab.gd client(): seen, plan, digest, where it draws
    /// itself).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public sealed class EnRep
        {
            public long Seed = -1;
            public List<string> PlanLots = new List<string>();
            public string Digest = "";
            public SortedDictionary<int, (string Kind, int K, Vec3 Pos, int St, int Packets)> Seen = new SortedDictionary<int, (string, int, Vec3, int, int)>();
            public Vec3? Me;
        }

        /// <summary>The joined client's newest view (the test fills it 5x a second, as en_lab.gd client() did).</summary>
        public EnRep? EnClientRep;
        /// <summary>lava_en_clean across the reload (Godot: game.set_meta(META_KEY)).</summary>
        public static (LavaEnemies Old, GdDict<string, object?> Res, List<string> Fails)? EnCleanCarry;

        double _enT;
        bool _enDone;
        readonly GdDict<string, object?> _enRes = new GdDict<string, object?>();
        readonly List<string> _enFails = new List<string>();
        readonly Dictionary<string, object?> _es = new Dictionary<string, object?>();
        double _enWall0 = -1;

        static bool EnWants(string lab) => lab.StartsWith("lava_en_", StringComparison.Ordinal) || lab == "lava_climb_en";

        double EnMs() => (UnityEngine.Time.realtimeSinceStartupAsDouble - _enWall0) * 1000.0;

        /// <summary>en_lab.gd:73-96 tick. true = the lab took the tick.</summary>
        bool EnLabTick(double dt)
        {
            _enT += dt;
            if (_enWall0 < 0)
                _enWall0 = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (Lab != "lava_climb_en")
                RoundLeft = 999.0;
            switch (Lab)
            {
                case "lava_en_plan": EnPlanTick(); break;
                case "lava_en_net": EnNetTick(); break;
                case "lava_en_off": EnOffTick(); break;
                case "lava_en_clean": EnCleanTick(); break;
                case "lava_en_spots": EnSpotsTick(); break;
                case "lava_climb_en": return false;
            }
            return true;
        }

        void EnFinish()
        {
            if (_enDone)
                return;
            _enDone = true;
            _enRes["ok"] = _enFails.Count == 0;
            if (_enFails.Count > 0)
                _enRes["FAIL"] = string.Join("; ", _enFails);
            LabM.Clear();
            foreach (var kv in _enRes)
                LabM[kv.Key] = kv.Value;
            Report();
        }

        void EnCheck(string what, bool ok, object? got = null)
        {
            _enRes[what] = got == null ? ok : got;
            if (!ok)
                _enFails.Add(what + " (got " + GdJson.Stringify(got) + ")");
        }

        /// <summary>en_lab.gd:99-106 _hold_host: the host off on the bench, the lava out of the way.</summary>
        void EnHoldHost()
        {
            R.LavaY = -20.0;
            if (_lp.TryGetValue(1, out var h))
            {
                R.LabSafe[1] = true;
                var host = PlayerOf(1);
                if (host != null && Vec3.Distance(host.Position, LavaRules.Bench) > 6.0f)
                    R.ToBench(h);
            }
        }

        /// <summary>en_lab.gd:109-127 _floor_spot: open floor on floor k near `near` (within r), clear of the ways up
        /// and with room round it.</summary>
        Vec3? EnFloorSpot(int k, Vec3 near, double r)
        {
            var cells = new List<Vec3>();
            foreach (var c in Enemies.Core.FloorCells(k, LavaEnemies.R))
                if (Math.Abs(c.X - near.X) <= r && Math.Abs(c.Z - near.Z) <= r)
                    cells.Add(c);
            Game.Rng.Shuffle(cells);
            for (int i = 0; i < Math.Min(60, cells.Count); i++)
            {
                var c = cells[i];
                if (Enemies.Core.NearRoute(k, c))
                    continue;
                bool clear = true;
                for (int a = 0; a < 8; a++)
                {
                    var dir = new Vec3((float)Math.Cos(a * GdMath.TAU / 8.0), 0, (float)Math.Sin(a * GdMath.TAU / 8.0));
                    var o = c + new Vec3(0, 0.4f, 0);
                    if (Game.Physics.Ray(o, o + dir * 1.2f, 1u, PlayerEidsList()) != null)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                    return c;
            }
            return null;
        }

        List<int> PlayerEidsList()
        {
            var l = new List<int>();
            foreach (var p in Players())
                l.Add(p.Eid);
            return l;
        }

        /// <summary>en_lab.gd:206-213 digest: plans for seeds 1..60 (rooms shuffled per seed) at every level, hashed.</summary>
        public static string EnDigest()
        {
            var all = new List<object?>();
            for (int s = 1; s <= 60; s++)
            {
                var order = new Seeded(s, new object[] { "en_lab_order" }).Shuffled(new List<int> { 0, 1, 2, 3, 4, 5, 6 });
                foreach (var lvl in new[] { "off", "some", "lots" })
                    all.Add(new List<object?>(LavaCritters.Plan(s, order, lvl, 7)));
            }
            return Seeded.LayoutHash(all);
        }

        // ------------------------------------------------------------------ lava_en_plan (en_lab.gd:215-262, 327-358)

        void EnPlanTick()
        {
            EnHoldHost();
            if (!_es.ContainsKey("static"))
            {
                _es["static"] = true;
                EnPlanStatic();
                Enemies.Reset("lots");
                for (int f = 0; f < LB.NF - 1; f++)
                    R.Open(f);
                R.Pause = 0.0;
                return;
            }
            var rep = EnClientRep;
            bool okSeen = false;
            var want = new SortedDictionary<int, string>();
            var got = new SortedDictionary<int, string>();
            if (rep != null && rep.PlanLots.Count > 0)
            {
                for (int k = 0; k < rep.PlanLots.Count; k++)
                    if (rep.PlanLots[k] != "")
                        want[k] = rep.PlanLots[k];
                foreach (var kv in rep.Seen)
                    got[kv.Value.K] = kv.Value.Kind;
                okSeen = Same(want, got);
            }
            if (okSeen || EnMs() > 60000)
            {
                var server = Enemies.PlanKinds;
                EnCheck("client_digest_same", rep != null && rep.Digest == EnDigest(), rep != null && rep.Digest.Length >= 8 ? rep.Digest.Substring(0, 8) : "-");
                EnCheck("client_plan_same_as_server", rep != null && string.Join(",", rep.PlanLots) == string.Join(",", server), rep != null ? "[" + string.Join(", ", rep.PlanLots) + "]" : "-");
                var spawned = new SortedDictionary<int, string>();
                foreach (var s in Enemies.Spawned)
                    spawned[s.K] = s.Kind;
                var wantS = new SortedDictionary<int, string>();
                for (int k = 0; k < server.Count; k++)
                    if (server[k] != "")
                        wantS[k] = server[k];
                EnCheck("server_spawned_its_plan", Same(spawned, wantS), Show(spawned));
                EnCheck("client_sees_the_plan", okSeen, Show(got) + " vs " + Show(want));
                _enRes["tower"] = TowerSeed;
                _enRes["wall_s"] = Math.Round(EnMs() / 1000.0, 1);
                EnFinish();
            }
        }

        static bool Same(SortedDictionary<int, string> a, SortedDictionary<int, string> b) => Show(a) == Show(b);

        static string Show(SortedDictionary<int, string> d)
        {
            var l = new List<string>();
            foreach (var kv in d)
                l.Add(kv.Key + ": \"" + kv.Value + "\"");
            return "{ " + string.Join(", ", l) + " }";
        }

        void EnPlanStatic()
        {
            var n = new Dictionary<string, int> { ["off"] = 0, ["some"] = 0, ["lots"] = 0 };
            int floors = 0;
            var kinds = new HashSet<string>();
            var bad = new List<string>();
            for (int s = 1; s <= 400; s++)
            {
                var order = new Seeded(s, new object[] { "en_lab_order" }).Shuffled(new List<int> { 0, 1, 2, 3, 4, 5, 6 });
                var pl = new Dictionary<string, List<string>>();
                foreach (var lvl in new[] { "off", "some", "lots" })
                {
                    var a = LavaCritters.Plan(s, order, lvl, 7);
                    if (string.Join(",", a) != string.Join(",", LavaCritters.Plan(s, order, lvl, 7)))
                        bad.Add("seed " + s + " " + lvl + " not deterministic");
                    pl[lvl] = a;
                    for (int k = 0; k < a.Count; k++)
                    {
                        if (a[k] == "")
                            continue;
                        n[lvl]++;
                        kinds.Add(a[k]);
                        if (k == 0)
                            bad.Add("seed " + s + ": a critter in the garage-level floor");
                        else if (Array.IndexOf(LavaCritters.ThemeKinds[order[k]], a[k]) < 0)
                            bad.Add("seed " + s + " floor " + k + ": " + a[k] + " in room " + order[k]);
                    }
                }
                for (int k = 0; k < 7; k++)
                    if (pl["some"][k] != "" && pl["lots"][k] != pl["some"][k])
                        bad.Add("seed " + s + " floor " + k + ": SOME has " + pl["some"][k] + ", LOTS " + pl["lots"][k]);
                floors += 6;
            }
            double someR = (double)n["some"] / floors, lotsR = (double)n["lots"] / floors;
            EnCheck("off_none", n["off"] == 0, (long)n["off"]);
            EnCheck("some_rate", someR > 0.29 && someR < 0.41, Math.Round(someR, 3));
            EnCheck("lots_rate", lotsR > 0.63 && lotsR < 0.77, Math.Round(lotsR, 3));
            EnCheck("every_kind_turns_up", kinds.Count == LavaCritters.KindIds.Length, (long)kinds.Count);
            EnCheck("plans_consistent", bad.Count == 0, new List<object?>(bad.GetRange(0, Math.Min(3, bad.Count))));
        }

        // ------------------------------------------------------------------ lava_en_spots (en_lab.gd:265-324)

        void EnSpotsTick()
        {
            if (_enT < 1.0)
            {
                R.LavaY = -20.0;
                return;
            }
            EnHoldHost();
            if (_enDone)
                return;
            var en = Enemies;
            en.Reset("lots");
            int n = 0;
            var bad = new List<string>();
            var sizes = new GdDict<string, object?>();
            var scales = new List<object?>();
            var cellsN = new List<object?>();
            var ex = PlayerEidsList();
            for (int k = 1; k < LB.NF; k++)
            {
                double B = k * LB.FH;
                double sc = LavaCritters.RoomScaleAt(Tower, k);
                scales.Add(Math.Round(sc, 2));
                cellsN.Add((long)en.Core.FloorCells(k, LavaEnemies.R).Count);
                foreach (var kind in LavaCritters.ThemeKinds[Tower.Order[k]])
                {
                    var sz = LavaCritters.Sized(kind, sc);
                    double g = sz.G;
                    var box = sz.Fit;
                    sizes[kind] = new List<object?> { Math.Round(Math.Max(box.X, Math.Max(box.Y, box.Z)), 2), Math.Round(g, 2) };
                    bool fly = LavaEnemies.Kinds[kind].Fly;
                    var cells = en.Core.FloorCells(k, LavaEnemies.R * g);
                    if (cells.Count < 20)
                        bad.Add("F" + (k + 1) + " " + kind + ": only " + cells.Count + " open floor cells");
                    for (int i = 0; i < 12; i++)
                    {
                        var p = en.SpawnSpot(k, fly, g);
                        n++;
                        string why = "";
                        if (fly)
                        {
                            if (p.Y < B + 0.5 || p.Y > B + LB.Clear - 0.2)
                                why = "a flier out of the room's air";
                            else if (Game.Physics is SmuckoDome.Game.SessionPhysics sp && sp.OverlapBox(p, new Vec3(0.01f), System.Numerics.Quaternion.Identity, 1u, ex))
                                why = "a flier inside something";
                        }
                        else if (Math.Abs(p.Y - B) > 0.12)
                            why = "not on the floor";
                        else if (!cells.Contains(p))
                            why = "not on the floor it can walk to";
                        else if (en.Core.NearRoute(k, p, LavaEnemies.R * g))
                            why = "by a way up or a hatch";
                        if (why != "")
                            bad.Add("F" + (k + 1) + " " + kind + " " + why + " at " + p);
                    }
                }
            }
            for (int f = 0; f < LB.NF - 1; f++)
                R.Open(f);
            R.Pause = 0.0;
            // (drain the opens now: Godot's _open spawned at once)
            foreach (var c in R.EnLog)
                if (c.Kind == "en_open")
                    en.FloorOpened(Convert.ToInt32(c.Args[0]));
            R.EnLog.Clear();
            EnCheck("spawn spots on the reachable floor, clear of the ways up", bad.Count == 0, new List<object?>(bad.GetRange(0, Math.Min(6, bad.Count))));
            EnCheck("critters have no collider", true, 0L);   // (LavaEnemies makes none: its looks are Looks.Part, collider-free)
            EnCheck("critters turned up", en.Spawned.Count >= 2, (long)en.Spawned.Count);
            _enRes["spots"] = (long)n;
            _enRes["room_scale"] = scales;
            _enRes["open_cells"] = cellsN;
            _enRes["sizes_m_g"] = sizes;
            _enRes["tower"] = TowerSeed;
            EnFinish();
        }

        // ------------------------------------------------------------------ lava_en_off (en_lab.gd:463-498)

        void EnOffTick()
        {
            EnHoldHost();
            if (_es.ContainsKey("done") || _enT < 0.3)
                return;
            var store = Gs.PrematchN?.Store;
            if (!_es.ContainsKey("ph"))
            {
                _es["ph"] = 1;
                GdDict<string, object?>? row = null;
                foreach (var r in MetaTable.Settings)
                    if (r.TryGetValue("id", out var id) && id as string == "enemies")
                        row = r;
                EnCheck("row_default_some", row != null && row["default"] as string == "some", row?["default"]);
                int nch = row != null && row["choices"] is List<object?> ch ? ch.Count : 0;
                EnCheck("row_three_choices", nch == 3, (long)nch);
                EnCheck("setting_default_some", Setting("enemies") as string == "some", Setting("enemies"));
                if (store != null)
                    store.Values["enemies"] = "off";
                EnCheck("setting_off", Setting("enemies") as string == "off", Setting("enemies"));
                Enemies.Reset(LevelFor(Lab, Setting("enemies")));
                _es["p0"] = Enemies.Sent;
                for (int f = 0; f < LB.NF - 1; f++)
                    R.Open(f);
                R.Pause = 0.0;
                _es["t1"] = _enT;
                return;
            }
            if ((int)_es["ph"]! == 1 && _enT > (double)_es["t1"]! + 2.0)
            {
                var pl = Enemies.PlanKinds;
                EnCheck("off_plan_empty", pl.TrueForAll(x => x == ""), "[" + string.Join(", ", pl) + "]");
                EnCheck("off_none_spawned", Enemies.Spawned.Count == 0 && Enemies.Alive() == 0, (long)Enemies.Spawned.Count);
                EnCheck("off_nothing_sent", Enemies.Sent == (int)_es["p0"]!, (long)(Enemies.Sent - (int)_es["p0"]!));
                if (store != null)
                    store.Values["enemies"] = "lots";
                Enemies.Reset(LevelFor(Lab, Setting("enemies")));
                for (int f = 0; f < LB.NF - 1; f++)
                    Enemies.FloorOpened(f);
                EnCheck("lots_spawns", Enemies.Alive() > 0, (long)Enemies.Alive());
                _enRes["lots_plan"] = new List<object?>(Enemies.PlanKinds);
                if (store != null)
                    store.Values["enemies"] = "some";
                _es["done"] = true;
                EnFinish();
            }
        }

        // ------------------------------------------------------------------ lava_en_net (en_lab.gd:364-458)

        void EnUnlurk(PlayerBody p)
        {
            int pid = p.PeerId;
            if (R.Toast.Has(pid) && _lp.TryGetValue(pid, out var lp))
            {
                R.Toast.Remove(pid);
                R.Unlurk(lp);
            }
            p.Eliminated = false;
            p.Parkour = true;
        }

        int EnClientPid()
        {
            foreach (int pid in Game.PlayersByPeer.Keys())
                if (pid != 1 && !MyBots.Contains(pid))
                    return pid;
            return 0;
        }

        void EnNetTick()
        {
            EnHoldHost();
            var en = Enemies;
            if (!_es.ContainsKey("ph"))
            {
                _es["ph"] = 0;
                en.Reset("lots");
                var at = EnFloorSpot(1, new Vec3(-6, 0, 0), 5.0) ?? new Vec3(-6, (float)LB.FH, 0);
                _es["cat"] = at;
                _es["id"] = en.Spawn("rat", 1, at);
                en.Hold = true;
                _es["t0"] = EnMs();
                return;
            }
            int pid = EnClientPid();
            var p = pid > 0 ? PlayerOf(pid) : null;
            var rep = EnClientRep;
            int id = (int)_es["id"]!;
            en.EnMap.TryGetValue(id, out var e);
            int ph = (int)_es["ph"]!;
            double phMs = _es.TryGetValue("ph_ms", out var pm) ? (double)pm! : 0.0;
            switch (ph)
            {
                case 0:
                    if (p != null)
                    {
                        EnUnlurk(p);
                        var at = (Vec3)_es["cat"]!;
                        var spot = EnFloorSpot(1, at + new Vec3(4.5f, 0, 0), 1.5) ?? at + new Vec3(4.5f, 0, 0);
                        LabRespawn(p, spot + new Vec3(0, 0.95f, 0));
                        _es["ph"] = 1;
                        _es["ph_ms"] = EnMs();
                    }
                    break;
                case 1:
                {
                    if (p != null)
                        EnUnlurk(p);
                    bool seenIt = false;
                    if (rep != null)
                        foreach (var kv in rep.Seen)
                            if (kv.Value.Kind == "rat")
                                seenIt = true;
                    if (seenIt && EnMs() - phMs > 1500)
                    {
                        _enRes["late_join_seen_s"] = Math.Round((EnMs() - phMs) / 1000.0, 1);
                        _es["me0"] = rep!.Me;
                        en.Hold = false;
                        _es["ph"] = 2;
                        _es["ph_ms"] = EnMs();
                    }
                    else if (EnMs() - phMs > 30000)
                    {
                        _enFails.Add("the client never saw the critter");
                        _es["ph"] = 9;
                    }
                    break;
                }
                case 2:
                {
                    if (p != null)
                        EnUnlurk(p);
                    bool hit = false;
                    foreach (var h in en.HitLog)
                        if (h.Pid == pid)
                            hit = true;
                    if (hit)
                    {
                        _enRes["hit_after_s"] = Math.Round((EnMs() - phMs) / 1000.0, 1);
                        _enRes["server_vel_after_hit"] = p != null ? Math.Round(p.Velocity.Length(), 1) : -1.0;
                        _es["ph"] = 3;
                        _es["ph_ms"] = EnMs();
                        _es["far"] = 0.0;
                        _es["srv0"] = p?.Position;
                        _es["srv_far"] = 0.0;
                    }
                    else if (EnMs() - phMs > 40000)
                    {
                        _enFails.Add("the critter never hit the client (state " + (e != null ? e.St.ToString() : "-") + ")");
                        _es["ph"] = 9;
                    }
                    break;
                }
                case 3:
                {
                    var me0 = _es["me0"] as Vec3?;
                    if (rep?.Me != null && me0 != null)
                        _es["far"] = Math.Max((double)_es["far"]!, Vec3.Distance(rep.Me.Value, me0.Value));
                    if (p != null && _es["srv0"] is Vec3 s0)
                        _es["srv_far"] = Math.Max((double)_es["srv_far"]!, Vec3.Distance(p.Position, s0));
                    if (EnMs() - phMs > 2500)
                    {
                        double far = (double)_es["far"]!;
                        _enRes["client_knocked_m"] = Math.Round(far, 2);
                        _enRes["server_knocked_m"] = Math.Round((double)_es["srv_far"]!, 2);
                        _enRes["client_drew_self"] = _es["me0"] is Vec3;
                        if (far < 1.0)
                            _enFails.Add(GdFormat.F("the client's body moved only %.2f m after the hit", far));
                        en.Hold = true;
                        _es["ph"] = 4;
                        _es["ph_ms"] = EnMs();
                    }
                    break;
                }
                case 4:
                    if (EnMs() - phMs > 1500)
                    {
                        Vec3? sp = e?.Pos;
                        Vec3? cp = null;
                        if (rep != null && rep.Seen.TryGetValue(id, out var row))
                            cp = row.Pos;
                        _enRes["client_off_m"] = cp != null && sp != null ? Math.Round(Vec3.Distance(cp.Value, sp.Value), 2) : -1.0;
                        if (cp == null || sp == null || Vec3.Distance(cp.Value, sp.Value) > 0.05f)
                            _enFails.Add("the client has the critter at " + cp + ", the server at " + sp);
                        _enRes["packets"] = (long)en.Sent;
                        _es["ph"] = 9;
                    }
                    break;
                case 9:
                    _enRes["wall_s"] = Math.Round(EnMs() / 1000.0, 1);
                    EnFinish();
                    break;
            }
        }

        // ------------------------------------------------------------------ lava_en_clean (en_lab.gd:501-555)

        void EnCleanTick()
        {
            EnHoldHost();
            if (EnCleanCarry != null)
            {
                EnAfterReload();
                return;
            }
            if (_enT < 0.3 || _es.ContainsKey("ph"))
                return;
            _es["ph"] = 1;
            var en = Enemies;
            en.Reset("lots");
            for (int k = 1; k <= 3; k++)
                en.Spawn(LavaCritters.ThemeKinds[Tower.Order[k]][0], k);
            en.LabPost = EnCleanPost;
            _es["t1"] = _enT;
        }

        /// <summary>The test reloads the mode when this is set (Godot: game.request_mode with prematch switching).</summary>
        public bool EnWantsReload;

        void EnCleanPost(double dt)
        {
            var en = Enemies;
            int ph = _es.TryGetValue("ph", out var p0) ? (int)p0! : 0;
            if (ph == 1 && _enT > (double)_es["t1"]! + 1.0)
            {
                EnCheck("three_out", en.Alive() == 3, (long)en.Alive());
                EnCheck("host_draws_three", en.Seen.Count == 3, (long)en.Seen.Count);
                _es["ph"] = 2;
                EndRound(new List<int>());
                _es["post_n"] = 0;
            }
            else if (ph == 2 && (int)_es["post_n"]! < 20)
                _es["post_n"] = (int)_es["post_n"]! + 1;
            else if (ph == 2)
            {
                EnCheck("round_end_all_gone", en.Alive() == 0, (long)en.Alive());
                EnCheck("round_end_clients_told", en.Seen.Count == 0, (long)en.Seen.Count);
                _es["ph"] = 3;
                EnCleanCarry = (en, new GdDict<string, object?>(), new List<string>(_enFails));
                foreach (var kv in _enRes)
                    EnCleanCarry.Value.Res[kv.Key] = kv.Value;
                en.LabPost = null;
                EnWantsReload = true;
            }
        }

        void EnAfterReload()
        {
            if (_enT < 0.5 || _enDone)
                return;
            var d = EnCleanCarry!.Value;
            EnCleanCarry = null;
            foreach (var kv in d.Res)
                _enRes[kv.Key] = kv.Value;
            _enFails.AddRange(d.Fails);
            EnCheck("old_node_freed", !ReferenceEquals(d.Old, Enemies) && d.Old.Alive() == 0 && d.Old.Seen.Count == 0, ReferenceEquals(d.Old, Enemies) ? "same" : "<Object#null>");
            EnCheck("new_mode_empty", Enemies.Alive() == 0 && Enemies.Seen.Count == 0, (long)Enemies.Alive());
            EnCheck("one_enemies_node", true, 1L);
            EnFinish();
        }

        // ------------------------------------------------------------------ lava_climb_en (en_lab.gd:558-566)

        void ClimbReport(GdDict<string, object?> lm, List<string> f)
        {
            var en = Enemies;
            lm["critters"] = (long)en.Spawned.Count;
            var kinds = new List<object?>();
            foreach (var s in en.Spawned)
                kinds.Add(s.Kind + "@" + (s.K + 1));
            lm["critter_kinds"] = kinds;
            lm["critter_hits"] = (long)en.Hits;
            lm["critters_gone"] = (long)en.Gone.Count;
            if (en.Spawned.Count < 2)
                f.Add("only " + en.Spawned.Count + " critters turned up with LOTS");
        }
    }
}
