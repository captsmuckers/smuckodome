using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.MowYourStripes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.MowYourStripes.MowRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.MowYourStripes
{
    /// <summary>game.gd:992-998 _c_lawn(data, st): the lawn bytes (deflated) and who is stalled (unreliable ordered).
    /// The packing is engine side until P4-MOW-02 (MowView) lands in Core.</summary>
    public sealed class MowLawnMsg : INetMessage
    {
        public byte[] Data = Array.Empty<byte>();
        public List<int> Stalled = new List<int>();

        public void Write(NetWriter w)
        {
            w.VarInt(Data.Length);
            foreach (byte b in Data) w.Byte(b);
            w.VarInt(Stalled.Count);
            foreach (int p in Stalled) w.VarInt(p);
        }

        public void Read(NetReader r)
        {
            int n = (int)r.VarInt();
            Data = new byte[n];
            for (int i = 0; i < n; i++) Data[i] = r.Byte();
            int k = (int)r.VarInt();
            Stalled = new List<int>(k);
            for (int i = 0; i < k; i++) Stalled.Add((int)r.VarInt());
        }

        public static byte[] Deflate(byte[] raw)
        {
            using var ms = new MemoryStream();
            using (var z = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                z.Write(raw, 0, raw.Length);
            return ms.ToArray();
        }

        public static byte[] Inflate(byte[] packed, int size)
        {
            var o = new byte[size];
            using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            int got = 0;
            while (got < size)
            {
                int n = z.Read(o, got, size - got);
                if (n <= 0) break;
                got += n;
            }
            return got == size ? o : Array.Empty<byte>();
        }
    }

    /// <summary>
    /// games/mow_your_stripes/game.gd (MOW YOUR STRIPES) on RoundModeBase over Core <see cref="MowRules"/>: RED vs BLUE on
    /// ride-on mowers (S-VEH "mower"), the lawn grid painted by the decks, rams that stall, gnomes, the sprinkler and the
    /// dog. Cards P4-MOW-04..09: META and the world, the lawn (one vertex-coloured mesh of NX x NZ boxes, client side),
    /// filler bots and team balance, spots and seats (mowers as vehicles with "deco"), setup_round (gnomes, the dog
    /// kinematic, the sprinkler prop), the mower tick (stall timers, locks, steam), the rules' calls, the lawn sync
    /// (MowLawnMsg), the HUD bars, results, unstuck; the bots are <see cref="MowBots"/> (engine side until P4-MOW-01),
    /// the labs ArtilleryMode-style in MowYourStripesMode.Labs.cs.
    /// TODO-L2: fence / shed banners, boards and trees as models, sounds, Fx particles, the toon material, the mow_procgen lab
    /// (P4-MOW-03, dotnet).
    /// </summary>
    public sealed partial class MowYourStripesMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "mow_your_stripes",
            Name = "MOW YOUR STRIPES",
            Type = MatchFormat.Teams,
            Music = "racing",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Mow the lawn in your team's colour (bots fill the teams to at least 2 a side).",
                How = new[]
                {
                    "{drive} your mower: grass you cut turns your colour, even the other team's stripes.",
                    "Ram an enemy mower at speed, or {slap} to lunge into it: it STALLS. {jump} is a quick boost.",
                    "Miss the gnomes and the dog. The sprinkler makes the grass grow back.",
                    "Biggest share of the lawn after 60 s takes the round. Best of 3.",
                },
                Tip = "Their stripes look so much better in your colour.",
                Team = "Teams",
            },
            ShotCam = "0,21,19,0,0,1.5",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level" },
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "mow_paint", "mow_ram", "mow_bots", "mow_rules", "mow_spawn", "mow_procgen", "mow_your_stripes_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        static readonly string[] LabSolo = { "mow_paint", "mow_ram", "mow_rules" };   // scripted labs: no filler bots, no hazards

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        bool Solo => Array.IndexOf(LabSolo, Lab) >= 0;

        public readonly MwState S = new MwState();
        readonly MwRoster _r = new MwRoster();
        public readonly GdDict<int, VehicleBody> Mowers = new GdDict<int, VehicleBody>();
        public readonly List<PropBody> Gnomes = new List<PropBody>();
        public KinematicBody? Dog;
        public readonly List<int> MyBots = new List<int>();
        public readonly List<(double R, double B)> RoundShare = new List<(double, double)>();
        public long LevelSeed;
        double _bt, _syncT, _fullT;
        Vec3 _dogPrev;
        string _sprinkWas = "off";
        readonly MowBots _bots;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        GameSession Gs => (GameSession)Game;

        public MowYourStripesMode() => _bots = new MowBots(this);

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B, c.A);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundT;
            CamDist = 10.5;
            CamPitch = -38.0;
            SpawnCenter = new Vec3(0, 1.0f, 0);
            _r.Teams = Teams;
            _r.TeamPlan = TeamPlan;
            Rounds.BeforeEndRound = BeforeEnd;
            Game.Net.Register<MowLawnMsg>(MessageIds.MowYourStripes);
            _subs.Add(Game.Net.OnClient<MowLawnMsg>(OnLawn));
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }

        // ------------------------------------------------------------------ the world (every peer, game.gd:181-265)

        public override void BuildStatic()
        {
            WallIn(new Vec3(-45, -3, -45), new Vec3(45, 0, 45));   // hard walls: nobody leaves the map
            Build.Box(transform, new Vec3(90, 1, 90), new Vec3(0, -0.5f, 0), new Rgba(0.36f, 0.62f, 0.28f));
            float hx = (float)R.HX, hz = (float)R.HZ;
            var bc = new Rgba(0.45f, 0.3f, 0.2f);   // the mulch border
            Build.Box(transform, new Vec3(hx * 2f + 3f, 0.04f, 1.5f), new Vec3(0, 0.02f, -hz - 0.75f), bc, default, false);
            Build.Box(transform, new Vec3(hx * 2f + 3f, 0.04f, 1.5f), new Vec3(0, 0.02f, hz + 0.75f), bc, default, false);
            Build.Box(transform, new Vec3(1.5f, 0.04f, hz * 2f), new Vec3(-hx - 0.75f, 0.02f, 0), bc, default, false);
            Build.Box(transform, new Vec3(1.5f, 0.04f, hz * 2f), new Vec3(hx + 0.75f, 0.02f, 0), bc, default, false);
            float fx = hx + 1.5f, fz = hz + 1.5f;
            var fence = new Rgba(0.92f, 0.9f, 0.84f);
            Build.Box(transform, new Vec3(fx * 2f, 1.2f, 0.2f), new Vec3(0, 0.6f, -fz), fence);
            Build.Box(transform, new Vec3(fx * 2f, 1.2f, 0.2f), new Vec3(0, 0.6f, fz), fence);
            Build.Box(transform, new Vec3(0.2f, 1.2f, fz * 2f), new Vec3(-fx, 0.6f, 0), fence);
            Build.Box(transform, new Vec3(0.2f, 1.2f, fz * 2f), new Vec3(fx, 0.6f, 0), fence);
            for (int t = 0; t < 2; t++)   // team sheds at each end: where your mowers start
            {
                float s = (float)R.Side(t);
                var tc = TeamCol[t];
                Build.Box(transform, new Vec3(2.6f, 2.4f, 3.2f), new Vec3(s * (fx + 2.0f), 1.2f, 0), Lerp(tc, new Rgba(0.95f, 0.92f, 0.85f), 0.45f));
                Build.Box(transform, new Vec3(3.0f, 0.25f, 3.6f), new Vec3(s * (fx + 2.0f), 2.5f, 0), Lerp(tc, new Rgba(0, 0, 0), 0.35f));
            }
            // the two trees (suburban/tree-large, tree-small as primitives)
            foreach (var (x, z, h) in new[] { (-hx - 5.0f, hz + 4.5f, 6.5f), (hx + 5.5f, -hz - 4.0f, 4.0f) })
            {
                Build.Cyl(transform, 0.3, h * 0.45, new Vec3(x, h * 0.225f, z), new Rgba(0.4f, 0.28f, 0.16f));
                Build.Cyl(transform, h * 0.32, h * 0.6, new Vec3(x, h * 0.7f, z), new Rgba(0.22f, 0.45f, 0.2f), default, false);
            }
            if (!Game.Roster.Dedicated)
                BuildLawn();
        }

        static Rgba Lerp(Rgba a, Rgba b, float k) => new Rgba(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k);

        // ------------------------------------------------------------------ the lawn (client, game.gd:216-264, 992-1013)

        Mesh? _lawn;
        Vector3[] _lv = Array.Empty<Vector3>();
        Color[] _lc = Array.Empty<Color>();
        readonly byte[] _vis = new byte[R.N];
        public List<int> ClStalled = new List<int>();
        public int LawnApplied;
        static readonly Vector3[] Cube =
        {
            // 6 faces x 4 corners of a unit box (centred on x / z, y from 0 to 1)
            new Vector3(-.5f,0,-.5f), new Vector3(.5f,0,-.5f), new Vector3(.5f,1,-.5f), new Vector3(-.5f,1,-.5f),
            new Vector3(.5f,0,.5f), new Vector3(-.5f,0,.5f), new Vector3(-.5f,1,.5f), new Vector3(.5f,1,.5f),
            new Vector3(-.5f,0,.5f), new Vector3(-.5f,0,-.5f), new Vector3(-.5f,1,-.5f), new Vector3(-.5f,1,.5f),
            new Vector3(.5f,0,-.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,1,.5f), new Vector3(.5f,1,-.5f),
            new Vector3(-.5f,1,-.5f), new Vector3(.5f,1,-.5f), new Vector3(.5f,1,.5f), new Vector3(-.5f,1,.5f),
            new Vector3(-.5f,0,.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f), new Vector3(-.5f,0,-.5f),
        };

        /// <summary>game.gd:217-240 _build_lawn: one box per cell (Godot: a MultiMesh; here one vertex-coloured mesh).</summary>
        void BuildLawn()
        {
            _lv = new Vector3[R.N * 24];
            _lc = new Color[R.N * 24];
            var tri = new int[R.N * 36];
            for (int i = 0; i < R.N; i++)
                for (int f = 0; f < 6; f++)
                {
                    int b = i * 24 + f * 4, o = i * 36 + f * 6;
                    tri[o] = b; tri[o + 1] = b + 2; tri[o + 2] = b + 1;
                    tri[o + 3] = b; tri[o + 4] = b + 3; tri[o + 5] = b + 2;
                }
            for (int i = 0; i < R.N; i++)
                SetCell(i, 0);
            _lawn = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _lawn.vertices = _lv;
            _lawn.colors = _lc;
            _lawn.triangles = tri;
            _lawn.RecalculateNormals();
            _lawn.RecalculateBounds();
            var go = new GameObject("lawn");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _lawn;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
                go.AddComponent<MeshRenderer>().sharedMaterial = new Material(sh);
        }

        /// <summary>game.gd:245-264 _set_cell: a tall shaggy tuft for grass, a flat stripe in the team colour (darker for the
        /// cross shade) once mown.</summary>
        void SetCell(int i, int v)
        {
            var c = R.CellCenter(i);
            int own = v & 3;
            double h = 0.03;
            Color col;
            if (own == 0)
            {
                double r = R.Hash(i);
                h = 0.16 + r * 0.1;
                col = new Color((float)(0.2 + r * 0.06), (float)(0.42 + r * 0.1), (float)(0.13 + r * 0.04));
            }
            else
            {
                var tc = TeamCol[own - 1];
                col = Color.Lerp(new Color(0.45f, 0.7f, 0.3f), new Color(tc.R, tc.G, tc.B), 0.8f);
                if ((v & 4) != 0)
                    col = Color.Lerp(col, Color.black, 0.22f);
            }
            var basePos = new Vector3(c.X, 0.002f, -c.Z);   // (Godot z -> Unity -z)
            for (int k = 0; k < 24; k++)
            {
                var q = Cube[k];
                _lv[i * 24 + k] = basePos + new Vector3(q.x * (float)R.Cell, q.y * (float)h, q.z * (float)R.Cell);
                _lc[i * 24 + k] = col;
            }
        }

        void OnLawn(MowLawnMsg m)
        {
            var g = MowLawnMsg.Inflate(m.Data, R.N);
            if (g.Length == R.N)
                ApplyLawn(g, m.Stalled);
        }

        /// <summary>game.gd:999-1013 _apply_lawn: only the cells that changed (the poofs are TODO-L2).</summary>
        void ApplyLawn(byte[] g, List<int> st)
        {
            ClStalled = st;
            LawnApplied += 1;
            if (_lawn == null)
                return;
            bool any = false;
            for (int i = 0; i < R.N; i++)
                if (g[i] != _vis[i])
                {
                    _vis[i] = g[i];
                    SetCell(i, g[i]);
                    any = true;
                }
            if (any)
            {
                _lawn.vertices = _lv;
                _lawn.colors = _lc;
                _lawn.RecalculateBounds();
            }
        }

        /// <summary>game.gd:981-990 _send_lawn</summary>
        void SendLawn()
        {
            var st = S.Stall.Keys();
            var msg = new MowLawnMsg { Data = MowLawnMsg.Deflate(S.Grid), Stalled = st };
            Game.Net.ToSome(pid => pid != 1, msg, Delivery.UnreliableOrdered, 1);
            if (!Game.Roster.Dedicated)
                ApplyLawn((byte[])S.Grid.Clone(), st);
        }

        // ------------------------------------------------------------------ the rules' view (server)

        public MwRoster Sync()
        {
            _r.Teams = Teams;
            _r.TeamPlan = TeamPlan;
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            _r.Bodies.Clear();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid)
                    _r.Bodies[kv.Key] = new MwBody { Pid = kv.Key, PName = pb.PName, Pos = pb.Position, InVehicle = pb.Vehicle != null, Benched = pb.Benched };
            foreach (var k in S.Mowers.Keys())
                if (!Mowers.TryGetValue(k, out var v0) || !v0.Valid)
                    S.Mowers.Remove(k);
            foreach (var kv in Mowers)
            {
                var v = kv.Value;
                if (!v.Valid)
                    continue;
                if (!S.Mowers.TryGetValue(kv.Key, out var mw))
                    S.Mowers[kv.Key] = mw = new MwMower { Pid = kv.Key };
                mw.Pos = v.Position;
                mw.Vel = v.Velocity;
                mw.AngVel = v.AngularVelocity;
                mw.BZ = Vec3.Transform(Vec3.UnitZ, v.Rotation);
                mw.Driver = v.Driver != null && !_park.Contains(kv.Key);
                mw.Locked = v.Locked;
                mw.ActionCd = v.ActionCd;
            }
            S.Gnomes.Clear();
            foreach (var g in Gnomes)
                if (g.Valid)
                    S.Gnomes.Add(g.Position);
            S.HasDog = Dog != null && Dog.Valid;
            return _r;
        }

        /// <summary>What the rules changed back on the mowers, then the call log.</summary>
        void Apply(GdDict<int, (Vec3 V, Vec3 A)>? before = null)
        {
            foreach (var kv in S.Mowers)
            {
                if (!Mowers.TryGetValue(kv.Key, out var v) || !v.Valid)
                    continue;
                var mw = kv.Value;
                v.Locked = mw.Locked;
                v.ActionCd = mw.ActionCd;
                if (before != null && before.TryGetValue(kv.Key, out var b))
                {
                    if (mw.Vel != b.V) v.Velocity = mw.Vel;
                    if (mw.AngVel != b.A) v.AngularVelocity = mw.AngVel;
                }
            }
            var log = new List<MwCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                switch (c.Kind)
                {
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "spawn":   // the sprinkler (game.gd:899-913)
                    {
                        var sp = (PropBody)Gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, P(("name", ""), ("parts", new List<object?>
                        {
                            P(("shape", "cyl"), ("radius", 0.14), ("height", 0.3), ("color", L(0.25, 0.6, 0.3))),
                            P(("shape", "cyl"), ("radius", 0.06), ("height", 0.2), ("offset", L(0, 0.22, 0)), ("color", L(0.75, 0.75, 0.78)), ("nocol", true)),
                            P(("size", L(0.5, 0.05, 0.06)), ("offset", L(0, 0.33, 0)), ("color", L(0.75, 0.75, 0.78)), ("nocol", true)),
                            P(("shape", "cyl"), ("radius", R.SprinkR), ("height", 0.02), ("offset", L(0, 0.08, 0)), ("color", L(0.35, 0.65, 1.0, 0.35)), ("nocol", true)),
                        }), ("frozen", true), ("nograb", true), ("fragility", 0.0)));
                        if (S.SprinkState == "on")
                            sp.State = 1;
                        break;
                    }
                    case "despawn":
                        if (Game.Entities.ContainsKey(c.A))
                            Gs.Despawn(c.A);
                        break;
                }
            }
        }

        GdDict<int, (Vec3 V, Vec3 A)> Before()
        {
            var o = new GdDict<int, (Vec3, Vec3)>();
            foreach (var kv in S.Mowers)
                o[kv.Key] = (kv.Value.Vel, kv.Value.AngVel);
            return o;
        }

        // ------------------------------------------------------------------ the match (server, game.gd:269-464)

        public override string LevelKey() => GdFormat.F("mow:%d", LevelSeed);

        public override void ServerStart()
        {
            // round_mode.gd level_seed_for("mow"): the LEVEL row (a typed seed), else a lab's classic 0, else a random one
            var lv = Setting("level");
            LevelSeed = lv != null && GdVar.Int(lv) >= 0 ? GdVar.Int(lv) : (Lab != "" ? 0 : 1 + (long)(Game.Rng.Randi() % 999999));
            if (Game.Roster.ShortRounds)
                RoundTime = Math.Min(RoundTime, 12.0);
            if (Solo)
                RoundTime = 999.0;
            Balance();
            base.ServerStart();
        }

        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box.</summary>
        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>game.gd:284-301 _balance: filler bots to at least 2 v 2 (4 v 4 in mow_bots), even teams.</summary>
        void Balance()
        {
            if (!BotsOn() || Solo)
                return;
            int perTeam = Lab == "mow_bots" ? 4 : 2;
            if (Lab == "mow_spawn" && _lab.Has("per_team"))
                perTeam = (int)GdVar.Int(_lab["per_team"]);
            for (int k = 0; k < 12; k++)
            {
                int a0 = TeamIds(0).Count, a1 = TeamIds(1).Count;
                int big = a0 > a1 ? 0 : 1, small = 1 - big;
                int ab = big == 0 ? a0 : a1, asm = small == 0 ? a0 : a1;
                if (a0 == a1 && a0 >= perTeam)
                    return;
                if (ab > asm && ab > perTeam)
                {
                    int bot = FillerOn(big);
                    if (bot != 0)
                    {
                        RemoveBot(bot);
                        continue;
                    }
                }
                if (a0 + a1 >= R.MaxPlayers)
                    return;
                AddBot(asm < ab ? small : 0);
            }
        }

        int FillerOn(int t)
        {
            foreach (int pid in MyBots)
                if (Teams.Get(pid, -1) == t && Game.PlayersByPeer.ContainsKey(pid))
                    return pid;
            return 0;
        }

        /// <summary>game.gd:312-326 _add_bot</summary>
        public int AddBot(int t)
        {
            int pid = 940;
            while (Game.PlayersByPeer.ContainsKey(pid) || MyBots.Contains(pid))
                pid += 1;
            int k = pid - 940;
            Teams[pid] = t;
            var col = Rgba.FromHsv(GdMath.FMod(k * 0.17 + 0.1, 1.0), 0.55, 0.9);
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot " + R.BotNames[k % R.BotNames.Length], ["color"] = L(col.R, col.G, col.B) };
            foreach (var kv in SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            MyBots.Add(pid);
            var p = Gs.SpawnAt("player", SpawnPoint(pid, 0) + Vec3.UnitY, Quat.Identity, d);
            Game.Inputs[pid] = new InputFrame { Held = Buttons.Jump, CamOrigin = GdVec.Inf };   // bots are "ready" on the card
            if (RoundN > 0 && p is PlayerBody pb)
                Seat(pb);
            return pid;
        }

        void RemoveBot(int pid)
        {
            Game.PlayersByPeer.TryGetValue(pid, out var b);
            MyBots.Remove(pid);
            Teams.Remove(pid);
            Game.Inputs.Remove(pid);
            DropMower(pid);
            if (b != null && b.Valid)
                Gs.Despawn(b.Eid);
        }

        /// <summary>game.gd:338-345 spawn_data: a human who joins while filler bots play takes a bot's team.</summary>
        public override SpawnData SpawnData(int pid)
        {
            if (!Teams.Has(pid) && !MyBots.Contains(pid) && Game.Roster.Players.Has(pid))
                foreach (int b in MyBots)
                    if (Game.PlayersByPeer.ContainsKey(b))
                    {
                        Teams[pid] = Teams[b];
                        break;
                    }
            return TeamSpawnData(pid);
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (MyBots.Contains(p.PeerId) || RoundN == 0)
                return;
            Balance();
            if (InRound(p.PeerId) && p is PlayerBody pb)
                Seat(pb);   // (a mid-round joiner gets no mower: benched until the next round)
        }

        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot();
        public override Vec3 HomeDir(int team, Vec3 from) => R.HomeDir(from);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundN > 0 ? R.FreeSpot(S, Sync(), pid) : R.RoundSpawn(Sync(), pid);
        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Sync(), pid);

        static GdDict<string, object?>[] MowerDeco(int t)
        {
            var c = C(TeamCol[t]);
            return new[]
            {
                P(("shape", "cyl"), ("radius", 0.035), ("height", 1.7), ("offset", L(0.42, 1.1, 0.7)), ("color", L(1, 1, 1)), ("nocol", true)),
                P(("size", L(0.05, 0.5, 0.75)), ("offset", L(0.42, 1.75, 1.08)), ("color", c), ("nocol", true)),
                P(("size", L(1.18, 0.12, 0.5)), ("offset", L(0, 0.42, -0.62)), ("color", c), ("nocol", true)),
                P(("size", L(1.18, 0.12, 0.3)), ("offset", L(0, 0.42, 0.75)), ("color", c), ("nocol", true)),
            };
        }

        /// <summary>game.gd:439-455 _seat: put a player on their mower (a fresh one at a free spot if theirs is gone).</summary>
        public void Seat(PlayerBody p)
        {
            int pid = p.PeerId;
            Mowers.TryGetValue(pid, out var v);
            if (p.Vehicle is VehicleBody cur && cur.Valid)
            {
                if (cur == v)
                    return;
                cur.Remove(p, false);
            }
            if (v == null || !v.Valid || (v.Driver != null && v.Driver != p))
            {
                DropMower(pid);
                int t = TeamOf(pid);
                var pos = R.FreeSpot(S, Sync(), pid);
                if (Lab == "mow_spawn")
                    LabGap(pid, pos);
                var deco = new List<object?>();
                foreach (var dpart in MowerDeco(t)) deco.Add(dpart);
                v = (VehicleBody)Gs.SpawnAt("vehicle", pos, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)R.SpawnYaw(t)),
                    P(("kind", "mower"), ("color", C(TeamCol[t])), ("no_exit", true), ("deco", deco)));
                v.TopSpeed = R.MowerSpeed;
                Mowers[pid] = v;
            }
            p.Position = v.Position + Vec3.UnitY;
            v.Enter(p);
        }

        /// <summary>mode.gd:276-280 reset_prop for a vehicle: teleport upright, zero velocities.</summary>
        static void ResetBody(EntityBase e, Vec3 pos)
        {
            e.Position = pos;
            e.Rotation = Quat.Identity;
            e.Velocity = Vec3.Zero;
            e.AngularVelocity = Vec3.Zero;
        }

        public void DropMower(int pid)
        {
            Mowers.TryGetValue(pid, out var v);
            Mowers.Remove(pid);
            S.Mowers.Remove(pid);
            if (v != null && v.Valid)
            {
                v.EjectAll(false);
                Gs.Despawn(v.Eid);
            }
        }

        /// <summary>game.gd:465-493 setup_round</summary>
        public override void SetupRound(int n)
        {
            S.Clock = 0.0;
            Array.Clear(S.Grid, 0, S.Grid.Length);
            S.Counts = new[] { 0, 0 };
            S.Dirty = true;
            S.Stall.Clear();
            S.Immune.Clear();
            S.GnomeCd.Clear();
            _bots.Clear();
            foreach (int pid in Mowers.Keys())
                DropMower(pid);
            foreach (var p in Players())
                if (p is PlayerBody pb)
                    Seat(pb);
            SetupGnomes();
            R.SprinkStop(S);
            Apply();
            S.SprinkT = R.SprinkFirst;
            S.DogState = "off";
            S.DogT = R.DogFirst;
            if (Dog == null || !Dog.Valid)
                Dog = (KinematicBody)Gs.SpawnAt("kinematic", R.DogPark(), Quat.Identity, P(("parts", DogParts())));
            Dog.Position = R.DogPark();
            S.DogPos = R.DogPark();
            _dogPrev = S.DogPos;
            if (Solo)
            {
                S.SprinkT = 1e9;
                S.DogT = 1e9;
            }
            if (n == 1)
                Game.Announce("RED vs BLUE: mow the lawn in your colour!", true);
        }

        void SetupGnomes()
        {
            foreach (var g in Gnomes)
                if (g.Valid) Gs.Despawn(g.Eid);
            Gnomes.Clear();
            if (Solo)
                return;
            int want = (int)GdMath.ClampI(3 + Players().Count / 4, 3, 6);
            foreach (var (pos, yaw) in R.GnomeSpots(LevelSeed, RoundN, want))
                Gnomes.Add(SpawnGnome(pos, yaw));
        }

        /// <summary>game.gd:542-555 _spawn_gnome</summary>
        public PropBody SpawnGnome(Vec3 at, double yaw = 0.0)
        {
            var red = L(0.88, 0.12, 0.1);
            return (PropBody)Gs.SpawnAt("prop", at + new Vec3(0, 0.35f, 0), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw), P(("name", ""), ("parts", new List<object?>
            {
                P(("shape", "cyl"), ("radius", 0.3), ("height", 0.7), ("color", L(0.2, 0.35, 0.75))),
                P(("size", L(0.62, 0.1, 0.62)), ("offset", L(0, -0.05, 0)), ("color", L(0.35, 0.22, 0.12)), ("nocol", true)),
                P(("shape", "sphere"), ("radius", 0.2), ("offset", L(0, 0.5, 0)), ("color", L(0.96, 0.78, 0.65)), ("nocol", true)),
                P(("size", L(0.32, 0.3, 0.12)), ("offset", L(0, 0.38, 0.2)), ("color", L(1, 1, 1)), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.22), ("height", 0.14), ("offset", L(0, 0.66, 0)), ("color", red), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.15), ("height", 0.14), ("offset", L(0, 0.79, 0)), ("color", red), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.08), ("height", 0.14), ("offset", L(0, 0.92, 0)), ("color", red), ("nocol", true)),
                P(("shape", "sphere"), ("radius", 0.04), ("offset", L(0, 0.5, 0.2)), ("color", L(0.95, 0.5, 0.5)), ("nocol", true)),
            }), ("frozen", true), ("nograb", true), ("fragility", 0.0)));
        }

        static List<object?> DogParts()
        {
            var fur = L(0.78, 0.52, 0.26);
            var dark = L(0.45, 0.28, 0.15);
            var o = new List<object?>
            {
                P(("size", L(0.4, 0.38, 0.9)), ("color", fur), ("nocol", true)),
                P(("shape", "sphere"), ("radius", 0.24), ("offset", L(0, 0.26, -0.55)), ("color", L(0.82, 0.6, 0.38)), ("nocol", true)),
                P(("size", L(0.14, 0.24, 0.07)), ("offset", L(-0.15, 0.45, -0.5)), ("color", dark), ("nocol", true)),
                P(("size", L(0.14, 0.24, 0.07)), ("offset", L(0.15, 0.45, -0.5)), ("color", dark), ("nocol", true)),
                P(("shape", "sphere"), ("radius", 0.07), ("offset", L(0, 0.25, -0.8)), ("color", L(0, 0, 0)), ("nocol", true)),
                P(("size", L(0.07, 0.07, 0.42)), ("offset", L(0, 0.26, 0.58)), ("rot", L(-35, 0, 0)), ("color", fur), ("nocol", true)),
                P(("size", L(0.42, 0.08, 0.1)), ("offset", L(0, 0.08, -0.36)), ("color", L(0.85, 0.15, 0.15)), ("nocol", true)),
            };
            foreach (var (x, z) in new[] { (-0.12, -0.33), (0.12, -0.33), (-0.12, 0.33), (0.12, 0.33) })
                o.Add(P(("size", L(0.1, 0.3, 0.1)), ("offset", L(x, -0.3, z)), ("color", dark), ("nocol", true)));
            return o;
        }

        // ------------------------------------------------------------------ ticks (game.gd:574-680)

        public override void ServerTick(double dt)
        {
            _bt += dt;
            if (GdMath.FMod(_bt, 0.5) < dt)
            {
                Balance();
                Cleanup();
            }
            foreach (int pid in MyBots)
                Game.Inputs[pid] = _bots.Input(pid, _bt);
            if (Lab == "mow_bots")
                Game.Inputs[1] = _bots.Input(1, _bt);
            if (Solo && (Phase == RoundPhase.Play || Phase == RoundPhase.Post))
                LabTick(dt);   // before the round tick: it sets inputs for this tick
            if (Lab == "mow_spawn")
                LabSpawn(dt);
            base.ServerTick(dt);
            Sync();
            R.MowersTick(S, Phase == RoundPhase.Play ? "play" : "x", dt);
            Apply();
            foreach (var kv in S.Stall)   // game.gd:654-655 the steam puffs
                if (GdMath.FMod(kv.Value, 0.45) < dt && Mowers.TryGetValue(kv.Key, out var sv) && sv.Valid)
                    Game.Fx("steam", sv.Position + Vec3.UnitY * 0.8f, 0.5);
            _syncT += dt;
            _fullT += dt;
            if ((S.Dirty && _syncT >= R.SyncDt) || _fullT >= 1.0)
            {
                _syncT = 0.0;
                _fullT = 0.0;
                S.Dirty = false;
                SendLawn();
            }
            LabBotsReport();
        }

        /// <summary>game.gd:622-641 _cleanup: mowers of players who left, players who lost their mower, mowers off the lawn.</summary>
        void Cleanup()
        {
            foreach (int pid in Mowers.Keys())
                if (!Game.PlayersByPeer.ContainsKey(pid))
                    DropMower(pid);
            if (RoundN == 0)
                return;
            foreach (var ip in Players())
            {
                if (!(ip is PlayerBody p) || p.Benched)
                    continue;
                Mowers.TryGetValue(p.PeerId, out var v);
                if (p.Vehicle == null || v == null || !v.Valid || p.Vehicle != v)
                {
                    Seat(p);
                    continue;
                }
                var pos = v.Position;
                var up = Vec3.Transform(Vec3.UnitY, v.Rotation);
                if (Math.Abs(pos.X) > R.HX + 3.0 || Math.Abs(pos.Z) > R.HZ + 3.0 || pos.Y < -2.0 || up.Y < 0.3)
                {
                    ResetBody(v, R.FreeSpot(S, Sync(), p.PeerId));
                    v.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)R.SpawnYaw(TeamOf(p.PeerId)));
                }
            }
        }

        public override void RoundTick(double dt)
        {
            Sync();
            var before = Before();
            R.RoundTick(S, _r, dt, Game.Rng, Gs.ReserveEid);
            Apply(before);
            if (S.SprinkState == "on" && _sprinkWas != "on" && Game.Entities.TryGetValue(S.Sprinkler, out var se) && se is PropBody sp)
            {
                sp.State = 1;
                Game.Fx("splash", S.SprinkPos + Vec3.UnitY * 0.5f, 1.5);
            }
            _sprinkWas = S.SprinkState;
            PoseDog();
        }

        /// <summary>game.gd:929-980 the dog's pose (Core DogTick moves S.DogPos; it looks where it runs).</summary>
        void PoseDog()
        {
            if (Dog == null || !Dog.Valid)
                return;
            var p = S.DogState == "off" ? R.DogPark() : S.DogPos;
            if (S.DogState == "warn")
                p = S.DogFrom;
            var d = p - _dogPrev;
            d.Y = 0;
            var look = S.DogState == "warn" ? S.DogTo - S.DogFrom : d;
            look.Y = 0;
            var rot = Dog.Rotation;
            if (look.LengthSquared() > 1e-6f)
                rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-look.X, -look.Z));   // (Basis.looking_at: -z forward)
            Dog.MoveTo(p, rot);
            _dogPrev = p;
        }

        void BeforeEnd(List<int> winners)
        {
            if (Phase != RoundPhase.Play)
                return;
            var rc = R.Recount(S);
            if (rc[0] != S.Counts[0] || rc[1] != S.Counts[1])
                _lab["bad_count"] = GdFormat.F("round %d counts %d/%d but a recount says %d/%d", (long)RoundN, (long)S.Counts[0], (long)S.Counts[1], (long)rc[0], (long)rc[1]);
            RoundShare.Add((GdMath.Snapped(R.Share(S, 0), 0.01), GdMath.Snapped(R.Share(S, 1), 0.01)));
        }

        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());
        public override List<string> RoundLines() => new List<string>();   // the two lawn bars say it

        public override HudData Hud()
        {
            var h = base.Hud();
            var bars = new List<object?>();
            for (int t = 0; t < 2; t++)
            {
                double sh = R.Share(S, t);
                bars.Add(new GdDict<string, object?> { ["text"] = GdFormat.F("%s %d%%", TeamRules.TeamNames[t], (long)Math.Round(sh * 100.0)), ["v"] = sh, ["c"] = C(TeamCol[t]) });
            }
            h.Extra["bars"] = bars;
            return h;
        }

        static GdDict<int, double> D(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            for (int k = 0; k < RoundShare.Count; k++)
                lines.Add(GdFormat.F("Round %d lawn: RED %d%%, BLUE %d%%", (long)(k + 1), (long)Math.Round(RoundShare[k].R * 100.0), (long)Math.Round(RoundShare[k].B * 100.0)));
            Award(lines, D(S.CellsBy), "Lawn Pro: %s (%d cells mowed)");
            Award(lines, D(S.Rams), "Road Rage: %s (%d rams)");
            Award(lines, D(S.GnomeHits), "Gnome Crusher: %s (hit %d gnomes)", AwardKind.Shame);
            Award(lines, D(S.StalledN), "Speed Bump: %s (stalled %d times)", AwardKind.Shame);
            return lines;
        }

        public override InputFrame? BotInput(int pid, double t) => _bots.Input(pid, t);

        /// <summary>game.gd:1442-1453 unstuck: you and your mower, back at your team's edge.</summary>
        public override Vec3 UnstuckPoint(IPlayer p) => R.RoundSpawn(Sync(), p.PeerId);

        public override void Unstuck(IPlayer p, Vec3 at)
        {
            if (Mowers.TryGetValue(p.PeerId, out var v) && v.Valid)
            {
                ResetBody(v, R.RoundSpawn(Sync(), p.PeerId));
                v.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)R.SpawnYaw(TeamOf(p.PeerId)));
                if (p is PlayerBody pb && pb.Vehicle != v)
                {
                    Respawn(p, at);
                    Seat(pb);
                }
                return;
            }
            Respawn(p, at);
        }

        /// <summary>player.gd's drive line (game.gd:1050-1056 drive_prompt_for).</summary>
        public override string PromptFor(IPlayer p)
        {
            int t = TeamOf(p.PeerId);
            if (t < 0 || t > 1)
                return "";
            return ClStalled.Contains(p.PeerId) ? "STALLED!" : "{drive}    {jump} boost    {slap} ram";
        }
    }
}
