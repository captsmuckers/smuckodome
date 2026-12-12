using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using Vec3 = System.Numerics.Vector3;
using Pk = SmuckoDome.Core.Casino.PokerTable;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// poker.gd:185-200, 274-299, 338-355, 1309-1425 (the felt's chips, every drawing peer): each place's bet as a pile in
    /// front of it with its number over it, the pot's pile in the middle (past the board from my place) with "POT 1,250",
    /// the dealer button ("D") sliding round, the pot sliding to the winners at a showdown, and the table's name and stakes
    /// in neon on the wall.
    /// </summary>
    public sealed partial class HoldemTable
    {
        /// <summary>poker.gd:1309 CHIP_COLS: [value, colour], biggest first.</summary>
        static readonly (long V, Color C)[] ChipCols =
        {
            (500, new Color(0.55f, 0.25f, 0.75f)), (100, new Color(0.12f, 0.12f, 0.13f)), (25, new Color(0.15f, 0.55f, 0.25f)),
            (5, new Color(0.85f, 0.15f, 0.15f)), (1, new Color(0.95f, 0.95f, 0.92f)),
        };
        static readonly Dictionary<long, Material> _chipMats = new Dictionary<long, Material>();
        static Mesh? _chipMesh;

        readonly List<(Transform Pile, WText? Label, long Shown)> _betViews = new List<(Transform, WText?, long)>();
        Transform? _potPile, _btnDisc;
        WText? _potT;
        long _potShown = -1, _pushedHand = -1;
        Vector3 _btnFrom, _btnTo;
        double _btnT = -1;
        readonly List<(Transform P, Vector3 From, Vector3 To, double T)> _pushes = new List<(Transform, Vector3, Vector3, double)>();

        /// <summary>poker.gd:185-200 pot_pos / bet_pos / button_pos (world, Godot space).</summary>
        public static Vec3 PotPos(int v)
        {
            var f = v >= 0 ? -OutOf(v) : new Vec3(-1, 0, 0);
            return L.At(PkAt) + f * 0.3f + new Vec3(0, Top, 0);
        }

        public static Vec3 BetPos(int i)
        {
            var o = OutOf(i);
            return L.At(PkAt + Rim(i, -0.62f)) + new Vec3(o.Z, 0, -o.X) * 0.16f + new Vec3(0, Top, 0);
        }

        public static Vec3 ButtonPos(int i)
        {
            var o = OutOf(i);
            return L.At(PkAt + Rim(i, -0.52f)) - new Vec3(o.Z, 0, -o.X) * 0.24f + new Vec3(0, Top + 0.012f, 0);
        }

        Transform Node(string name, Vec3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(Root, false);
            t.localPosition = GdSpace.ToUnity(at);
            return t;
        }

        /// <summary>poker.gd:274-299 + 338-355 (the drawn half of build).</summary>
        void BuildChips()
        {
            for (int i = 0; i < Pk.Seats; i++)
            {
                var bl = Bld.LabelText(Root, "", BetPos(i) + new Vec3(0, 0.16f, 0), 26, new Rgba(1, 0.95f, 0.75f), true, 0.0032, 8);
                _betViews.Add((Node("bet " + i, BetPos(i)), bl, -1));
            }
            // the dealer button: a white disc with a D lying on it
            _btnDisc = Node("dealer button", Vec3.Zero);
            Bld.Cyl(_btnDisc, 0.065, 0.022, Vec3.Zero, new Rgba(0.97f, 0.96f, 0.9f), default, false);
            var d = Bld.LabelText(_btnDisc, "D", new Vec3(0, 0.0125f, 0), 64, new Rgba(0.1f, 0.08f, 0.06f), false, 0.075 / 64.0, 0, null, 0.0, false);
            if (d != null)
                d.transform.localRotation = WText.Facing(Vector3.up, Vector3.forward);   // (Basis(x, -z, y): lying face up)
            _btnDisc.gameObject.SetActive(false);
            _potPile = Node("pot", PotPos(-1));
            _potT = Bld.LabelText(Root, "", PotPos(-1) + new Vec3(0, 0.22f, 0), 30, new Rgba(1, 0.92f, 0.55f), true, 0.0036, 10);
            // the name and the stakes in neon on the wall
            CasinoRoom.Neon(Root, "POKER", L.At(new Vec3(-14.82f, 2.45f, PkAt.Z)), 80, new Rgba(0.35f, 1.0f, 0.5f), 90f);
            CasinoRoom.Neon(Root, GdFormat.F("NO-LIMIT HOLD'EM  ·  %d / %d", Pk.Sb, Pk.Bb), L.At(new Vec3(-14.82f, 1.95f, PkAt.Z)), 34, new Rgba(1.0f, 0.85f, 0.4f), 90f);
        }

        /// <summary>poker.gd:1314-1345 _pile: amount as stacks of chips by colour (up to 14 a stack, 3 stacks a row).</summary>
        static void Pile(Transform parent, long amount)
        {
            for (int k = parent.childCount - 1; k >= 0; k--)
                UnityEngine.Object.Destroy(parent.GetChild(k).gameObject);
            if (amount <= 0)
                return;
            if (_chipMesh == null)
            {
                var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
                _chipMesh = g.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(g);
            }
            long left = amount;
            int col = 0;
            foreach (var (v, c) in ChipCols)
            {
                long n = Math.Min(left / v, 14);
                if (n <= 0)
                    continue;
                left -= n * v;
                if (!_chipMats.TryGetValue(v, out var m) || m == null)
                {
                    m = SmuckoDome.Game.World.Mats.Lit(c, "chip");
                    m.SetFloat("_Smoothness", 0.5f);
                    _chipMats[v] = m;
                }
                var cx = new Vec3((col % 3) * 0.058f - 0.058f, 0, (col / 3) * 0.058f);
                for (int k = 0; k < n; k++)
                {
                    var go = new GameObject("chip");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = GdSpace.ToUnity(cx + new Vec3(0, 0.004f + k * 0.0085f, 0));
                    go.transform.localScale = new Vector3(0.052f, 0.004f, 0.052f);   // (r 0.026, h 0.008: the primitive is 2 m tall)
                    go.AddComponent<MeshFilter>().sharedMesh = _chipMesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = m;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                col++;
            }
        }

        /// <summary>poker.gd:1348-1400 _sync_chips (the plaque is DrawPlaque): bets, the pot, the dealer button.</summary>
        void SyncChips(double dt)
        {
            if (_potPile == null || _btnDisc == null)
                return;
            string ph = Ph;
            int v = MyPlace();
            long bets = 0;
            for (int i = 0; i < _betViews.Count; i++)
            {
                long bet = N(Row(i)[3]);
                bets += bet;
                var (pile, lbl, shown) = _betViews[i];
                if (shown != bet)
                {
                    Pile(pile, bet);
                    _betViews[i] = (pile, lbl, bet);
                }
                if (lbl != null)
                    lbl.Text = bet > 0 ? ChipsRules.Fmt(bet) : "";
            }
            long pot = N(Cs.Get("pot", 0L));
            long middle = pot - bets;
            _potPile.localPosition = GdSpace.ToUnity(PotPos(v));
            if (_potT != null)
                _potT.transform.localPosition = GdSpace.ToUnity(PotPos(v) + new Vec3(0, 0.22f, 0));
            var r = Cs.Get("r", null) as GdDict<string, object?>;
            if (ph == "show" && r != null && r.Count > 0)
            {
                long h = N(Cs.Get("h", 0L));
                if (_pushedHand != h)
                {
                    _pushedHand = h;
                    PushTo(r.Get("won", null) as System.Collections.IList, v);
                }
                if (_potT != null)
                    _potT.Text = "";
            }
            else
            {
                if (_potShown != middle)
                {
                    _potShown = middle;
                    Pile(_potPile, middle);
                }
                if (_potT != null)
                    _potT.Text = pot > 0 ? "POT " + ChipsRules.Fmt(pot) : "";
            }
            int d = (int)N(Cs.Get("d", -1L));
            _btnDisc.gameObject.SetActive(d >= 0);
            if (d >= 0)
            {
                var to = GdSpace.ToUnity(ButtonPos(d));
                if (_btnT < 0 && Vector3.Distance(_btnDisc.localPosition, to) > 0.01f)
                {
                    if (_btnDisc.localPosition == GdSpace.ToUnity(Vec3.Zero))
                        _btnDisc.localPosition = to;
                    else
                    {
                        _btnFrom = _btnDisc.localPosition;
                        _btnTo = to;
                        _btnT = 0;
                    }
                }
            }
            if (_btnT >= 0)   // (0.6 s, cubic in-out)
            {
                _btnT += dt;
                float u = (float)Math.Min(1.0, _btnT / 0.6);
                float e = u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) / 2f;
                _btnDisc.localPosition = Vector3.LerpUnclamped(_btnFrom, _btnTo, e);
                if (u >= 1f)
                    _btnT = -1;
            }
            for (int k = _pushes.Count - 1; k >= 0; k--)   // (wait 0.9 s, slide 0.8 s cubic in-out, wait 1.2 s, gone)
            {
                var (p, from, to, t) = _pushes[k];
                t += dt;
                float u = Mathf.Clamp01((float)((t - 0.9) / 0.8));
                float e = u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) / 2f;
                if (p != null)
                    p.localPosition = Vector3.LerpUnclamped(from, to, e);
                if (t > 2.9 || p == null)
                {
                    if (p != null)
                        UnityEngine.Object.Destroy(p.gameObject);
                    _pushes.RemoveAt(k);
                }
                else
                    _pushes[k] = (p, from, to, t);
            }
        }

        /// <summary>poker.gd:1404-1425 _push_to: the pot's chips slide to each winner's place.</summary>
        void PushTo(System.Collections.IList? won, int v)
        {
            if (_potPile == null)
                return;
            Pile(_potPile, 0);
            _potShown = -1;
            if (won == null || won.Count == 0)
                return;
            foreach (var w in won)
            {
                if (!(w is System.Collections.IList e) || e.Count < 2)
                    continue;
                int i = (int)N(e[0]);
                long amount = N(Cs.Get("pot", 0L));
                if (amount <= 0)
                    amount = Math.Max(N(e[1]), 1) * 2;
                var p = Node("pot to " + i, PotPos(v));
                Pile(p, amount / Math.Max(1, won.Count));
                _pushes.Add((p, p.localPosition, GdSpace.ToUnity(L.At(PkAt + Rim(i, 0.05f)) + new Vec3(0, Top + 0.02f, 0)), 0.0));
            }
            if (!Casino.Game.Roster.Dedicated)
                SmuckoDome.Game.Audio.AudioSystem.At("slot_coins", L.At(PkAt + new Vec3(0, 1, 0)), 0.6, 1.1);
        }
    }
}
