using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Kart
{
    /// <summary>P4-KART-05: what gen_rows found (track.gd:441 {"rows", "flip", "tries", "fallback", "why"}).</summary>
    public sealed class RowsResult
    {
        public List<BoxRow> Rows = new List<BoxRow>();
        public List<bool> Flip = new List<bool>();
        public int Tries;
        public bool Fallback;
        public string Why = "";
    }

    /// <summary>
    /// P4-KART-05, the seeded item-box rows (scripts/modes/kart/track.gd:421-587; the track never changes). A race's
    /// box seed (0 = the classic rows) picks <see cref="RowsPicked"/> of the track's row candidates, jitters each along
    /// its segment, gives it a pattern and flips trash cans to the other curb. Every peer builds the YARD SALE signs
    /// from it (the seed rides with the track id). Validator: <see cref="CheckRows"/>. Lab kart_procgen.
    /// </summary>
    public partial class KartTrack
    {
        public const int RowsPicked = 4, RowTries = 8;
        public const double RowJitter = 0.15, RowClear = 6.0, RowSpacing = 20.0, CanHazardClear = 16.0;
        public static readonly string[] Patterns = { "full", "stagger", "split" };

        /// <summary>track.gd:428-436 apply_rows: use box seed s for this track's rows and cans (0 = classic).</summary>
        public void ApplyRows(long s)
        {
            BoxSeed = s;
            if (s <= 0)
                return;
            var g = GenRows(s);
            if (!g.Fallback)
            {
                BoxRows = g.Rows;
                CurbFlip = g.Flip;
            }
        }

        /// <summary>track.gd:440-470 gen_rows: seeded rows that pass check_rows, or the classic ones.</summary>
        public RowsResult GenRows(long s)
        {
            string why = "";
            for (int attempt = 0; attempt < RowTries; attempt++)
            {
                var r = new Seeded(s, new object[] { "kart_rows", Id, attempt });
                var rows = new List<BoxRow>();
                foreach (var c in r.Shuffled(RowCands))
                {
                    if (rows.Count >= RowsPicked)
                        break;
                    for (int j = 0; j < 4; j++)   // a few jitters before giving up on this candidate
                    {
                        double t = GdMath.Clamp(c.T + r.F((float)-RowJitter, (float)RowJitter), 0.08, 0.92);
                        int side = c.Side;
                        string pat = side != 0 && r.Chance(0.5) ? "mouth" : r.Pick(Patterns);
                        var row = new BoxRow(c.A, c.B, t, pat, side);
                        var with = new List<BoxRow>(rows) { row };
                        if (RowOk(row) == "" && Spaced(row, rows) && CansFit(with))
                        {
                            rows.Add(row);
                            break;
                        }
                    }
                }
                var flip = new List<bool>();
                for (int k = 0; k < CurbProps.Count; k++)
                    flip.Add(r.Chance(0.5));
                if (rows.Count < RowsPicked)
                {
                    why = GdFormat.F("only %d rows fit", (long)rows.Count);
                    continue;
                }
                GdSort.Custom(rows, (x, y) => RowS(x) < RowS(y));   // lap order (the signs, the logs)
                for (int k = 0; k < flip.Count; k++)
                    if (CanOk(k, flip[k], rows) != "")
                        flip[k] = !flip[k];   // (the other curb; check_rows() rejects it if neither works)
                why = CheckRows(rows, flip);
                if (why == "")
                    return new RowsResult { Rows = rows, Flip = flip, Tries = attempt + 1, Fallback = false, Why = "" };
            }
            return new RowsResult { Rows = BoxRows, Flip = new List<bool>(), Tries = RowTries, Fallback = true, Why = why };
        }

        /// <summary>track.gd:474-475 _row_s: the lap distance (m) of a row.</summary>
        public double RowS(BoxRow row) => Cum[row.A] + Wp[row.A].DistanceTo(Wp[row.B]) * row.T;

        bool Spaced(BoxRow row, IReadOnlyList<BoxRow> rows)
        {
            foreach (var o in rows)
            {
                double d = Math.Abs(RowS(row) - RowS(o));
                if (Math.Min(d, LapLen - d) < RowSpacing)
                    return false;
            }
            return true;
        }

        /// <summary>track.gd:488-501 check_rows, the validator for a whole layout: "" = fine.</summary>
        public string CheckRows(List<BoxRow> rows, List<bool> flip)
        {
            if (rows.Count != RowsPicked)
                return GdFormat.F("%d rows", (long)rows.Count);
            for (int k = 0; k < rows.Count; k++)
            {
                string w = RowOk(rows[k]);
                if (w != "")
                    return GdFormat.F("row %d: %s", (long)k, w);
                if (!Spaced(rows[k], rows.GetRange(k + 1, rows.Count - k - 1)))
                    return GdFormat.F("rows %d and the next are too close", (long)k);
            }
            for (int k = 0; k < CurbProps.Count; k++)
            {
                string w = CanOk(k, k < flip.Count && flip[k], rows);
                if (w != "")
                    return w;
            }
            return "";
        }

        /// <summary>track.gd:506-532 _row_ok: every box on the road and ROW_CLEAR from pads, keep-away segments,
        /// checkpoint lines and the grid; its sign off the road, off the shortcuts, out of the water.</summary>
        public string RowOk(BoxRow row)
        {
            foreach (var p3 in RowSpots(row))
            {
                var p = new Vector2(p3.X, p3.Z);
                if (RoadDist(p).D >= W * 0.5 - 0.8)
                    return "a box off the road";
                foreach (var pd in Pads)
                {
                    var rel = p - pd.C;
                    var off = new Vector2((float)Math.Max(Math.Abs(rel.Dot(pd.D)) - PadLen * 0.5, 0.0),
                        (float)Math.Max(Math.Abs(rel.Dot(new Vector2(-pd.D.Y, pd.D.X))) - PadW * 0.5, 0.0));
                    if (off.LengthGd() < RowClear)
                        return "a box by a boost pad";
                }
                foreach (var (a, b) in KeepAway())
                    if (Seg(p, a, b).D < RowClear)
                        return "a box by a ramp / hazard";
                foreach (int ci in Cps)
                {
                    var c = Wp[ci];
                    var dd = DirAt(ci);
                    var acr = new Vector2(-dd.Y, dd.X) * (float)(W * 0.5 + 1.0);
                    if (Seg(p, c - acr, c + acr).D < RowClear)
                        return "a box by a checkpoint line";
                }
                for (int gi = 0; gi < 16; gi++)
                    foreach (int cols in new[] { 2, 4 })
                        if (p.DistanceTo(GridAt(gi, cols)) < RowClear)
                            return "a box by the grid";
            }
            var sp = RowCenter(row) + RowRight(row) * (float)(W * 0.5 + 1.2);
            if (RoadDist(sp).D < W * 0.5 + 0.3 || ShortcutDist(sp).D < 3.5 || IsWater(sp))
                return "the sign is on a road or in the water";
            return "";
        }

        Vector2 GridAt(int i, int cols)
        {
            int keep = GridCols;
            GridCols = cols;
            var g = GridPos(i);
            GridCols = keep;
            return new Vector2(g.X, g.Z);
        }

        /// <summary>track.gd:546-559 _can_ok: trash can k (flipped or not) clear of every box and of the shortcuts.</summary>
        public string CanOk(int k, bool flipped, IReadOnlyList<BoxRow> rows)
        {
            var p = CanPos(k, flipped);
            foreach (var row in rows)
                foreach (var b in RowSpots(row))
                    if (p.DistanceTo(new Vector2(b.X, b.Z)) < 2.5)
                        return "a trash can in a box row";
            if (ShortcutDist(p).D < 4.0)
                return "a trash can in a shortcut mouth";
            if (flipped)   // (a can moved to the hazard's side narrows the way round it)
                foreach (var (a, b) in KeepAway())
                    if (Seg(p, a, b).D < CanHazardClear)
                        return "a moved trash can by a hazard";
            return "";
        }

        /// <summary>track.gd:563-567 _cans_fit: every trash can can stand on one curb or the other, clear of these rows.</summary>
        public bool CansFit(IReadOnlyList<BoxRow> rows)
        {
            for (int k = 0; k < CurbProps.Count; k++)
                if (CanOk(k, false, rows) != "" && CanOk(k, true, rows) != "")
                    return false;
            return true;
        }
    }
}
