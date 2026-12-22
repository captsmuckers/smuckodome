// scripts/modes/kart/track.gd + the 12 tracks' define() / ground / water -> port/core/Kart/KartTrack.cs,
// TrackData.Classic.cs, TrackData.Kit.cs, against golden/kart_track (tools/port_export/kart_track.gd).
// P4-KART-02 (KartTrack queries), 03 (kit tracks), 04 (court, alley, park).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartTrackTests
    {
        static readonly Dictionary<string, KartTrack> _made = new Dictionary<string, KartTrack>();

        internal static KartTrack Track(string id)
        {
            if (!_made.TryGetValue(id, out var t))
            {
                t = GoldenTracks.Make(id);
                Assert.IsNotNull(t, id);
                _made[id] = t;
            }
            return t;
        }

        /// <summary>Tracks redesigned in the port: Godot's data no longer describes them (their own tests do).</summary>
        internal static readonly string[] ReworkedIds = { "court", "park", "alley", "beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space" };
        /// <summary>The reworked tracks with timed hazards, a big event and a shortcut it shuts (the speedway is only a road).</summary>
        internal static readonly string[] HazardIds = { "park", "alley", "beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space" };
        /// <summary>Golden data recorded on an old track nobody kept a copy of (<see cref="GoldenTracks"/>): left behind. The old tracks that have one still
        /// run every query against it.</summary>
        internal static bool NoCopy(GoldenItem item) => !GoldenTracks.Has(item.In.Str("track"));

        internal static double[] J(Vector2 v) => new double[] { v.X, v.Y };
        internal static double[] J(Vector3 v) => new double[] { v.X, v.Y, v.Z };
        internal static double[] J(Rect2 r) => new double[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };

        internal static List<double[]> J(IEnumerable<Vector2> vs)
        {
            var o = new List<double[]>();
            foreach (var v in vs) o.Add(J(v));
            return o;
        }

        internal static List<object> Row(BoxRow r)
        {
            var o = new List<object> { r.A, r.B, r.T };
            if (r.Pat != null)
            {
                o.Add(r.Pat);
                o.Add(r.Side);
            }
            return o;
        }

        static Dictionary<string, object?> Shortcut(KartShortcut s)
        {
            var d = new Dictionary<string, object?>
            {
                ["name"] = s.Name, ["pts"] = J(s.Pts), ["w"] = s.W, ["from"] = s.From, ["to"] = s.To, ["speed"] = s.Speed,
                ["bot"] = s.Bot, ["respawn"] = s.Respawn,
            };
            if (s.Flat != null)
                d["flat"] = s.Flat.Value;
            return d;
        }

        static Dictionary<string, object?> Crosser(KartCrosser c) => new Dictionary<string, object?>
        {
            ["a"] = J(c.A), ["b"] = J(c.B), ["yaw"] = c.Yaw, ["wait"] = c.Wait, ["move"] = c.Move, ["t"] = c.T, ["size"] = J(c.Size),
            ["model"] = c.Model, ["snd"] = c.Snd, ["color"] = new double[] { c.Color.R, c.Color.G, c.Color.B, c.Color.A },
        };

        internal static List<object> Pads(KartTrack t)
        {
            var o = new List<object>();
            foreach (var p in t.Pads) o.Add(new List<object> { J(p.C), J(p.D) });
            return o;
        }

        [Test]
        public void Tracks() => Golden.Run("kart_track", "tracks", item =>
        {
            var t = Track(item.In.Str("track"));
            var rows = new List<object>();
            foreach (var r in t.BoxRows) rows.Add(Row(r));
            var cands = new List<object>();
            foreach (var c in t.RowCands) cands.Add(new List<object> { c.A, c.B, c.T, c.Side });
            var curbs = new List<object>();
            foreach (var c in t.CurbProps) curbs.Add(new List<object> { c.Seg, c.T, c.Side });
            var shorts = new List<object>();
            foreach (var s in t.Shortcuts) shorts.Add(Shortcut(s));
            var keep = new List<object>();
            foreach (var (a, b) in t.KeepAway()) keep.Add(new List<object> { J(a), J(b) });
            var water = new List<object>();
            var crossers = new List<object>();
            bool lava = false;
            if (t is KitTrack k)
            {
                foreach (var w in k.Water) water.Add(J(w));
                foreach (var c in k.Crossers) crossers.Add(Crosser(c));
                lava = k.Lava;
            }
            var o = new Dictionary<string, object?>
            {
                ["id"] = t.Id, ["title"] = t.Title, ["blurb"] = t.Blurb, ["W"] = t.W, ["wp"] = J(t.Wp), ["cum"] = t.Cum, ["lap_len"] = t.LapLen,
                ["cps"] = t.Cps, ["box_rows"] = rows, ["box_n"] = t.BoxN, ["row_cands"] = cands, ["shortcuts"] = shorts,
                ["curb_props"] = curbs, ["fall_y"] = t.FallY, ["offroad"] = t.Offroad, ["grid_cols"] = t.GridCols, ["pads"] = Pads(t),
                ["night"] = t.Night, ["keep_away"] = keep, ["water"] = water, ["crossers"] = crossers, ["lava"] = lava,
            };
            if (t is PineconeParkTrack p)
            {
                var h = new List<double>();
                foreach (var x in p.H) h.Add(x);
                o["h"] = h;
                o["prof_tab"] = p.ProfTab;
            }
            return o;
        }, skip: NoCopy, names: Renamed.Kart);

        [Test]
        public void Queries() => Golden.Run("kart_track", "queries", item =>
        {
            var t = Track(item.In.Str("track"));
            var golden = item.Out;
            var o = new List<object>();
            foreach (var q in golden.EnumerateArray())
            {
                var pl = q.Get("p");
                var p = new Vector2((float)pl.Double(0), (float)pl.Double(1));
                double gh = t.GroundH(p);
                var rd = t.RoadDist(p);
                var sd = t.ShortcutDist(p);
                o.Add(new Dictionary<string, object?>
                {
                    ["p"] = J(p), ["road"] = new List<object> { rd.D, rd.I }, ["short"] = new List<object> { sd.D, sd.K }, ["gh"] = gh,
                    ["water"] = t.IsWater(p), ["nograss"] = t.NoGrass(p), ["pad"] = t.OnPad(p, gh + 0.42), ["pad_high"] = t.OnPad(p, gh + 3.0),
                });
            }
            return o;
        }, skip: NoCopy, names: Renamed.Kart);

        [Test]
        public void Geometry() => Golden.Run("kart_track", "geometry", item =>
        {
            var t = Track(item.In.Str("track"));
            var dirs = new List<object>();
            for (int i = 0; i < t.Wp.Count; i++)
            {
                var d = t.DirAt(i);
                dirs.Add(new List<object> { J(d), KartTrack.YawOf(d) });
            }
            var rows = new List<object>();
            foreach (var r in t.BoxRows) rows.Add(new List<object> { J(t.RowCenter(r)), J(t.RowRight(r)) });
            var grid = new Dictionary<string, object?>();
            int keep = t.GridCols;
            foreach (int cols in new[] { 2, 4 })
            {
                t.GridCols = cols;
                var gs = new List<object>();
                for (int i = 0; i < 20; i++) gs.Add(J(t.GridPos(i)));
                grid[cols.ToString()] = new Dictionary<string, object?> { ["pos"] = gs, ["slots"] = t.GridSlots() };
            }
            t.GridCols = keep;
            var arms = new List<object>();
            foreach (var pd in t.Pads)
            {
                var a = new List<object>();
                foreach (var arm in t.ChevronArms(pd)) a.Add(new List<object> { J(arm.C), arm.Yaw, arm.K });
                arms.Add(a);
            }
            var spots = new List<object>();
            foreach (var s in t.BoxSpots()) spots.Add(J(s));
            var cans = new List<object>();
            for (int k = 0; k < t.CurbProps.Count; k++) cans.Add(new List<object> { J(t.CanPos(k, false)), J(t.CanPos(k, true)) });
            var o = new Dictionary<string, object?>
            {
                ["dirs"] = dirs, ["rows"] = rows, ["grid"] = grid, ["arms"] = arms, ["pad_check"] = t.CheckPadArrows(),
                ["box_spots"] = spots, ["cans"] = cans,
            };
            if (t is KitTrack kt)
                o["extent"] = J(kt.Extent());
            return o;
        }, skip: NoCopy, names: Renamed.Kart);
    }
}
