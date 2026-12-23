using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>PARKING GARAGE for the other games.</summary>
    public static partial class ParkingGarage
    {
        /// <summary>The deck round a field hx by hz: pillars and cars outside it, the ceiling, strip lights, the parapet, the town.</summary>
        static void Deck(SetStage s, float hx, float hz, float y)
        {
            s.Floor("set/concrete", 4f, Conc * 1.7f, y, 42f);
            for (float px = -32.4f; px <= 33f; px += 10.8f)
                for (float pz = -32.4f; pz <= 33f; pz += 10.8f)
                    if (Mathf.Abs(px) > hx + 1f || Mathf.Abs(pz) > hz + 1f)
                        Pillar(s, new Vector3(px, y, pz), Roof - y);
            s.Ring(Vector3.up * y, hx + 9f, hz + 9f, 2.7f, (p, yaw, i) =>
            {
                var q = Quaternion.Euler(0, yaw, 0);
                s.Line("white paint", Paint * 0.85f, p + q * new Vector3(-1.35f, 0.012f, -2.6f), p + q * new Vector3(-1.35f, 0.012f, 2.6f), 0.11f);
                if (s.Rng.Next(100) < 55)
                    Car(s, p, yaw + s.Rng.Next(2) * 180f, s.Rng.Next(4) == 0);
            });
            var ceil = new SetMesh();
            ceil.Quad(new Vector3(-40, Roof + 0.3f, -40), new Vector3(40, Roof + 0.3f, -40), new Vector3(40, Roof + 0.3f, 40), new Vector3(-40, Roof + 0.3f, 40), Vector3.down, Color.white, Vector2.zero, new Vector2(20, 20));
            ceil.Done(s.Root, "set ceiling", Dress.Surface("set/concrete") is Material cm ? Tinted(cm, Conc * 1.3f) : Mats.Shared(Conc * 0.4f), false);
            for (float z = -27f; z <= 27f; z += 9f)
                for (float x = -27f; x <= 27f; x += 9f)
                    StripLight(s, new Vector3(x, Roof - 0.3f, z), 4.2f, true, false);
            s.Solid.M = Matrix4x4.identity;
            foreach (float e in new[] { -1f, 1f })
            {
                s.Solid.Box(new Vector3(0, y + 0.55f, e * 39.6f), new Vector3(80f, 1.1f, 0.4f), Conc * 0.7f, 0.05f);
                s.Solid.Box(new Vector3(e * 39.6f, y + 0.55f, 0), new Vector3(0.4f, 1.1f, 80f), Conc * 0.7f, 0.05f);
            }
            for (int i = 0; i < 10; i++)
                s.Puddle(new Vector3((s.Rng.Next(2) * 2 - 1) * s.Rand(hx + 2f, hx + 6f), y + 0.012f, s.Rand(-hz - 6f, hz + 6f)), s.Rand(1.5f, 3.5f));
            s.Town(70f, 140f, 50, -22f, 26f, 58f, new Color(1.1f, 1.12f, 1.3f));
        }

        public static void FuseBox(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.93f, 0.88f, 0.78f)))   // (the room's walls)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/concrete", 3f, new Color(1.5f, 1.48f, 1.42f));
                var (len, h, d) = s.Along(b);
                s.Solid.Box(new Vector3(0, 0.55f, 0), new Vector3(len + 0.02f, 0.16f, d + 0.03f), Yellow * 0.85f, 0.01f);
            }
            s.Common(new SetStage.Style { Ground = "set/concrete", Tile = 4f, Tint = Conc * 1.7f, Wall = Walls.Barrier });
            Deck(s, 9f, 9f, -0.04f);
        }
    }
}
