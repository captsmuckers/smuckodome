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
            Annex(m, L.BackLo.X, L.BackHi.X, L.BackLo.Y, L.BackHi.Y, BackLook);
            BackDoor(m);
            BackDecor(m);
            Pools(m, BackPools);   // (CasinoRoom.Light.cs)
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
            // (snails race and dice roll in there, and the way in is under it)
            CasinoSigns.Pic(m, "dice", sc + new Vec3(1.45f, 0, -0.13f), 0.95f, 180f, false);
            CasinoSigns.Pic(m, "down", sc + new Vec3(0, 0, -0.13f), 0.72f, 180f, false);
            CasinoSigns.Pic(m, "snail", sc + new Vec3(-1.45f, 0, -0.13f), 0.95f, 180f, false);
            var bulbs = SignBulbs();
            for (int i = 0; i < bulbs.Count; i++)
                Glow(m, new Vec3(0.08f, 0.08f, 0.05f), C + bulbs[i], new Rgba(1, 0.85f, 0.4f), 3.0f).Named("BackChaser" + i);
            BackToTheFloor(m, C + new Vec3(ax, 3.75f, z + 0.42f));
        }

        /// <summary>back_room.gd:132-157 _decor: framed past champions along the west wall, plants, lamps on cables.</summary>
        static void BackDecor(Transform m)
        {
            if (!Bld.Draws)
                return;
            for (int i = 0; i < 4; i++)
                Print(m, new[] { 4, 5, 6, 7 }[i], new Vec3(L.BackLo.X, 2.1f, new[] { 19.55f, 20.7f, 22.5f, 23.65f }[i]), new Vec3(1, 0, 0), 1.0f, BackLook);
            Palm(m, new Vec3(L.BackLo.X + 0.65f, 0, L.BackHi.Y - 0.65f), 60f);
            Palm(m, new Vec3(L.BackHi.X - 0.65f, 0, 18.6f), 210f);
        }
    }
}
