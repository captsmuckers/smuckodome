using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>game.gd:2597-2601 _send_state's dictionary, 10 Hz unreliable (message 701): the lava height, the hatches
    /// (lk), who's on fire, who's toast (the lurkers), who used their swap, and whether the round is on.</summary>
    public sealed class LavaStateMsg : INetMessage
    {
        public double Y;
        public List<int> Lk = new List<int>();
        public List<int> F = new List<int>(), O = new List<int>(), Sw = new List<int>();
        public bool P;

        static void Ints(NetWriter w, List<int> l) { w.VarInt(l.Count); foreach (var i in l) w.VarInt(i); }
        static List<int> Ints(NetReader r) { int n = (int)r.VarInt(); var l = new List<int>(n); for (int i = 0; i < n; i++) l.Add((int)r.VarInt()); return l; }

        public void Write(NetWriter w) { w.Double(Y); Ints(w, Lk); Ints(w, F); Ints(w, O); Ints(w, Sw); w.Bool(P); }
        public void Read(NetReader r) { Y = r.Double(); Lk = Ints(r); F = Ints(r); O = Ints(r); Sw = Ints(r); P = r.Bool(); }
    }

    /// <summary>A lab's report from a client to the host (lava_jump_net / lava_pk_net / lava_seed_net, message 702):
    /// a tag and a JSON line.</summary>
    public sealed class LavaLabMsg : INetMessage
    {
        public string Tag = "", Json = "";
        public void Write(NetWriter w) { w.String(Tag); w.String(Json); }
        public void Read(NetReader r) { Tag = r.String(); Json = r.String(); }
    }

    /// <summary>Card P4-FIL-17: the client side (game.gd:2614-2820): the state, the lid colliders following lk, the lids
    /// swinging, the lava plane easing to the state's height. TODO-L2 (looks): the daylight spill, the visible-floor
    /// culling, the pants / eyes / bubbles, the ambience loop and fil_hatch (sounds: S-AUD).</summary>
    public sealed partial class FloorIsLavaMode
    {
        /// <summary>The last state (null = none yet).</summary>
        public LavaStateMsg? Cl;
        public int StatesIn;
        readonly List<int> ClLk = new List<int> { 0, 0, 0, 0, 0, 0, 0 };
        GameObject? _lava;
        double _clY = LavaRules.Lava0;
        /// <summary>Lab: the host's handler for client reports.</summary>
        public Action<int, LavaLabMsg>? LabReport;

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.FloorIsLava;
            n.Register<LavaStateMsg>((ushort)(b + 1));
            n.Register<LavaLabMsg>((ushort)(b + 2));
            _subs.Add(LevelSeedSync.Hook(Gs));
            _subs.Add(n.OnClient<LavaStateMsg>(OnState));
            _subs.Add(n.OnServer<LavaLabMsg>((pid, m) => { if (Lab == "") return; OnLabMsg(pid, m); OnHeardMsg(m); LabReport?.Invoke(pid, m); }));
            SfxSetup();
            EnemiesSetup();
        }

        /// <summary>game.gd:2614-2628 _c_state.</summary>
        void OnState(LavaStateMsg d)
        {
            if (Game.IsServer)
                return;
            StatesIn++;
            if (Cl == null)   // (joined mid-match: the hatches already open are no news)
                for (int f = 0; f < Math.Min(d.Lk.Count, ClLk.Count); f++)
                    ClLk[f] = d.Lk[f];
            Cl = d;
            bool ch = false;
            for (int f = 0; f < Math.Min(d.Lk.Count, LB.NF); f++)
            {
                ch = ch || ClLkApplied[f] != d.Lk[f];
                ClLkApplied[f] = d.Lk[f];
            }
            if (ch)
                Builder?.ApplyLids(ClLkApplied);
        }

        readonly List<int> ClLkApplied = new List<int> { 0, 0, 0, 0, 0, 0, 0 };

        void MakeLavaPlane()
        {
            _lava = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Plane);
            _lava.name = "lava";
            UnityEngine.Object.DestroyImmediate(_lava.GetComponent<Collider>());   // (now, not at the frame's end: no first-frame phantom floor)
            _lava.transform.SetParent(transform, false);
            _lava.transform.localScale = new Vector3(14f, 1f, 14f);   // 140 x 140 m
            _lava.transform.position = new Vec3(0, (float)LavaRules.Lava0, 0).ToUnity();
            var r = _lava.GetComponent<Renderer>();
            var lava = Resources.Load<Material>("Mats/Lava");   // (game.gd:1393 LAVA_SHADER: Game/World/Shaders/Lava.shader)
            if (lava != null)
            {
                r.sharedMaterial = new Material(lava) { name = "foundry melt" };
                r.sharedMaterial.SetFloat("_Crust", 1f);
                _lava.AddComponent<DepthTextureRequest>();   // (the wall rim: the depth texture only while the lava lives)
            }
            else
            {
                r.material.color = new Color(1.0f, 0.35f, 0.05f);
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", new Color(1.6f, 0.45f, 0.05f));
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _spits = Embers(_lava.transform);
            foreach (float x in new[] { -6f, 6f })   // (its light on whoever and whatever is over it; it rises with it)
            {
                var l = new GameObject("melt light").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.position = new Vector3(x, 0, 0);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.38f, 0.1f);
                l.range = 12f;
                l.intensity = 14f;
                l.shadows = LightShadows.None;
                _melt.Add(l.transform);
            }
        }

        readonly List<Transform> _melt = new List<Transform>();

        /// <summary>Embers off the melt, all over the hall, up to about head height of whoever stands on something: they live and die on the way.</summary>
        static ParticleSystem Embers(Transform lava)
        {
            var g = new GameObject("embers");
            g.SetActive(false);
            g.transform.SetParent(lava, false);
            g.transform.localScale = Vector3.one / 14f;   // (the plane's own scale taken back)
            var ps = g.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.38f), new Color(1f, 0.5f, 0.12f));
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Shape;
            m.maxParticles = 260;
            var e = ps.emission;
            e.rateOverTime = 85f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3((float)LB.HX * 2f * 14f, (float)LB.HZ * 2f * 14f, 0.1f);
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.5f;
            n.frequency = 0.35f;
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SmuckoDome.Game.World.Mats.VertexUnlit(new Color(3f, 2.4f, 1.8f), "embers");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(true);
            // and now and then the melt spits: a handful of sparks thrown up, falling back (Spit sends them)
            var g2 = new GameObject("spits");
            g2.SetActive(false);
            g2.transform.SetParent(lava, false);
            g2.transform.localScale = Vector3.one / 14f;
            var p2 = g2.AddComponent<ParticleSystem>();
            var m2 = p2.main;
            m2.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            m2.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            m2.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.5f, 0.1f));
            m2.gravityModifier = 0.9f;
            m2.simulationSpace = ParticleSystemSimulationSpace.World;
            m2.scalingMode = ParticleSystemScalingMode.Shape;
            m2.maxParticles = 120;
            var e2 = p2.emission;
            e2.enabled = false;
            var r2 = g2.GetComponent<ParticleSystemRenderer>();
            r2.renderMode = ParticleSystemRenderMode.Stretch;
            r2.velocityScale = 0.05f;
            r2.lengthScale = 1.5f;
            r2.sharedMaterial = r.sharedMaterial;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g2.SetActive(true);
            return p2;
        }

        ParticleSystem? _spits;
        double _spitT = 1.0;

        void Spit(double dt)
        {
            if (_spits == null || Flashing.Reduced || (_spitT -= dt) > 0.0)
                return;
            _spitT = UnityEngine.Random.Range(0.5f, 1.8f);
            var at = new Vector3(UnityEngine.Random.Range(-1f, 1f) * (float)LB.HX * 0.92f, (float)_clY + 0.05f, UnityEngine.Random.Range(-1f, 1f) * (float)LB.HZ * 0.92f);
            int n = UnityEngine.Random.Range(7, 16);
            for (int i = 0; i < n; i++)
            {
                var d = UnityEngine.Random.insideUnitSphere * 0.55f + Vector3.up;
                _spits.Emit(new ParticleSystem.EmitParams { position = at, velocity = d * UnityEngine.Random.Range(2.2f, 5.2f) }, 1);
            }
        }
        int _litFloor = -99;
        readonly HashSet<int> _looseSeen = new HashSet<int>();

        /// <summary>Only the halls next to the camera's have their lamps on (seven floors of three would be too many for one picture).</summary>
        void LampsFollow()
        {
            if (!SmuckoDome.Game.World.Build.Draws || Camera.main is not Camera c)
                return;
            int k = LB.FloorOf(c.transform.position.y - 0.3);
            if (k == _litFloor)
                return;
            _litFloor = k;
            for (int f = 0; f < _fl.Length; f++)
                if (_fl[f] != null && _fl[f].Find("lights") is Transform t)
                    t.gameObject.SetActive(Math.Abs(f - k) <= 1);
        }

        /// <summary>game.gd:2631-2656 _process (client looks): the plane eases to the state's height, the lids swing.</summary>
        public override void ClientFrame(double dt)
        {
            var st = Game.IsServer ? ServerState() : Cl;
            if (st == null)
                return;
            double want = st.Y;
            _clY = Math.Abs(_clY - want) < 1.0 ? GdMath.Lerp(_clY, want, 1.0 - Math.Exp(-6.0 * dt)) : want;
            if (_lava != null)
            {
                var p = _lava.transform.position;
                _lava.transform.position = new Vector3(p.x, (float)_clY, p.z);
                // (no lamp here throws a shadow: close under a floor its light would come through the boards, and so it would while the melt waits
                // just under one: it comes up with what is seen of it)
                double hall = _clY - Math.Floor(_clY / LB.FH) * LB.FH;
                float room = Mathf.Clamp01((float)(LB.Clear - 2.4 - hall) / 2.5f) * Mathf.Clamp01((float)hall / 0.8f);
                foreach (var l in _melt)
                {
                    l.position = new Vector3(l.position.x, (float)_clY + 1.3f, 0);
                    // (the fire plays on the walls; reduced: a slow breath)
                    float n = Flashing.Reduced ? 0.95f + 0.05f * Mathf.Sin(Time.time * 0.6f + l.position.x)
                        : 0.72f + 0.42f * Mathf.PerlinNoise(Time.time * 2.6f, l.position.x) + 0.16f * Mathf.PerlinNoise(l.position.x, Time.time * 7f);
                    l.GetComponent<Light>().intensity = 16f * room * n;
                    l.GetComponent<Light>().range = Mathf.Lerp(3f, 11f, room);
                }
                Spit(dt);
                LampsFollow();
            }
            LidsTick(st, dt);
            AmbTick(st);
            HeardReportTick(dt);
            Enemies.Frame(dt);
            LavaLooks.Loose(Game, _looseSeen);
        }

        /// <summary>game.gd:2697-2714 _lids_tick: the lids swing up (-100 degrees about their hinge) as their floor opens.</summary>
        void LidsTick(LavaStateMsg st, double dt)
        {
            if (Builder == null)
                return;
            for (int f = 0; f < Math.Min(st.Lk.Count, Builder.Lids.Count); f++)
            {
                bool open = st.Lk[f] == 1;
                if (open && ClLk[f] == 0)
                    foreach (var _ in Builder.Lids[f])
                        Hear("fil_hatch");   // (game.gd:2711 Audio.at("fil_hatch", L.c): the cue that the way up is open, once per lid)
                foreach (var (_, hinge) in Builder.Lids[f])
                {
                    if (hinge == null)
                        continue;
                    float cur = hinge.localEulerAngles.x;
                    if (cur > 180f) cur -= 360f;
                    float want = open ? 100f : 0f;   // (Godot -100 about +x; Unity's left-handed x turns the other way)
                    hinge.localEulerAngles = new Vector3(Mathf.Lerp(cur, want, 1f - Mathf.Exp(-2.5f * (float)dt)), 0, 0);
                }
                ClLk[f] = open ? 1 : 0;
            }
        }

        /// <summary>game.gd:2525-2531 prompt_for (the client's state).</summary>
        public override string PromptFor(IPlayer p)
        {
            var st = Game.IsServer ? ServerState() : Cl;
            if (st == null)
                return "";
            int pid = p.PeerId;
            if (st.O.Contains(pid))
                return "={grab} drag under    {slap} splash    swap " + (st.Sw.Contains(pid) ? "used" : "READY");
            if (st.F.Contains(pid))
                return "PANTS ON FIRE";
            return "";
        }
    }
}
