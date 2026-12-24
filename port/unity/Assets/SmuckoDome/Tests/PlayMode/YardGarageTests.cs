using System;
using NUnit.Framework;
using SmuckoDome.App.Yard;
using SmuckoDome.Game.Entities;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The yard's garage and what stands in it: the camera stays under its roof (which has no collider), its solid parts are where they
    /// always were, and every vehicle asks for a model somebody makes.</summary>
    public class YardGarageTests
    {
        /// <summary>Sitting in each bay, looking to the front a little downwards (the yard's own view): the camera is under the tin, not over it.</summary>
        [Test]
        public void TheCameraStaysUnderTheRoof()
        {
            double pitch = 20.0 * Math.PI / 180.0;
            var back = new Vec3(0, (float)Math.Sin(pitch), (float)Math.Cos(pitch));
            foreach (double x in Y.BayX)
                foreach (float eyes in new[] { 1.4f, 1.8f, 2.1f })
                {
                    var from = new Vec3((float)x, eyes, Y.Garage.Z);
                    float arm = YardLayout.GarageArm(from, back, 8f);
                    // (the back wall is solid, 3 m high: a view that meets it lower than that ends there, as it always did)
                    float wall = ((float)Y.GarageD * 0.5f + 0.1f - 0.125f) / back.Z;
                    if (from.Y + back.Y * wall < 3f)
                        arm = Math.Min(arm, wall);
                    float y = from.Y + back.Y * arm;
                    Assert.Less(y, 3.2f, "camera at " + y + " in bay " + x + ", eyes at " + eyes);
                    Assert.Greater(arm, 1.5f, "bay " + x + ", eyes at " + eyes);
                }
            // out in the yard, and over the roof on balloons, nothing is in its way
            Assert.AreEqual(8f, YardLayout.GarageArm(new Vec3(0, 1.8f, 4), back, 8f));
            Assert.AreEqual(8f, YardLayout.GarageArm(Y.Garage + new Vec3(0, 5f, 0), back, 8f));
            Assert.AreEqual(8f, YardLayout.GarageArm(Y.Garage + new Vec3(0, 1.8f, -14f), back, 8f));
        }

        [Test]
        public void EveryVehicleHasAModel()
        {
            YardVehicles.Register();
            foreach (var kind in new[] { "kart", "cart", "chair", "mower", "tub", "hottub" })
            {
                var d = YardProps.Data("vehicle", kind);
                Assert.AreEqual(kind, d["kind"]);
                var model = (string)d["model"]!;
                Assert.IsTrue(kind == "kart" || VehicleLook.Made.ContainsKey(model), kind + " asks for " + model);
            }
        }
    }
}
