using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.PropHunt.PhRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.PropHunt
{
    // MessageIds.PropHunt block: 841 state, 842 tell, 843 sound, 844 sfx, 845 puff.

    /// <summary>game.gd:1250-1260 _broadcast_state -> _c_state (10 Hz, unreliable ordered; carries the plan "hp").</summary>
    public sealed class PhStateMsg : INetMessage
    {
        public List<int> Its = new List<int>(), F = new List<int>(), Lk = new List<int>(), Hp = new List<int>();
        public GdDict<int, int> D = new GdDict<int, int>(), Tt = new GdDict<int, int>();
        public float Hl;
        public bool Hide;
        public string Ph = "";
        public int N;

        static void Ints(NetWriter w, List<int> l) { w.VarInt(l.Count); foreach (int x in l) w.VarInt(x); }
        static List<int> Ints(NetReader r) { var l = new List<int>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) l.Add((int)r.VarInt()); return l; }
        static void Map(NetWriter w, GdDict<int, int> d) { w.VarInt(d.Count); foreach (var kv in d) { w.VarInt(kv.Key); w.VarInt(kv.Value); } }
        static GdDict<int, int> Map(NetReader r) { var d = new GdDict<int, int>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) { int k = (int)r.VarInt(); d[k] = (int)r.VarInt(); } return d; }

        public void Write(NetWriter w) { Ints(w, Its); Ints(w, F); Map(w, D); Ints(w, Lk); Map(w, Tt); w.Float(Hl); w.Bool(Hide); w.String(Ph); w.VarInt(N); Ints(w, Hp); }
        public void Read(NetReader r) { Its = Ints(r); F = Ints(r); D = Map(r); Lk = Ints(r); Tt = Map(r); Hl = r.Float(); Hide = r.Bool(); Ph = r.String(); N = (int)r.VarInt(); Hp = Ints(r); }
    }

    /// <summary>game.gd:1280 _c_tell: a line on one player's screen.</summary>
    public sealed class PhTellMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>game.gd:1293 _c_sound(event, pos, size, pitch): a stock sound event (the bank is TODO-L2).</summary>
    public sealed class PhSoundMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 Pos;
        public float Size, Pitch;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Size); w.Float(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Size = r.Float(); Pitch = r.Float(); }
    }

    /// <summary>game.gd:1300 _c_sfx(name, pos, pitch): one of the mode's .ogg files (taunts, buzz, ding, scrape; TODO-L2).</summary>
    public sealed class PhSfxMsg : INetMessage
    {
        public string Name = "";
        public Vec3 Pos;
        public float Pitch;
        public void Write(NetWriter w) { w.String(Name); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Pitch); }
        public void Read(NetReader r) { Name = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Pitch = r.Float(); }
    }

    /// <summary>game.gd:1327 _c_puff(pos, kind): poof / dust / tag / note.</summary>
    public sealed class PhPuffMsg : INetMessage
    {
        public Vec3 Pos;
        public string Kind = "";
        public void Write(NetWriter w) { w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.String(Kind); }
        public void Read(NetReader r) { Pos = new Vec3(r.Float(), r.Float(), r.Float()); Kind = r.String(); }
    }

    /// <summary>
    /// game.gd:1250-1410, 1411-1649 (cards P4-PH-10 / first cut of PH-11): sending (_fx_all, _tell, _broadcast_state), the
    /// client state (the round's house from "hp"), the prompt, and the visuals: a disguised player's own look is hidden and
    /// a box of the thing's size stands in ("Disguise", game.gd:1497 _update_looks / 1574 make_look); the hunter's blind
    /// screen while props hide (IMGUI, game.gd:1439). TODO-L2: view cones, name-tag hiding, the marker, puffs, sounds.
    /// </summary>
    public sealed partial class PropHuntMode
    {
        public PhStateMsg? Cl;
        public int TellsGot, SfxGot, PuffsGot, SoundsGot;
        public string LastTell = "";
        /// <summary>Lab view of the client looks: pid -> (own look hidden, the disguise built, its kind).</summary>
        public readonly GdDict<int, (bool Hidden, bool Built, int Kind)> LookState = new GdDict<int, (bool, bool, int)>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.PropHunt;
            n.Register<PhStateMsg>((ushort)(b + 1));
            n.Register<PhTellMsg>((ushort)(b + 2));
            n.Register<PhSoundMsg>((ushort)(b + 3));
            n.Register<PhSfxMsg>((ushort)(b + 4));
            n.Register<PhPuffMsg>((ushort)(b + 5));
            _subs.Add(n.OnClient<PhStateMsg>(OnState));
            _subs.Add(n.OnClient<PhTellMsg>(m => OnTell(m.Text)));
            _subs.Add(n.OnClient<PhSoundMsg>(m => SoundsGot += 1));   // (the sound bank: TODO-L2)
            _subs.Add(n.OnClient<PhSfxMsg>(m => SfxGot += 1));
            _subs.Add(n.OnClient<PhPuffMsg>(m => PuffsGot += 1));     // (Fx emitters: TODO-L2)
        }

        void OnState(PhStateMsg d)
        {
            Cl = d;
            if (!Game.IsServer)
                BuildDressing(d.Hp);   // this round's house (late joiners too: it's in every packet)
            UpdateLooks();
        }

        void OnTell(string text)
        {
            TellsGot += 1;
            LastTell = text;
            Game.Announce(text, false);
        }

        /// <summary>game.gd:1271-1277 _tell: the host's own screen, or the peer's.</summary>
        void Tell(int pid, string text)
        {
            if (pid == 1)
            {
                if (!Game.Roster.Dedicated) OnTell(text);
            }
            else if (Game.Roster.Players.Has(pid))
                Game.Net.ToPeer(pid, new PhTellMsg { Text = text }, Delivery.Reliable);
        }

        /// <summary>The rules' Fx calls: _c_sound, _c_sfx, _c_puff to everyone (game.gd:519 _fx_all; the host plays its own).</summary>
        void Fx(SmuckoDome.Core.Modes.PropHunt.PhCall c)
        {
            var a = c.Args ?? Array.Empty<object>();
            bool local = !Game.Roster.Dedicated;
            switch (c.Text)
            {
                case "_c_sound":
                    if (local) SoundsGot += 1;
                    Game.Net.ToSome(p => p != 1, new PhSoundMsg { Ev = (string)a[0], Pos = (Vec3)a[1], Size = (float)GdVar.Float(a[2]), Pitch = (float)GdVar.Float(a[3]) }, Delivery.Unreliable);
                    break;
                case "_c_sfx":
                    if (local) SfxGot += 1;
                    Game.Net.ToSome(p => p != 1, new PhSfxMsg { Name = (string)a[0], Pos = (Vec3)a[1], Pitch = (float)GdVar.Float(a[2]) }, Delivery.Unreliable);
                    break;
                case "_c_puff":
                    if (local) PuffsGot += 1;
                    Game.Net.ToSome(p => p != 1, new PhPuffMsg { Pos = (Vec3)a[0], Kind = (string)a[1] }, Delivery.Unreliable);
                    break;
            }
        }

        /// <summary>game.gd:1250-1260 _broadcast_state (the host keeps its own copy).</summary>
        public void BroadcastState()
        {
            double hl = 0.0;
            if (Phase == RoundPhase.Countdown)
                hl = S.Headstart + Rounds.PhaseT;
            else if (Phase == RoundPhase.Play && !S.Released)
                hl = S.Headstart - S.PlayT;
            var d = new PhStateMsg
            {
                Its = new List<int>(Rounds.Its), F = new List<int>(S.Found), Hl = (float)GdMath.Snapped(hl, 0.1), Hide = R.Hiding(S), Ph = PhaseName(),
                N = Rounds.RoundN, Hp = new List<int>(Plan),
            };
            foreach (var kv in S.Disg) d.D[kv.Key] = kv.Value;
            foreach (var kv in S.Locked) d.Lk.Add(kv.Key);
            foreach (var kv in S.TauntT) d.Tt[kv.Key] = (int)Math.Ceiling(kv.Value);
            if (!Game.Roster.Dedicated)
                OnState(d);
            Game.Net.ToSome(p => p != 1, d, Delivery.UnreliableOrdered, 1);
        }

        int MyId() => Game.Net.MyId;
        bool ClHunter(int pid) => Cl != null && (Cl.Its.Contains(pid) || Cl.F.Contains(pid));
        public int ClKind(int pid) => Cl != null && Cl.D.TryGetValue(pid, out var k) ? k : -1;

        /// <summary>game.gd:1497-1520 _update_looks: a disguised player's own look is hidden and the thing's box stands in.</summary>
        void UpdateLooks()
        {
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                int k = ClKind(kv.Key);
                var t = pb.transform;
                var old = t.Find("Disguise");
                int was = LookState.TryGetValue(kv.Key, out var lk) ? lk.Kind : -1;
                if (k == was && (k < 0 || old != null))
                    continue;
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                    Destroy(old.gameObject);
                }
                for (int i = 0; i < t.childCount; i++)
                {
                    var ch = t.GetChild(i);
                    if (SmuckoDome.Game.Entities.Looks.IsBodyLook(ch))
                        ch.gameObject.SetActive(k < 0);
                }
                bool built = false;
                if (k >= 0)
                {
                    var size = R.Kinds[k].Size;
                    var g = new GameObject("Disguise");
                    g.transform.SetParent(t, false);
                    g.transform.localPosition = new Vector3(0, (float)(-0.85 + size.Y * 0.5), 0);
                    var c = Rgba.FromHsv(k * 0.137 % 1.0, 0.25, 0.8);
                    if (EvidenceProps.Make(k, g.transform, Vector3.zero) == null)
                        SmuckoDome.Game.Entities.Looks.Part(g.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(size.X, size.Y, size.Z), c);
                    built = true;
                }
                LookState[kv.Key] = (k >= 0, built, k);
            }
        }

        /// <summary>game.gd:1366-1410 prompt_for: every answer starts with "=" (player.gd's own grab prompt never shows).</summary>
        public override string PromptFor(IPlayer p)
        {
            if (Cl == null)
                return "=";
            int pid = p.PeerId;
            if (Cl.Its.Count == 0 || Cl.Ph == "post" || Cl.Ph == "done")
                return "=";
            int hl = (int)Math.Ceiling(Cl.Hl);
            bool hidingNow = Cl.Hide;
            var pb = p as PlayerBody;
            if (ClHunter(pid))
            {
                if (Cl.Its.Contains(pid) && hidingNow)
                    return "";   // (the blackout's own COUNTING number says it)
                var c = pb?.GrabTarget ?? pb?.GrabCand;
                if (c is PlayerBody cp)
                {
                    int ck = ClKind(cp.PeerId);
                    return ck < 0 ? "={grab} tag " + cp.PName : "={grab} check " + R.Kinds[ck].Label.ToUpperInvariant();
                }
                if (c != null)
                {
                    int ck = KindOf(c);
                    return ck >= 0 ? "={grab} check " + R.Kinds[ck].Label.ToUpperInvariant() : "={grab} ball";
                }
                return "=";
            }
            int k = ClKind(pid);
            int tt = Cl.Tt.TryGetValue(pid, out var tv) ? tv : -1;
            string taunt = tt >= 0 && !hidingNow ? GdFormat.F("    taunt %d s", (long)tt) : "";
            string change = "";
            if ((Cl.Ph == "countdown" || Cl.Ph == "play") && pb != null)
            {
                var aim = pb.Aim.Length() > 0.1f ? pb.Aim : pb.Facing;
                int ck = ClientUseKind(pb.Position, aim);
                if (ck >= 0 && ck != k)
                    change = "{use} become " + R.Kinds[ck].Label.ToUpperInvariant() + "    ";
            }
            if (k < 0)
            {
                if (change != "")
                    return "=" + change + (hidingNow ? GdFormat.F("%d s", (long)hl) : "");
                return "=HIDE" + (hidingNow ? GdFormat.F("    %d s", (long)hl) : "");
            }
            if (Cl.Lk.Contains(pid))
                return "={grab} unlock    " + change + "{slap} taunt" + taunt;
            return "={grab} lock    " + change + "{slap} taunt" + taunt;
        }

        /// <summary>use_target on a client: the scenery it knows (spawn data "kind").</summary>
        int ClientUseKind(Vec3 pos, Vec3 aim)
        {
            var ents = new List<SmuckoDome.Core.Modes.PropHunt.PhEnt>();
            foreach (var e in Game.Entities.Values())
            {
                int k = KindOf(e);
                if (k >= 0 && e is EntityBase eb && eb.Valid)
                    ents.Add(new SmuckoDome.Core.Modes.PropHunt.PhEnt { Eid = eb.Eid, Kind = k, Pos = eb.Position });
            }
            var t = R.UseTarget(ents, pos, aim);
            return t == null ? -1 : t.Kind;
        }

        /// <summary>game.gd:1439-1468 _update_blind: the hunter sees nothing while the props hide (a dark screen with the
        /// count).</summary>
        void OnGUI()
        {
            if (Cl == null || !Cl.Hide || !Cl.Its.Contains(MyId()) || Game.Roster.Dedicated)
                return;
            var r = new Rect(0, 0, Screen.width, Screen.height);
            var old = GUI.color;
            GUI.color = new Color(0.02f, 0.02f, 0.04f, 0.97f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 48 };
            GUI.Label(r, GdFormat.F("COUNTING...  %d", (long)Math.Ceiling(Cl.Hl)), st);
            GUI.color = old;
        }
    }
}
