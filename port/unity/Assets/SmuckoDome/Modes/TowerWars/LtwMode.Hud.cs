using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.UI;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-25 / 26 / 35 (section 7 item #10, the HUD half): Line Tower Wars' HUD on this peer. Every 0.1 s the client
    /// model (Cl, the grids, CIt / CEl / CRush, each yard's pests coming) goes into Core's LtwClient with the HUD's own
    /// state (the selection, the card page, the send tier, the placing slot), and LtwRules.View (line_tower_wars.gd _view)
    /// makes the dictionary TwHud draws. Card presses come back through CmdLocal (line_tower_wars.gd _cmd_local): upgrade /
    /// sell / branch on the selection or the group, select all like it, deselect, the page and tier tabs locally, research
    /// and sends as requests. The race pick, the cursor / ghost / placing on the lawn and the tooltips are their own cards.
    /// </summary>
    public sealed partial class LtwMode
    {
        public const int MANY_MAX = 64;   // line_tower_wars.gd:61
        public TwHud? TwUi;
        protected override TwHud? Hud1 => TwUi;
        /// <summary>The race pick card (P4-TW-28; null on a dedicated server).</summary>
        public TwRaceCard? RaceCard;
        /// <summary>The HUD's client model (rebuilt every 0.1 s) and the view it last drew.</summary>
        public readonly LtwClient UiCl = new LtwClient();
        public GdDict<string, object?>? UiView;
        public int UiSel = -1, UiPage, UiTier;
        public List<int> UiMany = new List<int>();
        public readonly GdDict<int, bool> UiTierSeen = new GdDict<int, bool> { [0] = true };
        /// <summary>line_tower_wars.gd _busy_at: per yard, cell -&gt; (when its work started, seconds it takes) (local clock).</summary>
        readonly Dictionary<(int, int), (double At, double Secs)> _busyAt = new Dictionary<(int, int), (double, double)>();
        double _uiT;

        /// <summary>ltw_hud.gd:1010-1021 _set_on: while the Tower Wars HUD is up it replaces the shared HUD's title, clock and
        /// lines (the title showed through the top strip: playtest 2026-12-17).</summary>
        public override bool OwnTopBar => TwUi != null && UiView != null && UiView.Count > 0;

        public override IReadOnlyList<ModeHudPanel> HudPanels()
        {
            if (TwUi == null)
                return base.HudPanels();
            var o = new List<ModeHudPanel>(TwUi.Panels());
            if (RaceCard != null)
                o.Add(RaceCard.Panel());
            return o;
        }

        /// <summary>line_tower_wars.gd:2812-2830 (the HUD half): every window (not a dedicated server).</summary>
        void HudSetup()
        {
            if (Game.Roster.Dedicated || TwUi != null)
                return;
            TwUi = new TwHud
            {
                View = () => UiView,
                Coming = ComingNow,
                Command = CmdLocal,
                CursorOn = () => CursorMode,
                KeysLive = () => UnityEngine.Application.isFocused && CPick < 0,
            };
            CursorSetup();   // (P4-TW-30: the RTS cursor, LtwMode.Cursor.cs)
            // line_tower_wars.gd:2846-2865: the race card (each race's five gadgets: name, role)
            RaceCard = new TwRaceCard((r, s) => LtwRules.KindFor(r, s), k => (string)T.Towers[k]["name"]!, (r, s) => T.Role[LtwRules.KindFor(r, s)], r => Races.Slots)
            {
                Chosen = Pick,
                KeysLive = () => UnityEngine.Application.isFocused,
            };
        }

        /// <summary>The vermin on their way to my alley, the biggest kinds first.</summary>
        List<(int, int)> ComingNow()
        {
            var o = new List<(int, int)>();
            int li = MyLaneUi();
            if (li >= 0 && li < Cl.Count)
                for (int k = Cl[li].Coming.Length - 1; k >= 0 && o.Count < TwHud.ComingMax; k--)
                    if (Cl[li].Coming[k] > 0)
                        o.Add((k, Cl[li].Coming[k]));
            return o;
        }

        static double UiNow => UnityEngine.Time.realtimeSinceStartupAsDouble;

        /// <summary>line_tower_wars.gd:2239-2244: a cell that starts work is stamped (the card's work bars).</summary>
        void StampBusy(int i, byte[] busy, byte[] lvls)
        {
            for (int c = 0; c < busy.Length; c++)
            {
                if (busy[c] == 0)
                    _busyAt.Remove((i, c));
                else if (i >= VisBusy.Count || VisBusy[i].Length <= c || busy[c] != VisBusy[i][c] || !_busyAt.ContainsKey((i, c)))
                    _busyAt[(i, c)] = (UiNow, busy[c] == 1 ? T.BuildT : T.UpT[Math.Min(lvls[c] + 1, 4)]);
            }
        }

        /// <summary>line_tower_wars.gd:2422-2426 work_left.</summary>
        public double WorkLeft(int li, int c) => _busyAt.TryGetValue((li, c), out var w) ? Math.Max(0.0, w.Secs - (UiNow - w.At)) : 0.0;

        public int MyLaneUi() => LaneOfPidAny(Game.Net.MyId);

        /// <summary>The client model into Core's LtwClient (the _cl rows: Pk = stock / refill / research / research left /
        /// gadgets / race + 1).</summary>
        void FillUiClient()
        {
            var v = UiCl;
            int nk = T.Creeps.Length, ns = Races.Slots;
            v.Cl.Clear();
            v.Cc.Clear();
            foreach (var r in Cl)
            {
                var row = new LtwClRow { Pid = r.Pid, Name = r.Name, Lives = r.Lives, Alive = r.Alive, Gold = r.Gold, Inc = r.Income, Target = r.Target, Path10 = r.PathLen10 };
                var pk = r.Pk;
                int o = 0;
                for (int k = 0; k < nk; k++) row.Stock.Add(o < pk.Length ? pk[o++] : 0);
                for (int k = 0; k < nk; k++) row.Refill.Add(o < pk.Length ? pk[o++] : 0);
                for (int s = 0; s < ns; s++) row.Res.Add(o < pk.Length ? pk[o++] : 0);
                for (int s = 0; s < ns; s++) row.ResLeft.Add(o < pk.Length ? pk[o++] : 0);
                row.Towers = o < pk.Length ? pk[o++] : 0;
                row.Race = (o < pk.Length ? pk[o] : 0) - 1;
                v.Cl.Add(row);
                var cc = new long[nk];
                for (int k = 0; k < nk && k < r.Coming.Length; k++)
                    cc[k] = r.Coming[k];
                v.Cc.Add(cc);
            }
            v.VisKinds.Clear(); v.VisKinds.AddRange(VisKinds);
            v.VisLvls.Clear(); v.VisLvls.AddRange(VisLvls);
            v.VisBusy.Clear(); v.VisBusy.AddRange(VisBusy);
            v.MyLane = MyLaneUi();
            v.Placing = TwUi?.Placing ?? -1;
            v.Sel = UiSel;
            v.Many = UiMany;
            v.Page = UiPage;
            v.Tier = UiTier;
            v.TierSeen = UiTierSeen;
            v.UsingPad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            v.Cel = CEl;
            v.Cit = CIt;
            v.Crush = CRush;
            v.WorkLeft = WorkLeft;
        }

        /// <summary>line_tower_wars.gd:3243-3266 (the HUD half of _ui_tick, every 0.1 s): the view (the race card owns the
        /// screen while picking: no view then).</summary>
        void HudTick(double dt)
        {
            if (TwUi == null)
                return;
            TwUi.Tick(dt);
            RaceCard?.Tick();   // (every frame: its keys are "pressed this frame")
            CursorTick(dt);
            _uiT -= dt;
            if (_uiT > 0.0)
                return;
            _uiT = 0.1;
            RaceTick();
            if (Cl.Count == 0 || CPick >= 0)
            {
                UiView = null;
                TwUi.Placing = -1;
                return;
            }
            FillUiClient();
            int li = UiCl.MyLane;
            if (li >= 0 && (UiSel >= VisKinds[li].Length || (UiSel >= 0 && VisKinds[li][UiSel] == 0)))
            {
                UiSel = -1;   // (it was sold / knocked down)
                UiMany.Clear();
            }
            UiCl.Flashes.Clear();
            UiView = LtwRules.View(UiCl, li, Game.PlayersByPeer.ContainsKey(Game.Net.MyId));
            UiMap = MapNow();
            for (int i = 0; i < Cl.Count; i++)
                TwUi.RowLives(i, Cl[i].Lives);
            foreach (var f in UiCl.Flashes)
                TwUi.Flash(f);
        }

        /// <summary>line_tower_wars.gd:3255-3263: the race card while the pick runs: everyone's picks (bots' names without
        /// "Bot "), my race, the seconds left (a spectator: hidden).</summary>
        void RaceTick()
        {
            if (RaceCard == null)
                return;
            int li = MyLaneUi();
            var picks = new List<(string, SmuckoDome.Core.Gd.Rgba, int)>();
            for (int i = 0; i < Cl.Count; i++)
                if (RaceOf(i) >= 0)
                    picks.Add((Cl[i].Name.StartsWith("Bot ") ? Cl[i].Name.Substring(4) : Cl[i].Name, T.LaneColors[i % T.LaneColors.Length], RaceOf(i)));
            RaceCard.Show(CPick >= 0 && li >= 0 ? CPick : -1, RaceOf(li), picks);
        }

        /// <summary>line_tower_wars.gd:2981-3013 _cmd_local: what a card action does.</summary>
        public void CmdLocal(int a)
        {
            const int ABranchB = LtwHudIds.ABranchB, AResearch = LtwHudIds.AResearch;
            int cells = G.Cols * G.Rows;
            if ((a == TwHud.A_UPGRADE || a == TwHud.A_SELL || a == ABranchB) && UiMany.Count > 1)
            {
                var cs = new int[UiMany.Count];
                for (int i = 0; i < cs.Length; i++)
                    cs[i] = a != ABranchB ? UiMany[i] : UiMany[i] + cells;
                ReqMany(a == ABranchB ? TwHud.A_UPGRADE : a, cs);
                if (a == TwHud.A_SELL)
                {
                    UiSel = -1;
                    UiMany.Clear();
                }
            }
            else if (a == TwHud.A_UPGRADE || a == TwHud.A_SELL)
            {
                if (UiSel >= 0)
                {
                    int li = MyLaneUi();
                    bool cancelUp = a == TwHud.A_SELL && li >= 0 && VisBusy[li][UiSel] == 2;
                    Req(a, UiSel);
                    if (a == TwHud.A_SELL && !cancelUp)
                        UiSel = -1;
                }
            }
            else if (a == ABranchB)
            {
                if (UiSel >= 0)
                    Req(TwHud.A_UPGRADE, UiSel + cells);
            }
            else if (a == TwHud.A_ALL)
                SelectLike();
            else if (a == TwHud.A_DESELECT)
            {
                UiSel = -1;
                UiMany.Clear();
                UiPage = 0;
            }
            else if (a >= TwHud.A_PAGE && a < TwHud.A_PAGE + 2)
            {
                UiPage = a - TwHud.A_PAGE;
                UiSel = -1;
            }
            else if (a > AResearch && a <= AResearch + Races.Slots)
                Req(a, 0);
            else if (a >= TwHud.A_SEND && a < TwHud.A_SEND + T.TierN)
                Req(a, UiTier);   // (the slot + the tier tab: the server picks the kind)
            else if (a >= TwHud.A_TIER && a < TwHud.A_TIER + T.Tiers)
            {
                UiTier = a - TwHud.A_TIER;
                UiTierSeen[UiTier] = true;
            }
            _uiT = 0.0;   // (redraw at once)
        }

        /// <summary>line_tower_wars.gd:3033-3041 _select_like (A_ALL): every gadget of yours like the selected one.</summary>
        void SelectLike()
        {
            int li = MyLaneUi();
            if (li < 0 || UiSel < 0 || VisKinds[li][UiSel] == 0)
                return;
            var o = new List<int> { UiSel };
            for (int c = 0; c < G.Cols * G.Rows; c++)
                if (c != UiSel && VisKinds[li][c] == VisKinds[li][UiSel] && VisLvls[li][c] == VisLvls[li][UiSel] && o.Count < MANY_MAX)
                    o.Add(c);
            UiMany = o.Count > 1 ? o : new List<int>();
        }
    }
}
