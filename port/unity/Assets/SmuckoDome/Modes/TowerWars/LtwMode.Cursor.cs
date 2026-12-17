using System;
using System.Collections.Generic;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.LtwGrid;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-30 / S-RTS-01 / 02 (LTW): the RTS cursor on this peer (cursor_mode: the mouse is free). The ghost on the
    /// cursor while placing (line_tower_wars.gd 2934-2956 _ui_ghost: the cell box green or red, LtwRules.GhostProblem's
    /// why), the placing order (_ui_place: the cell under the click, in your own yard), a pick (_ui_pick: your gadget
    /// there) and a pick-all (double-click / Ctrl: every one like it), the camera's wheel zoom and edge pan (CursorRig).
    /// Not here yet: the drag box, the pad cursor, the ghost's model and range ring (a box for now).
    /// </summary>
    public sealed partial class LtwMode
    {
        public const float HOME_PAN = 6.5f;   // line_tower_wars.gd:34
        public CursorRig? Cursor;
        GameObject? _ghostBox;
        Material? _ghostOk, _ghostNo;
        /// <summary>(labs) the cell the ghost last sat on (-1 none).</summary>
        public int GhostCell = -1;

        void CursorSetup()
        {
            if (TwUi == null)
                return;
            Cursor = new CursorRig { HomePan = new Vec3(0, 0, -HOME_PAN) };
            TwUi.Ghost = UiGhost;
            TwUi.Place = UiPlace;
            TwUi.Pick = at => UiPick(at, false);
            TwUi.PickAll = at => UiPick(at, true);
            TwUi.Unpick = () => { UiSel = -1; UiMany.Clear(); };
            TwUi.Selected = () => UiSel >= 0;
            TwUi.Hover = UiHover;
            TwUi.MapSrc = () => UiMap;
            TwUi.MapHover = (x, z) => LtwRules.MapHover(UiCl, NLanes, x);
            TwUi.LookAt = MapLookAt;
            TwUi.PickBox = r => UiPickBox(r, BoxCam());
        }

        Camera? BoxCam() => Game.Rig is CameraRig cr ? cr.Cam : Camera.main;

        /// <summary>line_tower_wars.gd 3040-3066 _ui_pick_box: your gadgets whose cell (0.3 m up) the camera shows inside
        /// the screen rectangle (pixels, origin bottom left); the group by LtwRules.PickBox.</summary>
        public void UiPickBox(Rect r, Camera? cam)
        {
            int li = MyLaneUi();
            UiSel = -1;
            UiMany.Clear();
            if (li < 0 || cam == null)
                return;
            var best = LtwRules.PickBox(VisKinds[li], VisLvls[li], c =>
            {
                var cc = G.CellCenter(c);
                var sp = cam.WorldToScreenPoint(new Vec3((float)(LaneX(li, NLanes) + cc.X), 0.3f, cc.Y).ToUnity());
                return sp.z > 0f && r.Contains(new Vector2(sp.x, sp.y));
            });
            if (best.Count == 0)
                return;
            UiSel = best[0];
            if (best.Count > 1)
                UiMany.AddRange(best);
            _uiT = 0.0;
        }

        /// <summary>Per frame: the cursor's camera and clicks (a cursor mode, the HUD up).</summary>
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

        /// <summary>line_tower_wars.gd 3086-3104 _ui_hover: a pest within 0.75 m of the cursor's ray (at its body's
        /// middle: drone 1.7, truck 0.7, else 0.35, times its size), else your / their gadget under the ground point.</summary>
        public LtwTip? UiHover(Vec3 at, Vec3 o, Vec3 d)
        {
            int best = -1;
            double bd = 0.75;
            foreach (var kv in _cv)
            {
                var v = kv.Value;
                int vis = LtwRules.VisOf(v.K);
                var p = (v.Go != null ? v.Go.transform.position.ToGd() : v.To)
                    + new Vec3(0, (float)((vis == LtwTables.CDrone ? 1.7 : (vis == LtwTables.CTruck ? 0.7 : 0.35)) * (LtwTables.Creeps[v.K].Sc ?? 1.0)), 0);
                double r = CursorRig.RayDist(p, o, d);
                if (r < bd)
                {
                    bd = r;
                    best = kv.Key;
                }
            }
            if (best >= 0)
                return LtwRules.PestTip(_cv[best].K, _cv[best].Hp, CEl);
            int li = LaneOfPos(at);
            if (li < 0 || li >= VisKinds.Count)
                return null;
            int c = G.CellAt(at.X - LaneX(li, NLanes), at.Z);
            if (c < 0 || VisKinds[li][c] == 0)
                return null;
            return LtwRules.TowerTip(VisKinds[li][c], VisLvls[li][c], li == MyLaneUi(), UiSel == c, li < Cl.Count ? Cl[li].Name : "?");
        }

        /// <summary>The minimap's picture, made on the HUD's 0.1 s tick (line_tower_wars.gd _map_data).</summary>
        public TwMap? UiMap;

        /// <summary>line_tower_wars.gd _map_data from what this peer draws: the client model, the pests, the kids.</summary>
        public TwMap? MapNow()
        {
            var pests = new List<(int, float, float)>();
            foreach (var v in _cv.Values)
            {
                var p = v.Go != null ? v.Go.transform.position.ToGd() : v.To;
                pests.Add((v.K, p.X, p.Z));
            }
            var kids = new List<(long, float, float)>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid)
                    kids.Add((kv.Key, kv.Value.Position.X, kv.Value.Position.Z));
            return LtwRules.MapData(UiCl, NLanes, Game.Net.MyId, pid =>
            {
                for (int i = 0; i < Cl.Count; i++)
                    if (Cl[i].Pid == pid)
                        return i;
                return -1;
            }, pests, kids);
        }

        /// <summary>ltw_hud.gd 950-955 look_at_world: the minimap click points the camera there (from your kid).</summary>
        void MapLookAt(double x, double z)
        {
            if (Cursor == null || !Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me) || me == null || !me.Valid)
                return;
            Cursor.LookAt(new Vec3((float)x, 0, (float)z), me.Position);
        }

        /// <summary>The cell of your yard under a ground point (-1: not your yard / off the lawn).</summary>
        int MyCellAt(Vec3 at)
        {
            int li = MyLaneUi();
            if (li < 0 || LaneOfPos(at) != li)
                return -1;
            return G.CellAt(at.X - LaneX(li, NLanes), at.Z);
        }

        IEnumerable<(int, double, double)> DrawnPests()
        {
            foreach (var v in _cv.Values)
            {
                var p = v.Go != null ? v.Go.transform.position.ToGd() : v.To;
                yield return (v.K, p.X, p.Z);
            }
        }

        /// <summary>line_tower_wars.gd 2934-2956 _ui_ghost: placing a (A_BUILD + slot) at a ground point; null hides it.</summary>
        public (bool Ok, string Why) UiGhost(int a, Vec3? at)
        {
            GhostCell = -1;
            if (_ghostBox != null)
                _ghostBox.SetActive(false);
            if (a < 0 || at == null)
                return (false, "");
            int li = MyLaneUi();
            if (li < 0 || a - TwHud.A_BUILD < 1 || a - TwHud.A_BUILD > Races.Slots)
                return (false, "");
            int c = MyCellAt(at.Value);
            if (c < 0)
                return (false, "Build in your own yard");
            FillUiClient();
            int k = UiCl.CardKind(li, a - TwHud.A_BUILD);
            string why = LtwRules.GhostProblem(UiCl, li, c, k, DrawnPests(), NLanes);
            GhostCell = c;
            if (!Game.Roster.Dedicated)
                ShowGhost(li, c, why == "");
            return (why == "", why);
        }

        void ShowGhost(int li, int c, bool ok)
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
            var cc = G.CellCenter(c);
            _ghostBox.transform.position = new Vec3((float)(LaneX(li, NLanes) + cc.X), 0.3f, cc.Y).ToUnity();
            _ghostBox.GetComponent<Renderer>().sharedMaterial = ok ? _ghostOk : _ghostNo;
            _ghostBox.SetActive(true);
        }

        /// <summary>line_tower_wars.gd _ui_place: the order for the cell under the click (your yard only).</summary>
        void UiPlace(int a, Vec3 at)
        {
            int c = MyCellAt(at);
            if (c >= 0)
                Req(a, c);
        }

        /// <summary>line_tower_wars.gd _ui_pick / _ui_pick_all: your gadget there (all: every one like it), else nothing.</summary>
        public void UiPick(Vec3 at, bool all)
        {
            int li = MyLaneUi();
            UiSel = -1;
            UiMany.Clear();
            int c = MyCellAt(at);
            if (c >= 0 && VisKinds[li][c] != 0)
                UiSel = c;
            if (all)
                SelectLike();
            _uiT = 0.0;
        }
    }
}
