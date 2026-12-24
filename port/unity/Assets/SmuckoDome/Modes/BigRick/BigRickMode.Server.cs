using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Net;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;
using CoreRig = SmuckoDome.Core.Modes.BigRick.RickRig;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd server wiring (card P4-BR-16, E3) over Core <see cref="RickRules"/>: one
    /// <see cref="RickWorld"/> per match (the global generator is the session's; eids come from the session, so the props
    /// the rules name are spawned with those ids). Every rules call: SyncIn (the roster and a persistent RickBody per
    /// player; the props the rules track; the round machine's bits; the inputs' buttons; Rick's rig as last tick left it),
    /// the call, ApplyOut (bodies and props back, then the call log in order: points, knocks, Rick's voice, sounds,
    /// decals, spawns / despawns, announcements, client effects, local effects, respawns, end_round, forces, voice
    /// boosts, bot throws, bot hovers). Engine side as in game.gd: the invisible "rent" prop his body follows on clients
    /// (pose | restart &lt;&lt; 5 in its state), _push_rick, _lab_bots and round_mode's _drive_bots, the status every 0.2 s
    /// when it changed, and the mode hooks (slap, falls, buttons, bench, results, voice, unstuck, prompts).
    /// NOT here: voice_range_boost has no engine twin yet (counted); --br-seed / --br-course / --br-bots / --br-do (the
    /// screenshot flags, _debug_start / _debug_tick). The course-result text is Core's (RoundResultTextInstead).
    /// </summary>
    public sealed partial class BigRickMode
    {
        public RickWorld W = null!;
        public RickState S => W.S;
        /// <summary>round_mode _bots: the lab / screenshot bots, driven with bot_input every server tick (and the host too).</summary>
        public readonly List<int> Bots = new List<int>();
        double _botT, _statusT;
        string _statusLast = "";
        public EntityBase? Rent;
        public int CallsRun;
        public readonly GdDict<string, int> CallN = new GdDict<string, int>();
        public readonly GdDict<int, double> Boosts = new GdDict<int, double>();
        GameSession Gs => (GameSession)Game;
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        void ServerConfigure()
        {
            W = new RickWorld(Game.Rng, () => Gs.ReserveEid());
            S.RickPos = R.RickHome;
            Rounds.RoundResultTextInstead = () => R.RoundResultText(S);   // (game.gd:540 _round_result_text)
        }

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        EntityBase? EntOf(int eid) => Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb : null;
        string PhaseName() => Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done";

        // ================================================================== the rules' view

        void SyncIn()
        {
            var r = W.R;
            r.Everyone.Clear();
            r.Everyone.AddRange(Everyone());
            r.Names.Clear();
            r.Benched.Clear();
            var gone = new List<int>();
            foreach (var kv in r.Bodies)
                if (PlayerOf(kv.Key) == null) gone.Add(kv.Key);
            foreach (int pid in gone) r.Bodies.Remove(pid);
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                int pid = kv.Key;
                if (!r.Bodies.TryGetValue(pid, out var b))
                    r.Bodies[pid] = b = new RickBody { Pid = pid };
                r.Names[pid] = PNameOf(pid);
                if (!InRound(pid))
                    r.Benched.Add(pid);
                b.PName = pb.PName;
                b.Pos = pb.Position;
                b.Vel = pb.Velocity;
                b.LastV = pb.LastV;
                b.Knocked = pb.Knocked;
                b.Freeze = pb.Freeze;
                var gt = pb.GrabTarget;
                b.Grab = gt == null || !gt.Valid ? 0 : (S.Ents.Has(gt.Eid) ? gt.Eid : -1);
                b.Grabbers = pb.Meta.TryGetValue("grabbers", out var gv) ? (int)GdVar.Int(gv) : 0;
                b.LastToucher = pb.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
                b.Aim = pb.Aim;
                b.AimFlat = pb.AimFlat;
                b.Facing = pb.Facing;
                b.InVehicle = pb.Vehicle != null;
                b.SlapCd = pb.SlapCooldown;
                b.NetFlags = pb.NetFlags;
            }
            var lost = new List<int>();
            foreach (var kv in S.Ents)
            {
                var e = EntOf(kv.Key);
                if (e == null)
                    continue;
                var t = kv.Value;
                t.Pos = e.Position;
                t.Fwd = Vec3.Transform(new Vec3(0, 0, -1), e.Rotation);
                t.Vel = e.Velocity;
                t.LastV = e.LastV;
                t.Grabbers = e.Meta.TryGetValue("grabbers", out var g2) ? (int)GdVar.Int(g2) : 0;
                t.LastToucher = e.Meta.TryGetValue("last_toucher", out var l2) ? (int)GdVar.Int(l2) : 0;
                t.Freeze = e.Freeze;
                if (e is PropBody pr) t.State = pr.State;
            }
            S.RoundN = Rounds.RoundN;
            S.RoundTime = Rounds.RoundTime;
            S.RoundLeft = Rounds.RoundLeft;
            S.Phase = PhaseName();
            S.PhaseT = Rounds.PhaseT;
            S.Title = Title;
            S.Lab = Lab;
            S.ShortRounds = Game.Roster.ShortRounds;
            S.Difficulty = Setting("difficulty") is string d ? d : "normal";
            S.InputB.Clear();
            foreach (var kv in Game.Inputs)
                S.InputB[kv.Key] = (int)kv.Value.Held;
            S.RigYaw = (float)Rick.Yaw;
            S.RigPose = Rick.Pose;
            S.RigRestart = Rick.Restart;
        }

        void ApplyOut()
        {
            foreach (var kv in W.R.Bodies)
            {
                var pb = PlayerOf(kv.Key);
                if (pb == null)
                    continue;
                var b = kv.Value;
                if (b.Freeze != pb.Freeze) pb.Freeze = b.Freeze;
                if (b.Pos != pb.Position) pb.Position = b.Pos;
                if (b.Vel != pb.Velocity && !pb.Freeze) pb.Velocity = b.Vel;
                pb.LastV = b.LastV;
                if (b.Knocked < pb.Knocked) pb.Knocked = b.Knocked;   // (a revive: b.knocked = 0; a knock comes as a Knock call)
                pb.Aim = b.Aim;
                pb.AimFlat = b.AimFlat;
                pb.Facing = b.Facing;
                pb.SlapCooldown = b.SlapCd;
            }
            foreach (var kv in S.Ents)
            {
                var e = EntOf(kv.Key);
                if (e == null)
                    continue;
                var t = kv.Value;
                if (t.Freeze != e.Freeze) e.Freeze = t.Freeze;
                if (t.Pos != e.Position) e.Position = t.Pos;
                var fwd = Vec3.Transform(new Vec3(0, 0, -1), e.Rotation);
                if (Vec3.DistanceSquared(t.Fwd, fwd) > 1e-8 && t.Fwd.LengthSquared() > 1e-6)
                    e.Rotation = LookAlong(t.Fwd);   // (a held hose: _place_hose's Basis.looking_at(flat))
                if (t.Vel != e.Velocity && !e.Freeze) e.Velocity = t.Vel;
                e.LastV = t.LastV;
                if (e is PropBody pr && pr.State != t.State) pr.State = t.State;
            }
            for (int i = 0; i < S.Hoses.Count && i < 2; i++)
                if (S.HoseBy[i] != 0 && EntOf(S.Hoses[i].Eid) is EntityBase he && he.Collides)
                    he.Collides = false;   // (game.gd:3160-3161 _take_hose: collision layer and mask 0, for good)
            RunCalls();
        }

        /// <summary>Basis.looking_at(dir, UP): -Z along dir.</summary>
        static Quat LookAlong(Vec3 dir)
        {
            var f = Vec3.Normalize(dir);
            var z = -f;
            var x = Vec3.Cross(Vec3.UnitY, z);
            if (x.LengthSquared() < 1e-8)
                x = Vec3.UnitX;
            x = Vec3.Normalize(x);
            var y = Vec3.Cross(z, x);
            var m = new System.Numerics.Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
            return Quat.Normalize(Quat.CreateFromRotationMatrix(m));
        }

        // ================================================================== the call log

        void RunCalls()
        {
            var calls = W.Ev.Calls;
            for (int i = 0; i < calls.Count; i++)
            {
                var c = calls[i];
                CallsRun++;
                string k = c.Kind.ToString();
                CallN[k] = CallN.Get(k, 0) + 1;
                switch (c.Kind)
                {
                    case RickCallKind.Points:
                        AddPoints(c.Pid, c.F);
                        break;
                    case RickCallKind.Knock:
                        PlayerOf(c.Pid)?.Knock(c.F);
                        break;
                    case RickCallKind.Voice:
                    {
                        var v = R.Voice.Has(c.Text) ? R.Voice[c.Text] : new R.VoiceLine("", 1.0, "oof", 0.5);
                        Out(new BrSfxMsg { Name = v.Sound, P = c.Pos ?? CoreRig.Head(S), Pitch = c.F, Fallback = v.Stock, FbPitch = v.StockPitch }, Delivery.Unreliable);
                        break;
                    }
                    case RickCallKind.Sound:
                        Out(new BrSoundMsg { Ev = c.Text, P = c.Pos ?? Vec3.Zero, Size = c.F, Pitch = c.F2 }, Delivery.Unreliable);
                        break;
                    case RickCallKind.Decal:
                    {
                        var a = c.Args!;
                        Out(new BrDecalMsg { K = (string)a[0], P = (Vec3)a[1], Yaw = Convert.ToDouble(a[2]), A = Convert.ToDouble(a[3]), B = Convert.ToDouble(a[4]), T = Convert.ToDouble(a[5]) }, Delivery.Reliable);
                        break;
                    }
                    case RickCallKind.Spawn:
                        SpawnProp(c);
                        break;
                    case RickCallKind.Despawn:
                        if (EntOf(c.Pid) != null)
                            Gs.Despawn(c.Pid);
                        break;
                    case RickCallKind.Say:
                        Game.Announce(c.Text, c.F != 0.0);
                        break;
                    case RickCallKind.FxAll:
                        FxAllCall(c);
                        break;
                    case RickCallKind.Gfx:
                        Game.Fx(c.Text, c.Pos ?? Vec3.Zero, c.F);
                        break;
                    case RickCallKind.Respawn:
                        if (PlayerOf(c.Pid) is PlayerBody rp)
                            Respawn(rp, c.Pos ?? rp.Position);
                        break;
                    case RickCallKind.EndRound:
                    {
                        var ids = new List<int>();
                        if (c.Args != null)
                            foreach (var o in c.Args) ids.Add(Convert.ToInt32(o));
                        Rounds.EndRound(ids);
                        break;
                    }
                    case RickCallKind.Force:
                        PlayerOf(c.Pid)?.ApplyCentralForce(c.Pos ?? Vec3.Zero);
                        break;
                    case RickCallKind.Boost:
                        Boosts[c.Pid] = c.F;
                        VoiceRangeBoost(c.Pid, c.F);   // (game.gd:689-693: Rick's megaphone)
                        break;
                    case RickCallKind.Throw:
                        if (PlayerOf(c.Pid) is PlayerBody tp && tp.GrabTarget is EntityBase held)
                        {
                            tp.Throw(c.F);
                            if (c.Vel is Vec3 tv)
                            {
                                held.Velocity = tv;   // (the rules' throw_velocity: what game.gd's p.throw(c) gives)
                                held.LastV = tv;
                            }
                        }
                        break;
                    case RickCallKind.AimAt:
                        WorldBtns.AimAt(c.Pid, c.Text);
                        break;
                }
            }
            calls.Clear();
            foreach (var kv in AfterThrow)   // (a lab's velocity right after a throw: boss_mouth's belly shot)
                if (EntOf(kv.Key) is EntityBase ae)
                {
                    ae.Velocity = kv.Value;
                    ae.LastV = kv.Value;
                    if (S.Ents.TryGetValue(kv.Key, out var at)) { at.Vel = kv.Value; at.LastV = kv.Value; }
                }
            AfterThrow.Clear();
        }

        public readonly Dictionary<int, Vec3> AfterThrow = new Dictionary<int, Vec3>();

        void FxAllCall(RickCall c)
        {
            var a = c.Args ?? Array.Empty<object>();
            switch (c.Text)
            {
                case "_c_sound":
                    Out(new BrSoundMsg { Ev = (string)a[0], P = (Vec3)a[1], Size = Convert.ToDouble(a[2]), Pitch = Convert.ToDouble(a[3]) }, Delivery.Unreliable);
                    break;
                case "_c_shake":
                    Out(new BrFxMsg { Method = c.Text, F = Convert.ToDouble(a[0]), P = (Vec3)a[1] }, Delivery.Unreliable);
                    break;
                case "_c_clear":
                    Out(new BrFxMsg { Method = c.Text }, Delivery.Reliable);
                    break;
                default:   // _c_jiggle, _c_hop
                    Out(new BrFxMsg { Method = c.Text, F = a.Length > 0 ? Convert.ToDouble(a[0]) : 0.0 }, Delivery.Unreliable);
                    break;
            }
        }

        /// <summary>_fx_all: the host's own copy (not on a dedicated server), then every client.</summary>
        void Out<T>(T m, Delivery d, int channel = 0) where T : INetMessage, new()
        {
            if (!Game.Roster.Dedicated)
                OnClientMsg(m);
            Game.Net.ToSome(p => p != 1, m, d, channel);
        }

        // ------------------------------------------------------------------ props (game.gd:1133-1146, 3004-3026, 3579-3590)

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>game.gd:138-153 FOOD's parts (the rules hold name, model, mass and damage).</summary>
        static readonly GdDict<string, GdDict<string, object?>> FoodPart = new GdDict<string, GdDict<string, object?>>
        {
            ["burger"] = P(("shape", "cyl"), ("radius", 0.3), ("height", 0.24), ("color", L(0.7, 0.45, 0.2))),
            ["hotdog"] = P(("shape", "box"), ("size", L(0.5, 0.18, 0.2)), ("color", L(0.85, 0.4, 0.25))),
            ["fries"] = P(("shape", "box"), ("size", L(0.26, 0.34, 0.2)), ("color", L(0.9, 0.2, 0.15))),
            ["donut"] = P(("shape", "cyl"), ("radius", 0.24), ("height", 0.12), ("color", L(0.9, 0.5, 0.65))),
            ["soda"] = P(("shape", "cyl"), ("radius", 0.11), ("height", 0.28), ("color", L(0.85, 0.15, 0.15))),
            ["pie"] = P(("shape", "cyl"), ("radius", 0.32), ("height", 0.14), ("color", L(0.85, 0.65, 0.35))),
            ["melon"] = P(("shape", "sphere"), ("radius", 0.45), ("color", L(0.25, 0.6, 0.25))),
        };

        void SpawnProp(RickCall c)
        {
            var t = S.Ents.Get(c.Pid, null!);
            var pos = c.Pos ?? Vec3.Zero;
            var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)c.F);
            GdDict<string, object?> d;
            if (t?.FoodKind is string kind)
            {
                var f = R.Food[kind];
                d = new GdDict<string, object?>
                {
                    ["name"] = f.Name, ["parts"] = new List<object?> { FoodPart[kind] }, ["mass"] = f.Mass, ["fragility"] = 0.0, ["model"] = f.Model,
                    ["bounce"] = 0.1, ["friction"] = 0.9, ["damp"] = 0.05,
                };
                if (c.Vel is Vec3 v && v != Vec3.Zero)
                    d["vel"] = L(v.X, v.Y, v.Z);
            }
            else if (c.Text == "Beer Hose")
            {
                d = new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        P(("shape", "cyl"), ("radius", 0.12), ("height", 0.8), ("rot", L(90, 0, 0)), ("color", L(0.85, 0.65, 0.2))),
                        P(("shape", "cyl"), ("radius", 0.08), ("height", 0.25), ("rot", L(90, 0, 0)), ("offset", L(0, 0, -0.5)), ("color", L(0.7, 0.7, 0.72))),
                    },
                    ["mass"] = 6.0, ["fragility"] = 0.0, ["nograb"] = true, ["name"] = "Beer Hose",
                };
            }
            else   // the Birthday Cake
            {
                d = new GdDict<string, object?>
                {
                    ["name"] = "Birthday Cake", ["parts"] = new List<object?> { P(("shape", "cyl"), ("radius", 0.95), ("height", 0.9), ("color", L(0.98, 0.85, 0.9))) },
                    ["mass"] = t?.Mass ?? 40.0, ["fragility"] = 0.0, ["model"] = "food/cake-birthday", ["friction"] = 0.9, ["bounce"] = 0.0,
                };
            }
            var e = (EntityBase)Gs.SpawnAs(c.Pid, "prop", pos, rot, d);
            if (t?.FoodKind is string fk)
                e.Meta["food"] = fk;
            if (c.Text == "Beer Hose" && t != null)
            {
                e.Meta["tool"] = "hose";
                e.Meta["keg"] = (long)t.Keg;
                e.Meta["anchor"] = L(t.Anchor.X, t.Anchor.Y, t.Anchor.Z);
                e.Meta["beer"] = true;
                e.Meta["nograb"] = true;
            }
        }

        // ================================================================== round machine hooks (game.gd:477-668)

        public override void ServerStart()
        {
            Rent = (EntityBase)Gs.SpawnAt("prop", R.RickHome, Quat.Identity, new GdDict<string, object?>
            {
                ["name"] = "", ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                ["parts"] = new List<object?> { P(("shape", "sphere"), ("radius", 0.05), ("color", L(0, 0, 0, 0)), ("nocol", true)) },
            });
            Rent.Meta["rick"] = true;
            S.AttacksOn = !Lab.StartsWith("boss_mouth", StringComparison.Ordinal) && Lab != "boss_keg";
            LabHooks();
            switch (Lab)
            {
                case "boss_keg":
                    LabBots(2);   // 900 pumps, 901 stands around (3 players: a small crew)
                    Rounds.RoundN = 1;   // start at the MAIN COURSE (game.gd:483)
                    break;
                case "boss_tells": LabBots(5); break;
                case "boss_snack": LabBots(4); break;
                case "boss_run": case "boss_leave": LabBots(3); break;
                case "boss_scale": LabBots(11); break;
                case "boss_scale_16": LabBots(15); break;
            }
            base.ServerStart();
        }

        /// <summary>game.gd:510-515 _lab_bots: 900+, named BotA..P.</summary>
        public void LabBots(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int pid = 900 + k;
                var col = Rgba.FromHsv((k * 0.27) % 1.0, 0.6, 0.9);
                Gs.SpawnAt("player", RoundSpawn(pid, k + 1), Quat.Identity, new GdDict<string, object?>
                {
                    ["peer"] = (long)pid, ["name"] = "Bot" + "ABCDEFGHIJKLMNOP"[k % 16], ["color"] = L(col.R, col.G, col.B),
                });
                Bots.Add(pid);
            }
        }

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(i);
        public override Vec3 SpawnPoint(int pid, int idx) => R.RoundSpawn(idx);
        public override List<int> TimeoutWinners() => R.TimeoutWinners();
        public override string RoundBanner() => R.Courses[Math.Clamp(Rounds.RoundN - 1, 0, 2)];
        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot(p.PeerId);

        public override void SetupRound(int n)
        {
            Core.Modes.BigRick.RickRules.Still = true;
            SyncIn();
            R.SetupRound(W, n);
            RoundTime = S.RoundTime;
            ApplyOut();
        }

        public override void RoundTick(double dt)
        {
            SyncIn();
            R.RoundTick(W, dt);   // (the labs tick inside it: S.LabTick, game.gd:633-642)
            ApplyOut();
        }

        /// <summary>game.gd:655-666 server_tick (round_mode's _drive_bots first, as its server_tick does).</summary>
        public override void ServerTick(double dt)
        {
            S.Now += dt;
            DriveBots(dt);
            base.ServerTick(dt);
            if (Phase != RoundPhase.Play)
            {
                SyncIn();
                R.TickIdle(W, dt);
                ApplyOut();
            }
            PushRick();
            SyncIn();
            R.VoiceRange(W);
            ApplyOut();
            LabServerAfter(dt);
            _statusT -= dt;
            if (_statusT <= 0.0)
            {
                _statusT = 0.2;
                SendStatus();
            }
            Rick.Step(dt);
            HostViewTick(dt);
        }

        /// <summary>round_mode.gd:694-699 _drive_bots: every lab bot, and the host, plays bot_input.</summary>
        void DriveBots(double dt)
        {
            if (Bots.Count == 0)
                return;
            _botT += dt;
            SyncIn();
            foreach (int pid in Bots)
                if (PlayerOf(pid) != null)
                    Game.Inputs[pid] = Frame(LabBotInput(pid, _botT) ?? R.BotInput(W, pid, _botT));
            if (PlayerOf(1) != null)
                Game.Inputs[1] = Frame(LabBotInput(1, _botT) ?? R.BotInput(W, 1, _botT));
            ApplyOut();
        }

        public override InputFrame? BotInput(int pid, double t)
        {
            SyncIn();
            var i = R.BotInput(W, pid, t);
            ApplyOut();
            return Frame(i);
        }

        static InputFrame Frame(RickBotInput i) => new InputFrame
        {
            Move = i.M ?? Vec2.Zero, Held = (Buttons)(i.B ?? 0), Aim = i.A ?? new Vec3(0, 0, -1), CamOrigin = GdVec.Inf,
        };

        /// <summary>game.gd:1123-1129 _push_rick: his body and the rent prop (yaw, position, pose | restart &lt;&lt; 5).</summary>
        void PushRick()
        {
            Rick.Yaw = S.Yaw;
            Rick.Pose = S.Pose;
            Rick.Restart = S.Restart;
            Rick.Position = S.RickPos;
            if (Rent != null && Rent.Valid)
            {
                Rent.Position = S.RickPos;
                Rent.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)S.Yaw);
                if (Rent is PropBody rp)
                    rp.State = RickRig.State(S.Pose, S.Restart);
            }
        }

        /// <summary>game.gd:1484-1495 _send_status.</summary>
        void SendStatus()
        {
            var m = new BrStatusMsg
            {
                Aw = GdMath.Snapped(S.Awake / Math.Max(S.Total, 1.0), 0.002), C = Math.Clamp(S.RoundN - 1, 0, 2), Ph = S.Phase,
                El = (int)(S.RoundTime - S.RoundLeft), Ag = S.Target, St = S.St, Wb = GdMath.Snapped(S.Wobble, 0.02),
                Held = S.HeldPid, Eat = S.EatenPid, Hb = (int[])S.HoseBy.Clone(), Pu = (bool[])S.Pumping.Clone(),
                Pr = new[] { GdMath.Snapped(S.Psi[0], 0.05), GdMath.Snapped(S.Psi[1], 0.05) }, Kg = S.Hoses.Count > 0, Fin = S.Finale, Won = S.Won,
                Rent = Rent != null && Rent.Valid ? Rent.Eid : 0,
            };
            foreach (var kv in S.Down) m.Dn.Add(kv.Key);
            string key = m.Key();
            if (key == _statusLast)
                return;
            _statusLast = key;
            Out(m, Delivery.UnreliableOrdered);
        }

        // ================================================================== mode hooks

        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is PlayerBody))
                return;
            SyncIn();
            R.OnSlap(S, a.PeerId, W.Player(((PlayerBody)b).PeerId), W.Ev);
            ApplyOut();
        }

        public override void OnPlayerFell(IPlayer p)
        {
            SyncIn();
            if (W.Player(p.PeerId) is RickBody b)
                R.OnPlayerFell(W, b);
            ApplyOut();
        }

        public override void OnPropFell(IProp prop)
        {
            SyncIn();
            if (S.Ents.Has(prop.Eid))
                R.OnPropFell(W, prop.Eid);
            else
                Game.Despawn(prop.Eid);
            ApplyOut();
        }

        public override void OnButton(int pid, string bid)
        {
            SyncIn();
            R.OnButton(W, pid, bid);
            ApplyOut();
        }

        public override void OnHold(int pid, string bid, double dt)
        {
            if (bid.StartsWith("pump", StringComparison.Ordinal))
                PumpHeldTicks += 1;
            SyncIn();
            R.OnHold(W, pid, bid, dt);
            ApplyOut();
        }

        public override bool ButtonEnabled(int pid, string bid) => R.ButtonEnabled(S, pid, bid);

        public override void RecomputeTarget()
        {
            SyncIn();
            R.RecomputeTarget(S, W.CrewN);
            foreach (var j in new List<string>(S.Jobs.Keys()))   // (game.gd:741-743: the keg jobs of players who left go)
                if (W.Player(S.Jobs[j]) == null)
                    S.Jobs.Remove(j);
            ApplyOut();
        }

        public override HudData Hud()
        {
            var h = R.Hud(S);
            return new HudData { Title = h.Title, Timer = h.Timer, Lines = h.Lines, Center = h.Center };
        }

        public override string ResultsText() => R.ResultsText(W, Scoring);
        public override List<string> ExtraResults() => R.ExtraResults(W, Scoring);

        public override string VoiceFx(int pid)
        {
            string v = R.VoiceFx(S, pid);
            return v != "" ? v : base.VoiceFx(pid);
        }

        public override string UnstuckAllowed(IPlayer p) => R.UnstuckAllowed(S, p.PeerId);
    }
}
