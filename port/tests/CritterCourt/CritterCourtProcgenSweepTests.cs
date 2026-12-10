// The cc_procgen lab (games/critter_court/game.gd:4204-4320 _lab_procgen, port/PHASE4.md P4-CC-23) as a dotnet test:
// procgen.gd's court constants agree with game.gd's (CritterCourtProcgen vs CourtRules), the validator rejects three
// bad sets, seeds 1..200 x 3 courts x rounds 1-3 are valid, mirrored and deterministic, at most 2% fall back to the
// classic set, at least 90% are distinct, and seed 0 is the classic set.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.CritterCourt;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using G = SmuckoDome.Core.CritterCourt.CritterCourtProcgen;
using R = SmuckoDome.Core.Modes.CritterCourt.CourtRules;

namespace SmuckoDome.Core.Tests.CritterCourt
{
    public class CritterCourtProcgenSweepTests
    {
        const int Seeds = 200;

        /// <summary>The items as layout_hash sees them in the lab (an Array of {"k", "x", "z", "yaw"} dictionaries).</summary>
        static string Hash(IEnumerable<CcItem> items) => Seeded.LayoutHash(items.Select(i => (object)new Dictionary<string, object>
            { ["k"] = i.K, ["x"] = i.X, ["z"] = i.Z, ["yaw"] = i.Yaw }).ToList());

        static bool Same(List<CcItem> a, List<CcItem> b)
            => a.Count == b.Count && a.Zip(b).All(p => p.First.K == p.Second.K && p.First.X == p.Second.X && p.First.Z == p.Second.Z
                && p.First.Yaw == p.Second.Yaw);

        [Test]
        public void ConstantsMatchTheRules()
        {
            for (int i = 0; i < 3; i++)
            {
                var a = G.Sizes[i];
                var b = R.SizeOf(i);
                Assert.That(new[] { a.Hx, a.Hz, a.Gold, a.PenR }, Is.EqualTo(new[] { b.Hx, b.Hz, b.Gold, b.PenR }),
                    $"procgen.gd SIZES[{i}] differs from game.gd");
            }
            Assert.That(G.EdgeZ, Is.EqualTo(R.EdgeZ));
            Assert.That(G.GoldX, Is.EqualTo(R.GoldX));
            Assert.That(G.Pen, Is.EqualTo(R.Pen));
            Assert.That(G.MudR, Is.EqualTo(R.MudR));
        }

        [Test]
        public void ValidatorRejectsBadSets()
        {
            var g2 = G.Geom(2);
            var onSpawn = G.Mirrored(G.Classic(g2).Take(3).Append(new CcItem("crate", -8.25, g2.Cz, 0.0)).ToList());
            var wall = G.Mirrored(new[] { -10.0, -8.0, -6.0, -4.0 }.Select(z => new CcItem("bush", -12.0, z, System.Math.PI * 0.5)).ToList());
            var lop = G.Classic(g2);
            lop[5] = new CcItem("chair", 9.0, g2.Cz, System.Math.PI * 0.5);
            foreach (var (set, why) in new[] { (onSpawn, "spawn"), (wall, "lane"), (lop, "symmetry") })
            {
                string v = G.Check(set, 2, out _);
                Assert.That(v.StartsWith(why), Is.True, $"the validator let a bad set through ({why}): '{v}'");
            }
        }

        [Test]
        public void SeedZeroIsTheClassicSet() => Assert.That(Same(G.Generate(0, 1, 2).Items, G.Classic(G.Geom(2))), Is.True);

        [Test]
        public void Sweep()
        {
            int sets = 0, falls = 0;
            var nondet = new List<long>();
            var bad = new List<string>();
            var hashes = new HashSet<string>();
            for (long sd = 1; sd <= Seeds; sd++)
            {
                for (int i = 0; i < 3; i++)
                {
                    foreach (int r in new[] { 1, 2, 3 })
                    {
                        var g = G.Generate(sd, r, i);
                        if (r == 1 && Hash(g.Items) != Hash(G.Generate(sd, r, i).Items))
                            nondet.Add(sd);
                        sets++;
                        if (g.Fallback)
                        {
                            falls++;
                            continue;
                        }
                        string v = G.Check(g.Items, i, out _);
                        if (v != "")
                            bad.Add($"{sd}/{i}/{r} {v}");
                        int half = g.Items.Count / 2;
                        for (int h = 0; h < half; h++)
                        {
                            var a = g.Items[h];
                            var m = g.Items[half + h];
                            if (m.X != -a.X || m.Z != a.Z || m.K != a.K || m.Yaw != -a.Yaw)
                            {
                                bad.Add($"{sd}/{i}/{r} not mirrored");
                                break;
                            }
                        }
                        hashes.Add(Hash(g.Items));
                    }
                }
            }
            Assert.That(nondet, Is.Empty, "nondeterministic seeds");
            Assert.That(bad, Is.Empty, "invalid sets");
            Assert.That(falls, Is.LessThanOrEqualTo(sets / 50), $"{falls} fallbacks to the classic set (max 2%)");
            Assert.That(hashes.Count, Is.GreaterThanOrEqualTo((sets - falls) * 9 / 10), $"only {hashes.Count} distinct sets");
        }
    }
}
