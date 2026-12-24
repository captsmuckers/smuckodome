using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>Lilith in the race (Core KartLilith.cs): her coffin roadster, herself at the wheel, the bats.</summary>
    public sealed partial class KartThingsView
    {
        KartLilithDriver? _her;
        Look? _herLook;
        Vector3 _herDir;
        float _herYaw;

        /// <summary>Her kart on this screen, or null.</summary>
        public Transform? LilithAt => _herLook != null && _herLook.T != null ? _herLook.T : null;

        static Material? _lacquer;
        /// <summary>Black lacquer, polished: it shows the sky and the lamps.</summary>
        static Material Lacquer
        {
            get
            {
                if (_lacquer != null)
                    return _lacquer;
                _lacquer = new Material(KartKit.Paint) { name = "coffin lacquer" };
                _lacquer.SetFloat("_Smoothness", 0.93f);
                _lacquer.SetFloat("_Metallic", 0.25f);
                _lacquer.SetColor("_EmissionColor", Color.black);
                return _lacquer;
            }
        }

        Look? _warm;
        int _warmed;

        /// <summary>While everyone waits on the grid she's made and drawn once, a few millimetres big in front of the lens, and her lines are read (off this
        /// thread): her model and its textures took a sixth of a second in the middle of the race, the first time somebody called her.</summary>
        void WarmLilith()
        {
            if (_warmed > 4 || Camera.main is not { } cam)
                return;
            if (_warmed++ == 0)
            {
                KartLilithVoice.Warm();
                if (_herLook != null)   // (joined with her already out)
                    _warmed = 9;
                else
                {
                    _warm = new Look { T = new GameObject("lilith, warming up").transform };
                    _warm.T.SetParent(_v.Root, false);
                    MakeLilith(new KartThing { Kind = "lilith", Age = 99.0, Vel = new System.Numerics.Vector3(0, 0, -1) }, _warm, true);
                    _her = null;
                    _herLook = null;
                    _warm.T.localScale = Vector3.one * 0.002f;
                }
            }
            if (_warm == null)
                return;
            if (_warmed > 4)
            {
                Object.Destroy(_warm.T.gameObject);
                _warm = null;
                return;
            }
            _warm.T.position = cam.transform.position + cam.transform.forward * 1.5f;
        }

        void MakeLilith(KartThing t, Look l, bool warming = false)
        {
            _herLook = l;
            var v = t.Vel.ToUnity();
            l.T.rotation = Quaternion.LookRotation(v.sqrMagnitude > 0.1f ? v : Vector3.forward);
            var body = new GameObject("coffin roadster").transform;
            body.SetParent(l.T, false);
            l.Turn = body;
            KartWeaponArt.Shape(body, "coffin roadster", KartWeaponArt.Roadster);
            KartWeaponArt.Shape(body, "coffin lacquer", KartWeaponArt.Lacquer).GetComponent<Renderer>().sharedMaterial = Lacquer;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var w = KartWeaponArt.Shape(body, front ? "roadster wheel" : "roadster wheel big", k => KartWeaponArt.Wheel(k, front ? 0.36f : 0.47f, front ? 0.2f : 0.3f)).transform;
                w.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * (front ? 0.78f : 0.98f), front ? 0.36f : 0.47f, front ? 1.35f : -1.15f);
                l.Wheels.Add(w);
            }
            // 0, 1: her lamps, blood red, 2, 3: their light on the road, far ahead of her: it comes up between your wheels first
            foreach (float s in new[] { -1f, 1f })
                KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.52f * s, 0.62f, 1.76f), Vector3.one * 0.36f), new Color(1.7f, 0.04f, 0.03f));
            foreach (float s in new[] { -1f, 1f })
                KartKit.Tint(Piece(l, KartKit.Beam, KartKit.Light, new Vector3(0.62f * s, 0.12f, 2f), new Vector3(1f, 0.02f, 17f)), new Color(0.75f, 0.02f, 0.02f));
            for (int i = 0; i < 6; i++)   // 4..9: her candles, three a side behind her
                KartKit.Tint(Piece(l, KartKit.Flame, KartKit.Light, KartWeaponArt.Candle(i) + Vector3.up * 0.2f, new Vector3(0.3f, 0.34f, 0.3f)), new Color(2.8f, 1.3f, 0.25f));
            foreach (var p in l.Parts)
                if (p.transform.parent == l.T)
                    p.transform.SetParent(body, false);
            var lamp = new GameObject("red light").AddComponent<Light>();
            lamp.transform.SetParent(l.T, false);
            lamp.transform.localPosition = new Vector3(0f, 1.6f, 4.5f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.08f, 0.05f);
            lamp.intensity = 14f;
            lamp.range = 16f;
            lamp.shadows = LightShadows.None;
            // (and a candle's worth on her)
            var glow = new GameObject("candle light").AddComponent<Light>();
            glow.transform.SetParent(body, false);
            glow.transform.localPosition = new Vector3(0.5f, 1.9f, 0.6f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.72f, 0.5f);
            glow.intensity = 2.2f;
            glow.range = 3.2f;
            glow.shadows = LightShadows.None;
            _her = new KartLilithDriver(body, new Vector3(0f, 0.76f, -0.74f));
            if (warming)
            {
                lamp.enabled = glow.enabled = false;
                return;
            }
            for (int i = 0; i < 7; i++)
                KartBat.Escort(_v.Root, l.T, i);
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "kart_lilith", -60.0);
            _herDir = l.T.forward;
            if (t.Age < 1.0)
                Swarm(l.T.position, 26, _herDir * 5f);
        }

        void FrameLilith(KartThing t, Look l, float dt)
        {
            Steer(t, l, dt);
            var f = l.T.forward;
            float turn = dt > 0f ? Vector3.SignedAngle(_herDir, f, Vector3.up) / dt : 0f, v = t.Vel.ToUnity().magnitude;
            _herDir = f;
            _herYaw = Mathf.Lerp(_herYaw, Mathf.Clamp(turn, -120f, 120f), 1f - Mathf.Exp(-8f * dt));
            l.Turn!.localRotation = Quaternion.Euler(Mathf.Sin(_v.Clock * (Calm.On ? 1.9f : 27f)) * 0.35f, 0f, _herYaw * 0.045f + Mathf.Sin(_v.Clock * (Calm.On ? 1.4f : 19f)) * 0.3f);
            for (int i = 0; i < l.Wheels.Count; i++)
            {
                l.Wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? Mathf.Clamp(_herYaw * 0.28f, -28f, 28f) : 0f, 0f) * Quaternion.Euler(Mathf.Repeat((l.Wheels[i].localPosition.z > 0f ? 160f : 122f) * _v.Clock * v, 360f), 0f, 0f);
            }
            for (int i = 0; i < 6; i++)   // (the candles stream back)
            {
                var c = l.Parts[4 + i].transform;
                float k = (Calm.On ? 0.95f : 0.85f) + (Calm.On ? 0.1f : 0.3f) * Mathf.PerlinNoise(_v.Clock * (Calm.On ? 0.7f : 9f), i * 3.7f);
                c.localRotation = Quaternion.Euler(-Mathf.Clamp(v * 2.2f, 0f, 62f), 0f, 12f * Mathf.Sin(_v.Clock * (Calm.On ? 1.7f : 13f) + i));
                c.localScale = new Vector3(0.3f, 0.34f * k, 0.3f);
            }
            _her?.Frame(dt, _herYaw);
            if (l.Loop != null)
            {
                l.Loop.volume = (float)(0.6 * Volumes.Gain("SFX"));
                l.Loop.pitch = 0.75f + Mathf.Clamp(v, 0f, 45f) * 0.013f;
            }
            l.Next -= dt;
            if (l.Next <= 0f && v > 6f)
            {
                l.Next = 0.07f;
                _v.Smoke(l.T.position - f * 1.9f + Vector3.up * 0.3f, -f * 1.5f + Vector3.up * 0.8f, _v.R(0.7f, 1.2f), new Color(0.24f, 0.07f, 0.12f, 0.5f), 0.7f);
            }
        }

        public void LilithFires(Transform at, bool hit)
        {
            if (_her == null || _herLook == null || _herLook.T == null)
                return;
            _her.Fire(at);
            var to = at.position + Vector3.up * 0.5f;
            var m = _her.Muzzle;
            bool glow = _v.Flash(m, (to - m).normalized, 1.8f, _herLook.T);
            for (int i = 0; glow && i < (Calm.On ? 1 : 3); i++)
                _v.Tracer(m, to);
            _v.Smoke(m, Vector3.up, 0.8f, new Color(0.9f, 0.85f, 0.86f, 0.5f));
            if (hit && glow)
                _v.Glow(KartKit.Star, to, Quaternion.LookRotation(m - to), Vector3.one * (Calm.On ? 0.6f : 1.3f), Vector3.one * 0.3f, (Calm.On ? new Color(0.35f, 0.12f, 0.07f) : new Color(3f, 0.9f, 0.5f)), (Calm.On ? new Color(0.2f, 0.02f, 0f) : new Color(1.2f, 0.05f, 0f)), 0.16f);
        }

        public void LilithTalks(AudioClip clip) => _her?.Talk(clip);

        /// <summary>Bats out of p, all ways, up and away.</summary>
        void Swarm(Vector3 p, int n, Vector3 along)
        {
            for (int i = 0; i < n; i++)
                KartBat.Loose(_v.Root, p + new Vector3(_v.R(-0.9f, 0.9f), _v.R(0.2f, 1.7f), _v.R(-0.9f, 0.9f)),
                    along * _v.R(0.4f, 1.1f) + new Vector3(_v.R(-7f, 7f), _v.R(1.5f, 7f), _v.R(-7f, 7f)), _v.R(1.3f, 2.8f), _v.R(0.8f, 1.7f), _v.R(0f, 6f));
            KartMix.At("kart_bats", p.ToGd(), 1.5, 1.0);
        }

        /// <summary>She's gone: where her kart was there's only bats.</summary>
        void LilithLeaves(Look l)
        {
            Swarm(l.T.position, 60, _herDir * 9f);
            for (int i = 0; i < 9; i++)
                _v.Smoke(l.T.position + Vector3.up * _v.R(0.3f, 1.5f), _herDir * 4f + new Vector3(_v.R(-3f, 3f), _v.R(0f, 3f), _v.R(-3f, 3f)), _v.R(1.6f, 2.6f), new Color(0.14f, 0.05f, 0.1f, 0.8f), 1f);
            _her = null;
            _herLook = null;
        }
    }

    /// <summary>One bat: it flies off by itself, or goes round her kart. Looks only.</summary>
    public sealed class KartBat : MonoBehaviour
    {
        Transform _l = null!, _r = null!;
        Transform? _with;
        bool _escort;
        Vector3 _v;
        float _t, _life, _seed;

        static KartBat Make(Transform root, float size, float seed)
        {
            var g = new GameObject("bat");
            g.transform.SetParent(root, false);
            g.transform.localScale = Vector3.one * size;
            KartWeaponArt.Shape(g.transform, "bat body", KartWeaponArt.BatBody, false);
            var b = g.AddComponent<KartBat>();
            b._l = KartWeaponArt.Shape(g.transform, "bat wing", KartWeaponArt.BatWing, false).transform;
            b._r = KartWeaponArt.Shape(g.transform, "bat wing", KartWeaponArt.BatWing, false).transform;
            b._r.localScale = new Vector3(-1f, 1f, 1f);
            b._seed = seed;
            return b;
        }

        public static void Loose(Transform root, Vector3 at, Vector3 v, float life, float size, float seed)
        {
            var b = Make(root, size, seed);
            b.transform.position = at;
            b._v = v;
            b._life = life;
        }

        public static void Escort(Transform root, Transform with, int i)
        {
            var b = Make(root, 0.75f, i * 1.9f);
            b._with = with;
            b._escort = true;
            b.transform.position = with.position;
        }

        void Update()
        {
            if (KartItemsView.Freeze)
                return;
            float dt = Time.deltaTime;
            _t += dt;
            float flap = Mathf.Sin(_t * (Calm.On ? 6f : 26f) + _seed * 5f) * 52f + 12f;
            _l.localRotation = Quaternion.Euler(0f, 0f, flap);
            _r.localRotation = Quaternion.Euler(0f, 0f, -flap);
            if (_escort)
            {
                if (_with == null)
                {
                    _escort = false;   // (she's gone: off with the others)
                    _v = new Vector3(Mathf.Sin(_seed * 7f) * 6f, 4f, Mathf.Cos(_seed * 7f) * 6f);
                    _life = _t + 2f;
                    return;
                }
                float a = _t * 2.1f + _seed;
                var to = _with.TransformPoint(new Vector3(Mathf.Cos(a) * 1.9f, 1.7f + 0.6f * Mathf.Sin(_t * 1.7f + _seed * 3f), Mathf.Sin(a) * 2.2f + 0.6f));
                var d = to - transform.position;
                transform.position = d.sqrMagnitude > 100f ? to : Vector3.Lerp(transform.position, to, 1f - Mathf.Exp(-14f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, _with.rotation * Quaternion.Euler(-10f, Mathf.Sin(a) * 40f, 0f), 1f - Mathf.Exp(-8f * dt));
                return;
            }
            if (_t > _life)
            {
                Destroy(gameObject);
                return;
            }
            _v += new Vector3(Mathf.Sin(_t * 7f + _seed * 9f) * 14f, 3.5f + Mathf.Sin(_t * 5f + _seed) * 6f, Mathf.Cos(_t * 6f + _seed * 4f) * 14f) * dt;
            transform.position += _v * dt;
            if (_v.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_v), 1f - Mathf.Exp(-9f * dt));
            float left = (_life - _t) / 0.5f;
            if (left < 1f)
                transform.localScale *= Mathf.Clamp01(1f - dt * 3f);
        }
    }

    /// <summary>
    /// Lilith at the wheel: her own model as it is (Game/Entities/Lilith*.cs is the bar's: standing work, IK to the counter), sat down here
    /// by turning her bones: legs away under the coffin's lid, left hand on the wheel, the right with a long pistol, up by her
    /// shoulder until there's somebody to point it at. She leans with the bends, looks at whoever she's shooting, blinks, and her mouth goes
    /// with the recording. Without the pack a stand-in sits there.
    /// </summary>
    public sealed class KartLilithDriver
    {
        readonly Transform _car;
        readonly Vector3 _seat;
        readonly Dictionary<HumanBodyBones, Transform> _b = new Dictionary<HumanBodyBones, Transform>();
        readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        readonly List<(SkinnedMeshRenderer R, int Blink0, int Blink1, int Jaw, int Smile)> _faces = new List<(SkinnedMeshRenderer, int, int, int, int)>();
        readonly Transform _gun;
        readonly Transform? _body;
        Vector3 _hipsAt;
        Transform? _at;
        float _aim, _hold, _kick, _t, _lean, _leanV, _nod, _nodV, _blink = 2f, _jaw;
        float[]? _wave;
        float _talk;
        Vector3 _look = Vector3.forward, _point = Vector3.forward;

        static readonly HumanBodyBones[] Used =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal,
        };

        public KartLilithDriver(Transform car, Vector3 seat)
        {
            _car = car;
            _seat = seat;
            var holder = new GameObject("lilith").transform;
            holder.SetParent(car, false);
            var g = Models.Place(holder, Lilith.Model, Vector3.zero, Quaternion.identity, new Vector3(0f, Lilith.Height, 0f), false);
            var an = g != null ? g.GetComponentInChildren<Animator>() : null;
            _gun = KartWeaponArt.Shape(car, "lilith's pistol", KartWeaponArt.LongPistol).transform;
            if (g == null || an == null || an.avatar == null || !an.avatar.isHuman)
            {
                if (g == null)
                    g = Models.Place(holder, "characters/character-female-d", Vector3.zero, Quaternion.identity, new Vector3(0f, 1.7f, 0f), false);
                if (g != null)
                    g.transform.localPosition += seat + Vector3.down * 0.55f;
                _gun.localPosition = seat + new Vector3(0.55f, 0.75f, 0.35f);
                return;
            }
            _body = g.transform;
            an.enabled = false;
            // her hands closed (the humanoid's fingers), everything else as the model stands
            using (var ph = new HumanPoseHandler(an.avatar, an.transform))
            {
                var pose = new HumanPose();
                ph.GetHumanPose(ref pose);
                for (int i = 0; i < pose.muscles.Length; i++)
                {
                    string m = HumanTrait.MuscleName[i];
                    bool finger = m.Contains("Index") || m.Contains("Middle") || m.Contains("Ring") || m.Contains("Little");
                    if (finger && m.EndsWith("Stretched", StringComparison.Ordinal))
                        pose.muscles[i] = m.StartsWith("Right Index", StringComparison.Ordinal) ? -0.15f : -0.75f;
                    else if (m.Contains("Thumb") && m.EndsWith("Stretched", StringComparison.Ordinal))
                        pose.muscles[i] = -0.3f;
                }
                ph.SetHumanPose(ref pose);
            }
            foreach (var h in Used)
                if (an.GetBoneTransform(h) is { } x)
                {
                    _b[h] = x;
                    _rest[x] = x.localRotation;
                }
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen = true;
                var m = r.sharedMesh;
                if (m == null || m.blendShapeCount == 0)
                    continue;
                int F(string n)
                {
                    for (int i = 0; i < m.blendShapeCount; i++)
                        if (m.GetBlendShapeName(i).EndsWith(n, StringComparison.OrdinalIgnoreCase))
                            return i;
                    return -1;
                }
                _faces.Add((r, F("eyeBlinkLeft"), F("eyeBlinkRight"), F("jawOpen"), F("mouthSmileLeft")));
            }
            Frame(0f, 0f);
        }

        public Vector3 Muzzle => _gun.TransformPoint(new Vector3(0f, 0.06f, 0.62f));

        public void Fire(Transform at)
        {
            _at = at;
            _hold = 0.7f;
            _aim = Mathf.Max(_aim, 0.8f);
            _kick = 1f;
        }

        public void Talk(AudioClip clip)
        {
            _wave = new float[clip.samples * clip.channels];
            clip.GetData(_wave, 0);
            _talk = 0f;
            _rate = clip.frequency * clip.channels;
        }
        float _rate = 24000f;

        /// <summary>Turns a bone so its child lies along dir (the car's space), roll kept as it is.</summary>
        void Point(HumanBodyBones bone, HumanBodyBones child, Vector3 dir)
        {
            if (!_b.TryGetValue(bone, out var a) || !_b.TryGetValue(child, out var c))
                return;
            a.rotation = Quaternion.FromToRotation(c.position - a.position, _car.TransformDirection(dir)) * a.rotation;
        }

        void Turn(HumanBodyBones bone, float pitch, float yaw, float roll)
        {
            if (_b.TryGetValue(bone, out var a))
                a.rotation = _car.rotation * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(_car.rotation) * a.rotation;
        }

        /// <summary>The upper and lower arm to put the hand at `to` (the car's space), the elbow out toward `bend`.</summary>
        void Reach(HumanBodyBones up, HumanBodyBones low, HumanBodyBones hand, Vector3 to, Vector3 bend)
        {
            if (!_b.TryGetValue(up, out var a) || !_b.TryGetValue(low, out var b) || !_b.TryGetValue(hand, out var c))
                return;
            float l1 = Vector3.Distance(a.position, b.position), l2 = Vector3.Distance(b.position, c.position);
            var s = _car.InverseTransformPoint(a.position);
            var d = to - s;
            float len = Mathf.Clamp(d.magnitude, 0.1f, l1 + l2 - 0.005f);
            var n = d.normalized;
            float x = (l1 * l1 - l2 * l2 + len * len) / (2f * len), h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            var o = Vector3.ProjectOnPlane(bend, n).normalized;
            var elbow = s + n * x + o * h;
            Point(up, low, elbow - s);
            Point(low, hand, s + n * len - elbow);
        }

        /// <summary>yaw: how fast the kart turns (degrees a second).</summary>
        public void Frame(float dt, float yaw)
        {
            _t += dt;
            _hold = Mathf.Max(0f, _hold - dt);
            _aim = Mathf.MoveTowards(_aim, _hold > 0f ? 1f : 0f, dt * (_hold > 0f ? 9f : 2.4f));
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 4.5f);
            if (_body == null)
                return;
            // a loose spring from the seat up: she leans in late and settles late
            for (int i = 0; i < 4; i++)
            {
                float h = dt / 4f;
                _leanV += (46f * (yaw * 0.16f - _lean) - 7.5f * _leanV) * h;
                _lean += _leanV * h;
                _nodV += (60f * (-_kick * 9f + Mathf.Sin(_t * 6.3f) * 1.2f + Mathf.Sin(_t * 2.1f) * 1.6f - _nod) - 9f * _nodV) * h;
                _nod += _nodV * h;
            }
            var to = _at != null && _aim > 0.02f ? _car.InverseTransformPoint((_at.TryGetComponent<EntityBase>(out var seen) ? seen.DrawnPose.position : _at.position) + Vector3.up * 0.5f) : Vector3.forward * 20f + Vector3.up;
            foreach (var kv in _rest)
                kv.Key.localRotation = kv.Value;
            // sat down: her hips in the seat
            var hips = _b[HumanBodyBones.Hips];
            Turn(HumanBodyBones.Hips, -14f, 0f, 0f);
            hips.position = _car.TransformPoint(_seat);
            Turn(HumanBodyBones.Spine, 5f + _nod * 0.4f, 0f, -_lean * 0.45f);
            Turn(HumanBodyBones.Chest, 7f + _nod * 0.6f, 0f, -_lean * 0.55f);
            Point(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, new Vector3(-0.16f, 0.12f, 1f));
            Point(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, new Vector3(0.16f, 0.12f, 1f));
            Point(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, new Vector3(0f, -0.42f, 1f));
            Point(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, new Vector3(0f, -0.42f, 1f));
            // left hand on top of the wheel, going with it
            float w = Mathf.Clamp(yaw * 0.5f, -45f, 45f) * Mathf.Deg2Rad;
            var grip = KartWeaponArt.WheelAt + new Vector3(Mathf.Sin(w) * 0.17f - 0.03f, Mathf.Cos(w) * 0.17f + 0.03f, -0.06f);
            Reach(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, grip, new Vector3(-1f, -0.6f, -0.2f));
            Point(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, new Vector3(0.45f, -0.2f, 1f));
            // the right: up by her shoulder, or out at whoever it is
            var sh = _car.InverseTransformPoint(_b[HumanBodyBones.RightUpperArm].position);
            var dir = (to - sh).normalized;
            _point = Vector3.Slerp(_point, dir, dt > 0f ? 1f - Mathf.Exp(-16f * dt) : 1f).normalized;
            float e = _aim * _aim * (3f - 2f * _aim);
            var rest = sh + new Vector3(0.2f, 0.1f + 0.015f * Mathf.Sin(_t * 3.1f), 0.24f);
            var hand = Vector3.Lerp(rest, sh + _point * (0.5f - 0.1f * _kick), e);
            Reach(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, hand, new Vector3(1f, -0.9f, -0.3f));
            var barrel = Vector3.Slerp(new Vector3(-0.12f, 1f, 0.22f), _point + Vector3.up * (0.55f * _kick), e).normalized;
            Point(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, Vector3.Slerp(new Vector3(-0.1f, 0.8f, 0.5f), _point, e));
            var palm = _b.TryGetValue(HumanBodyBones.RightMiddleProximal, out var mp) ? mp.position : _b[HumanBodyBones.RightHand].position;
            _gun.position = palm;
            _gun.rotation = _car.rotation * Quaternion.LookRotation(barrel, Vector3.Slerp(new Vector3(0f, 0.2f, -1f), Vector3.up, e));
            // her eyes where the gun is, else up the road and into the bend
            var gaze = _aim > 0.1f ? (to - (sh + Vector3.up * 0.2f)).normalized : new Vector3(Mathf.Clamp(yaw * 0.008f, -0.6f, 0.6f), -0.04f, 1f).normalized;
            _look = Vector3.Slerp(_look, gaze, dt > 0f ? 1f - Mathf.Exp(-7f * dt) : 1f).normalized;
            float ly = Mathf.Clamp(Mathf.Atan2(_look.x, _look.z) * Mathf.Rad2Deg, -95f, 95f), lp = Mathf.Clamp(-Mathf.Asin(_look.y) * Mathf.Rad2Deg, -25f, 25f);
            Turn(HumanBodyBones.Chest, 0f, ly * 0.22f, 0f);
            Turn(HumanBodyBones.Neck, 2f + lp * 0.3f, ly * 0.32f, _lean * 0.3f);
            Turn(HumanBodyBones.Head, 2f + lp * 0.7f, ly * 0.46f, _lean * 0.35f + 4f * Mathf.Sin(_t * 0.9f));
            Face(dt);
        }

        void Face(float dt)
        {
            _blink -= dt;
            if (_blink < -0.16f)
                _blink = 1.4f + 3f * Mathf.PerlinNoise(_t, 0.3f);
            float shut = _blink < 0f ? 1f - Mathf.Abs(_blink + 0.08f) / 0.08f : 0f, open = 0f;
            if (_wave != null)
            {
                int i = (int)(_talk * _rate), n = (int)(0.03f * _rate);
                if (i >= _wave.Length)
                    _wave = null;
                else
                {
                    float s = 0f;
                    for (int k = i; k < Mathf.Min(i + n, _wave.Length); k++)
                        s += _wave[k] * _wave[k];
                    open = Mathf.Clamp01(Mathf.Sqrt(s / n) * 4.2f);
                }
                _talk += dt;
            }
            _jaw = Mathf.Lerp(_jaw, open, dt > 0f ? 1f - Mathf.Exp(-22f * dt) : 1f);
            foreach (var (r, b0, b1, jaw, smile) in _faces)
            {
                float full = 100f;
                if (b0 >= 0) r.SetBlendShapeWeight(b0, shut * full);
                if (b1 >= 0) r.SetBlendShapeWeight(b1, shut * full);
                if (jaw >= 0) r.SetBlendShapeWeight(jaw, _jaw * 55f);
                if (smile >= 0) r.SetBlendShapeWeight(smile, 38f);
            }
        }
    }

    public static partial class KartWeaponArt
    {
        static readonly Color Coffin = new Color(0.075f, 0.06f, 0.075f), Lid = new Color(0.12f, 0.09f, 0.11f), Velvet = new Color(0.5f, 0.02f, 0.05f), Blood = new Color(0.72f, 0.02f, 0.05f),
            Silver = new Color(0.4f, 0.4f, 0.45f), Wax = new Color(0.95f, 0.9f, 0.78f), BatSkin = new Color(0.1f, 0.05f, 0.08f), Membrane = new Color(0.3f, 0.02f, 0.06f);

        /// <summary>The middle of the roadster's steering wheel (its own space).</summary>
        public static readonly Vector3 WheelAt = new Vector3(0f, 1.02f, -0.16f);

        /// <summary>The foot of candle i's flame (three a side, behind her).</summary>
        public static Vector3 Candle(int i) => new Vector3((i % 2 == 0 ? -1f : 1f) * (0.42f + 0.17f * (i / 2)), 1.2f - 0.1f * (i / 2), -1.62f);

        /// <summary>A bat's wing: its leading bone bowed from root over the wrist to the tip, three fingers back from the wrist, the skin between
        /// them hollowed at the edge.</summary>
        static void Wing(KartKit k, Vector3 root, Vector3 tip, Vector3 back, Color skin, Color bone, float thick)
        {
            Vector3 span = tip - root, foot = root + back, wrist = root + span * 0.52f - back * 0.34f;
            Vector3 Q(Vector3 a, Vector3 b, Vector3 c, float u) => (1 - u) * (1 - u) * a + 2 * u * (1 - u) * b + u * u * c;
            var ends = new[] { tip, Vector3.Lerp(tip, foot, 0.36f) + back * 0.3f, Vector3.Lerp(tip, foot, 0.7f) + back * 0.22f, foot };
            for (int i = 0; i < 3; i++)
            {
                var hollow = Vector3.Lerp((ends[i] + ends[i + 1]) * 0.5f, wrist, 0.38f);
                for (int n = 0; n < 4; n++)
                    k.Plate(n % 2 == 0 ? skin : skin * 0.86f, i == 2 ? Vector3.Lerp(wrist, root, (n + 0.5f) / 4f) : wrist, Q(ends[i], hollow, ends[i + 1], n / 4f), Q(ends[i], hollow, ends[i + 1], (n + 1) / 4f));
            }
            k.Plate(skin, root, wrist, foot);
            Vector3 was = root;
            for (int n = 1; n <= 6; n++)
            {
                var at = Q(root, wrist + (wrist - (root + tip) * 0.5f) * 0.9f, tip, n / 6f);
                k.Rod(was, at, thick * (1.05f - 0.13f * (n - 1)), bone, thick * (1.05f - 0.13f * n), 6);
                was = at;
            }
            for (int i = 1; i < 4; i++)
                k.Rod(wrist, ends[i], thick * 0.6f, bone, thick * 0.22f, 5);
            k.Rod(wrist, wrist + (wrist - foot).normalized * (thick * 4f), thick * 0.7f, bone, 0.002f, 5);   // (the thumb's claw)
        }

        // the coffin's outline: half widths along z, foot to head; the lid over her knees stops at LidEnd
        static readonly Vector2[] Outline = { P(0.38f, 1.78f), P(0.82f, -0.5f), P(0.5f, -1.62f) };
        const float LidEnd = -0.12f;
        static Vector3 Side(int i, float side, float y, float grow) => V((Outline[i].x + grow) * side, y, Outline[i].y + (i == 0 ? grow : i == 2 ? -grow : 0f));
        static float HalfAt(float z) => z > Outline[1].y ? Mathf.Lerp(Outline[1].x, Outline[0].x, (z - Outline[1].y) / (Outline[0].y - Outline[1].y)) : Mathf.Lerp(Outline[1].x, Outline[2].x, (Outline[1].y - z) / (Outline[1].y - Outline[2].y));

        static void Hull(KartKit k, float y0, float y1, float g0, float g1, Color c)
        {
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 2; i++)
                    k.Plate(c, Side(i, s, y0, g0), Side(i + 1, s, y0, g0), Side(i + 1, s, y1, g1), Side(i, s, y1, g1));
            foreach (int i in new[] { 0, 2 })
                k.Plate(c, Side(i, -1f, y0, g0), Side(i, 1f, y0, g0), Side(i, 1f, y1, g1), Side(i, -1f, y1, g1));
        }

        /// <summary>The coffin's black lacquer: its own mesh, for a shine nothing else here has.</summary>
        public static void Lacquer(KartKit k)
        {
            Hull(k, 0.24f, 0.8f, -0.09f, 0f, Coffin);
            Hull(k, 0.8f, 0.87f, 0.045f, 0.045f, Coffin);
            k.Plate(Coffin, Side(0, -1f, 0.24f, -0.09f), Side(0, 1f, 0.24f, -0.09f), Side(1, 1f, 0.24f, -0.09f), Side(1, -1f, 0.24f, -0.09f));
            // the lid: two steps up, a long six-sided panel on top (the coffin's own shape again, small)
            float w = HalfAt(LidEnd) + 0.045f, f = Outline[0].x + 0.045f, z0 = Outline[0].y + 0.045f;
            void Step(float inset0, float y0, float inset1, float y1)
            {
                foreach (float s in new[] { -1f, 1f })
                    k.Plate(Lid, V((f - inset0) * s, y0, z0 - inset0), V((w - inset0) * s, y0, LidEnd), V((w - inset1) * s, y1, LidEnd), V((f - inset1) * s, y1, z0 - inset1));
                k.Plate(Lid, V(-(f - inset0), y0, z0 - inset0), V(f - inset0, y0, z0 - inset0), V(f - inset1, y1, z0 - inset1), V(-(f - inset1), y1, z0 - inset1));
            }
            Step(0f, 0.87f, 0.13f, 0.97f);
            Step(0.13f, 0.97f, 0.19f, 0.97f);
            Step(0.19f, 0.97f, 0.25f, 1.05f);
            k.Plate(Lid, V(-(f - 0.25f), 1.05f, z0 - 0.25f), V(f - 0.25f, 1.05f, z0 - 0.25f), V(w - 0.25f, 1.05f, LidEnd), V(-(w - 0.25f), 1.05f, LidEnd));
            // the headboard's back
            k.Box(V(0f, 1.0f, -1.53f), V(0.8f, 0.8f, 0.07f), Coffin, Quaternion.Euler(-10f, 0f, 0f), 0.03f);
        }

        /// <summary>Lilith's kart but for the lacquer: a coffin on spoked wheels, foot first. She sits in the open half on quilted red velvet;
        /// thin silver edging, carrying handles down the sides, bat wings for fins, candles.</summary>
        public static void Roadster(KartKit k)
        {
            void Edge(Vector3 a, Vector3 b, float r = 0.011f) => k.Rod(a, b, r, Silver, -1f, 5);
            foreach (float y in new[] { 0.255f, 0.8f, 0.872f })
                foreach (float s in new[] { -1f, 1f })
                {
                    float g = y < 0.3f ? -0.085f : 0.05f;
                    Edge(Side(0, s, y, g), Side(1, s, y, g));
                    Edge(Side(1, s, y, g), Side(2, s, y, g));
                    if (s > 0f)
                    {
                        Edge(Side(0, -1f, y, g), Side(0, 1f, y, g));
                        Edge(Side(2, -1f, y, g), Side(2, 1f, y, g));
                    }
                }
            float w = HalfAt(LidEnd) + 0.045f, f = Outline[0].x + 0.045f, z0 = Outline[0].y + 0.045f;
            foreach (float s in new[] { -1f, 1f })
            {
                Edge(V((f - 0.25f) * s, 1.052f, z0 - 0.25f), V((w - 0.25f) * s, 1.052f, LidEnd));
                Edge(V(w * s, 0.872f, LidEnd), V((w - 0.13f) * s, 0.972f, LidEnd));
                Edge(V((w - 0.19f) * s, 0.972f, LidEnd), V((w - 0.25f) * s, 1.052f, LidEnd));
            }
            Edge(V(-(f - 0.25f), 1.052f, z0 - 0.25f), V(f - 0.25f, 1.052f, z0 - 0.25f));
            Edge(V(-(w - 0.25f), 1.052f, LidEnd), V(w - 0.25f, 1.052f, LidEnd));
            // inside: velvet, quilted, a silver button at each corner of it
            k.Plate(Velvet, V(-w + 0.06f, 0.85f, LidEnd - 0.005f), V(w - 0.06f, 0.85f, LidEnd - 0.005f), V(w - 0.26f, 1.04f, LidEnd - 0.005f), V(-w + 0.26f, 1.04f, LidEnd - 0.005f));
            k.Plate(Velvet * 0.6f, Side(1, -1f, 0.4f, -0.09f), Side(1, 1f, 0.4f, -0.09f), Side(2, 1f, 0.4f, -0.09f), Side(2, -1f, 0.4f, -0.09f));
            Hull(k, 0.4f, 0.86f, -0.1f, -0.03f, Velvet * 0.75f);
            var lean = Quaternion.Euler(-10f, 0f, 0f);
            void Quilt(Vector3 mid, Quaternion rot, int nx, int ny, float size)
            {
                for (int x = 0; x < nx; x++)
                    for (int y = 0; y < ny; y++)
                    {
                        var at = V((x - (nx - 1) * 0.5f) * size, (y - (ny - 1) * 0.5f) * size, 0f);
                        k.Box(mid + rot * at, V(size * 0.97f, size * 0.97f, 0.1f), (x + y) % 2 == 0 ? Velvet : Velvet * 0.84f, rot, 0.045f);
                        if (x > 0 && y > 0)
                            k.Box(mid + rot * (at + V(-size * 0.5f, -size * 0.5f, 0.045f)), V(0.028f, 0.028f, 0.02f), Silver, rot, 0.005f);
                    }
            }
            Quilt(V(0f, 0.99f, -1.45f), lean, 4, 4, 0.18f);
            foreach (float s in new[] { -1f, 1f })   // along the rim beside her
                for (int i = 0; i < 6; i++)
                {
                    float z = LidEnd - 0.12f - i * 0.19f;
                    k.Box(V((HalfAt(z) - 0.02f) * s, 0.87f, z), V(0.13f, 0.09f, 0.18f), i % 2 == 0 ? Velvet : Velvet * 0.84f, Quaternion.Euler(0f, (z > Outline[1].y ? 11f : -16f) * -s, 0f), 0.04f);
                }
            // the headboard's pointed arch
            foreach (float s in new[] { -1f, 1f })
            {
                k.Rod(V(-0.4f * s, 0.82f, -1.45f), V(-0.4f * s, 1.32f, -1.55f), 0.022f, Silver, -1f, 6);
                k.Rod(V(-0.4f * s, 1.32f, -1.55f), V(-0.24f * s, 1.52f, -1.59f), 0.022f, Silver, -1f, 6).Rod(V(-0.24f * s, 1.52f, -1.59f), V(0f, 1.66f, -1.61f), 0.022f, Silver, 0.014f, 6);
            }
            // a silver bat on the bonnet
            BatBadge(k, V(0f, 1.062f, 0.95f), Quaternion.Euler(90f, 0f, 0f), 0.62f);
            foreach (float s in new[] { -1f, 1f })
            {
                // carrying handles: a drop bar on two bosses, like a coffin's
                for (int i = 0; i < 3; i++)
                {
                    float z = 1.12f - i * 0.6f, n = 0.19f;
                    foreach (float e in new[] { -1f, 1f })
                    {
                        float zz = z + 0.15f * e, xx = HalfAt(zz) - 0.015f;
                        k.Rod(V(xx * s, 0.64f, zz), V((xx + 0.035f) * s, 0.64f, zz), 0.045f, Silver, 0.03f, 8);
                        k.Rod(V((xx + 0.035f) * s, 0.635f, zz), V((xx + 0.075f) * s, 0.555f, zz), 0.013f, Silver, -1f, 5);
                    }
                    k.Rod(V((HalfAt(z + 0.15f) + 0.06f) * s, 0.555f, z + n), V((HalfAt(z - 0.15f) + 0.06f) * s, 0.555f, z - n), 0.021f, Dark, -1f, 7);
                }
                // fins: bat's wings, tall, curved back
                Wing(k, V(0.5f * s, 0.84f, -1.2f), V(1.12f * s, 1.85f, -2.0f), V(0.1f * s, 0.06f, -0.85f), Membrane, Coffin, 0.04f);
                // lanterns, axles, exhausts like organ pipes
                k.Rod(V(0.52f * s, 0.62f, 1.46f), V(0.52f * s, 0.62f, 1.7f), 0.07f, Dark, 0.15f, 10).Rod(V(0.52f * s, 0.62f, 1.69f), V(0.52f * s, 0.62f, 1.73f), 0.165f, Silver, -1f, 14);
                k.Rod(V(0.3f * s, 0.62f, 1.45f), V(0.52f * s, 0.62f, 1.52f), 0.03f, Dark);
                k.Rod(V(0.2f * s, 0.36f, 1.35f), V(0.78f * s, 0.36f, 1.35f), 0.045f, Dark);
                k.Rod(V(0.4f * s, 0.47f, -1.15f), V(0.98f * s, 0.47f, -1.15f), 0.06f, Dark);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = V((0.18f + 0.12f * i) * s, 0.36f, -1.5f), b = V((0.18f + 0.12f * i) * s, 0.5f + 0.05f * i, -2.02f + 0.06f * i);
                    k.Rod(a, b, 0.036f, Dark, 0.044f, 8).Rod(b, b + (b - a).normalized * 0.03f, 0.052f, Silver, -1f, 8);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                var c = Candle(i);
                k.Rod(c - V(0, 0.24f, 0), c + V(0, 0.18f, 0), 0.05f, Wax, 0.042f, 8);
                k.Rod(c - V(0, 0.28f, 0), c - V(0, 0.23f, 0), 0.04f, Silver, 0.085f, 8);
                k.Rod(c - V(0, 0.27f, 0), V(0f, 0.9f, -1.56f), 0.015f, Silver, -1f, 5);
            }
            // the wheel in her hands, on its column
            k.Rod(V(0f, 0.84f, 0.02f), WheelAt, 0.022f, Dark);
            k.Link(WheelAt, Quaternion.Euler(-28f, 0f, 0f), 0.38f, 0.38f, 0.02f, Coffin, 18, 6);
            BatBadge(k, WheelAt + V(0f, 0.005f, -0.01f), Quaternion.Euler(-28f, 0f, 0f), 0.34f);
        }

        /// <summary>A flat silver bat, wide across, in rot's X and Y.</summary>
        static void BatBadge(KartKit k, Vector3 at, Quaternion rot, float wide)
        {
            Vector3 Q(float x, float y) => at + rot * (V(x, y, 0f) * wide);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Plate(Silver, Q(0f, 0.1f), Q(0f, -0.16f), Q(0.09f * s, -0.05f), Q(0.05f * s, 0.07f));
                k.Plate(Silver, Q(0.05f * s, 0.07f), Q(0.045f * s, 0.15f), Q(0.015f * s, 0.09f));
                k.Plate(Silver, Q(0.05f * s, 0.05f), Q(0.09f * s, -0.05f), Q(0.17f * s, -0.01f), Q(0.24f * s, 0.13f));
                k.Plate(Silver, Q(0.24f * s, 0.13f), Q(0.17f * s, -0.01f), Q(0.24f * s, -0.09f), Q(0.31f * s, 0f));
                k.Plate(Silver, Q(0.24f * s, 0.13f), Q(0.31f * s, 0f), Q(0.41f * s, -0.07f), Q(0.5f * s, 0.05f), Q(0.4f * s, 0.12f));
            }
        }

        /// <summary>A spoked wheel, its axle along x: black tyre, thin red rim, dark spokes, a silver bat on the hub either side.</summary>
        public static void Wheel(KartKit k, float r, float w)
        {
            k.Turn(V(-w * 0.5f, 0, 0), Vector3.right, Black, 24, P(r * 0.8f, 0f), P(r * 0.96f, 0f), P(r, w * 0.2f), P(r, w * 0.8f), P(r * 0.96f, w), P(r * 0.8f, w));
            foreach (float s in new[] { -1f, 1f })
            {
                k.Link(V(w * 0.5f * s, 0, 0), Quaternion.Euler(0f, 90f, 0f), r * 1.62f, r * 1.62f, 0.022f, Blood, 24, 5);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    k.Rod(V(w * 0.52f * s, 0, 0), V(w * 0.46f * s, Mathf.Cos(a) * r * 0.79f, Mathf.Sin(a) * r * 0.79f), 0.013f, i % 2 == 0 ? Silver : Dark, -1f, 4);
                }
                k.Rod(V(w * 0.5f * s, 0, 0), V(w * 0.62f * s, 0, 0), r * 0.2f, Dark, r * 0.15f, 12);
                BatBadge(k, V(w * 0.63f * s, 0, 0), Quaternion.Euler(0f, 90f, 0f), r * 1.15f);
            }
        }

        public static void BatBody(KartKit k)
        {
            k.Rod(V(0, 0, -0.14f), V(0, 0.01f, 0.05f), 0.035f, BatSkin, 0.06f, 7).Rod(V(0, 0.01f, 0.05f), V(0, 0.02f, 0.17f), 0.06f, BatSkin, 0.03f, 7);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Rod(V(0.025f * s, 0.05f, 0.1f), V(0.05f * s, 0.14f, 0.09f), 0.025f, BatSkin, 0.003f, 4);
                k.Box(V(0.022f * s, 0.045f, 0.155f), V(0.016f, 0.016f, 0.016f), new Color(1f, 0.1f, 0.05f), null, 0f);
            }
        }

        public static void BatWing(KartKit k) => Wing(k, V(0.02f, 0, 0.06f), V(0.5f, 0.02f, 0.12f), V(0.02f, 0, -0.2f), Membrane, BatSkin, 0.012f);

        /// <summary>Her pistol: a flintlock's lines, a foot too long. Black iron, eight-sided, banded in tarnished silver; blood-red grip, a bat's
        /// wing for the hammer. Its grip at the origin, +Z ahead.</summary>
        public static void LongPistol(KartKit k)
        {
            Color iron = new Color(0.07f, 0.07f, 0.085f), old = new Color(0.4f, 0.39f, 0.4f);
            k.Rod(V(0, 0.065f, -0.03f), V(0, 0.065f, 0.6f), 0.031f, iron, 0.022f, 8);
            k.Rod(V(0, 0.032f, 0f), V(0, 0.034f, 0.46f), 0.02f, Blood * 0.55f, 0.013f, 8);   // (the stock under it)
            foreach (float z in new[] { 0.08f, 0.24f, 0.4f })
                k.Rod(V(0, 0.06f, z), V(0, 0.06f, z + 0.016f), 0.037f, old, -1f, 10);
            k.Rod(V(0, 0.065f, 0.575f), V(0, 0.065f, 0.62f), 0.024f, iron, 0.036f, 8);   // (a flared mouth, black)
            k.Rod(V(0, 0.09f, 0.56f), V(0, 0.105f, 0.57f), 0.006f, old, 0.003f, 5);
            // the grip, curled, with a silver cap
            k.Rod(V(0, 0.05f, -0.01f), V(0, -0.02f, -0.055f), 0.03f, Blood * 0.55f, 0.027f, 9).Rod(V(0, -0.02f, -0.055f), V(0, -0.1f, -0.065f), 0.027f, Blood * 0.55f, 0.034f, 9)
                .Rod(V(0, -0.1f, -0.065f), V(0, -0.122f, -0.062f), 0.038f, old, 0.02f, 9);
            // the lock: plates, a hammer like a wing, the trigger in its guard
            foreach (float s in new[] { -1f, 1f })
                BatBadge(k, V(0.034f * s, 0.055f, 0.03f), Quaternion.Euler(0f, 90f, 0f), 0.17f);
            k.Rod(V(0, 0.08f, -0.03f), V(0, 0.135f, -0.065f), 0.013f, iron, 0.008f, 6).Rod(V(0, 0.135f, -0.065f), V(0, 0.14f, -0.02f), 0.01f, iron, 0.003f, 6);
            k.Link(V(0, -0.005f, 0.055f), Quaternion.Euler(0, 90f, 0), 0.075f, 0.085f, 0.006f, old, 10, 4);
            k.Rod(V(0, 0.03f, 0.05f), V(0, -0.02f, 0.06f), 0.006f, old, 0.003f, 5);
        }

        /// <summary>THE BAT PHONE: an old handset, black, lying across its cradle, bat wings spread from it, a blood-red dial.</summary>
        static void Phone(KartKit k)
        {
            // the set
            k.Turn(V(0, -0.34f, 0), Vector3.up, Coffin, 8, P(0f, 0f), P(0.36f, 0f), P(0.36f, 0.07f), P(0.2f, 0.36f), P(0.16f, 0.42f), P(0f, 0.42f));
            k.Rod(V(0, -0.14f, 0.2f), V(0, -0.1f, 0.3f), 0.17f, Blood, 0.15f, 16);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f;
                var c = V(Mathf.Cos(a) * 0.105f, -0.105f + Mathf.Sin(a) * 0.1f, 0.3f - Mathf.Sin(a) * 0.035f);
                k.Box(c, V(0.035f, 0.035f, 0.03f), Coffin, null, 0f);
            }
            k.Rod(V(0, -0.1f, 0.29f), V(0, -0.09f, 0.32f), 0.045f, Silver, -1f, 10);
            Handset(k);
        }

        /// <summary>What goes to the ear: the receiver, bat-eared, its wings half open.</summary>
        public static void Handset(KartKit k)
        {
            k.Rod(V(-0.3f, 0.2f, 0), V(0f, 0.25f, 0), 0.045f, Coffin, 0.06f, 9).Rod(V(0f, 0.25f, 0), V(0.3f, 0.2f, 0), 0.06f, Coffin, 0.045f, 9);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Rod(V(0.33f * s, 0.24f, 0), V(0.35f * s, 0.1f, 0), 0.1f, Coffin, 0.13f, 12);
                k.Rod(V(0.35f * s, 0.105f, 0), V(0.352f * s, 0.09f, 0), 0.105f, Blood, -1f, 12);
                k.Rod(V(0.12f * s, 0.05f, 0), V(0.13f * s, 0.2f, 0), 0.03f, Silver, -1f, 7);
                Wing(k, V(0.16f * s, 0.26f, -0.02f), V(0.82f * s, 0.62f, -0.12f), V(0.16f * s, -0.28f, -0.06f), Blood, Coffin, 0.03f);
                k.Rod(V(0.07f * s, 0.27f, 0), V(0.12f * s, 0.42f, -0.02f), 0.05f, Coffin, 0.004f, 5);   // ears
            }
        }
    }
}
