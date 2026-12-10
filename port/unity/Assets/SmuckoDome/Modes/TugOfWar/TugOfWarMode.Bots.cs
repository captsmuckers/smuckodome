using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using R = SmuckoDome.Core.Modes.TugOfWar.TugRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TugOfWar
{
    /// <summary>
    /// tug_of_war.gd:1034-1137 bots (docs/designs/bots.md): grab the rope on your side and lean back; heave on the drum
    /// beat (timing and missed beats by skill); tape the rope to your stump when it's within reach and you're winning;
    /// the last bot of a crew of 2+ now and then lets go, takes a balloon from its pile and soaks an enemy off the rope.
    /// Plus the generic filler of scripts/bots.gd (FILL_TO 4, peers 800+) for real matches: tug has no filler of its own.
    /// </summary>
    public sealed partial class TugOfWarMode
    {
        /// <summary>bot_brain.gd mem(): what a tug bot remembers.</summary>
        sealed class TugBotMem
        {
            public readonly BotMemory M = new BotMemory();
            public double Sk;
            public string Job = "";
            public double JobUntil;
            public double NextBalloon = double.NaN;
            public long BeatK = -1;
            public double BeatAt;
            public bool BeatSkip;
            public bool BeatDone;
        }

        sealed class BotBody : IBotBody
        {
            readonly PlayerBody _p;
            public BotBody(PlayerBody p) { _p = p; }
            public int PeerId => _p.PeerId;
            public Vec3 Position => _p.Position;
            public bool Frozen => _p.Frozen;
            public double Knocked => _p.Knocked;
        }

        readonly Dictionary<int, TugBotMem> _mem = new Dictionary<int, TugBotMem>();
        /// <summary>Generic filler bots (bots.gd FIRST_ID 800..), driven every tick by BotInput.</summary>
        public readonly List<int> Fillers = new List<int>();
        bool _filled;
        public int LabThrows;

        /// <summary>bots.gd FILL_TO.</summary>
        public const int FillTo = 4;

        TugBotMem Mem(int pid)
        {
            if (!_mem.TryGetValue(pid, out var m))
            {
                string name = Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "";
                _mem[pid] = m = new TugBotMem { Sk = BotRules.Skill(pid, name, null, Game.Rng) };
            }
            m.M.Seen = _clock;
            return m;
        }

        /// <summary>bot_brain.gd:59-62 driven: the bodies bots drive right now (asked for mem() in the last second).</summary>
        List<IPlayer> Driven(List<IPlayer> bodies)
        {
            var o = new List<IPlayer>();
            foreach (var b in bodies)
                if (b != null && _mem.TryGetValue(b.PeerId, out var m) && _clock - m.M.Seen < 1.0)
                    o.Add(b);
            return o;
        }

        /// <summary>A {"m", "b", "a"} input: no "a" = no aim (Aim zero), no camera.</summary>
        static InputFrame F(Vec2 m, int b, Vec3? a = null) => new InputFrame
        {
            Move = m,
            Held = (Buttons)b,
            Aim = a ?? Vec3.Zero,
            CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
        };

        InputFrame Steer(PlayerBody p, TugBotMem bm, Vec3 to, double arrive)
        {
            var (inp, unstuck) = BotRules.Steer(bm.M, new BotBody(p), to, _clock, Game.Rng, arrive);
            if (unstuck)
                Unstuck(p, UnstuckPoint(p));
            return F(inp.Move, (int)inp.Held);
        }

        static Vec3 Norm(Vec3 v) => v.Length() > 1e-6f ? Vec3.Normalize(v) : Vec3.Zero;
        static Vec2 Norm(Vec2 v) => v.Length() > 1e-6f ? Vec2.Normalize(v) : Vec2.Zero;

        double FlagX() => Rope.Valid(R.FlagIdx) ? Rope.Segs[R.FlagIdx].Position.X : 0.0;

        /// <summary>:1038-1090 bot_input.</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var ip) || !(ip is PlayerBody p) || !p.Valid || p.Team < 0)
                return F(Vec2.Zero, 0);
            var bm = Mem(pid);
            double sk = bm.Sk;
            float side = (float)R.Side(p.Team);
            if (S.Countdown > 0.0 || S.Pause > 0.0 || S.Winner >= 0)
            {
                bm.Job = "";
                return F(Vec2.Zero, 0);
            }
            var seg = HeldRope(p);
            var held = p.GrabTarget as EntityBase;
            // The skirmisher: the last bot of a crew of 2+ goes for a balloon every so often.
            var mates = TeamPlayers(p.Team);
            var mine = Driven(mates);
            bool skirm = mates.Count >= 2 && mine.Count > 0 && ReferenceEquals(mine[mine.Count - 1], p);
            if (double.IsNaN(bm.NextBalloon))
                bm.NextBalloon = _clock + Game.Rng.RandfRange(8.0, 16.0) + (1.0 - sk) * 10.0;
            if (skirm && bm.Job == "" && _clock > bm.NextBalloon && EnemyOnRope(p.Team) != null)
            {
                bm.Job = "balloon";
                bm.JobUntil = _clock + 9.0;
            }
            if (bm.Job == "balloon")
            {
                if (_clock > bm.JobUntil)
                {
                    bm.Job = "";
                    bm.NextBalloon = _clock + Game.Rng.RandfRange(10.0, 18.0) + (1.0 - sk) * 10.0;
                }
                else
                    return BotBalloon(p, bm, held);
            }
            // Not on the rope: walk to my spot beside it and reach for it.
            if (seg == null)
            {
                if (held != null)
                    return F(Vec2.Zero, 0);   // holding something else: drop it
                var spot = SpawnPoint(pid, SlotOf(p));
                float z = Math.Abs(p.Position.Z) > 0.2f ? Math.Sign(p.Position.Z) : 1f;
                if (Math.Abs(p.Position.X - spot.X) > 1.2f)
                    return Steer(p, bm, new Vec3(spot.X, 0, z * 1.0f), 0.5);
                return F(new Vec2(0, -z) * 0.8f, 2);   // step in, facing the rope, grab held
            }
            // On the rope: lean back, heave on the beat.
            int b = 2;
            long k = (long)Math.Floor((_clock + 1.0 / 60.0) / R.Beat + 0.5);
            if (bm.BeatK != k)
            {
                bm.BeatK = k;
                double sigma = GdMath.Lerp(0.12, 0.04, sk);
                bm.BeatAt = k * R.Beat + 0.03 + Game.Rng.Randfn(0.0, sigma);
                bm.BeatSkip = Game.Rng.Randf() < (1.0 - sk) * 0.2;
                bm.BeatDone = false;
            }
            double now = _clock + 1.0 / 60.0;
            if (!bm.BeatSkip && !bm.BeatDone && now >= bm.BeatAt)
            {
                bm.BeatDone = true;
                b |= 4;
            }
            // Tape it home when it's within reach of my stump and we're ahead.
            if (S.Tape[p.Team] == null && R.AnchorNear(p.Team, seg.Position, Stumps.Count) >= 0 && FlagX() * side > 0.5)
                b |= (int)BotRules.Press(bm.M, Buttons.Use, true);
            return F(new Vec2(side, 0) * 0.9f, b);
        }

        /// <summary>:1093-1097 _enemy_on_rope.</summary>
        IPlayer? EnemyOnRope(int t)
        {
            foreach (var q in TeamPlayers(1 - t))
                if (HeldRope(q) != null)
                    return q;
            return null;
        }

        /// <summary>:1100-1137 _bot_balloon.</summary>
        InputFrame BotBalloon(PlayerBody p, TugBotMem bm, EntityBase? held)
        {
            if (held != null && IsBalloon(held))
            {
                var tgt = EnemyOnRope(p.Team);
                if (tgt == null)
                {
                    bm.Job = "";
                    return F(Vec2.Zero, 2);
                }
                double d = Vec3.Distance(p.Position, tgt.Position);
                if (d > 7.0)
                {
                    var st = Steer(p, bm, tgt.Position, 6.0);
                    return F(st.Move, 2 | (int)st.Held);
                }
                p.ThrowAt(tgt.Position + BotRules.AimError(bm.Sk, Game.Rng, 2.5));
                LabThrows += 1;
                bm.Job = "";
                bm.NextBalloon = _clock + Game.Rng.RandfRange(10.0, 18.0) + (1.0 - bm.Sk) * 10.0;
                return F(Vec2.Zero, 0);
            }
            if (held != null)
                return F(Vec2.Zero, 0);   // let go of the rope first
            EntityBase? best = null;
            foreach (int id in BalloonsOf(p.Team))
                if (Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid && Grabbers(eb) == 0)
                    if (best == null || Vec3.Distance(eb.Position, p.Position) < Vec3.Distance(best.Position, p.Position))
                        best = eb;
            if (best == null)
            {
                bm.Job = "";
                return F(Vec2.Zero, 0);
            }
            var to = best.Position - p.Position;
            to.Y = 0f;
            if (to.Length() < 1.1f)
                return F(Norm(new Vec2(to.X, to.Z)) * 0.3f, 2, Norm(to));
            return Steer(p, bm, best.Position, 0.8);
        }

        // ------------------------------------------------------------------ generic filler (scripts/bots.gd)

        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box (and lab bots_off*).</summary>
        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>bots.gd fill: bodies right after the people at the match start, up to FILL_TO (or the minimum).</summary>
        void FillBots()
        {
            if (_filled)
                return;
            _filled = true;
            string lab = Lab;
            if (!BotsOn() || (lab != "" && !lab.StartsWith("bots_", StringComparison.Ordinal)))
                return;
            int want = Math.Min(Math.Max(FillTo, MetaTable.MinPlayers), MetaTable.MaxPlayers);
            int have = Players().Count;
            for (int k = 0; have < want; k++, have++)
            {
                int pid = 800 + k;
                while (Game.PlayersByPeer.ContainsKey(pid))
                    pid++;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var (name, col) = BotRules.Filler(k);
                d["peer"] = (long)pid;
                d["name"] = name;
                d["color"] = PlayerBody.ColorData(col);
                Fillers.Add(pid);
                var p = Gs.SpawnAt("player", SpawnPoint(pid, have), Quat.Identity, d);
                if (p is IPlayer ip)
                    OnPlayerSpawned(ip);
            }
        }

        void DriveBots()
        {
            if (!_filled && Players().Count > 0)
                FillBots();
            foreach (int pid in Fillers)
                if (Game.PlayersByPeer.ContainsKey(pid) && BotInput(pid, _clock) is InputFrame f)
                    Game.Inputs[pid] = f;
        }
    }
}
