using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>
    /// games/critter_court/game.gd, the pure core (the cover generator is Core/CritterCourt): court sizes, sides, the
    /// launch tube, team spawns, aiming (aim_dir with its assist, lob_dir), the launcher's ammo (_give_rocket,
    /// _refill_q), the Pen's shrinking ring, the player-state bits sent to clients (_pack / _unpack), the humans
    /// count, the win check and the winner on the clock.
    /// The rest of the rules (P4-CC-02..12) are the other CourtRules.*.cs files; the engine side (filler bots' spawns,
    /// cover props, the client, labs) is Unity (P4-CC-13..24).
    /// </summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:92-96 court sizes: half extents, golden rockets, Pen radius.</summary>
        public static readonly CcSize[] Sizes =
        {
            new CcSize(9.0, 7.0, 2, 4.0),
            new CcSize(12.0, 9.0, 4, 5.0),
            new CcSize(15.0, 11.0, 6, 6.0),
        };
        /// <summary>game.gd:130</summary>
        public static readonly Vector3 Pen = new Vector3(0, 0, -20.0f);
        /// <summary>game.gd:477 filler bot names.</summary>
        public static readonly string[] BotNames = { "Biff", "Moxie", "Tater", "Pickles", "Noodle", "Waffles", "Gizmo", "Pudding", "Sprout", "Bean", "Clover", "Dumpling" };
        /// <summary>game.gd:97 the court's sideline next to the Pen (the same for every size)</summary>
        public const double EdgeZ = -11.0;
        /// <summary>game.gd:102 rocket speed (m/s)</summary>
        public const double RSpeed = 17.0;
        /// <summary>game.gd:103 light gravity on rockets</summary>
        public const double RG = 3.0;
        /// <summary>game.gd:104 a rocket fizzles after this long</summary>
        public const double RLife = 4.0;
        /// <summary>game.gd:105 rocket-body hit radius against a player's capsule axis</summary>
        public const double RRad = 0.5;
        /// <summary>game.gd:106 the default camera pitch (-24) fires almost level; look up to lob</summary>
        public const double ElevBias = 20.0;
        /// <summary>game.gd:107 soft aim assist cone...</summary>
        public const double AssistDeg = 5.0;
        /// <summary>game.gd:108 ...and range</summary>
        public const double AssistRange = 25.0;
        /// <summary>game.gd:109 after each shot</summary>
        public const double Reload = 0.9;
        /// <summary>game.gd:110 rockets carried besides the one in the tube</summary>
        public const int CarryMax = 3;
        /// <summary>game.gd:111 the launcher holds this many (the card says 4)</summary>
        public const int Mag = 1 + CarryMax;
        /// <summary>game.gd:112 below MAG, one rocket comes back every this many seconds, by itself (the card says 2 s)</summary>
        public const double RefillT = 2.0;
        /// <summary>game.gd:113 rockets at GO and after a comeback (the widget shows the rest refilling)</summary>
        public const int StartAmmo = 2;
        /// <summary>game.gd:114 a team with fewer humans refills this much faster</summary>
        public const double BehindK = 1.5;
        /// <summary>game.gd:115 inner blast: turns you into an animal</summary>
        public const double Inner = 1.0;
        /// <summary>game.gd:116 outer splash: shove + knockdown</summary>
        public const double Outer = 3.0;
        /// <summary>game.gd:117 max splash shove (m/s)</summary>
        public const double SplashV = 9.0;
        /// <summary>game.gd:118 your own rocket's push (rocket jump)</summary>
        public const double JumpV = 7.5;
        /// <summary>game.gd:119 golden rockets: splash x this</summary>
        public const double GoldK = 1.6;
        /// <summary>game.gd:120 golden rockets lie this far from the net on each side</summary>
        public const double GoldX = 2.6;
        /// <summary>game.gd:121 press {grab} this close before impact to catch</summary>
        public const double CatchWin = 0.3;
        /// <summary>game.gd:122 ...with the rocket coming from within this angle of where you face</summary>
        public const double CatchAng = 60.0;
        /// <summary>game.gd:123</summary>
        public const double DiveCd = 1.4;
        /// <summary>game.gd:124 divers lie low this long</summary>
        public const double DiveLow = 0.55;
        /// <summary>game.gd:125 landing protection after a comeback</summary>
        public const double Protect = 1.5;
        /// <summary>game.gd:126 protection from GO (counts down in play only): no opening-volley wipe of a small team</summary>
        public const double StartProt = 2.0;
        /// <summary>game.gd:127 the transformation beat (poof, roulette, carrier)</summary>
        public const double Beat = 1.2;
        /// <summary>game.gd:131 platform top</summary>
        public const double PenY = 1.4;
        /// <summary>game.gd:132</summary>
        public const double MudR = 9.5;
        /// <summary>game.gd:133</summary>
        public const double RoundTime = 75.0;
        /// <summary>game.gd:134 a dead-even buzzer: NEXT HIT WINS for this long, then a draw</summary>
        public const double OtT = 20.0;
        /// <summary>game.gd:135 the ring loses 1 m of radius at 20 s...</summary>
        public const double ShrinkAt = 20.0;
        /// <summary>game.gd:136 ...and every 12 s after that</summary>
        public const double ShrinkEvery = 12.0;
        /// <summary>game.gd:137 (a pedestal for one: two animals can't both stay on it)</summary>
        public const double PenMin = 0.6;
        /// <summary>game.gd:138 in the mud this long, then back up your team's ladder</summary>
        public const double MudT = 2.5;
        /// <summary>game.gd:139 the last enemy to shove you within this long gets the ring-out</summary>
        public const double CreditT = 4.0;
        /// <summary>game.gd:140 DENIED: no comeback for this long</summary>
        public const double DenyT = 8.0;
        /// <summary>game.gd:141 in the launch tube before it fires</summary>
        public const double TubeT = 1.5;
        /// <summary>game.gd:142 the flight back to the court</summary>
        public const double FlyT = 1.7;
        /// <summary>game.gd:143 alone in the Pen this long: Pete the Possum waddles in (the arrow marks him)</summary>
        public const double AloneT = 3.0;
        /// <summary>game.gd:144</summary>
        public const int PeteId = -2;
        /// <summary>game.gd:145</summary>
        public const double PeteShove = 4.5;
        /// <summary>game.gd:146 the balance lab's ring radius</summary>
        public const double BalR = 5.0;
        /// <summary>game.gd:147 no ring-out in the Pen for this long...</summary>
        public const double StaleT = 10.0;
        /// <summary>game.gd:148 ...and the ring's shrink clock runs this much faster</summary>
        public const double StaleRate = 4.0;
        /// <summary>game.gd:149 past the ring's edge this long (hovering, clinging) counts as a ring-out</summary>
        public const double OutT = 1.3;
        /// <summary>game.gd:150 every animal shove x this (the one knob for how far everything flies)</summary>
        public const double ShoveK = 1.2;
        /// <summary>game.gd:153 player.gd's walking speed (animal speeds scale the stick from it)</summary>
        public const double BaseSpeed = 5.5;
        /// <summary>game.gd:154 animal capsule</summary>
        public const double AnimalR = 0.42;
        /// <summary>game.gd:155</summary>
        public const double AnimalH = 1.0;
        /// <summary>game.gd:156 bee sting dash</summary>
        public const double DashV = 14.0;
        /// <summary>game.gd:157</summary>
        public const double DashT = 0.36;
        /// <summary>game.gd:158</summary>
        public const double BeeV = 7.5;
        /// <summary>game.gd:159</summary>
        public const double HoverT = 1.2;
        /// <summary>game.gd:160 skunk</summary>
        public const double CloudT = 3.0;
        /// <summary>game.gd:161</summary>
        public const double CloudR = 1.25;
        /// <summary>game.gd:162</summary>
        public const double DizzyT = 4.0;
        /// <summary>game.gd:163 chicken</summary>
        public const double PeckGap = 0.15;
        /// <summary>game.gd:164</summary>
        public const double PeckR = 1.2;
        /// <summary>game.gd:165</summary>
        public const double PeckV = 1.6;
        /// <summary>game.gd:166</summary>
        public const double PeckLast = 2.6;
        /// <summary>game.gd:167</summary>
        public const double FlapV = 3.6;
        /// <summary>game.gd:168</summary>
        public const int Flaps = 2;
        /// <summary>game.gd:169 goat</summary>
        public const double ChargeT = 0.55;
        /// <summary>game.gd:170</summary>
        public const double GoatV = 12.0;
        /// <summary>game.gd:171 snail</summary>
        public const double ShellMax = 2.0;
        /// <summary>game.gd:172</summary>
        public const double ShellPop = 3.0;
        /// <summary>game.gd:173</summary>
        public const double ShellBounce = 1.0;
        /// <summary>game.gd:174</summary>
        public const double SlimeT = 4.0;
        /// <summary>game.gd:175 spider</summary>
        public const double WebV = 12.0;
        /// <summary>game.gd:176</summary>
        public const double WebRange = 6.5;
        /// <summary>game.gd:177</summary>
        public const double WebRoot = 0.7;
        /// <summary>game.gd:178</summary>
        public const double YankV = 3.0;
        /// <summary>game.gd:179</summary>
        public const double ClingT = 1.0;
        /// <summary>game.gd:180 pig</summary>
        public const double FlopDrop = 12.0;
        /// <summary>game.gd:181</summary>
        public const double PigShove = 3.5;
        /// <summary>game.gd:182</summary>
        public const double WaveR = 3.0;
        /// <summary>game.gd:183</summary>
        public const double WaveV = 6.0;
        /// <summary>game.gd:184 dung beetle</summary>
        public const double BallR = 0.55;
        /// <summary>game.gd:185</summary>
        public const double BallMass = 25.0;
        /// <summary>game.gd:186</summary>
        public const double BallKick = 10.5;
        /// <summary>game.gd:187</summary>
        public const double BallBack = 3.0;
        /// <summary>game.gd:188</summary>
        public const double BallHitMax = 11.0;
        /// <summary>game.gd:189</summary>
        public const double HornV = 7.0;
        /// <summary>game.gd:190</summary>
        public const double SkunkPush = 6.0;

        // ------------------------------------------------------------ the court

        /// <summary>game.gd:271 size_of.</summary>
        public static CcSize SizeOf(int i) => Sizes[(int)GdMath.ClampI(i, 0, Sizes.Length - 1)];

        /// <summary>game.gd:275 court_cz: the court's centre z.</summary>
        public static double CourtCz(int i) => EdgeZ + SizeOf(i).Hz;

        /// <summary>game.gd:279 side: RED = -x, BLUE = +x.</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>game.gd:283-286 _size_for: the court for n players.</summary>
        public static int SizeFor(int n)
        {
            if (n <= 4)
                return 0;
            return n <= 8 ? 1 : 2;
        }

        /// <summary>game.gd:461 tube_point: team t's launch tube by the Pen.</summary>
        public static Vector3 TubePoint(int t) => Pen + new Vector3((float)(Side(t) * 7.4), 0, 4.0f);

        /// <summary>game.gd:480-488 _team_goal: players per team the filler bots fill to (labs bigger).</summary>
        public static int TeamGoal(string lab)
        {
            switch (lab)
            {
                case "critter_match": return 6;
                case "critter_match_3": return 3;
                case "critter_match_16": return 8;
            }
            return 2;
        }

        /// <summary>game.gd:582 home_dir: the camera starts turned toward the net.</summary>
        public static Vector3 HomeDir(int team) => new Vector3((float)-Side(team), 0, 0);

        /// <summary>game.gd:3659 _hdist.</summary>
        public static double HDist(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        // ------------------------------------------------------------ teams

        /// <summary>mode.gd:623-631 team_of (a newcomer is put on the smaller team).</summary>
        public static int TeamOf(CcRoster r, int pid)
        {
            if (!r.Teams.Has(pid) && r.TeamPlan.TryGetValue(pid, out int plan))
                r.Teams[pid] = plan;
            if (!r.Teams.Has(pid))
            {
                int n0 = 0, n1 = 0;
                foreach (var kv in r.Teams)
                {
                    if (kv.Value == 0)
                        n0++;
                    else
                        n1++;
                }
                r.Teams[pid] = n0 <= n1 ? 0 : 1;
            }
            return r.Teams[pid];
        }

        /// <summary>mode.gd:520-525 team_ids.</summary>
        public static List<int> TeamIds(CcRoster r, int t)
        {
            var o = new List<int>();
            foreach (var kv in r.Teams)
                if (kv.Value == t && r.Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>mode.gd:651-656 team_players.</summary>
        public static List<CcBody> TeamPlayers(CcRoster r, int t)
        {
            var o = new List<CcBody>();
            foreach (var kv in r.Bodies)
                if (r.Teams.Get(kv.Key, -1) == t)
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:567-579 round_spawn: spread along the team's back line (two staggered rows for big teams).</summary>
        public static Vector3 RoundSpawn(CcState s, CcRoster r, int pid, int i, GodotGlobalRandom g)
        {
            int t = TeamOf(r, pid);
            var sz = SizeOf(s.SizeI);
            double hz = sz.Hz;
            var ids = TeamIds(r, t);
            int n = Math.Max(ids.Count, 1);
            int k = ids.IndexOf(pid);
            if (k < 0)
                k = i % n;
            double z = CourtCz(s.SizeI) + ((k + 0.5) / n * 2.0 - 1.0) * (hz - 1.5);
            double row = n <= 6 ? 0.0 : (k % 2 == 0 ? 1.5 : -1.5);   // big teams: two staggered rows
            return new Vector3((float)(Side(t) * (sz.Hx * 0.55 + row + g.RandfRange(-0.6, 0.6))), 1.0f, (float)z);
        }

        /// <summary>game.gd:598-602 _ensure: a player's state, made fresh on first use.</summary>
        public static CcPlayer Ensure(CcState s, int pid)
        {
            if (!s.Ps.Has(pid))
                s.Ps[pid] = new CcPlayer();
            return s.Ps[pid];
        }

        /// <summary>game.gd:791-797 humans_of: team t's players still human.</summary>
        public static int HumansOf(CcState s, CcRoster r, int t)
        {
            int n = 0;
            foreach (var p in TeamPlayers(r, t))
                if (Ensure(s, p.Pid).Form == 0)
                    n += 1;
            return n;
        }

        /// <summary>game.gd:800-818 _check_win: a team with nobody human left loses (both: a draw); the last human
        /// gets called out.</summary>
        public static void CheckWin(CcState s, CcRoster r, CcEvents ev) => CheckWin(s, r, ev, ev.End);

        /// <summary>_check_win with the round's end_round (the round flow passes <see cref="EndRound"/>).</summary>
        public static void CheckWin(CcState s, CcRoster r, CcEvents ev, Action<List<int>> endRound)
        {
            int[] h = { HumansOf(s, r, 0), HumansOf(s, r, 1) };
            int[] n = { TeamPlayers(r, 0).Count, TeamPlayers(r, 1).Count };
            if (n[0] == 0 || n[1] == 0)
                return;
            for (int t = 0; t < 2; t++)
            {
                if (h[t] == 1 && !s.LastHumanCalled[t] && n[t] > 1)
                {
                    s.LastHumanCalled[t] = true;
                    foreach (var p in TeamPlayers(r, t))
                        if (Ensure(s, p.Pid).Form == 0)
                            ev.Say(GdFormat.F("LAST ONE: %s", p.PName), true);
                }
                else if (h[t] > 1)
                {
                    s.LastHumanCalled[t] = false;
                }
            }
            if (h[0] == 0 && h[1] == 0)
                endRound(new List<int>());
            else if (h[0] == 0)
                endRound(TeamIds(r, 1));
            else if (h[1] == 0)
                endRound(TeamIds(r, 0));
        }

        /// <summary>game.gd:821-827 timeout_winners: more humans, then more animals made; else nobody.</summary>
        public static List<int> TimeoutWinners(CcState s, CcRoster r)
        {
            int h0 = HumansOf(s, r, 0), h1 = HumansOf(s, r, 1);
            if (h0 != h1)
                return TeamIds(r, h0 > h1 ? 0 : 1);
            if (s.Turned[0] != s.Turned[1])
                return TeamIds(r, s.Turned[0] > s.Turned[1] ? 0 : 1);
            return new List<int>();
        }

        // ------------------------------------------------------------ the launcher

        /// <summary>game.gd:930 _refill_q: the refill progress in 16 steps (for the widget).</summary>
        public static int RefillQ(double refill) => (int)GdMath.ClampI((long)(refill / RefillT * 15.0), 0, 15);

        /// <summary>game.gd:934-946 _give_rocket: one rocket into the tube, else the rack; false if full.</summary>
        public static bool GiveRocket(CcPlayer st)
        {
            if (st.Tube == 0 && st.Reload <= 0.0)
            {
                st.Tube = 1;
            }
            else if (st.Spare < CarryMax)
            {
                st.Spare = st.Spare + 1;
            }
            else if (st.Tube == 0)
            {
                st.Spare = st.Spare - 1;
                st.Tube = 1;
                st.Spare = st.Spare + 1;
            }
            else
            {
                return false;
            }
            return true;
        }

        /// <summary>game.gd:976-1003 aim_dir: where a rocket goes for this aim: the camera's pitch plus ELEV_BIAS; near
        /// level, a soft assist lobs onto the closest enemy in a small cone. <paramref name="cands"/> = (position,
        /// team).</summary>
        public static Vector3 AimDir(Vector3 origin, Vector3 aim, int myTeam, IReadOnlyList<(Vector3 Pos, int Team)> cands)
        {
            var flat = new Vector3(aim.X, 0, aim.Z);
            if (flat.LengthGd() < 0.05)
                flat = new Vector3(0, 0, -1);
            flat = flat.Normalized();
            double pitch = Math.Asin(GdMath.Clamp(aim.Y, -1.0, 1.0));
            double elev = GdMath.Clamp(pitch + GdMath.DegToRad(ElevBias), GdMath.DegToRad(-85.0), GdMath.DegToRad(55.0));
            if (elev > GdMath.DegToRad(-10.0) && elev < GdMath.DegToRad(22.0))
            {
                Vector3? best = null;
                double ba = GdMath.DegToRad(AssistDeg);
                foreach (var c in cands)
                {
                    if (c.Team == myTeam)
                        continue;
                    Vector3 to = c.Pos + GdVec.Up * 0.1f - origin;
                    var tf = new Vector3(to.X, 0, to.Z);
                    double d = tf.LengthGd();
                    if (d < 1.0 || d > AssistRange)
                        continue;
                    double ang = flat.AngleTo(tf / (float)d);
                    if (ang < ba)
                    {
                        ba = ang;
                        best = to;
                    }
                }
                if (best != null)
                {
                    var lob = LobDir(best.Value);
                    if (lob != null)
                        return lob.Value;
                }
            }
            return (flat * (float)Math.Cos(elev) + GdVec.Up * (float)Math.Sin(elev)).Normalized();
        }

        /// <summary>game.gd:1006-1017 lob_dir: the low launch direction that reaches <paramref name="to"/> (relative) at
        /// R_SPEED under R_G (null if out of reach).</summary>
        public static Vector3? LobDir(Vector3 to)
        {
            var tf = new Vector3(to.X, 0, to.Z);
            double dx = tf.LengthGd();
            if (dx < 0.01)
                return null;
            double v2 = RSpeed * RSpeed;
            double disc = v2 * v2 - RG * (RG * dx * dx + 2.0 * to.Y * v2);
            if (disc < 0.0)
                return null;
            double a = Math.Atan((v2 - Math.Sqrt(disc)) / (RG * dx));
            Vector3 f = tf / (float)dx;
            return (f * (float)Math.Cos(a) + GdVec.Up * (float)Math.Sin(a)).Normalized();
        }

        // ------------------------------------------------------------ the Pen

        static double PenBase(CcState s) => s.Lab == "critter_balance" ? BalR : SizeOf(s.SizeI).PenR;

        /// <summary>game.gd:1850-1859 _pen_r: the ring loses 1 m at SHRINK_AT and every SHRINK_EVERY after (down to a
        /// pedestal, then nothing).</summary>
        public static double PenR(CcState s)
        {
            double b = PenBase(s);
            if (s.PenT < ShrinkAt)
                return b;
            long steps = (long)((s.PenT - ShrinkAt) / ShrinkEvery) + 1;
            if (steps > b - PenMin + 1.0)
                return 0.05;   // the last pedestal sinks too: everyone left ends up in the mud
            return Math.Max(b - steps, PenMin);
        }

        /// <summary>game.gd:1862-1868 _pen_warn: the ring shrinks in under 1.5 s.</summary>
        public static bool PenWarn(CcState s)
        {
            if (s.PenT < ShrinkAt - 1.5)
                return false;
            double next = s.PenT < ShrinkAt ? ShrinkAt : ShrinkAt + (Math.Floor((s.PenT - ShrinkAt) / ShrinkEvery) + 1.0) * ShrinkEvery;
            double b = PenBase(s);
            long stepsThen = (long)((next - ShrinkAt) / ShrinkEvery) + 1;
            return next - s.PenT < 1.5 && b - stepsThen >= PenMin - 0.01;
        }

        // ------------------------------------------------------------ sync

        /// <summary>game.gd:2844-2860 _pack: a player's state for the clients in one int.</summary>
        public static long Pack(CcPack a)
        {
            long v = a.Form & 1;
            v |= GdMath.ClampI(a.Kind + 1, 0, 15) << 1;
            v |= (a.Cone ? 1L : 0L) << 5;
            v |= (a.Ticket ? 1L : 0L) << 6;
            v |= GdMath.ClampI(a.Tube, 0, 1) << 7;
            v |= GdMath.ClampI(a.Spare, 0, 3) << 8;
            v |= (a.Reloading ? 1L : 0L) << 10;
            v |= (a.Protected ? 1L : 0L) << 11;
            v |= GdMath.ClampI(a.Gold, 0, 7) << 12;
            v |= (a.Beat ? 1L : 0L) << 15;
            v |= (a.InPen ? 1L : 0L) << 16;
            v |= ((long)a.Act & 63) << 17;
            v |= (a.Mud ? 1L : 0L) << 23;
            v |= (a.Launch ? 1L : 0L) << 24;
            v |= GdMath.ClampI(a.RefillQ, 0, 15) << 25;
            return v;
        }

        /// <summary>game.gd:2863-2866 _unpack.</summary>
        public static CcPack Unpack(long v) => new CcPack(
            (int)(v & 1), (int)(((v >> 1) & 15) - 1), ((v >> 5) & 1) == 1, ((v >> 6) & 1) == 1, (int)((v >> 7) & 1), (int)((v >> 8) & 3),
            ((v >> 10) & 1) == 1, ((v >> 11) & 1) == 1, (int)((v >> 12) & 7), ((v >> 15) & 1) == 1, ((v >> 16) & 1) == 1,
            (int)((v >> 17) & 63), ((v >> 23) & 1) == 1, ((v >> 24) & 1) == 1, (int)((v >> 25) & 15));
    }
}
