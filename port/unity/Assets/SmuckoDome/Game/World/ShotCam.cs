using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// <c>--shot-cam=T:x,y,z,tx,ty,tz;T2:...</c> (Unity metres; "-" = the game's camera): from T seconds after start the
    /// drawing client's camera is pinned there, so screenshots are taken from the same spot. Pins the camera just before
    /// it renders, after every rig update. <c>T:near,dist,height,angle</c> instead frames the character nearest the game's
    /// camera (your own, in follow view): dist metres away at angle degrees round from its front, height above its middle
    /// (close-ups that follow it). <c>T:lilith,dist,height,angle,R|L|B</c> frames the bartender's right hand, left hand or
    /// both (their midpoint) the same way, from her front turned by angle (grip close-ups, 2026-12-20).
    /// </summary>
    public sealed class ShotCam : MonoBehaviour
    {
        readonly List<(float t, Vector3? pos, Vector3 target)> _poses = new List<(float, Vector3?, Vector3)>();
        /// <summary>The "near" poses: (dist, height, angle) by start time (pos null = not a near pose).</summary>
        readonly Dictionary<float, Vector3> _near = new Dictionary<float, Vector3>();
        /// <summary>The "lilith" poses: (dist, height, angle) and which hand ('R', 'L', 'B') by start time.</summary>
        readonly Dictionary<float, (Vector3 V, char Hand)> _lil = new Dictionary<float, (Vector3, char)>();
        Vector3 _lilPos, _lilTgt;
        bool _lilSet;
        UnityEngine.Camera _cam = null!;

        public static void Attach(UnityEngine.Camera cam)
        {
            string? arg = null;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--shot-cam=", StringComparison.Ordinal))
                    arg = a.Substring(11);
            if (arg == null || cam.GetComponent<ShotCam>() != null)
                return;
            var sc = cam.gameObject.AddComponent<ShotCam>();
            sc._cam = cam;
            foreach (var e in arg.Split(';'))
            {
                int c = e.IndexOf(':');
                if (c < 0)
                    continue;
                float t = float.Parse(e.Substring(0, c), CultureInfo.InvariantCulture);
                var rest = e.Substring(c + 1);
                if (rest == "-")
                {
                    sc._poses.Add((t, null, default));
                    continue;
                }
                if (rest.StartsWith("lilith,", StringComparison.Ordinal))
                {
                    var parts = rest.Substring(7).Split(',');
                    var n = new float[3];
                    for (int i = 0; i < 3 && i < parts.Length; i++)
                        n[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
                    sc._lil[t] = (new Vector3(n[0], n[1], n[2]), parts.Length > 3 && parts[3].Length > 0 ? parts[3][0] : 'R');
                    sc._poses.Add((t, Vector3.zero, default));
                    continue;
                }
                if (rest.StartsWith("near,", StringComparison.Ordinal))
                {
                    var n = Array.ConvertAll(rest.Substring(5).Split(','), x => float.Parse(x, CultureInfo.InvariantCulture));
                    sc._near[t] = new Vector3(n[0], n.Length > 1 ? n[1] : 0.3f, n.Length > 2 ? n[2] : 0f);
                    sc._poses.Add((t, Vector3.zero, default));
                    continue;
                }
                var f = Array.ConvertAll(rest.Split(','), x => float.Parse(x, CultureInfo.InvariantCulture));
                if (f.Length == 6)
                    sc._poses.Add((t, new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5])));
            }
            sc._poses.Sort((a, b) => a.t.CompareTo(b.t));
        }

        Vector3 _gameCamPos;
        /// <summary>Where a --shot-cam pose pins the camera now (null: not pinned): a room's own look (LILITH'S lounge: its light
        /// and mirror) follows the picture's camera, not the bot's body, in a screenshot run.</summary>
        public static Vector3? PinnedPos { get; private set; }
        /// <summary>The pinned camera's rotation (with <see cref="PinnedPos"/>).</summary>
        public static Quaternion PinnedRot { get; private set; } = Quaternion.identity;

        /// <summary>The pinned camera's vertical field of view (0: the game camera's own).</summary>
        public static float PinnedFov { get; private set; }

        /// <summary>Another picture-taker pins the game camera there (App/Casino/LoungeFilm); null lets go.</summary>
        public static void PinAt(Vector3? pos, Quaternion rot, float fov)
        {
            PinnedPos = pos;
            PinnedRot = rot;
            PinnedFov = pos != null ? fov : 0f;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam)
                return;
            _gameCamPos = cam.transform.position;
            float now = Time.realtimeSinceStartup;
            Vector3? pos = null;
            Vector3 tgt = default;
            float at = -1f;
            foreach (var p in _poses)
                if (p.t <= now)
                {
                    pos = p.pos;
                    tgt = p.target;
                    at = p.t;
                }
            if (pos == null)
                return;
            if (_lil.TryGetValue(at, out var lv))
            {
                var lil = FindFirstObjectByType<SmuckoDome.Game.Entities.Lilith>();
                if (lil == null)
                    return;
                var hand = lv.Hand == 'L' ? lil.HandPos(true) : lv.Hand == 'B' ? (lil.HandPos(true) + lil.HandPos(false)) * 0.5f : lil.HandPos(false);
                var lf = lil.transform.forward;
                lf.y = 0f;
                lf = lf.sqrMagnitude > 1e-4f ? lf.normalized : Vector3.forward;
                var want = hand + Quaternion.Euler(0f, lv.V.z, 0f) * lf * lv.V.x + Vector3.up * lv.V.y;
                // eased (a hand moves fast: the shot follows it smoothly)
                float k = _lilSet ? 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime) : 1f;
                _lilPos = Vector3.Lerp(_lilPos, want, k);
                _lilTgt = Vector3.Lerp(_lilTgt, hand, k);
                _lilSet = true;
                cam.transform.position = _lilPos;
                cam.transform.rotation = Quaternion.LookRotation(_lilTgt - _lilPos, Vector3.up);
                cam.nearClipPlane = 0.02f;
                return;
            }
            if (_near.TryGetValue(at, out var nv))
            {
                SmuckoDome.Game.Entities.PlayerBody? best = null;
                float bd = float.MaxValue;
                foreach (var b in FindObjectsByType<SmuckoDome.Game.Entities.PlayerBody>(FindObjectsSortMode.None))
                {
                    float d = (b.transform.position - _gameCamPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = b; }
                }
                if (best == null)
                    return;
                var fwd = best.Rig != null ? best.Rig.Holder.forward : best.transform.forward;
                fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                tgt = best.transform.position;
                pos = tgt + Quaternion.Euler(0f, nv.z, 0f) * fwd * nv.x + Vector3.up * nv.y;
            }
            cam.transform.position = pos.Value;
            cam.transform.rotation = Quaternion.LookRotation(tgt - pos.Value, Vector3.up);
            PinnedPos = pos.Value;
            PinnedRot = cam.transform.rotation;
        }
    }
}
