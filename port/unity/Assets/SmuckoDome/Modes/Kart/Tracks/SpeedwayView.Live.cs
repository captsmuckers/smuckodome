using System;
using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What moves at the speedway, on a peer that draws: the crowd hears where the karts are (they cheer the ones going by),
    /// the big screen shows the race through the camera towers, balloons and a blimp hang over it.</summary>
    public sealed partial class SpeedwayView
    {
        static readonly int KartAtId = Shader.PropertyToID("_KartAt"), KartAtsId = Shader.PropertyToID("_KartAts");
        readonly Vector4[] _kartAt = new Vector4[8];
        readonly List<Vector3> _karts = new List<Vector3>();

        UnityEngine.Camera? _tv;
        RenderTexture? _screen;
        Renderer? _screenFace;
        int _tvAt = -1, _tick;
        double _cut;
        Vector3 _tvLook;
        Transform? _blimp;
        readonly List<(Transform T, Vector3 At, float Phase)> _balloons = new List<(Transform, Vector3, float)>();

        void Live()
        {
            BigScreen();
            Balloons();
            Voices();
        }

        public override void Frame(double t, double dt)
        {
            _karts.Clear();
            foreach (var kv in M.Game.Entities)
                if (kv.Value is VehicleBody v && v.Valid && v.VehicleKind == "kart")
                    _karts.Add(v.transform.position);
            int n = Math.Min(_karts.Count, _kartAt.Length);
            for (int i = 0; i < n; i++)   // (more karts than the shader's list: a different eight each frame would flicker; spread them)
                _kartAt[i] = _karts[i * _karts.Count / n];
            Shader.SetGlobalVectorArray(KartAtId, _kartAt);
            Shader.SetGlobalFloat(KartAtsId, t > 0.0 ? n : 0);   // (hushed until the lights go green)
            Television(dt);
            Cheer(t, dt);
            float s = Time.time;
            foreach (var (b, at, ph) in _balloons)
                if (b != null)
                    b.localPosition = at + new Vector3(Mathf.Sin(s * 0.07f + ph) * 7f, Mathf.Sin(s * 0.19f + ph * 2f) * 2.2f, Mathf.Cos(s * 0.06f + ph) * 7f);
            if (_blimp != null)
            {
                float a = s * 0.035f + 2.2f;
                var c = U(K.Extent().GetCenter(), 50.0);
                _blimp.localPosition = c + new Vector3(Mathf.Cos(a) * 105f, Mathf.Sin(s * 0.2f) * 1.5f, Mathf.Sin(a) * 120f);
                _blimp.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a) * 105f, 0f, Mathf.Cos(a) * 120f));
            }
        }

        public override void Gone()
        {
            Shader.SetGlobalFloat(KartAtsId, 0f);
            if (_screen == null)
                return;
            if (_tv != null)
                _tv.targetTexture = null;
            _screen.Release();
            UnityEngine.Object.Destroy(_screen);
            _screen = null;
        }

        // ------------------------------------------------------------------ the big screen

        /// <summary>The screen past the first bend: a wall of picture on a frame, facing the straight.</summary>
        void BigScreen()
        {
            var at = Spot("big screen");
            var foot = U(at.GetCenter());
            var f = Vector3.back;   // (south, down the straight)
            var m = new PaintMesh().At(foot, f);
            foreach (float x in new[] { -8f, 0f, 8f })
            {
                foreach (float z in new[] { -1.6f, 0f })
                    m.Bar(new Vector3(x, 0f, z), new Vector3(x, 14f, z), 0.2f, Steel);
                for (int k = 0; k < 4; k++)
                    m.Bar(new Vector3(x, k * 3.4f, k % 2 == 0 ? 0f : -1.6f), new Vector3(x, (k + 1) * 3.4f, k % 2 == 0 ? -1.6f : 0f), 0.09f, Steel);
            }
            m.Box(new Vector3(0f, 9.6f, 0.35f), new Vector3(18.4f, 10.4f, 0.7f), DarkC, true);
            m.Box(new Vector3(0f, 15.1f, 0.35f), new Vector3(18.4f, 0.7f, 0.9f), RedC, true);
            m.Commit(Root, "big screen");
            Sponsor(foot + Vector3.up * 3.2f + f * 0.3f, f, 9.5f, 0);
            _screen = new RenderTexture(480, 270, 16) { name = "big screen" };
            var mat = Mats.Unlit(Color.white, "big screen");
            mat.SetTexture("_BaseMap", _screen);
            _screenFace = Picture(foot + Vector3.up * 9.6f + f * 0.73f, f, 17.4f, 9.79f, mat, "screen")!.GetComponent<Renderer>();
            _tv = ScreenCamera.Make(Root, _screen, new Color(0.5f, 0.76f, 0.98f), 170f);
        }

        /// <summary>The television director: the tower with the most karts near it, for 5 s at least, following the nearest. It draws a small
        /// picture every fifth frame, and only while the screen can be seen from here.</summary>
        void Television(double dt)
        {
            var eye = UnityEngine.Camera.main;
            if (_tv == null || _screenFace == null)
                return;
            _tv.enabled = false;
            if (eye == null || _karts.Count == 0)
                return;
            var to = _screenFace.transform.position - eye.transform.position;
            if (to.magnitude > 260f || Vector3.Dot(to, _screenFace.transform.forward) < 0f || !GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye), _screenFace.bounds))
                return;
            _cut -= dt;
            Vector3 Tower(int k) => Root.TransformPoint(U(Towers[k], TowerTop + 0.4));
            if (_tvAt < 0 || _cut <= 0.0)
            {
                int best = 0;
                double bs = -1.0;
                for (int k = 0; k < Towers.Length; k++)
                {
                    double s = k == _tvAt ? 0.4 : 0.0;
                    foreach (var p in _karts)
                        s += 1.0 / (1.0 + Math.Pow(Vector3.Distance(p, Tower(k)) / 28.0, 4.0));
                    if (s > bs)
                        (bs, best) = (s, k);
                }
                if (best != _tvAt)
                    _tvLook = Vector3.zero;
                _tvAt = best;
                _cut = 5.0;
            }
            var from = Tower(_tvAt);
            var near = _karts[0];
            foreach (var p in _karts)
                if ((p - from).sqrMagnitude < (near - from).sqrMagnitude)
                    near = p;
            _tvLook = _tvLook == Vector3.zero ? near : Vector3.Lerp(_tvLook, near, 1f - Mathf.Exp(-5f * (float)dt));
            if (++_tick % 5 != 0)
                return;
            _tv.transform.position = from;
            _tv.transform.rotation = Quaternion.LookRotation(_tvLook + Vector3.up * 0.5f - from);
            _tv.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(6f / Mathf.Max(8f, Vector3.Distance(from, _tvLook))) * Mathf.Rad2Deg, 14f, 50f);
            _tv.enabled = true;
        }

        // ------------------------------------------------------------------ up in the air

        void Balloons()
        {
            var at = new[] { (V(-70, -150), 46.0), (V(60, -30), 58.0), (V(200, -90), 42.0), (V(150, 90), 52.0) };
            for (int k = 0; k < at.Length; k++)
            {
                var m = new PaintMesh();
                Color a = Teams[(k * 3) % 10], b = k % 2 == 0 ? WhiteC : GoldC;
                m.Ball(new Vector3(0f, 8f, 0f), new Vector3(6f, 6.6f, 6f), a, 20, 12, (i, j) => j == 5 || j == 6 ? b : i / 2 % 2 == 0 ? a : WhiteC);
                m.Bar(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 3.4f, 0f), 1f, 3.9f, a * 0.9f, 16);
                m.Box(new Vector3(0f, -1.9f, 0f), new Vector3(1.7f, 1.2f, 1.7f), new Color(0.5f, 0.32f, 0.16f), true);
                foreach (var s in new[] { new Vector3(-0.8f, 0, -0.8f), new Vector3(0.8f, 0, -0.8f), new Vector3(0.8f, 0, 0.8f), new Vector3(-0.8f, 0, 0.8f) })
                    m.Bar(s + Vector3.down * 1.3f, s * 1.1f + Vector3.up * 0.3f, 0.03f, DarkC, 4);
                var g = m.Commit(Root, "balloon", false);
                if (g != null)
                    _balloons.Add((g.transform, U(at[k].Item1, at[k].Item2), k * 1.9f));
            }
            var z = new PaintMesh();
            z.Ball(Vector3.zero, new Vector3(4f, 4f, 13f), WhiteC, 16, 12, (i, j) => Mathf.Abs(j - 5.5f) < 1f ? RedC : WhiteC);
            foreach (float d in new[] { 0f, 90f, 180f, 270f })
            {
                var q = Quaternion.Euler(0f, 0f, d);
                z.Sheet(q * new Vector3(0f, 1.8f, -9f), q * new Vector3(0f, 5f, -11.5f), q * new Vector3(0f, 5f, -14f), q * new Vector3(0f, 1f, -12.5f), RedC);
            }
            z.Box(new Vector3(0f, -4.3f, 1.5f), new Vector3(1.6f, 1.3f, 5f), Navy, true);
            var hull = z.Commit(Root, "blimp", false);
            if (hull == null)
                return;
            _blimp = hull.transform;
            var crest = KartArt.Sticker("court", RedC, GoldC);
            foreach (float s in new[] { -1f, 1f })
            {
                var g = Picture(Vector3.zero, Vector3.right * s, 5f, 5f, crest, "crest");
                if (g == null)
                    continue;
                g.transform.SetParent(_blimp, false);
                g.transform.localPosition = new Vector3(s * 4.05f, 0f, 1f);
            }
        }
    }
}
