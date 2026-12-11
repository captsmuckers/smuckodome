using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// Where SMUCKO'S casino is (scripts/lobby/casino/layout.gd:23-131 constants, 143-200 zones). Godot space; every
    /// vector is 32-bit (System.Numerics). The room build (layout.gd:201-487) is Unity's. Card P4-CAS-07.
    /// Golden: port/golden/casino_layout (tools/port_export/casino_layout.gd).
    /// </summary>
    public static class CasinoLayout
    {
        public static readonly Vector3 C = new Vector3(0, 0, -160);              // :25 C (the room's origin)
        public static readonly Vector2 Half = new Vector2(15.0f, 12.0f);         // :26 HALF
        public static readonly Vector3 Door = new Vector3(9.6f, 0, -18.0f);      // :31 DOOR (world space)
        public static readonly Vector2 DoorSize = new Vector2(2.4f, 1.8f);       // :32 DOOR_SIZE
        public const double LandingY = 2.4;                                      // :38 LANDING_Y
        public static readonly Vector3 Exit = new Vector3(0, (float)LandingY, 11.2f);   // :39 EXIT (room space)
        public const double SlotX = -14.0;                                       // :43 SLOT_X
        public const double SlotZ0 = -5.25;                                      // :44 SLOT_Z0
        public const double SlotGap = 1.5;                                       // :45 SLOT_GAP
        public const double StoolDx = 1.25;                                      // :48 STOOL_DX
        public static readonly Vector2 WingLo = new Vector2(2.6f, 12.4f);        // :112 WING_LO (interior x, z)
        public static readonly Vector2 WingHi = new Vector2(15.0f, 28.4f);       // :113 WING_HI
        public static readonly Vector2 BackLo = new Vector2(-15.0f, 12.4f);      // :123 BACK_LO
        public static readonly Vector2 BackHi = new Vector2(-2.6f, 30.4f);       // :124 BACK_HI

        /// <summary>layout.gd:143-144 at: room space to world space.</summary>
        public static Vector3 At(Vector3 v)
        {
            return C + v;   // float vector add
        }

        /// <summary>layout.gd:147-151 inside: in the main room, the Rec Room or the Back Room.</summary>
        public static bool Inside(Vector3 pos)
        {
            Vector3 d = pos - C;   // float subtraction
            if (d.Y <= -3.0 || d.Y >= 14.0)
                return false;
            return (Math.Abs(d.X) < Half.X + 0.5 && Math.Abs(d.Z) < Half.Y + 0.5) || InWing(pos) || InBack(pos);
        }

        /// <summary>layout.gd:155-157 in_wing: in the Rec Room.</summary>
        public static bool InWing(Vector3 pos)
        {
            Vector3 d = pos - C;
            return d.X > WingLo.X - 0.5 && d.X < WingHi.X + 0.5 && d.Z > WingLo.Y - 0.6 && d.Z < WingHi.Y + 0.5 && d.Y > -3.0 && d.Y < 14.0;
        }

        /// <summary>layout.gd:161-163 in_back: in the Back Room.</summary>
        public static bool InBack(Vector3 pos)
        {
            Vector3 d = pos - C;
            return d.X > BackLo.X - 0.5 && d.X < BackHi.X + 0.5 && d.Z > BackLo.Y - 0.6 && d.Z < BackHi.Y + 0.5 && d.Y > -3.0 && d.Y < 14.0;
        }

        /// <summary>layout.gd:167-170 wall_box: the hard walls round the whole casino, world space.</summary>
        public static Aabb WallBox()
        {
            Vector3 lo = At(new Vector3((float)(-Half.X - 0.4), -2.0f, (float)(-Half.Y - 0.4)));
            Vector3 hi = At(new Vector3((float)(Half.X + 0.4), 0.0f, (float)(Math.Max(WingHi.Y, BackHi.Y) + 0.4)));
            return new Aabb(lo, hi - lo);
        }

        /// <summary>layout.gd:173-175 on_door: at the cellar doors in the yard.</summary>
        public static bool OnDoor(Vector3 pos)
        {
            Vector3 d = pos - Door;   // Door is world space already, no At
            return Math.Abs(d.X) < DoorSize.X * 0.5 + 0.5 && d.Z > -1.6 && d.Z < 2.0 && d.Y < 2.5;
        }

        /// <summary>layout.gd:178-180 at_exit: on the landing at the top of the stairs.</summary>
        public static bool AtExit(Vector3 pos)
        {
            Vector3 d = pos - At(Exit);
            return Math.Abs(d.X) < 1.6 && Math.Abs(d.Z) < 1.3 && d.Y > -0.5 && d.Y < 2.0;
        }

        /// <summary>layout.gd:183-184 slot_pos: slot machine i, world space.</summary>
        public static Vector3 SlotPos(int i)
        {
            return At(new Vector3((float)SlotX, 0, (float)(SlotZ0 + i * SlotGap)));   // z computed in double, cast once
        }

        /// <summary>layout.gd:187-188 stool_pos: where you stand to play slot machine i.</summary>
        public static Vector3 StoolPos(int i)
        {
            return SlotPos(i) + new Vector3((float)StoolDx, 0, 0);
        }
    }
}
