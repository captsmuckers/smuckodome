using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-34..37, scripts/modes/lunch_ui.gd 1575-2037 as data: what the Lunch Wars HUD shows this frame, built from the
    /// client state (R.Cs: the host's own, a client's rebuilt from the two channels) and what this window sees (bodies,
    /// streamed toys, pings). The panels (LunchHud) only draw it. Words only as names, numbers and key chips (the owner's
    /// rule: no hero-card or tooltip body text, no instruction lines).
    /// <list type="bullet">
    /// <item>Bottom: portrait (hero colour, short name, level, XP, unspent points), BISCUIT's card for WOOF WES, HP (shield)
    /// and energy, the 4 abilities (key chip, rank pips, cooldown, energy cost, learn "+", the signature's lock), 6 item
    /// slots (cooldown, stacks), the wallet and income.</item>
    /// <item>Left: teammates (hero, level, HP, nap countdown, ult ready). Top: towers per team, KOs, the wave line.</item>
    /// <item>The minimap (with the team's fog), the nap card, the channel bar, the pick countdown and the hero card of the
    /// HERO LOCKER under your crosshair, the Tab scoreboard.</item>
    /// </list>
    /// </summary>
    public sealed class LunchHudModel
    {
        public static readonly Rgba GOLD = new Rgba(1, 0.85f, 0.25f);
        public static readonly Rgba MONEY_GREEN = new Rgba(0.7f, 1.0f, 0.65f);
        public static readonly Rgba ENERGY_C = new Rgba(0.35f, 0.7f, 1.0f);
        static readonly Rgba HpGreen = new Rgba(0.3f, 0.8f, 0.35f), HpRed = new Rgba(1.0f, 0.35f, 0.25f), Grey = new Rgba(0.5f, 0.5f, 0.55f);
        static readonly string[] PadKeys = { "LT", "X", "B", "Y" };
        /// <summary>lunch_ui.gd:38 AB_KEYS: the actions behind the first three ability keys (the fourth is the raw F).</summary>
        public static readonly string[] AbKeys = { "rotate", "use", "reload", "" };

        /// <summary>lunch_ui.gd:1776-1781 _cap: RMB / LMB, else the key's name cut to 5.</summary>
        public static string Cap(string t) => t.StartsWith("Right", StringComparison.Ordinal) ? "RMB" : t.StartsWith("Left", StringComparison.Ordinal) ? "LMB" : (t.Length > 5 ? t.Substring(0, 5) : t);

        /// <summary>lunch_ui.gd:1690: ability k's key on the keyboard, from the action's binding (hud.key_of: follows
        /// Settings > Controls once rebinding lands), F for the fourth.</summary>
        public static string KbKey(int k) => k < 3 ? Cap(SmuckoDome.Game.UI.PromptText.KeyOf(AbKeys[k], false)) : "F";
        /// <summary>lunch_ui.gd MAP / MAP_SIZE: the field (x -55..55, z -21..15) on a 300 x 102 card.</summary>
        public const float MAP_X = -55f, MAP_Z = -21f, MAP_W = 110f, MAP_H = 36f, MAP_PX_W = 300f, MAP_PX_H = 102f;
        public const double VISION_KID = 12.0, VISION_TOY = 8.0, VISION_TOWER = 10.0, VISION_PET = 15.0;
        static readonly string[] PET_NAMES = { "BISCUIT", "Neighbour Dog", "Alley Cat" };

        public sealed class Ability
        {
            public string Icon = "", Name = "", Key = "", Pips = "", CdText = "";
            public int Rank, MaxRank;
            public double CdFrac;
            public long Cost;
            public bool Lit, Low, Plus, Lock, Shown;
            public Rgba Border;
        }

        public sealed class Slot
        {
            public string Key = "", Name = "", CdText = "", Stack = "";
            public double CdFrac;
            public bool Active, PadPick;
            public Rgba C;
        }

        public sealed class Mate
        {
            public int Pid, Lv;
            public string Short = "", Name = "", Nap = "";
            public double Hp;
            public bool Ult;
            public Rgba C, Ring, Fill;
        }

        public sealed class Dot
        {
            public float X, Y, R;
            public Rgba C;
            public Rgba? Ring;
            public string Kind = "";   // kid / me / toy / tower / home / broken / ping / scout
        }

        public sealed class BoardRow
        {
            public int Pid, Lv, K, D, A;
            public string Short = "", Name = "", Nw = "";
            public string[] Items = new string[6];
            public bool Me;
            public Rgba C;
        }

        public sealed class BoardTeam
        {
            public string Kos = "", Towers = "", Walls = "";
            public readonly List<BoardRow> Rows = new List<BoardRow>();
        }

        public sealed class HeroCard
        {
            public string Name = "", Sub = "";
            public Rgba C;
            public readonly List<(string Icon, string Line)> Rows = new List<(string, string)>();
        }

        // ------------------------------------------------------------------ what is shown
        public bool Playing;
        public int Me, Team = -1, Hero = -1;
        // bottom
        public string Short = "?";
        public Rgba HeroC = Grey, Ring;
        public int Lv = 1, Pts;
        public double Xp;
        public bool Pet;
        public double PetHp;
        public string PetNap = "", PetSum = "";
        public string HpText = "", EnText = "";
        public double HpFrac = 1.0, EnFrac = 1.0, ShieldFrom, ShieldLen;
        public bool Shield;
        public Rgba HpFill = HpGreen;
        public readonly Ability[] Abilities = { new Ability(), new Ability(), new Ability(), new Ability() };
        public readonly Slot[] Slots = { new Slot(), new Slot(), new Slot(), new Slot(), new Slot(), new Slot() };
        public string Wallet = "$0", Income = "";
        // left / top
        public readonly List<Mate> Mates = new List<Mate>();
        public readonly long[][] Towers = { new long[5], new long[5] };
        public string Kos = "", Wave = "";
        // centre cards
        public string Nap = "", Wake = "", Chan = "", PickChip = "";
        public bool WakeLit;
        public double ChanFrac;
        public HeroCard? Card;
        // the minimap and the board
        public readonly List<Dot> Map = new List<Dot>();
        public readonly BoardTeam[] Board = { new BoardTeam(), new BoardTeam() };
        public bool BoardOk;

        /// <summary>What this window sees: kids' bodies, toys (the host's own, a client's streamed ones), live pings.</summary>
        public sealed class World
        {
            public readonly List<(int Pid, Vec3 Pos, int Team, string Name, bool Vis)> Kids = new List<(int, Vec3, int, string, bool)>();
            public readonly List<(Vec3 Pos, string Name, int Eid, int Pct)> Toys = new List<(Vec3, string, int, int)>();
            public readonly List<(Vec3 At, int K, double Age)> Pings = new List<(Vec3, int, double)>();
        }

        /// <summary>lunch_ui.gd hero_short: the last word of the hero's name.</summary>
        public static string HeroShort(LunchHero h)
        {
            var p = h.Name.Split(' ');
            return p[p.Length - 1];
        }

        static string Left(string s, int n) => s.Length > n ? s.Substring(0, n) : s;
        static int Ceil(double v) => (int)Math.Ceiling(v);
        static LunchHero? HeroAt(int hi) => hi >= 0 && hi < LunchHeroes.HEROES.Length ? LunchHeroes.HEROES[hi] : null;

        /// <summary>lunch_ui.gd _mmss.</summary>
        public static string Mmss(int s) => s / 60 + ":" + (s % 60).ToString("00");

        /// <summary>lunch_wars.gd client_max_hp: the hero and level from the slow channel, the items' HP.</summary>
        public static int MaxHp(LunchCs cs, int pid)
        {
            if (!cs.Kids.TryGetValue(pid, out var k) || HeroAt(k.H) is not LunchHero h)
                return 250;
            double mx = h.Hp + h.Hpl * (k.Lv - 1);
            foreach (int i in k.It)
                if (i > 0 && i - 1 < LunchItems.Order.Length && LunchItems.Items.TryGetValue(LunchItems.Order[i - 1], out var it))
                    mx += it.Stats.Get("hp", 0.0);
            return (int)mx;
        }

        /// <summary>The whole HUD for kid `me` (lunch_ui.gd _ui_tick, _bottom, _mates_tick, _draw_top, _draw_map,
        /// _pick_card_tick, _board_tick). hover: the world button under your crosshair ("m|pick.T.HI" shows that hero's card).</summary>
        // ------------------------------------------------------------------ tooltips (lunch_ui.gd 1966-2036, head and numbers)

        /// <summary>A tooltip card: the icon, the head, the sub line, the number chips and one more line of numbers (the
        /// owner rule cuts Godot's body text; the SELL price and an item's ACTIVE name / cooldown stay).</summary>
        public sealed class TipCard
        {
            public string Icon = "", Head = "", Sub = "", Chips = "", Extra = "";
        }

        /// <summary>lunch_ui.gd:2003-2008 _ranks: each rank's value, mine in brackets ("10/[20]/30").</summary>
        public static string Ranks(double[] v, int r)
        {
            var o = new List<string>();
            for (int i = 0; i < v.Length; i++)
            {
                string s = v[i] == Math.Floor(v[i]) ? ((long)v[i]).ToString() : GdFormat.Str(Math.Round(v[i] / 0.1) * 0.1);
                o.Add(i == r - 1 ? "[" + s + "]" : s);
            }
            return string.Join("/", o);
        }

        /// <summary>lunch_ui.gd:2011-2029 _item_tip (the head, the recipe or PART / a stack, the stat chips; the active's name
        /// and cooldown instead of its tip text, then extra).</summary>
        public static TipCard ItemTip(string key, string extra)
        {
            var itd = LunchItems.Items[key];
            var t = new TipCard { Icon = key, Head = itd.Name + "   $" + LunchItems.Total(key) };
            if (itd.Parts.Length > 0)
            {
                var names = new List<string>();
                foreach (var pk in itd.Parts)
                    names.Add(LunchItems.Items[pk].Name);
                t.Sub = string.Join(" + ", names) + "  +  $" + itd.Fee;
            }
            else
                t.Sub = itd.Stack <= 0 ? "PART" : "x" + itd.Stack + " A STACK";
            t.Chips = string.Join("   ", LunchItems.Chips(key));
            var lines = new List<string>();
            if (itd.Active != null)
                lines.Add("ACTIVE " + itd.Active.Name + " (" + (long)itd.Active.Cd + " s)");
            if (extra != "")
                lines.Add(extra);
            t.Extra = string.Join("\n", lines);
            return t;
        }

        /// <summary>lunch_ui.gd:1966-2000 _tip_tick's card for a hover key: "ab:k" (my ability k: name, key, rank, signature /
        /// ultimate, power / cooldown per rank, energy, reach), "it:k" (my item slot k: the item and its sell price), "shop:key"
        /// (a shop cell). Null: nothing to say.</summary>
        public static TipCard? TipFor(LunchCs? cs, int me, string hover, bool pad, bool shopOpen)
        {
            if (cs == null || hover == "")
                return null;
            var parts = hover.Split(':');
            var kd = cs.Kids.TryGetValue(me, out var k0) ? k0 : new LunchCsKid();
            var mine = cs.Me ?? new LunchCsMe();
            switch (parts[0])
            {
                case "ab":
                {
                    if (kd.H < 0 || parts.Length < 2)
                        return null;
                    var hero = LunchHeroes.HEROES[kd.H];
                    int k = int.Parse(parts[1]);
                    var ab = LunchHeroes.AbOf(hero, k);
                    int r = mine.Rk[k];
                    string tag = LunchHeroes.SLOTS[k] == hero.Sig ? "  ·  SIGNATURE (LV 3)" : (k == 3 ? "  ·  ULTIMATE (LV 6/11/15)" : "");
                    return new TipCard
                    {
                        Icon = ab.Icon, Head = ab.Name, Sub = "[" + KbKey(k) + "]  RANK " + r + "/" + (k == 3 ? 3 : 4) + tag,
                        Chips = "POWER " + Ranks(ab.Pow, r) + "   ·   CD " + Ranks(ab.Cd, r) + " s   ·   " + ab.En + " ENERGY" + (ab.R > 0.0 ? "   ·   " + (long)ab.R + " m" : ""),
                    };
                }
                case "it":
                {
                    if (parts.Length < 2)
                        return null;
                    int k2 = int.Parse(parts[1]);
                    if (k2 >= kd.It.Length || kd.It[k2] <= 0)
                        return null;
                    string key = LunchItems.Order[kd.It[k2] - 1];
                    return ItemTip(key, "[" + (pad && shopOpen ? "R3" : (k2 + 1).ToString()) + "]  SELL $" + (long)(LunchItems.Total(key) * LunchItems.SellBack));
                }
                case "shop":
                    return parts.Length > 1 && LunchItems.Items.Has(parts[1]) ? ItemTip(parts[1], "") : null;
            }
            return null;
        }

        public static LunchHudModel Build(LunchCs? cs, int me, World w, bool pad, string hover, int padSlot = 0, bool practice = false, Func<int, string>? nameOf = null)
        {
            var m = new LunchHudModel { Me = me };
            if (cs == null)
                return m;
            int myTeam = -1;
            foreach (var k in w.Kids)
                if (k.Pid == me)
                    myTeam = k.Team;
            m.Playing = myTeam >= 0;
            m.Team = myTeam;
            m.Top(cs);
            m.MapOf(cs, w, myTeam, me);
            m.BoardOf(cs, me, nameOf);
            if (!m.Playing)
                return m;
            int t = Math.Clamp(myTeam, 0, 1);
            m.Bottom(cs, me, t, pad, padSlot, practice);
            m.MatesOf(cs, w, me, t);
            var mine = cs.Me;
            long nap = cs.Nap.Get(me, 0L);
            if (nap > 0)
            {
                m.Nap = "NAP  " + nap;
                double bbr = mine?.Bb ?? 0.0;
                long bbc = mine?.Bbc ?? 0;
                m.Wake = bbr <= cs.Clk ? "[" + (pad ? "L3" : "B") + "] WAKE UP  $" + bbc : "WAKE UP " + Ceil(bbr - cs.Clk) + "s";
                m.WakeLit = bbr <= cs.Clk && (mine?.W ?? 0) >= bbc;
            }
            if (mine != null && mine.Ch > 0)
            {
                m.Chan = mine.Ch == 1 ? "RECALL" : "COMING!";
                m.ChanFrac = mine.Chp / 100.0;
            }
            if (cs.Pick)
            {
                int left = Math.Max(0, Ceil(LunchRules.PICK_TIME - cs.Clk));
                m.PickChip = (cs.Kids.TryGetValue(me, out var kd) && kd.H >= 0 ? "GATES OPEN IN " : "PICK A HERO  ") + Mmss(left);
                // lunch_ui.gd _pick_card_tick: the HERO LOCKER under your crosshair
                int bar = hover.IndexOf('|');
                string bid = bar >= 0 ? hover.Substring(bar + 1) : hover;
                if (bid.StartsWith("pick.", StringComparison.Ordinal))
                {
                    var parts = bid.Split('.');
                    if (parts.Length >= 3 && int.TryParse(parts[2], out int hi) && HeroAt(hi) != null)
                        m.Card = CardOf(hi);
                }
            }
            return m;
        }

        /// <summary>lunch_ui.gd 1914-1925 _show_hero_card: icon, name, numbers (the tip lines are cut: owner rule).</summary>
        public static HeroCard CardOf(int hi)
        {
            var h = LunchHeroes.HEROES[hi];
            var c = new HeroCard { Name = h.Name, C = h.C.Lightened(0.3f) };
            c.Sub = h.Role + "  ·  " + (long)h.Hp + " HP  ·  " + (long)h.Dmg + " DMG  ·  " + (h.Ranged ? "RANGED" : "MELEE") + " " + (long)h.Rng + " m"
                + (h.Passive != null ? "  ·  " + h.Passive : "");
            for (int k = 0; k < 4; k++)
            {
                var ab = LunchHeroes.AbOf(h, k);
                string tag = LunchHeroes.SLOTS[k] == h.Sig ? "  (SIGNATURE)" : (k == 3 ? "  (ULTIMATE)" : "");
                c.Rows.Add((ab.Icon, "[" + KbKey(k) + "] " + ab.Name + tag));
            }
            return c;
        }

        void Bottom(LunchCs cs, int me, int t, bool pad, int padSlot, bool practice)
        {
            var mine = cs.Me ?? new LunchCsMe();
            var kd = cs.Kids.TryGetValue(me, out var k0) ? k0 : new LunchCsKid();
            var hero = HeroAt(kd.H);
            Hero = hero != null ? kd.H : -1;
            Lv = Math.Max(1, kd.Lv);
            HeroC = hero != null ? hero.C.Darkened(0.15f) : Grey;
            Ring = LunchRules.TEAM_COLORS[t].Lightened(0.2f);
            Short = hero != null ? HeroShort(hero) : "?";
            Xp = mine.Xp / 100.0;
            Pet = hero != null && hero.Id == "wes";
            if (Pet)
            {
                long php = mine.Pet[0];
                PetHp = php != 255 ? php / 100.0 : 0.0;
                PetNap = php == 255 ? mine.Pet[1].ToString() : "";
                PetSum = mine.Pet[2] > 0 ? "+" + mine.Pet[2] : "";
            }
            Pts = hero != null ? (int)mine.Pts : 0;
            int mx = MaxHp(cs, me);
            long pct = cs.Hp.Get(me, 100L);
            HpText = (int)Math.Round(mx * pct / 100.0) + " / " + mx;
            HpFrac = pct / 100.0;
            HpFill = pct < 30 ? HpRed : HpGreen;
            Shield = (cs.Fl.Get(me, 0L) & 1) != 0;
            if (Shield)
            {
                ShieldFrom = pct / 100.0 - 0.02;
                ShieldLen = Math.Min(0.25, 1.0 - pct / 100.0 + 0.08);
            }
            long en = mine.En, emx = Math.Max(1, mine.Emx);
            EnText = en + " / " + emx;
            EnFrac = (double)en / emx;
            for (int k = 0; k < 4; k++)
            {
                var a = Abilities[k];
                a.Shown = hero != null;
                if (hero == null)
                    continue;
                var ab = LunchHeroes.AbOf(hero, k);
                int r = mine.Rk[k];
                a.Icon = ab.Icon;
                a.Name = ab.Name;
                a.Key = pad ? (k == 3 && practice ? "UP" : PadKeys[k]) : KbKey(k);
                double cd = Math.Max(0.0, mine.Rd[k] - cs.Clk);
                double full = ab.Cd.Length > 0 ? ab.Cd[Math.Clamp(r - 1, 0, ab.Cd.Length - 1)] : 1.0;
                a.CdFrac = r > 0 ? Math.Clamp(cd / Math.Max(1.0, full), 0.0, 1.0) : 0.0;
                a.CdText = cd > 0.0 ? Ceil(cd).ToString() : "";
                a.Cost = ab.En;
                a.Low = en < ab.En && cd <= 0.0;
                a.Rank = r;
                a.MaxRank = k == 3 ? 3 : 4;
                a.Lit = r > 0 && cd <= 0.0 && !a.Low;
                a.Border = k < 3 ? hero.C.Lightened(0.2f) : GOLD;
                a.Plus = Pts > 0 && r < LunchHeroes.RankCap(hero, k, Lv);
                a.Lock = LunchHeroes.SLOTS[k] == hero.Sig && Lv < 3;
                a.Pips = new string('●', Math.Min(r, a.MaxRank)) + new string('○', Math.Max(0, a.MaxRank - r));
            }
            for (int k = 0; k < Slots.Length; k++)
            {
                var s = Slots[k];
                int ii = k < kd.It.Length ? kd.It[k] : 0;
                s.PadPick = pad && k == padSlot;
                if (ii > 0 && ii - 1 < LunchItems.Order.Length)
                {
                    string key = LunchItems.Order[ii - 1];
                    var it = LunchItems.Items[key];
                    s.Key = key;
                    s.Name = it.Name;
                    s.C = it.C;
                    s.Active = it.Active != null;
                    double cd = k < mine.Ird.Length ? Math.Max(0.0, mine.Ird[k] - cs.Clk) : 0.0;
                    double full = it.Active != null ? it.Active.Cd : 1.0;
                    s.CdFrac = Math.Clamp(cd / Math.Max(1.0, full), 0.0, 1.0);
                    s.CdText = cd > 0.0 ? Ceil(cd).ToString() : "";
                    s.Stack = it.Stack > 0 ? kd.St[k].ToString() : "";
                }
                else
                {
                    s.Key = s.Name = s.CdText = s.Stack = "";
                    s.CdFrac = 0.0;
                    s.Active = false;
                }
            }
            Wallet = "$" + mine.W;
            Income = "+$" + mine.Inc + " / 10s";
        }

        void MatesOf(LunchCs cs, World w, int me, int t)
        {
            foreach (var q in w.Kids)
            {
                if (q.Team != t || q.Pid == me)
                    continue;
                var kd = cs.Kids.TryGetValue(q.Pid, out var k0) ? k0 : new LunchCsKid();
                var hero = HeroAt(kd.H);
                long pct = cs.Hp.Get(q.Pid, 100L);
                long nap = cs.Nap.Get(q.Pid, 0L);
                Mates.Add(new Mate
                {
                    Pid = q.Pid, Lv = Math.Max(1, kd.Lv), Hp = pct / 100.0, Fill = pct >= 30 ? HpGreen : HpRed,
                    C = nap <= 0 ? (hero?.C ?? Grey).Darkened(0.15f) : new Rgba(0.25f, 0.25f, 0.3f), Ring = LunchRules.TEAM_COLORS[t].Lightened(0.2f),
                    Short = nap <= 0 && hero != null ? Left(HeroShort(hero), 4) : "", Nap = nap > 0 ? nap.ToString() : "",
                    Ult = (cs.Fl.Get(q.Pid, 0L) & 16) != 0, Name = Left(q.Name.Replace("Bot ", ""), 10),
                });
                if (Mates.Count >= 5)
                    break;
            }
        }

        /// <summary>lunch_ui.gd 1825-1861 _draw_top: towers per team (HP %, -1 = down), KOs, the wave line.</summary>
        void Top(LunchCs cs)
        {
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 5; i++)
                    Towers[t][i] = i < cs.Tw[t].Length ? cs.Tw[t][i] : -1;
            Kos = cs.Kos[0] + "  ·  " + cs.Kos[1];
            if (cs.Pick)
            {
                Wave = "";   // (the hero pick's countdown sits right under: no waves yet)
                return;
            }
            int nw = Math.Max(0, Ceil(cs.Wave - cs.Clk));
            string wl = "WAVE " + cs.Wn + "  ·  NEXT " + nw;
            if (cs.Recess)
                wl = "RECESS!  " + wl;
            if (cs.Truck > cs.Clk)
                wl += "  ·  TRUCK " + Mmss(Ceil(cs.Truck - cs.Clk));
            else if (cs.Clk >= 480.0)
                wl += "  ·  TRUCK UP!";
            Wave = wl;
        }

        /// <summary>lunch_ui.gd _mp: field x / z to the minimap's pixels.</summary>
        public static Vec2 Mp(double x, double z) => new Vec2((float)((x - MAP_X) / MAP_W * MAP_PX_W), (float)((z - MAP_Z) / MAP_H * MAP_PX_H));

        static bool IsPet(string nm)
        {
            foreach (var k in PET_NAMES)
                if (nm.Contains(k))
                    return true;
            return false;
        }

        /// <summary>lunch_ui.gd 1921-1933 _seen: team t sees a spot in its own yard, or near any of its eyes.</summary>
        public static bool Seen(List<(Vec2 At, double R)> eyes, Vec3 pos, int t)
        {
            if (LunchRules.InYard(pos, t))
                return true;
            var p2 = new Vec2(pos.X, pos.Z);
            foreach (var (at, r) in eyes)
                if (Vec2.DistanceSquared(at, p2) <= r * r)
                    return true;
            return false;
        }

        void Add(string kind, Vec2 at, float r, Rgba c, Rgba? ring = null) => Map.Add(new Dot { Kind = kind, X = at.X, Y = at.Y, R = r, C = c, Ring = ring });

        /// <summary>lunch_ui.gd 1868-1919 _draw_map: homes, towers up, broken lanes; your team's toys (pets as scouts), and the
        /// enemy's toys and kids only where your team sees (kids, toys, towers, the yard, pets further); you; the pings.</summary>
        void MapOf(LunchCs cs, World w, int myT, int me)
        {
            for (int t = 0; t < 2; t++)
            {
                var c = LunchRules.TEAM_COLORS[t];
                Add("home", Mp(-LunchRules.F(t) * LunchRules.HOME.X, LunchRules.HOME.Y), 6f, c.Darkened(0.2f), new Rgba(1, 1, 1));
                for (int i = 0; i < LunchRules.TOWERS.Length && i < 5; i++)
                    if (cs.Tw[t][i] >= 0)
                    {
                        var tp = LunchRules.TOWERS[i].Pos;
                        Add("tower", Mp(-LunchRules.F(t) * tp.X, tp.Y), 3.5f, c.Lightened(0.35f), new Rgba(0, 0, 0));
                    }
                for (int lane = 0; lane < 2; lane++)
                    if (cs.Broken[t][lane])
                        Add("broken", Mp(-LunchRules.F(t) * 30.0, lane == 0 ? 0.0 : LunchRules.ALLEY_Z), 2f, new Rgba(1, 0.2f, 0.15f));
            }
            var eyes = new List<(Vec2, double)>();
            if (myT >= 0)
            {
                foreach (var q in w.Kids)
                    if (q.Team == myT)
                        eyes.Add((new Vec2(q.Pos.X, q.Pos.Z), VISION_KID));
                for (int i = 0; i < LunchRules.TOWERS.Length && i < 5; i++)
                    if (cs.Tw[myT][i] >= 0)
                    {
                        var tp = LunchRules.TOWERS[i].Pos;
                        eyes.Add((new Vec2((float)(-LunchRules.F(myT) * tp.X), tp.Y), VISION_TOWER));
                    }
            }
            var cols = new[] { LunchRules.TEAM_COLORS[0].Lightened(0.3f), LunchRules.TEAM_COLORS[1].Lightened(0.3f) };
            var foes = new List<(Vec3, Rgba)>();
            foreach (var (pos, nm, _, _) in w.Toys)
            {
                int et = nm.StartsWith(LunchRules.TEAM_NAMES[0]) ? 0 : (nm.StartsWith(LunchRules.TEAM_NAMES[1]) ? 1 : -1);
                var tc = et >= 0 ? cols[et] : new Rgba(1, 0.85f, 0.3f);
                if (et == myT && myT >= 0)
                {
                    bool pet = IsPet(nm);
                    eyes.Add((new Vec2(pos.X, pos.Z), pet ? VISION_PET : VISION_TOY));
                    Add("toy", Mp(pos.X, pos.Z), 1.5f, tc);
                    if (pet)
                        Add("scout", Mp(pos.X, pos.Z), (float)(VISION_PET / MAP_W * MAP_PX_W), new Rgba(1, 1, 1, 0.35f));
                }
                else
                    foes.Add((pos, tc));
            }
            foreach (var (pos, tc) in foes)
                if (myT < 0 || Seen(eyes, pos, myT))
                    Add("toy", Mp(pos.X, pos.Z), 1.5f, tc);
            foreach (var q in w.Kids)
            {
                if (q.Team < 0 || !q.Vis)
                    continue;
                if (myT >= 0 && q.Team != myT && !Seen(eyes, q.Pos, myT))
                    continue;
                bool isMe = q.Pid == me;
                Add(isMe ? "me" : "kid", Mp(q.Pos.X, q.Pos.Z), isMe ? 5f : 3.8f, LunchRules.TEAM_COLORS[Math.Clamp(q.Team, 0, 1)], isMe ? new Rgba(1, 1, 1) : new Rgba(0, 0, 0));
            }
            foreach (var (at, k, age) in w.Pings)
            {
                var c = LunchWorldFx.PING_COL[Math.Clamp(k, 0, 3)];
                if (!SmuckoDome.Game.Feel.Flashing.Reduced)
                {
                    double f = age % 1.0;
                    Add("ping", Mp(at.X, at.Z), (float)(4.0 + 6.0 * f), new Rgba(c.R, c.G, c.B, (float)(1.0 - f)), c);
                    continue;
                }
                // (one ring that comes up, stays and fades with the ping: it doesn't pulse)
                double a = Math.Clamp(0.4 + age, 0.0, 1.0) * Math.Clamp((LunchWorldFx.PING_LIFE - age) / 0.8, 0.0, 1.0);
                Add("ping", Mp(at.X, at.Z), 7.0f, new Rgba(c.R, c.G, c.B, (float)(0.55 * a)), c);
            }
        }

        // ------------------------------------------------------------------ floating bars and the clutter rule (lunch_ui.gd 1399-1490, 2288-2355)

        /// <summary>A floating bar: over a kid (team HP, level badge, shield, status pips) or a hurt toy (thin).</summary>
        public sealed class Bar
        {
            public int Id;
            public bool Kid;
            public Vec3 At;
            public double Pct;
            public int Team;
            public string Lv = "";
            public bool Shield, Hidden;
            /// <summary>slowed, floating / stunned, NOT NAP TIME, sneaking (your team only).</summary>
            public readonly bool[] Pips = new bool[4];
            public float Alpha = 1f;
            public Rgba Fill;
        }

        /// <summary>lunch_ui.gd TAG_NEAR / RECT_PAD.</summary>
        public const double TAG_NEAR = 14.0, RECT_PAD = 14.0;

        /// <summary>lunch_ui.gd _tcol: a team's colour (2 = the neutral camps: gold).</summary>
        public static Rgba TeamCol(int t) => t == 0 || t == 1 ? LunchRules.TEAM_COLORS[t] : new Rgba(1.0f, 0.8f, 0.25f);

        /// <summary>lunch_ui.gd _set_bar's colour: the team's, lighter; under 30 % towards yellow.</summary>
        public static Rgba BarCol(int team, double pct, float a)
        {
            var c = TeamCol(team).Lightened(0.15);
            if (pct < 0.3)
                c = c.Lerp(new Rgba(1, 0.95f, 0.3f), 0.35);
            return new Rgba(c.R, c.G, c.B, a);
        }

        /// <summary>lunch_ui.gd _bars_tick / _toy_bars_tick: a bar over every kid on a team (1.35 m up; fainter at full HP;
        /// an enemy SNEAKing farther than 4 m from you: none), and one over every hurt toy (0.6 m up, 220 at most).</summary>
        public static List<Bar> Bars(LunchCs? cs, World w, int me)
        {
            var o = new List<Bar>();
            int myTeam = -1;
            Vec3 myPos = default;
            bool haveMe = false;
            foreach (var k in w.Kids)
                if (k.Pid == me)
                {
                    myTeam = k.Team;
                    myPos = k.Pos;
                    haveMe = true;
                }
            foreach (var q in w.Kids)
            {
                if (q.Team < 0)
                    continue;
                long pct = cs != null ? cs.Hp.Get(q.Pid, 100L) : 100L;
                long f = cs != null ? cs.Fl.Get(q.Pid, 0L) : 0L;
                var b = new Bar
                {
                    Id = q.Pid, Kid = true, At = q.Pos + new Vec3(0, 1.35f, 0), Pct = pct / 100.0, Team = q.Team, Shield = (f & 1) != 0,
                    Lv = (cs != null && cs.Kids.TryGetValue(q.Pid, out var kd) ? Math.Max(1, kd.Lv) : 1).ToString(), Alpha = pct >= 100 ? 0.6f : 1f,
                };
                b.Hidden = (f & 4) != 0 && q.Team != myTeam && haveMe && Vec3.Distance(myPos, q.Pos) > 4f;
                b.Pips[0] = (f & 2) != 0;
                b.Pips[1] = (f & 8) != 0;
                b.Pips[2] = (f & 32) != 0;
                b.Pips[3] = (f & 4) != 0 && q.Team == myTeam;
                b.Fill = BarCol(q.Team, b.Pct, b.Alpha);
                o.Add(b);
            }
            int toys = 0;
            foreach (var (pos, nm, eid, pct) in w.Toys)
            {
                if (pct >= 100 || toys >= 220)
                    continue;
                toys++;
                int team = nm.StartsWith(LunchRules.TEAM_NAMES[0]) ? 0 : (nm.StartsWith(LunchRules.TEAM_NAMES[1]) ? 1 : 2);
                o.Add(new Bar { Id = eid, Kid = false, At = pos + new Vec3(0, 0.6f, 0), Pct = pct / 100.0, Team = team, Fill = BarCol(team, pct / 100.0, 1f) });
            }
            return o;
        }

        /// <summary>lunch_ui.gd _hud_rects: each HUD card grown by RECT_PAD (18 more on top: a bar's badge sits over its
        /// point), the teammates' rows by RECT_PAD, and the top strip (the clock, bars, towers): 690 x 130 centred.</summary>
        public static List<(float X, float Y, float W, float H)> CoverRects(IEnumerable<(float X, float Y, float W, float H)> cards,
            IEnumerable<(float X, float Y, float W, float H)> rows, float screenW)
        {
            float p = (float)RECT_PAD;
            var o = new List<(float, float, float, float)>();
            foreach (var (x, y, w, h) in cards)
                o.Add((x - p, y - p - 18f, w + 2 * p, h + 2 * p + 18f));
            foreach (var (x, y, w, h) in rows)
                o.Add((x - p, y - p, w + 2 * p, h + 2 * p));
            o.Add((screenW * 0.5f - 345f, 0f, 690f, 130f));
            return o;
        }

        /// <summary>lunch_ui.gd covered: a screen point under any HUD rect (no clutter behind the HUD).</summary>
        public static bool Covered(List<(float X, float Y, float W, float H)> rects, float sx, float sy)
        {
            foreach (var (x, y, w, h) in rects)
                if (sx >= x && sx <= x + w && sy >= y && sy <= y + h)
                    return true;
            return false;
        }

        /// <summary>lunch_ui.gd _board_tick: per team KOs, towers and walls left, and a row per kid (sorted by id).</summary>
        void BoardOf(LunchCs cs, int me, Func<int, string>? nameOf)
        {
            BoardOk = !cs.Pick;
            var by = new[] { new List<int>(), new List<int>() };
            foreach (var kv in cs.Kids)
                by[Math.Clamp(kv.Value.T, 0, 1)].Add(kv.Key);
            for (int t = 0; t < 2; t++)
            {
                int up = 0;
                foreach (long hp in cs.Tw[t])
                    if (hp >= 0)
                        up++;
                var b = Board[t];
                b.Kos = cs.Kos[t].ToString();
                b.Towers = up + "/5";
                b.Walls = cs.Walls[t] + "/12";
                by[t].Sort();
                foreach (int pid in by[t])
                {
                    if (b.Rows.Count >= 6)
                        break;
                    var kd = cs.Kids[pid];
                    var hero = HeroAt(kd.H);
                    var row = new BoardRow
                    {
                        Pid = pid, Lv = kd.Lv, K = kd.K, D = kd.D, A = kd.A, Me = pid == me, C = (hero?.C ?? Grey).Darkened(0.15f),
                        Short = hero != null ? Left(HeroShort(hero), 4) : "?", Name = (nameOf?.Invoke(pid) ?? "").Replace("Bot ", ""),
                        Nw = kd.Nw >= 1000 ? "$" + (kd.Nw / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "k" : "$" + kd.Nw,
                    };
                    for (int i = 0; i < 6; i++)
                    {
                        int ii = i < kd.It.Length ? kd.It[i] - 1 : -1;
                        row.Items[i] = ii >= 0 && ii < LunchItems.Order.Length ? LunchItems.Order[ii] : "";
                    }
                    b.Rows.Add(row);
                }
            }
        }
    }
}
