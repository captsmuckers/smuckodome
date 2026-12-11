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
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:147-151 inside: in the main room, the Rec Room or the Back Room.</summary>
        public static bool Inside(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:155-157 in_wing: in the Rec Room.</summary>
        public static bool InWing(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:161-163 in_back: in the Back Room.</summary>
        public static bool InBack(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:167-170 wall_box: the hard walls round the whole casino, world space.</summary>
        public static Aabb WallBox()
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:173-175 on_door: at the cellar doors in the yard.</summary>
        public static bool OnDoor(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:178-180 at_exit: on the landing at the top of the stairs.</summary>
        public static bool AtExit(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:183-184 slot_pos: slot machine i, world space.</summary>
        public static Vector3 SlotPos(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>layout.gd:187-188 stool_pos: where you stand to play slot machine i.</summary>
        public static Vector3 StoolPos(int i)
        {
            throw new NotImplementedException();
        }
    }
}
