using System.Numerics;
using SmuckoDome.Core.Gd;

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
        public void PayDoor(int pid, int d)
        {
            if (S.DoorPaid[d] < 0)
                return;
            var s = S.Pl[pid];
            int price = Floor.Doors[d].Price;
            int rest = price - S.DoorPaid[d];
            long have = s.Money;
            if (have >= rest)
            {
                Spend(pid, rest);
                S.DoorPaid[d] = price;
                s.Chipped = s.Chipped + rest;
                OpenDoor(d, pid);
            }
            else if (have >= 250)
            {
                Spend(pid, 250);
                S.DoorPaid[d] += 250;
                s.Chipped = s.Chipped + 250;
                var p = Host.Body(pid);
                Host.Sound("click", p != null ? p.Pos : Vector3.Zero, 1.0, 1.2);
            }
            else
                Seams.Nope(pid, "NEED $250");
        }

        /// <summary>game.gd:3633-3646</summary>
        public void OpenDoor(int d, int by)
        {
            if (S.DoorPaid[d] < 0)
                return;
            S.DoorPaid[d] = -1;
            Grid.SetDoor(d, true);
            var dd = Floor.Doors[d];
            S.RoomOpen[dd.RoomA] = true;
            S.RoomOpen[dd.RoomB] = true;
            Seams.DoorNode(d, false);
            Vector2 c = Floor.DoorCenter(dd);
            Host.Fx("poof", new Vector3(c.X, 1.0f, c.Y), 1.2);
            Host.Sound("kart_door", new Vector3(c.X, 1.0f, c.Y), 1.0, 1.0);
        }

        /// <summary>game.gd:3661-3683</summary>
        public void BuyPerk(int pid, int i)
        {
            var s = S.Pl[pid];
            string pk = S.Perks[i];
            var have = s.Perks;
            if (have.Contains(pk))
            {
                Seams.Nope(pid, "HAVE IT");
                return;
            }
            bool solo = ShiftN() == 1;
            if (!S.Power && !(solo && pk == "LAZARUS PILLS"))
            {
                Seams.Nope(pid, "NO POWER");
                return;
            }
            if (have.Count >= DeadlineTables.MaxPerks)
            {
                Seams.Nope(pid, GdFormat.F("MAX %d", DeadlineTables.MaxPerks));
                return;
            }
            int price = PerkPrice(pk, solo);
            if (!Spend(pid, price))
            {
                Seams.Nope(pid, GdFormat.F("NEED $%d", price));
                return;
            }
            have.Add(pk);
            S.StatPerks = S.StatPerks + 1;
            if (pk == "BULWARK BITTERS")
            {
                s.Max = 5;
                s.Hp = 5;
            }
            var p = Host.Body(pid);
            Host.Sound("jingle", p != null ? p.Pos : Vector3.Zero, 0.7, 1.5);
        }

        /// <summary>game.gd:3686-3689</summary>
        public static int PerkPrice(string pk, bool solo)
        {
            if (pk == "LAZARUS PILLS" && solo)
                return 500;
            return DeadlineTables.PerkInfos[pk].Price;
        }

        /// <summary>game.gd:3692-3697</summary>
        public void PowerOn(int by)
        {
            S.Power = true;
            Host.Announce("POWER ON", true);
            if (S.Pl.Has(by))
                S.Pl[by].Power = true;
            Host.Sound("kart_charge", new Vector3(Floor.Breaker.X, 1.5f, Floor.Breaker.Y), 1.2, 0.8);
        }

        /// <summary>game.gd:3700-3733</summary>
        public void BuyWall(int pid, int i)
        {
            var s = S.Pl[pid];
            var p = Host.Body(pid);
            Vector3 at = p != null ? p.Pos : Vector3.Zero;
            string wname = Floor.WallBuys[i].Name;
            var spec = DeadlineTables.Weapons[wname];
            int specPrice = spec.Price ?? 0;
            if (wname == "FRAG GRENADES")
            {
                if (s.Nades >= DeadlineTables.NadeMax)
                    Seams.Nope(pid, "FULL");
                else if (Spend(pid, specPrice))
                {
                    s.Nades = DeadlineTables.NadeMax;
                    Host.Sound("click", at, 1.0, 1.0);
                }
                else
                    Seams.Nope(pid, GdFormat.F("NEED $%d", specPrice));
                return;
            }
            int owned = -1;
            for (int k = 0; k < s.Slots.Count; k++)
                if (s.Slots[k].W == wname)
                    owned = k;
            if (owned >= 0)
            {
                int price = s.Slots[owned].Up ? DeadlineTables.CopyRefill : (spec.Refill ?? 0);
                if (Full(s.Slots[owned]))
                {
                    Seams.Nope(pid, "FULL");
                    return;
                }
                if (Spend(pid, price))
                {
                    Fill(s.Slots[owned]);
                    Host.Sound("click", at, 1.0, 1.0);
                }
                else
                    Seams.Nope(pid, GdFormat.F("NEED $%d", price));
                return;
            }
            if (Spend(pid, specPrice))
            {
                Seams.GiveWeapon(s, wname);
                Host.Sound("jingle", at, 0.6, 1.3);
            }
            else
                Seams.Nope(pid, GdFormat.F("NEED $%d", specPrice));
        }

        /// <summary>game.gd:3736-3744 into a free slot, else it replaces the one in your hands.</summary>
        public void GiveWeapon(DlPlayer s, string wname, bool up = false)
        {
            var w = Weapon(wname, up);
            var slots = s.Slots;
            s.Rl = 0.0;
            if (slots.Count < NSlots(s))
            {
                slots.Add(w);
                s.Cur = slots.Count - 1;
            }
            else
                slots[s.Cur] = w;
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3648 _door_node(d, closed): the door's collider and look (engine).</summary>
        public virtual void DoorNode(int d, bool closed) { }
    }
}
