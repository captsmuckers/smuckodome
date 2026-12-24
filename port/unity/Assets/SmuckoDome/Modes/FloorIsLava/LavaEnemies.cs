using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>enemies.gd _c_en's packet (message 704, unreliable ordered): 1 byte count, then 11 bytes a critter (id,
    /// kind, state, x / y+5 / z in cm, yaw, floor).</summary>
    public sealed class LavaCritterMsg : INetMessage
    {
        public byte[] Buf = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(Buf.Length); foreach (byte b in Buf) w.Byte(b); }
        public void Read(NetReader r) { int n = (int)r.VarInt(); Buf = new byte[n]; for (int i = 0; i < n; i++) Buf[i] = r.Byte(); }
    }

    /// <summary>
    /// Card P4-FIL-19b: games/floor_is_lava/enemies.gd 165-558 + 653-1086, the critters. SERVER: one dictionary-like
    /// record per critter (spawn when floor k-1's hatches open, wander the open floor, notice someone dry in sight,
    /// chase, wind up, lunge, knock you away (off a ladder / out of a mantle), back off; caught by the lava: sink or
    /// flee), on Core <see cref="LavaCritters"/> (plan, sizes, floor cells, near-route) and the session's rays; one 10 Hz
    /// packet to the audience. EVERY PEER: the packet decoded into <see cref="Seen"/> (the labs' table) and, where it
    /// draws, a placeholder body (a coloured capsule / sphere at its size: the models are art, tabled) lerped between
    /// packets. Sounds go through the mode's tally (no audio yet). No collider anywhere (a critter never blocks a way up).
    /// </summary>
    public sealed class LavaEnemies : ILavaCritterWorld
    {
        public sealed class KindRow
        {
            public bool Fly;
            public double Walk, Chase, Hop;
            public double PushAway, PushUp, PushKnock;
            public string Voice = "";
            public double Pitch = 1.0;
            public Rgba Col;
        }

        /// <summary>enemies.gd:52-77 KINDS (the parts the rules use; models / clips are art).</summary>
        public static readonly Dictionary<string, KindRow> Kinds = new Dictionary<string, KindRow>
        {
            ["rat"] = new KindRow { Fly = false, Walk = 1.5, Chase = 3.8, Hop = 1.6, PushAway = 5.0, PushUp = 2.8, PushKnock = 0.35, Voice = "fil_en_squeak", Col = new Rgba(0.45f, 0.4f, 0.38f) },
            ["wasp"] = new KindRow { Fly = true, Walk = 1.8, Chase = 3.4, PushAway = 4.5, PushUp = 2.6, PushKnock = 0.55, Voice = "fil_en_buzz", Col = new Rgba(0.95f, 0.8f, 0.1f) },
            ["robot"] = new KindRow { Fly = false, Walk = 1.0, Chase = 2.5, Hop = 1.0, PushAway = 6.5, PushUp = 3.0, PushKnock = 0.4, Voice = "fil_en_whir", Col = new Rgba(0.7f, 0.72f, 0.78f) },
            ["ghost"] = new KindRow { Fly = true, Walk = 1.0, Chase = 2.7, PushAway = 5.0, PushUp = 4.0, PushKnock = 0.6, Voice = "fil_en_boo", Col = new Rgba(0.9f, 0.92f, 0.97f) },
            ["cat"] = new KindRow { Fly = false, Walk = 1.4, Chase = 4.0, Hop = 2.4, PushAway = 5.5, PushUp = 3.0, PushKnock = 0.4, Voice = "fil_en_hiss", Pitch = 1.35, Col = new Rgba(0.85f, 0.55f, 0.25f) },
            ["dog"] = new KindRow { Fly = false, Walk = 1.6, Chase = 3.8, Hop = 1.6, PushAway = 7.0, PushUp = 3.0, PushKnock = 0.45, Voice = "fil_en_bark", Col = new Rgba(0.85f, 0.6f, 0.35f) },
            ["bat"] = new KindRow { Fly = true, Walk = 2.2, Chase = 3.6, PushAway = 4.5, PushUp = 2.5, PushKnock = 0.4, Voice = "fil_en_screech", Col = new Rgba(0.2f, 0.18f, 0.22f) },
            ["spider"] = new KindRow { Fly = false, Walk = 1.2, Chase = 3.3, Hop = 2.2, PushAway = 5.5, PushUp = 3.0, PushKnock = 0.6, Voice = "fil_en_skitter", Col = new Rgba(0.15f, 0.15f, 0.15f) },
        };

        public const int SWander = 0, SNotice = 1, SChase = 2, STell = 3, SStrike = 4, SBack = 5, SHop = 6, SDie = 7, SSpawn = 8;
        const double SendHz = 10.0, NoticeR = 7.0, LoseR = 11.0, NoticeT = 0.6, ChaseMax = 9.0, TellR = 1.35, TellT = 0.55, StrikeT = 0.35;
        const double Lunge = 5.5, HitR = 1.15, Cooldown = 4.5, Immune = 7.0, Step = 0.45, HopT = 0.5, Linger = 2.5, RoofGap = 0.7, ChaseCap = 5.0;
        public const double R = LavaCritters.R, WallIn = LavaCritters.WallIn;

        public sealed class En
        {
            public int Id, K, St, Tgt;
            public string Kind = "";
            public Vec3 Pos, Goal, StuckP, Detour, Lunge;
            public double Yaw, StT, G, Sg, R, Vy, TChase, Linger, StuckT, DetourT, Bob;
            public Vec3 Box;
            public double? Rest;
            public bool Fly, Dead;
            public readonly Dictionary<int, double> Imm = new Dictionary<int, double>();
            public (Vec3 From, Vec3 To, int Back)? Hop;
        }

        readonly FloorIsLavaMode _m;
        LavaCritters? _core;
        public string Level = "some";
        public List<string> PlanKinds = new List<string>();
        public readonly SortedDictionary<int, En> EnMap = new SortedDictionary<int, En>();
        int _next = 1;
        double _sendT, _tail;
        readonly List<int> _ex = new List<int>();
        // (labs)
        public int Hits;
        public readonly List<(int Pid, string Kind, int K, double Clock)> HitLog = new List<(int, string, int, double)>();
        public readonly List<(int K, string Kind)> Spawned = new List<(int, string)>();
        public readonly List<(int K, string Kind, string How)> Gone = new List<(int, string, string)>();
        public bool Hold;
        public Action<double>? LabPost;
        public int Sent;

        public LavaEnemies(FloorIsLavaMode m) => _m = m;

        IGame Game => _m.Game;
        SmuckoDome.Core.Rng.GodotGlobalRandom Rng => Game.Rng;
        static double B(int k) => k * LB.FH;

        public LavaCritters Core => _core ??= new LavaCritters(_m.Tower, this);

        // ------------------------------------------------------------------ ILavaCritterWorld (the physics floor_cells asks)

        public double GroundAt(double x, double z, double fromY, double toY)
        {
            if (!(Game.Physics.Ray(new Vec3((float)x, (float)fromY, (float)z), new Vec3((float)x, (float)toY, (float)z), 1u, _ex) is RayHit h) || h.Normal.Y < 0.6f)
                return double.NegativeInfinity;
            return h.Position.Y;
        }

        public bool BoxHits(Vec3 c, Vec3 size) => Game.Physics is SessionPhysics sp && sp.OverlapBox(c, size * 0.5f, Quat.Identity, 1u, _ex);

        bool PointHits(Vec3 p) => Game.Physics is SessionPhysics sp && sp.OverlapBox(p, new Vec3(0.01f), Quat.Identity, 1u, _ex);

        RayHit? Ray(Vec3 a, Vec3 b) => Game.Physics.Ray(a, b, 1u, _ex);

        // ------------------------------------------------------------------ server

        /// <summary>enemies.gd:165-173 reset.</summary>
        public void Reset(string lvl)
        {
            ClearAll();
            Level = LavaCritters.Chance.Has(lvl) ? lvl : "some";
            PlanKinds = LavaCritters.Plan(_m.TowerSeed, _m.Tower.Order, Level, LB.NF);
            _core = null;
            Hits = 0;
            HitLog.Clear();
            Spawned.Clear();
            Gone.Clear();
        }

        public void ClearAll()
        {
            if (EnMap.Count > 0)
                _tail = 1.0;
            EnMap.Clear();
        }

        public int Alive() => EnMap.Count;

        /// <summary>enemies.gd:187-195: floor f's hatches opened: floor f + 1's critter turns up.</summary>
        public void FloorOpened(int f)
        {
            int k = f + 1;
            if (k < 1 || k >= PlanKinds.Count || PlanKinds[k] == "")
                return;
            foreach (var e in EnMap.Values)
                if (e.K == k)
                    return;
            Spawn(PlanKinds[k], k);
        }

        /// <summary>enemies.gd:198-216 spawn.</summary>
        public int Spawn(string kind, int k, Vec3? at = null)
        {
            if (!Kinds.TryGetValue(kind, out var d))
                return 0;
            Prep();
            var sz = LavaCritters.Sized(kind, LavaCritters.RoomScaleAt(_m.Tower, k));
            double g = sz.G;
            var pos = at ?? SpawnSpot(k, d.Fly, g);
            int id = _next;
            _next = _next % 250 + 1;
            var e = new En
            {
                Id = id, Kind = kind, K = k, Pos = pos, Yaw = Rng.Randf() * GdMath.TAU, St = SSpawn, G = g, Sg = Math.Sqrt(g), R = R * g, Box = sz.Fit,
                Goal = pos, StuckP = pos, Fly = d.Fly, Bob = Rng.Randf() * GdMath.TAU,
            };
            EnMap[id] = e;
            Spawned.Add((k, kind));
            NewGoal(e);
            return id;
        }

        /// <summary>enemies.gd:219-236 tick (every server tick).</summary>
        public void Tick(double dt)
        {
            LabPost?.Invoke(dt);
            if (_m.R.Phase != "play")
            {
                if (EnMap.Count > 0)
                    ClearAll();
            }
            else
            {
                Prep();
                if (!Hold)
                    foreach (int id in new List<int>(EnMap.Keys))
                    {
                        var e = EnMap[id];
                        StepEn(e, dt);
                        if (e.Dead)
                            EnMap.Remove(id);
                    }
            }
            _sendT -= dt;
            _tail -= dt;
            if (_sendT <= 0.0 && (EnMap.Count > 0 || _tail > 0.0))
            {
                _sendT = 1.0 / SendHz;
                Send();
            }
        }

        void Prep()
        {
            _ex.Clear();
            foreach (var p in _m.Players())
                _ex.Add(p.Eid);
        }

        void State(En e, int st)
        {
            e.St = st;
            e.StT = 0.0;
        }

        static Vec3 FlatDir(Vec3 v)
        {
            var f = new Vec3(v.X, 0, v.Z);
            return f.Length() > 0.001f ? Vec3.Normalize(f) : Vec3.Zero;
        }

        static Vec3 Norm(Vec3 v) => v.Length() > 1e-6f ? Vec3.Normalize(v) : Vec3.Zero;

        void Face(En e, Vec3 v, double dt)
        {
            var f = new Vec3(v.X, 0, v.Z);
            if (f.Length() < 0.05f)
                return;
            e.Yaw = GdMath.LerpAngle(e.Yaw, Math.Atan2(f.X, f.Z), Math.Clamp(dt * 8.0, 0.0, 1.0));
        }

        /// <summary>enemies.gd:255-344 _step.</summary>
        void StepEn(En e, double dt)
        {
            e.StT += dt;
            foreach (int pid in new List<int>(e.Imm.Keys))
            {
                e.Imm[pid] -= dt;
                if (e.Imm[pid] <= 0.0)
                    e.Imm.Remove(pid);
            }
            int k = e.K;
            var d = Kinds[e.Kind];
            var pos = e.Pos;
            if (e.St != SDie)
            {
                bool caught = !e.Fly ? _m.R.LavaY > pos.Y - 0.05 : _m.R.LavaY > B(k) + 0.2;
                if (caught)
                {
                    State(e, SDie);
                    e.Tgt = 0;
                    if (!e.Fly)
                    {
                        _m.SfxPublic("fil_sizzle", pos + new Vec3(0, 0.3f, 0), 0.9, 1.0);
                        Game.Fx("steam", pos + new Vec3(0, 0.4f, 0), 0.6);
                    }
                }
            }
            switch (e.St)
            {
                case SSpawn:
                    if (e.StT > 0.8)
                        State(e, SWander);
                    break;
                case SWander:
                    Wander(e, d, dt);
                    break;
                case SNotice:
                {
                    var p = Target(e);
                    if (p == null)
                        State(e, SWander);
                    else
                    {
                        Face(e, p.Position - pos, dt);
                        if (e.StT > NoticeT)
                        {
                            State(e, SChase);
                            e.TChase = 0.0;
                        }
                    }
                    break;
                }
                case SChase:
                    ChaseStep(e, d, dt);
                    break;
                case STell:
                {
                    var p = Target(e);
                    if (p == null)
                    {
                        State(e, SBack);
                        BackGoal(e, null);
                    }
                    else
                    {
                        Face(e, p.Position - pos, dt * 2.0);
                        if (e.Fly)
                        {
                            double want = p.Position.Y + 0.1;
                            e.Pos = FlyMove(e, new Vec3(0, (float)(want - pos.Y), 0) - FlatDir(p.Position - pos) * 0.4f, 1.5, dt);
                        }
                        if (e.StT > TellT)
                        {
                            State(e, SStrike);
                            var to = p.Position - pos;
                            e.Lunge = !e.Fly ? FlatDir(to) : Norm(to + new Vec3(0, -0.2f, 0));
                        }
                    }
                    break;
                }
                case SStrike:
                {
                    var dir = e.Lunge.LengthSquared() > 0 ? e.Lunge : new Vec3(0, 0, -1);
                    e.Pos = e.Fly ? FlyMove(e, dir, Lunge * e.G, dt) : GroundMove(e, d, dir, Lunge * e.G, dt, false);
                    var p = Target(e);
                    if (p != null && Touching(e, p))
                    {
                        Hit(e, p, d);
                        State(e, SBack);
                        BackGoal(e, p);
                    }
                    else if (e.StT > StrikeT)
                    {
                        State(e, SBack);
                        BackGoal(e, p);
                    }
                    break;
                }
                case SBack:
                {
                    var to = e.Goal - pos;
                    if (to.Length() > 0.4f)
                    {
                        double sp = Math.Min(d.Walk * 1.4 * e.Sg, ChaseCap);
                        e.Pos = e.Fly ? FlyMove(e, Norm(to), sp, dt) : GroundMove(e, d, FlatDir(to), sp, dt, true);
                        Face(e, to, dt);
                    }
                    if (e.StT > Cooldown)
                    {
                        e.Tgt = 0;
                        State(e, SWander);
                        NewGoal(e);
                    }
                    break;
                }
                case SHop:
                    HopTick(e);
                    break;
                case SDie:
                    if (e.Fly)
                    {
                        double top = B(k) + LB.Clear - RoofGap * e.G;
                        e.Pos = new Vec3(pos.X, (float)Math.Min(top, pos.Y + 2.5 * dt), pos.Z);
                        if (pos.Y >= top - 0.05 || e.StT > 3.0)
                        {
                            Game.Fx("poof", pos, 0.7);
                            Gone.Add((k, e.Kind, "fled"));
                            e.Dead = true;
                        }
                    }
                    else
                    {
                        e.Pos = pos + new Vec3(0, (float)(-0.35 * dt), 0);
                        if (e.StT > 1.6)
                        {
                            Game.Fx("steam", pos + new Vec3(0, 0.2f, 0), 0.5);
                            Gone.Add((k, e.Kind, "sank"));
                            e.Dead = true;
                        }
                    }
                    break;
            }
            KeepIn(e);
        }

        /// <summary>enemies.gd:347-354 _keep_in.</summary>
        void KeepIn(En e)
        {
            var p = e.Pos;
            double wi = WallIn * e.G;
            p.X = (float)Math.Clamp(p.X, -LB.HX + wi, LB.HX - wi);
            p.Z = (float)Math.Clamp(p.Z, -LB.HZ + wi, LB.HZ - wi);
            double lo = B(e.K) - (e.St == SDie ? 2.0 : 0.0);
            p.Y = (float)Math.Clamp(p.Y, lo, B(e.K) + LB.Clear - RoofGap * e.G);
            e.Pos = p;
        }

        // ------------------------------------------------------------------ behaviour

        /// <summary>enemies.gd:360-393 _wander.</summary>
        void Wander(En e, KindRow d, double dt)
        {
            var pos = e.Pos;
            var p = SpotSomeone(e);
            if (p != null)
            {
                e.Tgt = p.PeerId;
                State(e, SNotice);
                return;
            }
            var to = e.Goal - pos;
            var flat = new Vec3(to.X, 0, to.Z);
            bool arrived = flat.Length() < 0.5f && (!e.Fly || Math.Abs(to.Y) < 0.6f);
            if (arrived)
            {
                e.Rest = (e.Rest ?? Rng.RandfRange(1.0, 3.0)) - dt;
                if (e.Rest <= 0.0)
                {
                    e.Rest = null;
                    NewGoal(e);
                }
            }
            else
            {
                double sp = Math.Min(d.Walk * e.Sg, ChaseCap);
                e.Pos = e.Fly ? FlyMove(e, Norm(to), sp, dt) : GroundMove(e, d, FlatDir(to), sp, dt, true);
                Face(e, to, dt);
            }
            if (Core.NearRoute(e.K, e.Pos))
            {
                e.Linger += dt;
                if (e.Linger > Linger)
                {
                    e.Linger = 0.0;
                    e.Rest = null;
                    NewGoal(e);
                }
            }
            else
                e.Linger = 0.0;
            StuckCheck(e, dt);
        }

        /// <summary>enemies.gd:396-426 _chase.</summary>
        void ChaseStep(En e, KindRow d, double dt)
        {
            var p = Target(e);
            e.TChase += dt;
            if (p == null || e.TChase > ChaseMax)
            {
                State(e, SBack);
                BackGoal(e, p);
                return;
            }
            var pos = e.Pos;
            var pp = p.Position;
            var to = pp - pos;
            var flat = new Vec3(to.X, 0, to.Z);
            double feet = pp.Y - 0.85;
            double g = e.G;
            if (flat.Length() < TellR * g && (e.Fly || (feet - pos.Y < 1.0 * g && feet - pos.Y > -0.6 * g)))
            {
                State(e, STell);
                return;
            }
            double sp = Math.Min(d.Chase * e.Sg, ChaseCap);
            if (e.Fly)
            {
                var aim = pp + new Vec3(0, 0.1f, 0) - pos;
                e.Pos = FlyMove(e, Norm(aim), sp, dt);
            }
            else
            {
                if (feet - pos.Y > Step * g && feet - pos.Y <= d.Hop * g && flat.Length() < 2.6 * g && GroundOk(e) && e.St == SChase)
                {
                    var land = Landing(e, pp);
                    if (land != null)
                    {
                        StartHop(e, land.Value);
                        return;
                    }
                }
                e.Pos = GroundMove(e, d, FlatDir(to), sp, dt, false);
            }
            Face(e, to, dt);
            StuckCheck(e, dt);
        }

        /// <summary>enemies.gd:429-440 _spot.</summary>
        PlayerBody? SpotSomeone(En e)
        {
            PlayerBody? best = null;
            double bd = NoticeR;
            foreach (var ip in _m.Players())
            {
                if (!(ip is PlayerBody p) || !FairGame(e, p))
                    continue;
                double dd = Vec3.Distance(p.Position, e.Pos);
                if (dd < bd && Sees(e, p))
                {
                    bd = dd;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>enemies.gd:443-451 _fair_game.</summary>
        bool FairGame(En e, PlayerBody p)
        {
            int pid = p.PeerId;
            bool lurker = _m.R.PlayersByPeer.TryGetValue(pid, out var lp) && lp.CollisionLayer == LavaRules.LurkLayer;
            if (_m.R.Toast.Has(pid) || p.Eliminated || lurker || e.Imm.ContainsKey(pid))
                return false;
            double feet = p.Position.Y - 0.85;
            if (LB.FloorOf(feet) != e.K || feet < _m.R.LavaY + 0.05)
                return false;
            return Math.Abs(p.Position.X) < LB.HX + 0.5 && Math.Abs(p.Position.Z) < LB.HZ + 0.5;
        }

        /// <summary>enemies.gd:454-463 _target.</summary>
        PlayerBody? Target(En e)
        {
            if (e.Tgt == 0)
                return null;
            var p = _m.PlayerOf(e.Tgt);
            if (p == null || !FairGame(e, p))
                return null;
            if (Vec3.Distance(p.Position, e.Pos) > LoseR)
                return null;
            return p;
        }

        bool Sees(En e, PlayerBody p)
        {
            var eye = e.Pos + new Vec3(0, (float)(e.Fly ? 0.0 : 0.4 * e.G), 0);
            return Ray(eye, p.Position + new Vec3(0, 0.3f, 0)) == null;
        }

        bool Touching(En e, PlayerBody p)
        {
            var pos = e.Pos;
            var pp = p.Position;
            double flat = new Vec2(pp.X - pos.X, pp.Z - pos.Z).Length();
            double feet = pp.Y - 0.85;
            return flat < HitR * e.G && pos.Y > feet - 0.5 * e.G && pos.Y < feet + 1.9;
        }

        /// <summary>enemies.gd:482-509 _hit: a knock away and up (off a ladder / out of a mantle), immune a while.</summary>
        void Hit(En e, PlayerBody p, KindRow d)
        {
            int pid = p.PeerId;
            var pos = e.Pos;
            var away = new Vec3(p.Position.X - pos.X, 0, p.Position.Z - pos.Z);
            away = away.Length() > 0.05f ? Vec3.Normalize(away) : new Vec3((float)Math.Sin(e.Yaw), 0, (float)Math.Cos(e.Yaw));
            p.Mover?.ParkourOff();
            var v = p.Velocity;
            p.Velocity = new Vec3(away.X * (float)d.PushAway, Math.Max(v.Y, 0f) + (float)d.PushUp, away.Z * (float)d.PushAway);
            p.Knock(d.PushKnock);
            e.Imm[pid] = Immune;
            Hits++;
            HitLog.Add((pid, e.Kind, e.K, Math.Round(_m.R.Clock, 1)));
            var at = p.Position;
            _m.SfxPublic("slap", at, 0.9, Rng.RandfRange(0.9, 1.1));
            _m.SfxPublic(d.Voice, pos + new Vec3(0, 0.3f, 0), 0.8, d.Pitch * 1.25);
            _m.SfxPublic("oof", at, 0.7, 1.0);
            if (_m.R.BotPlan.TryGetValue(pid, out var pl) && pl != null)
            {
                pl.I = 0;
                pl.T = 0.0;
            }
        }

        // ------------------------------------------------------------------ goals

        /// <summary>enemies.gd:512-539 _goal.</summary>
        void NewGoal(En e)
        {
            int k = e.K;
            double Bk = B(k);
            var pos = e.Pos;
            double g = e.G;
            var cells = e.Fly ? new List<Vec3>() : Core.FloorCells(k, e.R);
            for (int tries = 0; tries < 12; tries++)
            {
                Vec3 c;
                if (e.Fly)
                {
                    c = new Vec3((float)Rng.RandfRange(-LB.HX + 1.5 * g, LB.HX - 1.5 * g), (float)(Bk + Rng.RandfRange(1.6 * g, LB.Clear - 1.4 * g)), (float)Rng.RandfRange(-LB.HZ + 1.5 * g, LB.HZ - 1.5 * g));
                    if (Ray(pos, c) != null && tries < 10)
                        continue;
                }
                else if (cells.Count > 0)
                {
                    c = cells[(int)(Rng.Randi() % (uint)cells.Count)];
                    if (tries < 8 && (Math.Abs(c.X - pos.X) > 7.0 * g || Math.Abs(c.Z - pos.Z) > 5.0 * g))
                        continue;
                }
                else
                {
                    c = new Vec3((float)Math.Clamp(pos.X + Rng.RandfRange(-7.0, 7.0), -LB.HX + 1.0, LB.HX - 1.0), (float)Bk, (float)Math.Clamp(pos.Z + Rng.RandfRange(-5.0, 5.0), -LB.HZ + 1.0, LB.HZ - 1.0));
                    double gy = GroundAt(c.X, c.Z, Bk + 0.3, Bk - 0.2);
                    if (gy < Bk - 0.1)
                        continue;
                    c.Y = (float)gy;
                }
                if (Core.NearRoute(k, c, e.R) && tries < 11)
                    continue;
                e.Goal = c;
                return;
            }
            e.Goal = pos;
        }

        /// <summary>enemies.gd:542-556 _back_goal.</summary>
        void BackGoal(En e, PlayerBody? p)
        {
            var pos = e.Pos;
            var away = new Vec3((float)Rng.RandfRange(-1, 1), 0, (float)Rng.RandfRange(-1, 1));
            if (p != null && p.Valid)
                away = new Vec3(pos.X - p.Position.X, 0, pos.Z - p.Position.Z);
            away = away.Length() > 0.05f ? Vec3.Normalize(away) : new Vec3(1, 0, 0);
            var g = pos + away * (float)(4.0 * e.G);
            if (e.Fly)
                g.Y = (float)(pos.Y + Rng.RandfRange(0.5, 1.5));
            else
            {
                double gy = GroundAt(g.X, g.Z, pos.Y + 0.5, B(e.K) - 0.2);
                g.Y = gy > B(e.K) - 0.1 ? (float)gy : pos.Y;
            }
            e.Goal = g;
        }

        /// <summary>enemies.gd:653-687 _spawn_spot: the open floor furthest from where people come up (a random one of
        /// the best few); fliers 2.5-4.5 m up in clear air.</summary>
        public Vec3 SpawnSpot(int k, bool fly, double g = 1.0)
        {
            Prep();
            double Bk = B(k);
            double rad = R * g;
            var cells = Core.FloorCells(k, rad);
            var scored = new List<(double D, Vec3 C)>();
            foreach (var c in cells)
            {
                if (Core.NearRoute(k, c, rad))
                    continue;
                double dmin = 99.0;
                if (k - 1 >= 0 && k - 1 < _m.Tower.Holes.Count)
                    foreach (var h in _m.Tower.Holes[k - 1])
                        dmin = Math.Min(dmin, new Vec2((float)(h[0] - c.X), (float)(h[1] - c.Z)).Length());
                scored.Add((dmin, c));
            }
            if (scored.Count == 0)
                foreach (var c in cells)
                    scored.Add((0.0, c));
            if (scored.Count == 0)
                return new Vec3(0, (float)Bk, 0);
            GdSortStable(scored);
            int top = Math.Max(1, Math.Min(8, scored.Count / 10));
            var at = scored[(int)(Rng.Randi() % (uint)top)].C;
            if (fly)
            {
                for (int tries = 0; tries < 12; tries++)
                {
                    double y = Bk + Rng.RandfRange(2.5, 4.5) * Math.Max(1.0, g * 0.8);
                    y = Math.Min(y, Bk + LB.Clear - RoofGap * g - 0.2);
                    var q = new Vec3(at.X, (float)y, at.Z);
                    if (!PointHits(q) && Ray(new Vec3(at.X, (float)(Bk + 0.3), at.Z), q) == null)
                        return q;
                }
                at.Y = (float)(Bk + 2.0 * g);
            }
            return at;
        }

        static void GdSortStable(List<(double D, Vec3 C)> l)
        {
            // (Godot sort_custom on a > b: order of equal keys isn't promised; a stable sort keeps cell order)
            var idx = new List<(double D, Vec3 C, int I)>();
            for (int i = 0; i < l.Count; i++)
                idx.Add((l[i].D, l[i].C, i));
            idx.Sort((a, b) => a.D != b.D ? b.D.CompareTo(a.D) : a.I.CompareTo(b.I));
            for (int i = 0; i < l.Count; i++)
                l[i] = (idx[i].D, idx[i].C);
        }

        // ------------------------------------------------------------------ moving

        bool GroundOk(En e) => Math.Abs(e.Vy) < 0.01;

        /// <summary>enemies.gd:724-784 _ground_move.</summary>
        Vec3 GroundMove(En e, KindRow d, Vec3 dir, double spd, double dt, bool wander)
        {
            var pos = e.Pos;
            int k = e.K;
            double Bk = B(k);
            double under = GroundAt(pos.X, pos.Z, pos.Y + 0.1, Bk - 0.3);
            if (under < pos.Y - 0.03)
            {
                e.Vy -= 18.0 * dt;
                double ny = pos.Y + e.Vy * dt;
                if (ny <= under)
                {
                    ny = under;
                    e.Vy = 0.0;
                }
                pos.Y = (float)Math.Max(ny, Bk);
                if (pos.Y <= Bk + 0.001)
                    e.Vy = 0.0;
            }
            else
            {
                e.Vy = 0.0;
                if (!double.IsNegativeInfinity(under))
                    pos.Y = (float)Math.Max(under, pos.Y);
            }
            if (dir == Vec3.Zero)
                return pos;
            if (e.DetourT > 0.0)
            {
                e.DetourT -= dt;
                dir = e.Detour;
            }
            double gs = e.G, r = e.R;
            double step = Step * gs;
            double hop = d.Hop * gs;
            double knee = Math.Min(0.25 * gs, step * 0.6);
            var kv = new Vec3(0, (float)knee, 0);
            foreach (double turn in new[] { 0.0, 0.8, -0.8, 1.6, -1.6, 2.4, -2.4 })
            {
                var dd = Vec3.Transform(dir, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)turn));
                var nxt = pos + dd * (float)(spd * dt);
                bool blocked = Ray(pos + kv, pos + kv + dd * (float)(spd * dt + r)) != null;
                double gnd = double.NegativeInfinity;
                if (!blocked)
                {
                    gnd = GroundAt(nxt.X, nxt.Z, pos.Y + step, Bk - 0.3);
                    if (gnd < Bk - 0.1)
                        blocked = true;
                    else if (gnd > pos.Y + step)
                        blocked = true;
                }
                if (blocked)
                {
                    if (turn == 0.0 && !wander && GroundOk(e))
                    {
                        double top = GroundAt(pos.X + dd.X * (r + 0.4), pos.Z + dd.Z * (r + 0.4), pos.Y + hop + 0.1, pos.Y);
                        if (top > pos.Y + step && top <= pos.Y + hop)
                        {
                            var land = new Vec3((float)(pos.X + dd.X * (r + 0.6)), (float)top, (float)(pos.Z + dd.Z * (r + 0.6)));
                            double lg = GroundAt(land.X, land.Z, top + 0.3, top - 0.3);
                            if (!double.IsNegativeInfinity(lg))
                            {
                                land.Y = (float)lg;
                                StartHop(e, land);
                                return pos;
                            }
                        }
                    }
                    continue;
                }
                if (turn != 0.0)
                {
                    e.Detour = dd;
                    e.DetourT = 0.6;
                }
                return new Vec3(nxt.X, gnd >= pos.Y - 0.03 ? (float)gnd : pos.Y, nxt.Z);
            }
            if (wander)
                NewGoal(e);
            return pos;
        }

        /// <summary>enemies.gd:787-801 _fly_move.</summary>
        Vec3 FlyMove(En e, Vec3 dir, double spd, double dt)
        {
            var pos = e.Pos;
            float dl = dir.Length();
            if (dl < 0.001f)
                return pos;
            var step = Vec3.Normalize(dir) * (float)Math.Min(spd * dt, dl < 1.0f ? dl : spd * dt);
            if (dl >= 1.0f)
                step = Vec3.Normalize(dir) * (float)(spd * dt);
            float r = (float)e.R;
            if (Ray(pos, pos + step + Norm(step) * r) is RayHit h)
            {
                var n = h.Normal;
                step = (step - n * Vec3.Dot(step, n)) + new Vec3(0, (float)(spd * dt * 0.5), 0);
                if (Ray(pos, pos + step + Norm(step) * r) != null)
                    return pos;
            }
            return pos + step;
        }

        Vec3? Landing(En e, Vec3 pp)
        {
            var pos = e.Pos;
            var toward = FlatDir(pp - pos);
            var at = new Vec3(pp.X, 0, pp.Z) - toward * 0.5f;
            double g = GroundAt(at.X, at.Z, pp.Y + 0.2, pos.Y - 0.2);
            if (double.IsNegativeInfinity(g) || g <= pos.Y + Step * e.G)
                return null;
            return new Vec3(at.X, (float)g, at.Z);
        }

        void StartHop(En e, Vec3 land)
        {
            e.Hop = (e.Pos, land, e.St);
            State(e, SHop);
        }

        void HopTick(En e)
        {
            if (e.Hop == null)
            {
                State(e, SWander);
                return;
            }
            var (f, t, back) = e.Hop.Value;
            double a = Math.Clamp(e.StT / (HopT * e.Sg), 0.0, 1.0);
            var p = Vec3.Lerp(f, t, (float)a);
            p.Y += (float)(Math.Sin(a * Math.PI) * (0.6 + Math.Max(0.0, t.Y - f.Y) * 0.35));
            e.Pos = p;
            Face(e, t - f, 1.0 / 60.0);
            if (a >= 1.0)
            {
                e.Pos = t;
                State(e, back == SChase || back == SWander || back == SBack ? back : SWander);
                if (back == SWander)
                    NewGoal(e);
            }
        }

        void StuckCheck(En e, double dt)
        {
            e.StuckT += dt;
            if (e.StuckT < 3.0)
                return;
            e.StuckT = 0.0;
            double moved = Vec3.Distance(e.Pos, e.StuckP);
            e.StuckP = e.Pos;
            if (moved < 0.4 && e.Rest == null)
            {
                if (e.St == SChase)
                {
                    State(e, SBack);
                    BackGoal(e, Target(e));
                }
                else
                    NewGoal(e);
            }
        }

        // ------------------------------------------------------------------ network (enemies.gd:853-878)

        static readonly string[] KindIds = LavaCritters.KindIds;

        void Send()
        {
            var buf = new byte[1 + EnMap.Count * 11];
            buf[0] = (byte)EnMap.Count;
            int o = 1;
            foreach (var kv in EnMap)
            {
                var e = kv.Value;
                var p = e.Pos;
                buf[o] = (byte)kv.Key;
                buf[o + 1] = (byte)Array.IndexOf(KindIds, e.Kind);
                buf[o + 2] = (byte)e.St;
                S16(buf, o + 3, (int)Math.Clamp(Math.Round(p.X * 100.0, MidpointRounding.AwayFromZero), -32000, 32000));
                U16(buf, o + 5, (int)Math.Clamp(Math.Round((p.Y + 5.0) * 100.0, MidpointRounding.AwayFromZero), 0, 65000));
                S16(buf, o + 7, (int)Math.Clamp(Math.Round(p.Z * 100.0, MidpointRounding.AwayFromZero), -32000, 32000));
                buf[o + 9] = (byte)(int)(GdMath.FPosMod(e.Yaw, GdMath.TAU) / GdMath.TAU * 255.0);
                buf[o + 10] = (byte)e.K;
                o += 11;
            }
            Sent++;
            if (Game.Net.HasLocalPlayer)
                OnPacket(buf);
            var msg = new LavaCritterMsg { Buf = buf };
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    Game.Net.ToPeer(pid, msg, Delivery.Unreliable);
        }

        static void S16(byte[] b, int o, int v) { b[o] = (byte)(v & 255); b[o + 1] = (byte)((v >> 8) & 255); }
        static void U16(byte[] b, int o, int v) { b[o] = (byte)(v & 255); b[o + 1] = (byte)((v >> 8) & 255); }

        // ================================================================== every peer: the packets

        public sealed class SeenRow
        {
            public string Kind = "";
            public int K, St, Packets;
            public Vec3 Pos, P0;
            public double T0, Yaw;
            public GameObject? Go;
        }

        /// <summary>enemies.gd:882 seen: id -> the newest of it (labs read it on every peer).</summary>
        public readonly SortedDictionary<int, SeenRow> Seen = new SortedDictionary<int, SeenRow>();
        public int Packets;
        GameObject? _root;

        /// <summary>enemies.gd:887-943 _c_en.</summary>
        public void OnPacket(byte[] buf)
        {
            if (buf.Length < 1)
                return;
            Packets++;
            int n = buf[0];
            double now = Time.realtimeSinceStartupAsDouble;
            var here = new HashSet<int>();
            int o = 1;
            for (int j = 0; j < n; j++)
            {
                if (o + 11 > buf.Length)
                    break;
                int id = buf[o], ki = buf[o + 1], st = buf[o + 2];
                var to = new Vec3((short)(buf[o + 3] | (buf[o + 4] << 8)) / 100f, (ushort)(buf[o + 5] | (buf[o + 6] << 8)) / 100f - 5f, (short)(buf[o + 7] | (buf[o + 8] << 8)) / 100f);
                double yaw = buf[o + 9] / 255.0 * GdMath.TAU;
                int k = buf[o + 10];
                o += 11;
                if (ki >= KindIds.Length)
                    continue;
                string kind = KindIds[ki];
                here.Add(id);
                if (!Seen.TryGetValue(id, out var v) || v.Kind != kind || v.K != k)
                {
                    if (v?.Go != null)
                        UnityEngine.Object.Destroy(v.Go);
                    v = new SeenRow { Kind = kind, K = k, Pos = to, P0 = to, Go = MakeLook(kind, k) };
                    Seen[id] = v;
                    if (st == SSpawn)
                        _m.HearPublic(Kinds[kind].Voice);
                }
                else
                    v.P0 = Drawn(v, now);
                if (v.St != st)
                {
                    if (st == SNotice)
                        _m.HearPublic(Kinds[kind].Voice);
                    else if (st == STell)
                        _m.HearPublic("fil_en_tell");
                }
                v.Pos = to;
                v.T0 = now;
                v.Yaw = yaw;
                v.St = st;
                v.Packets++;
            }
            foreach (int id in new List<int>(Seen.Keys))
                if (!here.Contains(id))
                {
                    if (Seen[id].Go != null)
                        UnityEngine.Object.Destroy(Seen[id].Go);
                    Seen.Remove(id);
                }
        }

        /// <summary>Where it's drawn now: from the last drawn spot to the newest over one packet period (1.25 max).</summary>
        public static Vec3 Drawn(SeenRow v, double now) => Vec3.Lerp(v.P0, v.Pos, (float)Math.Clamp((now - v.T0) * SendHz, 0.0, 1.25));

        GameObject? MakeLook(string kind, int k)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return null;
            if (_root == null)
            {
                _root = new GameObject("Enemies");
                _root.transform.SetParent(_m.transform, false);
            }
            var sz = LavaCritters.Sized(kind, LavaCritters.RoomScaleAt(_m.Tower, k));
            float s = Math.Max(sz.Fit.X, Math.Max(sz.Fit.Y, sz.Fit.Z));
            var go = new GameObject("Critter_" + kind);
            go.transform.SetParent(_root.transform, false);
            var d = Kinds[kind];
            if (!LavaPests.Draw(go.transform, kind, s))
                Looks.Part(go.transform, d.Fly ? PrimitiveType.Sphere : PrimitiveType.Capsule, new Vector3(0, d.Fly ? 0f : s * 0.3f, 0), new Vector3(s * 0.6f, s * 0.3f, s * 0.6f), d.Col);
            return go;
        }

        /// <summary>enemies.gd:1023-1050 _process (placeholder: position and yaw only).</summary>
        public void Frame(double dt)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            foreach (var v in Seen.Values)
            {
                if (v.Go == null)
                    continue;
                v.Go.transform.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(Drawn(v, now));
                v.Go.transform.localRotation = SmuckoDome.Game.Space.GdSpace.YawToUnity(v.Yaw);
            }
        }

        public void Dispose()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            Seen.Clear();
        }
    }
}
