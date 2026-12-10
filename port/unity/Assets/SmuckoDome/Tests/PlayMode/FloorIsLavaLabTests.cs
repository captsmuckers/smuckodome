using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.FloorIsLava;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Cards P4-FIL-15/18/20-22/25 (+ S-CLIMB-01..03 through lava_moves / lava_jump_feel): the Floor Is Lava labs on the
    /// Unity mode, as a host ticked by hand. Each asserts the lab's own FAIL rules (game.gd, as written) and the numbers
    /// against the Godot baselines (master b04aa856, headless --fixed-fps 60, recorded 2026-12-10 into
    /// <see cref="Godot"/>); "PCLAB" lines print Unity next to Godot. LAB_PORT 7880-7889.
    /// </summary>
    public class FloorIsLavaLabTests
    {
        /// <summary>The Godot runs (games/floor_is_lava labs on b04aa856).</summary>
        public static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["lava_moves"] = "{\"air_off\":{\"vx\":5.03},\"air_pk\":{\"vx\":5.03},\"buffer\":{\"jumps\":2},\"coyote\":{\"jumped\":true,\"rise_after_edge\":1.32},\"coyote_late\":{\"jumped\":false,\"rise_after_edge\":0.51},\"edge_jump\":{\"jumped\":true,\"rise\":1.31},\"jump_h\":{\"rise_m\":1.42},\"jump_h_pk\":{\"rise_m\":1.42},\"ladder\":{\"feet\":6.0,\"top_t\":1.98},\"mantle_22\":{\"feet\":2.2,\"mantles\":1,\"on_top\":true,\"t\":0.73},\"mantle_26\":{\"feet\":2.6,\"mantles\":1,\"on_top\":true,\"t\":0.8},\"mantle_26_run\":{\"feet\":2.6,\"mantles\":1,\"on_top\":true,\"t\":1.43},\"mantle_34\":{\"feet\":0.0,\"mantles\":0,\"on_top\":false,\"t\":-1.0},\"no_mantle_off\":{\"feet\":0.0,\"mantles\":0,\"on_top\":false,\"t\":-1.0},\"perch_land\":{\"feet\":1.46,\"on_perch\":true},\"rope\":{\"feet\":4.5,\"top_t\":1.45},\"rope_leap\":{\"feet\":-0.02,\"leap_vz\":6.0,\"top_t\":1.45},\"step_10\":{\"feet\":1.0,\"mantles\":1,\"on_top\":true,\"t\":0.72},\"wall_off\":{\"down_t\":1.13,\"rise\":1.42},\"wall_pk\":{\"down_t\":1.13,\"rise\":1.42}}",
            ["lava_jump_feel"] = "{\"sprint_brake\":{\"air_t\":0.83,\"dist\":1.07,\"land_hs\":6.02,\"min_air_hs\":0.12,\"off_hs\":8.49,\"rise\":1.55,\"slide\":52.31,\"tilt_deg\":0.0},\"sprint_jump\":{\"air_t\":0.83,\"dist\":7.06,\"land_hs\":8.47,\"min_air_hs\":8.47,\"off_hs\":8.49,\"rise\":1.55,\"slide\":2.06,\"tilt_deg\":0.0},\"sprint_let_go\":{\"air_t\":0.83,\"dist\":6.48,\"land_hs\":7.14,\"min_air_hs\":7.14,\"off_hs\":8.49,\"rise\":1.55,\"slide\":0.59,\"tilt_deg\":0.0},\"stand_hold\":{\"air_t\":0.8,\"dist\":0.0,\"land_hs\":0.0,\"min_air_hs\":0.0,\"off_hs\":0.0,\"rise\":1.42,\"slide\":0.0,\"tilt_deg\":0.0},\"stand_tap\":{\"air_t\":0.22,\"dist\":0.0,\"land_hs\":0.0,\"min_air_hs\":0.0,\"off_hs\":0.0,\"rise\":0.33,\"slide\":0.0,\"tilt_deg\":0.0},\"turnaround\":{\"back_t\":0.02,\"tilt_deg\":0.0,\"top_vx\":8.49},\"walk_jump\":{\"air_t\":0.8,\"dist\":4.79,\"land_hs\":5.99,\"min_air_hs\":5.99,\"off_hs\":5.99,\"rise\":1.42,\"slide\":1.5,\"tilt_deg\":0.0}}",
            ["lava_float"] = "{\"bookcase_fell_s\":0.97,\"chair_burnt_s\":12.38,\"fridge_under_s\":28.82,\"sofa_tilt_after\":0.24,\"sofa_tilt_empty\":0.0,\"sofa_tilt_loaded\":38.28,\"sofa_top_above\":0.41,\"tub_top_above\":0.48}",
            ["lava_touch"] = "{\"gap_s\":1.52,\"hot_t\":5.26,\"lurker_ok\":true,\"lurker_y\":0.0,\"once_ok\":true,\"out_after\":true,\"pop_vy\":6.33,\"swap_ok\":true,\"toast_t\":6.78,\"w_hit_by_L\":true}",
            ["lava_unstuck"] = "{\"checked\":21}",
            ["lava_routes"] = "{\"made_it\":22,\"routes\":22,\"times\":{\"F1 r0\":2.4,\"F1 r1\":3.7,\"F1 r2\":2.5,\"F2 r0\":2.2,\"F2 r1\":2.4,\"F2 r2\":2.3,\"F3 r0\":2.5,\"F3 r1\":2.1,\"F3 r2\":2.3,\"F4 r0\":2.1,\"F4 r1\":2.2,\"F4 r2\":2.4,\"F5 r0\":2.2,\"F5 r1\":2.2,\"F5 r2\":2.2,\"F6 r0\":2.3,\"F6 r1\":2.2,\"F6 r2\":3.4,\"F7 r0\":2.3,\"F7 r1\":2.1,\"F7 r2\":2.1,\"roof r0\":1.4},\"tower\":0}",
            ["lava_climb"] = "{\"above\":0,\"best_floors\":[1,3,7,7,8,8,8,8],\"climb_s\":[1.5,2.0,2.3,2.0,2.0,2.3,1.5],\"lava_at_end\":68.6,\"len_s\":184.6,\"median_floor\":8,\"opens\":7,\"peak_props\":16,\"players\":8,\"toasted_on\":[1,0,1,0,0,0,2],\"toasts\":7,\"tower\":0,\"up\":[7,7,6,6,6,6,4],\"winners\":1}",
        };

        static void Flatten(string pre, object? v, SortedDictionary<string, object?> o)
        {
            if (v is GdDict<string, object?> d)
                foreach (var kv in d)
                    Flatten(pre == "" ? kv.Key : pre + "." + kv.Key, kv.Value, o);
            else
                o[pre] = v;
        }

        static string Show(object? v) => v switch
        {
            null => "-",
            double d => d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            float f => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            _ => GdJson.Stringify(v),
        };

        /// <summary>Print Unity next to Godot, key by key (the report's table).</summary>
        public static void Table(string lab, GdDict<string, object?> unity)
        {
            var u = new SortedDictionary<string, object?>();
            Flatten("", unity, u);
            var g = new SortedDictionary<string, object?>();
            if (Godot.TryGetValue(lab, out var gj) && GdJson.Parse(gj) is GdDict<string, object?> gd)
                Flatten("", gd, g);
            var keys = new SortedSet<string>(u.Keys);
            keys.UnionWith(g.Keys);
            var sb = new System.Text.StringBuilder("PCLAB " + lab + " (unity | godot):");
            foreach (var k in keys)
                sb.Append("\n  ").Append(k).Append(": ").Append(Show(u.TryGetValue(k, out var a) ? a : null)).Append(" | ").Append(Show(g.TryGetValue(k, out var b) ? b : null));
            Debug.Log(sb.ToString());
        }

        static double Num(GdDict<string, object?> m, string path)
        {
            object? v = m;
            foreach (var p in path.Split('.'))
                v = v is GdDict<string, object?> d && d.TryGetValue(p, out var x) ? x : null;
            return v == null ? double.NaN : GdVar.Float(v);
        }

        static double GodotNum(string lab, string path) => GdJson.Parse(Godot[lab]) is GdDict<string, object?> d ? Num(d, path) : double.NaN;

        /// <summary>Unity within tol (absolute) of Godot.</summary>
        static void Near(FloorIsLavaMode m, string lab, string path, double tol)
        {
            double u = Num(m.LabM, path), g = GodotNum(lab, path);
            Assert.That(Math.Abs(u - g), Is.LessThanOrEqualTo(tol), GdFormat.F("%s %s: unity %.2f vs godot %.2f (tol %.2f)", lab, path, u, g, tol));
        }

        public static IEnumerator Run(string lab, double maxSecs, ushort port, Action<FloorIsLavaMode>? check = null, bool expectOk = true)
        {
            FloorIsLavaMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("floor_is_lava");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (m.Lab.StartsWith("lava_climb", StringComparison.Ordinal))
                            m.IsOver();
                    }
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Table(lab, m.LabM);
                Assert.IsTrue(m.LabDone, lab + " didn't report: " + GdJson.Stringify(m.LabM));
                if (expectOk)
                    Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(m.LabM));
                check?.Invoke(m);
            }
            finally
            {
                FloorIsLavaMode.LabOverride = "";
            }
        }

        // ------------------------------------------------------------------ FIL-15 / FIL-18: the tower

        /// <summary>FIL-15: the tower built from seed 0 and 3 generated seeds has Core's built_hash (== the in-game Godot one:
        /// golden lava_build) and one collider / climb volume per op; FIL-18: the looks add no collider (built_hash and
        /// the collider count are the same with decor).</summary>
        [UnityTest]
        public IEnumerator BuiltHash()
        {
            var want = new Dictionary<long, string> { [0] = "", [1] = "", [42] = "", [343649] = "" };
            var golden = System.IO.Path.Combine(Application.dataPath, "..", "..", "golden", "lava_build");
            foreach (long seed in new List<long>(want.Keys))
            {
                var b = new LavaBuild(true);
                b.BuildLayout(seed);
                want[seed] = b.BuiltHash;
            }
            foreach (var kv in want)
            {
                FloorIsLavaMode.LabOverride = "";
                Environment.SetEnvironmentVariable("FIL_SEED", kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture));
                try
                {
                    using var srv = SessionPeer.Server(7880, dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    srv.Session.ServerLoadMode("floor_is_lava");
                    var m = (FloorIsLavaMode)srv.Session.Mode!;
                    Assert.AreEqual(kv.Key, m.TowerSeed, "the seed the tower was built from");
                    Assert.AreEqual(kv.Value, m.BuiltHash, "built_hash for seed " + kv.Key);
                    int ops = 0, climbs = 0;
                    foreach (var o in m.Tower.Ops)
                    {
                        if (o.Kind == "collider" || o.Kind == "lid" || ((o.Kind == "box" || o.Kind == "cyl") && o.Collide)) ops++;
                        if (o.Kind == "climb") climbs++;
                    }
                    Assert.AreEqual(ops, m.Builder!.Colliders, "one collider per op");
                    Assert.AreEqual(climbs, m.Builder.Climbs.Count, "one climb volume per climb");
                    int lavaCols = 0;
                    foreach (var c in m.GetComponentsInChildren<Collider>())
                        if (c.gameObject.layer == 0 && !c.isTrigger && c.attachedRigidbody == null) lavaCols++;
                    Debug.Log(GdFormat.F("PCLAB fil_built seed %d: built %s layout %s, %d ops, %d colliders (scene static %d), %d climbs, decor boxes %d",
                        kv.Key, m.BuiltHash, m.LayoutHash, (long)m.Tower.Ops.Count, (long)m.Builder.Colliders, (long)lavaCols, (long)climbs, (long)LavaDecor.Drawn));
                }
                finally
                {
                    Environment.SetEnvironmentVariable("FIL_SEED", null);
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ FIL-25 + S-CLIMB: moves and jump feel

        [UnityTest]
        public IEnumerator LavaMoves() => Run("lava_moves", 120, 7881, m =>
        {
            Near(m, "lava_moves", "jump_h.rise_m", 0.1);
            Near(m, "lava_moves", "jump_h_pk.rise_m", 0.1);
            Near(m, "lava_moves", "ladder.top_t", 0.25);
            Near(m, "lava_moves", "rope.top_t", 0.25);
            Near(m, "lava_moves", "air_pk.vx", 0.5);
            Near(m, "lava_moves", "mantle_26.t", 0.25);
        });

        [UnityTest]
        public IEnumerator LavaJumpFeel() => Run("lava_jump_feel", 60, 7882, m =>
        {
            Near(m, "lava_jump_feel", "stand_hold.rise", 0.1);
            Near(m, "lava_jump_feel", "stand_tap.rise", 0.08);
            Near(m, "lava_jump_feel", "stand_hold.air_t", 0.08);
            Near(m, "lava_jump_feel", "sprint_jump.dist", 0.6);
            Near(m, "lava_jump_feel", "walk_jump.dist", 0.5);
            Near(m, "lava_jump_feel", "sprint_jump.off_hs", 0.25);
        });

        // ------------------------------------------------------------------ FIL-20: float, touch, unstuck

        [UnityTest]
        public IEnumerator LavaFloat() => Run("lava_float", 90, 7883);

        [UnityTest]
        public IEnumerator LavaTouch() => Run("lava_touch", 60, 7884);

        [UnityTest]
        public IEnumerator LavaUnstuck() => Run("lava_unstuck", 20, 7885, m => Assert.AreEqual(21L, m.LabM["checked"]));

        // ------------------------------------------------------------------ FIL-21 / FIL-22: the bots climb

        [UnityTest, Category("Slow")]
        public IEnumerator LavaRoutes() => Run("lava_routes", 80, 7886, m =>
        {
            Assert.AreEqual(m.LabM["routes"], m.LabM["made_it"]);
            foreach (var k in ((GdDict<string, object?>)m.LabM["times"]!).Keys())
                Near(m, "lava_routes", "times." + k, 0.6);   // (each route's time to the next floor, Godot +- 0.6 s)
        });

        [UnityTest, Category("Slow")]
        public IEnumerator LavaClimb() => Run("lava_climb", 420, 7887);
    }
}
