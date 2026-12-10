using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Card P4-DL-36: game.gd:2988-3085 _build_buttons (every peer: doors' BUY plates, wall guns, perk machines, the
    /// breaker, the box spots, the copier, CLOCK OUT, the PA, the safe, the traps, the windows' hold-FIX) and the handler
    /// hooks: the server's press / hold / refusal go to Core (DeadlineRules.Buttons.cs), the client's lit / label / chip /
    /// LED text to Core DeadlineText over the mirrored state. Not yet: the take volumes over the box's / copier's offered
    /// gun (_taker 3097-3129) and the signs (labels are tabled with the art).
    /// </summary>
    public sealed partial class DeadlineMode
    {
        readonly List<GameObject> _doorHolders = new List<GameObject>();
        readonly List<GameObject> _boxHolders = new List<GameObject>();
        public readonly DlClientView View = new DlClientView();

        static Vec3 YawN(double yaw)
        {
            double a = GdMath.DegToRad(yaw);
            return new Vec3((float)Math.Sin(a), 0, (float)Math.Cos(a));
        }

        GameObject Holder(string name, Vec3 pos)
        {
            var h = new GameObject(name);
            h.transform.SetParent(transform, false);
            h.transform.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(pos);
            return h;
        }

        void Btn(string bid, Transform parent, Vec3 at, Vec3 n, string label, string glyph, Rgba col, Vec3? size = null, bool round = false, bool hold = false, double cd = 0.0)
        {
            var o = new ButtonOptions { Label = label, Glyph = glyph, Color = col, LedId = bid, Round = round, Hold = hold, Cooldown = cd };
            if (size is Vec3 sz)
                o.Size = sz;
            WorldBtns.Add(this, bid, parent, WorldButtonPose.Face(at, n, Vec3.UnitY), o);
        }

        void Led(string lid, Transform parent, Vec3 at, Vec3 n, Vec2 size, string text) =>
            WorldBtns.Led(this, lid, parent, WorldButtonPose.Face(at, n, Vec3.UnitY), new LedOptions { Size = size, Text = text });

        void BuildButtons()
        {
            for (int d = 0; d < Floor.Doors.Length; d++)
            {
                var dd = Floor.Doors[d];
                var h = Holder("DoorBtns" + d, Vec3.Zero);
                _doorHolders.Add(h);
                var c = Floor.DoorCenter(dd);
                var ax = dd.Axis == "z" ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0);
                var al = dd.Axis == "z" ? new Vec3(1, 0, 0) : new Vec3(0, 0, 1);
                for (int side = 0; side < 2; side++)
                {
                    var n = ax * (side == 0 ? 1f : -1f);
                    var at = new Vec3(c.X, 0, c.Y) + n * (dd.Debris ? (float)(Floor.DebrisD * 0.5 + 0.01) : 0.065f);
                    string bid = "door." + d + "." + side;
                    Btn(bid, h.transform, at + new Vec3(0, 1.0f, 0) + al * 0.55f, n, dd.Name, "BUY", new Rgba(0.3f, 0.8f, 0.35f), new Vec3(0.3f, 0.08f, 0.24f));
                    Led(bid, h.transform, at + new Vec3(0, 1.38f, 0), n, new Vec2(0.8f, 0.2f), "$" + dd.Price);
                }
            }
            for (int i = 0; i < Floor.WallBuys.Length; i++)
            {
                var wb = Floor.WallBuys[i];
                var n = YawN(wb.Yaw);
                var at = new Vec3((float)wb.X, 0, (float)wb.Z) + n * 0.025f;
                Btn("wall." + i, transform, at + new Vec3(0, 0.6f, 0), n, wb.Name, "BUY", new Rgba(1.0f, 0.78f, 0.2f));
                Led("wall." + i, transform, at + new Vec3(0, 0.86f, 0), n, new Vec2(0.7f, 0.15f), "");
            }
            for (int i = 0; i < Floor.Perks.Length; i++)
            {
                var pk = Floor.Perks[i];
                var n = YawN(pk.Yaw);
                var at = new Vec3((float)pk.X, 0, (float)pk.Z) + n * 0.355f;
                Btn("perk." + i, transform, at + new Vec3(0, 1.2f, 0), n, i < S.Perks.Count ? S.Perks[i] : pk.Name, "$", new Rgba(1.0f, 0.8f, 0.25f), null, true);
                Led("perk." + i, transform, at + new Vec3(0, 1.58f, 0), n, new Vec2(0.78f, 0.3f), i < S.Perks.Count ? S.Perks[i] : pk.Name);
            }
            var bn = new Vec3(-1, 0, 0);
            var ba = new Vec3(Floor.Breaker.X + 0.235f, 0, Floor.Breaker.Y);
            Btn("breaker", transform, ba + new Vec3(0, 1.1f, 0), bn, "BREAKER", "ON", new Rgba(1.0f, 0.85f, 0.15f), new Vec3(0.3f, 0.1f, 0.3f));
            Led("breaker", transform, ba + new Vec3(0, 1.58f, 0), bn, new Vec2(0.6f, 0.18f), "POWER");
            for (int i = 0; i < Floor.BoxSpots.Length; i++)
            {
                var bs = Floor.BoxSpots[i];
                var h = Holder("BoxBtns" + i, new Vec3((float)bs.X, 0, (float)bs.Z));
                _boxHolders.Add(h);
                if (SmuckoDome.Game.World.Build.Draws)
                    SmuckoDome.Game.World.Build.Box(h.transform, new Vec3(0.9f, 0.84f, 0.9f), new Vec3(0, 0.42f, 0), new Rgba(0.35f, 0.3f, 0.2f), default, false);
                Btn("box." + i, h.transform, new Vec3(0, 0.42f, 0.465f), new Vec3(0, 0, 1), "BLACK BUDGET", "OPEN", new Rgba(0.85f, 0.65f, 0.15f), new Vec3(0.3f, 0.08f, 0.3f), true);
                Led("box." + i, h.transform, new Vec3(0, 0.76f, 0.465f), new Vec3(0, 0, 1), new Vec2(0.84f, 0.16f), "$" + DeadlineTables.BoxPrice);
            }
            var cf = new Vec3(Floor.Copier.X, 0, -15.09f);
            Btn("copier", transform, cf + new Vec3(0.95f, 0.85f, 0), new Vec3(0, 0, 1), "THE AUGMENTOR", "START", new Rgba(0.3f, 0.85f, 0.4f), new Vec3(0.32f, 0.08f, 0.24f));
            Led("copier", transform, cf + new Vec3(-0.65f, 0.82f, 0), new Vec3(0, 0, 1), new Vec2(0.95f, 0.2f), "$" + DeadlineTables.CopierPrice);
            var en = new Vec3(0, 0, -1);
            var ea = new Vec3(1.1f, 0, Floor.CabHi.Y + 0.12f);
            Btn("clockout", transform, ea + new Vec3(0, 1.15f, 0), en, "CLOCK OUT", "OUT", new Rgba(0.3f, 0.85f, 0.4f), new Vec3(0.32f, 0.08f, 0.32f), true);
            Led("clockout", transform, ea + new Vec3(0, 1.5f, 0), en, new Vec2(0.7f, 0.18f), "CLOCK OUT");
            var pf = new Vec3(Floor.PaMic.X, 0, 9.96f);
            Btn("pa", transform, pf + new Vec3(0.45f, 0.78f, 0), new Vec3(0, 0, 1), "PA", "TALK", new Rgba(0.35f, 0.6f, 1.0f), null, true, false, 1.0);
            Led("pa", transform, pf + new Vec3(-0.4f, 0.78f, 0), new Vec3(0, 0, 1), new Vec2(0.6f, 0.18f), "PA");
            var sf = new Vec3(DeadlineTables.Safe.X, 0, -10.295f);
            Btn("safe", transform, sf + new Vec3(0.12f, 0.3f, 0), new Vec3(0, 0, 1), "SAFE", "OPEN", new Rgba(0.7f, 0.72f, 0.78f), new Vec3(0.24f, 0.07f, 0.24f), true);
            Led("safe", transform, sf + new Vec3(0, 0.58f, 0), new Vec3(0, 0, 1), new Vec2(0.5f, 0.13f), "0/3");
            var tn = new[] { new Vec3(-1, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 0, -1) };
            for (int i = 0; i < Floor.Traps.Length; i++)
            {
                var t = Floor.Traps[i];
                var at = new Vec3((float)t.PanelX, 0, (float)t.PanelZ) + tn[i] * 0.205f;
                Btn("trap." + i, transform, at + new Vec3(0, 1.21f, 0), tn[i], t.Name, "PUSH", new Rgba(0.95f, 0.2f, 0.15f), null, true);
                Led("trap." + i, transform, at + new Vec3(0, 1.45f, 0), tn[i], new Vec2(0.38f, 0.12f), "$" + DeadlineTables.TrapPrice);
            }
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                var g = Floor.WindowGeo(w);
                var p = g[0] - g[1] * 0.16f + g[2] * 1.3f;
                var n = new Vec3(-g[1].X, 0, -g[1].Y);
                Btn("win." + w, transform, new Vec3(p.X, 1.05f, p.Y), n, "FIX WINDOW", "FIX", new Rgba(0.85f, 0.6f, 0.3f), null, false, true);
                Led("win." + w, transform, new Vec3(p.X, 1.42f, p.Y), n, new Vec2(0.4f, 0.15f), Floor.BoardsPerWindow + "/" + Floor.BoardsPerWindow);
            }
        }

        /// <summary>The machines' looks follow the shift's perk order (floor.gd style_perks; placeholder: recolour).</summary>
        void StylePerks()
        {
            if (Fl == null)
                return;
            for (int i = 0; i < Math.Min(Fl.PerkMachines.Count, S.Perks.Count); i++)
            {
                if (!Floor.PerkCol.TryGetValue(S.Perks[i], out var col))
                    continue;
                foreach (var r in Fl.PerkMachines[i].GetComponentsInChildren<Renderer>())
                    if (r.material != null)
                        r.material.color = new Color(col.R, col.G, col.B, col.A);
            }
        }

        // ------------------------------------------------------------------ the handler (IButtonHandler via ModeBase)

        public override void OnButton(int pid, string bid)
        {
            if (Game.IsServer && R != null)
            {
                RefreshBodies();
                R.OnButton(pid, bid);
            }
        }

        public override bool ButtonEnabled(int pid, string bid) => !Game.IsServer || R == null || R.ButtonEnabled(pid, bid);

        public override void ButtonRefused(int pid, string bid, string why)
        {
            if (Game.IsServer && R != null)
                R.ButtonRefused(pid, bid, why);
        }

        public override void OnHold(int pid, string bid, double dt)
        {
            if (Game.IsServer && R != null)
                R.OnHold(pid, bid, dt);
        }

        void SyncView()
        {
            View.Cl = Cl;
            View.MyId = Game.Net.MyId;
            View.Perks = S.Perks;
            View.P = Cl != null ? DeadlineWire.DecodePlayers(DeadlineWire.UnpackPlayers(Cl.P)) : new GdDict<int, List<object>>();
        }

        public override bool ButtonLit(string bid) => DeadlineText.ButtonLit(View, bid);
        public override string ButtonLabel(string bid) => DeadlineText.ButtonLabel(View, bid);
        public override string ButtonChip(string bid, bool lit) => DeadlineText.ButtonChip(View, bid, lit);

        public override LedText? LedTextFor(string lid)
        {
            var t = DeadlineText.LedText(View, lid);
            if (t == null)
                return null;
            return new LedText { Text = t.Value.Text, Color = t.Value.Col };
        }
    }
}
