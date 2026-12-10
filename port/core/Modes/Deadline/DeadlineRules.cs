using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.Deadline
{
    /// <summary>
    /// games/deadline/game.gd, the pure static rules (the office floor plan and grid are Core/Deadline): weapon and
    /// perk tables, ammo (mag / reserve / fill / reload / dry), slots, wave sizes, caps, spawn delays, coworker HP,
    /// the shift clock text, drills, speed rolls, ray tests against spheres and upright cylinders, hip-fire wobble,
    /// weapon codes and names, perk prices and bits, the crate's wire state, the players' packed wire rows, the bot's
    /// gun score.
    /// NOT PORTED YET: the whole session (rounds, spawns, the crowd's AI, shooting, revives, perks machines, the box,
    /// the copier, traps, drops, power, the elevator, the easter egg), the HUD and client, bots, labs, and the static
    /// helpers that read the floor plan (in_cab, _ceil_clip, _on_balcony) or the command line (perk_shuffle_on).
    /// </summary>
    public static class DeadlineRules
    {
        /// <summary>game.gd:80 (CoD: 2 s between spawns in round 1, x0.95 a round, never under SPAWN_MIN).</summary>
        public const double SpawnDelay = 2.0;
        /// <summary>game.gd:81</summary>
        public const double SpawnMin = 0.1;
        /// <summary>game.gd:82 coworkers on the floor at once (CoD: 24).</summary>
        public const int Cap = 24;
        /// <summary>game.gd:135 ammo for an upgrade at its wall.</summary>
        public const int CopyRefill = 1500;
        /// <summary>game.gd:136 CoD: two guns (PACKHORSE PORTER, the Mule Kick, makes it three).</summary>
        public const int Slots = 2;
        /// <summary>game.gd:137</summary>
        public const int BoxPrice = 950;
        /// <summary>game.gd:138 THE AUGMENTOR (CoD's Pack-a-Punch; the code still calls it the copier).</summary>
        public const int CopierPrice = 3000;
        /// <summary>game.gd:139</summary>
        public const int TrapPrice = 1000;
        /// <summary>game.gd:140</summary>
        public const double TrapOn = 25.0;
        /// <summary>game.gd:141</summary>
        public const double TrapCool = 60.0;
        /// <summary>game.gd:153 per kill.</summary>
        public const double DropChance = 0.025;
        /// <summary>game.gd:154 CoD's cap.</summary>
        public const int DropsPerRound = 4;
        /// <summary>game.gd:155</summary>
        public const int SurplusPrice = 10;
        /// <summary>game.gd:170</summary>
        public const int MaxPerks = 4;
        /// <summary>crowd.gd:33-35 the coworkers' walk / jog / sprint speeds.</summary>
        public const double CrowdWalk = 1.3;
        /// <summary>crowd.gd:34</summary>
        public const double CrowdJog = 2.6;
        /// <summary>crowd.gd:35</summary>
        public const double CrowdSprint = 4.3;
        /// <summary>game.gd:98-124 WEAPONS.</summary>
        public static readonly GdDict<string, DlWeapon> Weapons = new GdDict<string, DlWeapon>
        {
            ["P9 PISTOL"] = new DlWeapon(34.0, 0.22, 12, 84, 1.3, "line", 1.5),
            ["KR-45 SMG"] = new DlWeapon(38.0, 0.075, 30, 180, 1.9, "line", 1.0) { Rng = 22.0, Price = 500, Refill = 250 },
            ["BR-3 BURST"] = new DlWeapon(70.0, 0.42, 30, 180, 2.2, "burst", 1.5) { Price = 750, Refill = 375 },
            ["12G PUMP"] = new DlWeapon(55.0, 0.85, 6, 42, 3.0, "pellets", 3.5) { Pellets = 8, Price = 1000, Refill = 500 },
            ["AR-7 RIFLE"] = new DlWeapon(80.0, 0.11, 30, 210, 2.2, "line", 1.6) { Pierce = 2, Price = 1200, Refill = 600 },
            ["DMR-14 MARKSMAN"] = new DlWeapon(260.0, 0.45, 10, 60, 2.6, "line", 4.0) { Rng = 45.0, Pierce = 4, Price = 1500, Refill = 750 },
            ["MK-40 LMG"] = new DlWeapon(85.0, 0.09, 100, 300, 4.5, "line", 1.8) { Pierce = 2, Price = 1750, Refill = 875 },
            ["FRAG GRENADES"] = new DlWeapon(380.0, 0.8, 3, 0, 0.0, "nade", 9.0) { Price = 250, Refill = 250 },
            ["MACHETE"] = new DlWeapon(520.0, 0.55, -1, 0, 0.0, "club", 11.0) { Price = 1500, Refill = 0 },
            [".50 HAND CANNON"] = new DlWeapon(300.0, 0.5, 6, 36, 2.4, "line", 8.0) { Pierce = 3 },
            ["FLAMETHROWER"] = new DlWeapon(22.0, 0.08, 120, 240, 3.0, "cone", 2.5),
            ["MINIGUN"] = new DlWeapon(70.0, 0.05, 150, 450, 5.0, "line", 1.6) { Pierce = 2 },
            ["ROCKET LAUNCHER"] = new DlWeapon(900.0, 1.1, 1, 12, 2.4, "rocket", 12.0),
            ["CHAINSAW"] = new DlWeapon(45.0, 0.1, -1, 0, 0.0, "shred", 2.0),
            ["BEEPER DECOY"] = new DlWeapon(520.0, 1.0, 1, 2, 1.0, "nade", 10.0),
            ["SONIC CANNON"] = new DlWeapon(3.0, 0.1, 80, 160, 2.0, "speaker", 8.5),
            ["FLARE GUN"] = new DlWeapon(0.0, 0.1, 150, 300, 1.5, "laser", 0.0),
            ["DUD GRENADE"] = new DlWeapon(1.0, 0.5, 1, 0, 0.0, "trophy", 0.5),
            ["THE MELTDOWN"] = new DlWeapon(450.0, 0.7, 20, 60, 2.6, "coffee", 6.0),
            ["RIPSAW DISC"] = new DlWeapon(260.0, 1.7, 4, 8, 1.6, "fax", 7.0),
        };
        /// <summary>game.gd:126-130 gunshots by weapon: [event, pitch, size].</summary>
        public static readonly GdDict<string, DlSfx> GunSfx = new GdDict<string, DlSfx>
        {
            ["P9 PISTOL"] = new DlSfx("dl_pistol", 1.0, 0.9),
            ["KR-45 SMG"] = new DlSfx("dl_smg", 1.0, 0.8),
            ["MINIGUN"] = new DlSfx("dl_minigun", 1.0, 0.95),
            ["BR-3 BURST"] = new DlSfx("dl_rifle", 1.08, 0.95),
            ["AR-7 RIFLE"] = new DlSfx("dl_rifle", 1.0, 1.0),
            ["MK-40 LMG"] = new DlSfx("dl_rifle", 0.86, 1.15),
            ["DMR-14 MARKSMAN"] = new DlSfx("dl_sniper", 1.0, 1.3),
            ["12G PUMP"] = new DlSfx("dl_shotgun", 1.0, 1.15),
            [".50 HAND CANNON"] = new DlSfx("dl_magnum", 1.0, 1.2),
            ["ROCKET LAUNCHER"] = new DlSfx("dl_rocket", 1.0, 1.3),
            ["THE MELTDOWN"] = new DlSfx("dl_launcher", 0.8, 1.2),
            ["DUD GRENADE"] = new DlSfx("click", 1.2, 0.5),
        };
        /// <summary>game.gd:132-134 Black Budget crate: roll, weight.</summary>
        public static readonly (string Item, int Weight)[] Rolls =
        {
            (".50 HAND CANNON", 14), ("MINIGUN", 9), ("ROCKET LAUNCHER", 7), ("FLAMETHROWER", 9), ("CHAINSAW", 7), ("BEEPER DECOY", 11), ("SONIC CANNON", 8), ("FLARE GUN", 7), ("DUD GRENADE", 7), ("THE MELTDOWN", 5), ("RIPSAW DISC", 6), ("12G PUMP", 8), ("AR-7 RIFLE", 6), ("MK-40 LMG", 6), ("DMR-14 MARKSMAN", 6), ("KR-45 SMG", 5), ("BR-3 BURST", 5), ("MACHETE", 4),
        };
        /// <summary>game.gd:143-147 what THE AUGMENTOR makes of each weapon.</summary>
        public static readonly GdDict<string, string> CopyNames = new GdDict<string, string>
        {
            ["P9 PISTOL"] = "MERCY KILLER",
            ["KR-45 SMG"] = "BULLET HOSE",
            ["BR-3 BURST"] = "TRIPLE TAP",
            ["12G PUMP"] = "MEAT GRINDER",
            ["AR-7 RIFLE"] = "AR-7 REAPER",
            ["DMR-14 MARKSMAN"] = "HEADHUNTER",
            ["MK-40 LMG"] = "DEATH METAL",
            ["FRAG GRENADES"] = "CLUSTER FRAGS",
            ["MACHETE"] = "BUTCHER'S BILL",
            [".50 HAND CANNON"] = "JUDGE AND JURY",
            ["FLAMETHROWER"] = "DRAGON'S BREATH",
            ["MINIGUN"] = "LEAD STORM",
            ["ROCKET LAUNCHER"] = "WARHEAD",
            ["CHAINSAW"] = "THE DISMEMBERER",
            ["BEEPER DECOY"] = "DINNER BELL",
            ["SONIC CANNON"] = "BANSHEE",
            ["FLARE GUN"] = "SIGNAL FIRE",
            ["DUD GRENADE"] = "STILL A DUD",
            ["THE MELTDOWN"] = "CRITICAL MASS",
            ["RIPSAW DISC"] = "WIDOWMAKER",
        };
        /// <summary>game.gd:150-152 power-up drops: name, model, line.</summary>
        public static readonly string[][] Drops =
        {
            new[] { "AMMO CACHE", "survival/box", "FULL AMMO" },
            new[] { "HAZARD PAY", "", "2x $" },
            new[] { "KILL ORDER", "", "1-HIT KILLS" },
            new[] { "AIRSTRIKE", "", "EVERYONE DROPS" },
            new[] { "LOCKDOWN", "wear/hardhat", "WINDOWS FIXED" },
            new[] { "LIQUIDATION", "survival/box-large", "CRATE $10" },
        };
        /// <summary>game.gd:157 new-type callouts (one each, the first time).</summary>
        public static readonly GdDict<int, string> Callouts = new GdDict<int, string>
        {
            [1] = "BLOATER: HE POPS",
            [2] = "CHARGER: SIDESTEP HIM",
            [3] = "DRAGGER: HE DRAGS YOU OFF",
            [5] = "PATIENT ZERO",
        };
        /// <summary>game.gd:161-169 perks: price, model, look, what.</summary>
        public static readonly GdDict<string, DlPerk> PerkInfo = new GdDict<string, DlPerk>
        {
            ["BULWARK BITTERS"] = new DlPerk(2500, "", "bottle", "take 5 hits instead of 3"),
            ["TRIGGER TONIC"] = new DlPerk(2000, "", "bottle", "+30% fire rate"),
            ["LAZARUS PILLS"] = new DlPerk(1500, "", "pills", "revive twice as fast (solo: pick yourself up, 3 times)"),
            ["SHOCKWAVE SCHNAPPS"] = new DlPerk(2000, "", "bottle", "a shockwave when you go down or reload an empty magazine"),
            ["PACKHORSE PORTER"] = new DlPerk(4000, "", "bottle", "a third weapon slot ({rotate|vote} swaps)"),
            ["QUICKDRAW RYE"] = new DlPerk(3000, "", "bottle", "reload twice as fast"),
            ["ADRENAL SHOT"] = new DlPerk(2000, "", "shot", "run faster"),
        };
        /// <summary>game.gd:172-173 HUD perk icons.</summary>
        public static readonly GdDict<string, string> PerkLetter = new GdDict<string, string>
        {
            ["BULWARK BITTERS"] = "B",
            ["TRIGGER TONIC"] = "T",
            ["LAZARUS PILLS"] = "L",
            ["SHOCKWAVE SCHNAPPS"] = "S",
            ["PACKHORSE PORTER"] = "P",
            ["QUICKDRAW RYE"] = "Q",
            ["ADRENAL SHOT"] = "A",
        };
        /// <summary>game.gd:176 player state names.</summary>
        public static readonly string[] StNames = { "", "OUT COLD", "balcony", "clocked out", "new hire" };
        /// <summary>game.gd:656 rounds 1-5 get this share of the count.</summary>
        public static readonly double[] RoundRamp = { 0.25, 0.3, 0.5, 0.7, 0.9 };
        /// <summary>game.gd:4485-4487 weapon codes are indices here (append only).</summary>
        public static readonly string[] WKeys = { "P9 PISTOL", "KR-45 SMG", "FLAMETHROWER", "FRAG GRENADES", "MACHETE", ".50 HAND CANNON", "RIPSAW DISC", "BEEPER DECOY", "SONIC CANNON", "FLARE GUN", "CHAINSAW", "THE MELTDOWN", "DUD GRENADE", "12G PUMP", "MINIGUN", "AR-7 RIFLE", "BR-3 BURST", "DMR-14 MARKSMAN", "MK-40 LMG", "ROCKET LAUNCHER" };

        // ------------------------------------------------------------ weapons

        static DlWeapon Spec(string w) => Weapons.Get(w, Weapons["P9 PISTOL"]);

        /// <summary>game.gd:469-471 mag_of: magazine size (an upgrade doubles it).</summary>
        public static int MagOf(DlGun w)
        {
            var spec = Spec(w.W);
            return spec.Mag * (spec.Mag > 0 && w.Up ? 2 : 1);
        }

        /// <summary>game.gd:474-476 res_of: reserve size (an upgrade doubles it).</summary>
        public static int ResOf(DlGun w) => Spec(w.W).Res * (w.Up ? 2 : 1);

        /// <summary>game.gd:480-482 _fill: full magazine and full reserve.</summary>
        public static void Fill(DlGun w)
        {
            w.Ammo = MagOf(w);
            w.Res = ResOf(w);
        }

        /// <summary>game.gd:485-486 _full.</summary>
        public static bool Full(DlGun w) => w.Ammo >= MagOf(w) && (w.Res ?? 0) >= ResOf(w);

        /// <summary>game.gd:490-491 _nslots: 2, 3 with PACKHORSE PORTER.</summary>
        public static int NSlots(DlPlayer s) => Slots + (s.Perks.Contains("PACKHORSE PORTER") ? 1 : 0);

        /// <summary>game.gd:1333 _cancel_reload.</summary>
        public static void CancelReload(DlPlayer s) => s.Rl = 0.0;

        /// <summary>game.gd:1418-1419 _can_reload.</summary>
        public static bool CanReload(DlGun w) =>
            MagOf(w) > 0 && w.Ammo < MagOf(w) && (w.Res ?? 0) > 0 && (Weapons.TryGetValue(w.W, out var spec) ? spec.Rl : 0.0) > 0.0;

        /// <summary>game.gd:7231-7232 _dry: out of everything (magazine and reserve), and not a melee weapon.</summary>
        public static bool Dry(DlGun w) => MagOf(w) > 0 && w.Ammo == 0 && (w.Res ?? 0) == 0;

        /// <summary>game.gd:7235-7239 _owns.</summary>
        public static bool Owns(DlPlayer s, string wname)
        {
            foreach (var w in s.Slots)
                if (w.W == wname)
                    return true;
            return false;
        }

        /// <summary>game.gd:4491-4492 _wcode: a weapon as one int: its index, +100 for a COPY.</summary>
        public static int WCode(DlGun w) => Math.Max(0, Array.IndexOf(WKeys, w.W)) + (w.Up ? 100 : 0);

        /// <summary>game.gd:4623-4626 _wname: the name on screen (a COPY has its own).</summary>
        public static string WName(DlGun w) => w.Up ? CopyNames.Get(w.W, w.W + " +") : w.W;

        /// <summary>game.gd:6834-6837 _full_mag: a weapon code's full magazine.</summary>
        public static int FullMag(int code)
        {
            if (code < 0)
                return 0;
            int mag = Weapons.TryGetValue(WKeys[code % 100], out var spec) ? spec.Mag : 0;
            return mag * (code >= 100 ? 2 : 1);
        }

        /// <summary>game.gd:7202-7216 _gun_score: how good a gun is (bots).</summary>
        public static double GunScore(DlGun w)
        {
            if (!Weapons.TryGetValue(w.W, out var spec))
                return 0.0;
            double sc = spec.Dmg / Math.Max(0.05, spec.Cd) * (spec.Pellets ?? 1) * (1.0 + 0.5 * ((spec.Pierce ?? 1) - 1));
            switch (spec.Kind)
            {
                case "cone":
                    sc *= 3.0;       // (hits a crowd)
                    break;
                case "burst":
                    sc *= 3.0;       // (three rounds a pull)
                    break;
                case "laser": case "trophy": case "speaker":
                    sc = 1.0;
                    break;
                case "club": case "shred":
                    sc *= 0.5;       // (you have to be in their face)
                    break;
            }
            return sc * (w.Up ? 2.0 : 1.0);
        }

        /// <summary>game.gd:3686-3689 _perk_price (solo LAZARUS PILLS is cheap).</summary>
        public static int PerkPrice(string pk, bool solo)
        {
            if (pk == "LAZARUS PILLS" && solo)
                return 500;
            return PerkInfo[pk].Price;
        }

        /// <summary>game.gd:4555-4560 _perk_bits: perks as bits (PERK_INFO order).</summary>
        public static long PerkBits(IEnumerable<string> pks)
        {
            long b = 0;
            var keys = PerkInfo.Keys();
            foreach (var k in pks)
                b |= 1L << keys.IndexOf(k);
            return b;
        }

        /// <summary>game.gd:4563-4571 _perk_list: bits back to perk names.</summary>
        public static List<string> PerkList(long bits)
        {
            var o = new List<string>();
            var keys = PerkInfo.Keys();
            for (int i = 0; i < keys.Count; i++)
                if ((bits & (1L << i)) != 0)
                    o.Add(keys[i]);
            return o;
        }

        /// <summary>game.gd:4599-4601 _box_state: one crate on the wire: [spot, state, item (offer / spin only), owner,
        /// t].</summary>
        public static object[] BoxState(DlBox bx)
        {
            string item = bx.State == "offer" || bx.State == "spin" ? bx.Item : "";
            return new object[] { bx.Spot, bx.State, item, bx.Owner, GdMath.Snapped(bx.T, 0.1) };
        }

        // ------------------------------------------------------------ rounds

        /// <summary>game.gd:657-666 count_for: coworkers in round r for n players (CoD's formula, ramped in).</summary>
        public static int CountFor(int r, int n)
        {
            double mult = Math.Max(1.0, r / 5.0);
            if (r >= 10)
                mult *= r * 0.15;
            int nn = (int)GdMath.ClampI(n, 1, 8);
            double extra = nn == 1 ? 3.0 : 6.0 * (nn - 1);
            long total = (long)(24.0 + extra * mult);
            if (r >= 1 && r <= RoundRamp.Length)
                total = (long)(total * RoundRamp[r - 1]);
            return (int)Math.Max(1, total);
        }

        /// <summary>game.gd:670-671 cap_for.</summary>
        public static int CapFor(int n) => Math.Min(Cap, 12 + 4 * n);

        /// <summary>game.gd:675-676 spawn_delay.</summary>
        public static double SpawnDelayFor(int r) => Math.Max(SpawnMin, SpawnDelay * Math.Pow(0.95, Math.Max(r - 1, 0)));

        /// <summary>game.gd:679-683 hp_for: +60 a round to 8, then x1.12 a round.</summary>
        public static double HpFor(int r)
        {
            double hp = 100.0 + 60.0 * (Math.Min(r, 8) - 1);
            if (r > 8)
                hp *= Math.Pow(1.12, r - 8);
            return hp;
        }

        /// <summary>game.gd:923-933 clock_text: the shift clock (round 1 = 9:00 AM).</summary>
        public static string ClockText(int r)
        {
            int total = 8 + r;
            int h = total % 24;
            int day = (total - 9) / 24 + 1;
            if (h == 0)
                return "MIDNIGHT";
            string ampm = h < 12 ? "AM" : "PM";
            int h12 = h % 12;
            if (h12 == 0)
                h12 = 12;
            return (day > 1 ? GdFormat.F("DAY %d  ", day) : "") + GdFormat.F("%d:00 %s", h12, ampm);
        }

        /// <summary>game.gd:1049-1050 is_drill: a fire-drill round (5, 9, 13...).</summary>
        public static bool IsDrill(int r) => r >= 5 && (r - 5) % 4 == 0;

        /// <summary>game.gd:1056-1062 speed_roll: walk / jog / sprint for round r and a roll x in 0..1.</summary>
        public static double SpeedRoll(int r, double x)
        {
            double v = 6.0 * (r - 2) + x * 35.0;
            if (v < 35.0)
                return CrowdWalk * (0.9 + 0.25 * GdMath.FPosMod(x * 7.3, 1.0));
            if (v < 70.0)
                return CrowdJog * (0.95 + 0.1 * GdMath.FPosMod(x * 5.1, 1.0));
            return CrowdSprint * (0.95 + 0.1 * GdMath.FPosMod(x * 3.7, 1.0));
        }

        // ------------------------------------------------------------ rays

        /// <summary>game.gd:2004-2013 _ray_sphere: the entry t of the ray (a unit) into the sphere, or -1.</summary>
        public static double RaySphere(Vector3 o, Vector3 a, Vector3 c, double r)
        {
            Vector3 m = o - c;
            double b = m.Dot(a);
            double cc = m.Dot(m) - r * r;
            double disc = b * b - cc;
            if (disc < 0.0)
                return -1.0;
            double t = -b - Math.Sqrt(disc);
            return t >= 0.0 ? t : (-b + Math.Sqrt(disc) >= 0.0 ? -b + Math.Sqrt(disc) : -1.0);
        }

        /// <summary>game.gd:2016-2041 _ray_cyl: the ray against an upright cylinder (centre c2 on the floor plan,
        /// radius r, y0..y1): the entry t, or -1.</summary>
        public static double RayCyl(Vector3 o, Vector3 a, Vector2 c2, double r, double y0, double y1)
        {
            double ox = (double)o.X - c2.X;
            double oz = (double)o.Z - c2.Y;
            double qa = (double)a.X * a.X + (double)a.Z * a.Z;
            double best = -1.0;
            if (qa > 1e-6)
            {
                double qb = 2.0 * (ox * a.X + oz * a.Z);
                double qc = ox * ox + oz * oz - r * r;
                double disc = qb * qb - 4.0 * qa * qc;
                if (disc >= 0.0)
                {
                    double sq = Math.Sqrt(disc);
                    foreach (double t in new[] { (-qb - sq) / (2.0 * qa), (-qb + sq) / (2.0 * qa) })
                    {
                        double y = o.Y + a.Y * t;
                        if (t >= 0.0 && y >= y0 && y <= y1)
                        {
                            best = t;
                            break;
                        }
                    }
                }
            }
            if (Math.Abs(a.Y) > 1e-5)   // the caps (looking down on a short one)
            {
                foreach (double yc in new[] { y1, y0 })
                {
                    double t2 = (yc - o.Y) / a.Y;
                    if (t2 >= 0.0 && (best < 0.0 || t2 < best))
                    {
                        double px = ox + a.X * t2;
                        double pz = oz + a.Z * t2;
                        if (px * px + pz * pz <= r * r)
                            best = t2;
                    }
                }
            }
            return best;
        }

        /// <summary>game.gd:2063-2073 _wobble: hip-fire spread: a random direction within the cone (two draws from
        /// <paramref name="rng"/>; the game passes null to use the global generator).</summary>
        public static Vector3 Wobble(Vector3 a, double spread, GodotRng rng)
        {
            if (spread <= 0.0)
                return a;
            Vector3 side = a.Cross(GdVec.Up);
            if (side.LengthGd() < 0.01)
                side = GdVec.Right;
            side = side.Normalized();
            Vector3 up = side.Cross(a).Normalized();
            double ang = rng.Randf() * GdMath.TAU;
            double mag = Math.Tan(spread * Math.Sqrt(rng.Randf()));
            return (a + (side * (float)Math.Cos(ang) + up * (float)Math.Sin(ang)) * (float)mag).Normalized();
        }

        /// <summary>game.gd:2887-2888 _in_rect.</summary>
        public static bool InRect(Vector2 v, Vector2 lo, Vector2 hi) => v.X >= lo.X && v.X <= hi.X && v.Y >= lo.Y && v.Y <= hi.Y;

        /// <summary>game.gd:3143-3145 _yaw_n: yaw (degrees) to a direction (0 = +z).</summary>
        public static Vector3 YawN(double yaw)
        {
            double a = GdMath.DegToRad(yaw);
            return new Vector3((float)Math.Sin(a), 0, (float)Math.Cos(a));
        }

        /// <summary>game.gd:3149-3151 _face_off: a step out from a wall thing, into the room.</summary>
        public static Vector2 FaceOff(double yaw)
        {
            double a = GdMath.DegToRad(yaw);
            return new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * 0.7f;
        }

        // ------------------------------------------------------------ the wire

        /// <summary>game.gd:4503-4512 _pack_players: every player in 5 ints (PackedInt32Array): pid, money,
        /// hp|max|state|bleed|perks, weapon|other|other2|toner, mag|reserve|revive|reloading.</summary>
        public static List<int> PackPlayers(GdDict<int, long[]> ps)
        {
            var o = new List<int>();
            foreach (var kv in ps)
            {
                long[] a = kv.Value;
                o.Add(kv.Key);
                o.Add(unchecked((int)a[0]));
                o.Add(unchecked((int)(a[1] | (a[2] << 4) | (a[3] << 8) | (GdMath.ClampI(a[4], 0, 63) << 12) | (a[5] << 18))));
                o.Add(unchecked((int)((a[6] + 1) | ((a[9] + 1) << 8) | ((a[10] + 1) << 16) | (GdMath.ClampI(a.Length > 13 ? a[13] : 0, 0, 7) << 24))));
                o.Add(unchecked((int)(GdMath.ClampI(a[7] + 1, 0, 1023) | (GdMath.ClampI(a[11] + 1, 0, 2047) << 10) | (GdMath.ClampI(a[8], 0, 100) << 21) | (a[12] << 28))));
            }
            return o;
        }

        /// <summary>game.gd:4515-4526 _unpack_players: the packed ints back into 14 numbers per player.</summary>
        public static GdDict<int, long[]> UnpackPlayers(IReadOnlyList<int> b)
        {
            var o = new GdDict<int, long[]>();
            for (int i = 0; i < b.Count - 4; i += 5)
            {
                long f = b[i + 2];
                long g = b[i + 4];
                long w = b[i + 3];
                o[b[i]] = new long[] { b[i + 1], f & 15, (f >> 4) & 15, (f >> 8) & 15, (f >> 12) & 63, (f >> 18) & 255,
                    (w & 255) - 1, (g & 1023) - 1, (g >> 21) & 127, ((w >> 8) & 255) - 1, ((w >> 16) & 255) - 1,
                    ((g >> 10) & 2047) - 1, (g >> 28) & 1, (w >> 24) & 7 };
            }
            return o;
        }
    }
}
