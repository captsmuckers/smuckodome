using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using UnityEngine;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using F = SmuckoDome.Core.Modes.NeighborSiege.SiegeFlags;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:2787-3004 (card P4-NS-12): the on-screen layer every client builds: each team's allowance and
    /// upgrade chips under its HP bar (PATCH n/3, RELOAD, SPIKED, BRACE when ready after the build), the phase under the
    /// clock (BUILD YOUR HUT · n s / SIEGE), the prompt pill led by my team and role (_cl_role: GUNNER / CARRYING / BUILDER /
    /// CREW). All from the synced catapult flags. The state is kept as data (UiRole, UiMoney, UiChips, UiPhase), refreshed at
    /// 10 Hz like Godot's; drawn with IMGUI (S-UI-MODE placeholder for the Control nodes).
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        public string UiRole = "", UiPhase = "";
        public readonly string[] UiMoney = { "", "" };
        public readonly List<string>[] UiChips = { new List<string>(), new List<string>() };
        public bool UiVisible;
        double _uiT;

        /// <summary>neighbor_siege.gd:2944-2995 _ui_tick.</summary>
        void UiTick(double dt)
        {
            UiVisible = ClBase[0] != null;
            if (!UiVisible)
                return;
            var me = Cv.Me;
            int myT = me != null ? F.ClTeam(me) : 0;
            int mf = F.ClFlags(Cv, myT);
            _uiT -= dt;
            if (_uiT > 0.0)
                return;
            _uiT = 0.1;
            if (me != null)
                UiRole = TeamNames[myT] + "  ·  " + F.ClRole(me, myT, mf);
            for (int t = 0; t < 2; t++)
            {
                int fl = F.ClFlags(Cv, t);
                UiMoney[t] = GdFormat.F("$%d", (long)((fl >> 8) & 1023));
                var chips = UiChips[t];
                chips.Clear();
                int np = (fl >> 29) & 3;
                if (np > 0)
                    chips.Add(GdFormat.F("PATCH %d/%d", (long)np, (long)R.PatchMax));
                if ((fl & (1 << 26)) != 0)
                    chips.Add("RELOAD");
                if ((fl & (1 << 27)) != 0)
                    chips.Add("SPIKED");
                if ((fl & 32) == 0 && (fl & (1 << 28)) != 0)
                    chips.Add("BRACE");
            }
            int build = ClArm[0] != null ? (ClArm[0]!.NetFlags >> 16) & 63 : 0;
            if ((mf & 32) != 0)
                UiPhase = build > 0 ? GdFormat.F("BUILD YOUR HUT  ·  %d s", (long)build) : "BUILD YOUR HUT";
            else
                UiPhase = "SIEGE  ·  knock their tower down";
        }

        void OnGUI()
        {
            if (!UiVisible || Game == null || Game.Roster.Dedicated)
                return;
            float w = Screen.width, h = Screen.height;
            var gold = new Color(1, 0.85f, 0.25f);
            var old = GUI.color;
            var st = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            for (int t = 0; t < 2; t++)
            {
                GUI.color = gold;
                string row = t == 0 ? string.Join(" ", UiChips[0]) + "  " + UiMoney[0] : UiMoney[1] + "  " + string.Join(" ", UiChips[1]);
                GUI.Label(new Rect(t == 0 ? w * 0.5f - 330 : w * 0.5f + 70, 88, 260, 24), row,
                    new GUIStyle(st) { alignment = t == 0 ? TextAnchor.UpperRight : TextAnchor.UpperLeft });
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(w * 0.5f - 170, 118, 340, 24), UiPhase, new GUIStyle(st) { alignment = TextAnchor.UpperCenter, fontSize = 16 });
            if (UiRole != "")
                GUI.Label(new Rect(w * 0.5f - 200, h - 104, 400, 30), UiRole, new GUIStyle(st) { alignment = TextAnchor.UpperCenter, fontSize = 15 });
            GUI.color = old;
        }
    }
}
