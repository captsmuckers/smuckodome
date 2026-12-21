using System.Collections;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The tables' S-CBTN client hooks (buttons.gd:351-354 play_zone, :801-821 zone_useful, :897-899 play_label,
    /// :913-918 button_label): the Big Spin's whole wheel is a PLAY zone (aimed at from the stand, past the desk); the lounge
    /// stool's chair is one ("[LMB] Sit"), and not while I sit on it (the ray goes on through); the prize counter's hover name
    /// follows the state (BUY THE DEALER VISOR (5,000 CHIPS), or WEAR / TAKE OFF when an earlier lab bought it). Unity only (Godot's casino_buttons checks the same by hand).</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator Hooks() => Run("casino_hooks", 3, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var B = c.Btn;
            if (lab.At(0.3))
            {
                B.BuildZones();
                y.Respawn(me, SpinTable.StandPos() + new Vec3(1.2f, 0.1f, 0));
            }
            else if (lab.At(0.8))
            {
                var eye = me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                var wheel = L.At(CasinoRoom.Spin) + new Vec3(0, 0.9f, 0);   // (high on the wheel: no desk or button in the way)
                m["spin_zone"] = B.PickNow(eye, wheel - eye, me.Position);
                B.Hover = (string)m["spin_zone"]!;
                m["spin_card"] = B.HoverCard(false)?.Chip ?? "";
                var s = LoungeTable.Seats()[0];
                y.Respawn(me, L.At(s.At + s.Out) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(1.3))
            {
                var s = LoungeTable.Seats()[0];
                var eye = me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                var seat = L.At(s.At) + new Vec3(0, s.H * 0.5f, 0);
                m["stool_zone"] = B.PickNow(eye, seat - eye, me.Position);
                B.Hover = (string)m["stool_zone"]!;
                m["stool_card"] = B.HoverCard(false)?.Chip ?? "";
                string st = c.Me.SeatTid;
                int si = c.Me.SeatIdx;
                c.Me.SeatTid = LoungeTable.Tid;   // (as if the server sat me there)
                c.Me.SeatIdx = 0;
                m["stool_seated"] = B.PickNow(eye, seat - eye, me.Position);
                c.Me.SeatTid = st;
                c.Me.SeatIdx = si;
                var cage = (CageTable)c.Tables[CageTable.Tid];
                B.Hover = CasinoButtons.Key(CageTable.Tid, "p0");
                m["cage_name"] = B.HoverCard(false)?.Name ?? "";
                m["cage_label"] = cage.ButtonLabel("p0");
                B.Hover = "";
                lab.Ok = (string)m["spin_zone"]! == "@spin|" && ((string)m["spin_card"]!).Contains("Play") && (string)m["stool_zone"]! == "@lounge|c0"
                    && ((string)m["stool_card"]!).EndsWith("Sit") && (string)m["stool_seated"]! != "@lounge|c0"
                    && (((string)m["cage_name"]!).StartsWith("BUY THE ") || ((string)m["cage_name"]!).StartsWith("WEAR THE ") || ((string)m["cage_name"]!).StartsWith("TAKE OFF THE ")) && (string)m["cage_name"]! == ((string)m["cage_label"]!).ToUpperInvariant();
                lab.Done = true;
            }
        }, "(Unity only) spin_zone @spin|, spin_card [LMB] Play  THE BIG SPIN, stool_zone @lounge|c0, stool_card [LMB] Sit, stool_seated not c0, cage_name BUY THE ...", prebuilt: true);
    }
}
