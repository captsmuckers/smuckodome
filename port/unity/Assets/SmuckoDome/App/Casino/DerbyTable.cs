using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using D = SmuckoDome.Core.Casino.DerbyRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/derby.gd (P4-CAS-30, over Core <see cref="DerbyRules"/>): THE SNAIL DERBY in THE BACK ROOM. Six
    /// wind-up snails race down their own lanes on a raised track table (TrackX0 east, the start, to TrackX1 west, the finish)
    /// every ~60 s. Bet at one of FOUR DERBY CONSOLES in front of the track: console 1 has no id prefix ("s3", "k5") and holds
    /// anyone; 2-4 are places "c1." .. "c3.". Type a bet on the keypad (10 to 100), press a snail's button to put it on that
    /// snail (again for more, up to 500 a race). The race is decided on the server at post time (the winner drawn at the
    /// posted odds) and sent as one "_c_race" (every snail's progress curve); clients play the curves (a late joiner from
    /// where the race is now). Nobody touches the race (fair play): the snails are not entities, nothing in the room moves them.
    /// The tote board's text, the lane numbers, the distance marks and the console labels are drawn here (world text); the
    /// snails, the finish arch and the board's final look are the PC's view card; the state they
    /// read is <see cref="Cs"/>, <see cref="SnailD"/> / <see cref="SnailRest"/>, <see cref="ToteHead"/> / <see cref="ToteRows"/> /
    /// <see cref="ToteCall"/>, <see cref="OddsText"/> / <see cref="MineText"/>, <see cref="FlashE"/>.
    /// </summary>
    public sealed class DerbyTable : CasinoTable
    {
        public const string Tid = "derby";
        public override string Id => Tid;
        public static readonly string[] Forms = { "hates loud noises", "had a big breakfast", "fast on a wet bar", "naps a lot", "Biscuit's favourite", "never finished a race" };
        public static readonly Rgba[] Cols =
        {
            new Rgba(1, 0.4f, 0.4f), new Rgba(0.4f, 0.7f, 1), new Rgba(1, 0.85f, 0.3f), new Rgba(0.6f, 1, 0.5f), new Rgba(0.9f, 0.55f, 1), new Rgba(1, 0.6f, 0.3f),
        };
        // derby.gd:67-73 the track and the consoles
        public const float LaneW = 0.3f, Tilt = 30.0f, ConW = 1.62f, ConD = 0.5f, SnailA0 = -0.06f, SnailPitch = 0.148f;
        /// <summary>derby.gd:69 casino x of each console, east to west: [0] the original one (no id prefix), then c1, c2, c3.</summary>
        public static readonly float[] ConXs = { -5.4f, -7.6f, -9.8f, -12.0f };
        static readonly Vec3 Across = new Vec3(-1, 0, 0);   // the player's right, facing the track (south)

        // ------------------------------------------------------------------ server state
        public string Phase = "bets";
        public double Timer = D.CycleBets;
        public DerbyCard Card = new DerbyCard();
        public List<int> Odds => Card.Odds;
        public List<List<(double T, double D)>> Curves = new List<List<(double T, double D)>>();
        public int Winner = -1;
        public readonly List<DerbyBet> Bets = new List<DerbyBet>();
        public double RaceT;
        GodotRng _rng = new GodotRng(1);
        bool _dirty = true;
        double _refresh;
        /// <summary>pid -> the console they last pressed (where their LED flashes).</summary>
        public readonly GdDict<int, int> ConOf = new GdDict<int, int>();
        readonly GdDict<int, int> _lastPaid = new GdDict<int, int>();
        readonly GdDict<int, string> _mineSent = new GdDict<int, string>();
        /// <summary>derby.gd:43 st (labs): races run, wins per snail (kept in Core Store.Derby across closings).</summary>
        public int Races;
        public readonly int[] Wins = new int[D.N];

        /// <summary>Every peer: each console's bet keypad and its race LED (display only).</summary>
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<CasinoKeypad> RaceLeds = new List<CasinoKeypad>();

        public DerbyTable()
        {
            Steps = Array.Empty<long>();
            BetMin = D.MinBet;
            BetMax = D.MaxBet;
            Limit = D.Limit;
        }

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static float TrackLoZ() => CasinoRoom.TrackZ - LaneW * D.N * 0.5f;
        /// <summary>derby.gd:82 con_c: console i's centre.</summary>
        public static Vec3 ConC(int i = 0) => L.At(new Vec3(ConXs[i], 0.98f, TrackLoZ() - 0.42f - 0.32f));
        public static string PreOf(int i) => i == 0 ? "" : "c" + i + ".";
        public static Vec3 DeskN() => new Vec3(0, MathF.Cos(Tilt * MathF.PI / 180f), -MathF.Sin(Tilt * MathF.PI / 180f));
        public static Vec3 DeskD() => new Vec3(0, -MathF.Sin(Tilt * MathF.PI / 180f), -MathF.Cos(Tilt * MathF.PI / 180f));
        /// <summary>derby.gd:102 on_desk: u toward the player, a across (+ = the player's right).</summary>
        public static Vec3 OnDesk(float u, float a, int i = 0) => ConC(i) + DeskD() * u + Across * a;
        /// <summary>derby.gd:107 con_spot: where you stand to use console i.</summary>
        public static Vec3 ConSpot(int i = 0) { var c = ConC(i); return new Vec3(c.X, L.C.Y, c.Z - 0.75f); }

        /// <summary>derby.gd:111-116 at_console: the floor in front of any console (casino_layout, Godot area 448).</summary>
        public static bool AtConsole(Vec3 pos)
        {
            for (int i = 0; i < ConXs.Length; i++)
            {
                var d = pos - ConSpot(i);
                if (Math.Abs(d.X) < 0.75f && d.Z > -0.3f && d.Z < 0.5f && d.Y < 2.0f)
                    return true;
            }
            return false;
        }

        /// <summary>derby.gd:120-127 con_of / bare: "s3" -&gt; 0, "c2.s3" -&gt; 2; the id without the prefix.</summary>
        public static int ConOfBid(string bid) => bid.StartsWith("c", StringComparison.Ordinal) && bid.IndexOf('.') == 2 ? bid[1] - '0' : 0;
        public static string Bare(string bid) => ConOfBid(bid) > 0 ? bid.Substring(3) : bid;

        public static float LaneZ(int i) => TrackLoZ() + LaneW * (i + 0.5f);
        /// <summary>derby.gd:216 snail_pos: snail i at d (0..1) of the track.</summary>
        public static Vec3 SnailPos(int i, double d) =>
            L.At(new Vec3((float)GdMath.Lerp(CasinoRoom.TrackX0, CasinoRoom.TrackX1, Math.Clamp(d, 0.0, 1.0)), CasinoRoom.TrackH + 0.01f, LaneZ(i)));

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>derby.gd:243-297 build: the raised track table (solid: nobody walks across the race), the consoles. The lanes,
        /// brass rails, gate, checkered finish and snails are the PC's view (placeholders here; the tote board, posts and text are built).</summary>
        public override void Build()
        {
            float w = LaneW * D.N;
            float xe = CasinoRoom.TrackX0 + 0.6f, xw = CasinoRoom.TrackX1 - 0.6f, ln = xe - xw, xm = (xe + xw) * 0.5f;
            Bld.Collider(Root, new Vec3(ln, 1.2f, w + 0.3f), L.At(new Vec3(xm, 0.6f, CasinoRoom.TrackZ)));
            if (Bld.Draws)
            {
                Bld.Box(Root, new Vec3(ln, CasinoRoom.TrackH, w + 0.3f), L.At(new Vec3(xm, CasinoRoom.TrackH * 0.5f, CasinoRoom.TrackZ)), CasinoRoom.Panel, default, false);
                for (int i = 0; i < D.N; i++)
                {
                    var lc = Cols[i].Darkened(0.55).Lerp(CasinoRoom.Felt, 0.5);
                    Bld.Box(Root, new Vec3(ln - 0.1f, 0.01f, LaneW - 0.02f), L.At(new Vec3(xm, CasinoRoom.TrackH + 0.005f, LaneZ(i))), i % 2 == 0 ? lc : lc.Lightened(0.12), default, false);
                    // derby.gd:257-258: the lane's number painted at the gate
                    var num = WText.Of(Bld.Paint(Root, (i + 1).ToString(), L.At(new Vec3(CasinoRoom.TrackX0 + 0.35f, CasinoRoom.TrackH + 0.012f, LaneZ(i))), 64,
                        Cols[i].Lightened(0.3), 90.0));
                    if (num != null)
                        num.PixelSize = 0.0035;
                }
                for (int qi = 0; qi < 3; qi++)   // derby.gd:271-277: the distance posts along the far rail, their marks over them
                {
                    float px = (float)GdMath.Lerp(CasinoRoom.TrackX0, CasinoRoom.TrackX1, (qi + 1) * 0.25);
                    Bld.Box(Root, new Vec3(0.04f, 0.35f, 0.04f), L.At(new Vec3(px, CasinoRoom.TrackH + 0.17f, CasinoRoom.TrackZ + w * 0.5f + 0.12f)), new Rgba(0.95f, 0.95f, 0.9f), default, false);
                    Bld.LabelText(Root, new[] { "1/4", "1/2", "3/4" }[qi], L.At(new Vec3(px, CasinoRoom.TrackH + 0.45f, CasinoRoom.TrackZ + w * 0.5f + 0.12f)), 30,
                        new Rgba(1, 1, 0.9f), false, 0.004, 14, null, 180.0);
                }
                ToteBoard();
                // derby.gd:269-270: FINISH over the line (on the far rail's post)
                var fin = CasinoRoom.Neon(Root, "FINISH", L.At(new Vec3(CasinoRoom.TrackX1, CasinoRoom.TrackH + 1.1f, CasinoRoom.TrackZ + w * 0.5f + 0.1f)), 40, new Rgba(1, 0.95f, 0.6f), 180f);
                if (WText.Of(fin) is WText fw)
                    fw.PixelSize = 0.0045;
                Snails();
            }
            for (int ci = 0; ci < ConXs.Length; ci++)
                Console(ci);
        }

        readonly UnityEngine.Transform?[] _snails = new UnityEngine.Transform?[D.N];

        /// <summary>derby.gd:279-294: the snails: a coloured shell with its number (facing the consoles), a pale body, eye stalks
        /// (head toward -x: the finish). Visual only; ClientTick moves them.</summary>
        void Snails()
        {
            var body = new Rgba(0.78f, 0.86f, 0.55f);
            for (int i = 0; i < D.N; i++)
            {
                var sn = new UnityEngine.GameObject("snail " + (i + 1)).transform;
                sn.SetParent(Root, false);
                sn.localPosition = GdSpace.ToUnity(SnailPos(i, 0.0));
                Bld.Box(sn, new Vec3(0.26f, 0.05f, 0.09f), new Vec3(-0.02f, 0.025f, 0), body, default, false);
                Bld.Cyl(sn, 0.1, 0.09, new Vec3(0.03f, 0.12f, 0), Cols[i], new Vec3(90, 0, 0), false);
                Bld.Cyl(sn, 0.055, 0.095, new Vec3(0.03f, 0.12f, 0), Cols[i].Darkened(0.3), new Vec3(90, 0, 0), false);
                foreach (float sd in new[] { -1f, 1f })
                    Bld.Box(sn, new Vec3(0.015f, 0.09f, 0.015f), new Vec3(-0.13f, 0.09f, sd * 0.025f), body, new Vec3(0, 0, 20), false);
                Bld.LabelText(sn, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), new Vec3(0.03f, 0.12f, -0.05f), 48, new Rgba(1, 1, 1), false, 0.0028, 8,
                    new Rgba(0.1f, 0.05f, 0.05f), 180.0);   // (the number faces the consoles)
                _snails[i] = sn;
            }
        }

        /// <summary>derby.gd:136-193 _console: keypad, presets, bet LED, race LED, a snail button each.</summary>
        void Console(int ci)
        {
            var n = DeskN();
            var d = DeskD();
            var c = ConC(ci);
            string pre = PreOf(ci);
            Bld.Collider(Root, new Vec3(ConW, 0.8f, 0.34f), new Vec3(c.X, L.C.Y + 0.42f, c.Z + 0.04f));
            var k = new CasinoKeypad(Btn, this, pre, D.MinBet, D.MaxBet, D.StartBet);
            k.BuildKeys(Root, OnDesk(-0.12f, -0.74f, ci) + n * 0.002f, Across, d, n, 0.066f, 0.076f);
            k.BuildPresets(Root, OnDesk(-0.12f, -0.495f, ci), Across, d, n, 0.064f, 0.076f);
            k.BuildLed(Root, OnDesk(-0.1f, -0.325f, ci) + n * 0.001f, -d, n, 0.17f, 0.13f);
            Kps.Add(k);
            var rl = new CasinoKeypad(Btn, this, pre + "race.", 0, 0, 0);
            rl.BuildLed(Root, OnDesk(0.075f, -0.325f, ci) + n * 0.001f, -d, n, 0.17f, 0.13f);
            rl.LimText = "THE RACE";
            RaceLeds.Add(rl);
            for (int i = 0; i < D.N; i++)
                Btn.Add(this, pre + "s" + i, Root, WorldButtonPose.Face(OnDesk(0.01f, SnailA0 + i * SnailPitch, ci), n, -d), new ButtonOptions
                {
                    Glyph = (i + 1).ToString(), Label = "BET ON " + D.Names[i], Color = Cols[i], Size = new Vec3(0.105f, 0.045f, 0.105f), GlyphH = 0.06, Round = true,
                });
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(ConW - 0.04f, 0.8f, 0.3f), new Vec3(c.X, L.C.Y + 0.4f, c.Z + 0.04f), CasinoRoom.Panel, default, false);
            // derby.gd:177-189: per snail, the odds on a little screen over its button, its name and my chips under it
            var face = WText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
            var plate = CasinoRoom.Neon(Root, "DERBY " + (ci + 1), new Vec3(c.X, L.C.Y + 0.35f, c.Z - 0.12f), 34, new Rgba(0.6f, 1.0f, 0.5f), 180f);   // (derby.gd:192-193)
            if (WText.Of(plate) is WText pw)
                pw.PixelSize = 0.0032;
            var ol = new WText?[D.N];
            var ml = new WText?[D.N];
            for (int i = 0; i < D.N; i++)
            {
                float a = SnailA0 + i * SnailPitch;
                var sp = OnDesk(-0.115f, a, ci) + n * 0.004f;
                var scr = Bld.Box(Root, new Vec3(0.11f, 0.01f, 0.065f), sp, new Rgba(0.03f, 0.05f, 0.04f), default, false);
                scr.transform.localRotation = GdSpace.ToUnity(SmuckoDome.Game.WorldButtons.WorldButtonsNode.FaceRot(WorldButtonPose.Face(sp, n, -d)));
                ol[i] = FaceLabel("", OnDesk(-0.115f, a, ci) + n * 0.011f, 0.035, new Rgba(0.45f, 1, 0.5f), face);
                FaceLabel(D.Names[i], OnDesk(0.083f, a, ci) + n * 0.003f, 0.019, Cols[i].Lightened(0.3), face);
                ml[i] = FaceLabel("", OnDesk(0.13f, a, ci) + n * 0.003f, 0.019, new Rgba(1, 0.9f, 0.45f), face);
            }
            _oddsT.Add(ol);
            _mineT.Add(ml);
        }

        /// <summary>derby.gd:196-208 _face_label: printed on the console's face (h metres an em). Visual only.</summary>
        WText? FaceLabel(string text, Vec3 at, double h, Rgba col, UnityEngine.Quaternion face)
        {
            var l = Bld.LabelText(Root, text, at, 40, col, false, h / 40.0, 6, new Rgba(0.08f, 0.05f, 0.03f), 0.0, false);
            if (l != null)
                l.transform.localRotation = face;
            return l;
        }

        /// <summary>derby.gd:304-338 _tote_board: the board on the far (south) wall facing the consoles: a row a snail (its colour,
        /// "1 GARY", the odds, its form or place), the head line over them and the commentary under. Visual only.</summary>
        void ToteBoard()
        {
            var tb = new UnityEngine.GameObject("ToteBoard").transform;
            tb.SetParent(Root, false);
            tb.localPosition = GdSpace.ToUnity(L.At(new Vec3((CasinoRoom.TrackX0 + CasinoRoom.TrackX1) * 0.5f, 3.3f, L.BackHi.Y - 0.1f)));
            tb.localRotation = GdSpace.EulerDegToUnity(new Vec3(0, 180, 0));   // (its face looks north, into the room)
            Bld.Box(tb, new Vec3(7.4f, 3.1f, 0.06f), new Vec3(0, 0, -0.02f), CasinoRoom.Brass, default, false);
            Bld.Box(tb, new Vec3(7.2f, 2.9f, 0.08f), new Vec3(0, 0, 0.03f), new Rgba(0.05f, 0.07f, 0.05f), default, false);
            CasinoRoom.Neon(tb, "SNAIL DERBY", new Vec3(0, 1.72f, 0.09f), 72, new Rgba(0.6f, 1.0f, 0.5f));   // (derby.gd:315)
            _toteHeadT = ToteLabel(tb, new Vec3(0, 1.1f, 0.08f), 0.0085, new Rgba(1, 0.85f, 0.3f));
            for (int i = 0; i < D.N; i++)
            {
                float y = 0.66f - i * 0.33f;
                CasinoRoom.Glow(tb, new Vec3(0.24f, 0.24f, 0.02f), new Vec3(-3.25f, y, 0.08f), Cols[i], 1.6f);
                _toteRowT[i] = new[]
                {
                    ToteLabel(tb, new Vec3(-2.0f, y, 0.08f), 0.0068, new Rgba(0.95f, 1.0f, 0.85f)),
                    ToteLabel(tb, new Vec3(-0.2f, y, 0.08f), 0.0068, new Rgba(1, 0.85f, 0.3f)),
                    ToteLabel(tb, new Vec3(1.9f, y, 0.08f), 0.0062, new Rgba(0.75f, 0.9f, 0.75f)),
                };
            }
            _toteCallT = ToteLabel(tb, new Vec3(0, -1.3f, 0.08f), 0.0062, new Rgba(1, 0.6f, 0.35f));
        }

        static WText? ToteLabel(UnityEngine.Transform parent, Vec3 at, double px, Rgba col) => Bld.LabelText(parent, "", at, 48, col, false, px, 0, null, 0.0, false);

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            // (the tally outlives the casino closing: Core Store.Derby; the next race gets a fresh card)
            if (Store.Derby.Get("races", null) is long r)
                Races = (int)r;
            if (Store.Derby.Get("wins", null) is System.Collections.IList wl)
                for (int i = 0; i < D.N && i < wl.Count; i++)
                    Wins[i] = (int)I(wl[i]);
            NewCard();
        }

        /// <summary>Labs: a seeded race card and winner.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        /// <summary>derby.gd:353-381 _new_card.</summary>
        public void NewCard()
        {
            Card = D.NewCard(_rng);
            _dirty = true;
        }

        void SaveTally()
        {
            var wl = new List<object?>();
            foreach (var x in Wins)
                wl.Add((long)x);
            Store.Derby["races"] = (long)Races;
            Store.Derby["wins"] = wl;
        }

        /// <summary>derby.gd:436-459 _start_race: the winner is drawn now at the posted odds, the show is made up round it.</summary>
        void StartRace()
        {
            Phase = "race";
            RaceT = 0.0;
            var race = D.StartRace(_rng, Card.Strength);
            Winner = race.Winner;
            Curves = race.Curves;
            Races++;
            SaveTally();
            Bcast("_c_race", CurvesWire(), 0.0);
            Casino.Game.Sfx("bell", L.At(new Vec3(CasinoRoom.TrackX0, 1.4f, CasinoRoom.TrackZ)), 0.8, 1.3);
            _dirty = true;
        }

        List<object?> CurvesWire()
        {
            var l = new List<object?>(Curves.Count);
            foreach (var c in Curves)
            {
                var pts = new List<object?>(c.Count);
                foreach (var (t, d) in c)
                    pts.Add(new List<object?> { t, d });
                l.Add(pts);
            }
            return l;
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => Phase == "bets";

        public override bool InRange(IPlayer p)
        {
            for (int i = 0; i < ConXs.Length; i++)
                if (Vec3.Distance(p.Position, ConC(i)) <= CasinoButtons.Reach + 0.3)
                    return true;
            return false;
        }

        public override bool Legal(string kind) => D.Legal(kind);

        public override void OnBet(int pid, string kind, long amount)
        {
            D.OnBet(Bets, pid, kind, (int)amount);
            _dirty = true;
            Casino.Game.Sfx("clink", ConC(ConOf.Get(pid, 0)), 0.6, 1.2);
        }

        /// <summary>derby.gd:490-494 button_enabled: the keypads always; a snail only between races.</summary>
        public override bool ButtonEnabled(int pid, string bid)
        {
            int ci = ConOfBid(bid);
            if (ci < Kps.Count && Kps[ci].Handles(bid))
                return true;
            return Bare(bid).StartsWith("s", StringComparison.Ordinal) && Phase == "bets";
        }

        /// <summary>derby.gd:497-528 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            int ci = ConOfBid(bid);
            if (ci >= Kps.Count)
                return;
            var k = Kps[ci];
            ConOf[pid] = ci;
            if (k.Handles(bid))
            {
                k.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            string b = Bare(bid);
            if (!b.StartsWith("s", StringComparison.Ordinal) || !int.TryParse(b.Substring(1), out int i) || i < 0 || i >= D.N)
                return;
            long v = k.K.Value(pid);
            if (!k.K.Ok(pid, Chips(pid)))
            {
                k.Flash(pid, v > Chips(pid) && v >= D.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", D.MinBet, D.MaxBet));
                if (v > Chips(pid))
                    Casino.PityCheck(pid);
                return;
            }
            string err = Casino.TryBet(pid, Id, i.ToString(), v);
            k.K.Used(pid);
            if (err == "")
                k.Flash(pid, ChipsRules.Fmt(v) + " ON " + D.Names[i] + "\nPAYS " + ChipsRules.Fmt(v * (Odds[i] + 1)), new Rgba(0.5f, 1.0f, 0.45f), 2.2);
            else if (err == "limit")
                k.Flash(pid, "LIMIT " + Limit + " A RACE");
            else if (err == "balance")
            {
                k.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
            else if (err == "closed")
                k.Flash(pid, "THEY'RE OFF");
        }

        /// <summary>derby.gd:531-559 tick.</summary>
        public override void Tick(double dt)
        {
            switch (Phase)
            {
                case "bets":
                    Timer -= dt;
                    if (Timer <= 0.0)
                        StartRace();
                    break;
                case "race":
                {
                    RaceT += dt;
                    bool done = true;
                    for (int i = 0; i < D.N; i++)
                        if (RaceT < D.FinishTime(Curves[i]))
                            done = false;
                    int first = D.FirstHome(Curves);
                    if ((RaceT >= D.FinishTime(Curves[first]) + 0.5 && done) || RaceT > D.Race + 12.0)
                        Resolve(first);
                    break;
                }
            }
            if (Phase == "show")
            {
                Timer -= dt;
                if (Timer <= 0.0)
                {
                    Phase = "bets";
                    Timer = D.CycleBets;
                    NewCard();
                }
            }
            _refresh -= dt;
            if (_dirty || _refresh <= 0.0)
            {
                _dirty = false;
                _refresh = 3.0;   // (a slow refresh; joiners get OnJoin)
                Bcast("_c_state", State());
            }
            SendMine();
        }

        /// <summary>derby.gd:562-585 _resolve: every ticket settled at the posted odds, each player's result on their LED.</summary>
        void Resolve(int first)
        {
            Winner = first;
            Phase = "show";
            Timer = D.Show;
            Wins[first]++;
            SaveTally();
            var won = new GdDict<int, long>();
            foreach (var (pid, amt, pay, _) in D.Resolve(Bets, Card.Odds, first, _lastPaid))
            {
                Casino.Settle(Id, pid, amt, pay, true);
                won[pid] = won.Get(pid, 0) + pay;
            }
            foreach (var pid in won.Keys())
            {
                var k = Kps[ConOf.Get(pid, 0)];
                if (won[pid] > 0)
                    k.Flash(pid, "WIN " + ChipsRules.Fmt(won[pid]), new Rgba(0.5f, 1.0f, 0.45f), 6.0);
                else
                    k.Flash(pid, "NO LUCK", new Rgba(1, 0.4f, 0.35f), 3.0);
            }
            Casino.Game.Sfx("cash", L.At(new Vec3(CasinoRoom.TrackX1, 1.4f, CasinoRoom.TrackZ)), 1.0, 1.0);
            _dirty = true;
        }

        /// <summary>derby.gd:592-597 on_gone: tickets come back before the bell; once they're off the race decides them.</summary>
        public override bool OnGone(int pid)
        {
            if (Phase != "bets")
                return false;
            Bets.RemoveAll(b => b.Pid == pid);
            _dirty = true;
            return true;
        }

        public override void Teardown() => Bets.Clear();   // (casino.teardown refunds the escrow)

        /// <summary>derby.gd:604-613 _state.</summary>
        GdDict<string, object?> State()
        {
            var od = new List<object?>();
            foreach (var o in Card.Odds)
                od.Add((long)o);
            return new GdDict<string, object?>
            {
                ["ph"] = Phase, ["t"] = Phase == "bets" ? (long)Math.Ceiling(Timer) : 0L, ["odds"] = od, ["win"] = (long)(Phase == "show" ? Winner : -1),
                ["photo"] = Phase != "bets" && Curves.Count == D.N && D.PhotoFinish(Curves), ["rt"] = Phase == "race" ? GdMath.Snapped(RaceT, 0.05) : 0.0,
            };
        }

        /// <summary>derby.gd:618-626 my_state's derby_mine / derby_paid: each bettor's own chips per snail (and what the last race
        /// paid them, while the result is up), to them alone when it changes ("_c_mine": {snail: chips}, paid).</summary>
        void SendMine()
        {
            var pids = new HashSet<int>(_mineSent.Keys());
            foreach (var b in Bets)
                pids.Add(b.Pid);
            if (Phase == "show")
                foreach (var pid in _lastPaid.Keys())
                    pids.Add(pid);
            foreach (var pid in pids)
            {
                var mine = D.Mine(Bets, pid);
                long paid = Phase == "show" ? _lastPaid.Get(pid, 0) : 0;
                var wire = new GdDict<string, object?>();
                string key = "";
                for (int i = 0; i < D.N; i++)
                    if (mine.Get(i, 0) > 0)
                    {
                        wire[i.ToString()] = (long)mine[i];
                        key += i + ":" + mine[i] + ",";
                    }
                key += "/" + paid;
                if (_mineSent.Get(pid, "/0") == key)
                    continue;
                if (key == "/0")
                    _mineSent.Remove(pid);
                else
                    _mineSent[pid] = key;
                ToPeerMsg(pid, "_c_mine", wire, paid);
            }
        }

        /// <summary>derby.gd:630-633 on_join: the board and, mid-race, the snails from where they are now (not the gate).</summary>
        public override void OnJoin(int pid)
        {
            ToPeerMsg(pid, "_c_state", State());
            if (Phase == "race")
                ToPeerMsg(pid, "_c_race", CurvesWire(), RaceT);
            _mineSent.Remove(pid);
        }

        /// <summary>derby.gd:637-643 lab_rtp (Core LabRtp from this table's rng).</summary>
        public (double Rtp, bool Ok) LabRtp(int races) => D.LabRtp(_rng, races);

        // ------------------------------------------------------------------ client

        /// <summary>Client: the table state ("ph", "t", "odds", "win", "photo", "rt").</summary>
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        /// <summary>Client: the race's curves and where we are in it (-1 = no race showing).</summary>
        public readonly List<List<(double T, double D)>> CCurves = new List<List<(double T, double D)>>();
        public double CT = -1.0;
        /// <summary>Client: my chips per snail, and what the last race paid me (while the result is up).</summary>
        public readonly GdDict<int, long> Mine = new GdDict<int, long>();
        public long MyPaid;
        /// <summary>The view reads these: each snail's distance (0..1), resting (tipped over when i % 3 == 0), its wobble (deg).</summary>
        public readonly double[] SnailD = new double[D.N];
        public readonly bool[] SnailRest = new bool[D.N];
        public readonly double[] SnailWobble = new double[D.N];
        /// <summary>The tote board's text (drawn on the board by DrawTote where something draws): the head line and colour, a row a snail [name, odds, form/place] and its
        /// colour, the commentary line.</summary>
        public string ToteHead = "";
        public Rgba ToteHeadCol;
        public readonly string[][] ToteRows = new string[D.N][];
        public readonly Rgba[] ToteRowCol = new Rgba[D.N];
        public string ToteCall = "";
        /// <summary>The drawn tote board and console labels (only where something draws; DrawTote / DrawConsole fill them).</summary>
        WText? _toteHeadT, _toteCallT;
        readonly WText?[][] _toteRowT = new WText?[D.N][];
        readonly List<WText?[]> _oddsT = new List<WText?[]>(), _mineT = new List<WText?[]>();
        /// <summary>The consoles' labels (the same on every console: they're mine): odds over each snail button, my chips under it.</summary>
        public readonly string[] OddsText = new string[D.N];
        public readonly string[] MineText = new string[D.N];
        /// <summary>The photo-finish flash at the line (light energy, 8 -&gt; 0).</summary>
        public double FlashE;
        public static Vec3 FlashPos() => L.At(new Vec3(CasinoRoom.TrackX1, CasinoRoom.TrackH + 1.4f, CasinoRoom.TrackZ - 1.0f));
        public int RacesSeen;
        string _call = "";
        double _callT;
        int _leader = -1;
        readonly HashSet<string> _restSaid = new HashSet<string>();
        bool _photoFx;
        double _clock;

        string Ph => Cs.Get("ph", "bets") as string ?? "bets";
        bool CsPhoto => Cs.Get("photo", false) is bool b && b;

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_state":
                    if (a[0] is GdDict<string, object?> s)
                    {
                        string was = Ph;
                        Cs = s;
                        string ph = Ph;
                        if (ph == "race" && CT >= 0.0 && Math.Abs(CT - F(s.Get("rt", CT))) > 0.5)
                            CT = F(s.Get("rt", CT));   // (back in step with the server's race: a hitch, or joined mid-race)
                        if (was == "race" && ph == "show" && !Casino.Game.Roster.Dedicated)
                        {
                            int w = (int)I(s.Get("win", 0L));
                            Say(D.Names[Math.Max(0, w)] + (CsPhoto ? " BY A SHELL!" : " WINS!"));
                            SmuckoDome.Game.Audio.AudioSystem.At("cash", L.At(new Vec3(CasinoRoom.TrackX1, 1.6f, CasinoRoom.TrackZ)), 0.8, 1.2);
                        }
                    }
                    break;
                case "_c_race":
                    CCurves.Clear();
                    if (a[0] is System.Collections.IList cv)
                        foreach (var c in cv)
                        {
                            var pts = new List<(double, double)>();
                            if (c is System.Collections.IList pl)
                                foreach (var p in pl)
                                    if (p is System.Collections.IList xy && xy.Count >= 2)
                                        pts.Add((F(xy[0]), F(xy[1])));
                            CCurves.Add(pts);
                        }
                    double at = a.Count > 1 ? F(a[1]) : 0.0;
                    CT = at;
                    _leader = -1;
                    _restSaid.Clear();
                    _photoFx = false;
                    RacesSeen++;
                    Say(at < 1.0 ? "AND THEY'RE OFF!" : "");
                    break;
                case "_c_mine":
                    Mine.Clear();
                    if (a[0] is GdDict<string, object?> md)
                        foreach (var kv in md)
                            if (int.TryParse(kv.Key, out int si))
                                Mine[si] = I(kv.Value);
                    MyPaid = a.Count > 1 ? I(a[1]) : 0;
                    break;
            }
        }

        void Say(string t)
        {
            if (t == "")
                return;
            _call = t;
            _callT = 2.6;
        }

        /// <summary>derby.gd:692-700 order_now: the running order (lane indices, leader first).</summary>
        public List<int> OrderNow()
        {
            var o = new List<int>();
            for (int i = 0; i < D.N; i++)
                o.Add(i);
            if (CCurves.Count < D.N || CT < 0.0)
                return o;
            var d = new double[D.N];
            for (int i = 0; i < D.N; i++)
                d[i] = D.AtTime(CCurves[i], CT);
            o.Sort((x, y) =>
            {
                if (d[x] != d[y])
                    return d[y].CompareTo(d[x]);
                int c = D.FinishTime(CCurves[x]).CompareTo(D.FinishTime(CCurves[y]));
                return c != 0 ? c : x.CompareTo(y);
            });
            return o;
        }

        /// <summary>derby.gd:710-731 _commentary: who leads, who stopped, the stretch, a photo finish (the same race on every client).</summary>
        void Commentary(double dt)
        {
            _callT -= dt;
            if (CT < 0.0 || CCurves.Count < D.N)
                return;
            var o = OrderNow();
            int lead = o[0];
            double d0 = D.AtTime(CCurves[lead], CT);
            if (d0 >= 1.0)
                return;
            if (lead != _leader && CT > 1.5)
                Say(D.Names[lead] + (_leader >= 0 ? " TAKES THE LEAD" : " GETS AWAY FIRST"));
            _leader = lead;
            for (int i = 0; i < D.N; i++)
                if (D.Resting(CCurves[i], CT) && _restSaid.Add(i.ToString()))
                    Say(new[] { D.Names[i] + " TIPPED OVER!", D.Names[i] + " STOPS FOR A NAP", "BISCUIT LICKED " + D.Names[i] + "!" }[i % 3]);
            double d1 = D.AtTime(CCurves[o[1]], CT);
            if (d0 > 0.8 && d0 - d1 < 0.04 && !_photoFx && CsPhoto)
            {
                _photoFx = true;
                Say("NECK AND NECK...");
            }
            else if (d0 > 0.75 && _callT < 0.0)
                Say("THE STRETCH: " + D.Names[o[0]] + ", " + D.Names[o[1]]);
        }

        /// <summary>derby.gd:734-756 _process (the state only; the snails' nodes are the view's).</summary>
        public override void ClientTick(double dt)
        {
            _clock += dt;
            string ph = Ph;
            if (CT >= 0.0)
                CT += dt;
            for (int i = 0; i < D.N; i++)
            {
                double d = ph != "bets" && i < CCurves.Count ? D.AtTime(CCurves[i], CT) : 0.0;
                bool rest = ph == "race" && i < CCurves.Count && D.Resting(CCurves[i], CT);
                SnailD[i] = d;
                SnailRest[i] = rest && i % 3 == 0;
                SnailWobble[i] = ph == "race" && !rest && d < 1.0 ? Math.Sin(_clock * 12.0 + i) * 4.0 : 0.0;
                if (_snails[i] is UnityEngine.Transform sn)   // (derby.gd:744-749)
                {
                    sn.localPosition = GdSpace.ToUnity(SnailPos(i, d));
                    sn.localRotation = Bld.EulerDeg(new Vec3(SnailRest[i] ? 70f : 0f, 0, (float)SnailWobble[i]));
                }
            }
            if (ph == "bets")
                CT = -1.0;
            if (ph == "race")
                Commentary(dt);
            else
                _callT -= dt;
            PhotoFlash(ph, dt);
            DrawTote(ph);
            DrawConsole(ph);
        }

        /// <summary>derby.gd:760-774 _photo_flash: a white flash at the line as the first two cross.</summary>
        void PhotoFlash(string ph, double dt)
        {
            FlashE = Math.Max(0.0, FlashE - dt * 30.0);
            if (ph == "race" && CsPhoto && CCurves.Count == D.N && CT >= 0.0)
            {
                var o = OrderNow();
                if (D.AtTime(CCurves[o[0]], CT) >= 1.0 && _restSaid.Add("flash"))
                {
                    FlashE = 8.0;
                    Say("PHOTO FINISH!");
                    if (!Casino.Game.Roster.Dedicated)
                        SmuckoDome.Game.Audio.AudioSystem.At("click", FlashPos(), 0.9, 0.6);
                }
            }
        }

        static readonly string[] Places = { "1ST", "2ND", "3RD", "4TH", "5TH", "6TH" };

        List<long> CsOdds()
        {
            var l = new List<long>();
            if (Cs.Get("odds", null) is System.Collections.IList od)
                foreach (var x in od)
                    l.Add(I(x));
            return l;
        }

        /// <summary>derby.gd:777-809 _draw_tote (the text; the board itself is the view's).</summary>
        void DrawTote(string ph)
        {
            var od = CsOdds();
            int w = (int)I(Cs.Get("win", -1L));
            switch (ph)
            {
                case "bets":
                    ToteHead = "POST TIME IN " + I(Cs.Get("t", 0L));
                    ToteHeadCol = new Rgba(1, 0.85f, 0.3f);
                    break;
                case "race":
                    ToteHead = "AND THEY'RE OFF!";
                    ToteHeadCol = new Rgba(1, 0.55f, 0.3f);
                    break;
                default:
                    long ow = w >= 0 && w < od.Count ? od[w] : 0;
                    ToteHead = D.Names[Math.Max(0, w)] + " WINS   " + ow + ":1   10 PAYS " + 10 * (ow + 1);
                    ToteHeadCol = new Rgba(0.5f, 1.0f, 0.45f);
                    break;
            }
            var o = ph != "bets" ? OrderNow() : null;
            for (int i = 0; i < D.N; i++)
            {
                long oi = i < od.Count ? od[i] : 0;
                var col = new Rgba(0.95f, 1.0f, 0.85f);
                string third;
                if (ph == "bets" || o == null)
                    third = Forms[i];
                else
                {
                    int place = o.IndexOf(i) + 1;
                    third = Places[place - 1];
                    col = ph == "show" && i == w ? new Rgba(0.5f, 1.0f, 0.45f) : (place == 1 ? new Rgba(1, 0.9f, 0.5f) : new Rgba(0.8f, 0.85f, 0.75f));
                }
                ToteRows[i] = new[] { (i + 1) + "  " + D.Names[i], oi > 0 ? oi + ":1" : "", third };
                ToteRowCol[i] = col;
            }
            ToteCall = _callT > 0.0 || ph == "show" ? _call : "";
            if (_toteHeadT == null)
                return;
            _toteHeadT.Text = ToteHead;
            TintTo(_toteHeadT, ToteHeadCol);
            for (int i = 0; i < D.N; i++)
            {
                var row = _toteRowT[i];
                if (row == null)
                    continue;
                for (int k = 0; k < 3; k++)
                    if (row[k] is WText t)
                    {
                        t.Text = ToteRows[i][k];
                        if (k != 1)   // (the odds column keeps its colour)
                            TintTo(t, ToteRowCol[i]);
                    }
            }
            if (_toteCallT != null)
                _toteCallT.Text = ToteCall;
        }

        static void TintTo(WText t, Rgba c)
        {
            var u = GdSpace.ToUnity(c);
            if (t.Color != u)
                t.Color = u;
        }

        /// <summary>derby.gd:814-845 _draw_console: the odds over each snail button, my chips under it (after the race, what the
        /// winner paid me), the race LED.</summary>
        void DrawConsole(string ph)
        {
            var od = CsOdds();
            int w = (int)I(Cs.Get("win", -1L));
            string txt;
            var col = new Rgba(1, 0.85f, 0.3f);
            if (ph == "bets")
                txt = "OFF IN " + I(Cs.Get("t", 0L));
            else if (ph == "race")
            {
                txt = _callT > 0.0 && _call != "" ? _call : "THEY'RE\nOFF!";
                col = new Rgba(1, 0.5f, 0.3f);
            }
            else
            {
                txt = D.Names[Math.Max(0, w)] + "\nWINS";
                col = new Rgba(0.5f, 1, 0.45f);
            }
            for (int i = 0; i < D.N; i++)
            {
                OddsText[i] = i < od.Count ? od[i] + ":1" : "";
                long v = Mine.Get(i, 0);
                if (ph == "show" && i == w && MyPaid > 0)
                    MineText[i] = "PAID\n" + ChipsRules.Fmt(MyPaid);
                else if (v > 0 && i < od.Count)
                    MineText[i] = ChipsRules.Fmt(v) + "\nPAYS " + ChipsRules.Fmt(v * (od[i] + 1));
                else
                    MineText[i] = "";
            }
            foreach (var ol in _oddsT)
                for (int i = 0; i < D.N; i++)
                    if (ol[i] is WText t)
                        t.Text = OddsText[i];
            foreach (var ml in _mineT)
                for (int i = 0; i < D.N; i++)
                    if (ml[i] is WText t)
                        t.Text = MineText[i];
            txt = txt.Replace(" TAKES THE LEAD", "\nLEADS").Replace(" GETS AWAY FIRST", "\nLEADS").Replace("THE STRETCH: ", "STRETCH\n");
            foreach (var rl in RaceLeds)
            {
                if (rl.Status == txt && rl.StatusCol.Equals(col))
                    continue;
                rl.Status = txt;
                rl.StatusCol = col;
                rl.Redraw(0);
            }
        }

        /// <summary>derby.gd:849-850 fx_pos: over the finish line, in the race camera's view.</summary>
        public override Vec3? FxPos(int pid) => L.At(new Vec3(CasinoRoom.TrackX1 + 0.4f, CasinoRoom.TrackH + 0.7f, CasinoRoom.TrackZ));

        /// <summary>derby.gd:857-872 focus_xf: during the race (at a console) a camera riding the near rail with the leader, then
        /// low at the finish looking back up the track; between races at your eyes over the console you last pressed (a vantage).</summary>
        public override CasinoFocus? FocusXf(IPlayer p)
        {
            string ph = Ph;
            if (ph != "bets" && Btn.Engaged(Id, 1.5))
            {
                float lo = TrackLoZ();
                double dl = CCurves.Count == D.N && CT >= 0.0 ? D.AtTime(CCurves[OrderNow()[0]], CT) : (ph == "show" ? 1.0 : 0.0);
                if (dl > 0.82 || ph == "show")
                {
                    var at = L.At(new Vec3(CasinoRoom.TrackX1 - 1.3f, CasinoRoom.TrackH + 0.95f, lo - 0.9f));
                    return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(L.At(new Vec3(CasinoRoom.TrackX1 + 1.8f, CasinoRoom.TrackH + 0.05f, CasinoRoom.TrackZ)) - at), Key = "finish" };
                }
                float lx = (float)GdMath.Lerp(CasinoRoom.TrackX0, CasinoRoom.TrackX1, Math.Clamp(dl, 0.0, 1.0));
                float cx = Math.Clamp(lx - 0.6f, CasinoRoom.TrackX1 + 1.0f, CasinoRoom.TrackX0 - 1.5f);
                var pos = L.At(new Vec3(cx + 1.2f, CasinoRoom.TrackH + 1.7f, lo - 2.0f));
                return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(L.At(new Vec3(cx - 0.4f, CasinoRoom.TrackH, CasinoRoom.TrackZ)) - pos), Key = "rail" };
            }
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int ci = Math.Clamp(ConOfBid(lp.Value.Bid), 0, ConXs.Length - 1);
            var c = ConC(ci);
            var v = c + new Vec3(0.25f, 0.95f, -1.0f);
            return new CasinoFocus { Pos = v, Fw = Vec3.Normalize(c + new Vec3(0.0f, -0.05f, 0.5f) - v), Look = true, Key = "console" + ci };
        }

        /// <summary>derby.gd:875-878 button_lit: a snail only between races.</summary>
        public override bool ButtonLit(string bid) => !Bare(bid).StartsWith("s", StringComparison.Ordinal) || Ph == "bets";
    }
}
