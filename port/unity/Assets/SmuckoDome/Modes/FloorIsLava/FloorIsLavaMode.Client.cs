using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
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
                r.sharedMaterial = lava;
                _lava.AddComponent<DepthTextureRequest>();   // (the wall rim: the depth texture only while the lava lives)
            }
            else
            {
                r.material.color = new Color(1.0f, 0.35f, 0.05f);
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", new Color(1.6f, 0.45f, 0.05f));
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            }
            LidsTick(st, dt);
            AmbTick(st);
            HeardReportTick(dt);
            Enemies.Frame(dt);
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
