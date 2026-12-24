using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The shared "poof" is a few chips, never the packs' smoke cloud again.</summary>
    public class FxGritTests
    {
        [Test]
        public void ThePoofIsChipsAndNoSmoke()
        {
            SmuckoDome.Game.UI.UserSettings.UseMemory();
            SmuckoDome.Game.UI.UserSettings.SetVideo("reduce_flashing", "1");   // (chips are the calm look; the normal one has the pack's puff)
            foreach (var mode in new[] { "", "yard_sale", "deadline", "bucket_brigade" })
                Assert.AreEqual(FxGrit.Name, FxTable.Row("poof", mode)!.Value.Fx, mode);
            foreach (var r in FxTable.Rows)
                Assert.AreNotEqual("smoke_puff", r.Value.Fx, r.Key);
            var g = FxGrit.Throw(Vector3.zero, 5f, null);
            var ps = g.GetComponent<ParticleSystem>();
            ps.Simulate(0.15f, true, true);
            Assert.That(ps.particleCount, Is.InRange(1, 24));
            Assert.AreEqual(ParticleSystemRenderMode.Mesh, g.GetComponent<ParticleSystemRenderer>().renderMode);
            Object.DestroyImmediate(g);
            SmuckoDome.Game.UI.UserSettings.UseMemory();
        }
    }
}
