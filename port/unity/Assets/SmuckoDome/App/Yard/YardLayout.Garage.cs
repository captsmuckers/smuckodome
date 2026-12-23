using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's garage and the kart track in front of it.</summary>
    public static partial class YardLayout
    {
        /// <summary>yard.gd:97-129 _garage: the walls and the tyre island are the colliders they always were; what they look like is
        /// <see cref="YardGarage"/>, and the vehicles' models are <see cref="YardVehicles"/>. (The roof never had a collider.)</summary>
        static void Garage(Transform t)
        {
            YardVehicles.Register();
            var g = Y.Garage;
            float gw = (float)Y.GarageW, gd = (float)Y.GarageD;
            float hw = gw * 0.5f, hd = gd * 0.5f;
            World.Collider(t, new Vec3(gw + 0.4f, 3.0f, 0.25f), g + new Vec3(0, 1.5f, hd + 0.1f));
            for (int s = -1; s <= 1; s += 2)
                World.Collider(t, new Vec3(0.25f, 3.0f, gd), g + new Vec3(s * (hw + 0.1f), 1.5f, 0));
            var tr = Y.Track;
            var isl = Y.Island;
            World.Collider(t, new Vec3(isl.X, isl.Y, isl.Z), tr + new Vec3(0, isl.Y * 0.5f, 0));
            if (!World.Draws)
                return;
            var house = Holder(t, "garage", g);
            YardGarage.Slab(house, "garage slab", 0.04f, -hw - 0.35f, -hd - 0.35f, hw + 0.35f, hd + 0.35f, new Color(2.9f, 2.95f, 3.0f), 0.0f, 4f);
            YardGarage.Building(house);
            YardGarage.Track(Holder(t, "track", tr), Y.TrackSize.X * 0.5f, Y.TrackSize.Y * 0.5f, isl.X * 0.5f, isl.Z * 0.5f);
        }

        static Transform Holder(Transform t, string name, Vec3 at)
        {
            var h = new GameObject(name).transform;
            h.SetParent(t, false);
            h.localPosition = at.ToUnity();
            return h;
        }

        /// <summary>LobbyMode.CamArm: the garage's roof is in the camera's way though it's in nobody else's.</summary>
        public static float GarageArm(Vec3 from, Vec3 dir, float len)
            => YardGarage.UnderRoof((from - Y.Garage).ToUnity(), dir.ToUnity(), len);
    }
}
