using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>The picker on a PLAY zone ("tid|place"): the box round a place's buttons that you aim at and click to enter.</summary>
    public sealed class CasinoZoneTag : MonoBehaviour
    {
        public string Place = "";
    }

    /// <summary>
    /// S-CBTN, scripts/lobby/casino/buttons.gd (the client half, P4-CAS-14 / 15): what this peer aims at and clicks.
    /// - Outside a game only the PLAY zones pick (a box round each place's buttons; a button counts as its place's zone):
    ///   aim at one within reach and click ({grab}, or {use} with empty hands) to ask to enter it. In a game only my
    ///   place's buttons pick; a click dips the cap at once (predicted) and asks the server to press it.
    /// - What I aim at goes to the server (it masks my body's grab while I aim at a button: Casino.Tick).
    /// - The hovered button gets an outline (yellow when lit, grey when not); unlit buttons are dimmed (each table says
    ///   what is lit for me, ten times a second); every press anyone makes dips the cap in and springs it back.
    /// - The server's word: entered (my place; CAS-23's camera reads At / LastPress / Engaged), out, a refusal (a clunk),
    ///   a keypad's pending bet and its flashes (CasinoKeypad.Client draws the LED).
    /// - Walking away from my place (AWAY) lets go of it (Release: the server hears CbtnLeaveReq; Space is CAS-23's).
    /// Labs set <see cref="LabDrive"/> and call <see cref="LocalTick"/> with their own camera pose and clicks.
    /// Tables add their own PLAY boxes (CasinoTable.PlayZone: the Big Spin's wheel, the lounge's chairs), can say a zone
    /// does nothing for me now (ZoneUseful: the stool I sit on), name a button by its state (ButtonLabel) and say what a
    /// zone's click does (PlayLabel: "[LMB] Sit").
    /// </summary>
    public sealed partial class CasinoButtons
    {
        public const double ZoneReach = 5.0;
        const double PredictWindow = 0.6, AskGap = 0.4;
        static readonly Rgba HlOn = new Rgba(1f, 0.93f, 0.45f), HlOff = new Rgba(0.55f, 0.55f, 0.55f);

        /// <summary>The key I aim at ("" none; "@tid|place" a PLAY zone, outside a game).</summary>
        public string Hover = "";
        /// <summary>The place I'm in (the server said so).</summary>
        public (string Tid, string Place)? At;
        /// <summary>The client clock when the server put me in (the machine camera: a table I left wants me again once I
        /// enter it again).</summary>
        public double AtT = -1.0;
        /// <summary>My place's button the machine camera frames (set on enter, then on each press).</summary>
        public (string Tid, string Bid)? LastPress;
        public CbtnNopeMsg? LastNope;
        /// <summary>The casino lets go of the camera when I'm taken out or walk away (CAS-23).</summary>
        public Action? OnOut;
        /// <summary>Labs drive <see cref="LocalTick"/> themselves (the area's frame doesn't).</summary>
        public bool LabDrive;
        /// <summary>Labs: caps dipped, my clicks sent, enters asked, hover reports sent, the outlined key, lit per key.</summary>
        public int Anims, ClientPresses, EnterAsks, HoverSends, Outs;
        public string HlKey = "";
        public readonly GdDict<string, bool> Lit = new GdDict<string, bool>();
        /// <summary>"tid|place" -&gt; its PLAY zone's centre (every peer; built once the buttons are in).</summary>
        public readonly GdDict<string, Vec3> PlayZones = new GdDict<string, Vec3>();
        string _sentHover = "";
        readonly GdDict<string, double> _predicted = new GdDict<string, double>();
        readonly GdDict<string, double> _dips = new GdDict<string, double>();
        double _cl, _askedT = -9.0, _litT;
        bool _grabWas, _useWas;
        GameObject? _hl;
        bool _hlRound;
        /// <summary>The client clock (seconds of ClientStep): flashes and predictions.</summary>
        public double ClientClock => _cl;

        int MyId => G.Net.MyId;

        /// <summary>buttons.gd:322-363 _build_zones: per place an invisible box round its buttons, in the frame of its first
        /// button (a tilted console gets a tilted box). Picking only (layer ButtonPick; nothing collides with it).</summary>
        public void BuildZones()
        {
            if (PlayZones.Count > 0 || Places.Count == 0)
                return;
            foreach (var pk in Places.Keys())
            {
                var keys = Places[pk];
                var r0 = All[keys[0]].Root.transform;
                var rot = r0.rotation;
                var inv = Quaternion.Inverse(rot);
                var o = PosOf(keys[0]).ToUnity();
                var lo = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                var hi = -lo;
                foreach (var k in keys)
                {
                    var lp = inv * (PosOf(k).ToUnity() - o);
                    var s = All[k].Size;
                    var hs = new Vector3(s.X * 0.5f, s.Y * 0.5f, s.Z * 0.5f);
                    lo = Vector3.Min(lo, lp - hs);
                    hi = Vector3.Max(hi, lp + hs);
                }
                lo -= new Vector3(0.07f, 0.06f, 0.07f);
                hi += new Vector3(0.07f, 0.1f, 0.07f);
                var z = new GameObject("Zone_" + pk.Replace("|", "_").Replace(".", "_"));
                z.layer = PhysicsLayers.ButtonPick;
                z.transform.SetParent(_c.Root, false);
                z.transform.SetPositionAndRotation(o + rot * ((lo + hi) * 0.5f), rot);
                var bc = z.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = Vector3.Max(hi - lo, Vector3.one * 0.05f);
                z.AddComponent<CasinoZoneTag>().Place = pk;
                PlayZones[pk] = z.transform.position.ToGd();
                int bar = pk.IndexOf('|');
                if (Handlers.TryGetValue(pk.Substring(0, bar), out var h) && h is CasinoTable t)
                {
                    int n = 0;
                    foreach (var (c, sz, yaw) in t.PlayZone(pk.Substring(bar + 1)))
                    {
                        var x = new GameObject("Box" + n++);   // buttons.gd:351-363: the table's own boxes on the same zone
                        x.layer = PhysicsLayers.ButtonPick;
                        x.transform.SetParent(z.transform, false);
                        x.transform.SetPositionAndRotation(c.ToUnity(), Quaternion.AngleAxis(yaw, Vector3.up));
                        var xc = x.AddComponent<BoxCollider>();
                        xc.isTrigger = true;
                        xc.size = Vector3.Max(new Vector3(Mathf.Abs(sz.X), Mathf.Abs(sz.Y), Mathf.Abs(sz.Z)), Vector3.one * 0.05f);
                        x.AddComponent<CasinoZoneTag>().Place = pk;
                    }
                }
            }
        }

        /// <summary>buttons.gd:275-293 pick with the PLAY zones (layer 22) too: the nearest button or zone down the ray,
        /// within reach of the body, not behind something solid. A zone gives "@tid|place". skip: places ("tid|place")
        /// the ray goes through (zone_useful said no).</summary>
        string PickAny(Vec3 o, Vec3 dir, Vec3 body, double reach, List<string>? skip = null)
        {
            dir = Vec3.Normalize(dir);
            float len = Vec3.Distance(o, body) + (float)reach + 0.5f;
            int n = _c.Session.PhysicsScene.Raycast(o.ToUnity(), dir.ToUnity(), _hits, len, 1 << PhysicsLayers.ButtonPick, QueryTriggerInteraction.Collide);
            int bi = -1;
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                var bt0 = col.GetComponent<CasinoBtnTag>();
                var zt0 = bt0 == null ? col.GetComponent<CasinoZoneTag>() : null;
                if (bt0 == null && zt0 == null)
                    continue;
                if (skip != null && skip.Count > 0)
                {
                    string pk0 = bt0 != null && All.TryGetValue(bt0.Key, out var e0) ? e0.Tid + "|" + ButtonRules.PlaceOf(e0.Bid) : zt0 != null ? zt0.Place : "";
                    if (skip.Contains(pk0))
                        continue;
                }
                if (bi < 0 || _hits[i].distance < _hits[bi].distance)
                    bi = i;
            }
            if (bi < 0)
                return "";
            var at = _hits[bi].point.ToGd();
            var hitCol = _hits[bi].collider;   // (before SolidHit: it casts into the same _hits buffer)
            if (Vec3.Distance(at, body) > reach)
                return "";
            var wall = SolidHit(o, at);
            if (wall != null && Vec3.Distance(wall.Value, at) > 0.12f)
                return "";
            var bt = hitCol.GetComponent<CasinoBtnTag>();
            return bt != null ? bt.Key : "@" + hitCol.GetComponent<CasinoZoneTag>().Place;
        }

        /// <summary>buttons.gd:787-826 _pick_now: outside a game only the PLAY zones (a button hit counts as its place's
        /// zone; what counts is how near you are to the place's buttons, as the server checks); in a game only my place's
        /// buttons.</summary>
        public string PickNow(Vec3 o, Vec3 dir, Vec3 body)
        {
            if (At == null)
            {
                // (2026-12-05, the owner: no "[LMB] Sit" over the seat you're in: a zone that does nothing for me now lets
                // the ray go on through it, buttons.gd:801-821)
                List<string>? skip = null;
                for (int i = 0; i < 3; i++)
                {
                    string k0 = PickAny(o, dir, body, ZoneReach, skip);
                    if (k0 != "" && !k0.StartsWith("@", StringComparison.Ordinal))
                        k0 = "@" + All[k0].Tid + "|" + ButtonRules.PlaceOf(All[k0].Bid);
                    if (k0 == "" || PlaceDist(k0.Substring(1), body) > EnterReach - 0.2)
                        return "";
                    var pk = k0.Substring(1);
                    int bar = pk.IndexOf('|');
                    if (Handlers.TryGetValue(pk.Substring(0, bar), out var hz) && hz is CasinoTable tz && !tz.ZoneUseful(pk.Substring(bar + 1)))
                    {
                        (skip ??= new List<string>()).Add(pk);
                        continue;
                    }
                    return k0;
                }
                return "";
            }
            string k = Pick(o, dir, body);
            if (k != "" && (All[k].Tid != At.Value.Tid || ButtonRules.PlaceOf(All[k].Bid) != At.Value.Place))
                return "";
            return k;
        }

        /// <summary>The client's clock, the dips, what is lit (every rendered frame on a peer that has the casino).</summary>
        public void ClientStep(double dt)
        {
            _cl += dt;
            BuildZones();
            _litT -= dt;
            if (_litT <= 0.0)
            {
                _litT = 0.1;
                Refresh();
            }
            StepDips(dt);
        }

        /// <summary>buttons.gd:729-779 _process, my half: walked away, the hover (outline + report), the click. camO / camDir:
        /// the camera ray (null: nothing picks); grabDown / useDown: {grab} / {use} held now; holding: something in my
        /// hands ({use} is the thing's then, {grab} still clicks).</summary>
        public void LocalTick(IPlayer? me, Vec3? camO, Vec3? camDir, bool grabDown, bool useDown, bool holding)
        {
            if (MyId == 0)
                return;
            if (At != null && (me == null || PlaceDist(At.Value.Tid + "|" + At.Value.Place, me.Position) > Away))
            {
                OnOut?.Invoke();   // (walked away: the casino lets go of the camera)
                Release();
            }
            string k = me != null && camO is Vec3 o && camDir is Vec3 d ? PickNow(o, d, me.Position) : "";
            if (k != Hover)
            {
                Hover = k;
                ShowHl(k);
            }
            if (Hover != _sentHover)
            {
                _sentHover = Hover;
                HoverSends++;
                if (G.Net.IsServer)
                    SetHover(MyId, Hover);
                else
                    G.Net.ToServer(new CbtnHoverReq { Key = Hover }, Delivery.Reliable);
            }
            bool grabJust = grabDown && !_grabWas, useJust = useDown && !_useWas;
            _grabWas = grabDown;
            _useWas = useDown;
            bool clicked = grabJust || (!holding && useJust);
            if (!clicked || Hover == "")
                return;
            if (Hover.StartsWith("@", StringComparison.Ordinal))
            {
                if (_cl - _askedT > AskGap)
                {
                    _askedT = _cl;
                    AskEnter(Hover);   // PLAY: the server puts me in (or says no: a clunk)
                }
            }
            else if (All.TryGetValue(Hover, out var e))
            {
                if (Lit.Get(Hover, true))
                {
                    _predicted[Hover] = _cl;
                    Anim(Hover);
                    ClientPresses++;
                    if (G.Net.IsServer)
                        Press(MyId, e.Tid, e.Bid);
                    else
                        G.Net.ToServer(new CbtnPressReq { Tid = e.Tid, Bid = e.Bid }, Delivery.Reliable);
                }
                else
                    AudioSystem.At("clunk", PosOf(Hover), 0.3, 1.5);
            }
        }

        /// <summary>buttons.gd:708-715 ask_enter: the place behind this PLAY zone key ("@tid|place").</summary>
        public void AskEnter(string zkey)
        {
            var pk = zkey.Substring(1);
            int bar = pk.IndexOf('|');
            string tid = pk.Substring(0, bar), place = pk.Substring(bar + 1);
            EnterAsks++;
            if (G.Net.IsServer)
                ClickIn(MyId, tid, place);
            else
                G.Net.ToServer(new CbtnEnterReq { Tid = tid, Place = place }, Delivery.Reliable);
        }

        /// <summary>buttons.gd:696-705 release: let go of my machine (LEAVE, a teleport, walking away): the server hears I'm out.</summary>
        public void Release()
        {
            bool was = At != null;
            LastPress = null;
            At = null;
            if (!was || MyId == 0)
                return;
            if (G.Net.IsServer)
                OnLeaveReq(MyId);
            else
                G.Net.ToServer(new CbtnLeaveReq(), Delivery.Reliable);
        }

        /// <summary>buttons.gd:684-694 engaged: I'm in this table and still within reach of my place's button (CAS-23).</summary>
        public bool Engaged(string tid, double slack = 0.8)
        {
            if (At == null || At.Value.Tid != tid || LastPress == null || LastPress.Value.Tid != tid)
                return false;
            if (!G.PlayersByPeer.TryGetValue(MyId, out var me) || me == null || !me.Valid)
                return false;
            var at = PosOf(Key(tid, LastPress.Value.Bid));
            return float.IsFinite(at.X) && Vec3.Distance(me.Position, at) <= Reach + slack;
        }

        // ------------------------------------------------------------------ the server's word (client)

        /// <summary>buttons.gd:600-609 _c_press: everyone sees it dip in (mine: unless I already animated it).</summary>
        public void OnPressedMsg(CbtnPressedMsg m)
        {
            string key = Key(m.Tid, m.Bid);
            if (!LastBy.TryGetValue(m.Pid, out var lb))
                LastBy[m.Pid] = lb = new GdDict<string, string>();
            lb[m.Tid] = m.Bid;
            if (m.Pid == MyId)
            {
                LastPress = (m.Tid, m.Bid);
                if (_predicted.TryGetValue(key, out var t) && _cl - t < PredictWindow)
                    return;
            }
            Anim(key);
        }

        /// <summary>buttons.gd:613-621 _c_nope: a clunk at the button (or at me).</summary>
        public void OnNopeMsg(CbtnNopeMsg m)
        {
            LastNope = new CbtnNopeMsg { Tid = m.Tid, Bid = m.Bid, Why = m.Why };   // (the facade reuses m)
            var w = PosOf(Key(m.Tid, m.Bid));
            if (m.Tid == LoungeTable.Tid)
                return;   // (somebody's in that chair: nothing happens, and no noise about it)
            if (!float.IsFinite(w.X) && G.PlayersByPeer.TryGetValue(MyId, out var me) && me != null)
                w = me.Position;
            if (float.IsFinite(w.X))
                AudioSystem.At("clunk", w, 0.35, 1.6);
        }

        /// <summary>buttons.gd:627-633 _c_enter: the server put me in a machine (its camera takes over: CAS-23).</summary>
        public void OnEnteredMsg(CbtnEnteredMsg m)
        {
            At = (m.Tid, m.Place);
            AtT = _cl;
            LastPress = (m.Tid, m.Bid);
            ShowHl(Hover);   // (now only my place's buttons pick)
            // (no sound, 2026-12-22, the owner: "the old godot sounds for sitting down in a chair": Godot's click as you took a place at a
            // table. The camera and the lit buttons say you're in)
        }

        /// <summary>buttons.gd:638-643 _c_out: the server took me out (walked away, UNSTUCK).</summary>
        public void OnOutMsg()
        {
            if (At != null)
            {
                Outs++;
                OnOut?.Invoke();
            }
            At = null;
            LastPress = null;
        }

        /// <summary>buttons.gd:647-651 _c_pend: my pending bet on a keypad.</summary>
        public void OnPendMsg(CbtnPendMsg m)
        {
            if (Keypads.TryGetValue(m.Key, out var kp))
            {
                kp.Shown = m.V;
                kp.Redraw(MyChips());
            }
        }

        /// <summary>buttons.gd:655-660 _c_flash: a message on my LED for a moment.</summary>
        public void OnFlashMsg(CbtnFlashMsg m)
        {
            if (Keypads.TryGetValue(m.Key, out var kp))
            {
                kp.FlashNow(m.Text, m.Col, m.Secs);
                kp.Redraw(MyChips());
            }
        }

        long MyChips() => _c.Me.Chips;

        // ------------------------------------------------------------------ looks (client)

        /// <summary>buttons.gd:663-681 anim: the cap dips in and springs back, with a click.</summary>
        public void Anim(string key)
        {
            if (!All.ContainsKey(key) || G.Roster.Dedicated)
                return;
            Anims++;
            var at = PosOf(key);
            if (float.IsFinite(at.X))
                AudioSystem.At("click", at, 0.55, UnityEngine.Random.Range(0.95f, 1.1f));
            _dips[key] = 0.0;
        }

        /// <summary>The dip: down 0.7 of the cap's height in 0.05 s, back in 0.16 s with an overshoot (Tween TRANS_BACK, EASE_OUT).</summary>
        void StepDips(double dt)
        {
            if (_dips.Count == 0)
                return;
            foreach (var key in _dips.Keys())
            {
                double t = _dips[key] + dt;
                var e = All.Get(key, null!);
                float d = e != null ? e.Size.Y * 0.7f : 0f;
                float y;
                if (t < 0.05)
                    y = (float)(-d * t / 0.05);
                else if (t < 0.21)
                {
                    double u = (t - 0.05) / 0.16 - 1.0;   // easeOutBack: 1 + c3 u^3 + c1 u^2
                    const double c1 = 1.70158, c3 = c1 + 1.0;
                    y = (float)(-d + d * (1.0 + c3 * u * u * u + c1 * u * u));
                }
                else
                    y = 0f;
                if (e?.Cap != null)
                    e.Cap.transform.localPosition = new Vector3(0, e.Size.Y * 0.5f + y, 0);
                if (e?.Glyph != null)
                    e.Glyph.transform.localPosition = new Vector3(0, e.Size.Y + 0.0125f + y, 0);   // (the glyph dips with its cap)
                if (t >= 0.21)
                    _dips.Remove(key);
                else
                    _dips[key] = t;
            }
        }

        /// <summary>buttons.gd:828-836 _show_hl: one outline on the key I aim at (yellow when lit, grey when not).</summary>
        void ShowHl(string key)
        {
            HlKey = All.ContainsKey(key) ? key : "";
            var glow = key.StartsWith("@", StringComparison.Ordinal) && Glows.TryGetValue(key.Substring(1), out var ag) ? ag : null;
            if (glow != _glow)
            {
                if (_glow != null)
                    _glow.Set(false);
                _glow = glow;
                if (glow != null)
                    glow.Set(true);
            }
            if (!Build.Draws)
                return;
            if (HlKey == "")
            {
                if (_hl != null)
                    _hl.SetActive(false);
                return;
            }
            var e = All[HlKey];
            if (_hl == null)
            {
                _hl = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
                _hl.name = "CasinoBtnHl";
                UnityEngine.Object.Destroy(_hl.GetComponent<Collider>());
                _hl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _hl.SetActive(true);
            _hl.transform.SetParent(e.Root.transform, false);
            _hl.transform.localPosition = new Vector3(0, e.Size.Y * 0.5f, 0);
            _hl.transform.localRotation = Quaternion.identity;
            _hl.transform.localScale = new Vector3(e.Size.X + 0.025f, e.Size.Y + 0.02f, e.Size.Z + 0.025f);
            if (e.Round != _hlRound)
            {
                _hlRound = e.Round;
                var shape = SmuckoDome.Game.World.Mats.Prim(e.Round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                _hl.GetComponent<MeshFilter>().sharedMesh = shape.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(shape);
            }
            if (e.Round)
                _hl.transform.localScale = new Vector3(e.Size.X + 0.007f, (e.Size.Y + 0.002f) * 0.5f, e.Size.Z + 0.007f);
            // (buttons.gd _hull_mat: an unshaded hull, front faces culled, so only a rim shows round the cap)
            bool on = Lit.Get(HlKey, true);
            var col = on ? HlOn : HlOff;
            var hm = on ? _hullOn : _hullOff;
            if (hm == null)
            {
                hm = SmuckoDome.Game.World.Mats.Hull(new Color(col.R, col.G, col.B) * (on ? 1.4f : 1f), "casino hl");
                if (on) _hullOn = hm; else _hullOff = hm;
            }
            _hl.GetComponent<Renderer>().sharedMaterial = hm;
        }

        static Material? _hullOn, _hullOff;

        /// <summary>"tid|place" -&gt; the whole machine's own glow while I aim at its PLAY zone (the jukeboxes, the humidor).</summary>
        public readonly Dictionary<string, AimGlow> Glows = new Dictionary<string, AimGlow>();
        AimGlow? _glow;

        /// <summary>buttons.gd:839-853 _refresh: lit or not (each table says, for this client; unlit caps dim), and the
        /// keypad LEDs.</summary>
        void Refresh()
        {
            foreach (var k in All.Keys())
            {
                var e = All[k];
                bool lit = !Handlers.TryGetValue(e.Tid, out var h) || !(h is CasinoTable t) || t.ButtonLit(e.Bid);
                if (Lit.TryGetValue(k, out var was) && was == lit)
                    continue;
                Lit[k] = lit;
                if (e.Cap != null && e.Cap.GetComponent<Renderer>() is Renderer r)
                {
                    var c = e.Color;
                    float f = lit ? 1f : 0.35f;
                    r.material.color = new Color(c.R * f, c.G * f, c.B * f);
                }
                if (k == HlKey)
                    ShowHl(k);
            }
            long chips = MyChips();
            foreach (var kp in Keypads.Values())
                kp.Redraw(chips);
        }

        /// <summary>buttons.gd:860-921 _ui_tick, as the prompt under the crosshair (the yard's world buttons' S-UI-03 bar):
        /// outside a game one chip, "[LMB] Play  BLACKJACK"; in one the button's name and "[LMB] press" / "not now".
        /// null: nothing aimed at.</summary>
        public (string Name, string Chip)? HoverCard(bool pad)
        {
            if (Hover == "")
                return null;
            if (Hover.StartsWith("@", StringComparison.Ordinal))
            {
                var pk = Hover.Substring(1);
                string tid = pk.Substring(0, pk.IndexOf('|'));
                var t0 = Handlers.TryGetValue(tid, out var h0) ? h0 as CasinoTable : null;
                string nm = t0 != null ? t0.PlayName() : "";
                string? pl = t0?.PlayLabel(pk.Substring(pk.IndexOf('|') + 1));   // (a table that isn't a game says what the click does)
                string txt = PromptText.FillPrompt(pl ?? "{grab} Play" + (nm != "" ? "  " + nm : ""), pad);
                return txt == "" ? null : ("", txt);   // ("" = no prompt: the bar rail; a click still works)
            }
            if (!All.TryGetValue(Hover, out var e))
                return null;
            if (Handlers.TryGetValue(e.Tid, out var hw) && hw is CasinoTable tw && tw.Wordless)
                return null;
            bool lit = Lit.Get(Hover, true);
            string dyn = Handlers.TryGetValue(e.Tid, out var hh) && hh is CasinoTable th ? th.ButtonLabel(e.Bid) : "";   // (the Rec Room's live odds: HIGHER x1.34 · 71%; the cage's BUY / WEAR / OFF)
            return (dyn != "" ? dyn.ToUpperInvariant() : e.Label, lit ? "[" + PromptText.CapOf("grab", pad) + "] press" : "not now");
        }
    }
}
