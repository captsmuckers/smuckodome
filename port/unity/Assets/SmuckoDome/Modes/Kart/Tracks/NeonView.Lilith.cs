using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The screen over SMUCKO'S door: Lilith herself, live (a small stage far under the town with a camera of its own), slowly turning
    /// her head after the karts. Without her model, a stand-in made here with the same hair, lips and habits.</summary>
    public sealed partial class NeonView
    {
        static readonly Vec2 ScreenAt = new Vec2(-1f, -77.2f);
        const float ScreenW = 13.4f, ScreenH = 10.2f, ScreenFoot = 16.6f;
        RenderTexture? _lilithTex;
        Camera? _lilithCam;
        Renderer? _lilithFace;
        LilithGaze? _gaze;
        readonly List<Vector3> _kartsNow = new List<Vector3>();
        int _lilithTick;

        void LilithScreen()
        {
            if (!Draws)
                return;
            var f = Face(V(0, 1));
            var at = U(ScreenAt, ScreenFoot + ScreenH * 0.5f);
            var iron = Lit("balcony", new Color(0.05f, 0.05f, 0.07f), 0.5f, 0.4f);
            var h = new Heap();
            h.Box(iron, at - f * 0.1f, new Vector3(ScreenW + 0.8f, ScreenH + 0.8f, 0.5f));
            foreach (float s in new[] { -1f, 1f })
                h.Box(Tube(0), at + f * 0.2f + Vector3.right * s * (ScreenW * 0.5f + 0.25f), new Vector3(0.16f, ScreenH + 0.66f, 0.16f)).Box(Tube(0), at + f * 0.2f + Vector3.up * s * (ScreenH * 0.5f + 0.25f), new Vector3(ScreenW + 0.5f, 0.16f, 0.16f));
            h.Put(Root, "screen");
            _lilithTex = new RenderTexture(640, 487, 16) { name = "lilith's screen", antiAliasing = 4 };
            var mat = Mats.Unlit(new Color(1.25f, 1.2f, 1.25f), "lilith's screen");
            mat.SetTexture("_BaseMap", _lilithTex);
            var face = new GameObject("picture");
            face.transform.SetParent(Root, false);
            face.transform.localPosition = at + f * 0.17f;
            face.transform.localRotation = Quaternion.LookRotation(-f, Vector3.up);
            face.transform.localScale = new Vector3(ScreenW * 0.5f, ScreenH * 0.5f, 1f);
            face.AddComponent<MeshFilter>().sharedMesh = SoftPuff.Quad;
            _lilithFace = face.AddComponent<MeshRenderer>();
            _lilithFace.sharedMaterial = mat;
            _lilithFace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // her stage
            var stage = new GameObject("lilith's stage").transform;
            stage.SetParent(Root, false);
            stage.localPosition = U(ScreenAt, -260.0);
            var back = new Heap();
            var velvet = Lit("velvet", new Color(0.4f, 0.02f, 0.08f), 0.15f);
            for (float x = -2.6f; x < 2.7f; x += 0.3f)
                back.Box(velvet, new Vector3(x, 1.4f, 1.5f), new Vector3(0.26f, 4.5f, 0.26f), Quaternion.Euler(0, 45, 0));
            for (int k = 0; k < 16; k++)   // (bottles and bulbs on a bar behind her)
                back.Box(Tube(k), new Vector3(-1.5f + 0.2f * k, 1.33f + 0.05f * (k % 3), 1.1f), new Vector3(0.07f, 0.24f + 0.08f * (k % 3), 0.07f));
            back.Box(iron, new Vector3(0, 1.18f, 1.1f), new Vector3(4f, 0.05f, 0.3f));
            back.Put(stage, "bar");
            _gaze = LilithGaze.Make(stage);
            void Lamp(Vector3 p, Color c, float power)
            {
                var g = new GameObject("lamp");
                g.transform.SetParent(stage, false);
                g.transform.localPosition = p;
                var l = g.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = c;
                l.intensity = power;
                l.range = 6f;
                l.shadows = LightShadows.None;
            }
            Lamp(new Vector3(-0.8f, 2.1f, -1.3f), new Color(1f, 0.78f, 0.66f), 3.2f);
            Lamp(new Vector3(1.1f, 1.7f, 0.5f), new Color(1f, 0.15f, 0.45f), 3.4f);
            Lamp(new Vector3(-1.2f, 1.5f, 0.6f), new Color(0.2f, 0.7f, 1f), 1.8f);
            _lilithCam = ScreenCamera.Make(stage, _lilithTex, new Color(0.05f, 0.005f, 0.02f), 8f);
            _lilithCam.allowMSAA = true;
            _lilithCam.fieldOfView = 19f;
            _lilithCam.transform.localPosition = new Vector3(0, _gaze.EyeH - 0.07f, -2.0f);
            _lilithCam.transform.localRotation = Quaternion.identity;
        }

        void LilithFrame(double t)
        {
            if (_lilithCam == null || _lilithFace == null || _gaze == null)
                return;
            _lilithCam.enabled = false;
            var eye = Camera.main;
            if (eye == null)
                return;
            var to = _lilithFace.transform.position - eye.transform.position;
            if (to.magnitude > 190f || Vector3.Dot(to, _lilithFace.transform.forward) < 0f || !GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye), _lilithFace.bounds))
                return;
            _lilithCam.enabled = _lilithTick++ % 2 == 0;
            // she watches whoever is nearest on the boulevard; nobody there: a slow look round
            _kartsNow.Clear();
            foreach (var kv in M.Game.Entities)
                if (kv.Value is VehicleBody v && v.Valid && v.VehicleKind == "kart")
                    _kartsNow.Add(Root.InverseTransformPoint(v.transform.position));
            var screen = U(ScreenAt);
            float best = 95f, yaw = 24f * Mathf.Sin((float)t * 0.4f);
            foreach (var p in _kartsNow)
            {
                var d = p - screen;
                if (d.z > -3f || d.magnitude > best)
                    continue;
                best = d.magnitude;
                yaw = -Mathf.Atan2(d.x, -d.z) * Mathf.Rad2Deg;
            }
            _gaze.Yaw = Mathf.Clamp(yaw * 1.5f, -46f, 46f);
        }

        public override void Gone()
        {
            base.Gone();
            SetPower(1f);   // (some of these materials are the whole game's)
            if (_lilithTex == null)
                return;
            if (_lilithCam != null)
                _lilithCam.targetTexture = null;
            _lilithTex.Release();
            UnityEngine.Object.Destroy(_lilithTex);
            _lilithTex = null;
        }
    }

    /// <summary>Lilith from the shoulders up, for a screen: breathing, blinking, a wink now and then, her head turned to <see cref="Yaw"/>.
    /// Facing her stage's -z.</summary>
    public sealed class LilithGaze : MonoBehaviour
    {
        /// <summary>Degrees she should be looking to the side (+ = toward the stage's -x, clockwise from above).</summary>
        public float Yaw;
        public float EyeH = 1.62f;
        float _yaw;
        Transform? _neck, _head, _jaw;
        Quaternion _jawRot;
        SkinnedMeshRenderer? _face;
        int _l = -1, _r = -1;
        float _full = 100f;

        public static LilithGaze Make(Transform stage)
        {
            var g = new GameObject("lilith");
            g.transform.SetParent(stage, false);
            g.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var z = g.AddComponent<LilithGaze>();
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null || !z.Her(prefab))
                z.StandIn();
            return z;
        }

        bool Her(GameObject prefab)
        {
            var her = Instantiate(prefab, transform);
            var b = new Bounds(her.transform.position, Vector3.zero);
            foreach (var r in her.GetComponentsInChildren<Renderer>())
                b.Encapsulate(r.bounds);
            her.transform.localScale *= Lilith.Height / Mathf.Max(0.01f, b.size.y);
            var a = her.GetComponentInChildren<Animator>();
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            if (a == null || a.avatar == null || !a.avatar.isHuman || ctl == null)
            {
                Destroy(her);
                return false;
            }
            _jaw = a.GetBoneTransform(HumanBodyBones.Jaw);
            if (_jaw != null)
                _jawRot = _jaw.localRotation;
            a.runtimeAnimatorController = ctl;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind();
            a.Play("Breathing Idle", 0, 0f);
            a.Update(0f);
            _neck = a.GetBoneTransform(HumanBodyBones.Neck);
            _head = a.GetBoneTransform(HumanBodyBones.Head);
            foreach (var r in her.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = true;
                if (r.sharedMesh == null || r.sharedMesh.GetBlendShapeIndex("eyeBlinkLeft") < 0)
                    continue;
                _face = r;
                _l = r.sharedMesh.GetBlendShapeIndex("eyeBlinkLeft");
                _r = r.sharedMesh.GetBlendShapeIndex("eyeBlinkRight");
                _full = r.sharedMesh.GetBlendShapeFrameWeight(_l, r.sharedMesh.GetBlendShapeFrameCount(_l) - 1);
            }
            if (_head != null)
                EyeH = transform.InverseTransformPoint(_head.position).y + 0.07f;
            return _head != null;
        }

        /// <summary>The stand-in: black hair, pale, red lips, a red dress.</summary>
        void StandIn()
        {
            new ToyMesh().Lathe(new Vector3(0, 0.9f, 0), C.Wine, new[] { (0.16f, 0f), (0.21f, 0.3f), (0.2f, 0.42f) }, 16, null, 0.65f)
                .Lathe(new Vector3(0, 1.3f, 0), C.Skin1, new[] { (0.21f, 0f), (0.17f, 0.07f), (0.06f, 0.12f), (0.055f, 0.2f) }, 16, null, 0.7f).Put(transform, "body", false);
            var h = new GameObject("head").transform;
            h.SetParent(transform, false);
            h.localPosition = new Vector3(0, 1.6f, 0);
            var m = new ToyMesh().Ball(Vector3.zero, 0.135f, C.Skin1, 1.2f).Ball(new Vector3(0, 0.03f, -0.035f), 0.16f, C.Black, 1.15f);
            m.Lathe(new Vector3(0, -0.36f, -0.06f), C.Black, new[] { (0.13f, 0f), (0.17f, 0.2f), (0.16f, 0.4f), (0f, 0.5f) }, 14, null, 0.6f);
            foreach (float s in new[] { -1f, 1f })
                m.Ball(new Vector3(s * 0.05f, 0.015f, 0.118f), 0.024f, C.White, 0.7f).Ball(new Vector3(s * 0.05f, 0.015f, 0.134f), 0.012f, C.Black)
                    .Box(new Vector3(s * 0.052f, 0.045f, 0.128f), new Vector3(0.055f, 0.009f, 0.012f), C.Black, Quaternion.Euler(0, 0, s * 14f));
            m.Ball(new Vector3(0, -0.075f, 0.12f), 0.03f, C.Red, 0.5f).Put(h, "face", false);
            _head = h;
        }

        void LateUpdate()
        {
            _yaw = Mathf.Lerp(_yaw, Yaw, 1f - Mathf.Exp(-2.4f * Time.deltaTime));
            if (_jaw != null)
                _jaw.localRotation = _jawRot;
            var up = transform.up;
            if (_neck != null)
            {
                _neck.rotation = Quaternion.AngleAxis(_yaw * 0.35f, up) * _neck.rotation;
                if (_head != null)
                    _head.rotation = Quaternion.AngleAxis(_yaw * 0.65f, up) * _head.rotation;
            }
            else if (_head != null)
                _head.localRotation = Quaternion.Euler(0, _yaw, 3f * Mathf.Sin(Time.time * 0.7f));
            if (_face == null)
                return;
            float t = Time.time, blink = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(t, 4.3f) - 0.12f) / 0.1f), wink = Mathf.Clamp01(1.6f - Mathf.Abs(Mathf.Repeat(t, 11f) - 7f) / 0.18f);
            _face.SetBlendShapeWeight(_l, Mathf.Max(blink, wink) * _full);
            _face.SetBlendShapeWeight(_r, blink * _full);
        }
    }
}
