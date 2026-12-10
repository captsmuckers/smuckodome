using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>The server-side match of games/artillery/game.gd: settings, squads, units, hazards (this file, card
    /// P4-ART-02) and the turn machine (Match.Turn.cs, P4-ART-03). Engine work goes through <see cref="Host"/>.</summary>
    public sealed partial class Match
    {
        public const double StartT = 1.5;            // game.gd:84
        public const double AimMargin = 20.0;        // :85 a client's aim point is clamped to the map plus this
        public const double SettleMin = 0.6;         // :86
        public const double SettleMax = 10.0;        // :87
        public const double ChargeT = 1.4;           // :88 seconds of holding {grab} for full power
        public const double FlipWindow = 0.25;       // :89 a second {jump} this soon = backflip
        /// <summary>game.gd:90 WIND_MAX.</summary>
        public static readonly GdDict<string, double> WindMax = new GdDict<string, double> { ["off"] = 0.0, ["normal"] = 5.0, ["strong"] = 9.0 };
        public const int SdDamage = 5;               // :91 sudden death: every unit loses this at the start of each rotation
        /// <summary>game.gd:92-93 SQUAD_COLORS.</summary>
        public static readonly Rgba[] SquadColors = { new Rgba(0.95f, 0.3f, 0.25f), new Rgba(0.3f, 0.55f, 1.0f), new Rgba(0.35f, 0.85f, 0.35f),
            new Rgba(1.0f, 0.8f, 0.2f), new Rgba(0.8f, 0.4f, 0.95f), new Rgba(0.25f, 0.9f, 0.9f) };

        /// <summary>The META settings defaults (game.gd:52-71), in order (opt() falls back to them).</summary>
        public static readonly GdDict<string, object?> SettingDefaults = new GdDict<string, object?>
        {
            ["map"] = "island", ["turn_time"] = 30L, ["units"] = 0L, ["hp"] = 100L, ["sd_rotations"] = 6L, ["retreat"] = 3L,
            ["hazards"] = "normal", ["wind"] = "normal",
        };

        public readonly IMatchHost Host;
        public IMatchLab? Lab;

        public long LevelSeed = -1;
        public Terrain Terrain = new Terrain();
        public List<Unit> Units = new List<Unit>();
        public List<ArtSquad> Squads = new List<ArtSquad>();
        public List<Shot> Shots = new List<Shot>();
        public List<ArtProp> Props = new List<ArtProp>();
        public double Wind = 0.0;
        public double Sea = Terrain.Sea0;
        public int RotationN;
        public bool Sudden;
        public double SdRate;
        public int TurnN;
        public double PhaseT;
        /// <summary>wait, start, aim, retreat, settle, over.</summary>
        public string TPhase = "wait";
        public int Active = -1;
        public int ActiveSq = -1;
        public int Weapon;
        public int Fuse = 3;
        public int ShotsLeft;
        public bool Fired;
        public double Charge = -1.0;
        public Vector2 Aim = new Vector2(1, 0);
        public Vector2 AimPt = Vector2.Zero;
        public GdDict<int, ArtCtl> Ctl = new GdDict<int, ArtCtl>();
        GdDict<int, int> _prevB = new GdDict<int, int>();
        double _jumpWait = -1.0;
        double _settleT;
        GdDict<int, bool> _rotHad = new GdDict<int, bool>();
        int _shotId;
        int _evN;
        int _snapT;
        Bot? _bot;
        GodotRng _rng = new GodotRng(0);
        double _sdStartSea;
        List<int> _aliveAtSettle = new List<int>();
        List<int> _aliveTurnStart = new List<int>();
        public GdDict<int, ArtStats> Stats = new GdDict<int, ArtStats>();
        public GdDict<string, object?> LabCfg = new GdDict<string, object?>();
        bool _started;
        GdDict<int, bool> _idle = new GdDict<int, bool>();
        bool _turnInput;
        public List<int> Watching = new List<int>();
        /// <summary>--art-shot=map|crater|flight|timer: screenshot staging (never in play).</summary>
        public string ShotMode = "";

        public Match(IMatchHost host) { Host = host; }

        public bool Started => _started;
        /// <summary>The active squad's owner pressed something this turn (set by Wake; drivers may set it).</summary>
        public bool TurnInput { get => _turnInput; set => _turnInput = value; }
        public double SettleT => _settleT;
        public double JumpWait => _jumpWait;
        public Bot? CurrentBot => _bot;
        /// <summary>The match's own generator (game.gd:123 _rng: first squad, wind).</summary>
        public GodotRng MatchRng => _rng;

        /// <summary>game.gd:319-363 practice_reset (the pure part, ported for the headless art_practice lab, card
        /// P4-ART-07): the decided match starts over: a fresh island (the same seed), no squads, units, hazards or
        /// shots, the sea back down; the next round_tick makes the squads again. The view reset and the _c_reset rpc
        /// are the host's (<see cref="IMatchHost.OnPracticeReset"/>); _fixed (the chunk repair log) is P4-ART-04's.</summary>
        public void PracticeReset(int expectedSquads)
        {
            int sqN = Terrain != null ? Terrain.Squads : expectedSquads;
            Terrain = new Terrain();
            Terrain.Generate(GdVar.Str(Opt("map")), LevelSeed, sqN);
            Squads.Clear();
            Units.Clear();
            Shots.Clear();
            Props.Clear();
            Stats.Clear();
            Sea = Terrain.Sea0;
            RotationN = 0;
            Sudden = false;
            SdRate = 0.0;
            _sdStartSea = 0.0;
            TurnN = 0;
            TPhase = "wait";
            Active = -1;
            ActiveSq = -1;
            Weapon = 0;
            Fuse = 3;
            ShotsLeft = 0;
            Fired = false;
            Charge = -1.0;
            Ctl.Clear();
            _prevB.Clear();
            _jumpWait = -1.0;
            _settleT = 0.0;
            _rotHad.Clear();
            _bot = null;
            _aliveAtSettle = new List<int>();
            _aliveTurnStart = new List<int>();
            Watching = new List<int>();
            _started = false;
            Host.OnPracticeReset();
            Lab?.OnEvent("practice_reset", new GdDict<string, object?>());
        }

        /// <summary>game.gd:164-180 opt: lab_cfg, else the framework's setting / --set, else the META default.
        /// GODOT-BUG? an id with no META row runs into the {"use": "bots"} row (no "id") and errors; here: null.</summary>
        public object? Opt(string id)
        {
            if (LabCfg.Has(id))
                return LabCfg[id];
            object? v = Host.Setting(id);
            if (v != null)
                return v;
            return SettingDefaults.Get(id, null);
        }

        /// <summary>game.gd:183-187 units_per_squad.</summary>
        public int UnitsPerSquad(int n)
        {
            int u = (int)GdVar.Int(Opt("units"));
            if (u > 0)
                return (int)GdMath.ClampI(u, 1, 6);
            return n <= 3 ? 4 : 3;
        }

        /// <summary>Godot hash(int): hash_one_uint64 of the 64-bit value.</summary>
        static long HashInt(long x)
        {
            ulong v = unchecked((ulong)x);
            v = unchecked((~v) + (v << 18));
            v ^= v >> 31;
            v = unchecked(v * 21);
            v ^= v >> 11;
            v = unchecked(v + (v << 6));
            v ^= v >> 22;
            return (uint)v;
        }

        /// <summary>game.gd:384-450 _start_match: squads are made when play starts.</summary>
        public void StartMatch()
        {
            _started = true;
            _rng.Seed = HashInt(LevelSeed) ^ 0x5eed;
            var ids = Host.Everyone();
            GdSort.Natural(ids);
            if (LabCfg.Has("order"))
            {
                ids = new List<int>();
                foreach (object? o in (List<object?>)LabCfg["order"]!)
                    ids.Add((int)GdVar.Int(o));
            }
            if (ids.Count == 0)   // nobody here (everyone dropped during the pre-match screen): no match to play
            {
                TPhase = "over";
                Host.LogLine("Artillery: nobody to play, the match ends");
                Host.EndRound(new List<int>());
                Lab?.OnEvent("over", new GdDict<string, object?> { ["squads"] = new List<int>() });
                return;
            }
            int n = (int)GdMath.ClampI(ids.Count, 1, 6);
            Watching = ids.GetRange(n, ids.Count - n);   // (2-6 squads: a 7th+ person, via the host's pick or a join, watches)
            if (Watching.Count > 0)
            {
                var names = new List<string>();
                foreach (int p in Watching)
                    names.Add(Host.PNameOf(p));
                Host.Announce(GdFormat.F("SQUADS FULL (6): %s WATCH%s", string.Join(", ", names), Watching.Count == 1 ? "ES" : ""), true);
            }
            int per = UnitsPerSquad(System.Math.Max(n, 2));
            int hp = (int)GdVar.Int(Opt("hp"));
            var spots = Terrain.Spawns(LevelSeed, System.Math.Max(n, 2), per);
            int uid = 1;
            for (int k = 0; k < n; k++)
            {
                int pid = ids[k];
                string? bodyLook = Host.BodyLook(pid);
                string pname = Host.PNameOf(pid);
                bool bot = IsAi(pid);
                var info = Host.PlayerInfo(pid);
                var nm = Names.SquadFor(info ?? new GdDict<string, object?>(), pname, per, bot && info == null, k);
                var sq = new ArtSquad
                {
                    Pid = pid, Name = nm.Name, Color = SquadColors[k % SquadColors.Length], Next = 0, Locker = Weapons.Locker(), Out = false,
                    Look = bodyLook ?? GdVar.Str((info ?? new GdDict<string, object?>()).Get("look", "")),
                };
                for (int s = 0; s < per; s++)
                {
                    var u = new Unit();
                    u.Id = uid;
                    uid += 1;
                    u.Squad = k;
                    u.Slot = s;
                    u.Name = nm.Units[s];
                    Vector2 at = spots[k][s];
                    if (LabCfg.Has("spawns"))   // (labs: x only, standing on the top surface there)
                    {
                        var row = (List<object?>)((List<object?>)LabCfg["spawns"]!)[k]!;
                        double lx = GdVar.Float(row[s]);
                        at = new Vector2((float)lx, (float)Terrain.TopAt(lx));
                    }
                    u.X = at.X;
                    u.Y = at.Y;
                    u.Hp = hp;
                    u.Facing = at.X < Terrain.WidthM() * 0.5 ? 1 : -1;
                    Units.Add(u);
                    sq.Units.Add(u.Id);
                }
                Squads.Add(sq);
                Stats[k] = new ArtStats();
            }
            Host.OnRoster();
            ActiveSq = (LabCfg.Has("first") ? (int)GdVar.Int(LabCfg["first"]) : (int)(_rng.Randi() % (uint)Squads.Count)) - 1;
            TPhase = "settle";
            _settleT = SettleMax;
            Lab?.OnStarted();
            PlaceHazards();
            if (ShotMode == "crater")   // (screenshot staging: a few real blasts next to the first unit)
            {
                var u0 = Units[0];
                foreach (double dx in new[] { -5.0, 4.0, 9.0 })
                {
                    double x = u0.X + dx;
                    Explode(new Vector2((float)x, (float)(Terrain.TopAt(x) - 0.4)), ArtBlast.Of(Weapons.ById("rocket")!), 0, 0);
                }
            }
        }

        /// <summary>game.gd:453-477 _place_hazards: mines and fuel drums, dense, seeded by the level.</summary>
        void PlaceHazards()
        {
            string how = GdVar.Str(Opt("hazards"));
            if (how == "off")
                return;
            double k = how == "lots" ? 2.0 : 1.0;
            var want = new GdDict<string, int> { ["mine"] = (int)((4 + Squads.Count) * k), ["drum"] = (int)((2 + Squads.Count / 2) * k) };
            var rng = new Seeded(LevelSeed, new object[] { "art_hazards", Squads.Count, how });
            var spots = rng.Shuffled(Terrain.StandSpots());
            int id = 1;
            foreach (string kind in new[] { "mine", "drum" })
            {
                int n = 0;
                foreach (Vector2 sp in spots)
                {
                    if (n >= want[kind])
                        break;
                    bool ok = true;
                    foreach (var u in Units)
                    {
                        if (new Vector2((float)u.X, (float)u.Y).DistanceTo(sp) < 3.5)
                            ok = false;
                    }
                    foreach (var p in Props)
                    {
                        if (new Vector2((float)p.X, (float)p.Y).DistanceTo(sp) < 2.5)
                            ok = false;
                    }
                    if (ok)
                    {
                        Props.Add(new ArtProp { Id = id, Kind = kind, X = sp.X, Y = sp.Y, Vy = 0.0, Alive = true, Fuse = -1.0 });
                        id += 1;
                        n += 1;
                    }
                }
            }
        }

        /// <summary>game.gd:480-509 _props_tick: hazards drop when the ground goes, drown, mines trigger, fuses burn.</summary>
        void PropsTick(double dt)
        {
            foreach (var p in Props)
            {
                if (!p.Alive)
                    continue;
                if (!Terrain.IsSolid(p.X, p.Y - 0.08))   // the ground went: it drops
                {
                    p.Vy = p.Vy + Sim.G * dt;
                    double ny = p.Y + p.Vy * dt;
                    if (Terrain.IsSolid(p.X, ny))
                    {
                        double sy = Sim.SurfaceBelow(Terrain, p.X, p.Y + 0.3, 1.0);
                        p.Y = !double.IsNaN(sy) ? sy : ny;
                        p.Vy = 0.0;
                    }
                    else
                    {
                        p.Y = ny;
                    }
                }
                if (p.Y < Sea)
                {
                    p.Alive = false;
                    Emit("q", p.Id, 1);
                    continue;
                }
                var hz = Weapons.Hazards[p.Kind];
                if (p.Kind == "mine" && p.Fuse < 0.0 && TPhase != "start")
                {
                    foreach (var u in Units)
                    {
                        if (u.Alive && new Vector2((float)(u.X - p.X), (float)(u.Y - p.Y)).LengthGd() < (hz.Trigger ?? 0.0))
                        {
                            p.Fuse = hz.Fuse;
                            Emit("m", p.Id);
                            break;
                        }
                    }
                }
                if (p.Fuse >= 0.0)
                {
                    p.Fuse = p.Fuse - dt;
                    if (p.Fuse <= 0.0)
                    {
                        p.Alive = false;
                        Emit("q", p.Id, 0);
                        Explode(new Vector2((float)p.X, (float)(p.Y + 0.3)), ArtBlast.Of(hz), 0, 0);
                    }
                }
            }
        }

        /// <summary>game.gd:512-521 _roster.</summary>
        public List<ArtRosterSquad> Roster()
        {
            var output = new List<ArtRosterSquad>();
            foreach (var sq in Squads)
            {
                var r = new ArtRosterSquad { Pid = sq.Pid, Name = sq.Name, Color = sq.Color, Look = sq.Look };
                foreach (int id in sq.Units)
                {
                    var u = UnitById(id)!;
                    r.Units.Add((u.Id, u.Name));
                }
                output.Add(r);
            }
            return output;
        }

        /// <summary>game.gd:526-531 _is_ai: bots, players who left, everyone in the labs, AWAY or idle people.</summary>
        public bool IsAi(int pid)
        {
            if (ShotMode != "" && !(ShotMode == "timer" && pid == 1))
                return true;
            string lab = Host.LabName;
            if (lab == "smoke" || (lab.StartsWith("art_", System.StringComparison.Ordinal) && !LabHumans().Contains(pid)))
                return true;
            return Host.IsBotId(pid) || !Host.HasBody(pid) || _idle.Has(pid) || Host.IsAway(pid);
        }

        List<int> LabHumans()
        {
            var output = new List<int>();
            if (LabCfg.Get("humans", null) is List<object?> l)
            {
                foreach (object? o in l)
                    output.Add((int)GdVar.Int(o));
            }
            return output;
        }

        /// <summary>game.gd:535-541 _wake: the active squad's owner pressed something.</summary>
        public void Wake(int pid)
        {
            _turnInput = true;
            if (_idle.Remove(pid))
                Host.LogLine(GdFormat.F("Artillery: %s is back (their squad was on autopilot)", Host.PNameOf(pid)));
            if (Host.IsAway(pid))
                Host.ClearAway(pid);
        }

        /// <summary>game.gd:544-548 unit (null when no unit has the id).</summary>
        public Unit? UnitById(int id)
        {
            foreach (var u in Units)
            {
                if (u.Id == id)
                    return u;
            }
            return null;
        }

        /// <summary>game.gd:551-556 squad_alive.</summary>
        public bool SquadAlive(int k)
        {
            foreach (int id in Squads[k].Units)
            {
                var u = UnitById(id);
                if (u != null && u.Alive)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:559-564 alive_squads.</summary>
        public List<int> AliveSquads()
        {
            var output = new List<int>();
            for (int k = 0; k < Squads.Count; k++)
            {
                if (SquadAlive(k))
                    output.Add(k);
            }
            return output;
        }

        /// <summary>game.gd:748-749 muzzle: where shots leave a unit.</summary>
        public Vector2 Muzzle(Unit u) => new Vector2((float)u.X, (float)(u.Y + 0.85));

        /// <summary>game.gd:1013-1016 pick: the active unit's weapon (bots call this too).</summary>
        public void Pick(int w, int fz)
        {
            if (w >= 0 && w < Weapons.List.Count && Squads[ActiveSq].Locker.Get(w, -1) != 0)
                Weapon = w;
            Fuse = (int)GdMath.ClampI(fz, 1, 5);
        }

        /// <summary>game.gd:1066-1071 _emit: an ordered event for every screen.</summary>
        void Emit(params object?[] ev)
        {
            _evN += 1;
            Host.OnEmit(ev);
        }
    }
}
