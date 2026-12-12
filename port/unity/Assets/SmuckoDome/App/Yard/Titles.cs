using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// P4-YARD-16, the yard's earned headwear (scripts/lobby/titles.gd:60-235): the Hall of Fame leader wears a gold CROWN
    /// with a gold CHAMPION title, last place (fewest points among those who have played) a DUNCE CAP with a big red LOSER
    /// title. Both follow the party ledger live (Roster.Party), aren't shop items and can't be taken off: while one is
    /// on, the shop hat hides, and a new look / outfit gets it straight back (the hat is rebuilt whenever it's gone).
    /// Server: picks the two every half second (Core <see cref="SmuckoDome.Core.Yard.Titles.Pick"/>), announces a new
    /// champion / loser, and sends them to every client (and again every 3 s for late joiners). Every drawing peer: puts
    /// the hats and titles on whoever the server named.
    /// </summary>
    public sealed class Titles : YardPart
    {
        public static readonly Color Gold = new Color(1.0f, 0.8f, 0.2f);
        public static readonly Color LoserRed = new Color(1.0f, 0.18f, 0.15f);

        /// <summary>titles.gd:16-17: peer ids (0 = nobody), the server's pick on every peer.</summary>
        public int Champ, Loser;
        double _pickT, _resendT;
        readonly List<System.IDisposable> _subs = new List<System.IDisposable>();
        readonly YardTitlesMsg _out = new YardTitlesMsg();

        public Titles(LobbyMode mode, YardWorld w) : base(mode, w) { }

        public override void Build()
        {
            var n = Mode.Game.Net;
            n.Register<YardTitlesMsg>((ushort)(MessageIds.Lobby + 5));
            _subs.Add(n.OnClient<YardTitlesMsg>(m => { Champ = m.Champ; Loser = m.Loser; }));   // (titles.gd:104-107 _c_titles)
        }

        public override void Dispose()
        {
            foreach (var s in _subs)
                s.Dispose();
            _subs.Clear();
        }

        // ------------------------------------------------------------------ server

        /// <summary>titles.gd:62-101 tick.</summary>
        public override void Tick(double dt)
        {
            _pickT -= dt;
            _resendT -= dt;
            if (_pickT > 0.0)
                return;
            _pickT = 0.5;
            var g = Mode.Game;
            if (!(g.Roster is Roster ro))
                return;
            var ids = ro.Players.Keys();
            GdSort.Custom(ids, (a, b) => ro.SeqOf(a) < ro.SeqOf(b));
            var pids = new List<int>();
            var names = new GdDict<int, string>();
            foreach (int pid in ids)
                if (g.PlayersByPeer.ContainsKey(pid))
                {
                    pids.Add(pid);
                    names[pid] = ro.Players[pid].Name;
                }
            var (c, l) = SmuckoDome.Core.Yard.Titles.Pick(pids, names, ro.Party.Ledger, ro.Party.PlayedGames);
            if (c != Champ || l != Loser || _resendT <= 0.0)
            {
                if (c != Champ && c != 0 && Champ != 0)
                    g.Announce(names[c] + " takes the CROWN!");
                if (l != Loser && l != 0 && Loser != 0)
                    g.Announce(names[l] + " gets the DUNCE CAP");
                _resendT = 3.0;   // now and then for late joiners
                Champ = c;
                Loser = l;
                _out.Champ = c;
                _out.Loser = l;
                g.Net.ToSome(pid => pid != 1, _out, Delivery.Reliable);
            }
        }

        // ------------------------------------------------------------------ every drawing peer

        /// <summary>titles.gd:112-117 kind_of: "crown", "dunce" or "".</summary>
        public string KindOf(int pid)
        {
            if (pid != 0 && pid == Champ)
                return "crown";
            if (pid != 0 && pid == Loser)
                return "dunce";
            return "";
        }

        /// <summary>What player pid wears on this peer ("crown" / "dunce" / ""; "?" = no body here). Labs.</summary>
        public string Worn(int pid)
        {
            if (!Mode.Game.PlayersByPeer.TryGetValue(pid, out var p) || !(p is PlayerBody pb) || pb == null)
                return "?";
            var e = pb.GetComponent<EarnedHat>();
            return e != null ? e.Kind : "";
        }

        /// <summary>The title over player pid on this peer ("CHAMPION" / "LOSER" / ""). Labs.</summary>
        public string TitleOf(int pid)
            => Mode.Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb != null && pb.GetComponent<EarnedHat>() is EarnedHat e ? e.TitleText : "";

        /// <summary>titles.gd:120-125 _process: everyone in their earned hat (or none).</summary>
        public void Frame()
        {
            foreach (var kv in Mode.Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb != null && pb.Valid)
                    Wear(pb, KindOf(kv.Key));
        }

        /// <summary>titles.gd:129-175 _wear: keep player p in the earned hat `kind` ("" = none), its title over the name tag,
        /// and the shop hat hidden while it's on.</summary>
        void Wear(PlayerBody p, string kind)
        {
            var e = p.GetComponent<EarnedHat>();
            if (e == null)
            {
                if (kind == "")
                    return;
                e = p.gameObject.AddComponent<EarnedHat>();
            }
            e.Set(p, kind, Mode.transform);
        }
    }

    /// <summary>titles.gd's per-body state (the "earned" metas): the kind, the hat on the head bone (or on top of a capsule
    /// person), and the title, kept over the body every frame.</summary>
    public sealed class EarnedHat : MonoBehaviour
    {
        public string Kind = "";
        public string TitleText = "";
        GameObject? _hat;
        WorldText? _title;
        PlayerBody? _body;
        bool _hidCap;

        public void Set(PlayerBody p, string kind, Transform titleParent)
        {
            _body = p;
            bool lost = Kind != "" && Build.Draws && _hat == null;   // (a new look / outfit took it off: put it straight back)
            if (Kind != kind || lost)
            {
                Kind = kind;
                Clear();
                TitleText = kind == "" ? "" : kind == "crown" ? "CHAMPION" : "LOSER";
                if (kind != "" && Build.Draws)
                {
                    var hat = MakeHat(kind);
                    var anchor = p.Rig != null ? Wear.Mount(p.Rig, "head", "earned_att") : null;
                    if (anchor != null)
                    {
                        hat.transform.SetParent(anchor.transform, false);
                        _hat = anchor.gameObject;   // (the anchor goes with the hat)
                    }
                    else
                    {
                        hat.transform.SetParent(p.transform, false);   // no rigged body (capsule people): on top of the head
                        hat.transform.localPosition = new Vector3(0, 0.82f, 0);
                        _hat = hat;
                    }
                    bool crown = kind == "crown";
                    _title = WorldText.Make(titleParent, TitleText, Vector3.zero, crown ? 56 : 84, crown ? Titles.Gold : Titles.LoserRed, true, 0.0009, 16,
                        crown ? new Color(0.25f, 0.12f, 0.0f) : new Color(0.2f, 0, 0), "EarnedTitle");
                    _title.FixedSize = true;
                }
            }
            // The shop hat comes off while an earned one is on (it would poke through), and back on after.
            bool hide = Kind != "";
            if (hide || _hidCap)
            {
                foreach (var a in p.GetComponentsInChildren<WearAnchor>(true))
                    if (a.name == "wear_att_head")
                        a.gameObject.SetActive(!hide);
                _hidCap = hide;
            }
        }

        void Clear()
        {
            if (_hat != null)
                Destroy(_hat);
            if (_title != null)
                Destroy(_title.gameObject);
            _hat = null;
            _title = null;
        }

        void OnDestroy() => Clear();

        void LateUpdate()
        {
            if (_title == null || _body == null)
                return;
            // drawn position + 1.35 m, then offset (pixels, fixed size) up the screen: just above the name tag
            var cam = UnityEngine.Camera.main;
            var at = _body.transform.position + Vector3.up * 1.35f;
            if (cam != null)
            {
                float depth = Mathf.Max(0.05f, Vector3.Dot(at - cam.transform.position, cam.transform.forward));
                at += cam.transform.up * ((Kind == "crown" ? 52f : 64f) * 0.0009f * depth);
            }
            _title.transform.position = at;
        }

        /// <summary>titles.gd:178-225 _make_hat (Godot metres; the anchor's front is +Z).</summary>
        static GameObject MakeHat(string kind)
        {
            var root = new GameObject("EarnedHat_" + kind);
            if (kind == "crown")
            {
                var gold = Mats.Glowing(Titles.Gold, Titles.Gold * 0.25f, "crown_gold");
                gold.SetFloat("_Metallic", 0.85f);
                gold.SetFloat("_Smoothness", 0.7f);
                gold.SetFloat("_Cull", 0f);   // cull_mode DISABLED (the band is open)
                Cone(root.transform, 0.185, 0.2, 0.13, new Vector3(0, 0.4f, 0), gold);
                var gem = Mats.Glowing(new Color(0.9f, 0.1f, 0.2f), new Color(0.6f, 0.05f, 0.1f), "crown_gem");
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.PI * 2f * i / 5f;
                    var at = new Vector3(Mathf.Sin(a) * 0.17f, 0.53f, Mathf.Cos(a) * 0.17f);
                    Cone(root.transform, 0.06, 0.0, 0.15, at, gold);
                    Ball(root.transform, 0.022f, at + new Vector3(0, 0.08f, 0), gold);
                    float b = a + Mathf.PI * 2f / 10f;
                    Ball(root.transform, 0.03f, new Vector3(Mathf.Sin(b) * 0.2f, 0.4f, Mathf.Cos(b) * 0.2f), gem);
                }
            }
            else
            {
                var paper = Mats.Lit(new Color(0.97f, 0.95f, 0.88f), "dunce_paper");
                paper.SetFloat("_Smoothness", 0.1f);
                paper.SetFloat("_Cull", 0f);
                var c = Cone(root.transform, 0.17, 0.0, 0.62, new Vector3(0, 0.6f, 0), paper);
                c.transform.localRotation = Quaternion.Euler(-8f, 0, 0);   // a little floppy
                // the "D" on the front of the cone (front = +Z here; Label3D reads from its +Z, WorldText from -Z: turned)
                var d = WorldText.Make(c.transform, "D", new Vector3(0, -0.1f, 0.118f), 120, new Color(0.12f, 0.1f, 0.25f), false, 0.0016, 0);
                d.transform.localRotation = Quaternion.Euler(-15f, 180f, 0);
            }
            return root;
        }

        /// <summary>A CylinderMesh (centred on `at`, uncapped sides) in material m.</summary>
        static GameObject Cone(Transform parent, double rBottom, double rTop, double h, Vector3 at, Material m)
        {
            var g = MeshBuild.Cone(parent, rBottom, rTop, h, new Vec3(0, (float)(-h * 0.5), 0), new SmuckoDome.Core.Gd.Rgba(1, 1, 1)) ?? new GameObject("cone");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            var r = g.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return g;
        }

        static void Ball(Transform parent, float radius, Vector3 at, Material m)
        {
            var g = Mats.Prim(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = Vector3.one * radius * 2f;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>titles.gd _c_titles(champ, loser) (MessageIds.Lobby + 5, reliable).</summary>
    public sealed class YardTitlesMsg : INetMessage
    {
        public int Champ, Loser;
        public void Write(NetWriter w) { w.VarInt(Champ); w.VarInt(Loser); }
        public void Read(NetReader r) { Champ = (int)r.VarInt(); Loser = (int)r.VarInt(); }
    }
}
