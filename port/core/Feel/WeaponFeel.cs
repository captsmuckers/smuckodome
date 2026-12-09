using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Feel
{
    /// <summary>weapon_feel.gd:41-45 CLASSES row: raise = sprint end to first shot; swap = swap press to first shot with the
    /// new gun; ads_in / ads_out = time to fully aim down sights and back (seconds).</summary>
    public sealed record WeightClass(double Raise, double Swap, double AdsIn, double AdsOut);

    /// <summary>weapon_feel.gd:50 STAGES (and a row's "stages"): fractions of the reload time. The magazine is out by Out,
    /// goes in at In (the ammo counts from then).</summary>
    public sealed record ReloadStages(double Out, double In);

    /// <summary>weapon_feel.gd:56 DL_SPREAD: Deadline's hitscan cone parts (radians).</summary>
    public sealed record DlSpreadParts(double Hip, double Move, double Air, double Bloom, double BloomMax, double Ads);

    /// <summary>One handling row of DEADLINE / PAINTBALL (weapon_feel.gd:59-89). GDScript keys that are absent are
    /// null here (Bloom, Stages). Pattern: per shot [up, right] degrees of camera kick.</summary>
    public sealed record FeelRow
    {
        /// <summary>"class": "light" / "medium" / "heavy".</summary>
        public string Class { get; init; } = "medium";
        /// <summary>"pattern": shot i of a burst kicks the camera by Pattern[i] = { up, right } (degrees).</summary>
        public double[][] Pattern { get; init; } = Array.Empty<double[]>();
        /// <summary>"bloom" (Deadline only; absent = DL_SPREAD.bloom).</summary>
        public double? Bloom { get; init; }
        /// <summary>"stages" (absent = STAGES).</summary>
        public ReloadStages? Stages { get; init; }
    }

    /// <summary>weapon_feel.gd:113-115 reload_plan result: {"t": total seconds, "in": seconds until the ammo counts, "out"}.</summary>
    public sealed record ReloadPlan(double T, double In, double Out);

    /// <summary>One server log entry for <see cref="WeaponFeel.DevMatch"/>: srv_log row [pid, shot n, ray k, dev Vector2].</summary>
    public readonly struct ServerRay
    {
        public readonly int Pid, N, K;
        public readonly Vector2 Dev;
        public ServerRay(int pid, int n, int k, Vector2 dev) { Pid = pid; N = n; K = k; Dev = dev; }
    }

    /// <summary>One client entry for <see cref="WeaponFeel.DevMatch"/>: cl row [shot n, ray k, dev Vector2].</summary>
    public readonly struct ClientRay
    {
        public readonly int N, K;
        public readonly Vector2 Dev;
        public ClientRay(int n, int k, Vector2 dev) { N = n; K = k; Dev = dev; }
    }

    /// <summary>weapon_feel.gd:180 dev_match result {"matched", "wide", "bad", "client", "server", "worst"}.</summary>
    public sealed record DevMatchResult(int Matched, int Wide, int Bad, int Client, int Server, double Worst);

    /// <summary>
    /// scripts/feel/weapon_feel.gd: shooter handling as data (recoil patterns, weight classes, reload stages, Deadline
    /// spread, the input buffer, the per-shot spread generator). Tables are written out below (data); the functions
    /// port weapon_feel.gd:92-194.
    /// </summary>
    public static class WeaponFeel
    {
        public const double BufferT = 0.12;       // weapon_feel.gd:32 an early press still happens this long after
        public const double RecoverDelay = 0.09;  // :33
        public const double RecoverRate = 9.0;    // :34 per second (exponential)
        public const double ResetT = 0.25;        // :35
        public const double AdsRecoil = 0.6;      // :36 aiming down sights: kick x
        public const int Loop = 4;                // :37 past the pattern's end, its last LOOP kicks repeat

        /// <summary>weapon_feel.gd:41-45 CLASSES.</summary>
        public static readonly IReadOnlyDictionary<string, WeightClass> Classes = new Dictionary<string, WeightClass>
        {
            ["light"] = new WeightClass(0.15, 0.30, 0.15, 0.12),
            ["medium"] = new WeightClass(0.22, 0.45, 0.20, 0.16),
            ["heavy"] = new WeightClass(0.30, 0.65, 0.25, 0.20),
        };

        /// <summary>weapon_feel.gd:50 STAGES.</summary>
        public static readonly ReloadStages Stages = new ReloadStages(0.3, 0.65);

        /// <summary>weapon_feel.gd:56 DL_SPREAD.</summary>
        public static readonly DlSpreadParts DlSpreadK = new DlSpreadParts(0.018, 0.014, 0.03, 0.003, 0.02, 0.0);
        public const double DlBloomHold = 0.1;    // :57
        public const double DlBloomDecay = 0.08;  // :58

        static double[][] P(params double[] upRight)
        {
            var o = new double[upRight.Length / 2][];
            for (int i = 0; i < o.Length; i++)
                o[i] = new[] { upRight[2 * i], upRight[2 * i + 1] };
            return o;
        }

        /// <summary>weapon_feel.gd:59-80 DEADLINE (pattern pairs flattened: up, right, up, right ...).</summary>
        public static readonly IReadOnlyDictionary<string, FeelRow> Deadline = new Dictionary<string, FeelRow>
        {
            ["P9 PISTOL"] = new FeelRow { Class = "light", Pattern = P(1.2, 0.1, 1.1, -0.2, 1.0, 0.3, 1.0, -0.3) },
            ["KR-45 SMG"] = new FeelRow { Class = "light", Bloom = 0.002, Pattern = P(0.45, 0.05, 0.5, 0.1, 0.5, 0.15, 0.45, 0.2, 0.4, 0.1, 0.35, -0.1, 0.35, -0.2, 0.3, 0.15) },
            ["BR-3 BURST"] = new FeelRow { Class = "medium", Pattern = P(1.8, 0.3, 1.8, -0.25, 1.7, 0.35, 1.7, -0.3) },
            ["12G PUMP"] = new FeelRow { Class = "medium", Pattern = P(3.5, 0.4, 3.5, -0.4), Stages = new ReloadStages(0.2, 0.8) },
            ["AR-7 RIFLE"] = new FeelRow { Class = "medium", Pattern = P(0.7, 0.0, 0.75, 0.1, 0.8, 0.2, 0.7, 0.3, 0.6, 0.2, 0.55, -0.1, 0.5, -0.3, 0.5, -0.2, 0.45, 0.1) },
            ["DMR-14 MARKSMAN"] = new FeelRow { Class = "medium", Pattern = P(2.6, 0.2, 2.4, -0.3) },
            ["MK-40 LMG"] = new FeelRow { Class = "heavy", Bloom = 0.004, Pattern = P(0.6, 0.0, 0.65, -0.1, 0.6, -0.2, 0.5, -0.25, 0.4, -0.1, 0.35, 0.1, 0.35, 0.2, 0.3, 0.1), Stages = new ReloadStages(0.3, 0.75) },
            [".50 HAND CANNON"] = new FeelRow { Class = "medium", Pattern = P(4.5, 0.5, 4.5, -0.6) },
            ["MINIGUN"] = new FeelRow { Class = "heavy", Bloom = 0.004, Pattern = P(0.25, 0.1, 0.25, -0.1, 0.2, 0.15, 0.2, -0.15), Stages = new ReloadStages(0.3, 0.75) },
            ["ROCKET LAUNCHER"] = new FeelRow { Class = "heavy", Pattern = P(3.0, 0.0) },
            ["THE MELTDOWN"] = new FeelRow { Class = "medium", Pattern = P(2.0, 0.3, 2.0, -0.3) },
            ["RIPSAW DISC"] = new FeelRow { Class = "medium" },
            ["FLAMETHROWER"] = new FeelRow { Class = "medium" },
            ["SONIC CANNON"] = new FeelRow { Class = "medium" },
            ["CHAINSAW"] = new FeelRow { Class = "medium" },
            ["FLARE GUN"] = new FeelRow { Class = "light" },
            ["MACHETE"] = new FeelRow { Class = "light" },
            ["FRAG GRENADES"] = new FeelRow { Class = "light" },
            ["BEEPER DECOY"] = new FeelRow { Class = "light" },
            ["DUD GRENADE"] = new FeelRow { Class = "light" },
        };

        /// <summary>weapon_feel.gd:85-89 PAINTBALL.</summary>
        public static readonly IReadOnlyDictionary<string, FeelRow> Paintball = new Dictionary<string, FeelRow>
        {
            ["marker"] = new FeelRow { Class = "light", Pattern = P(0.5, 0.05, 0.55, 0.12, 0.55, 0.18, 0.5, 0.1, 0.45, -0.05, 0.45, -0.15) },
            ["splatter"] = new FeelRow { Class = "medium", Pattern = P(2.4, 0.2, 2.4, -0.2), Stages = new ReloadStages(0.25, 0.7) },
            ["slugger"] = new FeelRow { Class = "heavy", Pattern = P(3.0, 0.3, 3.0, -0.35) },
        };

        /// <summary>weapon_feel.gd:92-93 row(table, wname): the row, or {"class": "medium", "pattern": []} for an unknown name.</summary>
        public static FeelRow Row(IReadOnlyDictionary<string, FeelRow> table, string wname)
        {
            if (table.TryGetValue(wname, out FeelRow? row))
                return row;
            return new FeelRow { Class = "medium", Pattern = Array.Empty<double[]>() };
        }

        /// <summary>weapon_feel.gd:96-97 cls(table, wname): the row's weight class.</summary>
        public static WeightClass Cls(IReadOnlyDictionary<string, FeelRow> table, string wname)
            => Classes[Row(table, wname).Class];

        /// <summary>weapon_feel.gd:101-109 kick(table, wname, i): shot i's kick as Vector2(up, right) degrees (float32, as Godot's Vector2).</summary>
        public static Vector2 Kick(IReadOnlyDictionary<string, FeelRow> table, string wname, int i)
        {
            double[][] pat = Row(table, wname).Pattern;
            if (pat.Length == 0)
                return Vector2.Zero;
            int k = i;
            if (k >= pat.Length)
            {
                int lp = Math.Min(Loop, pat.Length);
                k = pat.Length - lp + (i - pat.Length) % lp;   // GDScript % keeps the sign of the dividend; i >= pat.Length here
            }
            return new Vector2((float)pat[k][0], (float)pat[k][1]);
        }

        /// <summary>weapon_feel.gd:113-115 reload_plan(table, wname, total).</summary>
        public static ReloadPlan ReloadPlanFor(IReadOnlyDictionary<string, FeelRow> table, string wname, double total)
        {
            ReloadStages st = Row(table, wname).Stages ?? Stages;
            return new ReloadPlan(total, total * st.In, total * st.Out);
        }

        /// <summary>weapon_feel.gd:119-123 ads_step(k, want, table, wname, dt): one step of the ADS blend (0 hip .. 1 aimed).</summary>
        public static double AdsStep(double k, bool want, IReadOnlyDictionary<string, FeelRow> table, string wname, double dt)
        {
            WeightClass c = Cls(table, wname);
            if (want)
                return Math.Min(1.0, k + dt / Math.Max(0.01, c.AdsIn));
            return Math.Max(0.0, k - dt / Math.Max(0.01, c.AdsOut));
        }

        /// <summary>weapon_feel.gd:128-130 dl_spread(wname, ads, speed, air, bloom): Deadline's cone (radians).</summary>
        public static double DlSpread(string wname, double ads, double speed, bool air, double bloom)
        {
            double s = DlSpreadK.Hip + GdMath.Clamp(speed / 5.5, 0.0, 1.5) * DlSpreadK.Move + (air ? DlSpreadK.Air : 0.0) + bloom;
            return GdMath.Lerp(s, s * DlSpreadK.Ads, GdMath.Clamp(ads, 0.0, 1.0));
        }

        /// <summary>weapon_feel.gd:133-134 dl_bloom_add(wname).</summary>
        public static double DlBloomAdd(string wname) => Row(Deadline, wname).Bloom ?? DlSpreadK.Bloom;

        /// <summary>weapon_feel.gd:138-139 buf_press(buf, action, now). The buffer is only looked up, never iterated.</summary>
        public static void BufPress(Dictionary<string, double> buf, string action, double now) => buf[action] = now;

        /// <summary>weapon_feel.gd:142-143 buf_want(buf, action, now).</summary>
        public static bool BufWant(Dictionary<string, double> buf, string action, double now)
            => buf.TryGetValue(action, out double t) && now - t <= BufferT;

        /// <summary>weapon_feel.gd:146-147 buf_take(buf, action).</summary>
        public static void BufTake(Dictionary<string, double> buf, string action) => buf.Remove(action);

        /// <summary>weapon_feel.gd:154-157 shot_rng(pid, n, k): a GodotRng seeded from the shot (64-bit int math, wraps).</summary>
        public static GodotRng ShotRng(long pid, long n, long k)
        {
            long seed = unchecked((pid * 73856093) ^ (n * 19349663) ^ ((k + 1) * 83492791));
            return new GodotRng(seed);
        }

        /// <summary>weapon_feel.gd:162-170 dev_of(aim, d): how far d points off aim, in the aim's frame (Godot float32 vector math).</summary>
        public static Vector2 DevOf(Vector3 aim, Vector3 d)
        {
            Vector3 a = aim.Normalized();
            Vector3 side = a.Cross(GdVec.Up);
            if (side.LengthGd() < 0.01)
                side = GdVec.Right;
            side = side.Normalized();
            Vector3 up = side.Cross(a).Normalized();
            double f = Math.Max(0.001, (double)d.Dot(a));
            return new Vector2(d.Dot(side) / (float)f, d.Dot(up) / (float)f);
        }

        /// <summary>weapon_feel.gd:175-194 dev_match(srv_log, pid, cl).</summary>
        public static DevMatchResult DevMatch(IReadOnlyList<ServerRay> srvLog, int pid, IReadOnlyList<ClientRay> cl)
        {
            var sv = new Dictionary<string, Vector2>();
            foreach (ServerRay e in srvLog)
            {
                if (e.Pid == pid)
                    sv[GdFormat.F("%d:%d", e.N, e.K)] = e.Dev;   // a later entry overwrites an earlier one
            }
            int matched = 0, wide = 0, bad = 0;
            double worst = 0.0;
            foreach (ClientRay e in cl)
            {
                if (!sv.TryGetValue(GdFormat.F("%d:%d", e.N, e.K), out Vector2 a))
                    continue;
                Vector2 c = e.Dev;
                matched++;
                if (a.LengthGd() > 0.004)
                    wide++;
                float err = (a - c).LengthGd();
                worst = Math.Max(worst, GdMath.Snapped(err, 0.0001));
                if (err > 0.3 * Math.Max((double)a.LengthGd(), (double)c.LengthGd()) + 0.002)
                    bad++;
            }
            return new DevMatchResult(matched, wide, bad, cl.Count, sv.Count, worst);
        }
    }
}
