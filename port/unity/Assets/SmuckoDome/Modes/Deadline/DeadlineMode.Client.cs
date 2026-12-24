using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Cards P4-DL-37/38 + 44-50 (placeholder look): the client side. The crowd packet decoded into drawn coworkers
    /// (crowd.gd:528-604: each lerps from where it was drawn to its newest spot over one packet period; a capsule and a
    /// head sphere per coworker, the clip table left for the art pass), the mirrored state (_cl) for the buttons' text
    /// and the HUD, other players' tracers, the boards a window gets back, the elevator and doors following the state,
    /// and a plain IMGUI HUD in the CoD corners (round tally, clock, money, gun and magazine). Every peer that draws runs
    /// it; a headless lab client keeps the data (drawn positions) without any objects.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        public sealed class ClZed
        {
            public int Id, K, St;
            public Vec3 P0, P1;
            public double T0, Yaw, Hp = 1.0, Spd;
            public bool Chair, Legless, LookChecked;
            public GameObject? Go;
            public ZedLook? Look;
            public double HpSeen = 1.0;
        }

        /// <summary>The coworkers as this client draws them.</summary>
        public readonly Dictionary<int, ClZed> ClZeds = new Dictionary<int, ClZed>();
        public int ClDeaths;
        GameObject? _clRoot;
        readonly int[] _doorShown = new int[64];

        /// <summary>The radar (Minimap.cs, cards 52/53) on a peer with its own player (a dedicated server has none).</summary>
        public Minimap? Map;

        void ClientBuild()
        {
            if (Game.Net.HasLocalPlayer || !Game.IsServer)
                Map = new Minimap(this);
            for (int i = 0; i < _doorShown.Length; i++)
                _doorShown[i] = 0;
        }

        void ClientCleanup()
        {
            if (_clRoot != null)
                Destroy(_clRoot);
            _clRoot = null;
            ClZeds.Clear();
        }

        static double ClNow() => Time.realtimeSinceStartupAsDouble;

        /// <summary>crowd.gd:528-604 _c_crowd (data on every client; objects only where it draws).</summary>
        void ClCrowd(byte[] buf)
        {
            if (buf.Length < 4 || Game.IsServer && !Game.Net.HasLocalPlayer)
                return;
            double now = ClNow();
            int n = buf[0] | (buf[1] << 8);
            var seen = new HashSet<int>();
            int o = 2;
            for (int j = 0; j < n; j++)
            {
                if (o + 12 > buf.Length)
                    break;
                int id = buf[o] | (buf[o + 1] << 8);
                int k = buf[o + 2];
                double x = (short)(buf[o + 3] | (buf[o + 4] << 8)) / 100.0;
                double zz = (short)(buf[o + 5] | (buf[o + 6] << 8)) / 100.0;
                double y = buf[o + 7] / 10.0;
                double yaw = buf[o + 8] / 255.0 * GdMath.TAU;
                double hp = buf[o + 9] / 255.0;
                int st = buf[o + 10];
                double spd = buf[o + 11] / 10.0;
                o += 12;
                seen.Add(id);
                var to = new Vec3((float)x, (float)y, (float)zz);
                if (!ClZeds.TryGetValue(id, out var v) || v.K != k)
                {
                    if (v?.Go != null)
                        Destroy(v.Go);
                    v = new ClZed { Id = id, K = k, P0 = to, P1 = to, Go = MakeZedLook(id, k) };
                    ClZeds[id] = v;
                }
                else
                    v.P0 = ClDrawn(v, now);
                v.P1 = to;
                v.T0 = now;
                v.Yaw = yaw;
                v.Hp = hp;
                v.St = st & 15;
                v.Chair = (st & 16) != 0;
                v.Legless = (st & 32) != 0;
                v.Spd = spd;
            }
            int nd = o + 2 <= buf.Length ? buf[o] | (buf[o + 1] << 8) : 0;
            o += 2;
            for (int j = 0; j < nd; j++)
            {
                if (o + 4 > buf.Length)
                    break;
                int id = buf[o] | (buf[o + 1] << 8);
                double pushYaw = buf[o + 2] / 255.0 * GdMath.TAU;
                int pushLen = buf[o + 3];
                o += 4;
                seen.Remove(id);
                if (ClZeds.TryGetValue(id, out var v))
                {
                    // a killed zombie (not a quiet removal: push length 255) plays its death where it fell
                    var zl = v.Go != null ? v.Go.GetComponent<ZedLook>() : null;
                    if (zl != null && pushLen != 255 && zl.Die(pushYaw, pushLen > 0))
                        v.Go = null;
                    if (v.Go != null)
                        Destroy(v.Go);
                    ClZeds.Remove(id);
                    ClDeaths++;
                }
            }
            var gone = new List<int>();
            foreach (var kv in ClZeds)
                if (!seen.Contains(kv.Key))
                    gone.Add(kv.Key);
            foreach (int id in gone)
            {
                if (ClZeds[id].Go != null)
                    Destroy(ClZeds[id].Go);
                ClZeds.Remove(id);
            }
        }

        /// <summary>Where a coworker is drawn now: from where it was to its newest spot over one packet period.</summary>
        public static Vec3 ClDrawn(ClZed v, double now)
        {
            double k = Math.Clamp((now - v.T0) * CrowdTables.SendHz, 0.0, 1.0);
            return Vec3.Lerp(v.P0, v.P1, (float)k);
        }

        /// <summary>The drawn coworkers in the server's shape (game.gd:6603-6621 _gf_drawn), for my own rays.</summary>
        public List<DlZed> ClDrawnZeds()
        {
            double now = ClNow();
            var o = new List<DlZed>();
            foreach (var v in ClZeds.Values)
            {
                var p = ClDrawn(v, now);
                o.Add(new DlZed { Id = v.Id, K = v.K, X = p.X, Y = p.Y, Z = p.Z, R = CrowdTables.Kinds[Math.Clamp(v.K, 0, 5)].R, Yaw = v.Yaw, Legs = !v.Legless });
            }
            return o;
        }

        GameObject? MakeZedLook(int id, int k)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return null;
            if (_clRoot == null)
            {
                _clRoot = new GameObject("DeadlineClient");
                _clRoot.transform.SetParent(transform, false);
            }
            var row = CrowdTables.Kinds[Math.Clamp(k, 0, 5)];
            float sc = (float)row.Scale;
            if (ZedLook.Make(_clRoot.transform, id, k, sc) is GameObject real)
                return real;   // (import pass 2: the zombie model and its clips)
            var go = new GameObject("Zed" + id);
            go.transform.SetParent(_clRoot.transform, false);
            var col = k == (int)ZKind.Ceo ? new Rgba(0.55f, 0.1f, 0.12f) : new Rgba(0.42f, 0.5f, 0.38f);
            Looks.Part(go.transform, PrimitiveType.Capsule, new Vector3(0, 0.75f * sc, 0), new Vector3((float)row.R * 1.6f, 0.75f * sc, (float)row.R * 1.6f), col);
            Looks.Part(go.transform, PrimitiveType.Sphere, new Vector3(0, 1.42f * sc, 0.22f * sc), Vector3.one * (float)(DeadlineTables.HeadR * 2 * sc), new Rgba(0.6f, 0.65f, 0.5f));
            return go;
        }

        /// <summary>Every frame (game.gd:6019-6166 _process, placeholder parts): the coworkers' drawn spots, the doors.</summary>
        public override void ClientFrame(double dt)
        {
            double now = ClNow();
            var eye = UnityEngine.Camera.main;
            UnityEngine.Vector3? lens = eye != null ? eye.transform.position : (UnityEngine.Vector3?)null;
            foreach (var v in ClZeds.Values)
            {
                if (v.Go == null)
                    continue;
                var p = ClDrawn(v, now);
                v.Go.transform.localPosition = p.ToUnity();
                v.Go.transform.localRotation = GdSpace.YawToUnity(v.Yaw + Math.PI);
                if (lens is UnityEngine.Vector3 le && (le - v.Go.transform.position).sqrMagnitude < 9f)
                    SmuckoDome.Game.Camera.LensClear.Check(v.Go, v.Go.transform.position + UnityEngine.Vector3.up * 0.85f, le);   // (down on the floor, the camera is among them: the one it's in isn't drawn)
                if (v.Look == null && !v.LookChecked)
                {
                    v.Look = v.Go.GetComponent<ZedLook>();
                    v.LookChecked = true;
                }
                if (v.Look != null)
                {
                    if (v.Hp < v.HpSeen - 0.02)   // (hit: blood where it was struck, about chest high)
                        SmuckoDome.Game.World.FxTable.Play("blood", p + new Vec3(0, (float)(1.2 * CrowdTables.Kinds[Math.Clamp(v.K, 0, 5)].Scale), 0), 1.0, "deadline");
                    v.Look.Drive(v.St, v.Legless, v.Chair, v.Spd, v.Hp);
                }
                v.HpSeen = v.Hp;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            Map?.Frame(dt, kb != null && kb.mKey.wasPressedThisFrame && Application.isFocused);
            TakersTick();
            var ctl = Gs.Sampler?.Controls;
            bool focus = Application.isFocused;
            WatchTick(focus && ctl != null && ctl.Grab.IsPressed(), focus && ctl != null && ctl.Slap.IsPressed());
            GunFrame(dt);
            LocalShot.Tick();
            Hm.Tick();
        }

        /// <summary>The state arrived (game.gd:4632-4664 _c_state): the view for buttons and the HUD; doors and the
        /// elevator follow it on a client (the host's rules already moved them).</summary>
        void OnClState()
        {
            SyncView();
            if (Cl == null)
                return;
            if (!Game.IsServer)
            {
                SetWet(Cl.Wet);
                for (int d = 0; d < Math.Min(Cl.D.Length, Fl.Doors.Count); d++)
                {
                    int shown = Cl.D[d] < 0 ? 1 : 0;
                    if (_doorShown[d] != shown)
                    {
                        _doorShown[d] = shown;
                        FloorBuild.SetClosed(Fl.Doors[d], shown == 0);
                    }
                    if (d < _doorHolders.Count)
                        _doorHolders[d].SetActive(Cl.D[d] >= 0);
                }
                FloorBuild.SetClosed(Fl.Elevator, Cl.S != "elevator");
                var spots = DeadlineWire.ClBoxSpots(Cl);
                for (int i = 0; i < _boxHolders.Count; i++)
                    _boxHolders[i].SetActive(spots.Contains(i));
            }
            GfReconcileOnState();
        }

        /// <summary>game.gd:5315-5332 _c_board: a board goes back up (the plank shows).</summary>
        void ClBoard(int w, int k)
        {
            if (w < Fl.Boards.Count && k >= 0 && k < Fl.Boards[w].Count)
                Fl.Boards[w][k].SetActive(true);
        }

        /// <summary>game.gd:4822-4830 _c_shot: someone else's tracer.</summary>
        void ClShot(Vec3 from, Vec3 to, int vis)
        {
            Tracer(from, to, vis);
        }

        GameObject? Tracer(Vec3 from, Vec3 to, int vis, double life = 0.12)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return null;
            var d = to - from;
            float len = d.Length();
            if (len < 0.05f)
                return null;
            var col = vis == 3 ? new Rgba(1f, 0.5f, 0.2f) : vis == 2 ? new Rgba(0.55f, 0.35f, 0.2f) : new Rgba(1f, 0.92f, 0.6f);
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
            {
                // (one soft line a shooter, it follows the shots: never a line a shot, CalmFx)
                SmuckoDome.Game.World.CalmFx.Line(transform, from.ToUnity(), to.ToUnity(), new Color(col.R * 0.9f, col.G * 0.87f, col.B * 0.83f), 0.025f);
                return null;
            }
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            Looks.Part(go.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.025f, 0.025f, len), col);
            go.transform.localPosition = ((from + to) * 0.5f).ToUnity();
            go.transform.localRotation = Quaternion.LookRotation(d.ToUnity());
            Destroy(go, (float)life);
            return go;
        }

        // ------------------------------------------------------------------ the HUD (placeholder IMGUI, the CoD corners)

        void OnGUI()
        {
            if (Application.isBatchMode || Game == null || Cl == null)
                return;
            Hm.Draw();
            Map?.Draw();
        }

        /// <summary>Section 7 item #2: the CoD corners as rimmed labels. Bottom left: ROUND n (blood red, only from round 1:
        /// game.gd:6050-6082) over the clock (the break: NEXT 0:SS beside it). Bottom right: your money over your weapon and
        /// magazine.</summary>
        public override IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels()
        {
            bool On() => Cl != null;
            string Round() => Cl != null && Cl.R >= 1 ? "ROUND " + Cl.R : "";
            string Clock()
            {
                if (Cl == null)
                    return "";
                int r = Cl.R, bt = (int)Math.Ceiling(Cl.T);
                return Cl.S == "break" && r >= 0 && bt > 0 ? (r > 0 ? DeadlineRules.ClockText(r) + "   " : "") + GdFormat.F("NEXT 0:%02d", (long)bt)
                    : r > 0 ? DeadlineRules.ClockText(r) : "";
            }
            string Money()
            {
                var me = DeadlineText.Me(View);
                return me.Count >= 14 ? "$" + Convert.ToInt64(me[0]) : "";
            }
            string Gun()
            {
                var me = DeadlineText.Me(View);
                if (me.Count < 14)
                    return "";
                string mag = Convert.ToInt32(me[7]) >= 0 ? Convert.ToInt32(me[7]) + " / " + Convert.ToInt32(me[11]) : "";
                return me[6] + "   " + mag;
            }
            return new List<SmuckoDome.Game.UI.ModeHudPanel>
            {
                SmuckoDome.Game.UI.HudText.Line("dl.round", SmuckoDome.Game.UI.HudText.BottomLeft(24, 64, 320, 42), Round, 34, () => new Color(0.86f, 0.1f, 0.08f), TextAnchor.LowerLeft, On),
                SmuckoDome.Game.UI.HudText.Line("dl.clock", SmuckoDome.Game.UI.HudText.BottomLeft(24, 30, 420, 30), Clock, 22, null, TextAnchor.LowerLeft, On),
                SmuckoDome.Game.UI.HudText.Line("dl.money", SmuckoDome.Game.UI.HudText.BottomRight(24, 64, 300, 36), Money, 28, () => new Color(0.55f, 0.95f, 0.5f), TextAnchor.LowerRight, On),
                SmuckoDome.Game.UI.HudText.Line("dl.gun", SmuckoDome.Game.UI.HudText.BottomRight(24, 30, 360, 30), Gun, 22, null, TextAnchor.LowerRight, On),
            };
        }
    }
}
