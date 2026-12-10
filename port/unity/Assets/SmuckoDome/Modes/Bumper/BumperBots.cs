using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using Ball = SmuckoDome.Core.Modes.Bumper.BumperBall;
using Floor = SmuckoDome.Core.Modes.Bumper.BumperFloor;
using M = SmuckoDome.Core.Modes.Bumper.BumperMatch;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Bumper
{
    /// <summary>
    /// games/bumper/game.gd:1184-1270 bot_input, _bot_spectator and _bots_tick, kept in one class so it can move to Core
    /// as P4-BUM-04 (BumperBots.cs) later: everything it reads comes from the mode's state and a few positions.
    /// </summary>
    public sealed class BumperBots
    {
        readonly BumperMode _m;
        public BumperBots(BumperMode m) => _m = m;

        static InputFrame In(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Raw = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        static double Wrap(double v, double lo, double hi)
        {
            double r = hi - lo;
            return v - r * Math.Floor((v - lo) / r);
        }

        /// <summary>game.gd:1186-1235 bot_input: roll at the nearest ball (a bit behind it, to push it outward), back off
        /// the edge, dash when close, brace at the edge, hop the sprinkler.</summary>
        public InputFrame? BotInput(int pid, double t)
        {
            var g = _m.Game;
            if (!g.PlayersByPeer.TryGetValue(pid, out var p) || p == null)
                return null;
            var v = _m.BallOf(pid);
            if (v == null)
                return Spectator((PlayerBody)p, t);
            var me = v.Position;
            var lp = _m.Local(me);
            double inside = M.Inside(_m.S, lp);
            VehicleBody? target = null;
            double bd = 1e9;
            foreach (var o in _m.AliveBalls())
            {
                if (o == v)
                    continue;
                double d = Vec3.Distance(o.Position, me);
                if (d < bd)
                {
                    bd = d;
                    target = o;
                }
            }
            var want = Vec3.Zero;
            if (target != null)
            {
                want = target.Position - me;
                var tc = target.Position - _m.Center;
                var tcf = new Vec3(tc.X, 0, tc.Z);
                if (tcf.LengthSquared() > 1e-8f)
                    want += Vec3.Normalize(tcf) * 0.6f;
            }
            var toC = _m.Center - me;
            toC.Y = 0;
            double danger = GdMath.Clamp((2.2 - inside) / 2.2, 0.0, 1.0);
            var wf = new Vec3(want.X, 0, want.Z);
            var dirv = (wf.LengthSquared() > 1e-8f ? Vec3.Normalize(wf) : Vec3.Zero) * (float)(1.0 - danger)
                + (toC.LengthSquared() > 1e-8f ? Vec3.Normalize(toC) : Vec3.Zero) * (float)(danger * 1.6);
            dirv += new Vec3((float)Math.Sin(t * 0.7 + pid), 0, (float)Math.Cos(t * 0.9 + pid * 1.3)) * 0.25f;
            var m = new Vec2(dirv.X, dirv.Z).LimitLength(1.0);
            int b = 0;
            double r = GdMath.FMod(t * 1.37 + pid * 0.31, 1.0);
            if (target != null && bd < 3.4 && danger < 0.5 && r < 0.12)
                b |= 4;
            if (danger > 0.6 && r > 0.8)
                b |= 2;   // brace at the edge
            if (_m.S.SprOn && _m.Ent(_m.S.Sprinkler) != null)   // hop the sprinkler
            {
                double rr = new Vec2(lp.X, lp.Z).Length();
                if (rr < 5.0 + 0.6)
                {
                    double myA = Math.Atan2(-lp.Z, lp.X);
                    double diff = Wrap(myA - _m.S.SprAng, -Math.PI, Math.PI);
                    double ahead = Math.Abs(Wrap(diff, -Math.PI * 0.5, Math.PI * 0.5));
                    if (ahead < 0.45)
                        b |= 1;
                }
            }
            if (GdMath.FMod(t + pid * 0.7, 6.0) < 0.05)
                b |= 1;
            return In(m, new Vec3(m.X, 0, m.Y), b);
        }

        /// <summary>game.gd:1238-1255 _bot_spectator: off the arena, fetch a pie from the nearest table and throw it at a ball.</summary>
        InputFrame? Spectator(PlayerBody p, double t)
        {
            var tables = _m.S.Tables;
            if (tables.Count == 0)
                return null;
            var holding = p.GrabTarget;
            if (holding == null)
            {
                var best = tables[0];
                foreach (var tp in tables)
                    if (Vec3.Distance(tp, p.Position) < Vec3.Distance(best, p.Position))
                        best = tp;
                var to = best - p.Position;
                var mm = new Vec2(to.X, to.Z).LimitLength(1.0);
                return In(mm, new Vec3(mm.X, 0, mm.Y), new Vec2(to.X, to.Z).Length() < 1.6 && GdMath.FMod(t, 1.0) < 0.6 ? 2 : 0);
            }
            var balls = _m.AliveBalls();
            if (balls.Count == 0)
                return In(Vec2.Zero, Vec3.Zero, 2);
            var tgt = balls[p.PeerId % balls.Count].Position;
            var to2 = tgt - p.Position;
            var aim = Vec3.Normalize(Vec3.Normalize(new Vec3(to2.X, 0, to2.Z)) + Vec3.UnitY * 0.35f);
            return In(Vec2.Zero, aim, 2 | (GdMath.FMod(t + p.PeerId, 1.5) < 0.1 ? 4 : 0));
        }

        /// <summary>game.gd:1258-1268 _bots_tick.</summary>
        public void Tick()
        {
            string lab = _m.Lab;
            var g = _m.Game;
            foreach (int pid in _m.MyBots)
            {
                if (lab == "bumper_knock" || lab == "bumper_pies")
                    continue;
                if (lab == "bumper_overtime")
                    g.Inputs[pid] = In(Vec2.Zero, Vec3.Zero, 0);
                else if (BotInput(pid, _m.Bt) is InputFrame f)
                    g.Inputs[pid] = f;
            }
            if (lab == "bumper_pool" || lab == "bumper_tramp" || lab == "bumper_deck" || lab == "bumper_stages" || lab == "bumper_big")
            {
                if (BotInput(1, _m.Bt) is InputFrame hf)
                    g.Inputs[1] = hf;
            }
            else if (lab == "bumper_overtime")
                g.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
        }
    }
}
