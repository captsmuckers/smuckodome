using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Card P4-PB-19: scripts/modes/paintball/pb_ui.gd, the paintball HUD. What it shows is computed into
    /// <see cref="HudModel"/> every frame (the crosshair gap from my spread, red over an enemy, the reload ring; health
    /// with the regen "+"; the magazine (predicted), reserve, weapon name, low / NO PAINT / RELOADING; the top bar:
    /// points, round, clock, overtime, alive pips, the problem chips; the kill feed; the board between rounds or after
    /// I go out; the leaf blower's GUST warning; floating damage numbers; hurt arcs). Drawn by OnGUI when something
    /// draws (placeholder look, TODO-L2: the pb_ui.gd panels and icons). The top bar's numbers come from the mode's
    /// hud() on the host; a client has no hud dictionary until game.gd's _c_hud is ported (S-UI-HUD), so it shows
    /// the alive pips it knows from the state packets.
    /// </summary>
    public sealed partial class PaintballMode
    {
        public sealed class HudView
        {
            public bool Alive;
            public double GapPx;
            public bool OverEnemy, Reloading;
            public double ReloadF;
            public int Hp;
            public bool Regen, HpLow;
            public string Weapon = "";
            public int Mag, Res, Cap;
            public bool MagLow;
            public string AmmoChip = "";
            public string RoundText = "", Clock = "";
            public int[] Points = { 0, 0 }, AliveN = { 0, 0 }, TeamN = { 0, 0 };
            public List<string> Problems = new List<string>();
            public List<string> FeedLines = new List<string>();
            public bool Board, Gust;
            public List<string> BoardLines = new List<string>();
            public int Numbers, HurtArcs;
        }

        public readonly HudView HudModel = new HudView();
        public override bool OwnTopBar => true;   // (pb_ui.gd _hide_defaults)
        public double UiShotT = -10.0, UiOutT = -10.0, UiGustT = -10.0, UiGustDir = 1.0;
        readonly List<(Vec3 At, int Dmg, double T, bool Head)> _nums = new List<(Vec3, int, double, bool)>();
        readonly List<(Vec3 From, double T)> _hurts = new List<(Vec3, double)>();
        static double UiNow => Time.realtimeSinceStartupAsDouble;

        void UiHitMark(int dmg, bool head, bool kill, Vec3 at) => _nums.Add((at, dmg, UiNow, head));
        void UiHurt(Vec3 from, int dmg) => _hurts.Add((from, UiNow));
        void UiGust(double dir)
        {
            UiGustT = UiNow;
            UiGustDir = dir;
        }

        string NameOf(int pid)
        {
            if (Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid)
                return pb.PName;
            return Game.Roster.Players.Has(pid) ? Game.Roster.Players[pid].Name : "someone";
        }

        /// <summary>pb_ui.gd:120-147 _draw, the data half.</summary>
        public void UiUpdate()
        {
            var h = HudModel;
            int my = Game.Net.MyId;
            var me = MyBody();
            var st = C.St.Has(my) ? C.St[my] : null;
            h.Alive = me != null && st != null && (st.Fl & 1) == 0;
            double now = UiNow;
            _nums.RemoveAll(n => now - n.T > 0.9);
            _hurts.RemoveAll(x => now - x.T > 1.2);
            h.Numbers = _nums.Count;
            h.HurtArcs = _hurts.Count;
            if (h.Alive && st != null)
            {
                // crosshair (pb_ui.gd:174-201)
                var rig = Game.Rig as CameraRig;
                double fov = 62.0;
                double spread = R.MySpread(C, PbOf(me!), null, false);
                double px = Math.Tan(GdMath.DegToRad(spread)) / Math.Tan(GdMath.DegToRad(fov * 0.5)) * Screen.height * 0.5;
                h.GapPx = GdMath.Clamp(px, 3.0, 140.0) + 3.0 + (SmuckoDome.Game.Feel.Flashing.Reduced ? 0.0 : GdMath.Clamp(1.0 - (now - UiShotT) / 0.08, 0.0, 1.0) * 3.0);
                h.OverEnemy = EnemyUnder(me!);
                h.Reloading = (st.Fl & 2) != 0;
                h.ReloadF = st.Rl;
                // health (294-316)
                h.Hp = st.Hp;
                h.Regen = (st.Fl & 32) != 0;
                h.HpLow = st.Hp < 35;
                // ammo (318-357)
                var wd = Guns.W(Guns.Ids[st.W]);
                h.Weapon = wd.Name;
                h.Cap = wd.Mag;
                h.Mag = C.PredMag >= 0 ? C.PredMag : st.Mag;
                h.Res = st.Res;
                h.MagLow = h.Mag <= Math.Max(1, (int)(h.Cap * 0.25));
                h.AmmoChip = h.Reloading ? "RELOADING" : h.Mag == 0 && h.Res == 0 ? "NO PAINT" : "";
            }
            // top (359-398): the host has the rules' hud(); a client knows the alive pips
            h.Problems.Clear();
            bool between = false;
            int[]? pb = null;
            var pbp = new List<int>();
            if (Game.IsServer)
            {
                var hd = R.Hud(S);
                pb = hd.Pb;
                pbp.AddRange(hd.Pbp);
            }
            else if (Gs.LastHud is HudData lh && lh.Extra.TryGetValue("pb", out var lpb) && lpb is System.Collections.IList pl && pl.Count >= 12)
            {
                // (a client: the 5 Hz hud() packet, game.gd _c_hud)
                pb = new int[pl.Count];
                for (int i = 0; i < pl.Count; i++) pb[i] = Convert.ToInt32(pl[i]);
                if (lh.Extra.TryGetValue("pbp", out var lpp) && lpp is System.Collections.IList ppl)
                    foreach (var x in ppl) pbp.Add(Convert.ToInt32(x));
            }
            if (pb != null)
            {
                h.Points = new[] { pb[0], pb[1] };
                bool ot = pb[11] == 1;
                h.RoundText = ot ? "OVERTIME" : GdFormat.F("ROUND %d", (long)Math.Max(1, pb[2]));
                h.Clock = pb[3] >= 0 ? GdFormat.F("%d:%02d", (long)(pb[3] / 60), (long)(pb[3] % 60)) : "--";
                h.AliveN = new[] { pb[7], pb[8] };
                h.TeamN = new[] { pb[9], pb[10] };
                foreach (int i in pbp)
                    if (i >= 0 && i < R.Problems.Length)
                        h.Problems.Add(R.ProblemNames[R.Problems[i]]);
                between = pb[6] > 0 && pb[2] > 0;
            }
            else
            {
                h.AliveN = new[] { 0, 0 };
                h.TeamN = new[] { 0, 0 };
                foreach (var kv in C.St)
                {
                    int t = C.Board.Has(kv.Key) ? C.Board[kv.Key][5] : (Game.PlayersByPeer.TryGetValue((int)kv.Key, out var p) && p is PlayerBody pb2 ? pb2.Team : -1);
                    if (t < 0 || t > 1) continue;
                    h.TeamN[t]++;
                    if ((kv.Value.Fl & 1) == 0) h.AliveN[t]++;
                }
            }
            // feed (400-433): newest first, 6 s each, 5 rows
            h.FeedLines.Clear();
            for (int i = Feed.Count - 1; i >= 0 && h.FeedLines.Count < 5; i--)
            {
                var e = Feed[i];
                if (C.ClT - e.T > 6.0)
                    continue;
                h.FeedLines.Add(GdFormat.F("%s [%s]%s %s", e.By != 0 ? NameOf(e.By) : "", Guns.W(Guns.Ids[Math.Clamp(e.W, 0, 2)]).Name, e.Head ? " (HEAD)" : "", NameOf(e.Pid)));
            }
            // board (455-497)
            h.Board = now - UiOutT < 5.0 || between;
            h.BoardLines.Clear();
            if (h.Board)
                foreach (var kv in C.Board)
                    h.BoardLines.Add(GdFormat.F("%s %s outs %d deaths %d hits %d dmg %d heads %d", (kv.Value[5] == 0 ? "RED" : "BLUE"), NameOf((int)kv.Key),
                        (long)kv.Value[0], (long)kv.Value[1], (long)kv.Value[2], (long)kv.Value[3], (long)kv.Value[4]));
            h.Gust = now - UiGustT < 2.6;
        }

        PbBody PbOf(PlayerBody p) => new PbBody { Pid = p.PeerId, Pos = p.Position, Vel = p.Velocity };

        /// <summary>pb_ui.gd:205-230 _enemy_under: the camera ray against the enemies' bodies, before any wall.</summary>
        bool EnemyUnder(PlayerBody me)
        {
            var cam = Cam();
            if (cam == null)
                return false;
            var (o, a) = cam.Value;
            const float far = 60f;
            var rids = new List<int>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid) rids.Add(pb.Eid);
            var hit = Game.Physics.Ray(o, o + a * far, 1u, rids);
            double lim = hit == null ? 1.0 : o.DistanceTo(hit.Value.Position) / far;
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody q) || !q.Valid || q == me || ClTeam(q) == ClTeam(me) || ClTeam(q) < 0)
                    continue;
                if (!C.St.Has(q.PeerId) || (C.St[q.PeerId].Fl & 1) != 0)
                    continue;
                var h = ShotGeom.CapsuleHit(o, o + a * far, q.Position, q.Up, (C.St[q.PeerId].Fl & 4) != 0, ClTeam(q) < 2 && C.ClHeads[ClTeam(q)]);
                if (h is BodyHit bh && bh.T < lim)
                    return true;
            }
            return false;
        }

        void OnGUI()
        {
            if (!Build.Draws || Map == null || (Game.IsServer && Game.Roster.Dedicated))
                return;
            UiUpdate();
            var h = HudModel;
            float w = Screen.width, hh = Screen.height;
            // (the texts are rimmed UI Toolkit labels now: HudPanels below, section 7 item #2)
            if (h.Alive)
            {
                var c = new Vector2(w * 0.5f, hh * 0.5f);
                // (Reduce flashing: its colour changes slowly, sweeping over a crowd doesn't make it blink)
                if (Event.current.type == EventType.Repaint)
                {
                    _overK = _over.Step(h.OverEnemy, Time.unscaledDeltaTime);
                    _reloadK = Mathf.MoveTowards(_reloadK, h.Reloading ? 1f : 0f, Time.unscaledDeltaTime / 0.6f);
                }
                GUI.color = SmuckoDome.Game.Feel.Flashing.Reduced ? Color.Lerp(new Color(1, 1, 1, 1f - 0.55f * _reloadK), new Color(1f, 0.25f, 0.22f), _overK)
                    : h.OverEnemy ? new Color(1f, 0.25f, 0.22f) : h.Reloading ? new Color(1, 1, 1, 0.45f) : Color.white;
                float g = (float)h.GapPx;
                GUI.DrawTexture(new Rect(c.x + g, c.y - 1.5f, 11, 3), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(c.x - g - 11, c.y - 1.5f, 11, 3), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(c.x - 1.5f, c.y + g, 3, 11), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(c.x - 1.5f, c.y - g - 11, 3, 11), Texture2D.whiteTexture);
                GUI.color = Color.white;
                Hm.Draw();
            }
            if (h.Board && !(Game is SmuckoDome.Game.GameSession gs && gs.State == "results"))   // (the results card shows it all: it lay across it)
                DrawBoard(w, hh, h);
        }

        GUIStyle? _boardTxt;
        SmuckoDome.Game.World.CalmLamp _over;
        float _overK, _reloadK;

        /// <summary>pb_ui.gd:455-497 _draw_board: two team columns (name, OUTS, DOWNS, HITS, DMG), sorted by outs then
        /// damage, you highlighted, the out greyed; the map's name above. (It was a column of plain text lines over the
        /// middle of the screen: playtest 2026-12-17.)</summary>
        void DrawBoard(float vw, float vh, HudView h)
        {
            var rows = new[] { new List<(int Pid, string Nm, int[] Bd, bool Out)>(), new List<(int Pid, string Nm, int[] Bd, bool Out)>() };
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid)
                    continue;
                int t = ClTeam(p);
                if (t < 0 || t > 1)
                    continue;
                var bd = C.Board.Has(kv.Key) ? C.Board[kv.Key] : new[] { 0, 0, 0, 0, 0, t };
                bool dead = C.St.Has(kv.Key) && (C.St[kv.Key].Fl & 1) != 0;
                rows[t].Add((kv.Key, p.PName, bd, dead));
            }
            for (int t = 0; t < 2; t++)
                GdSort.Custom(rows[t], (a, b) => a.Bd[0] > b.Bd[0] || (a.Bd[0] == b.Bd[0] && a.Bd[3] > b.Bd[3]));
            int n = Math.Max(rows[0].Count, rows[1].Count);
            const float colw = 360f;
            float bh = 70f + n * 30f;
            var r = new Rect(vw * 0.5f - colw - 10, vh * 0.5f - bh * 0.5f - 20, colw * 2 + 20, bh);
            Fill(r, new Color(0.06f, 0.05f, 0.1f, 0.86f));
            var gold = new Color(1f, 0.92f, 0.6f);
            if (Map != null)
                BoardText(new Rect(r.x, r.y - 30, r.width, 24), Map.Data.Name, 18, gold, TextAnchor.LowerCenter);
            var heads = new[] { "OUTS", "DOWNS", "HITS", "DMG" };
            int me = Game.Net.MyId;
            for (int t = 0; t < 2; t++)
            {
                float x0 = r.x + 10 + t * (colw + 10) - (t == 0 ? 0 : 10);
                var hr = new Rect(x0, r.y + 8, colw - 10 + (t == 1 ? 10 : 0), 30);
                var tc = UiStyle.Of(TeamRules.TeamColors[t]);
                Fill(hr, new Color(tc.r * 0.8f, tc.g * 0.8f, tc.b * 0.8f, 0.9f));
                BoardText(new Rect(hr.x + 10, hr.y, 60, hr.height), t == 0 ? "RED" : "BLUE", 18, Color.white, TextAnchor.MiddleLeft);
                BoardText(new Rect(hr.x + 70, hr.y, 60, hr.height), h.Points[t].ToString(System.Globalization.CultureInfo.InvariantCulture), 18, gold, TextAnchor.MiddleLeft);
                for (int k = 0; k < heads.Length; k++)
                    BoardText(new Rect(x0 + 150 + k * 52, hr.y, 50, hr.height), heads[k], 11, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter);
                for (int i = 0; i < rows[t].Count; i++)
                {
                    var row = rows[t][i];
                    float y = r.y + 48 + i * 30;
                    if (row.Pid == me)
                        Fill(new Rect(x0, y - 2, hr.width, 28), new Color(1f, 0.85f, 0.3f, 0.18f));
                    var nc = row.Out ? new Color(1, 1, 1, 0.45f) : Color.white;
                    string nm = row.Nm ?? "";
                    if (nm.Length > 14)
                        nm = nm.Substring(0, 13) + ".";
                    Fill(new Rect(x0 + 9, y + 7, 10, 10), row.Out ? new Color(1, 1, 1, 0.25f) : tc);
                    BoardText(new Rect(x0 + 26, y, 124, 24), nm, 16, nc, TextAnchor.MiddleLeft);
                    for (int k = 0; k < 4; k++)
                        BoardText(new Rect(x0 + 150 + k * 52, y, 50, 24), row.Bd[k].ToString(System.Globalization.CultureInfo.InvariantCulture), 16, nc, TextAnchor.MiddleCenter);
                }
            }
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void BoardText(Rect r, string s, int size, Color col, TextAnchor anchor)
        {
            _boardTxt ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, wordWrap = false };
            _boardTxt.fontSize = size;
            _boardTxt.alignment = anchor;
            _boardTxt.normal.textColor = new Color(0.08f, 0.06f, 0.12f, 0.85f * col.a);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), s, _boardTxt);   // (the ink outline, as a drop shadow)
            _boardTxt.normal.textColor = col;
            GUI.Label(r, s, _boardTxt);
        }

        /// <summary>Section 7 item #2: the HUD's text on rimmed labels (pb_ui.gd's sizes and colours: the round 14 gold /
        /// OVERTIME red, the clock 26, the team points, the problem chips' yellow, the GUST chip 22, health 28, the ammo
        /// line, the feed, the board).</summary>
        public override IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels()
        {
            var h = HudModel;
            bool On() => Map != null;
            var red = Color.Lerp(UiStyle.Of(TeamRules.TeamColors[0]), Color.white, 0.25f);
            var blue = Color.Lerp(UiStyle.Of(TeamRules.TeamColors[1]), Color.white, 0.25f);
            var gold = new Color(1f, 0.92f, 0.6f);
            return new List<SmuckoDome.Game.UI.ModeHudPanel>
            {
                HudText.Line("pb.round", HudText.TopMid(0, 8, 240, 20), () => h.RoundText, 14, () => h.RoundText.StartsWith("OVERTIME") ? new Color(1f, 0.45f, 0.35f) : gold, TextAnchor.UpperCenter, On),
                HudText.Line("pb.clock", HudText.TopMid(0, 24, 240, 34), () => h.Clock, 26, null, TextAnchor.UpperCenter, On),
                HudText.Line("pb.red", HudText.TopMid(-170, 12, 200, 30), () => GdFormat.F("RED %d (%d/%d)", (long)h.Points[0], (long)h.AliveN[0], (long)h.TeamN[0]), 22, () => red, TextAnchor.UpperRight, On),
                HudText.Line("pb.blue", HudText.TopMid(170, 12, 200, 30), () => GdFormat.F("BLUE %d (%d/%d)", (long)h.Points[1], (long)h.AliveN[1], (long)h.TeamN[1]), 22, () => blue, TextAnchor.UpperLeft, On),
                HudText.Line("pb.problems", HudText.TopMid(0, 62, 600, 24), () => string.Join("   ", h.Problems), 14, () => new Color(1f, 0.85f, 0.35f), TextAnchor.UpperCenter, On),
                HudText.Line("pb.feed", HudText.TopRight(16, 16, 360, 140), () => string.Join("\n", h.FeedLines), 16, null, TextAnchor.UpperRight, On),
                HudText.Line("pb.gust", HudText.TopMid(0, 140, 240, 30), () => h.Gust ? "GUST " + (UiGustDir > 0 ? "v" : "^") : "", 22, () => new Color(1f, 0.85f, 0.3f), TextAnchor.UpperCenter, On),
                HudText.Line("pb.paint", HudText.BottomLeft(24, 28, 260, 36), () => h.Alive ? GdFormat.F("PAINT %d%s", (long)h.Hp, h.Regen ? " +" : "") : "", 28,
                    () => h.HpLow ? new Color(1f, 0.4f, 0.35f) : Color.white, TextAnchor.LowerLeft, On),
                HudText.Line("pb.ammo", HudText.BottomRight(24, 28, 360, 36), () => h.Alive ? GdFormat.F("%s  %d / %d  %s", h.Weapon, (long)h.Mag, (long)h.Res, h.AmmoChip) : "", 24,
                    () => h.MagLow ? new Color(1f, 0.4f, 0.3f) : Color.white, TextAnchor.LowerRight, On),
            };
        }
    }
}
