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
    /// (NEW, diegetic, while the board text waits for 3D labels) each team's board shows its open orders as little
    /// burger stacks in the ingredients' colours, built from the board prop's "orders" data on every drawing peer.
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
                        return "=" + mySide.ToUpperInvariant() + " WINDOW    {slap} throw    {grab} let go: drop";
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

        // ------------------------------------------------------------------ the boards' order stacks (drawing peers)

        /// <summary>Board prop eid the stacks were built for, per team; and the stacks' root.</summary>
        public readonly int[] ClBoardEid = { -1, -1 };
        public readonly GameObject?[] ClBoard = { null, null };
        /// <summary>The orders the client shows, per team (kinds per slot; empty = waiting): what a test reads.</summary>
        public readonly List<List<string>>[] ClOrders = { new List<List<string>>(), new List<List<string>>() };

        static Rgba KindColor(string k) => k switch
        {
            "bun_b" or "bun_t" => Bun,
            "patty" => PattyCol[1],
            "cheese" => new Rgba(1.0f, 0.8f, 0.15f),
            "lettuce" => new Rgba(0.4f, 0.8f, 0.25f),
            "tomato" => new Rgba(0.9f, 0.2f, 0.15f),
            "pickle" => new Rgba(0.3f, 0.5f, 0.15f),
            _ => White,
        };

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
                DrawBoard(t);
            }
        }

        void DrawBoard(int t)
        {
            if (ClBoard[t] != null)
                Destroy(ClBoard[t]);
            ClBoard[t] = null;
            if (!Build.Draws)
                return;
            var root = new GameObject("board_orders_" + t);
            root.transform.SetParent(transform, false);
            ClBoard[t] = root;
            int n = ClOrders[t].Count;
            float bx = (float)(R.Side(t) * R.BoardDx);
            for (int i = 0; i < n; i++)
            {
                float x = bx + (i - (n - 1) * 0.5f) * (float)(R.BoardDx * 2.0 / System.Math.Max(n, 1));
                float y = 2.2f;
                foreach (var k in ClOrders[t][i])
                {
                    float h = (float)(R.Ing.TryGetValue(k, out var ing) ? ing.H : 0.05) * 1.6f;
                    Build.Cyl(root.transform, k == "lettuce" ? 0.33 : 0.28, h, new Vec3(x, y + h * 0.5f, -5.0f), KindColor(k), Vec3.Zero, false);
                    y += h + 0.02f;
                }
            }
        }
    }
}
