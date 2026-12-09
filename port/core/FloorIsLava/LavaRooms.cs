// games/floor_is_lava/rooms.gd: the room layouts for the generated floors (which furniture, at what size, where).
// Vector2 / Rect2 math is float32 like Godot's; GDScript floats (and a vector's components read into an expression)
// are double. Every `(float)` below is where GDScript stores a double into a vector.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>rooms.gd: one room being furnished (its stream is procgen.gd's; uses / idn count what this floor has).</summary>
    public sealed class LavaRooms
    {
        public const double HX = 12.5;
        public const double HZ = 7.5;
        /// <summary>furniture against a wall stands this far off it</summary>
        public const double WallGap = 0.04;
        /// <summary>a model at most this many times on a floor (while another one fits)</summary>
        public const int MaxUse = 3;
        /// <summary>a way's furniture perch is at least this deep (a shelving unit isn't: you miss it)</summary>
        public const double PerchDepth = 0.58;
        /// <summary>how often a pile is a way's step next to a piece of furniture that fits (weight)</summary>
        public const double PileW = 1.6;
        /// <summary>... and no longer than this (a car or a sofa at the room's scale is a set, not a step)</summary>
        public const double PerchMax = 4.3;
        /// <summary>(the library's walls of bookcases: three kinds of tall bookcase, five each)</summary>
        public const int MaxUseShelf = 5;
        /// <summary>rooms.gd:30 SHRUNK-PLAYER ROOMS: every room is a real room scaled up by K.</summary>
        public const double K = 2.6;
        public const double PieceVar = 0.12;
        /// <summary>(nothing standing reaches higher: the ceiling is at 8.7)</summary>
        public const double TopMax = 7.4;
        public static readonly string[] Vehicles = { "car", "truck", "van" };
        /// <summary>Dressing this tall or more (in the room) is solid.</summary>
        public const double SolidProp = 0.5;
        /// <summary>Flat things whose model may be fitted to their slab (a plank, a rack): the rest keep their proportions.</summary>
        public static readonly string[] StretchOk = { "loft", "potrack_sq", "airer_sq" };
        /// <summary>(the wooden plank shelf with its brackets: one model, so more of it, like a run of books)</summary>
        public const int ShelfUse = 7;
        public const double StackMax = 3.6;

        public int Th;
        public Seeded Rng;
        /// <summary>model -> times placed on this floor</summary>
        public GdDict<string, int> Uses = new GdDict<string, int>();
        /// <summary>item id -> times placed</summary>
        public GdDict<string, int> Idn = new GdDict<string, int>();
        int _sg;   // the optional group the set's next pieces belong to (0 = the core)

        /// <summary>rooms.gd:52 _init(theme, r).</summary>
        public LavaRooms(int theme, Seeded r)
        {
            Th = theme;
            Rng = r;
        }

        static bool In(string s, string[] arr) => Array.IndexOf(arr, s) >= 0;
        static double Sn(double x, double step) => GdMath.Snapped(x, step);
        static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static Vector2 V2(double x, double y) => new Vector2((float)x, (float)y);

        /// <summary>rooms.gd:57 room_scale.</summary>
        public static double RoomScale(int theme) => K;

        /// <summary>rooms.gd:62 hr: the heights a piece stands at in the room [lo, hi].</summary>
        public static double[] Hr(CatItem it) =>
            new[] { it.H[0] * K * (1.0 - PieceVar), Math.Min(it.H[1] * K * (1.0 + PieceVar), TopMax) };

        /// <summary>rooms.gd:67 fmax: the highest furniture perch this room has.</summary>
        public double FMax()
        {
            double m = 0.0;
            foreach (var it in LavaCatalogue.Cat[Th])
                if (it.Perch)
                    m = Math.Max(m, Hr(it)[1]);
            return Math.Min(m, 6.9);
        }

        /// <summary>rooms.gd:75 item (null = {}).</summary>
        public CatItem? Item(string id)
        {
            foreach (var it in LavaCatalogue.Cat[Th])
                if (it.Id == id)
                    return it;
            return null;
        }

        /// <summary>rooms.gd:84 perch_pick: a piece of furniture for a way's perch with its top in [lo, hi] (null = {}).</summary>
        public PerchPick? PerchPickAt(double lo, double hi, double maxlen = PerchMax)
        {
            var opts = new List<(CatItem it, double a, double b)>();
            var ws = new List<double>();
            foreach (var it in LavaCatalogue.Cat[Th])
            {
                if (!it.Perch)
                    continue;
                double a = Math.Max(lo, Hr(it)[0]);
                double b = Math.Min(hi, Hr(it)[1]);
                if (b < a - 0.001)
                    continue;
                if (In(it.Id, Vehicles) && Veh() >= 1)
                    continue;
                if (CapLeft(it) < 1)
                    continue;
                b = Math.Min(b, maxlen / Math.Max(it.R[0], it.R[1]));   // (a way's perch no longer than PERCH_MAX)
                if (b < a - 0.001)
                    continue;
                if (it.R[1] * b < PerchDepth)
                    continue;   // (too shallow to land a jump on, even at its tallest here)
                if (it.R[1] * a < PerchDepth)
                    a = PerchDepth / it.R[1];
                double w = LavaCatalogue.Hero.Get(it.Id, 1.0) / (1.0 + 1.5 * Idn.Get(it.Id, 0));
                opts.Add((it, a, b));
                ws.Add(w);
            }
            // piles of small things: a step of any height up to STACK_MAX
            foreach (var pl in Piles(lo, hi))
            {
                opts.Add((pl.It, pl.H, pl.H));
                ws.Add(PileW);
            }
            if (opts.Count == 0)
                return null;
            var o = opts[Rng.PickWeighted(ws)];
            double h = Sn(Rng.F((float)o.a, (float)o.b), 0.05);
            h = GdMath.Clamp(h, o.a, o.b);
            return new PerchPick(o.it, Sn(h, 0.01));
        }

        /// <summary>rooms.gd:121 alts: other pieces that come in height h, shuffled.</summary>
        public List<PerchPick> Alts(double h, string notId, bool noVehicle)
        {
            var outl = new List<PerchPick>();
            foreach (var it in LavaCatalogue.Cat[Th])
            {
                if (!it.Perch || it.Id == notId || h < Hr(it)[0] - 0.001 || h > Hr(it)[1] + 0.001)
                    continue;
                if (In(it.Id, Vehicles) && (noVehicle || Veh() >= 1))
                    continue;
                if (Fresh(it) == "" || it.R[1] * h < PerchDepth || Math.Max(it.R[0], it.R[1]) * h > PerchMax)
                    continue;
                outl.Add(new PerchPick(it, h));
            }
            foreach (var st in LavaCatalogue.Stacks[Th])
            {
                if (h <= StackMax)
                {
                    var pit = StackItem(st, h);
                    if (pit != null && pit.R[1] * h >= PerchDepth && Fresh(pit) != "")
                        outl.Add(new PerchPick(pit, h));
                }
            }
            return Rng.Shuffled(outl);
        }

        /// <summary>rooms.gd:139 _veh.</summary>
        int Veh()
        {
            int n = 0;
            foreach (var v in Vehicles)
                n += Idn.Get(v, 0);
            return n;
        }

        /// <summary>rooms.gd:148 perch_n: how many side by side for a perch.</summary>
        public int PerchN(CatItem it, double h)
        {
            double w = it.R[0] * h;
            int n = 1;
            int most = Math.Min(it.N, Math.Max(1, CapLeft(it)));
            while (n < most && n * w < 0.95)
                n += 1;
            if (n < most && Rng.Chance(0.3) && (n + 1) * w < 2.4)
                n += 1;
            return n;
        }

        /// <summary>rooms.gd:160 _cap.</summary>
        int Cap(CatItem it) => Th == 5 && (it.Id == "bookcase" || it.Id == "tallshelf") ? MaxUseShelf : MaxUse;

        /// <summary>rooms.gd:165 cap_left: how many more of the item's units this floor can take.</summary>
        public int CapLeft(CatItem it)
        {
            int n = 0;
            foreach (var m in it.V)
                n += Math.Max(0, Cap(it) - Uses.Get(m, 0));
            return n;
        }

        /// <summary>rooms.gd:172 foot: [width along its front, depth].</summary>
        public static Vector2 Foot(CatItem it, double h, int n, bool pair) =>
            V2(it.R[0] * h * n, it.R[1] * h * (pair ? 2.0 : 1.0));

        /// <summary>rooms.gd:177 rect_of: the world rect of a piece centred on c, its front facing f.</summary>
        public static Rect2 RectOf(Vector2 c, Vector2 f, Vector2 fp)
        {
            var s = Math.Abs(f.X) > 0.5 ? new Vector2(fp.Y, fp.X) : fp;
            return new Rect2(c - s * 0.5f, s);
        }

        /// <summary>rooms.gd:182 yaw_of.</summary>
        public static double YawOf(Vector2 f) => Sn(GdMath.RadToDeg(Math.Atan2(f.X, f.Y)), 0.01);

        /// <summary>rooms.gd:187 _fresh: the least used model of the item still under MAX_USE ("" when all are at it).</summary>
        public string Fresh(CatItem it)
        {
            string best = "";
            int bu = 999;
            foreach (var m in it.V)
            {
                int u = Uses.Get(m, 0);
                if (u < Cap(it) && u < bu)
                {
                    bu = u;
                    best = m;
                }
            }
            return best;
        }

        /// <summary>rooms.gd:200 _variant.</summary>
        string Variant(CatItem it)
        {
            var opts = new List<string>();
            int lo = 999;
            foreach (var m in it.V)
                lo = Math.Min(lo, Uses.Get(m, 0));
            foreach (var m in it.V)
            {
                if (Uses.Get(m, 0) == lo || Uses.Get(m, 0) < Cap(it) && Rng.Chance(0.35))
                    opts.Add(m);   // (the least used, now and then another one still under its cap: not always in turn)
            }
            string pick = opts[Rng.I(0, opts.Count - 1)];
            Uses[pick] = Uses.Get(pick, 0) + 1;
            return pick;
        }

        /// <summary>rooms.gd:218 emit: the records of one piece (one collider box whose parts are the models).</summary>
        public Rec Emit(CatItem it, double h, int n, bool pair, Vector2 c, Vector2 f, Rgba col, double y0 = 0.0)
        {
            Idn[it.Id] = Idn.Get(it.Id, 0) + 1;
            var fp = Foot(it, h, n, pair);
            var r = RectOf(c, f, fp);
            double uw = (double)fp.X / n;
            double ud = it.R[1] * h;
            var along = new Vector2(-f.Y, f.X);
            var parts = new List<Part>();
            int st = it.Stack;
            for (int q = 0; q < (pair ? 2 : 1); q++)
            {
                var fq = q == 0 ? f : -f;
                var back = pair ? f * (float)(ud * 0.5) * (float)(q == 0 ? 1.0 : -1.0) : Vector2.Zero;
                for (int i = 0; i < n; i++)
                {
                    var p = c + along * (float)((i + 0.5) * uw - fp.X * 0.5) + back;
                    string m = Variant(it);
                    for (int j = 0; j < st; j++)
                    {
                        var part = new Part
                        {
                            M = m, X = Sn(p.X, 0.001), Z = Sn(p.Y, 0.001), Y = Sn(y0 + (h - y0) * j / st, 0.001),
                            W = Sn(uw, 0.001), H = Sn((h - y0) / st, 0.001), D = Sn(ud, 0.001),
                            Yaw = YawOf(fq) + (st > 1 && m.EndsWith("2x2", StringComparison.Ordinal) ? 90.0 * (j % 2) : 0.0),
                        };
                        if (it.Tint != null)
                            part.Tint = it.Tint;
                        if (st > 1)
                            part.Toy = Rng.I(0, 4);
                        parts.Add(part);
                    }
                }
            }
            var ctr = r.GetCenter();
            return new Rec
            {
                F = "blk", X = Sn(ctr.X, 0.001), Z = Sn(ctr.Y, 0.001), W = Sn(r.Size.X, 0.001), D = Sn(r.Size.Y, 0.001),
                Top = h, Y0 = y0, Col = col, Fur = it.Id, Parts = parts,
            };
        }

        /// <summary>rooms.gd:247 prop: a dressing record, model m standing at p, height h, facing f.</summary>
        public Rec Prop(string m, Vector3 p, double h, Vector2 f, Vector2 fp = default, double yawAdd = 0.0)
        {
            double[] r = LavaCatalogue.Dress.Get(m, new[] { 1.0, 1.0 });
            var s = fp != Vector2.Zero ? fp : V2(r[0] * h, r[1] * h);
            if (Uses.Get(m, 0) >= MaxUse)
                return new Rec { F = "skip", X = p.X, Z = p.Z };   // (layout() drops these: a model at most MAX_USE times, dressing too)
            Uses[m] = Uses.Get(m, 0) + 1;
            return new Rec
            {
                F = "prop", M = m, X = Sn(p.X, 0.001), Z = Sn(p.Z, 0.001), Y = Sn(p.Y, 0.001), W = Sn(s.X, 0.001),
                H = Sn(h, 0.001), D = Sn(s.Y, 0.001), Yaw = YawOf(f) + yawAdd,
            };
        }

        // ------------------------------------------------------------------ the room's own furniture (plan)

        /// <summary>rooms.gd:333 layout: a group laid out around the origin, front +z (null = {}).</summary>
        public RoomLayout? Layout(RoomGroup g, Rgba col)
        {
            var lay = LayoutIn(g, col);   // (in real metres)
            if (lay != null)
            {
                ScaleLay(lay, K * (1.0 + Rng.F((float)-PieceVar, (float)PieceVar)));
                var kept = new List<Rec>();
                foreach (var r in lay.Recs)
                    if (r.F != "skip")
                        kept.Add(r);
                lay.Recs = kept;
                bool solid = false;
                foreach (var r in lay.Recs)
                    solid = solid || r.F == "blk";
                if (!solid)
                    return null;
            }
            return lay;
        }

        /// <summary>rooms.gd:346 _layout.</summary>
        RoomLayout? LayoutIn(RoomGroup g, Rgba col)
        {
            switch (g.Kind)
            {
                case "run":
                    return Run(g.Segs, g.Extra, col);
                case "tall":
                    var it = Item(g.Name);
                    if (it == null || Fresh(it) == "")
                        return null;
                    return Run(new[] { new RunSeg(g.Name, 1, 1) }, "", col);
                case "set":
                    return MakeSet(g.Name, col);
            }
            return null;
        }

        /// <summary>rooms.gd:361 _run: a run along a wall, the pieces side by side, backs on the wall.</summary>
        RoomLayout? Run(RunSeg[] segs, string extra, Rgba col)
        {
            var seq = new List<(CatItem it, int n)>();
            var want = new GdDict<string, int>();   // units of each item this run takes
            foreach (var s in segs)
            {
                var it = Item(s.Id);
                if (it == null)
                    continue;
                int n = Math.Min(Rng.I(s.Min, s.Max), CapLeft(it) - want.Get(it.Id, 0));
                want[it.Id] = want.Get(it.Id, 0) + Math.Max(n, 0);
                if (n > 0)
                    seq.Add((it, n));
            }
            if (seq.Count == 0)
                return null;
            if (Rng.Chance(0.5))
                seq.Reverse();
            var recs = new List<Rec>();
            var pieces = new List<Piece>();
            double x = 0.0;
            var hs = new GdDict<string, double>();
            foreach (var e in seq)
            {
                var it = e.it;
                if (!hs.Has(it.Id))
                    hs[it.Id] = Sn(Rng.F((float)it.H[0], (float)it.H[1]), 0.05);
                double h = GdMath.Clamp(hs[it.Id], it.H[0], it.H[1]);
                var fp = Foot(it, h, 1, false);
                for (int i = 0; i < e.n; i++)
                {
                    var c = V2(x + fp.X * 0.5, fp.Y * 0.5 + WallGap);
                    recs.Add(Emit(it, h, 1, false, c, new Vector2(0, 1), col));
                    pieces.Add(new Piece { Rect = RectOf(c, new Vector2(0, 1), fp), Top = h });
                    x += fp.X;
                }
            }
            double len = x;
            var ends = new List<double>();
            foreach (var p in pieces)
                ends.Add(p.Rect.End.X - len * 0.5);
            // centre it on x = 0
            foreach (var r in recs)
                Shift(r, V2(-len * 0.5, 0));
            foreach (var p in pieces)
                p.Rect = new Rect2(p.Rect.Position - V2(len * 0.5, 0), p.Rect.Size);
            RunExtra(extra, recs, pieces, len);
            // which unit of the run each record and piece goes with
            foreach (var r in recs)
                r.G = UnitAt(ends, r.X);
            foreach (var p in pieces)
                p.G = UnitAt(ends, p.Rect.GetCenter().X);
            return new RoomLayout { Recs = recs, Pieces = pieces, Len = len, Units = ends.Count };
        }

        /// <summary>rooms.gd:410 _unit_at.</summary>
        static int UnitAt(List<double> ends, double x)
        {
            for (int i = 0; i < ends.Count; i++)
                if (x <= ends[i] + 0.001)
                    return i;
            return ends.Count - 1;
        }

        static readonly string[] Cabs = { "furniture/kitchenCabinetUpper", "furniture/kitchenCabinetUpperDouble", "kaykit_kitchen/kitchencabinet" };

        /// <summary>rooms.gd:419 _run_extra: what goes with a run.</summary>
        void RunExtra(string extra, List<Rec> recs, List<Piece> pieces, double len)
        {
            var low = new List<Rec>();   // the run's low pieces (counters, benches)
            foreach (var r in recs)
                if (r.Top!.Value < 1.2 && r.F == "blk")
                    low.Add(r);
            switch (extra)
            {
                case "counter":
                    // upper cabinets on the wall over the counters (1.5 - 2.2 m; solid: you can stand on top of them)
                    foreach (var r in low)
                    {
                        if (Rng.Chance(0.75))
                        {
                            double cw = r.W!.Value;
                            int n = Math.Max(1, (int)GdMath.RoundI(cw / 0.8));
                            var parts = new List<Part>();
                            for (int i = 0; i < n; i++)
                            {
                                string m = Cabs[Rng.I(0, Cabs.Length - 1)];
                                foreach (var cm in Rng.Shuffled(Cabs))
                                    if (Uses.Get(cm, 0) < MaxUse)
                                        m = cm;
                                if (Uses.Get(m, 0) >= MaxUse)
                                    continue;
                                Uses[m] = Uses.Get(m, 0) + 1;
                                parts.Add(new Part
                                {
                                    M = m, X = Sn(r.X - cw * 0.5 + (i + 0.5) * cw / n, 0.001), Z = Sn(WallGap + 0.19, 0.001),
                                    Y = 1.5, W = Sn(cw / n, 0.001), H = 0.7, D = 0.38, Yaw = 0.0,
                                });
                            }
                            if (parts.Count == n)
                            {
                                recs.Add(new Rec
                                {
                                    F = "blk", X = r.X, Z = Sn(WallGap + 0.19, 0.001), W = cw, D = 0.38, Top = 2.2, Y0 = 1.5,
                                    Col = r.Col, Fur = "upper", Parts = parts,
                                });
                                pieces.Add(new Piece { Rect = new Rect2((float)(r.X - cw * 0.5), (float)WallGap, (float)cw, 0.38f), Top = 2.2 });
                            }
                        }
                        double tp = r.Top!.Value;
                        if (Rng.Chance(0.5))
                        {
                            string m2 = new[] { "furniture/kitchenMicrowave", "kaykit_kitchen/pot_A", "kaykit_kitchen/jar_A_large", "kaykit_kitchen/bowl" }[Rng.I(0, 3)];
                            recs.Add(Prop(m2, V3(r.X + Rng.F(-0.2f, 0.2f), tp, 0.35), m2 != "kaykit_kitchen/bowl" ? 0.3 : 0.12, new Vector2(0, 1)));
                        }
                    }
                    break;
                case "workshop":
                    foreach (var r in low)
                        if (Rng.Chance(0.6))
                            recs.Add(Prop("props/toolbox", V3(r.X + Rng.F(-0.2f, 0.2f), r.Top!.Value, 0.45), 0.25, new Vector2(1, 0)));
                    if (low.Count > 0 && Uses.Get("pegboard", 0) < 2)
                    {
                        recs.Add(new Rec { F = "prop", M = "pegboard", X = 0.0, Z = 0.06, Y = 1.35, W = Math.Min(len, 2.6), H = 1.3, D = 0.06, Yaw = 0.0 });
                        Uses["pegboard"] = Uses.Get("pegboard", 0) + 1;
                    }
                    break;
                case "tires":
                    recs.Add(Prop("props/traffic-cone", V3(len * 0.5 + 0.35, 0, 0.35), 0.6, new Vector2(0, 1)));
                    break;
                case "desk":
                    recs.Add(Prop("furniture/chairDesk", V3(0, 0, 1.05), 0.95, new Vector2(0, -1)));
                    recs.Add(Prop(Th == 2 ? "furniture/computerScreen" : "furniture/radio", V3(0.2, 0.75, 0.25), 0.38, new Vector2(0, 1)));
                    recs.Add(Prop("kaykit_furniture/lamp_standing", V3(len * 0.5 + 0.4, 0, 0.35), 1.6, new Vector2(0, 1)));
                    break;
                case "toys":
                    foreach (var r in low)
                    {
                        if (Rng.Chance(0.5))
                        {
                            string tm = new[] { "furniture/bear", "props/doll", "props/rubber-duck", "lunch/windup-robot" }[Rng.I(0, 3)];
                            recs.Add(Prop(tm, V3(r.X, r.Top!.Value, 0.3), 0.35, new Vector2(0, 1), Vector2.Zero, Rng.F(-25, 25)));
                        }
                    }
                    break;
                case "laundry":
                    foreach (var r in low)
                    {
                        if (Rng.Chance(0.5))
                        {
                            string lm = new[] { "props/container-bottle", "props/hand-wash-bottle", "kaykit_proto/Box_C" }[Rng.I(0, 2)];
                            recs.Add(Prop(lm, V3(r.X + Rng.F(-0.15f, 0.15f), r.Top!.Value, 0.35), lm != "kaykit_proto/Box_C" ? 0.35 : 0.25, new Vector2(0, 1)));
                        }
                    }
                    break;
                case "fireplace":
                    recs.Add(Prop("kaykit_dungeon/candle_triple", V3(-0.4, recs[0].Top!.Value, 0.3), 0.35, new Vector2(0, 1)));
                    recs.Add(new Rec { F = "prop", M = "rug:house/Carpet_Round", X = 0.0, Z = 1.35, Y = 0.0, W = 2.0, H = 0.02, D = 1.4, Yaw = 0.0 });
                    pieces.Add(new Piece { Rect = new Rect2(-1.0f, 0.7f, 2.0f, 1.4f), Top = 0.0 });
                    break;
                case "sideboard":
                    recs.Add(Prop("house/Houseplant_8", V3(len * 0.5 + 0.35, 0, 0.35), 1.3, new Vector2(0, 1)));
                    break;
                case "attic":
                    recs.Add(Prop("props/mirror", V3(len * 0.5 + 0.5, 0, 0.2), 1.5, new Vector2(0, 1), new Vector2(1.1f, 0.1f), -10.0));
                    break;
            }
        }

        /// <summary>rooms.gd:486 _make_set: sets out in the room, a composed group around the origin, front +z.</summary>
        RoomLayout? MakeSet(string name, Rgba col)
        {
            _sg = 0;
            var lay = MakeSetIn(name, col);
            if (lay != null)
                lay.Units = 10;
            return lay;
        }

        /// <summary>rooms.gd:497 _make_set_in.</summary>
        RoomLayout? MakeSetIn(string name, Rgba col)
        {
            var recs = new List<Rec>();
            var pieces = new List<Piece>();
            var up = new Vector2(0, 1);
            switch (name)
            {
                case "vehicle":
                {
                    var vs = new List<string>();
                    foreach (var v0 in Vehicles)
                        if (Item(v0) != null)
                            vs.Add(v0);
                    if (Veh() >= 1 || vs.Count == 0)
                        return null;
                    string v = vs[Rng.I(0, vs.Count - 1)];
                    if (!Add(recs, pieces, col, v, Vector2.Zero, up))
                        return null;
                    var vr = pieces[0].Rect;
                    recs.Add(Prop("car/debris-tire", V3(vr.End.X + 0.45, 0, vr.Position.Y + 0.6), 0.6, new Vector2(1, 0), Vector2.Zero, 70.0));
                    recs.Add(Prop("props/traffic-cone", V3(vr.Position.X - 0.4, 0, vr.End.Y - 0.3), 0.6, up));
                    pieces.Add(new Piece { Rect = new Rect2(vr.Position - new Vector2(0.7f, 0.0f), vr.Size + new Vector2(1.5f, 0.0f)), Top = 0.0 });
                    break;
                }
                case "kart":
                    if (!Add(recs, pieces, col, "tractor", Vector2.Zero, up))
                        return null;
                    break;
                case "island":
                {
                    var it = Item("island");
                    if (it == null)
                        return null;
                    int n = Rng.I(2, 3);
                    double h = Sn(Rng.F((float)it.H[0], (float)it.H[1]), 0.05);
                    Add(recs, pieces, col, "island", Vector2.Zero, up, n, true, h);
                    var fp = Foot(it, h, n, true);
                    for (int i = 0; i < n; i++)
                    {
                        double x = -fp.X * 0.5 + (i + 0.5) * fp.X / n;
                        recs.Add(Prop("furniture/stoolBar", V3(x, 0, fp.Y * 0.5 + 0.35), 0.75, new Vector2(0, -1)));
                    }
                    pieces.Add(new Piece { Rect = new Rect2((float)(-fp.X * 0.5), (float)(-fp.Y * 0.5), fp.X, (float)(fp.Y + 0.7)), Top = 0.0 });
                    break;
                }
                case "dining":
                {
                    string id = Rng.Chance(0.6) ? "table" : "tablesq";
                    if (!Add(recs, pieces, col, id, Vector2.Zero, up))
                    {
                        if (!Add(recs, pieces, col, "tableround", Vector2.Zero, up))
                            return null;
                    }
                    var tr = pieces[0].Rect;
                    string chair = new[] { "kaykit_kitchen/chair_A", "kaykit_kitchen/chair_B" }[Rng.I(0, 1)];
                    int nx = Math.Max(1, (int)(tr.Size.X / 0.75));
                    for (int i = 0; i < nx; i++)
                    {
                        double x = tr.Position.X + (i + 0.5) * tr.Size.X / nx;
                        recs.Add(Prop(chair, V3(x, 0, tr.Position.Y - 0.3), 0.95, up));
                        recs.Add(Prop(chair, V3(x, 0, tr.End.Y + 0.3), 0.95, new Vector2(0, -1)));
                    }
                    Rug(recs, pieces, Vector2.Zero, tr.Size + new Vector2(1.6f, 1.8f), new[] { "kaykit_furniture/rug_rectangle_A", "kaykit_furniture/rug_rectangle_B" }[Rng.I(0, 1)]);
                    break;
                }
                case "bed":
                {
                    // a bed with its head on the wall (z = 0), a nightstand beside it, a rug at its side
                    var it = Item("bed");
                    if (it == null || Fresh(it) == "")
                        return null;
                    double h = Sn(Rng.F((float)it.H[0], (float)it.H[1]), 0.05);
                    var fp = Foot(it, h, 1, false);
                    Add(recs, pieces, col, "bed", V2(0, fp.Y * 0.5 + WallGap), up, 1, false, h);
                    recs.Add(Prop("house/NightStand_1", V3(fp.X * 0.5 + 0.4, 0, 0.35), 0.6, up));
                    recs.Add(Prop("kaykit_furniture/pillow_A", V3(0, h, 0.35), 0.18, up, new Vector2(0.55f, 0.4f)));
                    Rug(recs, pieces, V2(-fp.X * 0.5 - 0.7, fp.Y * 0.5 + 0.2), new Vector2(1.2f, 1.8f), "kaykit_furniture/rug_oval_A");
                    pieces.Add(new Piece { Rect = new Rect2((float)(fp.X * 0.5), 0f, 0.8f, 0.7f), Top = 0.0 });
                    return new RoomLayout { Recs = recs, Pieces = pieces, Wall = true };
                }
                case "play":
                {
                    var it = Item("playtable");
                    if (it == null)
                        return null;
                    Add(recs, pieces, col, "playtable", Vector2.Zero, up);
                    _sg = 1;
                    Add(recs, pieces, col, "blocks2", new Vector2(1.6f, 0.4f), up);
                    _sg = 2;
                    if (Rng.Chance(0.6))
                        Add(recs, pieces, col, "blocks3", new Vector2(-1.6f, -0.2f), new Vector2(1, 0));
                    recs.Add(Prop("lunch/toy-tank", V3(0.3, 0, 1.2), 0.45, up, Vector2.Zero, 30.0));
                    recs.Add(Prop("kaykit_furniture/pillow_B", V3(-0.2, 0, -0.9), 0.2, up));
                    Rug(recs, pieces, Vector2.Zero, new Vector2(3.0f, 2.6f), new[] { "kaykit_furniture/rug_oval_A", "kaykit_furniture/rug_rectangle_stripes_A", "furniture/rugRound" }[Rng.I(0, 2)]);
                    break;
                }
                case "fold":
                {
                    if (!Add(recs, pieces, col, "foldtable", Vector2.Zero, up))
                        return null;
                    var tr2 = pieces[0].Rect;
                    recs.Add(Prop("kaykit_proto/Box_C", V3(tr2.Position.X + 0.4, pieces[0].Top, 0), 0.25, up));
                    recs.Add(Prop("props/towel", V3(0.3, pieces[0].Top, 0.1), 0.08, up, new Vector2(0.5f, 0.5f), 20.0));
                    _sg = 1;
                    Add(recs, pieces, col, "hamper", V2(tr2.End.X + 0.5, 0.3), up);
                    recs.Add(Prop("props/bucket", V3(tr2.Position.X - 0.4, 0, 0.4), 0.45, up));
                    break;
                }
                case "lounge":
                {
                    // the TV wall at z = 0 (a TV unit and the TV), the sofa facing it 3 m out, a coffee table between, an
                    // armchair at the side, all on a rug
                    if (!Add(recs, pieces, col, "tvunit", V2(0, 0.3 + WallGap), up))
                        return null;
                    var tv = pieces[0].Rect;
                    recs.Add(Prop("furniture/televisionModern", V3(0, pieces[0].Top, tv.GetCenter().Y), 0.75, up));
                    if (!Add(recs, pieces, col, "sofa", new Vector2(0, 2.9f), new Vector2(0, -1)))
                    {
                        if (!Add(recs, pieces, col, "loveseat", new Vector2(0, 2.9f), new Vector2(0, -1)))
                            return null;
                    }
                    var sr = pieces[pieces.Count - 1].Rect;
                    double tvEnd = tv.End.Y;
                    _sg = 1;
                    Add(recs, pieces, col, "coffee", V2(0, (tvEnd + sr.Position.Y) * 0.5 + 0.2), up);
                    _sg = 2;
                    Add(recs, pieces, col, "armchair", V2(sr.End.X + 0.9, (tvEnd + sr.Position.Y) * 0.5 + 0.3), new Vector2(-1, 0));
                    string lamp = new[] { "house/Light_Floor2", "furniture/lampRoundFloor", "house/Light_Stand1" }[Rng.I(0, 2)];
                    recs.Add(Prop(lamp, V3(sr.Position.X - 0.45, 0, sr.GetCenter().Y), 1.6, new Vector2(0, -1)));
                    var rugC = V2(0, (tvEnd + sr.End.Y) * 0.5);
                    var rugS = V2(sr.Size.X + 1.8, sr.End.Y - tvEnd + 0.4);
                    Rug(recs, pieces, rugC, rugS, new[] { "house/Carpet_1", "house/Carpet_2", "kaykit_furniture/rug_rectangle_stripes_B" }[Rng.I(0, 2)]);
                    return new RoomLayout { Recs = recs, Pieces = pieces, Wall = true };
                }
                case "reading":
                {
                    string id2 = Item("readtable") != null ? "readtable" : "armchair";
                    if (id2 == "readtable")
                    {
                        if (!Add(recs, pieces, col, Rng.Chance(0.6) ? "readtable" : "table", Vector2.Zero, new Vector2(1, 0)))
                            return null;
                        var rr = pieces[0].Rect;
                        int ny = Math.Max(1, (int)(rr.Size.Y / 0.9));
                        for (int i = 0; i < ny; i++)
                        {
                            double z = rr.Position.Y + (i + 0.5) * rr.Size.Y / ny;
                            recs.Add(Prop("kaykit_dungeon/chair", V3(rr.Position.X - 0.35, 0, z), 1.0, new Vector2(1, 0)));
                            recs.Add(Prop("kaykit_dungeon/chair", V3(rr.End.X + 0.35, 0, z), 1.0, new Vector2(-1, 0)));
                        }
                        var rc = rr.GetCenter();
                        recs.Add(Prop("kaykit_furniture/book_set", V3(rc.X, pieces[0].Top, rc.Y), 0.25, new Vector2(1, 0)));
                        recs.Add(Prop("props/globe", V3(rr.End.X + 1.2, 0, rr.End.Y), 1.0, new Vector2(-1, 0)));
                        Rug(recs, pieces, rr.GetCenter(), rr.Size + new Vector2(2.2f, 1.6f), new[] { "house/Carpet_2", "kaykit_furniture/rug_rectangle_B" }[Rng.I(0, 1)]);
                    }
                    else
                    {
                        if (!Add(recs, pieces, col, "armchair", new Vector2(-0.8f, 0), new Vector2(1, 0)))
                            return null;
                        _sg = 1;
                        Add(recs, pieces, col, "armchair", new Vector2(0.8f, 0), new Vector2(-1, 0));
                        recs.Add(Prop("furniture/sideTable", V3(0, 0, -0.6), 0.5, up, new Vector2(0.6f, 0.45f)));
                        recs.Add(Prop("house/Light_Floor2", V3(0, 0, 0.9), 1.6, up));
                        Rug(recs, pieces, Vector2.Zero, new Vector2(3.4f, 2.4f), "house/Carpet_Round");
                    }
                    break;
                }
                case "stacks":
                {
                    // free-standing double-sided bookcases in a row (a library's stacks)
                    var it3 = Item("bookcase");
                    if (it3 == null)
                        return null;
                    double h3 = Sn(Rng.F(1.9f, 2.4f), 0.05);
                    int n3 = Rng.I(2, 3);
                    Add(recs, pieces, col, "bookcase", Vector2.Zero, up, n3, true, h3);
                    break;
                }
                case "sheets":
                    // old furniture under dust sheets round a dress form
                    if (!Add(recs, pieces, col, "sofa", new Vector2(0, 0), up))
                        return null;
                    _sg = 1;
                    Add(recs, pieces, col, "chair", new Vector2(1.9f, 0.5f), new Vector2(-1, 0));
                    recs.Add(Prop("props/mannequin", V3(-1.6, 0, 0.3), 1.7, up, Vector2.Zero, 25.0));
                    recs.Add(Prop("props/rocking-chair", V3(0.4, 0, 1.5), 1.0, new Vector2(0, -1), Vector2.Zero, -20.0));
                    recs.Add(Prop("kaykit_dungeon/trunk_small_B", V3(-0.6, 0, 1.3), 0.45, up, Vector2.Zero, 15.0));
                    break;
            }
            if (recs.Count == 0)
                return null;
            return new RoomLayout { Recs = recs, Pieces = pieces };
        }

        /// <summary>rooms.gd:641 _add.</summary>
        bool Add(List<Rec> recs, List<Piece> pieces, Rgba col, string id, Vector2 c, Vector2 f, int n = 1, bool pair = false, double h = -1.0)
        {
            var it = Item(id);
            if (it == null || CapLeft(it) < n * (pair ? 2 : 1))
                return false;
            double hh = h > 0.0 ? h : Sn(Rng.F((float)it.H[0], (float)it.H[1]), 0.05);
            hh = GdMath.Clamp(hh, it.H[0], it.H[1]);
            var fp = Foot(it, hh, n, pair);
            var r = Emit(it, hh, n, pair, c, f, col);
            r.G = _sg;
            recs.Add(r);
            pieces.Add(new Piece { Rect = RectOf(c, f, fp), Top = hh, G = _sg });
            return true;
        }

        /// <summary>rooms.gd:655 _rug.</summary>
        static void Rug(List<Rec> recs, List<Piece> pieces, Vector2 c, Vector2 s, string m)
        {
            recs.Add(new Rec { F = "prop", M = "rug:" + m, X = c.X, Z = c.Y, Y = 0.0, W = s.X, H = 0.02, D = s.Y, Yaw = 0.0, G = 9 });
            pieces.Add(new Piece { Rect = new Rect2(c - s * 0.5f, s), Top = 0.0, G = 9 });
        }

        static double? Scale(double? v, double f) => v.HasValue ? Sn(v.Value * f, 0.001) : (double?)null;

        /// <summary>rooms.gd:663 _scale_lay: a group laid out in real metres made f times bigger, small things that are
        /// now big enough to stand on made solid.</summary>
        void ScaleLay(RoomLayout lay, double f)
        {
            foreach (var r in lay.Recs)
            {
                r.X = Sn(r.X * f, 0.001);
                r.Z = Sn(r.Z * f, 0.001);
                r.W = Scale(r.W, f);
                r.D = Scale(r.D, f);
                r.Y = Scale(r.Y, f);
                r.H = Scale(r.H, f);
                r.Top = Scale(r.Top, f);
                r.Y0 = Scale(r.Y0, f);
                if (r.Parts != null)
                {
                    foreach (var q in r.Parts)
                    {
                        q.X = Sn(q.X * f, 0.001);
                        q.Z = Sn(q.Z * f, 0.001);
                        q.Y = Sn(q.Y * f, 0.001);
                        q.W = Sn(q.W * f, 0.001);
                        q.H = Sn(q.H * f, 0.001);
                        q.D = Sn(q.D * f, 0.001);
                    }
                }
            }
            foreach (var pc in lay.Pieces)
            {
                var rr = pc.Rect;
                pc.Rect = new Rect2(rr.Position * (float)f, rr.Size * (float)f);
                pc.Top = pc.Top * f;
            }
            if (lay.Len.HasValue)
                lay.Len = lay.Len.Value * f;
            var outl = new List<Rec>();
            foreach (var r in lay.Recs)
            {
                string m = r.M ?? "";
                if (r.F == "prop" && r.H!.Value >= SolidProp && !m.StartsWith("rug:", StringComparison.Ordinal)
                    && !m.StartsWith("hang:", StringComparison.Ordinal) && m != "pegboard")
                {
                    double yaw = r.Yaw!.Value;
                    double side = Math.Abs(Math.Sin(GdMath.DegToRad(yaw)));
                    double cs = Math.Abs(Math.Cos(GdMath.DegToRad(yaw)));
                    double w = r.W!.Value, d = r.D!.Value, y = r.Y!.Value, h = r.H!.Value;
                    var ex = V2(w * cs + d * side, w * side + d * cs) * 0.9f;
                    var b = new Rec
                    {
                        F = "blk", X = r.X, Z = r.Z, W = Sn(ex.X, 0.001), D = Sn(ex.Y, 0.001), Top = Sn(y + h, 0.001),
                        Y0 = y, Col = new Rgba(0.6f, 0.5f, 0.4f), Fur = "prop",
                        Parts = new List<Part> { new Part { M = m, X = r.X, Z = r.Z, Y = y, W = w, H = h, D = d, Yaw = yaw } },
                    };
                    if (r.G.HasValue)
                        b.G = r.G;
                    outl.Add(b);
                    lay.Pieces.Add(new Piece { Rect = new Rect2(V2(r.X, r.Z) - ex * 0.5f, ex), Top = b.Top.Value, G = r.G ?? 0, Prop = true });
                }
                else
                {
                    outl.Add(r);
                }
            }
            lay.Recs = outl;
        }

        /// <summary>rooms.gd:701 _shift.</summary>
        static void Shift(Rec r, Vector2 d)
        {
            r.X = Sn(r.X + d.X, 0.001);
            r.Z = Sn(r.Z + d.Y, 0.001);
            if (r.Parts != null)
            {
                foreach (var p in r.Parts)
                {
                    p.X = Sn(p.X + d.X, 0.001);
                    p.Z = Sn(p.Z + d.Y, 0.001);
                }
            }
        }

        /// <summary>rooms.gd:711 place: a laid-out group turned to face f (its +z goes to f) and moved to c.</summary>
        public static RoomLayout Place(RoomLayout lay, Vector2 c, Vector2 f)
        {
            Vector2 Rot(Vector2 p) =>   // +z -> f
                V2((double)p.Y * f.X + (double)p.X * f.Y, (double)p.Y * f.Y - (double)p.X * f.X);
            var recs = new List<Rec>();
            double turn = YawOf(f);
            foreach (var r0 in lay.Recs)
            {
                var r = r0.Clone();
                var p = Rot(V2(r.X, r.Z)) + c;
                var ext = V2(r.W!.Value, r.D!.Value);
                if (Math.Abs(f.X) > 0.5)
                    ext = new Vector2(ext.Y, ext.X);
                if (r.F == "blk")
                {
                    r.W = Sn(ext.X, 0.001);
                    r.D = Sn(ext.Y, 0.001);
                }
                r.X = Sn(p.X, 0.001);
                r.Z = Sn(p.Y, 0.001);
                if (r.F == "prop")
                    r.Yaw = Sn(r.Yaw!.Value + turn, 0.01);
                if (r.Parts != null)
                {
                    foreach (var q in r.Parts)
                    {
                        var pp = Rot(V2(q.X, q.Z)) + c;
                        q.X = Sn(pp.X, 0.001);
                        q.Z = Sn(pp.Y, 0.001);
                        q.Yaw = Sn(q.Yaw + turn, 0.01);
                    }
                }
                recs.Add(r);
            }
            var pieces = new List<Piece>();
            foreach (var pc in lay.Pieces)
            {
                var rr = pc.Rect;
                var a = Rot(rr.Position);
                var b = Rot(rr.End);
                var lo = new Vector2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)) + c;
                var hi = new Vector2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) + c;
                pieces.Add(new Piece { Rect = new Rect2(lo, hi - lo), Top = pc.Top, G = pc.G ?? 0 });
            }
            return new RoomLayout { Recs = recs, Pieces = pieces };
        }

        // ------------------------------------------------------------------ things on the walls and hung from the ceiling

        /// <summary>rooms.gd:811 upper_pick: a thing for a perch playing `role`, hung (wall false) or on a wall (null = {}).</summary>
        public UpperSel? UpperPick(string role, bool wall)
        {
            var opts = new List<UpperDef>();
            foreach (var o0 in LavaCatalogue.Upper[Th])
            {
                if ((o0.Kind == "wall") != wall || Array.IndexOf(o0.Roles, role) < 0)
                    continue;
                bool freeM = false;
                foreach (var m in o0.Models)
                    freeM = freeM || Uses.Get(m, 0) < (m == "kaykit_dungeon/shelf_large" ? ShelfUse : MaxUse);
                if (!freeM && (role == "any" || role == "land" || role == "run"))
                    continue;   // (every model of it used MAX_USE times on this floor already)
                opts.Add(o0);
            }
            if (opts.Count == 0)
                return null;
            var o = opts[Rng.I(0, opts.Count - 1)];
            double rw = o.W;
            double rd = o.D;
            double s = K * (1.0 + Rng.F((float)-PieceVar, (float)PieceVar));
            int n = 1;
            switch (role)
            {
                case "run":
                    if (!wall)
                        s = Math.Max(s, 3.25 / rw);   // (a hung thing: one, a little bigger; a wall: a row of cabinets)
                    while (rw * s * n < 3.2 && n < 3)
                        n += 1;
                    if (rw * s * n < 3.2)
                        s = 3.25 / (rw * n);
                    break;
                case "square":
                    s = Math.Max(s, 3.25 / Math.Min(rw, rd));
                    break;
                case "rim":
                    if (wall)
                        s = Math.Max(s, 2.08 / rd);
                    else
                        s = Math.Max(s, 1.65 / Math.Min(rw, rd));
                    break;
            }
            if (s > K * (1.0 + 2.0 * PieceVar) || s < K * (1.0 - 2.0 * PieceVar))
                return null;   // (it would have to be far bigger or smaller than its scale)
            double w = Math.Max(rw * s * n, 0.9);
            double d = Math.Max(rd * s, 0.9);
            return new UpperSel(o, Sn(w, 0.05), Sn(d, 0.05), Math.Max(o.T * s, 0.3), o.Lh * s, n, s);
        }

        static readonly string[] Pans = { "kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B", "kaykit_kitchen/pan_B" };
        static readonly string[] Towels = { "props/towel", "house/Bathroom_Towel" };

        /// <summary>rooms.gd:855 emit_upper: the records of one such thing centred on c, its top at `top`, facing f.</summary>
        public List<Rec> EmitUpper(UpperSel sel, Vector2 c, double top, Vector2 f, Rgba col)
        {
            var o = sel.O;
            double w = sel.W;
            double d = sel.D;
            int n = sel.N;
            double t = sel.T;
            double lh = sel.Lh;
            var s = Math.Abs(f.X) > 0.5 ? V2(d, w) : V2(w, d);
            var along = new Vector2(-f.Y, f.X);
            var parts = new List<Part>();
            var models = o.Models;
            for (int i = 0; i < n; i++)
            {
                var p = c + along * (float)((i + 0.5) * w / n - w * 0.5);
                string m = models[Rng.I(0, models.Length - 1)];
                foreach (var mm in Rng.Shuffled(models))
                    if (Uses.Get(mm, 0) < Uses.Get(m, 0))
                        m = mm;
                Uses[m] = Uses.Get(m, 0) + 1;
                parts.Add(new Part
                {
                    M = m, X = Sn(p.X, 0.001), Z = Sn(p.Y, 0.001), Y = Sn(top - lh, 0.001), W = Sn(w / n, 0.001),
                    H = Sn(lh, 0.001), D = Sn(d, 0.001), Yaw = YawOf(f), Fit = In(o.Id, StretchOk) ? "stretch" : "uniform",
                });
            }
            var outl = new List<Rec>
            {
                new Rec
                {
                    F = "blk", X = Sn(c.X, 0.001), Z = Sn(c.Y, 0.001), W = Sn(s.X, 0.001), D = Sn(s.Y, 0.001),
                    Top = top, Y0 = Sn(top - t, 0.001), Col = col, Fur = o.Id, Parts = parts, Hung = o.Kind == "hang",
                },
            };
            double ch = 8.7 - top;
            switch (o.Cord)
            {
                case "cord":
                    outl.Add(new Rec { F = "prop", M = "cord", X = c.X, Z = c.Y, Y = top, W = 0.06, H = ch, D = 0.06, Yaw = 0.0 });
                    break;
                case "chain":
                    foreach (double e in (w > 1.6 ? new[] { -0.4, 0.4 } : new[] { 0.0 }))
                    {
                        var q = c + along * (float)w * (float)e;
                        outl.Add(new Rec { F = "prop", M = "chain", X = q.X, Z = q.Y, Y = top, W = 0.08, H = ch, D = 0.08, Yaw = 0.0 });
                    }
                    break;
            }
            switch (o.Id)
            {
                case "potrack":
                case "potrack_sq":
                {
                    int np = top - t - 1.0 > 2.6 ? Math.Max(2, (int)(w / 1.3)) : 0;   // (a low rack: no pans that would seem to sit on the floor)
                    for (int i = 0; i < np; i++)
                    {
                        var q = c + along * (float)((i + 0.5) * w / np - w * 0.5);
                        string pm = Pans[Rng.I(0, 3)];
                        outl.Add(new Rec { F = "prop", M = pm, X = q.X, Z = q.Y, Y = top - t - 1.0, W = 0.9, H = 0.7, D = 0.9, Yaw = Rng.F(0, 360) });
                        outl.Add(new Rec { F = "prop", M = "cord", X = q.X, Z = q.Y, Y = top - t - 0.3, W = 0.04, H = 0.3, D = 0.04, Yaw = 0.0 });
                    }
                    break;
                }
                case "airer":
                case "airer_sq":
                {
                    int nt = Math.Max(2, (int)(w / 1.4));
                    for (int i = 0; i < nt; i++)
                    {
                        var q = c + along * (float)((i + 0.5) * w / nt - w * 0.5);
                        outl.Add(new Rec { F = "prop", M = Towels[Rng.I(0, 1)], X = q.X, Z = q.Y, Y = top - t - 2.2, W = 1.2, H = 2.2, D = 0.15, Yaw = YawOf(f) });
                    }
                    break;
                }
            }
            return outl;
        }

        // ------------------------------------------------------------------ piles (the small things, stacked)

        /// <summary>rooms.gd:929 stack_item: a pile for a perch `top` high (null = {}).</summary>
        public CatItem? StackItem(StackDef st, double top)
        {
            double u = st.H * K;
            int n = Math.Max(1, (int)GdMath.RoundI(top / u));
            int most = LavaCatalogue.StackN.Get(st.Id, 4);
            for (int tries = 0; tries < 3; tries++)
            {
                double s = top / (n * u);
                if (Math.Abs(s - 1.0) <= 0.16 && n <= most)
                {
                    return new CatItem("pile_" + st.Id, st.Models, new[] { top / K / 1.1, top / K / 0.9 },
                        new[] { st.R[0] / n, st.R[1] / n }, 1, 1, false, true, null, n);
                }
                n += s > 1.0 ? 1 : -1;
                if (n < 1)
                    return null;
            }
            return null;
        }

        /// <summary>rooms.gd:946 piles: piles that make a perch with its top in [lo, hi] (at most STACK_MAX).</summary>
        public List<PerchPick> Piles(double lo, double hi)
        {
            var outl = new List<PerchPick>();
            if (lo > StackMax)
                return outl;
            foreach (var st in LavaCatalogue.Stacks[Th])
            {
                double top = Sn(Rng.F((float)lo, (float)Math.Min(hi, StackMax)), 0.05);
                var it = StackItem(st, top);
                if (it != null && it.R[1] * top >= PerchDepth && Fresh(it) != "")
                    outl.Add(new PerchPick(it, top));
            }
            return outl;
        }
    }
}
