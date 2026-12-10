using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B1 (P4-CC-07): the animal kit: an animal's filtered move and buttons, when it may attack, the pull
    /// back to the ring's middle, and who can be hit in the Pen (animal players and Pete; Pete is a
    /// <see cref="CcProp"/>, so these take <see cref="CcThing"/>).</summary>
    public static partial class CourtRules
    {
        static bool Busy(CcPlayer st) => !st.InPen || st.MudT > 0.0 || st.LaunchT > 0.0 || st.RootT > 0.0 || st.Shell;

        /// <summary>game.gd:1365-1386 _animal_move: the stick an animal's body gets (charges and dashes steer
        /// themselves, dizzy mirrors left and right, wind-up and slime slow you).</summary>
        public static Vector2 AnimalMove(CcBody p, CcPlayer st, Vector2 m)
        {
            if (Busy(st))
                return Vector2.Zero;
            if (st.ChargeT > 0.0)
            {
                Vector3 cd = st.ChargeDir;
                return new Vector2(cd.X, cd.Z) * (float)st.ChargeV / (float)BaseSpeed;
            }
            if (st.DashT > 0.0)
            {
                Vector3 dd = st.DashDir;
                return new Vector2(dd.X, dd.Z) * (float)DashV / (float)BaseSpeed;
            }
            double k = StatsOf(st).Speed / BaseSpeed;
            if (st.DizzyT > 0.0)
            {
                var f = new Vector2(p.AimFlat.X, p.AimFlat.Z);
                f = f.LengthGd() > 0.1 ? f.Normalized() : new Vector2(0, -1);
                m = (float)(2.0 * m.Dot(f)) * f - m;   // left and right swap
                k *= 0.7;
            }
            if (st.Wind > 0.0)
                k *= 0.3;
            Vector2 o = m.LimitLength(1.0) * (float)k;
            if (st.SlimeT > 0.0)
            {
                Vector2 hv = new Vector2(p.Vel.X, p.Vel.Z) / (float)BaseSpeed;
                o = o.Lerp(hv, 0.8);   // slime: you slide, you barely steer
            }
            return o;
        }

        /// <summary>game.gd:1389-1394 _animal_buttons: only {jump}, and not while busy (snails never jump).</summary>
        public static int AnimalButtons(CcPlayer st, int b)
        {
            if (Busy(st))
                return 0;
            if (st.ChargeT > 0.0 || st.DashT > 0.0 || st.Kind == 4)
                return 0;
            return b & 1;
        }

        /// <summary>game.gd:1397-1400 _grounded: the engine's short ray down (CcBody.Grounded).</summary>
        public static bool Grounded(CcBody p) => p.Grounded;

        /// <summary>game.gd:1608-1609 _attacks_allowed.</summary>
        public static bool AttacksAllowed(CcPlayer st) => st.RootT <= 0.0 && st.MudT <= 0.0 && st.LaunchT <= 0.0;

        /// <summary>game.gd:1613-1616 _home_pull: a pull back toward the middle of the ring.</summary>
        public static Vector3 HomePull(CcThing p, double spd)
        {
            Vector3 to = Pen - p.Pos;
            to.Y = 0.0f;
            return to.LengthGd() > 0.3 ? to.Normalized() * (float)spd : Vector3.Zero;
        }

        /// <summary>game.gd:1622-1631 _fighters: animal players in the Pen (not in the mud or a tube) and Pete.</summary>
        public static List<CcThing> Fighters(CcCtx c)
        {
            var o = new List<CcThing>();
            foreach (var p in Players(c.R))
            {
                var st = Ensure(c.S, p.Pid);
                if (st.Form != 0 && st.InPen && st.MudT <= 0.0 && st.LaunchT <= 0.0)
                    o.Add(p);
            }
            if (c.S.Pete != null && (c.S.PeteSt?.MudT ?? 0.0) <= 0.0)
                o.Add(c.S.Pete);
            return o;
        }

        /// <summary>game.gd:1634-1637 _team_of_body: Pete and anything else -1.</summary>
        public static int TeamOfBody(CcCtx c, CcThing? b)
        {
            if (b != null && b == c.S.Pete)
                return -1;
            return b is CcBody p ? p.Team : -1;
        }

        /// <summary>game.gd:1640-1641 _bpos.</summary>
        public static Vector3 BPos(CcThing b) => b.Pos;

        /// <summary>game.gd:1644-1650 _enemies.</summary>
        public static List<CcThing> Enemies(CcCtx c, CcThing p)
        {
            int t = TeamOfBody(c, p);
            var o = new List<CcThing>();
            foreach (var e in Fighters(c))
                if (e != p && (TeamOfBody(c, e) != t || t < 0))
                    o.Add(e);
            return o;
        }

        /// <summary>game.gd:1653-1661 _nearest_enemy.</summary>
        public static CcThing? NearestEnemy(CcCtx c, CcThing p, double maxD)
        {
            CcThing? best = null;
            double bd = maxD;
            foreach (var e in Enemies(c, p))
            {
                double d = BPos(e).DistanceTo(p.Pos);
                if (d < bd)
                {
                    bd = d;
                    best = e;
                }
            }
            return best;
        }

        static bool InCone(CcThing p, CcThing e, double reach, Vector3 dir, double cone)
        {
            Vector3 to = BPos(e) - p.Pos;
            if (Math.Abs(to.Y) > 1.2)
                return false;
            to.Y = 0.0f;
            return to.LengthGd() < reach + AnimalR && (to.LengthGd() < 0.3 || dir.AngleTo(to.Normalized()) < GdMath.DegToRad(cone));
        }

        /// <summary>game.gd:1665-1674 _contact: the first enemy touching the front of p (charges and dashes).</summary>
        public static CcThing? Contact(CcCtx c, CcThing p, double reach, Vector3 dir)
        {
            foreach (var e in Enemies(c, p))
                if (InCone(p, e, reach, dir, 75.0))
                    return e;
            return null;
        }

        /// <summary>game.gd:1677-1686 _in_front.</summary>
        public static List<CcThing> InFront(CcCtx c, CcThing p, double reach, Vector3 dir, double cone)
        {
            var o = new List<CcThing>();
            foreach (var e in Enemies(c, p))
                if (InCone(p, e, reach, dir, cone))
                    o.Add(e);
            return o;
        }

        /// <summary>game.gd:1690-1695 _near: everybody (any team) near p, except p.</summary>
        public static List<CcThing> Near(CcCtx c, CcThing p, double r)
        {
            var o = new List<CcThing>();
            foreach (var e in Fighters(c))
                if (e != p && BPos(e).DistanceTo(p.Pos) < r + AnimalR)
                    o.Add(e);
            return o;
        }
    }
}
