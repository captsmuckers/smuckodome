// scripts/modes/kart/track.gd:421-587 (seeded item-box rows) -> port/core/Kart/BoxRows.cs, against golden/kart_rows
// (tools/port_export/kart_rows.gd). P4-KART-05; the procgen case is kart_race.gd --lab=kart_procgen's numbers.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartRowsTests
    {
        static List<object> Rows(IEnumerable<BoxRow> rows)
        {
            var o = new List<object>();
            foreach (var r in rows) o.Add(KartTrackTests.Row(r));
            return o;
        }

        static List<object> Spots(KartTrack t)
        {
            var o = new List<object>();
            foreach (var s in t.BoxSpots()) o.Add(KartTrackTests.J(s));
            return o;
        }

        [Test]
        public void Gen() => Golden.Run("kart_rows", "gen", item =>
        {
            var t = KartTracks.Make(item.In.Str("track"))!;
            long s = item.In.Long("seed");
            var g = t.GenRows(s);
            t.ApplyRows(s);
            return new Dictionary<string, object?>
            {
                ["rows"] = Rows(g.Rows), ["flip"] = g.Flip, ["tries"] = g.Tries, ["fallback"] = g.Fallback, ["why"] = g.Why,
                ["applied_rows"] = Rows(t.BoxRows), ["applied_flip"] = t.CurbFlip, ["box_spots"] = Spots(t),
            };
        }, skip: KartTrackTests.Reworked);

        [Test]
        public void Check() => Golden.Run("kart_rows", "check", item =>
        {
            var t = KartTracks.Make(item.In.Str("track"))!;
            var full = new List<BoxRow>();
            foreach (var r in t.BoxRows) full.Add(new BoxRow(r.A, r.B, r.T, "full", 0));
            var rowS = new List<double>();
            foreach (var r in full) rowS.Add(t.RowS(r));
            var cands = new List<object>();
            foreach (var c in t.RowCands)
            {
                var one = new Dictionary<string, object?>();
                foreach (var pat in new[] { "full", "stagger", "split", "mouth" })
                {
                    int side = pat == "mouth" ? c.Side : 0;
                    one[pat] = t.RowOk(new BoxRow(c.A, c.B, c.T, pat, side != 0 ? side : 1));
                }
                cands.Add(one);
            }
            var cans = new List<object>();
            for (int k = 0; k < t.CurbProps.Count; k++) cans.Add(new List<object> { t.CanOk(k, false, full), t.CanOk(k, true, full) });
            string classic = t.CheckRows(full, new List<bool>());
            bool fit = t.CansFit(full);
            t.ApplyRows(0);
            return new Dictionary<string, object?>
            {
                ["row_s"] = rowS, ["classic_check"] = classic, ["cands"] = cands, ["cans"] = cans, ["cans_fit"] = fit,
                ["seed0_rows"] = Rows(t.BoxRows), ["seed0_flip"] = t.CurbFlip,
            };
        }, skip: KartTrackTests.Reworked);

        /// <summary>--lab=kart_procgen's numbers over 200 seeds (the layout hashes prove every layout matches).</summary>
        [Test]
        public void Procgen() => Golden.Run("kart_rows", "procgen", item =>
        {
            var t = KartTracks.Make(item.In.Str("track"))!;
            int n = item.In.Int("seeds");
            int falls = 0, rerolls = 0, bad = 0, flips = 0;
            var seen = new HashSet<string>();
            var hashes = new List<string>();
            var used = new GdDict<string, long>();
            var pats = new GdDict<string, long>();
            var why = new GdDict<string, long>();
            for (int s = 1; s <= n; s++)
            {
                var g = t.GenRows(s);
                rerolls += g.Tries - 1;
                if (g.Fallback)
                {
                    falls++;
                    why[g.Why] = why.Get(g.Why, 0L) + 1;
                    hashes.Add("");
                    continue;
                }
                var rows = new List<object?>();
                foreach (var r in g.Rows) rows.Add(new List<object?> { (long)r.A, (long)r.B, r.T, r.Pat, (long)r.Side });
                var fl = new List<object?>();
                foreach (var f in g.Flip) fl.Add(f);
                string h = Seeded.LayoutHash(new List<object?> { rows, fl });
                hashes.Add(h);
                seen.Add(h);
                if (t.CheckRows(g.Rows, g.Flip) != "")
                    bad++;
                foreach (var r in g.Rows)
                {
                    string key = GdFormat.F("%d-%d", (long)r.A, (long)r.B);
                    used[key] = used.Get(key, 0L) + 1;
                    pats[r.Pat!] = pats.Get(r.Pat!, 0L) + 1;
                }
                foreach (var f in g.Flip) flips += f ? 1 : 0;
            }
            return new Dictionary<string, object?>
            {
                ["fallbacks"] = falls, ["fallback_why"] = why, ["rerolls"] = rerolls, ["failed_validator"] = bad, ["distinct"] = seen.Count,
                ["hashes"] = hashes, ["rows_used"] = used, ["patterns"] = pats, ["flips"] = flips,
            };
        }, skip: KartTrackTests.Reworked);
    }
}
