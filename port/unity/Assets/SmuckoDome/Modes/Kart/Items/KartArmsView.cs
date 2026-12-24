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
    /// <summary>
    /// The weapons on one kart, as everyone sees them. The front one stands ready at the driver's right (a gun muzzle up, so its whole
    /// shape shows from behind; it drops level to fire), as many as it has rounds; the second lies across the back (a gun) or
    /// stands at the left. The big revolver cylinder on the back deck spins while a new one is rolling and pops it out. A riot shield up covers the back, a
    /// strapped-on rocket burns along the left side.
    /// </summary>
    public sealed partial class KartArmsView
    {
        public readonly VehicleBody Body;
        readonly KartItemsView _v;
        readonly int _pid;
        readonly Transform _root, _ready, _stow;
        readonly Transform _cyl;
        readonly Renderer _cylGlow;
        readonly List<GameObject> _copies = new List<GameObject>(), _belt = new List<GameObject>();
        string _frontId = "", _backId = "";
        GameObject? _front, _frontL, _back, _shield, _rocket;
        readonly Renderer[] _flame = new Renderer[4];
        float _spin, _pop = 1f, _stowPop = 1f, _aim, _aimHold, _shotT, _smokeT;
        bool _aimBack;
        int _shots;
        Renderer[]? _kartR;
        Vector3 _lastPos, _vel;

        // where they sit (from the kart's middle, 0.42 m over the road; +Z ahead, +X right)
        static readonly Vector3 ReadyAt = new Vector3(0.84f, 0.62f, -0.15f), LeftAt = new Vector3(-0.84f, 0.62f, -0.15f),
            StowAt = new Vector3(0f, 0.62f, -1.12f), StowLeft = new Vector3(-0.82f, 0.42f, -0.55f), CylAt = new Vector3(0f, 0.3f, -0.86f);
        static readonly Quaternion Up = Quaternion.LookRotation(new Vector3(0.22f, 1f, -0.12f), new Vector3(-1f, 0.22f, 0f)), UpL = Quaternion.LookRotation(new Vector3(-0.22f, 1f, -0.12f), new Vector3(1f, 0.22f, 0f));

        public KartArmsView(KartItemsView v, VehicleBody body, int pid)
        {
            _v = v;
            Body = body;
            _pid = pid;
            Transform T(string n, Vector3 at)
            {
                var t = new GameObject(n).transform;
                t.SetParent(_root != null ? _root : body.transform, false);
                t.localPosition = at;
                return t;
            }
            _root = T("kart arms", Vector3.zero);
            _ready = T("ready", ReadyAt);
            _stow = T("stow", StowAt);
            _cyl = KartWeaponArt.Cylinder(_root).transform;
            _cyl.localPosition = CylAt;
            _cyl.localScale = Vector3.one * 0.72f;
            // the brackets they're bolted to
            KartWeaponArt.Shape(_root, "brackets", k =>
            {
                var iron = new Color(0.2f, 0.22f, 0.27f);
                foreach (float s in new[] { -1f, 1f })
                {
                    k.Rod(new Vector3(0.35f * s, 0.02f, -0.3f), new Vector3(0.8f * s, 0.12f, -0.15f), 0.05f, iron, -1f, 7);
                    k.Rod(new Vector3(0.8f * s, 0.02f, -0.15f), new Vector3(0.8f * s, 0.34f, -0.15f), 0.06f, iron, -1f, 7);
                }
                k.Box(new Vector3(0f, 0.06f, -0.8f), new Vector3(0.62f, 0.07f, 0.5f), iron);
            });
            var glow = KartKit.Put(_root, "cylinder glow", KartKit.Disc, KartKit.Light, false);
            glow.transform.localPosition = CylAt + Vector3.back * 0.19f;
            glow.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            glow.transform.localScale = Vector3.one * 0.4f;
            _cylGlow = glow.GetComponent<Renderer>();
            _cylGlow.enabled = false;
            for (int i = 0; i < 4; i++)   // two flames: the exhaust (any boost), the strapped-on rocket
            {
                var f = KartKit.Put(_root, "flame", KartKit.Flame, KartKit.Light, false);
                f.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // (its tip behind)
                _flame[i] = f.GetComponent<Renderer>();
                _flame[i].enabled = false;
            }
            _lastPos = KartLook.Drawn(body).position;
        }

        public void Dispose()
        {
            if (_root != null)
                Object.Destroy(_root.gameObject);
            foreach (var r in _inside)
                if (r != null)
                    r.forceRenderingOff = false;
            if (_tank != null || !_flicker)
                KartShown(true);
        }

        /// <summary>(tests) what's drawn: the front item, how many of it, the back item, shield up?</summary>
        public (string Front, int Copies, string Back, bool Shield) Shown => (_frontId, _copies.Count, _backId, _shield != null);

        // ------------------------------------------------------------------ what it holds

        void SetFront(string id, int ammo)
        {
            if (id != _frontId)
            {
                bool slid = id != "" && id == _backId;
                foreach (var g in new[] { _front, _frontL })
                    if (g != null)
                        Object.Destroy(g);
                _front = _frontL = null;
                _copies.Clear();
                _belt.Clear();
                _frontId = id;
                _pop = slid ? 0.5f : 0f;
                _aim = _aimHold = 0f;
                if (id == "")
                    return;
                var row = KartWeaponArt.Rows[id];
                _front = new GameObject("front " + id);
                _front.transform.SetParent(_ready, false);
                if (row.Copies == null)
                    KartWeaponArt.Make(_front.transform, id);
                if (id == "uzis")
                {
                    _frontL = new GameObject("front left");
                    _frontL.transform.SetParent(_root, false);
                    _frontL.transform.localPosition = LeftAt;
                    KartWeaponArt.Make(_frontL.transform, id);
                }
            }
            if (id == "" || _front == null)
                return;
            var r = KartWeaponArt.Rows[id];
            if (r.Copies != null)
            {
                int n = Mathf.Clamp(ammo, 1, r.Copies.Length);
                while (_copies.Count < n)
                {
                    var c = KartWeaponArt.Make(_front.transform, id);
                    c.transform.localPosition = r.Copies[_copies.Count] * r.Size + Vector3.up * (r.Copies.Length > 1 ? -0.15f : 0f);
                    _copies.Add(c);
                }
                while (_copies.Count > n)
                {
                    Object.Destroy(_copies[_copies.Count - 1]);
                    _copies.RemoveAt(_copies.Count - 1);
                }
            }
            if (r.Belt > 0)
            {
                bool shells = r.Belt <= 4;
                int n = shells ? ammo : Mathf.CeilToInt(ammo * 10f / r.Belt);
                while (_belt.Count < n)
                {
                    var c = KartWeaponArt.Round(_front.transform, shells);
                    int i = _belt.Count;
                    if (shells)
                    {
                        c.transform.localPosition = new Vector3(0.15f, 0f, -0.35f + i * 0.34f);
                        c.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                        c.transform.localScale = new Vector3(0.42f, 0.42f, 0.4f);
                    }
                    else
                    {
                        // it hangs off the breech in a curve
                        c.transform.localPosition = new Vector3(0.14f + 0.062f * i, 0.02f - 0.009f * i * i, -0.2f);
                        c.transform.localRotation = Quaternion.Euler(0f, 0f, -i * 7f);
                        c.transform.localScale = new Vector3(0.19f, 0.19f, 0.36f);
                    }
                    _belt.Add(c);
                }
                while (_belt.Count > n)
                {
                    Object.Destroy(_belt[_belt.Count - 1]);
                    _belt.RemoveAt(_belt.Count - 1);
                }
            }
        }

        void SetBack(string id)
        {
            if (id == _backId)
                return;
            if (_back != null)
                Object.Destroy(_back);
            _back = null;
            _backId = id;
            _stowPop = 0f;
            if (id == "")
                return;
            var row = KartWeaponArt.Rows[id];
            // a gun lies across the back, its side to whoever's behind; anything else stands at the driver's left
            _back = KartWeaponArt.Make(_stow, id, row.Gun ? Mathf.Min(row.Size, 1.7f) * 0.9f : row.Size * 0.72f);
            _back.transform.localRotation = row.Gun ? Quaternion.LookRotation(new Vector3(1f, 0.14f, 0f), Vector3.up) : Quaternion.identity;
            _stow.localPosition = row.Gun ? StowAt : StowLeft;
        }

        // ------------------------------------------------------------------ using it

        Transform Tr => Body.transform;
        public Transform Root => _root;

        /// <summary>The muzzle of the ready gun (left: the other one), leveled.</summary>
        Vector3 Muzzle(bool back, bool left = false)
        {
            float len = KartWeaponArt.Rows.TryGetValue(_frontId, out var r) ? r.Size * 0.5f : 0.7f;
            return Tr.TransformPoint((left ? LeftAt : ReadyAt) + new Vector3(0f, 0.05f, back ? -len : len));
        }

        /// <summary>It was fired: the gun drops level, flashes, kicks; or the thing does its own trick.</summary>
        public void Use(KartItemDef d, bool back)
        {
            _aimBack = back;
            var fwd = Tr.forward * (back ? -1f : 1f);
            bool gun = KartWeaponArt.Rows[d.Id].Gun && d.Id != "strapon";
            if (gun)
            {
                _aim = 1f;
                _aimHold = 0.55f;
            }
            switch (d.Id)
            {
                case "shotgun":
                {
                    var m = Muzzle(back);
                    _v.Flash(m, fwd, 1.9f, _root);
                    for (int i = 0; !Calm.On && i < 9; i++)
                        _v.Tracer(m, m + Quaternion.AngleAxis(_v.R(-20f, 20f), Vector3.up) * fwd * _v.R(7f, 10f));
                    for (int i = 0; Calm.On && i < 6; i++)   // (the shot itself: dark lead, spread as wide as it hits)
                    {
                        var lead = KartWeaponArt.Shape(_v.Root, "lead", k => k.Box(Vector3.zero, Vector3.one * 0.13f, new Color(0.12f, 0.11f, 0.12f)), false);
                        lead.transform.position = m;
                        _v.Fling(lead, _vel + Quaternion.AngleAxis(-20f + 8f * i, Vector3.up) * fwd * 22f + Vector3.up * 2f, 0.5f);
                    }
                    for (int i = 0; i < 5; i++)
                        _v.Smoke(m + fwd * _v.R(0f, 1.5f), fwd * _v.R(2f, 6f) + Vector3.up, _v.R(0.8f, 1.5f), new Color(0.92f, 0.9f, 0.86f, 0.55f));
                    break;
                }
                case "rpg":
                {
                    var m = Muzzle(back);
                    if (!Calm.On)
                        _v.Flash(m, fwd, 1.2f, _root);
                    _v.Flash(Muzzle(!back), -fwd, 1.8f, _root);
                    for (int i = 0; i < 6; i++)
                        _v.Smoke(Muzzle(!back) - fwd * _v.R(0f, 1.6f), -fwd * _v.R(2f, 7f) + Vector3.up, _v.R(0.8f, 1.6f), new Color(0.95f, 0.93f, 0.9f, 0.6f));
                    break;
                }
                case "revolver":
                {
                    var m = Muzzle(back);
                    bool glow = _v.Flash(m, fwd, 1.7f, _root);
                    var to = Aim(m, fwd, (float)KartRace.RevolverRange, 7f, out bool hit);
                    for (int i = 0; glow && i < (Calm.On ? 1 : 3); i++)
                        _v.Tracer(m, to);
                    if (hit && glow)
                        _v.Glow(KartKit.Star, to, Quaternion.LookRotation(m - to), Vector3.one * (Calm.On ? 0.6f : 1.3f), Vector3.one * 0.3f, (Calm.On ? new Color(0.35f, 0.25f, 0.08f) : new Color(3f, 2.4f, 0.9f)), (Calm.On ? new Color(0.2f, 0.05f, 0f) : new Color(1.5f, 0.4f, 0f)), (Calm.On ? 1f : 0.14f));
                    _v.Smoke(m, fwd * 2f + Vector3.up, 0.8f, new Color(0.92f, 0.9f, 0.86f, 0.5f));
                    break;
                }
                case "clingy":
                {
                    _v.Flash(Tr.position - Tr.forward + Vector3.up * 0.6f, -Tr.forward, 1.8f, _root);
                    for (int i = 0; i < 7; i++)
                        _v.Smoke(Tr.position + Vector3.up * 0.7f - Tr.forward * _v.R(0f, 1.6f), -Tr.forward * _v.R(2f, 6f) + Vector3.up, _v.R(0.8f, 1.6f), new Color(1f, 0.86f, 0.84f, 0.6f));
                    break;
                }
                case "gunship":   // a red flare goes up
                    for (int i = 0; i < 9; i++)
                        _v.Glow(KartKit.Ball, Tr.position + Vector3.up, Quaternion.identity, Vector3.one * (0.75f - i * 0.05f), Vector3.one * 0.2f, new Color(3f, 0.3f, 0.2f), new Color(1f, 0.05f, 0f), 1.1f, _vel * 0.8f + Vector3.up * (18f - i * 1.3f));
                    break;
                case "smoke":
                    _v.Smoke(Tr.position - Tr.forward * 1.2f, -Tr.forward * 2f + Vector3.up, 1.4f, new Color(0.75f, 0.72f, 0.8f, 0.7f));
                    break;
                case "tank":
                    Shell(back);
                    break;
                case "phone":   // off the hook and up to their ear: it rings, once
                    _call = new GameObject("handset");
                    _call.transform.SetParent(_root, false);
                    KartWeaponArt.Shape(_call.transform, "handset", KartWeaponArt.Handset).transform.SetLocalPositionAndRotation(new Vector3(0.2f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f));
                    _call.transform.localScale = Vector3.one * 0.85f;
                    _callT = 0f;
                    break;
                case "speaker":
                {
                    var p = Tr.position + Vector3.down * 0.25f;
                    float r = (float)KartRace.SpeakerR;
                    for (int i = 0; i < 3; i++)   // the ring that's the reach, two after it
                        _v.Glow(KartKit.Ring, p + Vector3.up * (0.1f + i * 0.45f), Quaternion.identity, Vector3.one * 0.6f, Vector3.one * (r - i * 1.4f), new Color(2.4f, 0.7f, 2.8f), new Color(0.5f, 0.05f, 0.9f), 0.42f + i * 0.08f);
                    _v.Glow(KartKit.Ball, p, Quaternion.identity, Vector3.one, new Vector3(r * 1.7f, r * 0.7f, r * 1.7f), new Color(0.9f, 0.3f, 1.2f), Color.black, 0.32f);
                    var s = KartWeaponArt.Make(_root, "speaker", 1.35f);   // (it jumps up on the back as it goes off)
                    s.transform.localPosition = new Vector3(0f, 1.5f, -0.9f);
                    _v.Fling(s, _vel + Vector3.up * 7f + Tr.right * 1.5f, 1.3f);
                    break;
                }
                case "shield":
                case "huffer":
                case "strapon":
                    for (int i = 0; i < 4; i++)
                        _v.Smoke(Tr.position - Tr.forward * 1.1f, -Tr.forward * _v.R(1f, 4f) + Tr.right * _v.R(-1.5f, 1.5f) + Vector3.up, _v.R(0.5f, 1f), new Color(0.9f, 0.93f, 1f, 0.5f));
                    if (d.Id == "huffer")   // the empty bottle goes over your shoulder
                    {
                        var g = KartWeaponArt.Make(_root, "huffer", 0.75f);
                        g.transform.localPosition = ReadyAt;
                        _v.Fling(g, _vel * 0.75f + Vector3.up * 6f + Tr.right * 3f, 1.2f);
                    }
                    break;
            }
        }

        Renderer? _wait0, _wait1;

        /// <summary>A steady red lamp on a weapon that has to wait (no gunship while Lilith is out).</summary>
        void Waiting(KartArmsState s)
        {
            void Lamp(ref Renderer? l, Transform on, bool lit)
            {
                if (!lit && l == null)
                    return;   // (nothing there yet)
                if (l == null)
                {
                    var g = KartKit.Put(on, "waiting", KartKit.Ball, KartKit.Light, false);
                    g.transform.localPosition = Vector3.up * 0.55f;
                    g.transform.localScale = Vector3.one * 0.3f;
                    l = g.GetComponent<Renderer>();
                }
                float now = Calm.Level(l, lit ? 1f : 0f);
                l.enabled = now > 0.01f && (Calm.On || Mathf.Repeat(_v.Clock, 0.7f) < 0.4f);
                KartKit.Tint(l, new Color(Calm.On ? 1.2f : 1.7f, 0.05f, 0.03f) * now);
            }
            Lamp(ref _wait0, _ready, s.Has(KartArmsState.Waits0));
            Lamp(ref _wait1, _stow, s.Has(KartArmsState.Waits1));
        }

        GameObject? _call;
        float _callT;

        void Call(float dt)
        {
            if (_call == null)
                return;
            _callT += dt;
            float u = Mathf.Clamp01(_callT / 0.22f), ring = _callT < (float)KartRace.PhoneRings ? 1f : 0f;
            u = u * u * (3f - 2f * u);
            _call.transform.localPosition = Vector3.Lerp(ReadyAt, new Vector3(0.24f, 0.78f, -0.42f), u) + Vector3.up * (0.02f * ring * Mathf.Sin(_callT * (Calm.On ? 5f : 95f)));
            _call.transform.localRotation = Quaternion.Euler(0f, 0f, ring * Mathf.Sin(_callT * (Calm.On ? 4f : 80f)) * 7f);
            if (_callT < 3.4f)   // (she answers; then it goes over the shoulder)
                return;
            _v.Fling(_call, _vel * 0.7f + Vector3.up * 6f + Tr.right * 3f, 1.3f);
            _call = null;
        }

        // ------------------------------------------------------------------ every frame

        public void Frame(KartArmsState s, float dt)
        {
            var pos = KartLook.Drawn(Body).position;   // (the ticks' place stands still in one picture and jumps in the next)
            if (dt > 0f)
                _vel = Vector3.Lerp(_vel, Vector3.ClampMagnitude((pos - _lastPos) / dt, 40f), 0.3f);
            _lastPos = pos;
            SetFront(s.Id[0], s.Ammo[0]);
            SetBack(s.Id[1]);
            Call(dt);
            bool firing = s.Has(KartArmsState.Firing);
            // the cylinder: spins up when something drops in, slows, stops; a steady light behind it as long
            int roll = s.Roll[0] >= 0 ? s.Roll[0] : s.Roll[1];
            float want = roll >= 0 ? (Calm.On ? 240f : 1100f) : 0f;
            _spin = roll >= 0 ? Mathf.Lerp(_spin, want, dt * 14f) : Mathf.MoveTowards(_spin, 0f, dt * 2600f);
            _cyl.Rotate(0f, 0f, _spin * dt, Space.Self);
            Waiting(s);
            // (one colour: the kinds go by too fast to be shown in light)
            float glow = Calm.Level(_cylGlow, Calm.Held(_cylGlow, roll >= 0) ? 1f : 0f);
            _cylGlow.enabled = glow > 0.01f;
            KartKit.Tint(_cylGlow, Calm.On ? new Color(0.45f, 0.36f, 0.2f) * glow : KartWeaponArt.Of((KartClass)Mathf.Max(0, roll)) * (0.45f + 0.25f * Mathf.Sin(_v.Clock * 40f)));
            // the ready one: pops out of the cylinder into its mount; muzzle up until it's fired
            _pop = Mathf.Min(1f, _pop + dt * 4.5f);
            _stowPop = Mathf.Min(1f, _stowPop + dt * 5f);
            float ease = 1f + 1.9f * Mathf.Pow(_pop - 1f, 3f) + 0.9f * Mathf.Pow(_pop - 1f, 2f);   // (a little past, and back)
            _aimHold = Mathf.Max(0f, _aimHold - dt);
            if (firing)
            {
                _aimBack = s.Has(KartArmsState.Back);
                _aimHold = Mathf.Max(_aimHold, 0.1f);
            }
            _aim = Mathf.MoveTowards(_aim, _aimHold > 0f ? 1f : 0f, dt * (_aimHold > 0f ? 14f : 4f));
            bool gun = _frontId != "" && KartWeaponArt.Rows[_frontId].Gun;
            bool side = _frontId == "uzis", flames = _frontId == "flamer";
            float bob = Mathf.Sin(_v.Clock * 7f + _pid) * 1.6f;
            _ready.localPosition = Vector3.Lerp(CylAt, ReadyAt, ease) + (gun ? Vector3.up * (0.16f * (1f - _aim)) : Vector3.zero);
            _ready.localScale = Vector3.one * Mathf.Max(0.05f, ease);
            _ready.localRotation = gun
                ? Quaternion.Slerp(Up, side ? Quaternion.LookRotation(Vector3.right, Vector3.up) : Quaternion.LookRotation(_aimBack ? Vector3.back : Vector3.forward, Vector3.up), _aim) * Quaternion.Euler(bob, 0f, 0f)
                : Quaternion.Euler(bob, 0f, bob * 0.7f);
            if (_frontL != null)
            {
                _frontL.transform.localRotation = Quaternion.Slerp(UpL, Quaternion.LookRotation(Vector3.left, Vector3.up), _aim) * Quaternion.Euler(bob, 0f, 0f);
                _frontL.transform.localScale = _ready.localScale;
            }
            _stow.localScale = Vector3.one * Mathf.Max(0.05f, _stowPop);
            _stow.localRotation = Quaternion.Euler(0f, 0f, bob * 0.6f);
            if (firing && flames)
                Burn(dt);
            else if (firing)
                Fire(dt, side);
            else
                _burnT = 0f;
            Steady(Calm.On && firing, flames, side, dt);
            Shield(s.Has(KartArmsState.Shield), dt);
            Flames(s.Has(KartArmsState.Strapped), dt);
            if (s.Has(KartArmsState.Shredded))
            {
                _smokeT -= dt;
                if (_smokeT <= 0f)   // shot tires: rubber smoke at the wheels
                {
                    _smokeT = 0.07f;
                    var w = Tr.TransformPoint(new Vector3(_v.R(0f, 1f) < 0.5f ? -0.6f : 0.6f, -0.35f, _v.R(0f, 1f) < 0.5f ? -0.65f : 0.65f));
                    _v.Smoke(w, Vector3.up * 1.2f, _v.R(0.5f, 0.9f), new Color(0.16f, 0.15f, 0.16f, 0.6f), 0.6f);
                    if (!Calm.On)
                        _v.Glow(KartKit.Star, w, Quaternion.LookRotation(Vector3.up - Tr.forward), Vector3.one * 0.35f, Vector3.one * 0.1f, new Color(3f, 1.8f, 0.5f), new Color(1f, 0.3f, 0f), 0.09f);
                }
            }
            Tank(s.Has(KartArmsState.Tank), dt);   // (KartRiotView.cs)
            // can't be touched: the kart flickers; or (calm) a steady ring of light round it on the road
            bool mercy = s.Has(KartArmsState.Mercy) && _tank == null;
            _blink = mercy ? _blink + dt : 0f;
            if (_tank == null)
                Flicker(Calm.On || !mercy || _blink % 0.16f < 0.11f);
            float safe = Calm.On ? Calm.Level(_root, Calm.Held(_root, mercy) ? 1f : 0f) : 0f;
            if (safe > 0.01f && _safe == null)
            {
                _safe = KartKit.Put(_root, "untouchable", KartKit.Ring, KartKit.Light, false).GetComponent<Renderer>();
                _safe.transform.localPosition = Vector3.down * 0.3f;
                _safe.transform.localScale = Vector3.one * 1.7f;
            }
            if (_safe != null)
            {
                _safe.enabled = safe > 0.01f;
                KartKit.Tint(_safe, new Color(0.14f, 0.34f, 0.42f) * safe);
            }
        }

        Renderer? _safe;
        float _blink;
        bool _flicker = true;

        void Flicker(bool on)
        {
            if (on == _flicker)
                return;
            _flicker = on;
            KartShown(on);
        }

        void KartShown(bool on)
        {
            if (_kartR == null)
            {
                var l = new List<Renderer>();
                foreach (var r in Body.GetComponentsInChildren<Renderer>(true))
                    if (r.enabled && !r.transform.IsChildOf(_root) && r.GetComponentInParent<PlayerBody>() == null && !(r is ParticleSystemRenderer))
                        l.Add(r);
                _kartR = l.ToArray();
            }
            foreach (var r in _kartR)
                if (r != null)
                    r.forceRenderingOff = !on;
        }

        float _burnT;

        /// <summary>HEARTBURN: the nozzle glows a moment, then a roaring cone of fire out the back (its light: Steady).</summary>
        void Burn(float dt)
        {
            _burnT += dt;
            var m = _ready.TransformPoint(new Vector3(0f, 0.15f, -0.85f));
            var back = -Tr.forward;
            _shotT -= dt;
            if (!Calm.On)
            {
                BurnLively(m, back);
                return;
            }
            if (_shotT > 0f || _burnT < (float)KartRace.FlameWarm)
                return;
            _shotT = 0.11f;
            if (++_shots % 3 == 0)
                KartMix.At("dl_flame", Tr.position.ToGd(), 0.7, 1.0);
            _v.Smoke(m + back * 5f + Vector3.up, back * 3f + Vector3.up * 3f, 1.6f, new Color(0.14f, 0.12f, 0.12f, 0.5f), 0.8f);
        }

        /// <summary>The flamer's fire as it was made: a burst of puffs of light, forty-five a second. LARGE for whoever drives in it.</summary>
        void BurnLively(Vector3 m, Vector3 back)
        {
            if (_shotT > 0f)
                return;
            _shotT = 0.022f;
            if (_burnT < (float)KartRace.FlameWarm)
            {
                _v.Glow(KartKit.Ball, m, Quaternion.identity, Vector3.one * 0.7f, Vector3.one * 0.3f, new Color(0.3f, 0.8f, 2.6f), new Color(0.05f, 0.1f, 0.6f), 0.08f, _vel);
                return;
            }
            if (++_shots % 12 == 0)
                KartMix.At("dl_flame", Tr.position.ToGd(), 0.7, 1.0);
            for (int i = 0; i < 2; i++)
            {
                var d = Quaternion.AngleAxis(_v.R(-13f, 13f), Vector3.up) * Quaternion.AngleAxis(_v.R(-4f, 8f), Tr.right) * back;
                float k = _v.R(1.5f, 2.6f);
                _v.Glow(KartKit.Puff, m + d * 0.4f, Quaternion.Euler(_v.R(0, 360), _v.R(0, 360), 0), Vector3.one * 0.35f, Vector3.one * k, i == 0 ? new Color(1.5f, 0.85f, 0.22f) : new Color(1.4f, 0.32f, 0.04f), new Color(0.45f, 0.04f, 0f), 0.34f, _vel * 0.55f + d * _v.R(13f, 18f));
            }
            if (_shots % 5 == 0)
                _v.Smoke(m + back * 5f + Vector3.up, back * 3f + Vector3.up * 3f, 1.6f, new Color(0.14f, 0.12f, 0.12f, 0.5f), 0.8f);
        }

        readonly Renderer?[] _shine = new Renderer?[7];   // 0..3: a glow and a line for each of two barrels; 4, 5: the flame, 6: its nozzle
        readonly Vector3[] _shineTo = new Vector3[2];
        bool _pair;

        Renderer Shine(int i, Mesh mesh)
        {
            if (_shine[i] is Renderer r && r != null)
                return r;
            return (_shine[i] = KartKit.Put(_root, "firing light", mesh, KartKit.Light, false).GetComponent<Renderer>())!;
        }

        /// <summary>What shines while it fires, one steady light from the first round to the last: a glow at each muzzle and a line to where the bullets go; a flamer's
        /// cone, as long and wide as it reaches. It comes up and goes in half a second; no flash per round.</summary>
        void Steady(bool firing, bool flames, bool side, float dt)
        {
            float guns = Calm.Level(_shine, firing && !flames ? 1f : 0f), burn = Calm.Level(_shineTo, firing && flames && _burnT >= (float)KartRace.FlameWarm ? 1f : 0f), nozzle = Calm.Level(_belt, firing && flames ? 1f : 0f);
            if (firing)
                _pair = side;
            for (int i = 0; i < 2; i++)
            {
                float k = i == 0 || _pair ? guns : 0f;
                if (k <= 0.01f)
                {
                    if (_shine[i * 2] is Renderer a && a != null) a.enabled = false;
                    if (_shine[i * 2 + 1] is Renderer b && b != null) b.enabled = false;
                    _shineTo[i] = Vector3.zero;
                    continue;
                }
                bool left = _pair && i == 1;
                var d = _pair ? Tr.right * (left ? -1f : 1f) : Tr.forward * (_aimBack ? -1f : 1f);
                var m = _pair ? Tr.TransformPoint(left ? LeftAt : ReadyAt) + d * 0.5f : Muzzle(_aimBack);
                var to = Aim(m, d, _pair ? (float)KartRace.UzisSide : (float)KartRace.MinigunRange, _pair ? 40f : 9f, out _) - m;
                _shineTo[i] = _shineTo[i] == Vector3.zero ? to : Vector3.Lerp(_shineTo[i], to, 1f - Mathf.Exp(-5f * dt));
                Renderer star = Shine(i * 2, KartKit.Star), line = Shine(i * 2 + 1, KartKit.Beam);
                star.enabled = line.enabled = true;
                star.transform.SetPositionAndRotation(m, Quaternion.LookRotation(d));
                star.transform.localScale = Vector3.one * (_pair ? 0.35f : 0.45f);
                KartKit.Tint(star, new Color(0.45f, 0.25f, 0.06f) * k);
                line.transform.SetPositionAndRotation(m, Quaternion.LookRotation(_shineTo[i]));
                line.transform.localScale = new Vector3(0.05f, 0.05f, _shineTo[i].magnitude);
                KartKit.Tint(line, new Color(0.3f, 0.2f, 0.06f) * k);
            }
            var tip = _ready.TransformPoint(new Vector3(0f, 0.15f, -0.85f));
            for (int i = 4; i < 7; i++)
            {
                float k = i == 6 ? nozzle : burn;
                if (k <= 0.01f)
                {
                    if (_shine[i] is Renderer a && a != null) a.enabled = false;
                    continue;
                }
                var f = Shine(i, KartKit.Flame);
                f.enabled = true;
                // (a drop with its point at the nozzle and its round end where it stops reaching)
                float len = i == 6 ? 0.5f : (float)KartRace.FlameRange * (i == 4 ? 1f : 0.7f) * k, wide = i == 6 ? 0.8f : (i == 4 ? 6f : 3f) * k;
                f.transform.position = tip - Tr.forward * len;
                f.transform.rotation = Quaternion.FromToRotation(Vector3.up, Tr.forward);
                f.transform.localScale = new Vector3(wide, len, wide);
                KartKit.Tint(f, (i == 4 ? new Color(0.75f, 0.2f, 0.03f) : i == 5 ? new Color(0.6f, 0.36f, 0.08f) : new Color(0.15f, 0.35f, 0.9f)) * k);
            }
        }

        /// <summary>A gun that's emptying itself: brass over the side (its light: Steady).</summary>
        void Fire(float dt, bool side)
        {
            _shotT -= dt;
            if (_shotT > 0f)
                return;
            _shotT = side ? 0.05f : 0.045f;
            if (!Calm.On && _frontId == "minigun" && _front != null)
                _front.transform.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, _v.R(-7f, 7f));
            if (++_shots % 2 == 0)
                KartMix.At(KartRace.ItemOf(_frontId)!.Sound, Tr.position.ToGd(), 0.9, 1.0);
            foreach (bool left in side ? new[] { false, true } : new[] { false })
            {
                Vector3 m, d;
                if (side)
                {
                    d = Tr.right * (left ? -1f : 1f);
                    m = Tr.TransformPoint(left ? LeftAt : ReadyAt) + d * 0.5f;
                }
                else
                {
                    d = Tr.forward * (_aimBack ? -1f : 1f);
                    m = Muzzle(_aimBack);
                }
                if (!Calm.On)
                {   // (a flash, a tracer and a spark for every round) LARGE for whoever fires it: twenty a second
                    var to = Aim(m, d, side ? (float)KartRace.UzisSide : (float)KartRace.MinigunRange, side ? 40f : 9f, out bool hit);
                    _v.Flash(m, d, side ? _v.R(0.55f, 0.85f) : _v.R(0.8f, 1.25f), _root);
                    _v.Tracer(m, to + new Vector3(_v.R(-0.4f, 0.4f), _v.R(-0.3f, 0.4f), _v.R(-0.4f, 0.4f)));
                    if (hit)
                        _v.Glow(KartKit.Star, to + new Vector3(_v.R(-0.5f, 0.5f), _v.R(-0.2f, 0.5f), _v.R(-0.5f, 0.5f)), Quaternion.LookRotation(m - to), Vector3.one * 0.7f, Vector3.one * 0.2f, new Color(3f, 2f, 0.7f), new Color(1.5f, 0.4f, 0f), 0.09f);
                }
                else if (_shots % 3 != 0)
                    continue;
                var brass = KartWeaponArt.Round(_v.Root, false);
                brass.transform.position = m - d * 0.7f;
                brass.transform.localScale = new Vector3(0.1f, 0.1f, 0.2f);
                _v.Fling(brass, _vel + Tr.right * (left ? -2.5f : 2.5f) + Vector3.up * _v.R(2f, 4f), 0.5f);
            }
        }

        /// <summary>Where the bullets go: the nearest kart within reach and deg of dir, else straight on.</summary>
        Vector3 Aim(Vector3 from, Vector3 dir, float reach, float deg, out bool hit)
        {
            Vector3 best = from + dir * reach;
            float bd = reach;
            hit = false;
            foreach (var k in _v.Karts.Values)
            {
                if (k == this || k.Body == null || !k.Body.Valid)
                    continue;
                var d = k.Tr.position - from;
                if (d.magnitude < bd && Vector3.Angle(new Vector3(d.x, 0, d.z), dir) < deg)
                {
                    bd = d.magnitude;
                    best = k.Tr.position + Vector3.up * 0.3f;
                    hit = true;
                }
            }
            return best;
        }

        void Shield(bool up, float dt)
        {
            if (up && _shield == null)
            {
                _shield = new GameObject("shield up");
                _shield.transform.SetParent(_root, false);
                KartWeaponArt.Make(_shield.transform, "shield", 1.6f).transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                _shield.transform.localPosition = new Vector3(0f, 0.72f, -1.45f);
                _shield.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);
            }
            else if (!up && _shield != null)
            {
                _v.Fling(_shield, _vel * 0.5f - Tr.forward * 4f + Vector3.up * 8f + Tr.right * _v.R(-3f, 3f));   // it took one (or its time was up)
                _shield = null;
            }
        }

        void Flames(bool strapped, float dt)
        {
            if (strapped && _rocket == null)
            {
                _rocket = KartWeaponArt.Make(_root, "strapon", 3.1f);
                _rocket.transform.localPosition = new Vector3(-0.92f, 0.5f, 0.15f);
            }
            else if (!strapped && _rocket != null)
            {
                _v.Fling(_rocket, _vel * 0.9f + Vector3.up * 6f - Tr.right * 4f);
                _rocket = null;
            }
            bool boost = (Body.NetFlags & 32) != 0;
            float j = Calm.On ? 1f + 0.05f * Mathf.Sin(_v.Clock * 1.3f) : 0.8f + 0.25f * Mathf.Sin(_v.Clock * 61f) + 0.15f * Mathf.Sin(_v.Clock * 97f);
            for (int i = 0; i < 4; i++)
            {
                bool on = i < 2 ? boost : strapped, inner = i % 2 == 1;
                float lit = Calm.Level(_flame[i], Calm.Held(_flame[i], on) ? 1f : 0f);
                _flame[i].enabled = lit > 0.01f;
                if (lit <= 0.01f)
                    continue;
                var t = _flame[i].transform;
                t.localPosition = i < 2 ? new Vector3(0f, 0.12f, -1.02f) : new Vector3(-0.92f, 0.5f, -1.4f);
                float k = (i < 2 ? 1.5f : 2.6f) * j * (inner ? 0.6f : 1f), w = (i < 2 ? 1.25f : 2f) * (inner ? 0.55f : 1f);
                t.localScale = new Vector3(w, k, w);
                KartKit.Tint(_flame[i], (i < 2 ? (inner ? new Color(0.8f, 1.1f, 1.5f) : new Color(0.06f, 0.3f, 1.5f)) : (inner ? new Color(1.1f, 0.75f, 0.18f) : new Color(1.35f, 0.3f, 0.03f))) * lit);
            }
        }
    }
}
