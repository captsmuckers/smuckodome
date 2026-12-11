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
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:440-470 gen_rows: seeded rows that pass check_rows, or the classic ones.</summary>
        public RowsResult GenRows(long s)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:474-475 _row_s: the lap distance (m) of a row.</summary>
        public double RowS(BoxRow row) => throw new System.NotImplementedException();

        bool Spaced(BoxRow row, IReadOnlyList<BoxRow> rows)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:488-501 check_rows, the validator for a whole layout: "" = fine.</summary>
        public string CheckRows(List<BoxRow> rows, List<bool> flip)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:506-532 _row_ok: every box on the road and ROW_CLEAR from pads, keep-away segments,
        /// checkpoint lines and the grid; its sign off the road, off the shortcuts, out of the water.</summary>
        public string RowOk(BoxRow row)
        {
            throw new System.NotImplementedException();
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
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:563-567 _cans_fit: every trash can can stand on one curb or the other, clear of these rows.</summary>
        public bool CansFit(IReadOnlyList<BoxRow> rows)
        {
            throw new System.NotImplementedException();
        }
    }
}
