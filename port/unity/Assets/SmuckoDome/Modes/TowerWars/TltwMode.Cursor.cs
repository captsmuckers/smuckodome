using System.Collections.Generic;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.TltwGrid;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-30 / S-RTS-01 / 02 (TLTW): the RTS cursor on this peer, as LtwMode.Cursor.cs. The ghost while placing
    /// (team_line_tower_wars.gd 2791-2824 _ui_ghost: your team's open yards only, TltwRules.GhostProblem's why), the
    /// placing order (2872-2875 _ui_place: the key under the click), a pick (2879-2885 _ui_pick: a tower in one of your
    /// team's yards) and a pick-all (double-click / Ctrl), the camera's wheel zoom and edge pan (CursorRig).
    /// </summary>
    public sealed partial class TltwMode
    {
        public const float HOME_PAN = 8.0f;   // team_line_tower_wars.gd:45
        public CursorRig? Cursor;
        GameObject? _ghostBox;
        Material? _ghostOk, _ghostNo;
        /// <summary>(labs) the key the ghost last sat on (-1 none).</summary>
        public int GhostKey = -1;

        void CursorSetup()
        {
            if (TwUi == null)
                return;
            Cursor = new CursorRig { HomePan = new Vec3(0, 0, -HOME_PAN) };
            TwUi.Ghost = UiGhost;
            TwUi.Place = (a, at) =>
            {
                int key = TltwRules.KeyAt(at.X, at.Z);
                if (key >= 0)
                    Req(a, key);
            };
            TwUi.Pick = at => UiPick(at, false);
            TwUi.PickAll = at => UiPick(at, true);
            TwUi.Unpick = () => { UiSel = -1; UiMany.Clear(); };
            TwUi.Selected = () => UiSel >= 0;
            TwUi.Hover = UiHover;
            TwUi.MapSrc = () => UiMap;
            TwUi.MapHover = (x, z) => TltwRules.MapHover(UiCl, x);
            TwUi.LookAt = MapLookAt;
            TwUi.PickBox = r => UiPickBox(r, Game.Rig is CameraRig cr ? cr.Cam : Camera.main);
        }

        /// <summary>team_line_tower_wars.gd 2908-2934 _ui_pick_box: your team's towers the camera shows inside the screen
        /// rectangle (pixels, origin bottom left); the group by TltwRules.PickBox.</summary>
        public void UiPickBox(Rect r, Camera? cam)
        {
            int team = MyTeam();
            UiSel = -1;
            UiMany.Clear();
            if (team < 0 || cam == null)
                return;
            var best = TltwRules.PickBox(UiOcc, team, key =>
            {
                var cx = G.CellXz(key / G.N, key % G.N);
                var sp = cam.WorldToScreenPoint(new Vec3(cx.X, 0.3f, cx.Y).ToUnity());
                return sp.z > 0f && r.Contains(new Vector2(sp.x, sp.y));
            });
            if (best.Count == 0)
                return;
            UiSel = best[0];
            if (best.Count > 1)
                UiMany.AddRange(best);
            _uiT = 0.0;
        }

        void CursorTick(double dt)
        {
            if (Cursor == null || TwUi == null || !CursorMode || UiView == null)
                return;
            var cam = Game.Rig as CameraRig;
            Cursor.Rig = cam;
            Cursor.PanSink ??= p => { if (Game.Rig is CameraRig r) r.FocusOffset = p; };   // (camera_rig.gd focus_offset)
            var ucam = cam != null ? cam.Cam : Camera.main;
            var m = UnityEngine.InputSystem.Mouse.current;
            bool pad = TwUi.UsingPad() && TwUi.PadCursor.x >= 0f;
            if (m != null || pad)
            {
                var sp = pad ? TwUi.PadCursor : m!.position.ReadValue();
                Cursor.Tick(dt, sp, new Vector2(Screen.width, Screen.height), Application.isFocused, TwUi.OverUi(sp), pad);
            }
            TwUi.Ray = sp => CursorRig.RayOf(ucam, sp);
            TwUi.CursorTick(sp => CursorRig.GroundRay(ucam, sp));
            TwUi.PadTick(dt, sp => CursorRig.GroundRay(ucam, sp));
        }

        /// <summary>team_line_tower_wars.gd 2989-3005 _ui_hover: a pest within 0.8 m of the cursor's ray (0.3 up, a truck
        /// 0.8), else a tower under the ground point.</summary>
        public LtwTip? UiHover(Vec3 at, Vec3 o, Vec3 d)
        {
            int best = -1;
            double bd = 0.8;
            foreach (var kv in _cv)
            {
                var v = kv.Value;
                var p = (v.Go != null ? v.Go.transform.position.ToGd() : v.Pos) + new Vec3(0, v.K != 4 ? 0.3f : 0.8f, 0);
                double r = CursorRig.RayDist(p, o, d);
                if (r < bd)
                {
                    bd = r;
                    best = kv.Key;
                }
            }
            if (best >= 0)
                return TltwRules.PestTip(_cv[best].K, _cv[best].Hp / 255.0);
            int key = TltwRules.KeyAt(at.X, at.Z);
            if (key < 0 || !UiOcc.Has(key))
                return null;
            return TltwRules.TowerTip(UiCl, key);
        }

        /// <summary>The minimap's picture, made on the HUD's 0.1 s tick (team_line_tower_wars.gd _map_data).</summary>
        public TwMap? UiMap;

        public TwMap? MapNow()
        {
            var pests = new List<(int, float, float)>();
            foreach (var v in _cv.Values)
            {
                var p = v.Go != null ? v.Go.transform.position.ToGd() : v.Pos;
                pests.Add((v.K, p.X, p.Z));
            }
            var kids = new List<(long, int, float, float)>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid)
                    kids.Add((kv.Key, kv.Value.Team, kv.Value.Position.X, kv.Value.Position.Z));
            return TltwRules.MapData(UiCl, pests, kids);
        }

        void MapLookAt(double x, double z)
        {
            if (Cursor == null || !Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me) || me == null || !me.Valid)
                return;
            Cursor.LookAt(new Vec3((float)x, 0, (float)z), me.Position);
        }

        int MyTeam()
        {
            Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me);
            return me != null && me.Valid ? me.Team : -1;
        }

        IEnumerable<(int, double, double)> DrawnPests()
        {
            foreach (var v in _cv.Values)
            {
                var p = v.Go != null ? v.Go.transform.position.ToGd() : v.Pos;
                yield return (v.K, p.X, p.Z);
            }
        }

        /// <summary>team_line_tower_wars.gd 2791-2824 _ui_ghost: placing a (A_BUILD + j) at a ground point; null hides it.</summary>
        public (bool Ok, string Why) UiGhost(int a, Vec3? at)
        {
            GhostKey = -1;
            if (_ghostBox != null)
                _ghostBox.SetActive(false);
            int team = MyTeam();
            if (a < 0 || at == null || team < 0)
                return (false, "");
            int k = TltwRules.CardKind(UiCl, a - TwHud.A_BUILD);
            if (k < 0)
                return (false, "");
            int key = TltwRules.KeyAt(at.Value.X, at.Value.Z);
            if (key < 0 || (key / G.N) / G.MaxLanes != team || UiCl.Cs.Lanes == null || !UiCl.Cs.Lanes.Has(key / G.N))
                return (false, "Build in your team's yards");
            string why = TltwRules.GhostProblem(UiCl, key, k, DrawnPests());
            GhostKey = key;
            if (!Game.Roster.Dedicated)
                ShowGhost(key, why == "");
            return (why == "", why);
        }

        void ShowGhost(int key, bool ok)
        {
            if (_ghostBox == null)
            {
                _ghostBox = Mats.Prim(PrimitiveType.Cube);
                var col = _ghostBox.GetComponent<Collider>();
                if (col != null)
                    DestroyImmediate(col);   // (never in the physics)
                _ghostBox.name = "Ghost";
                _ghostBox.transform.SetParent(transform, false);
                _ghostBox.transform.localScale = new Vector3((float)G.Cell * 0.95f, 0.6f, (float)G.Cell * 0.95f);
                _ghostOk = Mats.Lit(new Color(0.45f, 1.0f, 0.5f, 0.62f));
                _ghostNo = Mats.Lit(new Color(1.0f, 0.3f, 0.25f, 0.62f));
            }
            var cx = G.CellXz(key / G.N, key % G.N);
            _ghostBox.transform.position = new Vec3(cx.X, 0.3f, cx.Y).ToUnity();
            _ghostBox.GetComponent<Renderer>().sharedMaterial = ok ? _ghostOk : _ghostNo;
            _ghostBox.SetActive(true);
        }

        /// <summary>team_line_tower_wars.gd 2879-2892 _ui_pick / _ui_pick_all.</summary>
        public void UiPick(Vec3 at, bool all)
        {
            UiSel = -1;
            UiMany.Clear();
            int key = TltwRules.KeyAt(at.X, at.Z);
            int team = MyTeam();
            if (team >= 0 && key >= 0 && UiOcc.Has(key) && (key / G.N) / G.MaxLanes == team)
                UiSel = key;
            if (all)
                SelectLike();
            _uiT = 0.0;
        }
    }
}
