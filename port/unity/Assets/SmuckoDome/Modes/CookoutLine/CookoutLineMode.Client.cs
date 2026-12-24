using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// game.gd:1387-1435 the client side (card P4-CL-11): prompt_for from the bodies' net flags and the props' data, and
    /// each crew's rail shows its open orders as pictures of the finished dish (DinerLooks.Ticket), from the board prop's
    /// "orders" data on every drawing peer.
    /// </summary>
    public sealed partial class CookoutLineMode
    {
        static string DataKind(IEntity? e) => e is PropBody pb && pb.Data.TryGetValue("kind", out var k) && k is string s ? s : "";

        /// <summary>game.gd:1387 _st_of: a puppet's state rides in its net flags.</summary>
        static int StOf(IEntity e) => e.Puppet ? e.NetFlags >> 8 : (e is PropBody pb ? pb.State : 0);

        public override string PromptFor(IPlayer p)
        {
            int fl = p.NetFlags;
            Game.Entities.TryGetValue(fl >> 8, out var e);
            if (e != null && !e.Valid)
                e = null;
            bool holding = (fl & 1) != 0 && e != null;
            string mySide = p.Team == 0 ? "left" : "right";
            if (holding)
            {
                string k = DataKind(e);
                if (k == "tray")
                {
                    if (StOf(e!) > 0)
                        return "=" + mySide.ToUpperInvariant() + " HATCH    {slap} throw    {grab} let go: drop";
                    return "=put on a table    {slap} throw";
                }
                if (k == "")
                    return "";
                int st = StOf(e!) & 3;
                string pre = k == "patty" && st == 2 ? "BURNT    {slap} throw    " : "";
                if (k == "patty" && st == 0)
                {
                    if (InBox(e!.Position, new Vec3(-1.6f, 0.5f, -0.8f), new Vec3(1.6f, 2.2f, 0.8f)))
                        return "{grab} let go: cook";
                    return "RAW: to the GRILL";
                }
                if (ClientTrayNear(e!.Position, R.SnapR))
                    return pre + "{use} stack";
                return pre.Trim();
            }
            if ((fl & 1) == 0 && ClientTowerNear(p))
                return "{use} knock top off    {slap} knock over";
            return "";
        }

        bool ClientTrayNear(Vec3 at, double r)
        {
            foreach (var e in Game.Entities.Values())
            {
                if (e == null || !e.Valid || DataKind(e) != "tray")
                    continue;
                var top = e.Position + Vec3.UnitY * (float)(0.03 + StOf(e) * 0.07);
                if (new Vec2(at.X - top.X, at.Z - top.Z).Length() < r && at.Y - top.Y > R.SnapLo - 0.1 && at.Y - top.Y < R.SnapHi + 0.2)
                    return true;
            }
            return false;
        }

        bool ClientTowerNear(IPlayer p)
        {
            foreach (var e in Game.Entities.Values())
            {
                if (e == null || !e.Valid || DataKind(e) != "tray" || StOf(e) <= 0)
                    continue;
                var d = e.Position - p.Position;
                if (new Vec2(d.X, d.Z).Length() < R.SwipeR + 0.2)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the orders on the rail (drawing peers)

        /// <summary>Board prop eid the tickets were made for, per team.</summary>
        public readonly int[] ClBoardEid = { -1, -1 };
        /// <summary>The orders the client shows, per team (kinds per slot; empty = waiting): what a test reads.</summary>
        public readonly List<List<string>>[] ClOrders = { new List<List<string>>(), new List<List<string>>() };

        /// <summary>A ticket on the rail: what's on it, and how long it has hung there (it rolls down from the rail).</summary>
        sealed class Hung { public string Of = ""; public GameObject? Go; public float Age; }
        readonly List<Hung>[] _tickets = { new List<Hung>(), new List<Hung>() };
        readonly HashSet<int> _looked = new HashSet<int>();

        public override void ClientFrame(double dt)
        {
            foreach (var e in Game.Entities.Values())
            {
                if (!(e is PropBody pb) || !pb.Valid || !pb.Data.TryGetValue("board", out var bv) || !pb.Data.TryGetValue("orders", out var ov) || !(ov is System.Collections.IList orders))
                    continue;
                int t = (int)GdVar.Int(bv);
                if (t < 0 || t > 1 || ClBoardEid[t] == pb.Eid)
                    continue;
                ClBoardEid[t] = pb.Eid;
                ClOrders[t].Clear();
                foreach (var o in orders)
                {
                    var l = new List<string>();
                    if (o is System.Collections.IList ol)
                        foreach (var k in ol)
                            l.Add(k as string ?? "");
                    ClOrders[t].Add(l);
                }
                Hang(t);
            }
            if (!Build.Draws)
                return;
            DinerLooks.Frame(Game, _looked);
            DinerLooks.Run(Time.timeAsDouble);
            foreach (var side in _tickets)
                foreach (var h in side)
                    if (h.Go != null && h.Age < 1f)
                    {
                        h.Age = Mathf.Min(1f, h.Age + (float)dt / 0.35f);
                        foreach (Transform one in h.Go.transform)
                            one.localScale = new Vector3(1f, Mathf.Max(0.02f, 1f - (1f - h.Age) * (1f - h.Age)), 1f);
                    }
        }

        /// <summary>A crew's tickets as its orders stand; one that's still the same keeps hanging.</summary>
        void Hang(int t)
        {
            if (!Build.Draws)
                return;
            int n = ClOrders[t].Count;
            var had = _tickets[t];
            if (had.Count != n)
            {
                foreach (var h in had)
                    if (h.Go != null)
                        Destroy(h.Go);
                had.Clear();
                for (int i = 0; i < n; i++)
                    had.Add(new Hung());
            }
            float w = DinerLooks.RailWide / Mathf.Max(n, 1);
            for (int i = 0; i < n; i++)
            {
                string of = string.Join(" ", ClOrders[t][i]);
                var h = had[i];
                if (h.Of == of)
                    continue;
                if (h.Go != null)
                    Destroy(h.Go);
                h.Of = of;
                h.Age = 0f;
                h.Go = null;
                if (of == "")
                    continue;
                var g = new GameObject("order " + i);
                g.transform.SetParent(transform, false);
                float high = DinerLooks.RailTop - DinerLooks.RailFoot;
                for (int k = 0; k < DinerLooks.Rails; k++)
                {
                    var one = new GameObject("rail " + k).transform;
                    one.SetParent(g.transform, false);
                    one.localPosition = DinerLooks.RailAt(t, k) + new Vector3((i - (n - 1) * 0.5f) * w, high - 0.09f, 0f);
                    one.localScale = new Vector3(1f, 0.02f, 1f);
                    DinerLooks.Ticket(one, t, ClOrders[t][i], Mathf.Min(1.85f, w - 0.06f), high - 0.15f);
                }
                h.Go = g;
            }
        }
    }
}
