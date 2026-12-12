using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/back_room.gd (P4-CAS-13): THE BACK ROOM, the annex behind the south wall WEST of the stairs (the
    /// Rec Room's mirror), through a doorway between Grandma's blackjack table and the foot of the stairs. A dim sports-book
    /// lounge: craps in its north half, the Snail Derby's track in its south half (their tables: CAS-29 / 31), club chairs
    /// in the corners (lounge.gd, CAS-40).
    /// </summary>
    public static partial class CasinoRoom
    {
        public const string BackName = "THE BACK ROOM";
        public const string BackSub = "CRAPS  &  SNAIL DERBY";
        public const float SignW = 4.6f, SignH = 1.3f, SignY = 3.95f;   // back_room.gd:21-23
        static readonly Rgba BackRug = new Rgba(0.18f, 0.12f, 0.2f), BackPanel = new Rgba(0.26f, 0.16f, 0.1f), BackPaper = new Rgba(0.3f, 0.12f, 0.14f),
            BackUpper = new Rgba(0.13f, 0.09f, 0.1f);

        /// <summary>back_room.gd:27-43 sign_bulbs: the chaser bulbs round the sign board's frame, never on the text (room space).</summary>
        public static List<Vec3> SignBulbs()
        {
            float ax = (BdoorX0 + BdoorX1) * 0.5f, z = L.Half.Y - 0.13f, hw = SignW * 0.5f - 0.1f, hh = SignH * 0.5f - 0.08f;
            var o = new List<Vec3>();
            for (int i = 0; i < 12; i++)
            {
                float x = ax - hw + hw * 2.0f * i / 11.0f;
                o.Add(new Vec3(x, SignY + hh, z));
                o.Add(new Vec3(x, SignY - hh, z));
            }
            for (int k = 0; k < 3; k++)
            {
                float y = SignY - hh + hh * 2.0f * (k + 1) / 4.0f;
                o.Add(new Vec3(ax - hw, y, z));
                o.Add(new Vec3(ax + hw, y, z));
            }
            return o;
        }

        /// <summary>back_room.gd:49-93 build.</summary>
        public static void BuildBackRoom(Transform m)
        {
            float x0 = L.BackLo.X, x1 = L.BackHi.X, z0 = L.BackLo.Y, z1 = L.BackHi.Y, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            Annex(m, x0, x1, z0, z1, BackPanel, BackPaper, BackUpper, 9);
            // a runner from the door down the east side, then along the room between the craps pit and the derby
            float dx = (BdoorX0 + BdoorX1) * 0.5f;
            VBox(m, new Vec3(2.4f, 0.014f, 9.4f), C + new Vec3(dx + 0.3f, 0.007f, z0 + 4.7f), BackRug);
            VBox(m, new Vec3(w - 1.6f, 0.014f, 2.2f), C + new Vec3(cx, 0.007f, 21.0f), BackRug);
            foreach (float s in new[] { -1f, 1f })
                VBox(m, new Vec3(w - 1.0f, 0.012f, 0.16f), C + new Vec3(cx, 0.006f, cz + s * (d * 0.5f - 0.6f)), CarpetGold);
            BackDoor(m);
            BackDecor(m);
            if (!Bld.Draws)
                return;
            foreach (var (lp, col, e, r) in new[] {
                         (Pit + new Vec3(0, 3.0f, 0), new Rgba(1, 0.85f, 0.6f), 4.5f, 8.0f), (new Vec3(-4.8f, 3.0f, 14.5f), new Rgba(1, 0.8f, 0.6f), 3.0f, 6.0f),
                         (new Vec3(-8.8f, 3.0f, 21.0f), new Rgba(1, 0.8f, 0.65f), 3.0f, 8.0f), (new Vec3(-6.0f, 2.6f, 25.0f), new Rgba(1, 0.9f, 0.7f), 4.0f, 7.0f),
                         (new Vec3(-11.6f, 2.6f, 25.0f), new Rgba(1, 0.9f, 0.7f), 4.0f, 7.0f), (new Vec3(-8.9f, 3.4f, 28.4f), new Rgba(0.75f, 1.0f, 0.7f), 2.5f, 6.0f) })
                PointLight(m, C + lp, col, e, r);
        }

        /// <summary>back_room.gd:96-128 _door: the doorway's trim and the sign over it (a framed board, both lines sized
        /// to fit inside it, the bulbs round the frame), and a sign home on the Back Room side.</summary>
        static void BackDoor(Transform m)
        {
            Trim(m, BdoorX0, BdoorX1, BdoorH);
            if (!Bld.Draws)
                return;
            float z = L.Half.Y, ax = (BdoorX0 + BdoorX1) * 0.5f;
            var sc = C + new Vec3(ax, SignY, z);
            VBox(m, new Vec3(SignW + 0.12f, SignH + 0.12f, 0.06f), sc + new Vec3(0, 0, -0.04f), Brass);
            VBox(m, new Vec3(SignW, SignH, 0.1f), sc + new Vec3(0, 0, -0.08f), new Rgba(0.1f, 0.06f, 0.08f));
            var inner = new Vec2(SignW - 0.5f, SignH - 0.3f);
            int fs = Bld.FitFont(BackName, new Vec2(inner.X, inner.Y * 0.62f), 0.01, 32, 84);   // (both lines sized to fit the board)
            Neon(m, BackName, sc + new Vec3(0, inner.Y * 0.18f, -0.15f), fs, new Rgba(1.0f, 0.45f, 0.3f), 180f).Named("BackRoomSign");
            int fs2 = Bld.FitFont(BackSub, new Vec2(inner.X, inner.Y * 0.3f), 0.01, 16, 40);
            Neon(m, BackSub, sc + new Vec3(0, -inner.Y * 0.33f, -0.15f), fs2, new Rgba(0.6f, 1.0f, 0.5f), 180f).Named("BackRoomArrow");
            var bulbs = SignBulbs();
            for (int i = 0; i < bulbs.Count; i++)
                Glow(m, new Vec3(0.08f, 0.08f, 0.05f), C + bulbs[i], new Rgba(1, 0.85f, 0.4f), 3.0f).Named("BackChaser" + i);
            Neon(m, "<  BACK TO THE FLOOR", C + new Vec3(ax, 3.55f, z + 0.47f), 36, new Rgba(1.0f, 0.55f, 0.75f)).Named("BackRoomBack");
        }

        /// <summary>back_room.gd:132-157 _decor: framed past champions along the west wall, plants, lamps on cables.</summary>
        static void BackDecor(Transform m)
        {
            if (!Bld.Draws)
                return;
            var cols = new[] { new Rgba(1, 0.4f, 0.4f), new Rgba(0.4f, 0.7f, 1), new Rgba(1, 0.85f, 0.3f), new Rgba(0.6f, 1, 0.5f) };
            for (int i = 0; i < 4; i++)
            {
                var fr = C + new Vec3(L.BackLo.X + 0.05f, 2.1f, 20.0f + i * 1.6f);
                VBox(m, new Vec3(0.05f, 0.7f, 0.55f), fr, Brass);
                VBox(m, new Vec3(0.06f, 0.6f, 0.45f), fr + new Vec3(0.01f, 0, 0), new Rgba(0.12f, 0.1f, 0.1f));
                VCyl(m, 0.13f, 0.04f, fr + new Vec3(0.05f, 0.03f, 0), cols[i], new Vec3(0, 0, 90));
            }
            foreach (var pl in new[] { new Vec3(L.BackLo.X + 0.5f, 0, L.BackHi.Y - 0.5f), new Vec3(L.BackHi.X - 0.5f, 0, 18.6f) })
                Bld.Model(m, "furniture/pottedPlant", C + pl, new Vec3(0, 1.3f, 0));
            foreach (var lp in new[] { Pit + new Vec3(-1.5f, 0, 0), Pit + new Vec3(1.5f, 0, 0), new Vec3(-7.0f, 0, 21.0f), new Vec3(-4.8f, 0, 14.0f),
                         new Vec3(-6.4f, 0, 22.4f), new Vec3(-11.2f, 0, 22.4f) })
                Lamp(m, lp, new Rgba(0.12f, 0.3f, 0.18f));
        }
    }
}
