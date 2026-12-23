using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// P4-S-AIM-03 (player.gd:2041-2092 _send_hand / _c_hand): the server tells a holder's screen what their hands are doing,
    /// every third tick while they hold something (or are held: MASH), and once more when that stops. Bots get nothing.
    /// The client keeps <see cref="Hand"/> and its <see cref="HandFx"/> draws it (S-AIM-04).
    /// </summary>
    public sealed partial class PlayerBody
    {
        /// <summary>Own player, client side: what the server says the hands are doing (null = nothing yet).</summary>
        public HandMsg? Hand;
        public HandFx? Fx;
        /// <summary>(labs) hand messages sent by the server for this body.</summary>
        public int HandsSent;
        int _handN;
        bool _handOn;

        /// <summary>player.gd:2045-2083 _send_hand (server).</summary>
        void SendHand()
        {
            if (!(Game.Roster is Roster ro) || !ro.Players.Has(PeerId) || !ro.IsPeer(PeerId) && PeerId != 1)
                return;
            _handN++;
            var t = GrabTarget as EntityBase;
            bool holding = t != null && t.Valid;
            double mash = _heldTick >= _frame - 1 ? _heldFrac : -1.0;
            bool on = holding || mash >= 0.0;
            if (!on && !_handOn)
                return;
            if (on && _handN % 3 != 0)
                return;
            _handOn = on;
            var h = new HandMsg { Gm = holding ? GrabMode : 0, Mash = (float)mash };
            if (holding && HoldOnly(t))
                h.Ho = true;   // hold-to-hang-on only (prompt: no "tap to keep it")
            if (holding && !t!.Meta.ContainsKey("tool"))
            {
                if (Charge >= 0.0)
                {
                    double c = GdMath.Clamp(Charge / ChargeT, 0.0, 1.0);
                    var p0 = t.Position;
                    var v0 = ThrowVelocity(c, t);
                    h.HasArc = true;
                    h.ArcP0 = p0;
                    h.ArcV0 = v0;
                    h.ArcLand = ThrowLanding(p0, v0, t);
                    h.ArcC = (float)c;
                }
                else if (GrabMode == 3)
                {
                    // humans: the plan this tick's grab used (with the ghost hysteresis); bots: plan now
                    var pl = Scripted ? PlacePlan(t) : _plan;
                    if (pl != null)
                    {
                        bool ok = Scripted ? pl.Ok : GhostOk();
                        string why = pl.Why;
                        if (!ok && why == "")
                            why = "No room";
                        var box = pl.Box.Size != Vec3.Zero ? pl.Box : LocalBox(t, real: true);
                        h.HasGhost = true;
                        h.GhostPos = pl.Pos;
                        h.GhostRot = pl.Rot;
                        h.BoxPos = box.Position;
                        h.BoxSize = box.Size;
                        h.GhostOk = ok;
                        h.Why = ok ? "" : why;
                    }
                }
            }
            HandsSent++;
            if (PeerId == Game.Net.MyId)
                ShowHand(h);
            else
                Game.Net.ToPeer(PeerId, h, Delivery.UnreliableOrdered);
        }

        /// <summary>player.gd:2085-2092 _c_hand (own player): keep it; the hand fx draws it where something draws.</summary>
        public void ShowHand(HandMsg h)
        {
            Hand = h;
            if (Game.Roster.Dedicated)
                return;
            if (Fx == null)
                Fx = HandFx.Make(this);
            Fx.Show(h);
        }
    }
}
