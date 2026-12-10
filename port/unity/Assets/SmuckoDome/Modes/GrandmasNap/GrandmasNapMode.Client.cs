using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.GrandmasNap.NapRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.GrandmasNap
{
    // MessageIds.GrandmasNap block: 740 seed, 741 state, 742 ping, 743 sound, 744 startle, 745 flash.

    /// <summary>game.gd:309 _c_seed (LevelSeed.send): the house's seed. (The shared LevelSeed message, id 40, isn't
    /// ported yet, so this mode sends its own.)</summary>
    public sealed class GnSeedMsg : INetMessage
    {
        public long Seed;
        public void Write(NetWriter w) => w.VarInt(Seed);
        public void Read(NetReader r) => Seed = r.VarInt();
    }

    /// <summary>game.gd:1495-1507 _broadcast_state -> _c_state (10 Hz, unreliable ordered).</summary>
    public sealed class GnStateMsg : INetMessage
    {
        public List<int> Its = new List<int>();
        public List<string> St = new List<string>();
        public List<float> Yaw = new List<float>(), Tl = new List<float>();
        public List<Vec3> Seat = new List<Vec3>();
        public int Cookies, Target;
        public bool Restless, J2;
        public string Ph = "";
        public float El;

        public void Write(NetWriter w)
        {
            w.VarInt(Its.Count);
            for (int i = 0; i < Its.Count; i++)
            {
                w.VarInt(Its[i]); w.String(St[i]); w.Float(Yaw[i]); w.Float(Tl[i]);
                w.Float(Seat[i].X); w.Float(Seat[i].Y); w.Float(Seat[i].Z);
            }
            w.VarInt(Cookies); w.VarInt(Target); w.Bool(Restless); w.Bool(J2); w.String(Ph); w.Float(El);
        }

        public void Read(NetReader r)
        {
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++)
            {
                Its.Add((int)r.VarInt()); St.Add(r.String()); Yaw.Add(r.Float()); Tl.Add(r.Float());
                Seat.Add(new Vec3(r.Float(), r.Float(), r.Float()));
            }
            Cookies = (int)r.VarInt(); Target = (int)r.VarInt(); Restless = r.Bool(); J2 = r.Bool(); Ph = r.String(); El = r.Float();
        }
    }

    /// <summary>game.gd:1984 _c_ping(text, pos, loud, room): a sound Grandma hears.</summary>
    public sealed class GnPingMsg : INetMessage
    {
        public string Text = "", Room = "";
        public Vec3 Pos;
        public bool Loud;
        public void Write(NetWriter w) { w.String(Text); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Bool(Loud); w.String(Room); }
        public void Read(NetReader r) { Text = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Loud = r.Bool(); Room = r.String(); }
    }

    /// <summary>game.gd:1991 _c_sound(event, pos, size, pitch) (unreliable; the sound bank is TODO-L2).</summary>
    public sealed class GnSoundMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 Pos;
        public float Size, Pitch;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Size); w.Float(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Size = r.Float(); Pitch = r.Float(); }
    }

    /// <summary>game.gd:1996 _c_startle(yaw): her camera snaps toward the noise.</summary>
    public sealed class GnStartleMsg : INetMessage
    {
        public float Yaw;
        public void Write(NetWriter w) => w.Float(Yaw);
        public void Read(NetReader r) => Yaw = r.Float();
    }

    /// <summary>game.gd:2002 _c_flash(text): BUSTED ... on her screen.</summary>
    public sealed class GnFlashMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>
    /// game.gd:594-618, 1979-2230, 2231-2287: sending (send_to, _fx_all, _sound, _broadcast_state), the client state and
    /// pings, prompts, and the visuals (cards P4-GN-10 / GN-11): Grandma's eyelids as an IMGUI overlay (dark while she
    /// naps, a ring of ping arrows with captions, the title, the BUSTED flash) and a sight wedge on the floor in front of
    /// every chair (a fan mesh SIGHT_RANGE long, CONE_HALF each side). TODO-L2: the eye-level camera, side bands, name
    /// tags over the chairs, the real UI Toolkit panel.
    /// </summary>
    public sealed partial class GrandmasNapMode
    {
        public GnStateMsg? Cl;
        readonly List<(string Text, Vec3 Pos, bool Loud, float T)> _pings = new List<(string, Vec3, bool, float)>();
        string _flash = "";
        float _flashT;
        public int PingsGot, StartlesGot, FlashesGot;
        readonly List<GameObject> _wedges = new List<GameObject>();
        readonly Dictionary<int, InputFrame> _gnWritten = new Dictionary<int, InputFrame>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.GrandmasNap;
            n.Register<GnSeedMsg>(b);
            n.Register<GnStateMsg>((ushort)(b + 1));
            n.Register<GnPingMsg>((ushort)(b + 2));
            n.Register<GnSoundMsg>((ushort)(b + 3));
            n.Register<GnStartleMsg>((ushort)(b + 4));
            n.Register<GnFlashMsg>((ushort)(b + 5));
            _subs.Add(n.OnClient<GnSeedMsg>(m => { if (!Game.IsServer) BuildLevel(m.Seed); }));
            _subs.Add(n.OnClient<GnStateMsg>(m => Cl = m));
            _subs.Add(n.OnClient<GnPingMsg>(m => OnPing(m.Text, m.Pos, m.Loud)));
            _subs.Add(n.OnClient<GnSoundMsg>(m => { }));   // (the sound bank: TODO-L2)
            _subs.Add(n.OnClient<GnStartleMsg>(m => OnStartle(m.Yaw)));
            _subs.Add(n.OnClient<GnFlashMsg>(m => OnFlash(m.Text)));
        }

        void OnPing(string text, Vec3 pos, bool loud)
        {
            PingsGot += 1;
            _pings.Add((text, pos, loud, 0f));
            if (_pings.Count > 10)
                _pings.RemoveAt(0);
        }

        void OnStartle(float yaw)
        {
            StartlesGot += 1;
            if (Game is GameSession gs && gs.RigImpl != null)
                gs.RigImpl.Yaw = yaw;
        }

        void OnFlash(string t)
        {
            FlashesGot += 1;
            _flash = t;
            _flashT = 1.6f;
        }

        /// <summary>game.gd:594-600 _send_to: the host's own handler, or the peer's.</summary>
        void SendTo(int pid, string method, object[] args)
        {
            bool local = pid == 1;
            if (!local && !Game.Roster.Players.Has(pid))
                return;
            switch (method)
            {
                case "_c_ping":
                {
                    var m = new GnPingMsg { Text = (string)args[0], Pos = (Vec3)args[1], Loud = (bool)args[2], Room = (string)args[3] };
                    if (local) { if (!Game.Roster.Dedicated) OnPing(m.Text, m.Pos, m.Loud); }
                    else Game.Net.ToPeer(pid, m, Delivery.Reliable);
                    break;
                }
                case "_c_startle":
                {
                    float y = (float)GdVar.Float(args[0]);
                    if (local) { if (!Game.Roster.Dedicated) OnStartle(y); }
                    else Game.Net.ToPeer(pid, new GnStartleMsg { Yaw = y }, Delivery.Reliable);
                    break;
                }
                case "_c_flash":
                {
                    var t = (string)args[0];
                    if (local) { if (!Game.Roster.Dedicated) OnFlash(t); }
                    else Game.Net.ToPeer(pid, new GnFlashMsg { Text = t }, Delivery.Reliable);
                    break;
                }
            }
        }

        void SendSound(string ev, Vec3 pos, double size, double pitch) =>
            Game.Net.ToSome(p => p != 1, new GnSoundMsg { Ev = ev, Pos = pos, Size = (float)size, Pitch = (float)pitch }, Delivery.Unreliable);

        /// <summary>game.gd:1495-1507 _broadcast_state (the host keeps its own copy).</summary>
        void BroadcastState()
        {
            var d = new GnStateMsg { Cookies = S.CookiesN, Target = S.Target, Restless = S.Restless, J2 = S.Jar2 >= 0,
                Ph = Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done",
                El = (float)(RoundTime - RoundLeft) };
            foreach (var kv in S.It)
            {
                d.Its.Add(kv.Key);
                d.St.Add(Phase == RoundPhase.Play ? kv.Value.St : "deep");
                d.Yaw.Add((float)kv.Value.Yaw);
                d.Seat.Add(kv.Value.Seat);
                d.Tl.Add((float)(Phase == RoundPhase.Play ? kv.Value.T : R.DeepSleep + Rounds.PhaseT));
            }
            if (!Game.Roster.Dedicated)
                Cl = d;
            Game.Net.ToSome(p => p != 1, d, Delivery.UnreliableOrdered, 1);
        }

        int MyItIndex() => Cl == null ? -1 : Cl.Its.IndexOf(Game.Net.MyId);
        string ClSt(int i) => Cl != null && i >= 0 && i < Cl.St.Count ? Cl.St[i] : "deep";

        /// <summary>game.gd:2190-2229 prompt_for + drive_prompt_for (Grandma is seated).</summary>
        public override string PromptFor(IPlayer p)
        {
            if (Cl == null)
                return "";
            int i = Cl.Its.IndexOf(p.PeerId);
            if (i >= 0)
            {
                if (Cl.Ph == "countdown")
                    return i == 0 ? "GRANDMA" : "GRANDPA";
                double tl = i < Cl.Tl.Count ? Cl.Tl[i] : 0.0;
                return ClSt(i) switch
                {
                    "deep" => GdFormat.F("asleep %d s    {jump} snort", (long)Math.Ceiling(tl)),
                    "nap" => "{use} open eyes    {jump} fake snort    {slap} cane",
                    "stir" or "look" => "{use} close eyes    {slap} cane",
                    _ => GdFormat.F("dozing %d s    {slap} cane", (long)Math.Ceiling(tl)),
                };
            }
            if (Cl.Ph == "play")
                for (int k = 0; k < Cl.Its.Count; k++)
                    if (ClSt(k) == "stir" || ClSt(k) == "look" || ClSt(k) == "snort")
                        return "=FREEZE!";
            if ((p.NetFlags & 2) != 0 && R.RoomOf(p.Position) == "Bedroom")
                return "=GROUNDED";
            if ((p.NetFlags & 1) != 0)
            {
                if (Game.Entities.TryGetValue(p.NetFlags >> 8, out var c) && c is EntityBase ce && ce.Meta.Has("cookie"))
                    return "=to the FORT    {slap} throw    {use} eat";
                return "";
            }
            float Fl(Vec3 a, Vec3 b) => new System.Numerics.Vector2(a.X - b.X, a.Z - b.Z).Length();
            if (Fl(p.Position, R.Jar) <= R.JarR || (Cl.J2 && Fl(p.Position, R.Jar2Pos) <= R.JarR))
                return "=hold {grab} COOKIE";
            return "";
        }

        // ------------------------------------------------------------------ visuals (drawing peers)

        /// <summary>The sight wedge's length (the fan's extent along its axis), for gn_rules.</summary>
        public double WedgeLength => _wedges.Count > 0 && _wedges[0] != null ? _wedges[0].GetComponent<MeshFilter>().sharedMesh.bounds.size.z : 0.0;

        void Update()
        {
            if (Game == null || Cl == null || Game.Roster.Dedicated)
                return;
            float dt = Time.deltaTime;
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                var p = _pings[i];
                p.T += dt;
                if (p.T >= 2.5f) _pings.RemoveAt(i);
                else _pings[i] = p;
            }
            _flashT -= dt;
            for (int i = 0; i < Cl.Its.Count; i++)
                UpdateWedge(i);
            for (int i = Cl.Its.Count; i < _wedges.Count; i++)
                _wedges[i].SetActive(false);
        }

        /// <summary>game.gd:2108-2155 _update_wedge + _fan_mesh: the cone she sees, on the floor, bright when she looks.</summary>
        void UpdateWedge(int i)
        {
            while (_wedges.Count <= i)
            {
                var go = new GameObject("wedge" + _wedges.Count);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = FanMesh((float)R.SightRange, (float)R.ConeHalf);
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (sh != null)
                    go.AddComponent<MeshRenderer>().sharedMaterial = new Material(sh) { color = new Color(1f, 0.85f, 0.3f, 0.25f) };
                _wedges.Add(go);
            }
            var w = _wedges[i];
            string st = ClSt(i);
            w.SetActive(Cl!.Ph == "play" && (st == "stir" || st == "look"));
            var seat = Cl.Seat[i];
            w.transform.localPosition = new Vector3(seat.X, 0.03f, -seat.Z);
            w.transform.localRotation = Quaternion.Euler(0, -Cl.Yaw[i] * Mathf.Rad2Deg, 0);
        }

        /// <summary>A flat fan along Unity +z (Godot -z = her forward): len long, half degrees each side.</summary>
        static Mesh FanMesh(float len, float half)
        {
            const int seg = 16;
            var v = new Vector3[seg + 2];
            var t = new int[seg * 3];
            v[0] = Vector3.zero;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.Deg2Rad * (-half + 2f * half * k / seg);
                v[k + 1] = new Vector3(Mathf.Sin(a) * len, 0, Mathf.Cos(a) * len);
            }
            for (int k = 0; k < seg; k++)
            {
                t[k * 3] = 0; t[k * 3 + 1] = k + 1; t[k * 3 + 2] = k + 2;
            }
            var m = new Mesh { vertices = v, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        GUIStyle? _gTitle, _gPing, _gFlash;

        /// <summary>game.gd:2231-2287 Lids: her screen while her eyes are shut, with the pings around a ring.</summary>
        void OnGUI()
        {
            if (Cl == null || Game == null || Game.Roster.Dedicated)
                return;
            int me = MyItIndex();
            _gFlash ??= new GUIStyle(GUI.skin.label) { fontSize = 44, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1, 0.4f, 0.3f) } };
            if (me < 0 || Cl.Ph == "done")
                return;
            string st = ClSt(me);
            float tl = me < Cl.Tl.Count ? Cl.Tl[me] : 0f;
            float alpha = st == "look" ? 0f : st == "stir" ? Mathf.Clamp01(tl / (float)R.Stir) : 1f;
            float w = Screen.width, h = Screen.height;
            var c = new Vector2(w * 0.5f, h * 0.5f);
            if (alpha > 0.01f)
            {
                GUI.color = new Color(0.03f, 0.03f, 0.06f, alpha);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            float k = Mathf.Clamp01(alpha * 1.4f - 0.2f);
            if (k > 0.01f)
            {
                _gTitle ??= new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                _gPing ??= new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
                _gTitle.normal.textColor = new Color(0.75f, 0.8f, 1f, k);
                GUI.Label(new Rect(c.x - 200, c.y - 170, 400, 40), me == 0 ? "GRANDMA IS NAPPING" : "GRANDPA IS NAPPING", _gTitle);
                float myYaw = me < Cl.Yaw.Count ? Cl.Yaw[me] : 0f;
                var seat = me < Cl.Seat.Count ? Cl.Seat[me] : Vec3.Zero;
                foreach (var (text, pos, loud, t) in _pings)
                {
                    var to = pos - seat;
                    float rel = (float)GdMath.Wrapf(R.YawOf(to) - myYaw, -Math.PI, Math.PI);
                    var v = new Vector2(-Mathf.Sin(rel), -Mathf.Cos(rel));
                    float a = Mathf.Clamp01(1f - t / 2.5f) * k;
                    _gPing.fontSize = loud ? 24 : 18;
                    _gPing.normal.textColor = loud ? new Color(1, 0.35f, 0.25f, a) : new Color(0.85f, 0.9f, 1f, a);
                    var tp = c + new Vector2(v.x, v.y) * 150f;
                    GUI.Label(new Rect(tp.x - 130, tp.y - 14, 260, 28), "▲ " + text, _gPing);
                }
            }
            if (_flashT > 0f && _flash != "")
                GUI.Label(new Rect(c.x - 300, c.y + 150, 600, 50), _flash, _gFlash);
        }

        void VisualsDispose()
        {
            foreach (var wdg in _wedges)
                if (wdg != null) Destroy(wdg);
            _wedges.Clear();
        }
    }
}
