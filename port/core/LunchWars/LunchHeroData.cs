using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// scripts/modes/lunch_heroes.gd 1-226 (P4-LW-02): the constants, the HEROES roster, rank rules and the kid state
    /// (kid / hero_of / points / can_rank / rank_up / set_hero). The rest of the module: LunchHeroes.Stats / .Tick /
    /// .Cast / .Attack / .Bots.
    /// </summary>
    public sealed partial class LunchHeroes
    {
        public const int MAX_LV = 15;
        public const double CARRY_RECESS = 1.0;
        public const double CARRY_SPEED = 0.9;
        /// <summary>Total XP to reach level i + 1 (index 0 = level 1).</summary>
        public static readonly long[] XP_TOTAL = { 0, 90, 215, 360, 530, 720, 935, 1170, 1430, 1715, 2020, 2350, 2700, 3075, 3470 };
        public static readonly string[] SLOTS = { "q", "e", "r", "f" };
        public const double BOT_DMG = 0.85;
        public const double BOT_BLDG = 0.75;
        public const double ABIL_BLDG = 0.5;
        public const double SLAP_BLDG = 0.6;
        public const double ENERGY = 100.0;
        public const double ENERGY_LV = 5.0;
        public const double REGEN_HP = 1.0;
        public const double WIND_MELEE = 0.12;
        public const double WIND_RANGED = 0.1;
        public const double LUNGE = 2.6;
        public const double CRIT_MUL = 1.75;
        public const int BIG_ROCK_EVERY = 5;
        public const double CLEAVE = 0.35;
        public const double CLEAVE_R = 1.8;
        public const double SOUR_T = 3.0;
        public const double SOUR_HEAL = 0.5;
        public const double THORNS = 0.25;
        public const double TIMEOUT_T = 1.5;
        public const double POP_FLOAT = 0.6;
        public const double TAUNT_R = 3.5;
        public static readonly double[] TAUNT_T = { 1.0, 1.25, 1.5, 1.75 };
        public const int HF_CRIT = 1;
        public const int HF_ABIL = 2;
        public const int HF_KILL = 4;
        public const int HF_BIG = 8;
        public const int HF_TOWER = 16;

        /// <summary>The roster (lunch_heroes.gd HEROES).</summary>
        public static readonly LunchHero[] HEROES =
        {
            new LunchHero
            {
                Id = "kev",
                Name = "BOX KEV",
                Role = "TANK",
                C = new Rgba(0.85f, 0.62f, 0.36f),
                Hp = 340.0,
                Hpl = 20.0,
                Dmg = 22.0,
                Dmgl = 2.0,
                Rng = 1.8,
                Acd = 0.9,
                Spd = 1.0,
                Reg = 2.5,
                Ranged = false,
                Sig = "q",
                Learn = new[] { "r", "e" },
                Order = new[] { "q", "r", "e" },
                Q = new LunchAbility { Name = "BOX BASH", Icon = "bash", Aim = "line", R = 6.0, Cd = new double[] { 14.0, 12.5, 11.0, 9.5 }, En = 30, Pow = new double[] { 50.0, 80.0, 110.0, 140.0 }, Tip = "Dash along your aim. The first enemy kid is knocked down for 1 s; toys in the way take x1.2." },
                E = new LunchAbility { Name = "NYAH NYAH!", Ar = 3.5, Icon = "taunt", Aim = "self", R = 3.5, Cd = new double[] { 16.0, 14.5, 13.0, 11.5 }, En = 35, Pow = new double[] { 60.0, 90.0, 120.0, 150.0 }, Tip = "Taunt everyone within 3.5 m for 1-1.75 s: enemy kids must hit you (no abilities) and are slowed, toys turn on you. Packing tape shields you for 3 s." },
                R = new LunchAbility { Name = "BELLY FLOP", Ar = 3.0, Icon = "flop", Aim = "self", R = 3.0, Cd = new double[] { 10.0, 9.0, 8.0, 7.0 }, En = 25, Pow = new double[] { 40.0, 70.0, 100.0, 130.0 }, Tip = "Slam the ground: damage around you (x2 to toys), knockback, 30% slow for 1.5 s." },
                F = new LunchAbility { Name = "FORT TIME", Ar = 2.2, Icon = "fort", Aim = "spot", R = 8.0, Cd = new double[] { 90.0, 75.0, 60.0 }, En = 70, Pow = new double[] { 3.0, 4.0, 5.0 }, Tip = "A cardboard fort drops on the spot: 4 panels in a ring for 3 / 4 / 5 s. Whoever is inside is boxed in." },
            },
            new LunchHero
            {
                Id = "bri",
                Name = "BAND-AID BRI",
                Role = "HEALER",
                C = new Rgba(1.0f, 0.55f, 0.65f),
                Hp = 250.0,
                Hpl = 15.0,
                Dmg = 18.0,
                Dmgl = 1.5,
                Rng = 7.0,
                Acd = 1.1,
                Spd = 1.0,
                Reg = 3.5,
                Ranged = true,
                Shot = "cotton",
                Sig = "q",
                Learn = new[] { "e", "r" },
                Order = new[] { "q", "e", "r" },
                Q = new LunchAbility { Name = "GROUP HUG", Ar = 4.5, Icon = "hug", Aim = "self", R = 4.5, Cd = new double[] { 14.0, 12.5, 11.0, 9.5 }, En = 35, Pow = new double[] { 60.0, 90.0, 120.0, 150.0 }, Tip = "Heal your teammates and your toys around you." },
                E = new LunchAbility { Name = "STICKER SHIELD", Icon = "sticker", Aim = "ally", R = 8.0, Cd = new double[] { 12.0, 11.0, 10.0, 9.0 }, En = 30, Pow = new double[] { 70.0, 110.0, 150.0, 190.0 }, Tip = "The teammate nearest your crosshair (else you) gets a shield for 4 s and loses slows." },
                R = new LunchAbility { Name = "JUICE SPLASH", Ar = 3.0, Icon = "juice", Aim = "spot", R = 8.0, Cd = new double[] { 10.0, 9.0, 8.0, 7.0 }, En = 30, Pow = new double[] { 40.0, 60.0, 80.0, 100.0 }, Tip = "A juice box bursts on the spot (3 m): teammates heal, enemies are slowed 25% for 2 s." },
                F = new LunchAbility { Name = "NOT NAP TIME", Ar = 12.0, Icon = "notnap", Aim = "self", R = 12.0, Cd = new double[] { 120.0, 105.0, 90.0 }, En = 80, Pow = new double[] { 200.0, 280.0, 360.0 }, Tip = "Teammates near you heal over 4-5 s, and nobody in it can be knocked out (they stay at 1 HP)." },
            },
            new LunchHero
            {
                Id = "sadie",
                Name = "SLINGSHOT SADIE",
                Role = "RANGED",
                Passive = "BIG ROCK: every 5th shot crits",
                C = new Rgba(0.55f, 0.85f, 0.45f),
                Hp = 220.0,
                Hpl = 14.0,
                Dmg = 20.0,
                Dmgl = 2.0,
                Rng = 8.0,
                Acd = 0.9,
                Spd = 1.0,
                Reg = 2.5,
                Ranged = true,
                Shot = "pebble",
                Sig = "q",
                Learn = new[] { "e", "r" },
                Order = new[] { "q", "e", "r" },
                Q = new LunchAbility { Name = "PEA VOLLEY", Icon = "peas", Aim = "line", R = 6.0, Cd = new double[] { 9.0, 8.0, 7.0, 6.0 }, En = 25, Pow = new double[] { 30.0, 45.0, 60.0, 75.0 }, Tip = "3 peas in a cone; each one that hits deals the damage." },
                E = new LunchAbility { Name = "HOPSCOTCH", Icon = "hop", Aim = "line", R = 4.0, Cd = new double[] { 12.0, 10.5, 9.0, 7.5 }, En = 20, Pow = new double[] { 40.0, 60.0, 80.0, 100.0 }, Tip = "Hop the way you aim; your next shot within 3 s does extra damage." },
                R = new LunchAbility { Name = "MARBLE SPILL", Ar = 3.0, Icon = "marbles", Aim = "spot", R = 8.0, Cd = new double[] { 16.0, 14.5, 13.0, 11.5 }, En = 35, Pow = new double[] { 15.0, 25.0, 35.0, 45.0 }, Tip = "Marbles on a 3 m circle for 3 s: enemies slip (slow) and take damage every second." },
                F = new LunchAbility { Name = "SUPER SLINGSHOT", Icon = "slingshot", Aim = "line", R = 25.0, Cd = new double[] { 70.0, 60.0, 50.0 }, En = 60, Pow = new double[] { 250.0, 350.0, 450.0 }, Tip = "A long line shot: big damage to the first kid it meets (toys don't stop it) and a huge knockback. Everyone sees the aim line for 0.4 s before it flies." },
            },
            new LunchHero
            {
                Id = "pip",
                Name = "PJ PIP",
                Role = "MELEE",
                C = new Rgba(0.55f, 0.6f, 1.0f),
                Hp = 250.0,
                Hpl = 16.0,
                Dmg = 25.0,
                Dmgl = 2.0,
                Rng = 1.8,
                Acd = 0.8,
                Spd = 1.08,
                Reg = 2.5,
                Ranged = false,
                Sig = "q",
                Learn = new[] { "r", "e" },
                Order = new[] { "q", "r", "e" },
                Q = new LunchAbility { Name = "PILLOW SMACK", Icon = "pillow", Aim = "self", R = 0.0, Cd = new double[] { 8.0, 7.0, 6.0, 5.0 }, En = 20, Pow = new double[] { 60.0, 90.0, 120.0, 150.0 }, Tip = "Your next hit within 4 s does extra damage and knocks back." },
                E = new LunchAbility { Name = "SNEAK", Icon = "sneak", Aim = "self", R = 0.0, Cd = new double[] { 22.0, 20.0, 18.0, 16.0 }, En = 35, Pow = new double[] { 3.0, 3.0, 3.0, 3.0 }, Tip = "3 s hidden from enemies further than 4 m (towers and toys ignore you), +20% speed. A hit out of it does +50%." },
                R = new LunchAbility { Name = "TACKLE", Icon = "tackle", Aim = "enemy", R = 6.0, Cd = new double[] { 14.0, 12.5, 11.0, 9.5 }, En = 30, Pow = new double[] { 50.0, 75.0, 100.0, 125.0 }, Tip = "Lunge at the enemy kid nearest your crosshair: damage and a 0.5 s stun." },
                F = new LunchAbility { Name = "PILLOW FIGHT", Icon = "pillowfight", Aim = "enemy", R = 10.0, Cd = new double[] { 80.0, 70.0, 60.0 }, En = 70, Pow = new double[] { 240.0, 330.0, 420.0 }, Tip = "Jump to an enemy kid and smack them 4 times over 1.2 s; they can't move meanwhile." },
            },
            new LunchHero
            {
                Id = "finn",
                Name = "FIZZY FINN",
                Role = "AREA",
                C = new Rgba(0.4f, 0.9f, 0.62f),
                Hp = 230.0,
                Hpl = 14.0,
                Dmg = 18.0,
                Dmgl = 1.5,
                Rng = 1.8,
                Acd = 1.0,
                Spd = 1.0,
                Reg = 3.5,
                Ranged = false,
                Sig = "q",
                Learn = new[] { "e", "r" },
                Order = new[] { "q", "e", "r" },
                Q = new LunchAbility { Name = "SODA GEYSER", Icon = "geyser", Aim = "line", R = 4.5, Cd = new double[] { 10.0, 9.0, 8.0, 7.0 }, En = 30, Pow = new double[] { 50.0, 80.0, 110.0, 140.0 }, Tip = "A fizzy cone blasts kids and toys back and shorts robots for 2 s." },
                E = new LunchAbility { Name = "FIZZ BOMB", Ar = 3.0, Icon = "fizzbomb", Aim = "spot", R = 10.0, Cd = new double[] { 12.0, 11.0, 10.0, 9.0 }, En = 35, Pow = new double[] { 70.0, 110.0, 150.0, 190.0 }, Tip = "Toss a bottle at the spot; it pops after 1 s (3 m)." },
                R = new LunchAbility { Name = "STATIC SOCKS", Ar = 5.0, Icon = "socks", Aim = "self", R = 5.0, Cd = new double[] { 14.0, 12.5, 11.0, 9.5 }, En = 30, Pow = new double[] { 40.0, 60.0, 80.0, 100.0 }, Tip = "Zap the 3 nearest enemies; robots and magnet tanks are stunned for 2 s." },
                F = new LunchAbility { Name = "VOLCANO PROJECT", Ar = 3.0, Icon = "volcano", Aim = "spot", R = 10.0, Cd = new double[] { 100.0, 90.0, 80.0 }, En = 80, Pow = new double[] { 60.0, 80.0, 100.0 }, Tip = "A vinegar volcano erupts on the spot for 5 s: damage every second (3 m) and enemies thrown up." },
            },
            new LunchHero
            {
                Id = "bea",
                Name = "BUILDER BEA",
                Role = "PUSHER",
                C = new Rgba(0.98f, 0.78f, 0.2f),
                Hp = 270.0,
                Hpl = 17.0,
                Dmg = 22.0,
                Dmgl = 1.5,
                Rng = 1.8,
                Acd = 0.9,
                Spd = 1.0,
                Reg = 3.0,
                Ranged = false,
                Bldg = 1.5,
                Sig = "e",
                Learn = new[] { "q", "r" },
                Order = new[] { "e", "q", "r" },
                Q = new LunchAbility { Name = "GLUE PUDDLE", Ar = 2.5, Icon = "glue", Aim = "line", R = 4.0, Cd = new double[] { 15.0, 13.5, 12.0, 10.5 }, En = 30, Pow = new double[] { 15.0, 22.0, 30.0, 38.0 }, Tip = "A glue puddle 4 m ahead for 5 s: enemies crawl and take damage every second (fliers ignore it)." },
                E = new LunchAbility { Name = "BLOCK TURRET", Ar = 0.7, Icon = "turret", Aim = "spot", R = 5.0, Cd = new double[] { 18.0, 16.5, 15.0, 13.5 }, En = 35, Pow = new double[] { 20.0, 30.0, 40.0, 50.0 }, Tip = "Build a block turret (300 HP) on the spot for 20 s: it shoots enemies (x2 vs buildings). 2 at most (3 at rank 4)." },
                R = new LunchAbility { Name = "RALLY", Ar = 8.0, Icon = "rally", Aim = "self", R = 8.0, Cd = new double[] { 16.0, 14.5, 13.0, 11.5 }, En = 25, Pow = new double[] { 30.0, 45.0, 60.0, 75.0 }, Tip = "Your toys near you get faster and hit harder (+%) for 5 s." },
                F = new LunchAbility { Name = "BIG BLOCK BUDDY", Icon = "golem", Aim = "self", R = 0.0, Cd = new double[] { 100.0, 90.0, 80.0 }, En = 70, Pow = new double[] { 700.0, 950.0, 1200.0 }, Tip = "A BRICK GOLEM on your side walks down the nearest lane for 40 / 50 / 60 s." },
            },
            new LunchHero
            {
                Id = "bo",
                Name = "BUBBLES BO",
                Role = "SUPPORT",
                C = new Rgba(0.62f, 0.85f, 1.0f),
                Hp = 270.0,
                Hpl = 16.0,
                Dmg = 18.0,
                Dmgl = 1.5,
                Rng = 7.0,
                Acd = 1.1,
                Spd = 1.0,
                Reg = 3.5,
                Ranged = true,
                Shot = "bubble",
                Sig = "q",
                Learn = new[] { "e", "r" },
                Order = new[] { "q", "r", "e" },
                Q = new LunchAbility { Name = "BUBBLE TRAP", Icon = "bubble", Aim = "line", R = 12.0, Cd = new double[] { 16.0, 14.5, 13.0, 11.5 }, En = 35, Pow = new double[] { 1.2, 1.5, 1.8, 2.1 }, Tip = "A slow bubble along your aim: the first enemy kid floats up, helpless, for 1.2-2.1 s." },
                E = new LunchAbility { Name = "BUBBLE BOOST", Icon = "boost", Aim = "ally", R = 8.0, Cd = new double[] { 14.0, 12.5, 11.0, 9.5 }, En = 25, Pow = new double[] { 30.0, 35.0, 40.0, 45.0 }, Tip = "The teammate nearest your crosshair (else you) runs faster (+%) for 3 s and loses slows; its next hit within 3 s floats the target for 0.6 s." },
                R = new LunchAbility { Name = "SUDS", Ar = 4.0, Icon = "suds", Aim = "spot", R = 10.0, Cd = new double[] { 15.0, 13.5, 12.0, 10.5 }, En = 30, Pow = new double[] { 45.0, 70.0, 95.0, 120.0 }, Tip = "Foam a 4 m circle for 3 s: enemies slide and take damage; teammates in it are 15% faster." },
                F = new LunchAbility { Name = "GIANT BUBBLE", Ar = 4.0, Icon = "giantbubble", Aim = "spot", R = 12.0, Cd = new double[] { 110.0, 100.0, 90.0 }, En = 80, Pow = new double[] { 2.5, 3.0, 3.5 }, Tip = "Every enemy within 4 m of the spot floats in one big bubble for 2.5 / 3 / 3.5 s." },
            },
            new LunchHero
            {
                Id = "wes",
                Name = "WOOF WES",
                Role = "SUMMONER",
                C = new Rgba(0.8f, 0.55f, 0.3f),
                Hp = 230.0,
                Hpl = 14.0,
                Dmg = 16.0,
                Dmgl = 1.5,
                Rng = 7.0,
                Acd = 1.0,
                Spd = 1.0,
                Reg = 3.0,
                Ranged = true,
                Shot = "ball",
                Sig = "r",
                Learn = new[] { "q", "e" },
                Order = new[] { "r", "q", "e" },
                Q = new LunchAbility { Name = "FETCH!", Icon = "fetch", Aim = "spot", R = 12.0, Cd = new double[] { 10.0, 9.0, 8.0, 7.0 }, En = 20, Pow = new double[] { 35.0, 57.0, 79.0, 101.0 }, Tip = "BISCUIT charges the enemy nearest your crosshair (knockdown), or guards the spot you aim at. Double-tap: HEEL." },
                E = new LunchAbility { Name = "GOOD BOY!", Icon = "treat", Aim = "self", R = 8.0, Cd = new double[] { 14.0, 13.0, 12.0, 11.0 }, En = 25, Pow = new double[] { 60.0, 90.0, 120.0, 150.0 }, Tip = "A treat for BISCUIT and your pets nearby: heal and faster bites for 4 s. While BISCUIT naps: the WHISTLE (-8 s)." },
                R = new LunchAbility { Name = "GOOD AS NEW", Icon = "raise", Aim = "self", R = 8.0, Cd = new double[] { 20.0, 18.0, 16.0, 14.0 }, En = 40, Pow = new double[] { 2.0, 3.0, 4.0, 5.0 }, Tip = "Raise broken toys nearby (either team's) on your side for 15 s. No wreckage: 2 ALLEY CATS come." },
                F = new LunchAbility { Name = "THE WHOLE STREET'S DOGS", Icon = "dogs", Aim = "self", R = 14.0, Cd = new double[] { 110.0, 95.0, 80.0 }, En = 80, Pow = new double[] { 12.0, 15.0, 18.0 }, Tip = "BISCUIT grows huge and neighbourhood dogs run in; they all pile on the enemy kid nearest your crosshair." },
            },
        };

        /// <summary>Basic attack sounds: [event, pitch, size].</summary>
        public static readonly GdDict<string, (string Ev, double Pitch, double Size)> ATTACK_SFX = new GdDict<string, (string Ev, double Pitch, double Size)>
        {
            ["kev"] = ("lw_swing_heavy", 1.0, 1.0),
            ["pip"] = ("lw_swing_pillow", 1.0, 1.1),
            ["finn"] = ("lw_swing_fizz", 1.0, 0.9),
            ["bea"] = ("lw_swing_tool", 1.0, 0.9),
            ["sadie"] = ("lw_sling", 1.0, 0.9),
            ["bri"] = ("lw_toss", 1.3, 0.7),
            ["bo"] = ("lw_bubble", 1.0, 0.8),
            ["wes"] = ("lw_squeak", 1.0, 0.7),
        };
        public static readonly string[] PLAYABLE = { "kev", "bri", "sadie", "pip", "finn", "bea", "bo", "wes" };
        public static readonly string[] ROLE_ORDER = { "kev", "bri", "sadie", "wes", "finn", "bea", "bo", "pip" };

        /// <summary>The mode.</summary>
        public readonly ILunchHost M;
        /// <summary>pid -> kid state.</summary>
        public readonly GdDict<int, LunchKid> K = new GdDict<int, LunchKid>();
        public readonly LunchHeroStats Stats = new LunchHeroStats();
        /// <summary>The global random (randf: crits; Array.shuffle: bot_cast's order).</summary>
        public readonly SmuckoDome.Core.Rng.GodotGlobalRandom Rng;

        public LunchHeroes(ILunchHost mode, SmuckoDome.Core.Rng.GodotGlobalRandom rng)
        {
            M = mode;
            Rng = rng;
        }

        public static int HeroIdx(string id)
        {
            for (int i = 0; i < HEROES.Length; i++)
                if (HEROES[i].Id == id)
                    return i;
            return -1;
        }

        public static List<int> PlayableIdx()
        {
            var o = new List<int>();
            foreach (var id in PLAYABLE)
                o.Add(HeroIdx(id));
            return o;
        }

        public LunchKid Kid(int pid)
        {
            if (!K.TryGetValue(pid, out var d))
            {
                d = new LunchKid();
                K[pid] = d;
            }
            return d;
        }

        public LunchHero HeroOf(int pid)
        {
            var d = Kid(pid);
            return d.Hero >= 0 ? HEROES[d.Hero] : HEROES[0];
        }

        public static LunchAbility AbOf(LunchHero h, int slot) => h.Ab(slot);

        /// <summary>Highest rank an ability may have at level lv.</summary>
        public static int RankCap(LunchHero h, int slot, int lv)
        {
            if (slot == 3)
                return lv >= 15 ? 3 : (lv >= 11 ? 2 : (lv >= 6 ? 1 : 0));
            int c = Math.Min(4, (int)Math.Ceiling(lv / 2.0));
            if (SLOTS[slot] == h.Sig)
                c = Math.Min(4, (int)Math.Ceiling(lv / 2.0) - 1);
            return c;
        }

        public int Points(int pid)
        {
            var d = Kid(pid);
            int used = 0;
            foreach (var r in d.Ranks)
                used += r;
            return d.Lv - used;
        }

        public bool CanRank(int pid, int slot)
        {
            var d = Kid(pid);
            if (d.Hero < 0 || Points(pid) <= 0)
                return false;
            return d.Ranks[slot] < RankCap(HeroOf(pid), slot, d.Lv);
        }

        public bool RankUp(int pid, int slot)
        {
            if (!CanRank(pid, slot))
                return false;
            var d = Kid(pid);
            d.Ranks[slot] += 1;
            Stats.Learned += 1;
            return true;
        }

        public void SetHero(int pid, int hi)
        {
            var d = Kid(pid);
            d.Hero = hi;
            d.En = MaxEnergy(pid);
            M.KidHp[pid] = MaxHp(pid);
        }
    }
}
