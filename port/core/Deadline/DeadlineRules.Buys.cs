using System;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-27: buying, game.gd:3613-3646 (doors), 3661-3744 (perks, power, wall guns, giving a weapon). Golden:
    /// deadline_buys/sessions (tools/port_export/deadline_buys.gd); gate: DeadlineBuysTests.Sessions. The door's collider
    /// and look (_door_node 3648) are the engine's: <see cref="DlSeams.DoorNode"/>.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:3613-3630 pay what's left, or chip in $250.</summary>
        public void PayDoor(int pid, int d) => throw new NotImplementedException();

        /// <summary>game.gd:3633-3646</summary>
        public void OpenDoor(int d, int by) => throw new NotImplementedException();

        /// <summary>game.gd:3661-3683</summary>
        public void BuyPerk(int pid, int i) => throw new NotImplementedException();

        /// <summary>game.gd:3686-3689</summary>
        public static int PerkPrice(string pk, bool solo) => throw new NotImplementedException();

        /// <summary>game.gd:3692-3697</summary>
        public void PowerOn(int by) => throw new NotImplementedException();

        /// <summary>game.gd:3700-3733</summary>
        public void BuyWall(int pid, int i) => throw new NotImplementedException();

        /// <summary>game.gd:3736-3744 into a free slot, else it replaces the one in your hands.</summary>
        public void GiveWeapon(DlPlayer s, string wname, bool up = false) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3648 _door_node(d, closed): the door's collider and look (engine).</summary>
        public virtual void DoorNode(int d, bool closed) { }
    }
}
