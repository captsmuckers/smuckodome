using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>firefighters.gd:906-908 _c_state (unreliable_ordered, every 0.1 s): per player [ammo, held hose eid].</summary>
    public sealed class FfStateMsg : INetMessage
    {
        public readonly List<(int Pid, int Ammo, int Hose)> Rows = new List<(int, int, int)>();

        public void Write(NetWriter w)
        {
            w.VarInt(Rows.Count);
            foreach (var (p, a, h) in Rows)
            {
                w.VarInt(p);
                w.VarInt(a);
                w.VarInt(h);
            }
        }

        public void Read(NetReader r)
        {
            Rows.Clear();
            long n = r.VarInt();
            for (long i = 0; i < n; i++)
                Rows.Add(((int)r.VarInt(), (int)r.VarInt(), (int)r.VarInt()));
        }
    }

    /// <summary>
    /// P4-FF-07, firefighters.gd:895-1050 the client side: the state message (ammo and held hose per player), prompt_for,
    /// and _process (GameSession.Frame -> ClientFrame): the camera turned toward the enemy house once, bottles in hand,
    /// the landing reticle of your next molotov, the fire / water placeholders (S-FX-02 is not ported: an orange sphere
    /// sized by a fire prop's health, a line of dots along a spraying hose's arc). TODO-L2: the hose's hiss loop, the
    /// hose sign hiding (no status labels yet), real particles.
    /// </summary>
    public sealed partial class FirefightersMode
    {
        /// <summary>Client: pid -&gt; (ammo, held hose eid) from the server.</summary>
        public readonly Dictionary<int, (int Ammo, int Hose)> ClSt = new Dictionary<int, (int, int)>();
        public bool ClHas;
        IDisposable? _sub;
        readonly FfStateMsg _out = new FfStateMsg();
        bool _camSet;
        /// <summary>Client: where the reticle sits (null = hidden). Labs read it.</summary>
        public Vec3? ReticleAt;
        GameObject? _reticle;
        readonly Dictionary<int, GameObject> _bottles = new Dictionary<int, GameObject>();
        readonly Dictionary<int, FireFx> _flames = new Dictionary<int, FireFx>();
        readonly Dictionary<int, LineRenderer> _streams = new Dictionary<int, LineRenderer>();

        void ConfigureNet()
        {
            Game.Net.Register<FfStateMsg>(MessageIds.Fire);
            _sub = Game.Net.OnClient<FfStateMsg>(OnState);
        }

        void OnDestroy()
        {
            _sub?.Dispose();
            _sub = null;
        }

        /// <summary>:528-535 + :898-903 _fx_all("_c_state"): to every client and the host's own client side.</summary>
        void SendState()
        {
            _out.Rows.Clear();
            foreach (var p in Players())
            {
                var h = HeldHose.TryGetValue(p.PeerId, out var hh) ? hh : null;
                _out.Rows.Add((p.PeerId, (int)Ammo.Get(p.PeerId, 0), h != null && h.Valid ? h.Eid : 0));
            }
            Game.Net.ToAll(_out, Delivery.UnreliableOrdered, 1);
        }

        void OnState(FfStateMsg m)
        {
            ClHas = true;
            ClSt.Clear();
            foreach (var (p, a, h) in m.Rows)
                ClSt[p] = (a, h);
        }

        /// <summary>:912-931 prompt_for (a leading "=" replaces the default prompt).</summary>
        public override string PromptFor(IPlayer p)
        {
            if (!ClSt.TryGetValue(p.PeerId, out var st) || p.Team < 0)
                return "";
            if (st.Hose != 0)
                return "={slap} spray    {use} drop hose";
            var parts = new List<string>();
            bool nearHose = false;
            foreach (var kv in Game.Entities)
                if (kv.Value is PropBody e && e.Valid && e.Data.TryGetValue("tool", out var tl) && tl as string == "hose"
                    && (TeamOfHose(e) == -1 || TeamOfHose(e) == p.Team) && Vec3.Distance(e.Position, p.Position) < 2.0f)
                    nearHose = true;
            int n = st.Ammo;
            parts.Add(n > 0 ? GdFormat.F("{slap} molotov %d/%d", (long)n, (long)AmmoMax) : GdFormat.F("molotovs 0/%d", (long)AmmoMax));
            if (nearHose)
                parts.Insert(0, "{use} take HOSE");
            return (n > 0 ? "=" : "") + string.Join("    ", parts);
        }

        /// <summary>:936-956 _process.</summary>
        public override void ClientFrame(double dt)
        {
            if (Game == null)
                return;
            Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me);
            if (!_camSet && Game.Rig != null && me != null && me.Valid)
            {
                _camSet = true;   // RED (z < 0) looks +z (yaw PI), BLUE -z
                Game.Rig.Yaw = me.Position.Z < 0f ? MathF.PI : 0f;
            }
            if (Game.Roster.Dedicated)
                return;
            ReticleTick(me as PlayerBody);
            if (!Build.Draws)
                return;
            BottlesTick();
            FxTick();
        }

        /// <summary>:1012-1050 _reticle_tick: where the next molotov lands (a 1/30 s step arc against layer 1).</summary>
        void ReticleTick(PlayerBody? me)
        {
            ReticleAt = null;
            if (me == null || !me.Valid || !ClSt.TryGetValue(Game.Net.MyId, out var st) || st.Ammo <= 0 || st.Hose != 0 || Game.Rig == null || me.Knocked > 0.0)
            {
                if (_reticle != null)
                    _reticle.SetActive(false);
                return;
            }
            var aim = Game.Rig.Aim();
            var pos = R.HandPos(me.DrawnPosition, aim);
            var v = R.ThrowVel(aim);
            float step = 1f / 30f;
            _ex1[0] = me.Eid;
            Vec3 nrm = Vec3.UnitY;
            for (int i = 0; i < 120; i++)
            {
                v += new Vec3(0, -9.8f * step, 0);
                var nxt = pos + v * step;
                var hit = Game.Physics.Ray(pos, nxt, 1u, _ex1);
                if (hit != null)
                {
                    ReticleAt = hit.Value.Position;
                    nrm = hit.Value.Normal;
                    break;
                }
                pos = nxt;
            }
            if (!Build.Draws)
                return;
            if (_reticle == null)
            {
                _reticle = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
                Destroy(_reticle.GetComponent<Collider>());
                _reticle.name = "reticle";
                _reticle.transform.SetParent(transform, false);
                _reticle.transform.localScale = new Vector3(1.9f, 0.01f, 1.9f);
                SmuckoDome.Game.World.Mats.SetColor(_reticle.GetComponent<Renderer>(), new Color(1.0f, 0.55f, 0.1f, 0.85f));
            }
            _reticle.SetActive(ReticleAt != null);
            if (ReticleAt is Vec3 at)
            {
                _reticle.transform.position = (at + nrm * 0.08f).ToUnity();
                _reticle.transform.up = nrm.ToUnity();
            }
        }

        readonly List<int> _ex1 = new List<int> { 0 };

        readonly Dictionary<int, SmuckoDome.Game.World.CalmShow> _bottleK = new Dictionary<int, SmuckoDome.Game.World.CalmShow>();

        /// <summary>:982-1009 _bottles_tick: a bottle in hand while you have ammo and no hose (and hold nothing).</summary>
        void BottlesTick()
        {
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid)
                    continue;
                bool show = ClSt.TryGetValue(p.PeerId, out var st) && st.Ammo > 0 && st.Hose == 0 && (p.NetFlags & 1) == 0;
                if (!_bottles.TryGetValue(p.Eid, out var b) || b == null)
                {
                    if (!show)
                        continue;
                    b = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
                    Destroy(b.GetComponent<Collider>());
                    b.name = "bottle";
                    b.transform.SetParent(p.transform, false);
                    b.transform.localScale = new Vector3(0.16f, 0.15f, 0.16f);
                    b.transform.localPosition = new Vec3(0.3f, 0.25f, -0.4f).ToUnity();
                    b.transform.localRotation = SmuckoDome.Game.Space.GdSpace.EulerDegToUnity(new Vec3(-20, 0, 0));
                    b.GetComponent<Renderer>().material.color = new Color(0.3f, 0.6f, 0.32f);
                    _bottles[p.Eid] = b;
                }
                // (it grows into the hand and out of it, and never comes and goes within two seconds)
                _bottleK.TryGetValue(p.Eid, out var bk);
                float k = bk.Step(show, Time.deltaTime);
                _bottleK[p.Eid] = bk;
                b.SetActive(k > 0f);
                b.transform.localScale = new Vector3(0.16f, 0.15f, 0.16f) * Mathf.Max(0.01f, k);
            }
        }

        /// <summary>S-FX-02 placeholders: fire props (data "fx") glow by health; a spraying hose draws its arc.</summary>
        void FxTick()
        {
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is PropBody e) || !e.Valid)
                    continue;
                int hp = e.IsPuppet ? (e.NetFlags & 255) : (int)Math.Round(e.Health * 100.0);
                int st = e.IsPuppet ? (e.NetFlags >> 8) : e.State;
                if (Build.Draws && e.Data.TryGetValue("fx", out var fxk) && fxk is string kind)
                {
                    if (!_flames.TryGetValue(e.Eid, out var fl) || fl == null)
                    {
                        // prop.gd: the prop carries an fx.gd Fire at its data's fx_at
                        var at = Vector3.zero;
                        if (e.Data.TryGetValue("fx_at", out var fa) && fa is System.Collections.IList al && al.Count >= 3)
                            at = new Vec3((float)SmuckoDome.Core.Gd.GdVar.Float(al[0]), (float)SmuckoDome.Core.Gd.GdVar.Float(al[1]), (float)SmuckoDome.Core.Gd.GdVar.Float(al[2])).ToUnity();
                        fl = FireFx.Make(e.transform, kind, at);
                        _flames[e.Eid] = fl;
                    }
                    fl.Drive(kind == "wick" ? 1f : hp / 100f, st / 100f);   // prop.gd:374 (state = the soot left)
                }
                if (e.Data.TryGetValue("tool", out var tl) && tl as string == "hose")
                {
                    if (!_streams.TryGetValue(e.Eid, out var lr) || lr == null)
                    {
                        var go = new GameObject("stream");
                        go.transform.SetParent(e.transform, false);
                        lr = go.AddComponent<LineRenderer>();
                        lr.widthMultiplier = 0.08f;
                        lr.positionCount = 16;
                        lr.material = SmuckoDome.Game.World.Mats.VertexUnlit(new Color(0.6f, 0.8f, 1f, 0.8f));
                        _streams[e.Eid] = lr;
                    }
                    lr.enabled = st >= 1;
                    if (st >= 1)
                    {
                        double up = st > 1 ? (st - 1) / 40.0 : SprayUpDefault;
                        var pts = SprayPoints(e.DrawnPosition, e.Rotation, 16, 0.07, up);
                        for (int i = 0; i < pts.Count; i++)
                            lr.SetPosition(i, pts[i].ToUnity());
                    }
                }
            }
        }
    }
}
