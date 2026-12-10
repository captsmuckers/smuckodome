using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B1 (P4-CC-07): the animal kit: an animal's filtered move and buttons, when it may attack, the pull
    /// back to the ring's middle, and who can be hit in the Pen (animal players and Pete; Pete is a
    /// <see cref="CcProp"/>, so these take <see cref="CcThing"/>).</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1365-1386 _animal_move: the stick an animal's body gets (charges and dashes steer
        /// themselves, dizzy mirrors left and right, wind-up and slime slow you).</summary>
        public static Vector2 AnimalMove(CcBody p, CcPlayer st, Vector2 m) => throw new NotImplementedException();

        /// <summary>game.gd:1389-1394 _animal_buttons: only {jump}, and not while busy (snails never jump).</summary>
        public static int AnimalButtons(CcPlayer st, int b) => throw new NotImplementedException();

        /// <summary>game.gd:1397-1400 _grounded: the engine's short ray down (CcBody.Grounded).</summary>
        public static bool Grounded(CcBody p) => throw new NotImplementedException();

        /// <summary>game.gd:1608-1609 _attacks_allowed.</summary>
        public static bool AttacksAllowed(CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1613-1616 _home_pull: a pull back toward the middle of the ring.</summary>
        public static Vector3 HomePull(CcThing p, double spd) => throw new NotImplementedException();

        /// <summary>game.gd:1622-1631 _fighters: animal players in the Pen (not in the mud or a tube) and Pete.</summary>
        public static List<CcThing> Fighters(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:1634-1637 _team_of_body: Pete and anything else -1.</summary>
        public static int TeamOfBody(CcCtx c, CcThing? b) => throw new NotImplementedException();

        /// <summary>game.gd:1640-1641 _bpos.</summary>
        public static Vector3 BPos(CcThing b) => b.Pos;

        /// <summary>game.gd:1644-1650 _enemies.</summary>
        public static List<CcThing> Enemies(CcCtx c, CcThing p) => throw new NotImplementedException();

        /// <summary>game.gd:1653-1661 _nearest_enemy.</summary>
        public static CcThing? NearestEnemy(CcCtx c, CcThing p, double maxD) => throw new NotImplementedException();

        /// <summary>game.gd:1665-1674 _contact: the first enemy touching the front of p (charges and dashes).</summary>
        public static CcThing? Contact(CcCtx c, CcThing p, double reach, Vector3 dir) => throw new NotImplementedException();

        /// <summary>game.gd:1677-1686 _in_front.</summary>
        public static List<CcThing> InFront(CcCtx c, CcThing p, double reach, Vector3 dir, double cone) => throw new NotImplementedException();

        /// <summary>game.gd:1690-1695 _near: everybody (any team) near p, except p.</summary>
        public static List<CcThing> Near(CcCtx c, CcThing p, double r) => throw new NotImplementedException();
    }
}
