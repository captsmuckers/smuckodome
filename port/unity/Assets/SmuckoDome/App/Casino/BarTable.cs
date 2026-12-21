using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using B = SmuckoDome.Core.Casino.BarRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/bar.gd (P4-CAS-38 / 39, over Core <see cref="BarRules"/>): EARL'S, the bar, and the Buzz meter. The
    /// one place for hijinks (fair.gd OPEN_TABLES: nobody at the bar is guarded).
    /// - ORDERING by talking to Lilith (2026-12-20, the owner: no drink buttons): chat at the counter or push-to-talk near it
    ///   (BarTalk; the server takes the drink from her brain or the player's words, Core BarMenu), paid from the wallet. The
    ///   menu is chalked on the board on the back wall. The RAIL keeps its LEDs (your buzz and tab, and "LILITH IS MAKING /
    ///   X" while yours is in the works) and the BELL (a round of SUDS for everyone at the counter, paid by the ringer); a
    ///   short corner rail on the counter's north return (its stools). Refusals (no chips, Grandma's punch) flash on
    ///   the LEDs. There is no cut-off (the owner 2026-12-20): she serves however drunk you get, and mocks you for it.
    /// - Lilith makes each order in turn (BarTable.Serve.cs: station, pour, carry, at her own slow pace) and slides it the last bit along
    ///   the slick counter (CasinoRoom's bar top: friction 0.05) to you; now and then it flies off the end (paid for: she
    ///   makes another, free, and slides it gently). Pick it up ({grab}), {use} = a sip (3 a mug).
    ///   Scratchers: only the buyer picks one up and scratches it ({use} x3); a win pays like a table (the win effect).
    /// - Buzz (0..100): TIPSY 20 / BUZZED 45 / WASTED 70 / LEGLESS 90 (you pass out 8 s, wake at 60 and can order on;
    ///   for a minute you've "just woken up", and she insults you for ordering more: BarTalk.StateOf). It wears
    ///   off 1 per 4 s; water and coffee speed that up. Movement through PlayerBody.Mods (sway, lag, grip, upright, turn,
    ///   jitter); the client's drunk vision through Casino.MyBuzz / MyAsleep; drunk voices through Casino.VoiceFx.
    /// - Hijinks: buzzed and up, 20% of grabs grab the air; wasted, the slap is a haymaker (1.5x) that whiffs 35% of the time
    ///   and drops you; wasted and sprinting, you may trip; hiccups; hot sauce comes back up as fire; moon milk floats you;
    ///   CHEERS (3 sipping within 3 m and 2 s: the house pays 10 each, once a minute, never more than the drink cost);
    ///   Uncle Rick throws out anyone who knocks 3 different people over in 20 s, and anyone napping on the craps table.
    /// Shouting at her (bar.gd:634-637): a push-to-talk order at the counter louder than SHOUT goes to the front of the
    /// queue ("MM. FINE. A ...", once Earl's "WHAT? OH, A ..."), once per 4 s. Left out: the next match's hangover hiccups.
    /// The rail's labels, the mugs' and cards' floating text, the drunk marks over heads and the LED drawing are the client
    /// view (PC); the state is here.
    /// </summary>
    public sealed partial class BarTable : CasinoTable
    {
        public const string Tid = "bar";
        public override string Id => Tid;
        /// <summary>The counter's places along its front (2026-12-20, LILITH'S in the lounge: no control rail): a drink's spot each
        /// (DrinkSpot: where its old button was; ordering is by talking), then the brass bell on the counter.</summary>
        static readonly object[] Rail = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, "bell" };
        public const float RailZ0 = -0.15f, RailGap = 0.38f, EarlZ = 2.0f;
        /// <summary>The two brass plaques on the counter's front edge (room z): each customer's buzz, tab and order in lit
        /// letters (the old rail's LEDs, the only text at the bar).</summary>
        public static readonly float[] PlaqueZ = { 0.65f, 3.55f };
        public const float PlaqueTilt = 20f;
        public const double Shout = 0.15, SlideSpeed = 3.4, TripRate = 0.15, GrabMiss = 0.2, Whiff = 0.35, Haymaker = 0.5,
            ToastR = 3.0, ToastWindow = 2.0;
        public const int MaxMugs = 4;
        /// <summary>A served drink brakes over its last 0.25 m at this rate (1/s: its speed = the distance left x this) and
        /// stops within <see cref="StopNear"/> m of its mark.</summary>
        public const double StopGain = 6.0;
        public const float StopNear = 0.02f;
        /// <summary>How often a slide goes wild (labs that time serves set 0).</summary>
        public float WildChance = 0.08f;
        static readonly Rgba[] DrinkCol =
        {
            new Rgba(1.0f, 0.78f, 0.25f), new Rgba(1.0f, 0.86f, 0.42f), new Rgba(1.0f, 0.95f, 0.6f), new Rgba(0.35f, 1.0f, 0.3f), new Rgba(1.0f, 0.25f, 0.1f),
            new Rgba(0.85f, 0.9f, 1.0f), new Rgba(0.85f, 0.4f, 0.6f), new Rgba(0.7f, 0.85f, 1.0f), new Rgba(0.4f, 0.25f, 0.12f), new Rgba(0.7f, 0.85f, 0.3f),
            new Rgba(0.95f, 0.85f, 0.3f),
        };
        /// <summary>bar.gd:43-46 MODS per level (PlayerBody.Mods).</summary>
        static readonly GdDict<string, double>[] Mods =
        {
            new GdDict<string, double>(),
            new GdDict<string, double> { ["sway"] = 0.14 },
            new GdDict<string, double> { ["sway"] = 0.26, ["lag"] = 0.12, ["grip"] = 0.7, ["turn"] = 0.6 },
            new GdDict<string, double> { ["sway"] = 0.35, ["lag"] = 0.20, ["grip"] = 0.55, ["upright"] = 0.5, ["turn"] = 0.45, ["jitter"] = 10.0 },
            new GdDict<string, double> { ["sway"] = 0.35, ["lag"] = 0.20, ["grip"] = 0.55, ["upright"] = 0.5, ["turn"] = 0.45, ["jitter"] = 10.0 },
        };

        public sealed class Mug
        {
            public int D, Sips, By;
            public double B, Idle, Dir;
            public double? Slide;
            public bool Wild, Card, Toasted;
        }

        public sealed class ScratchCard
        {
            public List<string> Syms = new List<string>();
            public int Shown, By, Price;
        }

        public readonly GdDict<int, double> Buzz = new GdDict<int, double>();
        readonly GdDict<int, int> _lvl = new GdDict<int, int>();
        readonly GdDict<int, List<double[]>> _sober = new GdDict<int, List<double[]>>();
        public readonly GdDict<int, double> Asleep = new GdDict<int, double>(), Jitters = new GdDict<int, double>(), Floaty = new GdDict<int, double>(),
            Foam = new GdDict<int, double>(), Fire = new GdDict<int, double>(), Giggle = new GdDict<int, double>(), NoHic = new GdDict<int, double>();
        readonly GdDict<int, double> _hicT = new GdDict<int, double>(), _toastCd = new GdDict<int, double>(), _shoutCd = new GdDict<int, double>();
        /// <summary>bar.gd st.shouts: orders shouted at Earl.</summary>
        public long Shouts;
        /// <summary>A speaker's loudness now (the mode's voice_level; tests set it).</summary>
        public Func<int, double>? VoiceLevel;
        public readonly GdDict<int, int> Hiccups = new GdDict<int, int>();
        /// <summary>Seconds left of "just woke up" after a nap (BarRules.JustWoke; BarState.JustWokeUp: Lilith mocks it).</summary>
        public readonly GdDict<int, double> Woke = new GdDict<int, double>();
        /// <summary>Times each player has passed out at the bar tonight (BarState.KnockedOut: her fact to mock).</summary>
        public readonly GdDict<int, int> KnockedOut = new GdDict<int, int>();
        /// <summary>The orders: cheats, the queue, the tab (Core).</summary>
        public readonly BarOrders O = new BarOrders();
        double _now, _syncT;
        public readonly GdDict<int, Mug> Mugs = new GdDict<int, Mug>();
        public readonly GdDict<int, ScratchCard> Cards = new GdDict<int, ScratchCard>();
        readonly List<(int Pid, double T, Vec3 Pos, Mug M)> _sips = new List<(int, double, Vec3, Mug)>();
        readonly GdDict<int, List<(double T, int Victim)>> _knocks = new GdDict<int, List<(double, int)>>();
        readonly List<(int Pid, int D, bool Calm)> _calm = new List<(int, int, bool)>();
        GodotRng _rng = new GodotRng(1);
        string _sent = "";
        GdDict<string, object?> _sentAll = new GdDict<string, object?>();
        readonly GdDict<int, string> _meSent = new GdDict<int, string>();
        public int Served, SipsN, PassedOut, Toasts, Trips, Whiffs, AirGrabs, Haymakers, Bounced, Flew;
        public readonly List<CasinoKeypad> Leds = new List<CasinoKeypad>();

        /// <summary>Talking to Lilith (BarTalk.cs).</summary>
        public readonly BarTalk Talk;

        public BarTable()
        {
            Steps = new long[] { 0 };
            Talk = new BarTalk(this);
        }

        // ------------------------------------------------------------------ the rails (world, Godot space)

        public static float RailZ(int k) => RailZ0 + k * RailGap;
        /// <summary>The bell on the counter's front edge (room z): at its south end, past the last stool and the last drink's mark
        /// (a click on a drink standing by it must reach the drink, not the bell).</summary>
        public const float BellZ = CasinoRoom.BarZ1 - 0.14f;
        /// <summary>A place on the counter's top, its front edge (world; the bell's at BellZ).</summary>
        public static Vec3 RailC(int k) => L.At(new Vec3(CasinoRoom.BarX - CasinoRoom.BarD * 0.5f - 0.02f, CasinoRoom.BarH + 0.005f, Rail[k] is string ? BellZ : RailZ(k)));
        static float Rad(float d) => d * MathF.PI / 180f;
        /// <summary>A plaque's face (it leans back, facing the customers) and its up.</summary>
        public static Vec3 PlaqueN() => new Vec3(-MathF.Cos(Rad(PlaqueTilt)), MathF.Sin(Rad(PlaqueTilt)), 0);
        public static Vec3 PlaqueUp() => new Vec3(MathF.Sin(Rad(PlaqueTilt)), MathF.Cos(Rad(PlaqueTilt)), 0);
        public static Vec3 PlaqueC(int k) => L.At(new Vec3(CasinoRoom.BarX - CasinoRoom.BarD * 0.5f - 0.02f, CasinoRoom.BarH + 0.085f, PlaqueZ[k]));
        public static int RailOf(int i) => Array.IndexOf(Rail, i);
        public static int RailCount => Rail.Length;
        public static Vec3 DrinkSpot(int i) => L.At(new Vec3(CasinoRoom.PatronX, 0, RailZ(RailOf(i))));
        public static Vec3 BellSpot() => L.At(new Vec3(CasinoRoom.PatronX, 0, BellZ));

        /// <summary>bar.gd:332-341 at_counter: along its front (the drink rail, the west stools) or at its north return.</summary>
        /// <summary>bar.gd:171-180 drink_near: the drink whose rail button is nearest along the counter.</summary>
        public static int DrinkNear(Vec3 pos, int drinks)
        {
            int best = 0;
            float bd = 1e9f;
            for (int i = 0; i < drinks; i++)
            {
                float dz = MathF.Abs(pos.Z - L.C.Z - RailZ(RailOf(i)));
                if (dz < bd)
                {
                    bd = dz;
                    best = i;
                }
            }
            return best;
        }

        public static bool AtCounter(Vec3 pos)
        {
            var d = pos - L.C;
            if (d.Y >= 2.5f)
                return false;
            return d.X > CasinoRoom.BarX - 2.3f && d.X < CasinoRoom.BarX && d.Z > CasinoRoom.BarZ0 - 0.5f && d.Z < CasinoRoom.BarZ1 + 0.5f;   // (along its front: the stools)
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>bar.gd:183-231 build (2026-12-20, LILITH'S in the lounge: the control rail is gone): the brass bell on the
        /// counter's front edge (a round for the bar) and the two brass plaques with each customer's buzz, tab and order.</summary>
        public override void Build()
        {
            var c = RailC(Array.IndexOf(Rail, "bell"));
            Btn.Add(this, "bell", Root, WorldButtonPose.Face(c + new Vec3(0, 0.03f, 0), Vec3.UnitY, new Vec3(1, 0, 0)), new ButtonOptions
            {
                Glyph = "BELL", Label = "RING THE BELL: A ROUND FOR THE BAR", Color = CasinoRoom.Brass, Size = new Vec3(0.15f, 0.06f, 0.15f), GlyphH = 0.04, Round = true,
            });
            var n = PlaqueN();
            var up = PlaqueUp();
            for (int k = 0; k < PlaqueZ.Length; k++)
            {
                var pc = PlaqueC(k);
                var lk = new CasinoKeypad(Btn, this, "led" + k + ".", 0, 0, 0);
                lk.BuildLed(Root, pc + n * 0.012f, up, n, 0.24f, 0.11f);
                lk.LimText = "YOUR BUZZ AND TAB";
                Leds.Add(lk);
                if (!Bld.Draws)
                    continue;
                // the plaque: a brass frame leaning back on a little stand
                var rot = new Vec3(0, 0, -PlaqueTilt);
                Bld.Box(Root, new Vec3(0.02f, 0.15f, 0.3f), pc, CasinoRoom.BarBrass, rot, false);
                Bld.Box(Root, new Vec3(0.1f, 0.012f, 0.22f), L.At(new Vec3(CasinoRoom.BarX - CasinoRoom.BarD * 0.5f + 0.02f, CasinoRoom.BarH + 0.006f, PlaqueZ[k])), CasinoRoom.BarBrass, default, false);
            }
            if (Bld.Draws)
                RailLabel("A ROUND\nFOR THE BAR", c + new Vec3(-0.06f, 0.004f, 0), 0.022, new Rgba(1, 0.85f, 0.4f), Vec3.UnitY, new Vec3(1, 0, 0));
        }

        /// <summary>bar.gd:277-289 _rail_label: printed on the rail's face (readable from normal n, letters' up along up), h
        /// metres an em. Visual only.</summary>
        void RailLabel(string text, Vec3 at, double h, Rgba col, Vec3 n, Vec3 up)
        {
            var l = Bld.LabelText(Root, text, at, 40, col, false, h / 40.0, 8, new Rgba(0.08f, 0.04f, 0.02f), 0.0, false);
            if (l != null)
                l.transform.localRotation = WText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(up));
        }

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            // Lilith listens: chat at the counter, push-to-talk near it (BarTalk; HostBrain = her sidecar or scripted lines)
            Talk.Brain = LilithDemo.On ? LilithDemo.Brain() : HostBrain.For(Casino.Game.Roster.Dedicated);
            Casino.Session.Chat.Said += Talk.OnChat;
            Casino.Session.Voice.FrameIn += Talk.OnVoice;
            _listening = true;
        }

        bool _listening;

        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ buzz

        public double BuzzOf(int pid) => Buzz.Get(pid, 0.0);
        public int LevelOf(int pid) => B.LevelOf(BuzzOf(pid), Asleep.ContainsKey(pid));
        public void AddBuzz(int pid, double n) => Buzz[pid] = B.AddBuzz(BuzzOf(pid), n, Asleep.ContainsKey(pid));
        public string VoiceFx(int pid) => B.VoiceFx(BuzzOf(pid), Asleep.ContainsKey(pid), Jitters.ContainsKey(pid));

        // ------------------------------------------------------------------ ordering (server)

        public override bool SharedPlace(string place) => place == "k0" || place == "";
        public override string PlayName() => B.BarName;

        /// <summary>bar.gd:413-416 play_label: no prompt over the rail (the owner, 2026-12-05); a click still orders.</summary>
        public override string? PlayLabel(string place) => "";

        /// <summary>bar.gd:344-373 order: "" or why not (Core decides; the chips come off here).</summary>
        public string Order(int pid, int i, bool shout = false)
        {
            if (i < 0 || i >= B.Drinks.Length)
                return "?";
            var row = Casino.Bank.NightRowOf(pid);
            long? nd = row != null ? row.Drinks : (long?)null;
            string r = B.Order(O, pid, i, shout, Chips(pid), out long spent, ref nd);
            if (r == "" && spent > 0 && !Casino.Spend(pid, spent))
            {
                // (the bank refused after all: undo the queue and the tab)
                O.Queue.RemoveAll(q => q.Pid == pid);
                O.Tab[pid] = O.Tab.Get(pid, 0) - B.Drinks[i].Price;
                r = "chips";
            }
            if (r == "" && row != null && nd.HasValue)
                row.Drinks = nd.Value;
            if (r == "")
                Talk.LastOrder[pid] = B.Drinks[i].Name.ToLowerInvariant();
            if (r == "" && shout)
            {
                // bar.gd:365-369: the bartender hears you over the noise (Lilith: her line instead of Earl's "WHAT? OH")
                Shouts++;
                VoiceLine("shout_heard", pid);
                Flash(pid, GdFormat.F("MM. FINE.\nA %s", B.Drinks[i].Name), new Rgba(1, 0.85f, 0.4f));
            }
            switch (r)
            {
                case "cheat":
                    Flash(pid, "NO PUNCH\nFOR CHEATS");
                    break;
                case "chips":
                    Flash(pid, "NOT ENOUGH CHIPS");
                    break;
            }
            return r;
        }

        /// <summary>A message on this player's rail LEDs (all of them: whichever they're looking at).</summary>
        public void Flash(int pid, string text, Rgba? col = null, double secs = 2.5)
        {
            foreach (var lk in Leds)
                lk.Flash(pid, text, col ?? new Rgba(1, 0.4f, 0.35f), secs);
        }

        /// <summary>The rail's one button now is the bell (drinks are ordered by talking to Lilith: BarTalk).</summary>
        public override void OnButton(int pid, string bid)
        {
            if (bid == "bell")
                BuyRound(pid);
        }

        /// <summary>An order she heard (BarTalk, server: the drink their words or her brain named; Core BarMenu.Resolve). The
        /// rail's LEDs say what happened, as the buttons' presses did.</summary>
        public string OrderByTalk(int pid, int i, bool shout)
        {
            if (shout && _shoutCd.ContainsKey(pid))
                shout = false;   // (one queue jump per 4 s, as bar.gd's shout)
            if (shout)
                _shoutCd[pid] = 4.0;
            string r = Order(pid, i, shout);
            if (r == "")
                Flash(pid, "ORDERED\n" + B.Drinks[i].Name, new Rgba(0.5f, 1, 0.45f), 1.5);
            else if (r == "queued")
                Flash(pid, "ONE AT A TIME,\nDARLING", new Rgba(1, 0.6f, 0.45f), 2.0);
            return r;
        }

        /// <summary>bar.gd:424-440 buy_round: a SUDS for everyone at the counter, 10 a head, paid by the ringer.</summary>
        public string BuyRound(int pid)
        {
            var at = new List<int>();
            foreach (var p in Casino.InsidePlayers())
                if (AtCounter(p.Position))
                    at.Add(p.PeerId);
            if (at.Count == 0)
                return "nobody";
            long price = B.RoundPrice(at.Count);
            if (!Casino.Spend(pid, price))
            {
                Flash(pid, "A ROUND IS " + price);
                return "chips";
            }
            O.Tab[pid] = O.Tab.Get(pid, 0) + price;
            // (owner, 2026-12-20: no arcade sounds at the bar: the round bell rings silent for now; a real bell sound could come back)
            Casino.Pop(-1, L.At(new Vec3(CasinoRoom.BarX, CasinoRoom.BarH + 1.4f, BellZ)), "ROUND ON " + Casino.Mode.PNameOf(pid).ToUpperInvariant() + "!", Casino.PopGold, 1.2);
            foreach (var q in at)
                O.Queue.Add((q, 0));
            return "";
        }

        /// <summary>A line in Lilith's voice (id: "shout_heard", ...) for the bar's events. A placeholder hook: silent until
        /// her voiced lines exist (the voice pipeline plugs in here; Earl's "announce" sound is gone).</summary>
        public static Action<string, int>? Voice;
        void VoiceLine(string id, int pid) => Voice?.Invoke(id, pid);

        /// <summary>bar.gd:443-479 _serve, at the end of Lilith's routine (BarTable.Serve.cs): the drink leaves her hand at
        /// the buyer's spot and slides the last bit along the counter to them (a scratcher too). Now and then it flies off the
        /// end instead (paid for: she makes another, free, and slides it gently).</summary>
        void Release(Making mk)
        {
            int pid = mk.Pid, di = mk.Drink;
            var p = Casino.PlayerOf(pid);
            if (p == null)
                return;   // (gone: the drink goes back under the counter)
            var d = B.Drinks[di];
            float tz = mk.Tz, dir = mk.Dir;
            bool wild = _rng.Randf() < WildChance && !mk.Calm;   // Lilith is having a night (never twice for one order)
            var from = mk.Ret
                ? L.At(new Vec3(mk.SpotX, CasinoRoom.BarH + 0.16f, CasinoRoom.BarZ0 + 0.62f))
                : L.At(new Vec3(LaneX, CasinoRoom.BarH + 0.16f, mk.SpotZ));
            Served++;
            if (d.Card)
            {
                SpawnCard(pid, from + new Vec3(0, 0.02f, 0), dir, tz);
                return;
            }
            var e = Casino.SpawnProp(from, MugData(di));
            double b = d.Buzz;
            if (b < 0.0)
                b = _rng.RandfRange(5.0f, 30.0f);   // swamp juice: her mystery recipe
            Mugs[e.Eid] = new Mug { D = di, Sips = B.Sips, B = b / B.Sips, By = pid, Slide = tz, Wild = wild, Dir = dir };
            e.Meta["state"] = 0L;
            e.Meta["last_toucher"] = (long)pid;
            e.Velocity = new Vec3(0, 0, dir * (float)(SlideSpeed * (wild ? 2.2 : 1.0)));
            // (owner, 2026-12-20: no tick as she sets it down; only real, quiet sounds at the bar, and the port has none for a
            // set-down, a pour or a shake yet)
            TrimMugs();
        }

        static List<object?> V(float x, float y, float z) => new List<object?> { (double)x, (double)y, (double)z };
        static List<object?> Col(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
        static GdDict<string, object?> Cyl(float r, float h, Rgba c, Vec3? off = null, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = (double)r, ["height"] = (double)h, ["color"] = Col(c) };
            if (off != null)
                d["offset"] = V(off.Value.X, off.Value.Y, off.Value.Z);
            if (nocol)
                d["nocol"] = true;
            return d;
        }

        /// <summary>bar.gd:482-506 _mug_data: a mug (a bottle for PACIFICO, a shot glass, a flute, a teapot).</summary>
        static GdDict<string, object?> MugData(int di)
        {
            var d = B.Drinks[di];
            var col = DrinkCol[di];
            var parts = new List<object?>();
            double com = -0.07;   // (the centre of mass near the glass's foot: see the dict below)
            switch (d.Id)
            {
                case "grandma":
                    com = -0.09;
                    parts.Add(new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.13, ["color"] = Col(new Rgba(0.95f, 0.95f, 0.98f)) });
                    parts.Add(new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.04, ["offset"] = V(0, 0.13f, 0), ["color"] = Col(col), ["nocol"] = true });
                    break;
                case "pacifico":
                    parts.Add(Cyl(0.045f, 0.2f, new Rgba(0.98f, 0.9f, 0.55f, 0.85f)));
                    parts.Add(Cyl(0.047f, 0.08f, new Rgba(1.0f, 0.82f, 0.08f), new Vec3(0, -0.01f, 0), true));
                    parts.Add(Cyl(0.018f, 0.09f, new Rgba(0.98f, 0.9f, 0.55f, 0.85f), new Vec3(0, 0.145f, 0), true));
                    break;
                case "hot":
                    com = -0.035;
                    parts.Add(Cyl(0.05f, 0.1f, new Rgba(0.9f, 0.9f, 0.95f, 0.7f)));
                    parts.Add(Cyl(0.042f, 0.07f, col, new Vec3(0, -0.005f, 0), true));
                    break;
                case "bubbly":
                    com = -0.1;
                    parts.Add(Cyl(0.045f, 0.26f, col));
                    parts.Add(Cyl(0.06f, 0.02f, new Rgba(0.9f, 0.9f, 0.95f), new Vec3(0, -0.13f, 0), true));
                    break;
                default:
                    parts.Add(Cyl(0.085f, 0.2f, col));
                    parts.Add(Cyl(0.09f, 0.05f, d.Id == "suds" ? new Rgba(1, 1, 0.95f) : new Rgba(Math.Min(1, col.R + 0.3f), Math.Min(1, col.G + 0.3f), Math.Min(1, col.B + 0.3f)), new Vec3(0, 0.11f, 0), true));
                    parts.Add(new GdDict<string, object?> { ["size"] = V(0.04f, 0.12f, 0.03f), ["offset"] = V(0.11f, 0, 0), ["color"] = Col(new Rgba(0.85f, 0.85f, 0.9f)), ["nocol"] = true });
                    break;
            }
            var dd = new GdDict<string, object?>
            {
                ["toy"] = "drink", ["name"] = d.Name, ["parts"] = parts, ["mass"] = 0.6, ["friction"] = 0.12, ["bounce"] = 0.1, ["fragility"] = 0.0, ["damp"] = 0.05,
                ["adamp"] = 1.0, ["status"] = new List<object?> { "FULL", "2 SIPS LEFT", "1 SIP LEFT", "empty" }, ["status_near"] = 6.0, ["label_h"] = 0.3,
                // 2026-12-20 PC take 3: the second drink (a cocktail) slid into the first (a flute still standing there) and ended
                // upside down. A served glass stands tilt-locked until a player first picks it up (TickMugs unlocks it), and
                // its centre of mass sits low, so a bump after that rights it instead of tipping it (port only)
                ["lock_tilt"] = true, ["com_y"] = com,
            };
            // the bar kit's glass for it, where it's installed (PropBody "model"; the shapes above otherwise)
            if (KitGlass.TryGetValue(d.Id, out var kg))
                dd["model"] = kg;
            return dd;
        }

        /// <summary>Drink -> its glass from the Bar Pub Tavern Kit (Resources/Models/bar, git-ignored; ThirdPartySetup.BarKit).</summary>
        static readonly Dictionary<string, string> KitGlass = new Dictionary<string, string>
        {
            ["suds"] = "bar/mug", ["pacifico"] = "bar/beer_bottle", ["bubbly"] = "bar/flute", ["swamp"] = "bar/beer_dark", ["hot"] = "bar/shot",
            ["moon"] = "bar/glass", ["water"] = "bar/glass", ["pickle"] = "bar/whisky", ["grandma"] = "bar/cocktail", ["coffee"] = "bar/cup",
        };

        /// <summary>bar.gd:509-527 _spawn_card: a scratcher slid to its buyer; only they pick it up and scratch it.</summary>
        public IEntity SpawnCard(int pid, Vec3 from, float dir, float tz)
        {
            var e = Casino.SpawnProp(from, new GdDict<string, object?>
            {
                ["toy"] = "scratch", ["name"] = "SCRATCHER", ["size"] = V(0.22f, 0.02f, 0.32f), ["color"] = Col(new Rgba(0.95f, 0.85f, 0.3f)), ["mass"] = 0.2,
                ["friction"] = 0.15, ["fragility"] = 0.0, ["damp"] = 0.1,
            });
            Cards[e.Eid] = new ScratchCard { Syms = B.CardSyms(_rng), By = pid, Price = B.Drinks[B.Scratch].Price };
            e.Meta["touch_only"] = (long)pid;   // (fair play: only its buyer picks it up and scratches it; litter once scratched)
            Mugs[e.Eid] = new Mug { D = B.Scratch, Sips = 0, By = pid, Slide = tz, Dir = dir, Card = true };
            e.Velocity = new Vec3(0, 0, dir * (float)SlideSpeed);
            Bcast("_c_card", (long)e.Eid, "? ? ?");
            return e;
        }

        /// <summary>Labs (casino_lab.gd _mug): a full drink of DRINKS[i] in this player's hands.</summary>
        public IEntity LabMug(PlayerBody p, int i)
        {
            var d = B.Drinks[i];
            var e = Casino.SpawnProp(p.Position + new Vec3(0, 0.3f, -0.9f), MugData(i));
            Mugs[e.Eid] = new Mug { D = i, Sips = B.Sips, B = d.Buzz / B.Sips, By = p.PeerId, Dir = 1.0 };
            p.Grab(e);
            return e;
        }

        /// <summary>Labs: _drop_mug.</summary>
        public void LabDrop(int eid) => DropMug(eid);

        /// <summary>Labs: one _tick_player step.</summary>
        public void LabTickPlayer(IPlayer p, double dt) => TickPlayer(p, dt);

        public static GdDict<string, double> ModsFor(int lv) => Mods[lv];

        bool Held(IEntity e)
        {
            foreach (var p in Casino.Mode.Players())
                if (p is PlayerBody pb && pb.GrabTarget == e)
                    return true;
            return false;
        }

        IEntity? Alive(int id) => Casino.Game.Entities.TryGetValue(id, out var e) && e != null && e.Valid ? e : null;

        /// <summary>bar.gd:563-582 _trim_mugs: the casino stays a handful of entities (the idlest, the empties go first).</summary>
        void TrimMugs()
        {
            int live = 0;
            foreach (var id in Mugs.Keys())
            {
                if (Alive(id) == null)
                {
                    Mugs.Remove(id);
                    Cards.Remove(id);
                }
                else
                    live++;
            }
            // over the handful: the idlest (the empties first) are hers to clear (2026-12-20: nothing vanishes in view); only far
            // over it does the idlest go regardless, quietly
            var done = new HashSet<int>();
            while (live > MaxMugs)
            {
                bool hard = live > HardMugs;
                int worst = -1;
                double wi = -1.0;
                foreach (var kv in Mugs)
                {
                    double s = kv.Value.Idle + (kv.Value.Sips == 0 ? 100.0 : 0.0);
                    var e = Alive(kv.Key);
                    if (s > wi && e != null && !Held(e) && (hard || !done.Contains(kv.Key)))
                    {
                        wi = s;
                        worst = kv.Key;
                    }
                }
                if (worst < 0)
                    break;
                if (hard)
                    DropMug(worst);
                else
                {
                    done.Add(worst);
                    if (Alive(worst) is IEntity we)
                        Stale(worst, we);   // (on the counter: hers to clear; off it and unseen: it goes quietly)
                }
                if (Alive(worst) == null)
                    live--;
            }
        }

        void DropMug(int id)
        {
            var e = Alive(id);
            if (e != null)
                Casino.Game.Despawn(id);   // (owner, 2026-12-20: no smoke puff at LILITH'S; a glass only goes here out of sight or out of the world: BarTable.Clear.cs)
            Mugs.Remove(id);
            Cards.Remove(id);
        }

        // ------------------------------------------------------------------ the loop (server)

        static void Down(GdDict<int, double> d, double dt, Action<int>? gone = null)
        {
            foreach (var k in d.Keys())
            {
                d[k] -= dt;
                if (d[k] <= 0.0)
                {
                    d.Remove(k);
                    gone?.Invoke(k);
                }
            }
        }

        /// <summary>bar.gd:596-619 tick.</summary>
        public override void Tick(double dt)
        {
            _now += dt;
            TickServe();
            TickClear();   // (her clearing a stale glass: BarTable.Clear.cs)
            foreach (var p in Casino.Mode.Players())
                TickPlayer(p, dt);
            TickMugs(dt);
            Down(Woke, dt);
            Down(Jitters, dt);
            Down(Floaty, dt, k => { if (Casino.PlayerOf(k) is PlayerBody pb) pb.GravityScale = 1.0; });
            Down(Foam, dt);
            Down(Giggle, dt);
            Down(NoHic, dt);
            Down(_toastCd, dt);
            Down(_shoutCd, dt);
            Down(Fire, dt, BreatheFire);
            Sync(dt);
            Talk.ServerTick(dt);
        }

        /// <summary>bar.gd:622-697 _tick_player.</summary>
        void TickPlayer(IPlayer p, double dt)
        {
            int pid = p.PeerId;
            int pr = Casino.PressedOf(pid);
            bool inside = CasinoRoom.InCasino(p.Position);
            var pb = p as PlayerBody;
            double knocked = pb?.Knocked ?? 0.0;
            if (inside && (pr & 8) != 0 && p.Vehicle == null && knocked <= 0.0 && pb?.GrabTarget is IEntity h && h.Valid && Mugs.ContainsKey(h.Eid))
            {
                if (Cards.ContainsKey(h.Eid))
                    Scratch(p, h);
                else
                    Sip(p, h);
            }
            // bar.gd:634-637 shouting at the bartender: no buttons to pick a drink by any more (2026-12-20), so a shout marks
            // the player's push-to-talk as loud: if it names a drink, that order jumps the queue (BarTalk.OnReply)
            if (inside && AtCounter(p.Position) && (VoiceLevel ?? Casino.Mode.VoiceLevel)(pid) > Shout)
                Talk.LoudAt[pid] = Talk.Now;
            double b = BuzzOf(pid);
            if (b > 0.0 || _sober.ContainsKey(pid))
            {
                b -= B.Decay * dt;
                if (_sober.TryGetValue(pid, out var lst))
                {
                    foreach (var s in lst)
                    {
                        b -= s[0] * dt;
                        s[1] -= dt;
                    }
                    lst.RemoveAll(s => s[1] <= 0.0);
                    if (lst.Count == 0)
                        _sober.Remove(pid);
                }
                Buzz[pid] = Math.Clamp(b, 0.0, 100.0);
            }
            if (Asleep.ContainsKey(pid))
            {
                Asleep[pid] -= dt;
                if (pb != null)
                    pb.Knocked = Math.Max(pb.Knocked, 0.3);
                if (Asleep[pid] <= 0.0)
                {
                    Asleep.Remove(pid);
                    Buzz[pid] = B.WakeAt;
                    Woke[pid] = B.JustWoke;   // (no cut-off, 2026-12-20: they may order on, and she mocks the nap)
                }
            }
            else if (BuzzOf(pid) >= B.LevelFrom[4])
                PassOut(p);
            int lv = LevelOf(pid);
            if (lv != _lvl.Get(pid, 0))
            {
                if (lv > _lvl.Get(pid, 0) && lv < 4)
                    Casino.PopHead(pid, B.LevelNames[lv], Casino.PopPink);
                _lvl[pid] = lv;
            }
            if (pb != null)
            {
                var want = new GdDict<string, double>(Mods[lv]);
                if (Jitters.ContainsKey(pid))
                    want["turn"] = want.Get("turn", 1.0) * 1.25;
                if (!SameMods(pb.Mods, want))
                {
                    pb.Mods.Clear();
                    foreach (var kv in want)
                        pb.Mods[kv.Key] = kv.Value;
                }
            }
            if ((lv >= 1 || Giggle.ContainsKey(pid)) && !NoHic.ContainsKey(pid) && !Asleep.ContainsKey(pid))
            {
                _hicT[pid] = (_hicT.TryGetValue(pid, out var ht) ? ht : _rng.RandfRange(6.0f, 20.0f)) - dt;
                if (_hicT[pid] <= 0.0)
                {
                    _hicT[pid] = Giggle.ContainsKey(pid) ? _rng.RandfRange(3.0f, 8.0f) : _rng.RandfRange(6.0f, 20.0f);
                    Hiccup(p);
                }
            }
            if (pb == null)
                return;
            bool empty = pb.GrabTarget == null && p.Vehicle == null && pb.Knocked <= 0.0;
            if (lv >= 2 && empty && (pr & 2) != 0 && _rng.Randf() < GrabMiss)
            {
                pb.GrabLock = true;   // this press grabs the air
                AirGrabs++;
                // (owner, 2026-12-20: no smoke puff at LILITH'S on the fumbled grab)
            }
            if (lv >= 3 && empty && (pr & 4) != 0 && pb.SlapCooldown <= 0.0 && _rng.Randf() < Whiff)
            {
                pb.SlapCooldown = 0.6;   // the swing misses everything...
                Whiffs++;
                pb.Knock(1.2);           // ...and you spin round and fall over
                pb.AngularVelocity = new Vec3(0, 9.0f, 0);
                pb.ApplyCentralImpulse(Vec3.UnitY * 2.0f * pb.Mass);
                Casino.Game.Sfx("oof", p.Position, 1.0, 1.2);
            }
            if (lv == 3 && (Casino.ButtonsOf(pid) & 16) != 0 && new Vec2(pb.Velocity.X, pb.Velocity.Z).Length() > 3.0f && pb.Knocked <= 0.0 && _rng.Randf() < TripRate * dt)
            {
                Trips++;
                pb.Knock(1.2);
                pb.ApplyCentralImpulse((pb.Facing * 2.0f + Vec3.UnitY * 1.5f) * pb.Mass);
                Casino.Game.Sfx("oof", p.Position, 0.8, 1.0);
            }
        }

        static bool SameMods(GdDict<string, double> a, GdDict<string, double> b)
        {
            if (a.Count != b.Count)
                return false;
            foreach (var kv in b)
                if (!a.TryGetValue(kv.Key, out var v) || v != kv.Value)
                    return false;
            return true;
        }

        /// <summary>bar.gd:700-713 _pass_out: LEGLESS, out for 8 s (everyone sees the Z z z); napping on the craps table gets
        /// you thrown out.</summary>
        void PassOut(IPlayer p)
        {
            int pid = p.PeerId;
            Asleep[pid] = B.Nap;
            Buzz[pid] = 100.0;
            PassedOut++;
            KnockedOut[pid] = KnockedOut.Get(pid, 0) + 1;
            _sober.Remove(pid);
            if (p is PlayerBody pb)
            {
                if (pb.GrabTarget != null)
                    pb.Release();
                pb.Knock(B.Nap);
            }
            Casino.PopHead(pid, "Z z z", new Rgba(0.7f, 0.8f, 1.0f), 1.4, true);
            Talk.Bark(pid, "passed_out");   // (Lilith: "And down they go.", persona events.passed_out)
            if (CrapsTable.InPit(p.Position))
            {
                Casino.ThrowOut(p, "napping on the craps table");
                Bounced++;
            }
        }

        /// <summary>bar.gd:716-752 sip: a sip from the mug in your hands.</summary>
        public void Sip(IPlayer p, IEntity e)
        {
            int pid = p.PeerId;
            var mg = Mugs[e.Eid];
            if (mg.Sips <= 0)
            {
                Casino.Pop(pid, e.Position + Vec3.UnitY * 0.5f, "EMPTY", Casino.PopGrey, 0.8);   // (throw it at someone)
                return;
            }
            var d = B.Drinks[mg.D];
            mg.Sips--;
            e.Meta["state"] = (long)(B.Sips - mg.Sips);
            SipsN++;
            AddBuzz(pid, mg.B);
            if (d.Sober > 0.0)
            {
                if (!_sober.TryGetValue(pid, out var lst))
                    _sober[pid] = lst = new List<double[]>();
                lst.Add(new[] { d.Sober / d.Over, d.Over / B.Sips });
            }
            if (d.Cure)
            {
                NoHic[pid] = 90.0;
                Giggle.Remove(pid);
                _hicT.Remove(pid);
            }
            switch (d.Id)
            {
                case "coffee":
                    Jitters[pid] = 15.0;
                    break;
                case "moon":
                    Floaty[pid] = 15.0;
                    if (p is PlayerBody pb)
                        pb.GravityScale = 0.45;
                    break;
                case "suds":
                    Foam[pid] = 20.0;
                    break;
                case "bubbly":
                    Giggle[pid] = 40.0;
                    break;
                case "hot":
                    if (!Fire.ContainsKey(pid))
                        Fire[pid] = 5.0;
                    break;
                case "pickle":
                    Casino.PopHead(pid, "NO HICCUPS", new Rgba(0.7f, 0.85f, 0.3f));
                    break;
            }
            Casino.Game.Sfx("gulp", p.Position + Vec3.UnitY * 1.4f, 0.9, _rng.RandfRange(0.9f, 1.15f));
            Toast(p, mg);
        }

        /// <summary>bar.gd:755-763 _breathe_fire: the hot sauce comes back up and blows people back.</summary>
        void BreatheFire(int pid)
        {
            if (!(Casino.PlayerOf(pid) is PlayerBody p))
                return;
            var at = p.Position + Vec3.UnitY * 1.3f + p.Facing * 0.6f;
            Casino.Game.Fx("fire", at, 0.6);
            foreach (var q in Casino.Mode.Players())
                if (q != (IPlayer)p && Vec3.Distance(q.Position, at) < 1.6f)
                    q.ApplyCentralImpulse((p.Facing * 4.0f + Vec3.UnitY * 1.5f) * q.Mass);
        }

        public void Hiccup(IPlayer p)
        {
            Hiccups[p.PeerId] = Hiccups.Get(p.PeerId, 0) + 1;
            if (p.Vehicle == null && !(p is PlayerBody pb && pb.Knocked > 0.0))
                p.ApplyCentralImpulse(Vec3.UnitY * 2.2f * p.Mass);
            Casino.Game.Fx("hiccup", p.Position + Vec3.UnitY * 1.9f, 0.25);
        }

        /// <summary>bar.gd:774-810 _scratch: one square scratched off (the buyer's only); the third pays.</summary>
        public void Scratch(IPlayer p, IEntity e)
        {
            var c = Cards[e.Eid];
            if (c.Shown >= 3 || c.By != p.PeerId)
                return;   // (already scratched: litter it; somebody else's ticket)
            c.Shown++;
            if (c.Shown >= 3)
                e.Meta.Remove("touch_only");
            string txt = B.CardText(c.Syms, c.Shown);
            Casino.Game.Sfx("puff", e.Position, 0.6, 1.6);
            if (c.Shown == 3)
            {
                long win = B.CardPay(c.Syms, c.Price);
                var r = Casino.Bank.NightRowOf(p.PeerId);
                if (win > 0)
                {
                    txt += "\nWIN " + win + "!";
                    Casino.AddChips(p.PeerId, win, true);
                    if (r != null)
                    {
                        r.Won += win;
                        r.Best = Math.Max(r.Best, win);
                    }
                    Casino.ResultFx(Id, p.PeerId, c.Price, win);
                    Casino.Game.Sfx("cash", e.Position, 1.0, 1.0);
                    if (win >= c.Price * 20)
                        Casino.Callout(GdFormat.F("%s won %d on a scratcher!", p.PName, win));
                }
                else
                {
                    txt += "\nno luck";
                    if (r != null)
                        r.Lost += c.Price;
                    Casino.ResultFx(Id, p.PeerId, c.Price, 0);
                }
            }
            Bcast("_c_card", (long)e.Eid, txt);
        }

        /// <summary>bar.gd:813-840 _toast: CHEERS.</summary>
        void Toast(IPlayer p, Mug mg)
        {
            _sips.RemoveAll(s => _now - s.T >= ToastWindow);
            _sips.Add((p.PeerId, _now, p.Position, mg));
            var group = new List<int>();
            foreach (var s in _sips)
                if (Vec3.Distance(s.Pos, p.Position) < ToastR && !group.Contains(s.Pid))
                    group.Add(s.Pid);
            if (group.Count < 3)
                return;
            Toasts++;
            Casino.Game.Sfx("clink", p.Position + Vec3.UnitY * 1.5f, 1.2, 1.0);
            // (owner, 2026-12-20: the toast keeps its clink; no smoke puff at LILITH'S)
            var paid = new HashSet<int>();
            foreach (var s in _sips)
            {
                int n = Math.Min(B.ToastChips, B.Drinks[s.M.D].Price);
                if (!group.Contains(s.Pid) || paid.Contains(s.Pid) || _toastCd.ContainsKey(s.Pid) || s.M.Toasted)
                    continue;
                paid.Add(s.Pid);
                s.M.Toasted = true;
                if (n > 0)
                {
                    _toastCd[s.Pid] = 60.0;
                    Casino.AddChips(s.Pid, n, true);
                    Casino.PopHead(s.Pid, "CHEERS +" + n, Casino.PopGold, 1.0, true);
                }
                else
                    Casino.PopHead(s.Pid, "CHEERS", Casino.PopGold, 1.0, true);
            }
            _sips.Clear();
        }

        /// <summary>bar.gd:843-874 _tick_mugs: sliding down the slick top, flying off the end, idle ones tidied away.</summary>
        void TickMugs(double dt)
        {
            foreach (var id in Mugs.Keys())
            {
                var e = Alive(id);
                if (e == null)
                {
                    Mugs.Remove(id);
                    Cards.Remove(id);
                    continue;
                }
                var mg = Mugs[id];
                if (Held(e))
                {
                    mg.Slide = null;
                    mg.Idle = 0.0;
                    if (e is PropBody held && held.TiltLocked)
                        held.TiltLocked = false;   // (picked up: an ordinary prop from now on, spills and all)
                    continue;
                }
                mg.Idle += dt;
                if (mg.Slide != null)
                {
                    float z = e.Position.Z - L.C.Z;
                    bool past = (z - mg.Slide.Value) * mg.Dir > -0.25;
                    if (mg.Wild)
                    {
                        if (Math.Abs(z) > 30.0f || e.Position.Y < L.C.Y + CasinoRoom.BarH - 0.3f)
                        {
                            mg.Slide = null;
                            Flew++;
                            if (!Cards.ContainsKey(id) && mg.Sips == B.Sips)
                                _calm.Insert(0, (mg.By, mg.D, true));   // (it's paid for: Earl pours another, free, and slides it gently)
                        }
                    }
                    else if (past)
                    {
                        // the last bit: braked to a stop at its mark (2026-12-20 PC take 3: a quarter of its speed coasted
                        // ~0.3 m on past the mark on the slick top, into the glass already standing there)
                        float rem = (float)((mg.Slide.Value - z) * mg.Dir);
                        var v = e.Velocity;
                        if (rem <= StopNear)
                        {
                            v.X = 0f;
                            v.Z = 0f;
                            mg.Slide = null;
                        }
                        else
                            v.Z = (float)(mg.Dir * Math.Min(SlideSpeed, rem * StopGain));
                        e.Velocity = v;
                    }
                    else
                    {
                        var v = e.Velocity;
                        v.Z = (float)(mg.Dir * SlideSpeed);   // keep sliding (the slick top barely slows it)
                        e.Velocity = v;
                    }
                }
                double limit = mg.Sips == 0 && !mg.Card || (Cards.TryGetValue(id, out var cd) && cd.Shown >= 3) ? 8.0 : 40.0;
                if (mg.Card && !(Cards.TryGetValue(id, out var cd2) && cd2.Shown >= 3))
                    limit = 40.0;
                if (e.Position.Y < L.C.Y - 5.0f)
                    DropMug(id);   // (out of the world)
                else if (mg.Idle > limit)
                    Stale(id, e);  // (2026-12-20: hers to clear by hand, never a puff: BarTable.Clear.cs)
            }
        }

        // ------------------------------------------------------------------ slaps: haymakers + Uncle Rick

        /// <summary>bar.gd:877-898 on_slap.</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is IPlayer bp) || !CasinoRoom.InCasino(a.Position))
                return;
            int pid = a.PeerId;
            if (LevelOf(pid) >= 3)
            {
                Haymakers++;
                var f = a is PlayerBody ab ? ab.Facing : Vec3.Zero;
                bp.ApplyCentralImpulse((f * 6.0f + Vec3.UnitY * 2.5f) * bp.Mass * (float)Haymaker);
                if (bp is PlayerBody kb)
                    kb.Knock(1.2);
                if (a is PlayerBody sa)
                    sa.SlapCooldown = 0.9;   // a haymaker takes a while to wind up again
            }
            if (!_knocks.TryGetValue(pid, out var lst))
                _knocks[pid] = lst = new List<(double, int)>();
            lst.RemoveAll(k => _now - k.T >= 20.0);
            lst.Add((_now, bp.PeerId));
            var who = new HashSet<int>();
            foreach (var k in lst)
                who.Add(k.Victim);
            if (who.Count >= 3)
            {
                _knocks.Remove(pid);
                Bounced++;
                Casino.ThrowOut(a, "knocking everybody over");
            }
        }

        /// <summary>bar.gd:901-929 teardown: only the bodies the bar changed go back (mods, moon milk's low gravity).</summary>
        public override void Teardown()
        {
            foreach (var p in Casino.Mode.Players())
            {
                int pid = p.PeerId;
                if (p is PlayerBody pb)
                {
                    if (Buzz.ContainsKey(pid) || _lvl.ContainsKey(pid))
                        pb.Mods.Clear();
                    if (Floaty.ContainsKey(pid))
                        pb.GravityScale = 1.0;
                }
            }
            Buzz.Clear();
            _lvl.Clear();
            Floaty.Clear();
            Talk.Teardown();
            if (_listening)
            {
                _listening = false;
                Casino.Session.Chat.Said -= Talk.OnChat;
                Casino.Session.Voice.FrameIn -= Talk.OnVoice;
            }
        }

        // ------------------------------------------------------------------ client state

        /// <summary>bar.gd:979-987 my_state: my buzz, level, tab, what I hold (1 a drink, 2 a scratcher, 3 empty).</summary>
        GdDict<string, object?> MyState(IPlayer p)
        {
            int pid = p.PeerId;
            var d = new GdDict<string, object?> { ["buzz"] = (long)Math.Round(BuzzOf(pid)), ["lv"] = (long)LevelOf(pid), ["tab"] = O.Tab.Get(pid, 0) };
            if (p is PlayerBody pb && pb.GrabTarget is IEntity h && h.Valid && Mugs.TryGetValue(h.Eid, out var mg))
                d["mug"] = Cards.ContainsKey(h.Eid) ? 2L : (mg.Sips > 0 ? 1L : 3L);
            var (od, ahead) = OrderOf(pid);
            if (od >= 0)
            {
                d["ord"] = (long)od;      // my drink, waiting or being made (the rail's order light)
                d["ahead"] = (long)ahead; // 0 = she's making it now
            }
            return d;
        }

        /// <summary>bar.gd:990-1004 _sync: everyone's buzz and flags (1 asleep, 2 hiccups, 4 foam) when they change; each
        /// player's own bar state to them alone.</summary>
        void Sync(double dt)
        {
            _syncT += dt;
            if (_syncT < 0.2)
                return;
            _syncT = 0.0;
            var all = new GdDict<string, object?>();
            foreach (var p in Casino.Mode.Players())
            {
                int pid = p.PeerId;
                long b = (long)Math.Round(BuzzOf(pid));
                long fl = (Asleep.ContainsKey(pid) ? 1 : 0) | (LevelOf(pid) >= 1 || Giggle.ContainsKey(pid) ? 2 : 0) | (Foam.ContainsKey(pid) ? 4 : 0);
                if (b > 0 || fl != 0)
                    all[pid.ToString()] = new List<object?> { b, fl };
                if (Casino.IsInside(p) || _meSent.ContainsKey(pid))
                {
                    var me = MyState(p);
                    string key = GdJson.Stringify(me);
                    if (_meSent.Get(pid, "") != key)
                    {
                        _meSent[pid] = key;
                        ToPeerMsg(pid, "_c_me", me);
                    }
                }
            }
            string ak = GdJson.Stringify(all);
            if (ak != _sent)
            {
                _sent = ak;
                _sentAll = all;
                Bcast("_c_buzz", all);
            }
        }

        public override void OnJoin(int pid)
        {
            _meSent.Remove(pid);
            ToPeerMsg(pid, "_c_buzz", _sentAll);
            foreach (var kv in Cards)
                ToPeerMsg(pid, "_c_card", (long)kv.Key, B.CardText(kv.Value.Syms, kv.Value.Shown));
            if (_making != null)
                ToPeerMsg(pid, "_c_make", MakeArgs(_making, _now - _making.T0));   // (a joiner sees her mid-routine)
            if (_clearing != null)
                ToPeerMsg(pid, "_c_clear", ClearArgs(_clearing, _now - _clearing.T0));
        }

        /// <summary>Client: everyone's [buzz, flags] (pid -&gt; ...), my own bar state, the scratchers' text (eid -&gt; text).</summary>
        public readonly GdDict<int, (int Buzz, int Flags)> Shown = new GdDict<int, (int, int)>();
        public GdDict<string, object?> MyBar = new GdDict<string, object?>();
        public readonly GdDict<int, string> CardTexts = new GdDict<int, string>();
        int MeId => Casino.Game.Net.MyId;
        /// <summary>The drawn scratcher texts (eid) and drunk marks over heads (pid); only where something draws.</summary>
        readonly Dictionary<int, WText?> _cardT = new Dictionary<int, WText?>();
        readonly Dictionary<int, WText?> _tags = new Dictionary<int, WText?>();
        static readonly string[] TagText = { "", "~", "~ ~", "@ @", "Z z z" };
        static readonly Rgba[] TagCol = { new Rgba(1, 1, 1), new Rgba(1, 0.7f, 0.75f), new Rgba(1, 0.55f, 0.6f), new Rgba(1, 0.4f, 0.9f), new Rgba(0.7f, 0.8f, 1.0f) };

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_buzz":
                    Shown.Clear();
                    if (a[0] is GdDict<string, object?> all)
                        foreach (var kv in all)
                            if (int.TryParse(kv.Key, out int pid) && kv.Value is System.Collections.IList l && l.Count >= 2)
                                Shown[pid] = ((int)I(l[0]), (int)I(l[1]));
                    var mine = Shown.Get(MeId, (0, 0));
                    Casino.MyBuzz = mine.Buzz;
                    Casino.MyAsleep = (mine.Flags & 1) != 0;
                    break;
                case "_c_me":
                    if (a[0] is GdDict<string, object?> me)
                    {
                        MyBar = me;
                        Casino.MyMug = (int)I(me.Get("mug", 0L));
                    }
                    break;
                case "_c_say":
                    Talk.OnSay(a);   // (BarTalk: her line, its audio follows to those in range)
                    break;
                case "_c_make":
                    OnMake(a);   // (BarTable.Serve.cs: Lilith's routine for one order, the same legs on every client)
                    break;
                case "_c_clear":
                    OnClear(a);   // (BarTable.Clear.cs: she clears a stale glass)
                    break;
                case "_c_clear_stop":
                    Lilith.Current?.StopClear();
                    break;
                case "_c_card":
                {
                    int eid = (int)I(a[0]);
                    string txt = a[1] as string ?? "";
                    CardTexts[eid] = txt;
                    // bar.gd:1023-1036: the scratcher's floating text over it (shows within 8 m)
                    if (!Bld.Draws || !(Casino.Game.Entities.TryGetValue(eid, out var e) && e != null && e.Valid && e is UnityEngine.Component ec))
                        break;
                    if (!_cardT.TryGetValue(eid, out var l) || l == null)
                    {
                        l = Bld.LabelText(ec.transform, "", new Vec3(0, 0.25f, 0), 26, new Rgba(1, 0.95f, 0.6f), true, 0.004, 8);
                        if (l == null)
                            break;
                        l.Near = 8.0;
                        _cardT[eid] = l;
                    }
                    l.Text = txt;
                    break;
                }
            }
        }

        /// <summary>bar.gd:1091-1107 _draw_leds: BUZZED 52 / TAB 45 (no CUT OFF: the owner 2026-12-20).</summary>
        public override void ClientTick(double dt)
        {
            Talk.ClientTick(dt);
            DrawTags();
            if (Leds.Count == 0)
                return;
            double b = Casino.MyBuzz;
            int lv = B.LevelFor(b);
            long tab = I(MyBar.Get("tab", 0L));
            string txt = B.LevelNames[lv] + " " + (long)Math.Round(b) + "\nTAB " + ChipsRules.Fmt(tab);
            var cols = new[] { new Rgba(0.45f, 1, 0.5f), new Rgba(1, 0.85f, 0.3f), new Rgba(1, 0.6f, 0.3f), new Rgba(1, 0.4f, 0.5f), new Rgba(0.6f, 0.7f, 1) };
            var col = cols[lv];
            if (MyBar.ContainsKey("ord"))
            {
                // (my order on the rail's LEDs while it's in the works: diegetic, no screen text)
                int od = (int)I(MyBar.Get("ord", 0L));
                long ahead = I(MyBar.Get("ahead", 0L));
                string nm = od >= 0 && od < B.Drinks.Length ? B.Drinks[od].Name : "DRINK";
                txt = (ahead == 0 ? "LILITH IS MAKING\n" : ahead + " AHEAD OF\n") + nm;
                col = new Rgba(1f, 0.72f, 0.45f);
            }
            foreach (var lk in Leds)
            {
                if (lk.Status == txt && lk.StatusCol.Equals(col))
                    continue;
                lk.Status = txt;
                lk.StatusCol = col;
                lk.Redraw(0);
            }
        }

        /// <summary>bar.gd:1064-1088 _process: little marks over drunk heads (others see you stumble); foam moustaches.</summary>
        void DrawTags()
        {
            if (!Bld.Draws)
                return;
            List<int>? gone = null;
            foreach (var kv in _tags)
                if (!Shown.ContainsKey(kv.Key) || kv.Value == null)
                    (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null)
                foreach (int pid in gone)
                {
                    if (_tags[pid] is WText old && old != null)
                        UnityEngine.Object.Destroy(old.gameObject);
                    _tags.Remove(pid);
                }
            foreach (var kv in Shown)
            {
                if (!(Casino.PlayerOf(kv.Key) is UnityEngine.Component pc))
                    continue;
                int fl = kv.Value.Flags;
                int lv = (fl & 1) != 0 ? 4 : B.LevelFor(kv.Value.Buzz);
                if (!_tags.TryGetValue(kv.Key, out var tag) || tag == null)
                {
                    tag = Bld.LabelText(pc.transform, "", new Vec3(0, 1.55f, 0), 40, new Rgba(1, 0.6f, 0.7f), true, 0.006, 8);
                    if (tag == null)
                        continue;
                    _tags[kv.Key] = tag;
                }
                string txt = TagText[lv];
                if ((fl & 4) != 0)
                    txt = ("foam  " + txt).Trim();
                tag.Text = txt;
                var col = GdSpace.ToUnity(TagCol[lv]);
                if (tag.Color != col)
                    tag.Color = col;
                tag.transform.localPosition = GdSpace.ToUnity(new Vec3(0, 1.55f + 0.05f * MathF.Sin(UnityEngine.Time.time * 4.0f + kv.Key), 0));
            }
        }

        /// <summary>bar.gd:392-396 button_lit: every drink is lit (bar.gd unlit the boozy ones while cut off; no cut-off now).</summary>
        public override bool ButtonLit(string bid) => true;

        /// <summary>bar.gd:1110-1121 focus_xf: at your eyes over the button you pressed (the corner rail: from the north).</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            var at = Btn.PosOf(Id + "|" + lp.Value.Bid);
            if (!float.IsFinite(at.X))
                return null;
            if (lp.Value.Bid.StartsWith("k0.", StringComparison.Ordinal))
            {
                var c2 = new Vec3(at.X, L.C.Y + CasinoRoom.BarH - 0.16f, at.Z);
                var p2 = c2 + new Vec3(0, 0.95f, -1.3f);
                return new CasinoFocus { Pos = p2, Fw = Vec3.Normalize(c2 + new Vec3(0, 0.25f, 0.8f) - p2), Key = "r" };
            }
            int k = Math.Clamp((int)Math.Round((at.Z - L.C.Z - RailZ0) / RailGap), 0, Rail.Length - 1);
            var c = RailC(k);
            var pos = c + new Vec3(-1.3f, 0.95f, 0);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(c + new Vec3(0.8f, 0.25f, 0) - pos), Key = k.ToString() };
        }

        /// <summary>bar.gd:1130-1136 prompt: holding a drink, one key chip.</summary>
        public override string Prompt(IPlayer me) => Casino.MyMug == 1 ? "{use} sip" : (Casino.MyMug == 2 ? "{use} scratch" : "");
    }
}
