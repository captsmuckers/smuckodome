using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-25 / 26 / 39 (section 7 item #11, the HUD half): Team Line Tower Wars' HUD on this peer. Every 0.25 s the
    /// towers this peer sees (frozen props with their "tw" data) become _occ and the work bars' _busy_seen
    /// (team_line_tower_wars.gd 2518-2541 _client_tick); every 0.1 s the state message and the text part go through Core's
    /// UnpackState into a TltwClient with the HUD's state, and TltwRules.View (_view) makes the dictionary TwHud draws.
    /// Card presses come back through CmdLocal (2735-2779 _cmd_local).
    /// </summary>
    public sealed partial class TltwMode
    {
        public TwHud? TwUi;
        protected override TwHud? Hud1 => TwUi;
        public TwRaceCard? RaceCard;
        static readonly string[] Role0 = { "cheap blocker, hits flyers", "slows everything near", "big damage, ground only", "throws pests back" };   // :167 TOWER_ROLE0
        static string Cap1(string t) => t == "" ? t : t.Substring(0, 1).ToUpperInvariant() + t.Substring(1);
        public readonly TltwClient UiCl = new TltwClient();
        public GdDict<string, object?>? UiView;
        public int UiSel = -1, UiPage, UiTPage, UiTier;
        public List<int> UiMany = new List<int>();
        public readonly GdDict<int, bool> UiTierSeen = new GdDict<int, bool> { [0] = true };
        /// <summary>_occ: L * N + ci -&gt; [L, ci, k, lvl, owner yard, busy].</summary>
        public readonly GdDict<int, int[]> UiOcc = new GdDict<int, int[]>();
        readonly Dictionary<int, (double At, double Secs, int B)> _busySeen = new Dictionary<int, (double, double, int)>();
        double _uiT, _occT;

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

        void HudSetup()
        {
            if (Game.Roster.Dedicated || TwUi != null)
                return;
            TwUi = new TwHud
            {
                Team = true,
                View = () => UiView,
                Coming = ComingNow,
                Command = CmdLocal,
                CursorOn = () => CursorMode,
                KeysLive = () => UnityEngine.Application.isFocused && Cs.Pick < 0,
            };
            CursorSetup();   // (P4-TW-30: the RTS cursor, TltwMode.Cursor.cs)
            // team_line_tower_wars.gd:2645-2660: the race card (each race's gadgets: name, role)
            RaceCard = new TwRaceCard((r, s) => TltwRules.KindFor(r, s), k => (string)T.Towers[k]["name"]!,
                (r, s) => Cap1(r == 0 ? Role0[s] : Races.Towers[r - 1][s].Tip), TltwRules.RaceSlots)
            {
                Team = true,
                Chosen = Pick,
                KeysLive = () => UnityEngine.Application.isFocused,
            };
        }

        /// <summary>The vermin in my alley, the biggest kinds first (those still at the gate aren't told by kind).</summary>
        List<(int, int)> ComingNow()
        {
            var n = new int[T.Creeps.Length];
            if (Cs.HasMe)
                foreach (var v in _cv.Values)
                    if (v.K < n.Length && G.LaneAt(v.Pos.X) == Cs.MeL)
                        n[v.K]++;
            var o = new List<(int, int)>();
            for (int k = n.Length - 1; k >= 0 && o.Count < TwHud.ComingMax; k--)
                if (n[k] > 0)
                    o.Add((k, n[k]));
            return o;
        }

        static double UiNow => UnityEngine.Time.realtimeSinceStartupAsDouble;

        /// <summary>team_line_tower_wars.gd 2518-2541: _occ from the tower props, _busy_seen, the group trimmed.</summary>
        void OccTick()
        {
            UiOcc.Clear();
            foreach (var e in Game.Entities.Values())
                if (e is PropBody pb && pb.Valid && pb.Data.TryGetValue("tw", out var v) && v is List<object?> l && l.Count >= 6)
                {
                    var tw = new int[6];
                    for (int i = 0; i < 6; i++)
                        tw[i] = (int)GdVar.Int(l[i]);
                    UiOcc[tw[0] * G.N + tw[1]] = tw;
                }
            foreach (var key in new List<int>(_busySeen.Keys))
                if (!UiOcc.Has(key) || Busy(key) != _busySeen[key].B)
                    _busySeen.Remove(key);
            foreach (var kv in UiOcc)
            {
                int b = Busy(kv.Key);
                if (b != 0 && !_busySeen.ContainsKey(kv.Key))
                    _busySeen[kv.Key] = (UiNow, b == 1 ? T.BuildT : T.UpT[Math.Min(kv.Value[3] + 1, 4)], b);
            }
            if (UiMany.Count > 0)
            {
                UiMany = UiMany.FindAll(k => UiOcc.Has(k));
                if (UiMany.Count <= 1)
                    UiMany.Clear();
            }
        }

        int Busy(int key) => UiOcc.Has(key) && UiOcc[key].Length > 5 ? UiOcc[key][5] : 0;

        /// <summary>The work bars: seconds of work left at key (the local clock).</summary>
        public double WorkLeft(int key) => _busySeen.TryGetValue(key, out var w) ? Math.Max(0.0, w.Secs - (UiNow - w.At)) : 0.0;

        /// <summary>The state message + the text part -&gt; the client state (UnpackState) -&gt; TltwClient.</summary>
        void FillUiClient(IPlayer? me)
        {
            var c = Cs;
            var d = new TltwClientState
            {
                Ln = (int[])c.Ln.Clone(), TeamPacked = (int[])c.Team.Clone(), Ts = c.Ts, IncT = c.IncT, Unl = (int[])c.Unl.Clone(), PartyUnl = c.PartyUnl,
                WaveT = c.WaveT, WaveN = c.WaveN, Party = c.Party, El = c.El, Pick = c.Pick >= 0 ? c.Pick : (long?)null,
            };
            long my = Game.Net.MyId;
            if (c.HasMe)
            {
                var row = new TltwMeRow { Gold = c.MeGold, Inc = c.MeInc, Kit = c.MeKit, L = c.MeL, Stock = (byte[])c.MeStock.Clone(), Refill = (byte[])c.MeRefill.Clone(), Race = c.MeRace };
                foreach (var r in c.MeRes) row.Res.Add(r);
                foreach (var r in c.MeResLeft) row.ResLeft.Add(r);
                d.Me[my] = row;
            }
            var text = new TltwText();
            foreach (var (l, nm) in CText.Names) text.Names[l] = nm;
            foreach (var (l, lg) in CText.Logs) text.Logs[l] = new List<string>(lg);
            text.Feed.AddRange(CText.Feed);
            var v = UiCl;
            v.Cs = TltwRules.UnpackState(d, text);
            v.Occ = UiOcc;
            v.MyId = my;
            v.HasBody = me != null;
            v.BodyPid = me != null ? me.PeerId : 0;
            v.BodyTeam = me != null ? me.Team : -1;
            v.Placing = TwUi?.Placing ?? -1;
            v.Sel = UiSel;
            v.Many = UiMany;
            v.Tier = UiTier;
            v.TierSeen = UiTierSeen;
            v.Page = UiPage;
            v.TPage = UiTPage;
            v.UsingPad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            v.WorkLeft = WorkLeft;
            var lanes = v.Cs.Lanes;
            v.PnameOf = pid =>
            {
                if (pid > 0 && Game.Roster.Players.TryGetValue((int)pid, out var re))
                    return re.Name;
                if (lanes != null)
                    foreach (var kv in lanes)
                        if (kv.Value.Pid == pid)
                            return kv.Value.Name;
                return "someone";
            };
        }

        /// <summary>team_line_tower_wars.gd 3171-3193 (the HUD half of _ui_tick): the view (the race card owns the screen
        /// while picking).</summary>
        void HudTick(double dt)
        {
            if (TwUi == null)
                return;
            TwUi.Tick(dt);
            RaceCard?.Tick();   // (every frame: its keys are "pressed this frame")
            CursorTick(dt);
            _occT -= dt;
            if (_occT <= 0.0)
            {
                _occT = 0.25;
                OccTick();
            }
            _uiT -= dt;
            if (_uiT > 0.0)
                return;
            _uiT = 0.1;
            if (StatesSeen == 0)
            {
                UiView = null;
                return;
            }
            Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me);
            if (me != null && !me.Valid)
                me = null;
            if (Cs.Pick >= 0)
            {
                FillUiClient(me);   // (the yards' races for the chips)
                RaceTick();
                UiView = null;
                TwUi.Placing = -1;
                return;
            }
            RaceCard?.Show(-1, -1, System.Array.Empty<(string, SmuckoDome.Core.Gd.Rgba, int)>());
            if (UiSel >= 0 && !UiOcc.Has(UiSel))
                UiSel = -1;
            FillUiClient(me);
            int laneAt = me != null ? G.LaneAt(me.Position.X) : -1;
            UiView = TltwRules.View(UiCl, laneAt);
            UiMap = MapNow();
            int head = 0;
            if (UiView.Get("board", null) is GdDict<string, object?> bd && bd.Get("rows", null) is System.Collections.IList rows)
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i] is GdDict<string, object?> r && r.Get("head", false) is bool h && h)
                        TwUi.RowLives(i, CTeamLives(head++));   // (a team's own row)
        }

        /// <summary>team_line_tower_wars.gd 3175-3190: the race card while the pick runs (my race from my yard's row).</summary>
        void RaceTick()
        {
            if (RaceCard == null)
                return;
            int myR = -1;
            var picks = new List<(string, SmuckoDome.Core.Gd.Rgba, int)>();
            if (UiCl.Cs.Lanes != null)
                foreach (var kv in UiCl.Cs.Lanes)
                {
                    var row = kv.Value;
                    if (row.Race >= 0)
                        picks.Add((row.Name.StartsWith("Bot ") ? row.Name.Substring(4) : row.Name, TeamColors[kv.Key / G.MaxLanes], row.Race));
                    if (row.Pid == Game.Net.MyId)
                        myR = row.Race;
                }
            RaceCard.Show(Cs.HasMe ? Cs.Pick : -1, myR, picks);
        }

        /// <summary>team_line_tower_wars.gd 2735-2779 _cmd_local.</summary>
        public void CmdLocal(int a)
        {
            int branch = TltwIds.ABranchB, off = 2 * G.MaxLanes * G.N;
            if ((a == TwHud.A_UPGRADE || a == TwHud.A_SELL || a == branch) && UiMany.Count > 1)
            {
                var keys = new int[UiMany.Count];
                for (int i = 0; i < keys.Length; i++)
                    keys[i] = a != branch ? UiMany[i] : UiMany[i] + off;
                ReqMany(a == branch ? TwHud.A_UPGRADE : a, keys);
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
                    bool cancelUp = a == TwHud.A_SELL && Busy(UiSel) == 2;
                    Req(a, UiSel);
                    if (a == TwHud.A_SELL && !cancelUp)
                        UiSel = -1;
                }
            }
            else if (a == branch)
            {
                if (UiSel >= 0)
                    Req(TwHud.A_UPGRADE, UiSel + off);
            }
            else if (a == TwHud.A_ALL)
                SelectLike();
            else if (a == TwHud.A_DESELECT)
            {
                UiSel = -1;
                UiMany.Clear();
                UiTPage = 0;
            }
            else if (a >= TwHud.A_PAGE && a < TwHud.A_PAGE + 2)
                UiPage = a - TwHud.A_PAGE;
            else if (a >= TwHud.A_PAGE + 2 && a < TwHud.A_PAGE + 4)
            {
                UiTPage = a - TwHud.A_PAGE - 2;
                UiSel = -1;
            }
            else if (a >= TltwIds.AResearch && a < TltwIds.AResearch + Races.Slots)
                Req(a, 0);
            else if (a >= TwHud.A_SEND && a < TwHud.A_SEND + T.TierN)
                Req(a, UiTier);
            else if (a >= TwHud.A_TIER && a < TwHud.A_TIER + TltwIds.TierNames.Length)
            {
                UiTier = a - TwHud.A_TIER;
                UiTierSeen[UiTier] = true;
            }
            else if (a >= TltwIds.AHoa && a < TltwIds.AHoa + 4)
                Req(a, 0);
            _uiT = 0.0;
        }

        /// <summary>team_line_tower_wars.gd 2895-2903 _select_like.</summary>
        void SelectLike()
        {
            if (UiSel < 0 || !UiOcc.Has(UiSel))
                return;
            int L = UiSel / G.N;
            var o = new List<int> { UiSel };
            foreach (var kv in UiOcc)
                if (kv.Key != UiSel && kv.Key / G.N == L && kv.Value[2] == UiOcc[UiSel][2] && kv.Value[3] == UiOcc[UiSel][3] && o.Count < ManyMax)
                    o.Add(kv.Key);
            UiMany = o.Count > 1 ? o : new List<int>();
        }
    }
}
