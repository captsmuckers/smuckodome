using UnityEngine;
using static SmuckoDome.Modes.TowerWars.RatMesh;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>The MECHANIC's, the COOK's and the RIOT SQUAD's rigs (RatRigs.cs has the rest and says how they are made).</summary>
    public static partial class RatRigs
    {
        // ================================================================== THE MECHANIC: orange, black, oil

        static void Mechanic(RigLook l, RatMesh b, RatMesh h, int slot, int lv)
        {
            switch (slot)
            {
                case 0:   // NAIL GUN on a tool box
                    l.Shot = RatShot.Nail; l.Kick = 0.06f;
                    b.Box(V(0, 0.2f, -0.04f), V(0.8f, 0.4f, 0.54f), Orange, 0.04f); b.Box(V(0, 0.42f, -0.04f), V(0.84f, 0.07f, 0.58f), Black, 0.02f);
                    for (int i = 0; i < 2; i++) b.Box(V(0, 0.12f + i * 0.16f, 0.235f), V(0.66f, 0.11f, 0.02f), Mix(Orange, Color.black, 0.35f), 0f);
                    b.Up(0, 0.44f, 0, 0.6f, 0.1f, 0.08f, Iron, 8);
                    l.Pivot = V(0, 0.76f, 0); l.Muzzle = V(0, 0.02f, 0.72f);
                    if (lv == 4)   // RIVET GUN: one fat steel barrel
                    {
                        l.Kick = 0.18f; h.Gloss = 0.6f;
                        h.Cyl(V(0, 0, -0.45f), V(0, 0, 0.1f), 0.24f, 0.24f, Orange, 12, Black); h.Cyl(V(0, 0, 0.1f), V(0, 0, 0.6f), 0.17f, 0.15f, Steel, 12); h.Cyl(V(0, 0, 0.55f), V(0, 0, 0.75f), 0.22f, 0.22f, Iron, 12, Black);
                        h.Cyl(V(0, 0.26f, -0.35f), V(0, 0.26f, 0.3f), 0.08f, 0.08f, Chrome, 8);
                        return;
                    }
                    if (lv == 5)   // NAIL GATLING
                    {
                        l.Kick = 0.03f;
                        h.Cyl(V(0, 0, -0.35f), V(0, 0, 0.05f), 0.25f, 0.25f, Orange, 12, Black); h.Up(0.32f, -0.12f, -0.15f, 0.28f, 0.2f, 0.2f, Black, 12, Chrome);
                        h.Gloss = 0.6f; h.Turn(Vector3.zero); h.Still();
                        for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; h.Cyl(V(Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.15f, 0.05f), V(Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.15f, 0.72f), 0.04f, 0.04f, Chrome, 6, Black); }
                        foreach (float z in new[] { 0.25f, 0.6f }) h.Cyl(V(0, 0, z), V(0, 0, z + 0.06f), 0.21f, 0.21f, Black, 12);
                        return;
                    }
                    h.Box(V(0, 0.05f, 0), V(0.22f, 0.24f, 0.62f), Orange, 0.05f); h.Box(V(0, -0.02f, -0.3f), V(0.16f, 0.36f, 0.16f), Black, 0.03f, Q(18f, 0, 0));
                    foreach (int s in lv >= 3 ? new[] { -1, 1 } : new[] { 0 }) h.Cyl(V(s * 0.07f, 0.02f, 0.3f), V(s * 0.07f, 0.02f, 0.62f + 0.04f * lv), 0.055f, 0.045f, Chrome, 8, Black);
                    h.Box(V(0, -0.16f, 0.16f), V(0.09f, 0.3f, 0.16f), Steel, 0.02f, Q(-25f, 0, 0));
                    if (lv >= 2) h.Cyl(V(0.2f, 0.05f, -0.1f), V(0.32f, 0.05f, -0.1f), 0.17f, 0.17f, Black, 12, Chrome);
                    if (lv >= 3) h.Cyl(V(-0.2f, 0.05f, -0.1f), V(-0.32f, 0.05f, -0.1f), 0.17f, 0.17f, Black, 12, Chrome);
                    return;

                case 1:   // JUMPER CABLES: a battery and two raised clamps, a spark between
                    l.Shot = RatShot.Arc; l.Muzzle = V(0, 1.1f, 0);
                    void Battery(float x, float y, float z, float s) { b.Box(V(x, y + 0.17f * s, z), V(0.5f, 0.34f, 0.34f) * s, Black, 0.03f, null, Orange); b.Up(x - 0.15f * s, y + 0.34f * s, z, y + 0.42f * s, 0.05f * s, 0.05f * s, Red, 7); b.Up(x + 0.15f * s, y + 0.34f * s, z, y + 0.42f * s, 0.05f * s, 0.05f * s, Steel, 7); }
                    if (lv == 4)   // BATTERY BANK
                    {
                        for (int i = 0; i < 6; i++) Battery((i % 2 - 0.5f) * 0.5f, i / 2 * 0.4f, -0.05f, 0.95f);
                        foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.52f, 0.62f, -0.05f), V(0.05f, 1.24f, 0.4f), Orange, 0.01f);
                        b.Tube(new[] { V(-0.35f, 0.4f, 0.12f), V(-0.4f, 0.6f, 0.34f), V(-0.35f, 0.82f, 0.12f) }, 0.04f, 0.04f, Red); b.Tube(new[] { V(0.35f, 0.4f, 0.12f), V(0.4f, 0.6f, 0.34f), V(0.35f, 0.82f, 0.12f) }, 0.04f, 0.04f, Black);
                        l.Muzzle = V(0, 1.4f, 0);
                        b.Sway(V(0, 1.4f, 0), 0.6f, 0, 1f); Bolt(b, V(-0.38f, 1.28f, -0.05f), V(0.38f, 1.28f, -0.05f), 0.035f, Spark, 6); Bolt(b, V(-0.38f, 1.28f, 0), V(0.1f, 1.62f, 0), 0.025f, Spark, 4); b.Still();
                        return;
                    }
                    if (lv == 5)   // TESLA COIL
                    {
                        b.Up(0, 0, 0, 0.18f, 0.42f, 0.36f, Black, 14, Orange);
                        b.Up(0, 0.18f, 0, 1.15f, 0.16f, 0.13f, Copper, 12); for (int i = 0; i < 7; i++) b.Ring(V(0, 0.25f + i * 0.13f, 0), Vector3.up, 0.16f, 0.025f, Orange, 12, 4);
                        b.Gloss = 0.8f; b.Ring(V(0, 1.28f, 0), Vector3.up, 0.27f, 0.12f, Chrome, 18, 8); b.Ball(V(0, 1.34f, 0), 0.13f, Spark, 9);
                        b.Turn(Vector3.zero, 0.25f); for (int i = 0; i < 3; i++) { float a = i * 2.1f; Bolt(b, V(Mathf.Cos(a) * 0.35f, 1.3f, Mathf.Sin(a) * 0.35f), V(Mathf.Cos(a + 0.4f) * 0.6f, 0.75f + i * 0.2f, Mathf.Sin(a + 0.4f) * 0.6f), 0.025f, Spark, 4); } b.Still();
                        l.Muzzle = V(0, 1.4f, 0);
                        return;
                    }
                    Battery(0, 0, -0.08f, 1.15f); if (lv >= 2) Battery(-0.05f, 0, 0.32f, 0.7f);
                    foreach (int s in new[] { -1, 1 })
                    {
                        var c = s < 0 ? Red : C(0.16f, 0.16f, 0.18f);
                        float t = 0.72f + 0.1f * lv;
                        b.Tube(new[] { V(s * 0.17f, 0.46f, -0.08f), V(s * 0.36f, 0.6f, -0.08f), V(s * 0.3f, t, -0.08f) }, 0.045f, 0.045f, c);
                        b.Box(V(s * 0.26f, t + 0.08f, -0.08f), V(0.11f, 0.3f, 0.13f), c, 0.03f, Q(0, 0, s * 28f)); b.Box(V(s * 0.17f, t + 0.22f, -0.08f), V(0.05f, 0.16f, 0.1f), Copper, 0.01f, Q(0, 0, s * 40f));
                        if (lv >= 3) { b.Tube(new[] { V(s * 0.17f, 0.46f, -0.2f), V(s * 0.44f, 0.55f, -0.3f), V(s * 0.38f, t - 0.15f, -0.34f) }, 0.045f, 0.045f, c); b.Box(V(s * 0.34f, t - 0.05f, -0.34f), V(0.11f, 0.28f, 0.13f), c, 0.03f, Q(0, 0, s * 28f)); }
                    }
                    l.Muzzle = V(0, 0.95f + 0.1f * lv, -0.08f);
                    b.Ball(V(0, 0.94f + 0.1f * lv, -0.08f), 0.075f + 0.015f * lv, Spark, 7);
                    b.Sway(V(0, 1f, -0.08f), 0.8f, 0, 1f); Bolt(b, V(-0.13f, 0.95f + 0.1f * lv, -0.08f), V(0.13f, 0.95f + 0.1f * lv, -0.08f), 0.025f, Spark, 4); b.Still();
                    return;

                case 2:   // PAINT SPRAYER: an open can of pink and a spray gun
                    l.Shot = RatShot.Paint; l.Kick = 0.05f;
                    var paint = C(1f, 0.2f, 0.55f, 0.25f); var teal = C(0.1f, 0.8f, 0.75f, 0.25f);
                    if (lv == 4)   // SPRAY BOOTH: an arch of nozzles
                    {
                        foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.46f, 0.6f, 0), V(0.12f, 1.2f, 0.4f), Orange, 0.03f);
                        b.Box(V(0, 1.22f, 0), V(1.06f, 0.14f, 0.44f), Black, 0.03f);
                        var cs = new[] { paint, teal, C(1f, 0.85f, 0.1f, 0.25f), Purple };
                        for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * 0.22f; b.Up(x, 1.29f, 0, 1.5f, 0.09f, 0.09f, cs[i], 9, White); b.Cyl(V(x, 1.15f, 0), V(x, 0.95f, 0), 0.03f, 0.09f, Steel, 7, cs[i]); b.Lathe(V(x * 1.1f, 0, (i % 2 - 0.5f) * 0.3f), new[] { (0.19f, 0.02f, cs[i]), (0.15f, 0.045f, cs[i]), (0f, 0.05f, cs[i]) }, 9); }
                        l.Muzzle = V(0, 1f, 0.2f);
                        return;
                    }
                    if (lv == 5)   // SANDBLASTER
                    {
                        b.Lathe(V(0, 0, -0.1f), new[] { (0.12f, 0.18f, Orange), (0.38f, 0.6f, Orange), (0.38f, 0.8f, Black), (0.34f, 0.8f, Black), (0.3f, 0.75f, Pale), (0f, 0.9f, Pale) }, 12);
                        foreach (var p in new[] { V(-0.3f, 0, -0.35f), V(0.3f, 0, -0.35f), V(-0.3f, 0, 0.15f), V(0.3f, 0, 0.15f) }) b.Cyl(p, V(p.x * 0.9f, 0.6f, p.z * 0.6f - 0.05f), 0.04f, 0.04f, Iron, 6);
                        l.Pivot = V(0, 0.34f, 0.2f); l.Muzzle = V(0, 0, 0.5f); l.Kick = 0.08f; l.Shot = RatShot.Shrapnel;
                        h.Cyl(V(0, 0, -0.2f), V(0, 0, 0.3f), 0.1f, 0.1f, Black, 10); h.Cyl(V(0, 0, 0.3f), V(0, 0, 0.5f), 0.13f, 0.18f, Chrome, 10, Pale);
                        return;
                    }
                    float cr = 0.25f + 0.02f * lv;
                    foreach (int s in lv >= 3 ? new[] { -1, 1 } : new[] { 0 })
                    {
                        var c = s == 1 ? teal : paint;
                        b.Gloss = 0.6f;
                        b.Lathe(V(s * 0.24f, 0, -0.12f), new[] { (cr, 0f, Chrome), (cr, 0.12f, Chrome), (cr, 0.3f, c), (cr, 0.46f, Chrome), (cr * 0.9f, 0.46f, Chrome), (cr * 0.86f, 0.42f, c), (0f, 0.42f, c) }, 13);
                        b.Lathe(V(s * 0.24f + 0.2f, 0, 0.24f), new[] { (0.2f, 0.01f, c), (0.16f, 0.03f, c), (0f, 0.035f, c) }, 9); b.Gloss = 0.25f;
                    }
                    b.Up(0, 0, 0.12f, 0.6f, 0.05f, 0.05f, Iron, 6);
                    l.Pivot = V(0, 0.72f, 0.05f); l.Muzzle = V(0, 0.05f, 0.5f);
                    h.Box(V(0, 0.05f, 0.02f), V(0.13f, 0.17f, 0.46f), Orange, 0.04f); h.Box(V(0, -0.1f, -0.14f), V(0.1f, 0.26f, 0.13f), Black, 0.03f, Q(16f, 0, 0)); h.Cyl(V(0, 0.05f, 0.24f), V(0, 0.05f, 0.42f), 0.05f, 0.1f + 0.015f * lv, Chrome, 9, paint);
                    h.Lathe(V(0, 0.13f, 0.04f), new[] { (0.05f, 0f, Steel), (0.14f, 0.07f, paint), (0.14f, 0.24f, paint), (0.11f, 0.28f, Black), (0f, 0.28f, Black) }, 10);
                    return;

                case 3:   // OIL SLICK: a drum on its side, black shine all round
                    l.Shot = RatShot.None; l.Muzzle = V(0, 0.3f, 0);
                    var oil = C(0.03f, 0.03f, 0.045f);
                    if (lv == 5)   // TAR PIT
                    {
                        b.Gloss = 0.3f;
                        for (int i = 0; i < 10; i++) { float a = i * 0.628f; b.Box(V(Mathf.Cos(a) * 0.5f, 0.09f, Mathf.Sin(a) * 0.5f), V(0.26f, 0.2f, 0.2f), i % 2 == 0 ? Orange : Black, 0.05f, Q(0, -a * 57.3f + 90f, 0)); }
                        Pool(b, 0.44f, 0.12f, oil);
                        b.Gloss = 1f; for (int i = 0; i < 5; i++) { b.Bob(0.05f, i * 1.7f, 0.6f); b.Ball(V(Mathf.Cos(i * 2.2f) * 0.22f, 0.12f, Mathf.Sin(i * 2.2f) * 0.22f), 0.08f + 0.03f * (i % 3), oil, 8); }
                        b.Still(); b.Cyl(V(0.1f, 0.1f, -0.05f), V(0.24f, 0.44f, -0.12f), 0.035f, 0.03f, Bone, 6); b.Ball(V(0.25f, 0.46f, -0.12f), 0.06f, Bone, 6);
                        return;
                    }
                    Pool(b, 0.44f + 0.03f * lv, 0.05f, oil);
                    b.Lathe(V(0, 0, 0), new[] { (0.3f, 0.055f, C(0.25f, 0.1f, 0.35f)), (0.22f, 0.066f, C(0.08f, 0.3f, 0.35f)), (0.12f, 0.07f, oil), (0f, 0.07f, oil) }, 12);
                    if (lv == 4)   // GREASE FIRE
                    {
                        for (int i = 0; i < 5; i++) { float a = i * 1.256f; Fire(b, V(Mathf.Cos(a) * 0.3f, 0.05f, Mathf.Sin(a) * 0.3f), 0.15f, 0.42f + 0.14f * (i % 2)); }
                        Fire(b, V(0, 0.05f, 0), 0.2f, 0.8f);
                        return;
                    }
                    foreach (int s in lv >= 3 ? new[] { -1, 1 } : new[] { 0 })
                    {
                        var was = b.M;
                        b.M = was * Matrix4x4.TRS(V(s * 0.24f, 0.21f, -0.1f), Q(82f, 25f + s * 30f, 0), Vector3.one * (lv >= 3 ? 0.85f : 0.95f + 0.05f * lv));
                        b.Gloss = 0.4f;
                        b.Lathe(V(0, -0.35f, 0), new[] { (0f, 0f, Black), (0.2f, 0f, Black), (0.21f, 0.03f, Orange), (0.2f, 0.2f, Orange), (0.22f, 0.23f, Black), (0.2f, 0.26f, Orange), (0.2f, 0.45f, Black), (0.22f, 0.48f, Orange), (0.21f, 0.66f, Orange), (0.17f, 0.66f, Black), (0.16f, 0.6f, oil), (0f, 0.6f, oil) }, 13);
                        b.M = was;
                    }
                    if (lv >= 2) { b.Box(V(-0.32f, 0.13f, 0.24f), V(0.2f, 0.26f, 0.13f), Red, 0.03f, Q(0, 30f, 0)); }
                    return;

                default:   // WORKBENCH
                    l.Shot = RatShot.None; l.Muzzle = V(0, 1f, 0);
                    void Tools(float x0, float x1, float y, float z)
                    {
                        var cs = new[] { Red, Chrome, Yellow, Chrome, Blue, Chrome };
                        for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(x0, x1, i / 5f); b.Box(V(x, y - 0.06f, z), V(0.05f, 0.2f, 0.04f), cs[i], 0f); b.Box(V(x, y + 0.08f, z), V(i % 2 == 0 ? 0.13f : 0.05f, 0.09f, 0.05f), i % 2 == 0 ? Steel : cs[i], 0f); }
                    }
                    if (lv == 4)   // TOOL WALL
                    {
                        b.Box(V(0, 0.45f, -0.05f), V(1.04f, 0.9f, 0.5f), Red, 0.05f); for (int i = 0; i < 4; i++) b.Box(V(0, 0.16f + i * 0.21f, 0.21f), V(0.92f, 0.16f, 0.03f), Mix(Red, Color.black, 0.3f), 0.01f); for (int i = 0; i < 4; i++) b.Box(V(0, 0.19f + i * 0.21f, 0.24f), V(0.4f, 0.03f, 0.03f), Chrome, 0f);
                        b.Box(V(0, 1.22f, -0.22f), V(1.1f, 0.66f, 0.08f), Orange, 0.02f); Tools(-0.42f, 0.42f, 1.34f, -0.15f); Tools(-0.42f, 0.42f, 1.06f, -0.15f); b.Box(V(0, 1.6f, -0.18f), V(0.7f, 0.06f, 0.12f), Lamp, 0f);
                        return;
                    }
                    if (lv == 5)   // COMPRESSOR
                    {
                        b.Gloss = 0.5f;
                        b.Cyl(V(-0.48f, 0.34f, 0), V(0.48f, 0.34f, 0), 0.26f, 0.26f, Orange, 14, Mix(Orange, Color.black, 0.2f)); foreach (int s in new[] { -1, 1 }) { b.Box(V(s * 0.3f, 0.06f, 0), V(0.08f, 0.14f, 0.5f), Black, 0.01f); b.Cyl(V(s * 0.28f, 0.34f, 0), V(s * 0.33f, 0.34f, 0), 0.275f, 0.275f, Black, 14); }
                        b.Box(V(-0.2f, 0.74f, 0), V(0.36f, 0.3f, 0.34f), Iron, 0.04f); b.Roll(V(0.17f, 0.8f, 0), 1f); b.Cyl(V(0.12f, 0.8f, 0), V(0.22f, 0.8f, 0), 0.26f, 0.26f, Black, 14, Orange); b.Box(V(0.235f, 0.8f, 0), V(0.02f, 0.44f, 0.06f), Chrome, 0f); b.Still();
                        b.Up(-0.2f, 0.88f, 0, 1.08f, 0.09f, 0.09f, Steel, 9, Lamp); b.Cyl(V(0.3f, 0.62f, 0.15f), V(0.3f, 0.72f, 0.24f), 0.1f, 0.1f, Chrome, 10, White);
                        return;
                    }
                    b.Box(V(0, 0.46f, 0.02f), V(0.96f, 0.1f, 0.58f), Pale, 0.02f); foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) b.Box(V(sx * 0.41f, 0.21f, sz * 0.22f + 0.02f), V(0.09f, 0.42f, 0.09f), Wood, 0.01f);
                    b.Box(V(0.28f, 0.59f, 0.12f), V(0.22f, 0.17f, 0.18f), Blue, 0.03f); b.Cyl(V(0.28f, 0.59f, 0.12f), V(0.28f, 0.59f, 0.32f), 0.03f, 0.03f, Chrome, 6);
                    b.Box(V(-0.2f, 0.56f, 0.08f), V(0.34f, 0.1f, 0.12f), Orange, 0.03f, Q(0, 25f, 0));
                    float bh = 0.36f + 0.1f * lv;
                    b.Box(V(0, 0.5f + bh * 0.5f, -0.28f), V(1.0f, bh, 0.06f), Orange, 0.02f); Tools(-0.38f, 0.38f, 0.52f + bh * 0.6f, -0.23f);
                    if (lv >= 2) b.Box(V(0, 0.2f, 0), V(0.62f, 0.26f, 0.42f), Red, 0.03f);
                    if (lv >= 3) { b.Box(V(0, 0.54f + bh, -0.16f), V(0.8f, 0.05f, 0.22f), Black, 0.01f); b.Box(V(0, 0.51f + bh, -0.12f), V(0.66f, 0.03f, 0.08f), Lamp, 0f); }
                    return;
            }
        }

        // ================================================================== THE COOK: steel and fire

        static void Cook(RigLook l, RatMesh b, RatMesh h, int slot, int lv)
        {
            switch (slot)
            {
                case 0:   // HOT PLATE: a crate with a burner glowing on it
                    l.Shot = RatShot.Fire; l.Muzzle = V(0, 0.6f, 0);
                    if (lv == 4)   // FLAT GRILL
                    {
                        b.Gloss = 0.6f; b.Box(V(0, 0.3f, 0), V(0.98f, 0.6f, 0.76f), Chrome, 0.04f, null, Iron); b.Box(V(0, 0.68f, -0.36f), V(0.98f, 0.24f, 0.05f), Chrome, 0.01f);
                        for (int i = 0; i < 4; i++) b.Cyl(V((i - 1.5f) * 0.2f, 0.42f, 0.38f), V((i - 1.5f) * 0.2f, 0.42f, 0.44f), 0.05f, 0.05f, Red, 8);
                        for (int i = 0; i < 6; i++) b.Up((i % 3 - 1) * 0.28f, 0.6f, (i / 3 - 0.5f) * 0.32f, 0.67f, 0.12f, 0.11f, i % 2 == 0 ? C(0.4f, 0.17f, 0.08f) : C(0.75f, 0.2f, 0.12f), 10);
                        foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.42f, 0.61f, 0.02f), V(0.05f, 0.03f, 0.6f), Hot, 0f);
                        Fire(b, V(0.28f, 0.62f, 0), 0.12f, 0.4f); Smoke(b, V(-0.2f, 0.95f, 0), 0.12f, C(0.6f, 0.6f, 0.62f));
                        return;
                    }
                    if (lv == 5)   // BLOWTORCH
                    {
                        b.Box(V(0, 0.16f, 0), V(0.7f, 0.32f, 0.6f), Wood, 0.03f); b.Up(0, 0.32f, 0, 0.44f, 0.12f, 0.1f, Iron, 10);
                        l.Pivot = V(0, 0.66f, 0); l.Muzzle = V(0, 0.05f, 0.95f); l.Kick = 0.04f;
                        h.Gloss = 0.5f; h.Cyl(V(0, 0, -0.55f), V(0, 0, 0.02f), 0.2f, 0.2f, Red, 12, Steel); h.Cyl(V(0, 0, 0.02f), V(0, 0, 0.12f), 0.2f, 0.08f, Red, 12); h.Tube(new[] { V(0, 0, 0.1f), V(0, 0.1f, 0.25f), V(0, 0.06f, 0.45f) }, 0.05f, 0.05f, Copper); h.Cyl(V(0, 0.05f, 0.42f), V(0, 0.05f, 0.6f), 0.1f, 0.12f, Chrome, 10, Black);
                        h.Cyl(V(0, 0.05f, 0.58f), V(0, 0.05f, 1.0f), 0.09f, 0.005f, C(0.25f, 0.55f, 1f, 1f), 8); h.Cyl(V(0, 0.05f, 0.6f), V(0, 0.05f, 0.82f), 0.055f, 0.005f, C(0.85f, 0.95f, 1f, 1f), 7);
                        return;
                    }
                    b.Box(V(0, 0.17f, 0), V(0.76f, 0.34f, 0.7f), Wood, 0.03f); for (int i = 0; i < 2; i++) b.Box(V(0, 0.1f + i * 0.15f, 0.36f), V(0.8f, 0.07f, 0.03f), Pale, 0f);
                    b.Gloss = 0.5f; b.Box(V(0, 0.4f, 0), V(0.72f, 0.12f, 0.64f), White, 0.04f); b.Gloss = 0.25f;
                    foreach (float x in lv == 1 ? new[] { 0f } : new[] { -0.17f, 0.17f })
                    {
                        float r = lv == 1 ? 0.22f : 0.15f;
                        b.Up(x, 0.46f, 0, 0.49f, r + 0.04f, r + 0.04f, Black, 14); b.Ring(V(x, 0.5f, 0), Vector3.up, r, 0.03f, Hot, 14, 5); b.Ring(V(x, 0.5f, 0), Vector3.up, r * 0.5f, 0.03f, Hot, 10, 5);
                        if (lv >= 2) Fire(b, V(x, 0.49f, 0), r * 0.7f, 0.12f + 0.12f * lv);
                    }
                    b.Cyl(V(0.24f, 0.4f, 0.32f), V(0.24f, 0.4f, 0.37f), 0.05f, 0.05f, Red, 8);
                    if (lv == 1) Fire(b, V(0, 0.49f, 0), 0.13f, 0.22f);
                    return;

                case 1:   // PRESSURE COOKER
                    l.Shot = RatShot.Shrapnel; l.Muzzle = V(0, 0.95f, 0);
                    if (lv == 5)   // LIQUID NITRO: a tall flask, cold rolling off it
                    {
                        l.Shot = RatShot.Ice; b.Gloss = 0.8f;
                        b.Lathe(V(0, 0, -0.05f), new[] { (0.3f, 0f, Chrome), (0.34f, 0.06f, Chrome), (0.34f, 0.3f, Blue), (0.34f, 0.42f, Chrome), (0.34f, 0.72f, Chrome), (0.15f, 0.92f, Chrome), (0.13f, 1.05f, Iron), (0f, 1.05f, Iron) }, 14); b.Gloss = 0.2f;
                        for (int i = 0; i < 5; i++) { float a = i * 1.26f; b.Sway(V(0, 0, 0), 0.4f, i, 0.4f); b.Ball(V(Mathf.Cos(a) * 0.4f, 0.09f, Mathf.Sin(a) * 0.4f), V(0.19f, 0.11f, 0.19f), C(0.85f, 0.95f, 1f, 0.45f), 7); } b.Still();
                        l.Pivot = V(0, 1.14f, -0.05f); l.Muzzle = V(0, 0, 0.55f); h.Ball(V(0, 0, 0), 0.12f, Steel); h.Cyl(V(0, 0, 0), V(0, 0, 0.36f), 0.06f, 0.06f, Steel, 8); h.Cyl(V(0, 0, 0.34f), V(0, 0, 0.55f), 0.07f, 0.17f, Blue, 10, Frost);
                        return;
                    }
                    float pr = lv == 4 ? 0.4f : 0.29f + 0.03f * lv, pt = lv == 4 ? 0.5f : 0.36f + 0.05f * lv;
                    b.Gloss = 0.85f; b.Up(0, 0, 0, 0.12f, pr * 0.9f, pr * 0.8f, Iron, 12, Hot);
                    b.Lathe(V(0, 0.12f, 0), new[] { (pr * 0.94f, 0f, Chrome), (pr, 0.05f, Chrome), (pr, pt, Chrome), (pr * 1.08f, pt + 0.01f, Black), (pr * 1.08f, pt + 0.06f, Black), (pr * 0.96f, pt + 0.09f, Chrome), (pr * 0.45f, pt + 0.2f, Chrome), (0f, pt + 0.22f, Chrome) }, 16); b.Gloss = 0.25f;
                    foreach (int s in new[] { -1, 1 }) b.Box(V(s * (pr + 0.11f), 0.12f + pt * 0.72f, 0), V(0.18f, 0.08f, 0.16f), Black, 0.03f);
                    if (lv == 4)   // SHRAPNEL POT: cutlery in the lid
                    {
                        for (int i = 0; i < 9; i++) { float a = i * 0.7f; var d = V(Mathf.Cos(a), 0.7f, Mathf.Sin(a)).normalized; b.Cyl(V(d.x * 0.24f, 0.7f, d.z * 0.24f), V(d.x * 0.55f, 0.75f + d.y * 0.42f, d.z * 0.55f), 0.055f, 0.002f, i % 3 == 0 ? Red : Chrome, 4); }
                        b.Box(V(0, 0.88f, 0), V(0.22f, 0.1f, 0.22f), Red, 0.03f); return;
                    }
                    b.Up(0, 0.12f + pt + 0.18f, 0, 0.12f + pt + 0.34f, 0.07f, 0.055f, Red, 9); b.Bob(0.04f, 0, 1f); b.Ball(V(0, 0.12f + pt + 0.42f, 0), 0.09f + 0.02f * lv, C(0.9f, 0.93f, 0.97f, 0.4f), 7); b.Ball(V(0.08f, 0.12f + pt + 0.55f, 0), 0.06f + 0.02f * lv, C(0.9f, 0.93f, 0.97f, 0.4f), 7); b.Still();
                    if (lv >= 2) b.Cyl(V(0, 0.12f + pt * 0.5f, pr * 0.95f), V(0, 0.12f + pt * 0.5f, pr + 0.06f), 0.1f, 0.1f, Red, 12, White);
                    if (lv >= 3) for (int i = 0; i < 6; i++) { float a = i * 1.047f + 0.5f; b.Up(Mathf.Cos(a) * pr, 0.12f + pt - 0.04f, Mathf.Sin(a) * pr, 0.12f + pt + 0.14f, 0.045f, 0.035f, Red, 6); }
                    return;

                case 2:   // DEEP FRYER
                    l.Shot = RatShot.Oil; l.Muzzle = V(0, 0.75f, 0.1f);
                    var fat = C(1f, 0.62f, 0.08f, 0.55f);
                    if (lv == 4)   // GHOST PEPPER: one, enormous
                    {
                        b.Up(0, 0, 0, 0.28f, 0.42f, 0.38f, Steel, 12, fat); b.Gloss = 0.9f;
                        var pep = C(0.95f, 0.06f, 0.02f, 0.25f);
                        b.M *= Matrix4x4.TRS(V(0, 0.2f, 0), Q(0, 0, 0), Vector3.one);
                        b.Lathe(V(0, 0, 0), new[] { (0.03f, 0f, pep), (0.2f, 0.16f, pep), (0.31f, 0.5f, pep), (0.33f, 0.75f, pep), (0.24f, 0.95f, pep), (0.1f, 1.0f, C(0.2f, 0.6f, 0.1f)), (0.05f, 1.02f, C(0.2f, 0.6f, 0.1f)), (0.04f, 1.2f, C(0.2f, 0.6f, 0.1f)), (0f, 1.22f, C(0.2f, 0.6f, 0.1f)) }, 10);
                        for (int i = 0; i < 5; i++) { float a = i * 1.256f; b.Box(V(Mathf.Cos(a) * 0.17f, 0.96f, Mathf.Sin(a) * 0.17f), V(0.2f, 0.04f, 0.1f), C(0.25f, 0.65f, 0.12f), 0.01f, Q(0, -a * 57.3f, -28f)); }
                        Fire(b, V(0.34f, 0.05f, 0.15f), 0.11f, 0.34f); Fire(b, V(-0.32f, 0.05f, -0.15f), 0.11f, 0.4f);
                        return;
                    }
                    if (lv == 5)   // FLAMBE
                    {
                        b.Up(0, 0, 0, 0.3f, 0.3f, 0.24f, Steel, 12); b.Gloss = 0.7f; b.Lathe(V(0, 0.3f, 0), new[] { (0.34f, 0f, Copper), (0.5f, 0.16f, Copper), (0.46f, 0.16f, Copper), (0.34f, 0.06f, Hot), (0f, 0.06f, Hot) }, 16); b.Cyl(V(0, 0.42f, -0.46f), V(0, 0.56f, -0.85f), 0.045f, 0.05f, Black, 7);
                        Fire(b, V(0, 0.36f, 0), 0.4f, 1.15f); Fire(b, V(0.24f, 0.36f, 0.14f), 0.16f, 0.6f); Fire(b, V(-0.24f, 0.36f, -0.1f), 0.16f, 0.66f);
                        return;
                    }
                    b.Gloss = 0.7f; float fw = 0.62f + 0.09f * lv;
                    b.Box(V(0, 0.25f, 0), V(fw, 0.5f, 0.66f), Chrome, 0.04f, null, Steel); b.Box(V(0, 0.51f, 0.04f), V(fw - 0.14f, 0.03f, 0.46f), fat, 0f); b.Box(V(0, 0.66f, -0.3f), V(fw, 0.34f, 0.08f), Chrome, 0.02f); b.Gloss = 0.25f;
                    for (int i = 0; i < lv; i++)
                    {
                        float x = (i - (lv - 1) * 0.5f) * 0.24f;
                        b.Box(V(x, 0.6f, 0.04f), V(0.19f, 0.17f, 0.34f), Iron, 0.01f, null, C(0.95f, 0.75f, 0.25f)); b.Cyl(V(x, 0.68f, 0.2f), V(x, 0.84f, 0.56f), 0.028f, 0.035f, Red, 6);
                    }
                    for (int i = 0; i < 3; i++) { b.Bob(0.05f, i * 1.4f, 1f); b.Ball(V((i - 1) * fw * 0.32f, 0.53f, -0.16f + i % 2 * 0.36f), 0.055f, fat, 6); } b.Still();
                    b.Box(V(0, 0.2f, 0.335f), V(0.3f, 0.12f, 0.02f), Red, 0f);
                    return;

                case 3:   // MEAT FREEZER: a white chest, its lid up, blue light
                    l.Shot = RatShot.None; l.Muzzle = V(0, 0.6f, 0);
                    if (lv == 4)   // DEEP FREEZE: a block of ice with something in it
                    {
                        b.Gloss = 0.95f; b.Box(V(0, 0.45f, 0), V(0.78f, 0.9f, 0.7f), C(0.45f, 0.8f, 1f, 0.35f), 0.09f);
                        for (int i = 0; i < 9; i++) { float a = i * 0.7f; b.Spike(V(Mathf.Cos(a) * 0.36f, 0.03f + i % 3 * 0.12f, Mathf.Sin(a) * 0.34f), V(Mathf.Cos(a) * 0.26f, 0.36f + i % 2 * 0.3f, Mathf.Sin(a) * 0.26f), 0.12f, Frost, 5); }
                        for (int i = 0; i < 4; i++) b.Spike(V((i % 2 - 0.5f) * 0.4f, 0.88f, (i / 2 - 0.5f) * 0.36f), V((i % 2 - 0.5f) * 0.12f, 0.34f + i * 0.05f, 0), 0.11f, C(0.8f, 0.95f, 1f, 0.6f), 5);
                        b.Ball(V(0, 0.92f, 0), V(0.22f, 0.07f, 0.2f), White, 8);
                        return;
                    }
                    if (lv == 5)   // ICE MAKER
                    {
                        b.Gloss = 0.7f; b.Box(V(0, 0.62f, -0.1f), V(0.84f, 1.24f, 0.56f), White, 0.05f); b.Box(V(0, 1.02f, 0.19f), V(0.7f, 0.3f, 0.03f), Blue, 0.01f); b.Box(V(0, 0.5f, 0.17f), V(0.62f, 0.5f, 0.06f), C(0.05f, 0.1f, 0.18f), 0.01f); b.Box(V(0, 0.76f, 0.2f), V(0.6f, 0.05f, 0.08f), Frost, 0f);
                        for (int i = 0; i < 11; i++) b.Box(V(-0.28f + i % 4 * 0.18f, 0.1f + i / 4 * 0.13f, 0.34f - i / 4 * 0.07f), Vector3.one * 0.15f, C(0.75f, 0.93f, 1f, 0.35f), 0.02f, Q(i * 25f, i * 40f, 0));
                        return;
                    }
                    b.Gloss = 0.6f; float cw = 0.76f + 0.06f * lv;
                    b.Box(V(0, 0.23f, 0.02f), V(cw, 0.46f, 0.58f), White, 0.04f, null, Steel); b.Box(V(0, 0.47f, 0.02f), V(cw - 0.12f, 0.03f, 0.44f), Frost, 0f);
                    b.Box(V(0, 0.68f, -0.32f), V(cw, 0.5f, 0.08f), White, 0.03f, Q(-14f, 0, 0)); b.Box(V(0, 0.68f, -0.27f), V(cw - 0.12f, 0.38f, 0.03f), C(0.5f, 0.75f, 0.9f), 0f, Q(-14f, 0, 0)); b.Box(V(0, 0.36f, 0.32f), V(0.3f, 0.05f, 0.05f), Red, 0.01f); b.Gloss = 0.25f;
                    var meat = C(0.75f, 0.15f, 0.14f);
                    for (int i = 0; i < lv; i++) { float x = (i - (lv - 1) * 0.5f) * 0.24f; b.Ball(V(x, 0.53f, 0.04f), V(0.11f, 0.08f, 0.17f), meat, 8); b.Cyl(V(x, 0.54f, 0.16f), V(x, 0.62f, 0.34f), 0.035f, 0.045f, Bone, 6); }
                    for (int i = 0; i < 2 + lv; i++) { float x = (i - (1 + lv) * 0.5f) * 0.2f; b.Spike(V(x, 0.44f, 0.33f), V(0, -0.14f - 0.05f * (i % 2) - 0.03f * lv, 0.03f), 0.045f, C(0.75f, 0.93f, 1f, 0.4f)); }
                    return;

                default:   // FRYING PAN on an arm
                    l.Shot = RatShot.Clang; l.Kick = 0f; l.Slam = 74f; l.Muzzle = V(0, 0.4f, 0.5f);
                    b.Up(0, 0, 0, 0.14f, 0.32f, 0.28f, Iron, 12); b.Up(0, 0.14f, 0, 0.5f, 0.1f, 0.09f, Steel, 9); b.Cyl(V(-0.14f, 0.52f, 0), V(0.14f, 0.52f, 0), 0.12f, 0.12f, Red, 10);
                    l.Pivot = V(0, 0.52f, 0);
                    h.M *= Matrix4x4.Rotate(Q(-62f, 0, 0));
                    if (lv == 5)   // WOK
                    {
                        h.Cyl(V(0, 0, 0), V(0, 0, 0.4f), 0.05f, 0.05f, Wood, 7); h.M *= Matrix4x4.TRS(V(0, -0.08f, 0.82f), Quaternion.identity, Vector3.one); h.Gloss = 0.7f;
                        h.Lathe(V(0, 0, 0), new[] { (0f, 0f, Iron), (0.24f, 0.05f, Iron), (0.42f, 0.18f, Iron), (0.52f, 0.36f, Chrome), (0.47f, 0.36f, Chrome), (0.36f, 0.2f, C(0.35f, 0.33f, 0.33f)), (0.2f, 0.1f, C(0.4f, 0.38f, 0.38f)), (0f, 0.08f, C(0.4f, 0.38f, 0.38f)) }, 16);
                        foreach (int s in new[] { -1, 1 }) h.Ring(V(s * 0.55f, 0.32f, 0), V(0, 0.4f, 1f), 0.1f, 0.03f, Red, 10, 4);
                        return;
                    }
                    float R = lv == 4 ? 0.5f : 0.29f + 0.045f * lv, hl = lv == 4 ? 0.42f : 0.42f;
                    var pan = lv == 4 ? Black : C(0.16f, 0.16f, 0.18f);
                    h.Cyl(V(0, 0, -0.12f), V(0, 0, hl), 0.045f, 0.055f, lv == 4 ? Black : Red, 7);
                    h.Gloss = 0.6f; h.M *= Matrix4x4.Translate(V(0, -0.02f, hl + R));
                    h.Lathe(V(0, 0, 0), new[] { (0f, -0.03f, pan), (R * 0.86f, -0.03f, pan), (R, 0.1f, lv == 4 ? Iron : Chrome), (R * 0.93f, 0.1f, lv == 4 ? Iron : Chrome), (R * 0.82f, 0.02f, C(0.3f, 0.3f, 0.32f)), (0f, 0.02f, C(0.36f, 0.36f, 0.38f)) }, 16);
                    if (lv == 1) { h.Ball(V(0.03f, 0.04f, 0), V(0.15f, 0.02f, 0.14f), White, 8); h.Ball(V(0.03f, 0.06f, 0), V(0.06f, 0.035f, 0.06f), Yellow, 7); }
                    if (lv >= 3) { b.Box(V(0, 0.24f, -0.32f), V(0.34f, 0.3f, 0.2f), Red, 0.04f); }
                    if (lv == 4) { h.Box(V(0, 0.05f, 0), V(0.12f, 0.06f, 0.5f), Hot, 0f); h.Box(V(0, 0.05f, 0), V(0.5f, 0.06f, 0.12f), Hot, 0f); }
                    return;
            }
        }

        // ================================================================== THE RIOT SQUAD: blue and white

        static void Riot(RigLook l, RatMesh b, RatMesh h, int slot, int lv)
        {
            var glass = C(0.45f, 0.72f, 0.95f, 0.12f);
            switch (slot)
            {
                case 0:   // BARRICADE with a hose on it
                    l.Shot = RatShot.Water; l.Kick = 0.05f;
                    if (lv == 4)   // STREET CLEANER
                    {
                        b.Box(V(0, 0.36f, -0.12f), V(0.8f, 0.6f, 0.7f), Blue, 0.08f); b.Box(V(0, 0.36f, -0.12f), V(0.83f, 0.12f, 0.73f), White, 0.02f);
                        foreach (int s in new[] { -1, 1 }) { b.Turn(V(s * 0.24f, 0.05f, 0.36f), 1f); b.Up(s * 0.24f, 0.02f, 0.36f, 0.12f, 0.22f, 0.15f, Yellow, 12, Navy); for (int i = 0; i < 6; i++) { float a = i * 1.047f; b.Box(V(s * 0.24f + Mathf.Cos(a) * 0.2f, 0.04f, 0.36f + Mathf.Sin(a) * 0.2f), V(0.07f, 0.08f, 0.07f), Orange, 0f); } b.Still(); }
                        l.Pivot = V(0, 0.8f, -0.05f); l.Muzzle = V(0, 0.02f, 0.7f); h.Cyl(V(0, 0, -0.2f), V(0, 0, 0.5f), 0.12f, 0.1f, Navy, 10); h.Cyl(V(0, 0, 0.48f), V(0, 0, 0.7f), 0.11f, 0.19f, Chrome, 10, Puddle);
                        return;
                    }
                    float bw = lv == 5 ? 1.1f : 0.86f + 0.07f * lv;
                    foreach (int s in new[] { -1, 1 }) { b.Box(V(s * bw * 0.4f, 0.28f, 0.1f), V(0.07f, 0.62f, 0.08f), Navy, 0.01f, Q(-20f, 0, 0)); b.Box(V(s * bw * 0.4f, 0.28f, -0.1f), V(0.07f, 0.62f, 0.08f), Navy, 0.01f, Q(20f, 0, 0)); }
                    for (int j = 0; j < (lv >= 2 ? 2 : 1); j++)
                        for (int i = 0; i < 6; i++) b.Box(V((i - 2.5f) * bw / 6f, 0.5f - j * 0.25f, 0.06f + j * 0.05f), V(bw / 6f, 0.18f, 0.07f), i % 2 == 0 ? Blue : White, 0f);
                    if (lv == 5)   // CROWD SPRAYER: five nozzles on the rail
                    {
                        b.Cyl(V(-0.55f, 0.72f, 0), V(0.55f, 0.72f, 0), 0.08f, 0.08f, Navy, 9); l.Muzzle = V(0, 0.8f, 0.3f);
                        for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.24f, a = (i - 2) * 0.3f; b.Cyl(V(x, 0.74f, 0), V(x + Mathf.Sin(a) * 0.32f, 0.8f, Mathf.Cos(a) * 0.32f), 0.05f, 0.08f, Chrome, 8, Puddle); b.Ball(V(x, 0.74f, 0), 0.09f, Blue); }
                        return;
                    }
                    b.Ball(V(0, 0.62f, 0), 0.1f, Chrome); l.Pivot = V(0, 0.74f, 0); l.Muzzle = V(0, 0, 0.5f);
                    foreach (int s in lv >= 3 ? new[] { -1, 1 } : new[] { 0 }) { h.Cyl(V(s * 0.13f, 0, -0.25f), V(s * 0.13f, 0, 0.3f), 0.075f, 0.065f, Red, 9); h.Cyl(V(s * 0.13f, 0, 0.28f), V(s * 0.13f, 0, 0.5f), 0.08f, 0.11f + 0.01f * lv, Chrome, 9, Puddle); }
                    b.Tube(new[] { V(0, 0.65f, -0.1f), V(0.2f, 0.4f, -0.34f), V(0.3f, 0.06f, -0.36f) }, 0.05f, 0.05f, Red);
                    return;

                case 1:   // WATER CANNON: a turret with the longest barrel in town
                    l.Shot = RatShot.Water; l.Kick = 0.14f; b.Gloss = 0.5f; h.Gloss = 0.5f;
                    if (lv == 5)   // DYE MORTAR
                    {
                        l.Shot = RatShot.Goo; b.Up(0, 0, 0, 0.24f, 0.44f, 0.38f, Navy, 14, Blue); l.Pivot = V(0, 0.36f, 0); l.Muzzle = V(0, 0.6f, 0.42f);
                        foreach (int s in new[] { -1, 1 }) h.Box(V(s * 0.3f, 0.1f, 0), V(0.09f, 0.42f, 0.36f), Blue, 0.03f);
                        var dye = C(0.75f, 0.2f, 1f, 0.7f); h.M *= Matrix4x4.Rotate(Q(-52f, 0, 0)); h.Cyl(V(0, 0, -0.26f), V(0, 0, 0.62f), 0.23f, 0.23f, White, 14, dye); h.Cyl(V(0, 0, 0.5f), V(0, 0, 0.64f), 0.28f, 0.28f, Blue, 14, dye); h.Cyl(V(0, 0, 0.1f), V(0, 0, 0.22f), 0.25f, 0.25f, dye, 14);
                        for (int i = 0; i < 3; i++) b.Ball(V(-0.3f + i * 0.13f, 0.3f, -0.36f), 0.1f, dye, 7);
                        return;
                    }
                    b.Box(V(0, 0.2f, 0), V(0.8f, 0.4f, 0.8f), Blue, 0.06f); b.Box(V(0, 0.26f, 0), V(0.83f, 0.1f, 0.83f), White, 0.01f); b.Up(0, 0.4f, 0, 0.5f, 0.3f, 0.27f, Navy, 14);
                    l.Pivot = V(0, 0.66f, 0); float L = lv == 4 ? 1.12f : 0.78f + 0.09f * lv; l.Muzzle = V(0, 0.12f, L);
                    h.Box(V(0, 0.02f, -0.06f), V(0.44f, 0.32f, 0.5f), White, 0.07f); h.Box(V(0, 0.1f, 0.17f), V(0.3f, 0.12f, 0.06f), C(0.08f, 0.12f, 0.2f), 0.01f);
                    h.M *= Matrix4x4.Rotate(Q(-7f, 0, 0));
                    float br = lv == 4 ? 0.15f : 0.075f + 0.012f * lv;
                    foreach (int s in lv == 3 ? new[] { -1, 1 } : new[] { 0 }) { h.Cyl(V(s * 0.11f, 0.05f, 0.1f), V(s * 0.11f, 0.05f, L), br, br * 0.85f, Navy, 10, Puddle); h.Cyl(V(s * 0.11f, 0.05f, L - 0.16f), V(s * 0.11f, 0.05f, L), br * 1.3f, br * 1.4f, Chrome, 10, Puddle); }
                    if (lv == 4) { foreach (int s in new[] { -1, 1 }) h.Cyl(V(s * 0.34f, 0.08f, -0.45f), V(s * 0.34f, 0.08f, 0.25f), 0.16f, 0.16f, Blue, 12, White); }   // HYDRO CANNON
                    if (lv >= 2) h.Cyl(V(0, 0.22f, -0.3f), V(0, 0.22f, 0.08f), 0.1f, 0.1f, Blue, 10);
                    return;

                case 2:   // BEANBAG MORTAR: short, fat, pointing up
                    l.Shot = RatShot.Bag; l.Kick = 0.16f;
                    var bag = C(0.9f, 0.72f, 0.4f);
                    if (lv == 4)   // CINDER BLOCKS: an arm that throws them
                    {
                        foreach (int s in new[] { -1, 1 }) { b.Box(V(s * 0.32f, 0.36f, 0), V(0.1f, 0.74f, 0.14f), Blue, 0.02f); b.Box(V(s * 0.32f, 0.05f, 0), V(0.12f, 0.1f, 0.94f), Navy, 0.02f); }
                        b.Cyl(V(-0.38f, 0.66f, 0), V(0.38f, 0.66f, 0), 0.05f, 0.05f, Chrome, 8); for (int i = 0; i < 3; i++) b.Box(V(0, 0.08f + i * 0.15f, 0.34f), V(0.4f, 0.14f, 0.2f), i % 2 == 0 ? Slab : C(0.5f, 0.5f, 0.52f), 0.02f);
                        l.Pivot = V(0, 0.66f, 0); l.Kick = 0; l.Slam = 80f; l.Muzzle = V(0, 0.6f, 0.2f);
                        h.M *= Matrix4x4.Rotate(Q(18f, 0, 0)); h.Box(V(0, 0, -0.3f), V(0.1f, 0.1f, 0.9f), White, 0.02f); h.Box(V(0, 0.03f, -0.72f), V(0.44f, 0.06f, 0.36f), Blue, 0.02f); h.Box(V(0, 0.14f, -0.72f), V(0.38f, 0.18f, 0.24f), Slab, 0.02f); foreach (int s in new[] { -1, 1 }) h.Box(V(s * 0.09f, 0.24f, -0.72f), V(0.11f, 0.02f, 0.13f), Black, 0f); h.Box(V(0, 0, 0.18f), V(0.3f, 0.26f, 0.22f), Navy, 0.03f);
                        return;
                    }
                    b.Up(0, 0, 0, 0.14f, 0.42f, 0.4f, Navy, 14, Blue);
                    for (int i = 0; i < 2 + lv; i++) { float a = 2.6f + i * 0.55f; b.Ball(V(Mathf.Cos(a) * 0.43f, 0.12f, Mathf.Sin(a) * 0.43f), V(0.13f, 0.09f, 0.13f), lv == 5 ? White : bag, 7); }
                    l.Pivot = V(0, 0.24f, 0); l.Muzzle = V(0, 0.55f, 0.45f);
                    foreach (int s in new[] { -1, 1 }) h.Box(V(s * 0.3f, 0.08f, 0), V(0.08f, 0.36f, 0.3f), White, 0.03f);
                    h.M *= Matrix4x4.Rotate(Q(-50f, 0, 0));
                    if (lv == 5)   // FLASHBANG: four tubes
                        for (int i = 0; i < 4; i++) h.Cyl(V((i % 2 - 0.5f) * 0.24f, (i / 2 - 0.5f) * 0.24f, -0.15f), V((i % 2 - 0.5f) * 0.24f, (i / 2 - 0.5f) * 0.24f, 0.62f), 0.11f, 0.11f, i % 3 == 0 ? Blue : Navy, 10, Lamp);
                    else
                    {
                        float mr = 0.17f + 0.035f * lv;
                        h.Cyl(V(0, 0, -0.22f), V(0, 0, 0.42f + 0.05f * lv), mr, mr, Blue, 14, Black); h.Cyl(V(0, 0, 0.3f + 0.05f * lv), V(0, 0, 0.44f + 0.05f * lv), mr * 1.2f, mr * 1.2f, White, 14, Black); h.Cyl(V(0, 0, 0.4f + 0.05f * lv), V(0, 0, 0.47f + 0.05f * lv), mr * 0.75f, mr * 0.6f, bag, 10);
                    }
                    return;

                case 3:   // SHIELD WALL
                    l.Shot = RatShot.Shove; l.Kick = -0.26f; l.Muzzle = V(0, 0.4f, 0.4f);
                    if (lv == 4)   // SNOWPLOW
                    {
                        l.Kick = -0.32f; b.Box(V(0, 0.28f, -0.28f), V(0.56f, 0.4f, 0.5f), Blue, 0.06f); b.Box(V(0, 0.56f, -0.34f), V(0.46f, 0.24f, 0.32f), C(0.1f, 0.16f, 0.28f), 0.04f); foreach (int s in new[] { -1, 1 }) b.Cyl(V(s * 0.26f, 0.15f, -0.3f), V(s * 0.38f, 0.15f, -0.3f), 0.16f, 0.16f, Black, 12, Steel); b.Up(0, 0.68f, -0.34f, 0.78f, 0.09f, 0.07f, C(1f, 0.6f, 0.1f, 1f), 9);
                        l.Pivot = V(0, 0.02f, 0.1f);
                        for (int i = 0; i < 5; i++) { float a = -0.5f + i * 0.4f; h.Box(V(0, 0.32f + Mathf.Sin(a) * 0.34f, 0.36f - Mathf.Cos(a) * 0.22f), V(1.14f, 0.18f, 0.05f), i % 2 == 0 ? Yellow : Orange, 0f, Q(-a * 57.3f, 0, 0)); }
                        h.Box(V(0, 0.05f, 0.3f), V(1.16f, 0.08f, 0.08f), Iron, 0.01f); foreach (int s in new[] { -1, 1 }) h.Cyl(V(s * 0.2f, 0.25f, -0.2f), V(s * 0.3f, 0.25f, 0.14f), 0.05f, 0.05f, Iron, 6);
                        return;
                    }
                    if (lv == 5)   // SPIKE STRIP
                    {
                        l.Shot = RatShot.None; l.Kick = 0;
                        for (int j = 0; j < 3; j++) { var was = b.M; b.M = was * Matrix4x4.TRS(V(0, 0, (j - 1) * 0.34f), Q(0, (j - 1) * 8f, 0), Vector3.one); b.Box(V(0, 0.05f, 0), V(1.0f, 0.08f, 0.2f), Navy, 0.02f, null, Blue); for (int i = 0; i < 7; i++) b.Spike(V((i - 3) * 0.14f, 0.08f, (i % 2 - 0.5f) * 0.09f), V(0, 0.3f, 0), 0.05f, Chrome); b.M = was; }
                        b.Cyl(V(0.5f, 0.16f, -0.1f), V(0.5f, 0.16f, 0.1f), 0.12f, 0.12f, White, 10);
                        return;
                    }
                    l.Pivot = V(0, 0.02f, 0.02f); b.Box(V(0, 0.06f, -0.2f), V(0.86f, 0.12f, 0.3f), Navy, 0.02f);
                    int n = lv + 1; float sw = 0.96f / n;
                    for (int i = 0; i < n; i++)
                    {
                        float x = (i - (n - 1) * 0.5f) * sw, a = (i - (n - 1) * 0.5f) * -12f; var was = h.M; h.M = was * Matrix4x4.TRS(V(x, 0, 0.1f - Mathf.Abs(i - (n - 1) * 0.5f) * 0.05f), Q(-8f, -a, 0), Vector3.one);
                        float t = 0.72f + 0.06f * lv; h.Gloss = 0.9f; h.Box(V(0, t * 0.5f, 0), V(sw * 0.94f, t, 0.05f), glass, 0.03f); h.Gloss = 0.25f; h.Box(V(0, t * 0.62f, 0.035f), V(sw * 0.8f, 0.13f, 0.02f), Navy, 0f); h.Box(V(0, t + 0.005f, 0), V(sw * 0.96f, 0.05f, 0.08f), White, 0.01f);
                        h.Cyl(V(0, t * 0.45f, -0.03f), V(0, t * 0.3f, -0.32f), 0.05f, 0.05f, Navy, 6); h.Ball(V(0, t * 0.92f, -0.22f), V(0.13f, 0.14f, 0.15f), Blue, 8); h.Box(V(0, t * 0.92f, -0.08f), V(0.18f, 0.09f, 0.04f), glass, 0.01f); h.M = was;
                    }
                    return;

                default:   // BULLHORN on a mast
                    l.Shot = RatShot.None; l.Kick = 0;
                    if (lv == 5)   // DONUT CART
                    {
                        b.Box(V(0, 0.32f, 0), V(0.84f, 0.42f, 0.56f), White, 0.04f); b.Box(V(0, 0.34f, 0), V(0.87f, 0.12f, 0.59f), Blue, 0.01f); foreach (int s in new[] { -1, 1 }) b.Cyl(V(s * 0.28f, 0.14f, 0.28f), V(s * 0.28f, 0.14f, 0.34f), 0.15f, 0.15f, Black, 12, Chrome);
                        b.Gloss = 0.7f; b.Ring(V(0, 0.98f, 0), V(0, 0.55f, 1f), 0.3f, 0.16f, C(0.82f, 0.55f, 0.26f), 18, 8); b.Ring(V(0, 1.02f, 0.05f), V(0, 0.55f, 1f), 0.3f, 0.145f, Pink, 18, 8);
                        var cs = new[] { White, Yellow, Blue, Acid }; for (int i = 0; i < 12; i++) { float a = i * 0.524f; b.Box(V(Mathf.Cos(a) * 0.3f, 1.02f + Mathf.Sin(a) * 0.26f + 0.07f, 0.17f - Mathf.Sin(a) * 0.13f), V(0.08f, 0.03f, 0.03f), cs[i % 4], 0f, Q(-30f, 0, i * 50f)); }
                        l.Muzzle = V(0, 1f, 0);
                        return;
                    }
                    float mh = lv == 4 ? 1.25f : 0.8f + 0.14f * lv;
                    foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) b.Cyl(V(sx * 0.3f, 0, sz * 0.3f), V(sx * 0.09f, mh, sz * 0.09f), 0.035f, 0.03f, White, 5);
                    for (int i = 1; i < 4; i++) { float f = 0.3f - 0.21f * i / 4f; b.Box(V(0, mh * i / 4f, 0), V(f * 2f + 0.06f, 0.05f, f * 2f + 0.06f), i % 2 == 0 ? White : Blue, 0f); }
                    l.Pivot = V(0, mh + 0.16f, 0); l.Muzzle = V(0, 0, 0.4f);
                    if (lv == 4)   // SIREN TOWER (it turns; it doesn't flash)
                    {
                        b.Up(0, mh, 0, mh + 0.1f, 0.3f, 0.26f, Navy, 12); b.Turn(V(0, mh, 0), 0.5f);
                        b.Box(V(-0.16f, mh + 0.24f, 0), V(0.3f, 0.26f, 0.26f), C(1f, 0.08f, 0.06f, 0.75f), 0.06f); b.Box(V(0.16f, mh + 0.24f, 0), V(0.3f, 0.26f, 0.26f), C(0.1f, 0.25f, 1f, 0.75f), 0.06f); b.Box(V(0, mh + 0.4f, 0), V(0.24f, 0.07f, 0.24f), White, 0.02f); b.Still(); l.Pivot = V(0, 0, 0);
                        foreach (int s in new[] { -1, 1 }) b.Cyl(V(0, mh - 0.2f, s * 0.1f), V(0, mh - 0.16f, s * 0.42f), 0.05f, 0.2f, White, 10, Navy);
                        return;
                    }
                    void Horn(Vector3 p, float yaw, float s) { var was = h.M; h.M = was * Matrix4x4.TRS(p, Q(0, yaw, 0), Vector3.one * s); h.Cyl(V(0, 0, -0.26f), V(0, 0, -0.08f), 0.1f, 0.1f, Blue, 10, Navy); h.Cyl(V(0, 0, -0.08f), V(0, 0, 0.36f), 0.08f, 0.3f, White, 14, Navy); h.Cyl(V(0, 0, 0.33f), V(0, 0, 0.38f), 0.31f, 0.31f, Blue, 14, Navy); h.Ball(V(0, 0, 0.34f), 0.08f, Yellow, 7); h.M = was; }
                    if (lv == 1) Horn(V(0, 0, 0), 0, 1.1f);
                    else if (lv == 2) { Horn(V(0, 0, 0.05f), 0, 1.1f); Horn(V(0, 0, -0.05f), 180f, 1.1f); }
                    else for (int i = 0; i < 4; i++) Horn(Q(0, i * 90f, 0) * V(0, 0, 0.12f), i * 90f, 1.05f);
                    return;
            }
        }
    }
}
