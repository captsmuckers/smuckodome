using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.WorldButtons;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>
    /// P4-FF-08, firefighters.gd:1452-1618 the lab brain (_bot_input: hose your own fires, one more hose for every room
    /// that burns, stock up at the crate, lob at rooms that aren't burning yet, hose enemies at the fence) and
    /// :1621-1688 the networked / filler bot (bot_input: that brain with skill and cat duty). Plus the generic filler of
    /// scripts/bots.gd (FILL_TO 4, peers 800+), as Tape Bridge has it.
    /// </summary>
    public sealed partial class FirefightersMode
    {
        /// <summary>The brain dict (_bots[pid] / bot_brain.gd mem()).</summary>
        public sealed class FireBot
        {
            public readonly BotMemory M = new BotMemory();
            public PlayerBody? P;
            public double Sk = -1.0;
            public int K;
            public string State = "";
            public double T;
            public int TargetT = -1, TargetI = -1;
            public double AimErr, YawErr, ErrK = 1.0, Still, CatCd;
            public int Lb;
            public int FireRoom = -1;
            public bool Lab;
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

        readonly Dictionary<int, FireBot> _brains = new Dictionary<int, FireBot>();
        /// <summary>Generic filler bots (bots.gd FIRST_ID 800..), driven every tick by BotInput.</summary>
        public readonly List<int> Fillers = new List<int>();
        bool _filled;
        public const int FillTo = 4;
        public int LabCatTries;

        FireBot BotOf(int pid)
        {
            if (!_brains.TryGetValue(pid, out var m))
                _brains[pid] = m = new FireBot();
            return m;
        }

        /// <summary>bot_brain.gd mem(): the brain, with its skill, marked as driven now.</summary>
        FireBot Mem(int pid)
        {
            var m = BotOf(pid);
            if (m.Sk < 0.0)
            {
                string name = Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "";
                m.Sk = BotRules.Skill(pid, name, e?.Skill, Game.Rng);
            }
            m.M.Seen = S.T;
            return m;
        }

        /// <summary>bot_brain.gd:59-62 driven.</summary>
        List<IPlayer> Driven(List<IPlayer> bodies)
        {
            var o = new List<IPlayer>();
            foreach (var b in bodies)
                if (b != null && _brains.TryGetValue(b.PeerId, out var m) && !m.Lab && S.T - m.M.Seen < 1.0)
                    o.Add(b);
            return o;
        }

        static InputFrame In(Vec2 m, int b, Vec3? a = null) => new InputFrame
        {
            Move = m,
            Held = (Buttons)b,
            Aim = a ?? Vec3.Zero,
            CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
        };

        /// <summary>:1453-1454 _tap: press a button once (an edge).</summary>
        static int Tap(FireBot bot, int bit) => (bot.Lb & bit) != 0 ? 0 : bit;

        static Vec3 Norm(Vec3 v) => v.Length() > 1e-6f ? Vec3.Normalize(v) : Vec3.Zero;

        /// <summary>:1457-1544 _bot_input.</summary>
        InputFrame BrainInput(FireBot bot, double dt)
        {
            var p = bot.P!;
            int t = p.Team;
            float f = F(t);
            int pid = p.PeerId;
            bot.T += dt;
            WorldBtns.AimAt(pid, "");   // (set again below while it stocks up at the crate)
            if (p.GrabTarget != null)
                return In(Vec2.Zero, 0);   // grabbed something: let go
            if (p.Knocked > 0.0)
                return In(Vec2.Zero, 0);
            int worst = -1;
            double wf = 0.0;
            for (int i = 0; i < 6; i++)
                if (S.Fire[t][i] > wf)
                {
                    wf = S.Fire[t][i];
                    worst = i;
                }
            var h = HeldHose.TryGetValue(pid, out var hh) ? hh : null;
            long n = Ammo.Get(pid, 0);
            bool wantHose = worst >= 0 && Burning(t) > bot.K && (h != null || NearestHose(p, t) != null);
            if (h != null && wf < 0.3)
                foreach (var qi in Players())
                    if (qi is PlayerBody q && q.Team != t && q.Knocked <= 0.0 && Vec3.Distance(q.Position, p.Position) < 7.0f && (q.Position.Z - p.Position.Z) * f > 1.0f)
                        return In(Vec2.Zero, 4, HoseAim(p, q.Position));
            if (wantHose)
            {
                int fr = bot.FireRoom;
                if (fr < 0 || S.Fire[t][fr] <= 0.0)
                {
                    fr = worst;
                    bot.FireRoom = fr;
                }
                worst = fr;
                var target = R.Slot(t, worst);
                if (h == null)
                {
                    var hn = NearestHose(p, t);
                    if (hn == null)
                        return In(Vec2.Zero, 0);
                    var w = WalkTo(p, hn.Position, 0, 1.4);
                    if (FlatDist(p.Position, hn.Position) < 1.6)
                        w.Held = (Buttons)Tap(bot, 8);
                    return w;
                }
                var spot = new Vec3(Math.Clamp(target.X, -2.5f, 2.5f), p.Position.Y, (float)R.FrontZ(t) + f * (worst < 3 ? 3.2f : 5.0f));
                var to = spot - p.Position;
                to.Y = 0f;
                if (to.Length() > 0.8f)
                    return In(SteerAround(p.Position, to), 0, new Vec3(0, 0, -f));
                _hoseS[t] += dt;
                return In(Vec2.Zero, 4, HoseAim(p, target));
            }
            if (h != null)
                return In(Vec2.Zero, Tap(bot, 8));   // fires out: put the hose down
            // Throwing. Out of bottles: restock at the crate (fill up): walk up, aim at it, hold the button.
            if (n <= 0 || (bot.State == "stock" && n < AmmoMax))
            {
                bot.State = "stock";
                string key = "m|crate" + t;
                var w = WalkTo(p, R.CratePos(t) + new Vec3(0, 0, f * 1.4f), 0, 0.8);
                if (Vec3.Distance(WorldBtns.PosOf(key), p.Position) < WorldButtonRules.Reach - 0.3)
                {
                    WorldBtns.AimAt(pid, key);
                    if ((bot.Lb & 2) == 0)
                        WorldBtns.Press(pid, "m", "crate" + t);
                    w.Held = (Buttons)2;
                }
                return w;
            }
            if (bot.State != "aim")
            {
                bot.State = "aim";
                bot.T = 0.0;
                var cands = new List<int>();
                for (int i = 0; i < 6; i++)
                    if (S.Fire[1 - t][i] <= 0.0)
                        cands.Add(i);
                bot.TargetT = 1 - t;
                bot.TargetI = cands.Count > 0 ? cands[(int)(Game.Rng.Randi() % (uint)cands.Count)] : (int)(Game.Rng.Randi() % 6);
                bot.AimErr = Game.Rng.RandfRange(-0.06, 0.06) * bot.ErrK;
                bot.YawErr = Game.Rng.RandfRange(-0.08, 0.08) * bot.ErrK;
            }
            var tgt = R.Slot(bot.TargetT, bot.TargetI);
            var stand = new Vec3(Math.Clamp(tgt.X, -3.0f, 3.0f), p.Position.Y, -f * (bot.TargetI < 3 ? 1.2f : 2.5f));
            var go = stand - p.Position;
            go.Y = 0f;
            var a = Vec3.Transform(ThrowAim(p.Position, tgt), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)bot.YawErr));
            a.Y += (float)bot.AimErr;
            a = Vec3.Normalize(a);
            if (go.Length() > 0.7f && bot.T < 6.0)
                return In(SteerAround(p.Position, go), 0, a);
            bot.Still = p.Velocity.Length() < 0.8f ? bot.Still + dt : 0.0;
            if (bot.Still > 0.4 && _throwCd.Get(pid, 0.0) <= 0.0)
            {
                bot.Still = 0.0;
                bot.State = "thrown";
                return In(Vec2.Zero, Tap(bot, 4), a);
            }
            return In(Vec2.Zero, 0, a);
        }

        /// <summary>:1547-1553 _walk_to.</summary>
        InputFrame WalkTo(PlayerBody p, Vec3 pos, int bNear, double r)
        {
            var to = pos - p.Position;
            to.Y = 0f;
            var a = to.Length() > 0.05f ? Vec3.Normalize(to) : p.Facing;
            if (to.Length() < r)
                return In(new Vec2(to.X, to.Z) * 0.3f, bNear, a);
            return In(SteerAround(p.Position, to), 0, a);
        }

        /// <summary>:1557-1576 _steer: a walk direction that slides around the crates and hydrants.</summary>
        static Vec2 SteerAround(Vec3 pos, Vec3 dir)
        {
            dir.Y = 0f;
            var want = Norm(dir);
            var o = want;
            for (int t = 0; t < 2; t++)
            {
                Avoid(R.CratePos(t), 0.9f);
                foreach (double hx in R.HydrantX)
                    Avoid(new Vec3((float)hx, 0, -F(t) * (float)R.HydrantZ), 0.45f);
            }
            return new Vec2(o.X, o.Z);

            void Avoid(Vec3 at, float rad)
            {
                var off = pos - at;
                off.Y = 0f;
                float d = off.Length();
                float r = rad + 0.7f;
                if (d < r && d > 0.01f && Vec3.Dot(want, -off / d) > -0.2f && dir.Length() > d - 0.3f)
                {
                    var tang = new Vec3(-off.Z, 0, off.X) / d;
                    if (Vec3.Dot(tang, want) < 0f)
                        tang = -tang;
                    o = Norm(tang * 1.5f + off / d * (r - d) * 2.0f + want * 0.3f);
                }
            }
        }

        /// <summary>:1579-1589 _nearest_hose.</summary>
        PropBody? NearestHose(PlayerBody p, int t)
        {
            PropBody? best = null;
            float bd = 1e9f;
            var held = HeldHose.Values();
            foreach (var h in Hoses)
            {
                if (h == null || !h.Valid || TeamOfHose(h) != t || held.Contains(h))
                    continue;
                float d = Vec3.Distance(h.Position, p.Position);
                if (d < bd)
                {
                    bd = d;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>:1593-1607 _hose_aim: the camera pitch whose spray arc (from where the nozzle sits) passes closest.</summary>
        static Vec3 HoseAim(PlayerBody p, Vec3 target)
        {
            var flat = Norm(new Vec3(target.X - p.Position.X, 0, target.Z - p.Position.Z));
            var org = p.Position + flat * 0.55f + Vec3.UnitY * 0.1f;
            var rot = Facing(flat);
            double bestY = 0.0, bd = 1e9;
            for (int k = 0; k < 22; k++)
            {
                double ay = -0.4 + k * 0.05;
                double up = GdMath.Clamp(0.75 + ay * 1.6, 0.1, 1.8);
                foreach (var q in SprayPoints(org, rot, 16, 0.07, up))
                {
                    double d = Vec3.Distance(q, target);
                    if (d < bd)
                    {
                        bd = d;
                        bestY = ay;
                    }
                }
            }
            float kk = (float)Math.Sqrt(1.0 - bestY * bestY);
            return new Vec3(flat.X * kk, (float)bestY, flat.Z * kk);
        }

        /// <summary>:1348-1357 _throw_aim: the camera direction that lobs a molotov from `from` onto `to`.</summary>
        public static Vec3 ThrowAim(Vec3 from, Vec3 to)
        {
            var flat = new Vec3(to.X - from.X, 0, to.Z - from.Z);
            flat /= Math.Max(flat.Length(), 0.01f);
            var hand = R.HandPos(from, flat);
            double dist = new Vec2(to.X - hand.X, to.Z - hand.Z).Length();
            double tt = dist / R.ThrowFlat;
            double vy = (to.Y - hand.Y + 4.9 * tt * tt) / Math.Max(tt, 0.05);
            double ay = GdMath.Clamp((vy - R.ThrowUp) / R.ThrowAim, -0.95, 0.95);
            float k = (float)Math.Sqrt(1.0 - ay * ay);
            return new Vec3(flat.X * k, (float)ay, flat.Z * k);
        }

        // ------------------------------------------------------------------ networked / filler bots (:1621-1688)

        /// <summary>:1630-1645 bot_input.</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var ip) || !(ip is PlayerBody p) || !p.Valid || p.Team < 0 || IsOver())
                return null;
            var bot = Mem(pid);
            if (bot.P == null)
                bot.ErrK = GdMath.Lerp(1.7, 0.6, bot.Sk);
            bot.P = p;
            var mine = TeamPlayers(p.Team);
            bot.K = Math.Max(0, mine.IndexOf(p));
            var inp = BotCat(p, bot) ?? BrainInput(bot, GameSession.Dt);
            bot.Lb = (int)inp.Held;
            return inp;
        }

        /// <summary>:1648-1687 _bot_cat: carry a landed cat on our side to the basket and lob it in (one runner a team).</summary>
        InputFrame? BotCat(PlayerBody p, FireBot bot)
        {
            int t = p.Team;
            float f = F(t);
            var held = p.GrabTarget;
            if (held != null && Cats.ContainsKey(held.Eid))
            {
                var stand = new Vec3(Basket.X + 1.2f, 0, -f * 1.2f);
                if (FlatDist(p.Position, stand) > 0.8)
                {
                    var st = BrainSteer(p, bot, stand, 0.6);
                    return In(st.M, 2 | st.B);
                }
                p.ThrowAt(Basket + new Vec3(0, 0.2f, 0));
                LabCatTries += 1;
                bot.CatCd = S.T + 20.0;
                return In(Vec2.Zero, 0);
            }
            if (HeldHose.Has(p.PeerId) || held != null)
                return null;
            var mine = Driven(TeamPlayers(t));
            if (mine.Count == 0 || !ReferenceEquals(mine[mine.Count - 1], p) || bot.Sk < 0.45 || S.T < bot.CatCd)
                return null;
            PropBody? best = null;
            double bd = 1e9;
            foreach (var kv in Cats)
            {
                if (!Game.Entities.TryGetValue(kv.Key, out var ce) || !(ce is PropBody c) || !c.Valid || !kv.Value.Landed || Grabbers(c) > 0)
                    continue;
                if (c.Position.Z * f > -0.5f)
                    continue;
                double d = FlatDist(c.Position, p.Position);
                if (d < bd)
                {
                    bd = d;
                    best = c;
                }
            }
            if (best == null)
                return null;
            var to = best.Position - p.Position;
            to.Y = 0f;
            if (to.Length() < 1.2f)
                return In(Vec2.Normalize(new Vec2(to.X, to.Z)) * 0.3f, 2, Norm(Norm(to) + new Vec3(0, -0.4f, 0)));
            var st2 = BrainSteer(p, bot, best.Position, 0.9);
            return In(st2.M, st2.B);
        }

        (Vec2 M, int B) BrainSteer(PlayerBody p, FireBot bm, Vec3 to, double arrive)
        {
            var (inp, unstuck) = BotRules.Steer(bm.M, new BotBody(p), to, S.T, Game.Rng, arrive);
            if (unstuck)
                Unstuck(p, UnstuckPoint(p));
            return (inp.Move, (int)inp.Held);
        }

        // ------------------------------------------------------------------ the generic filler (scripts/bots.gd)

        public bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>bots.gd fill: up to FILL_TO bodies with filler bots (peers 800+), once per match.</summary>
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
                var (name, _) = BotRules.Filler(k);
                d["peer"] = (long)pid;
                d["name"] = name;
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
                if (Game.PlayersByPeer.ContainsKey(pid) && BotInput(pid, S.T) is InputFrame f)
                    Game.Inputs[pid] = f;
        }
    }
}
