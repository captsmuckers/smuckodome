using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// More rows of hooks (port-only, 2026-12-21: with the four rows of <see cref="BoxRows"/> a field of sixteen drove about
    /// empty-handed). The box rows stay as they are, seeded or classic; <see cref="HookRows"/> adds to them, one in the middle of
    /// the longest gap at a time, by the same rules (<see cref="RowOk"/>, the trash cans) and a few more: level road, clear of
    /// timed hazards, doorways and low shells. The box seed moves them about. Every peer works out the same ones.
    /// </summary>
    public partial class KartTrack
    {
        /// <summary>Rows a lap: at least this many where they fit, one for every HookEvery m on a long lap; never nearer to each other
        /// than HookGap m.</summary>
        public const int HookRowsMin = 6, HookRowsMax = 7;
        public const double HookEvery = 110.0, HookGap = 38.0;

        List<BoxRow>? _hookRows, _hookFrom;

        /// <summary>Every row of hooks, in lap order: <see cref="BoxRows"/> and the ones added between them.</summary>
        public List<BoxRow> HookRows
        {
            get
            {
                if (_hookRows != null && _hookFrom == BoxRows)
                    return _hookRows;
                _hookFrom = BoxRows;
                return _hookRows = MakeHookRows();
            }
        }

        public int HookRowsWanted => (int)GdMath.Clamp(Math.Round(LapLen / HookEvery), HookRowsMin, HookRowsMax);

        List<BoxRow> MakeHookRows()
        {
            var rows = new List<BoxRow>(BoxRows);
            var rnd = new Seeded(BoxSeed, new object[] { "kart_hook_rows", Id });
            var fit = new List<BoxRow>();
            for (double s = 3.0 + rnd.F(0f, 3f); s < LapLen; s += 3.0)
            {
                int i = 0;
                while (i < Wp.Count - 1 && Cum[i + 1] <= s)
                    i++;
                double len = Cum[i + 1] - Cum[i], t = (s - Cum[i]) / len;
                if (len < 12.0 || t * len < 4.0 || (1.0 - t) * len < 3.0)
                    continue;
                string pat = rnd.Pick(Patterns);
                foreach (var p in new[] { pat, "full" })
                {
                    var row = new BoxRow(i, (i + 1) % Wp.Count, t, p);
                    if (HookRowOk(row) != "")
                        continue;
                    fit.Add(row);
                    break;
                }
            }
            while (rows.Count < HookRowsWanted)
            {
                double most = 0.0;
                foreach (var f in fit)
                    most = Math.Max(most, RowGap(f, rows));
                if (most < HookGap)
                    break;
                var near = fit.FindAll(f => RowGap(f, rows) >= Math.Max(HookGap, most - 9.0));   // (any about as good: the seed picks)
                rows.Add(near[(int)(rnd.F(0f, 0.9999f) * near.Count)]);
            }
            GdSort.Custom(rows, (x, y) => RowS(x) < RowS(y));
            return rows;
        }

        /// <summary>How far round the lap p is (the nearest spot of the main road).</summary>
        public double LapOf(Vector2 p)
        {
            int i = RoadDist(p).I;
            return Cum[i] + (Cum[i + 1] - Cum[i]) * Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T;
        }

        /// <summary>Is there a roof over p that the track's data knows of: an underground road, something hollow the road goes through,
        /// a room? (Nothing falls on you there: KartHunters.cs.)</summary>
        public virtual bool RoofOver(Vector2 p)
        {
            var (dip, at) = DipAt(p);
            if (dip != null && dip.RoofedAt(at))
                return true;
            foreach (var r in Rooms)
                if (r.Floor.HasPoint(p))
                    return true;
            if (Shells.Count == 0)
                return false;
            double s = LapOf(p);
            foreach (var sh in Shells)
                if (s > sh.S0 && s < sh.S1 && RoadDist(p).D < sh.HalfW)
                    return true;
            return false;
        }

        /// <summary>How far round the lap to the nearest of rows.</summary>
        double RowGap(BoxRow row, List<BoxRow> rows)
        {
            double g = 1e9;
            foreach (var o in rows)
            {
                double d = Math.Abs(RowS(row) - RowS(o));
                g = Math.Min(g, Math.Min(d, LapLen - d));
            }
            return g;
        }

        /// <summary>Can an added row hang here? "" = yes.</summary>
        public string HookRowOk(BoxRow row)
        {
            string w = RowOk(row);
            if (w != "")
                return w;
            var c = RowCenter(row);
            double s = RowS(row), g = GroundH(c);
            foreach (double d in new[] { -6.0, 6.0 })
                if (Math.Abs(GroundH(AtLap(GdMath.FPosMod(s + d, LapLen))) - g) > 0.7)
                    return "on a slope";
            foreach (var sh in Shells)
                if (s > sh.S0 - 4.0 && s < sh.S1 + 4.0 && sh.High < 8.0)
                    return "in a low shell";
            foreach (var o in Openings)
                if (Seg(c, o.A, o.B).D < 7.0)
                    return "in a doorway";
            for (int k = 0; k < CurbProps.Count; k++)
                if (CanOk(k, k < CurbFlip.Count && CurbFlip[k], new[] { row }) != "")
                    return "by a trash can";
            foreach (var p3 in RowSpots(row))
            {
                var p = new Vector2(p3.X, p3.Z);
                foreach (var h in Hazards)
                {
                    double r = Math.Max(h.R, Math.Max(h.HalfL * (h.Swing != 0.0 ? 2.0 : 1.0), h.HalfW)) + 3.0;
                    if (h.Spots != null)
                    {
                        foreach (var sp in h.Spots)
                            if (sp.DistanceTo(p) < r)
                                return "by a hazard";
                    }
                    else if (Seg(p, h.A, h.B).D < r)
                        return "by a hazard";
                }
            }
            return "";
        }
    }
}
