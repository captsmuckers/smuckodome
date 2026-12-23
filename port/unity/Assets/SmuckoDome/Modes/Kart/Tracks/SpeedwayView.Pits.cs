using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The pits (ten open garages with a lounge and a race control tower over them, the pit wall and its stands) and the
    /// paddock behind: transporters, tents, people. The building, the trucks and the tents are solid boxes; the rest is looks.</summary>
    public sealed partial class SpeedwayView
    {
        static readonly Color[] Teams = { new Color(0.82f, 0.1f, 0.12f), new Color(0.1f, 0.32f, 0.78f), new Color(1f, 0.72f, 0.1f), new Color(0.08f, 0.55f, 0.4f), new Color(1f, 0.45f, 0.08f),
            new Color(0.5f, 0.18f, 0.62f), new Color(0.12f, 0.72f, 0.82f), new Color(0.16f, 0.17f, 0.2f), new Color(0.92f, 0.4f, 0.58f), new Color(0.5f, 0.75f, 0.15f) };

        void Pits()
        {
            var at = Spot("pit building");
            float x0 = at.Position.X, deep = at.Size.X, len = at.Size.Y, cz = at.GetCenter().Y;
            Collider(V3(deep, Top, len), W3(at.GetCenter(), Top * 0.5));
            // the pit wall, 3 m off the road; a gap at the start line's end for the marshals
            Collider(V3(0.4, 1.1, 82), V3(9.35, 0.55, -30));
            Later(() => PitLooks(cz, x0, len, deep));
        }

        /// <summary>The pit building's upper floor, its roof.</summary>
        const float Floor = 4.6f, Top = 8.8f;

        void PitLooks(float cz, float x0, float len, float deep)
        {
            var foot = U(V(x0, cz));
            var f = Vector3.left;   // (the garages face the road, west)
            Vector3 World(float x, float y, float z) => foot + Vector3.forward * x + Vector3.up * y + f * z;   // (LookRotation(left): right = +z)
            var m = new PaintMesh().At(foot, f);
            var crew = new CrowdMesh();
            const int Bays = 10;
            float bw = len / Bays, h = len * 0.5f;
            // the garages: open boxes 6.5 m deep, white inside (its paint glows a little: they'd be dark holes under their roof), a stripe of the team's colour round each
            m.Quad(new Vector3(-h, 0.03f, 0f), new Vector3(h, 0.03f, 0f), new Vector3(h, 0.03f, -6.5f), new Vector3(-h, 0.03f, -6.5f), Vector3.up, new Color(0.55f, 0.56f, 0.6f));
            Picture(World(0f, Floor * 0.5f, -6.48f), f, len, Floor, Mats.Glowing(new Color(0.8f, 0.8f, 0.78f), new Color(0.3f, 0.3f, 0.29f), "garage wall"), "garage wall");
            m.Quad(new Vector3(-h, Floor - 0.6f, 0f), new Vector3(h, Floor - 0.6f, 0f), new Vector3(h, Floor - 0.6f, -6.5f), new Vector3(-h, Floor - 0.6f, -6.5f), Vector3.down, WhiteC * 0.8f);
            for (int k = 0; k <= Bays; k++)
                m.Box(new Vector3(-h + k * bw, Floor * 0.5f, -3.2f), new Vector3(0.5f, Floor, 6.6f), WhiteC * 0.92f);
            for (int k = 0; k < Bays; k++)
            {
                float cx = -h + (k + 0.5f) * bw;
                var c = Teams[k];
                m.Box(new Vector3(cx, Floor - 0.35f, 0.12f), new Vector3(bw - 0.5f, 0.9f, 0.3f), c, true);
                m.Quad(new Vector3(cx - bw / 2 + 0.3f, 1.1f, -6.45f), new Vector3(cx + bw / 2 - 0.3f, 1.1f, -6.45f), new Vector3(cx + bw / 2 - 0.3f, 2.4f, -6.45f), new Vector3(cx - bw / 2 + 0.3f, 2.4f, -6.45f), Vector3.forward, c);
                Sponsor(World(cx, Floor - 0.35f, 0.29f), f, 4.6f, k * 3 + 1);
                // tool chests, tyres on their racks, a strip light
                m.Box(new Vector3(cx - 2.6f, 0.55f, -5.9f), new Vector3(1.6f, 1.1f, 0.7f), c * 0.8f);
                m.Box(new Vector3(cx + 2.6f, 0.5f, -5.9f), new Vector3(1.3f, 1f, 0.7f), DarkC);
                for (int t = 0; t < 3; t++)
                    m.Tyre(new Vector3(cx + 3f, 0.16f + t * 0.31f, -1.2f), 0.42f, 0.3f, DarkC, 10);
                foreach (float z in new[] { -1.6f, -4.4f })
                    Glow(V3(0.3, 0.08, 4.4), ToGd(World(cx, Floor - 0.7f, z)), Col(1.0, 0.97, 0.9), 0.0, 2.2);
                // a spare kart in every other one, its crew about it
                if (k % 2 == 0)
                    Model("car/gokart", ToGd(World(cx - 0.4f, 0.05f, -2.6f)), V3(0, 0, 1.95), k * 23.0 + 60.0);
                for (int q = 0; q < 3; q++)
                {
                    int id = 7000 + k * 10 + q;
                    var p = World(cx + (q - 1) * 1.7f + RockMesh.Hash(id, 1, 3) * 0.6f, 0.03f, q == 1 ? 1.6f : -1.4f - RockMesh.Hash(id, 2, 3) * 2f);
                    crew.Person(p, q == 1 ? f : new Vector3(RockMesh.Hash(id, 3, 3) - 0.8f, 0f, RockMesh.Hash(id, 4, 3) - 0.5f), id, false, c, c * 0.8f, 0, true);
                }
            }
            // upstairs: a glass lounge set back behind a balcony full of guests
            m.Box(new Vector3(0f, Floor + 0.15f, -deep * 0.5f + 0.5f), new Vector3(len + 0.6f, 0.3f, deep + 1.4f), WhiteC, true);
            m.Box(new Vector3(0f, (Floor + Top) * 0.5f + 0.1f, -deep * 0.5f - 1.2f), new Vector3(len - 0.6f, Top - Floor - 0.4f, deep - 2.6f), GlassC);
            for (int k = 0; k <= 32; k++)
                m.Box(new Vector3(-h + 0.4f + k * (len - 0.8f) / 32f, (Floor + Top) * 0.5f + 0.1f, -2.42f), new Vector3(0.14f, Top - Floor - 0.4f, 0.14f), WhiteC);
            m.Bar(new Vector3(-h, Floor + 1.3f, 1f), new Vector3(h, Floor + 1.3f, 1f), 0.05f, Steel);
            m.Quad(new Vector3(-h, Floor + 0.3f, 1f), new Vector3(h, Floor + 0.3f, 1f), new Vector3(h, Floor + 1.15f, 1f), new Vector3(-h, Floor + 1.15f, 1f), Vector3.forward, RedC);
            for (int k = 0; k < 74; k++)
                if (RockMesh.Hash(k, 5, 3) < 0.75f)
                    crew.Person(World(-h + 1f + k * 1.06f, Floor + 0.3f, 0.35f - RockMesh.Hash(k, 6, 3) * 1.2f), f, 8000 + k, false);
            m.Box(new Vector3(0f, Top + 0.2f, -deep * 0.5f + 0.7f), new Vector3(len + 1.6f, 0.4f, deep + 2.6f), WhiteC, true);
            m.Box(new Vector3(0f, Top + 0.2f, 2.05f), new Vector3(len + 1.7f, 0.5f, 0.12f), RedC);
            for (int k = 0; k < 6; k++)
                m.Box(new Vector3(-30f + k * 11f, Top + 0.9f, -7f), new Vector3(2.4f, 1.1f, 1.8f), Steel);
            for (int k = 0; k < 11; k++)
                crew.Flag(World(-h + 1f + k * 7.8f, Top + 0.4f, 1.4f), 2.8f, Vector3.forward, 1f, Teams[k % Teams.Length], WhiteC, 600 + k);
            // race control, by the line (local x: north is +)
            var tower = new Vector3(-h + 6f, 0f, -deep * 0.5f);
            m.Box(tower + new Vector3(0f, Top + 2.4f, 0f), new Vector3(7f, 4.6f, 7f), WhiteC);
            m.Box(tower + new Vector3(0f, Top + 6.4f, 0f), new Vector3(9.5f, 3.4f, 9.5f), GlassC, true);
            foreach (float y in new[] { Top + 4.75f, Top + 8.2f })
                m.Box(tower + new Vector3(0f, y, 0f), new Vector3(10.4f, 0.4f, 10.4f), y > Top + 6f ? RedC : WhiteC, true);
            m.Bar(tower + new Vector3(2f, Top + 8.4f, 0f), tower + new Vector3(2f, Top + 14f, 0f), 0.09f, Steel);
            m.Ball(tower + new Vector3(-2f, Top + 9.2f, 0f), Vector3.one * 1.1f, WhiteC);
            Picture(World(tower.x, Top + 2.6f, tower.z + 3.52f), f, 4f, 4f, KartArt.Sticker("court", RedC, GoldC), "crest");
            m.Commit(Root, "pits");
            PitWall(crew);
            crew.Commit(Root, "pit crews");
        }

        /// <summary>The low wall between the road and the pit lane, boards along it, and the teams' covered perches.</summary>
        void PitWall(CrowdMesh crew)
        {
            var m = new PaintMesh().At(U(V(9.35, -30)), Vector3.left);
            m.Box(new Vector3(0f, 0.55f, 0f), new Vector3(82f, 1.1f, 0.4f), ConcreteC);
            m.Box(new Vector3(0f, 1.13f, 0f), new Vector3(82f, 0.08f, 0.5f), RedC);
            for (int k = 0; k < 13; k++)
                Sponsor(U(V(9.35, -30), 0.55) + Vector3.forward * (-37.5f + k * 6.25f) + Vector3.left * 0.22f, Vector3.left, 5.6f, k * 5 + 2);
            for (int k = 0; k < 5; k++)
            {
                float x = -30f + k * 15f;
                var c = Teams[k * 2];
                foreach (float s in new[] { -1.6f, 1.6f })
                    m.Bar(new Vector3(x + s, 0f, -1.3f), new Vector3(x + s, 2.9f, -1.3f), 0.06f, Steel);
                m.Box(new Vector3(x, 2.95f, -0.8f), new Vector3(3.8f, 0.14f, 1.7f), c, true);
                m.Box(new Vector3(x, 1.0f, -0.6f), new Vector3(3.2f, 0.1f, 0.6f), DarkC);
                for (int s = 0; s < 3; s++)
                {
                    m.Box(new Vector3(x - 1f + s, 1.35f, -0.5f), new Vector3(0.7f, 0.5f, 0.06f), new Color(0.25f, 0.6f, 0.85f));
                    crew.Person(U(V(9.35, -30)) + Vector3.forward * (x - 1f + s) + Vector3.right * 1.2f, Vector3.left, 9000 + k * 5 + s, false, c, c, 0, true);
                }
            }
            m.Commit(Root, "pit wall");
        }

        static System.Numerics.Vector3 ToGd(Vector3 p) => new System.Numerics.Vector3(p.x, p.y, -p.z);

        // ------------------------------------------------------------------ the paddock

        void Paddock()
        {
            var at = Spot("infield paddock");
            var o = at.Position;
            var people = new CrowdMesh();
            if (Draws)
            {
                var g = new RockMesh();
                g.Quad(U(o, 0.02), U(o + V(at.Size.X, 0), 0.02), U(at.End, 0.02), U(o + V(0, at.Size.Y), 0.02), Vector3.up, 4f);
                g.Commit(Root, "paddock", AsphaltMat(), false);
            }
            for (int k = 0; k < 4; k++)
                Transporter(o + V(8.5, 5 + k * 7.0), V(1, 0), Teams[k * 2 + (k & 1)], k);
            for (int k = 0; k < 3; k++)
                Marquee(o + V(6.5, 37 + k * 8.5), 6.6f, Teams[(k * 3 + 1) % 10]);
            for (int k = 0; k < 2; k++)
                Marquee(o + V(23.5, 40 + k * 11.0), 8.5f, k == 0 ? RedC : GoldC);
            // vans parked along the far side (the kit's; plain boxes without it)
            for (int k = 0; k < 4; k++)
                SolidModel(k % 2 == 0 ? "car/delivery" : "car/truck", o + V(26.0, 4 + k * 7.5), V3(0, 0, 5), V3(2.3, 3, 5), 90.0, true);
            if (!Draws)
                return;
            for (int k = 0; k < 46; k++)
            {
                var p = o + V(15.5 + RockMesh.Hash(k, 1, 9) * 6.0, 2 + RockMesh.Hash(k, 2, 9) * 56.0);
                people.Person(U(p), new Vector3(RockMesh.Hash(k, 3, 9) - 0.5f, 0f, RockMesh.Hash(k, 4, 9) - 0.5f), 9500 + k, false, k % 3 == 0 ? Teams[k % 10] : (Color?)null, null, 0, true);
            }
            foreach (var c in new[] { V(0.5, 0.5), V(29.5, 0.5), V(29.5, 59.5), V(0.5, 59.5) })
                people.Flag(U(o + c), 7f, Vector3.right, 1.6f, RedC, GoldC, (int)c.X, 0.08f);
            people.Commit(Root, "paddock people");
        }

        /// <summary>A team's race transporter, 12 m, its nose toward `nose`.</summary>
        void Transporter(Vec2 at, Vec2 nose, Color c, int k)
        {
            bool alongX = Math.Abs(nose.X) > 0.5f;
            Collider(alongX ? V3(13, 4.2, 2.7) : V3(2.7, 4.2, 13), W3(at, 2.1));
            Claim(at, 6.5);
            if (!Draws)
                return;
            var f = Dir(nose);
            var foot = U(at);
            var m = new PaintMesh().At(foot, f);
            m.Box(new Vector3(0f, 2.5f, -1.4f), new Vector3(2.6f, 3.2f, 9.8f), WhiteC, true);
            m.Box(new Vector3(0f, 1.15f, -1.4f), new Vector3(2.64f, 0.6f, 9.84f), c);
            m.Box(new Vector3(0f, 0.75f, 0f), new Vector3(1.6f, 0.3f, 12f), DarkC);
            m.Box(new Vector3(0f, 1.9f, 5.0f), new Vector3(2.5f, 2.5f, 2.2f), c);
            m.Box(new Vector3(0f, 2.45f, 5.75f), new Vector3(2.2f, 0.95f, 0.75f), GlassC);
            m.Box(new Vector3(0f, 0.95f, 5.9f), new Vector3(2.5f, 0.6f, 0.5f), Steel);
            m.Box(new Vector3(0f, 3.5f, 4.6f), new Vector3(2.3f, 0.8f, 1.3f), c * 0.85f);
            foreach (float z in new[] { 4.9f, 2.6f, -3.6f, -4.8f })
                foreach (float s in new[] { -1f, 1f })
                    m.Bar(new Vector3(s * 0.85f, 0.5f, z), new Vector3(s * 1.33f, 0.5f, z), 0.5f, 0.5f, DarkC, 12, true);
            m.Commit(Root, "transporter");
            var rt = Vector3.Cross(Vector3.up, f);
            foreach (float s in new[] { -1f, 1f })
                Sponsor(foot + rt * s * 1.33f + Vector3.up * 2.9f - f * 1.4f, rt * s, 9f, k * 3 + 4);
        }

        /// <summary>A pointed marquee `w` square on four poles, in a colour and white.</summary>
        void Marquee(Vec2 at, float w, Color c)
        {
            Claim(at, w * 0.6);
            foreach (var s in new[] { V(-1, -1), V(1, -1), V(1, 1), V(-1, 1) })
                Collider(V3(0.2, 2.6, 0.2), W3(at + s * w * 0.48f, 1.3));
            if (!Draws)
                return;
            var m = new PaintMesh().At(U(at), Vector3.forward);
            float h = w * 0.48f, eave = 2.6f, peak = eave + w * 0.42f;
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, k * 90f, 0f);
                m.Bar(q * new Vector3(h, 0f, h), q * new Vector3(h, eave, h), 0.07f, Steel);
                // each side of the roof in four gores, curving up to the point
                for (int g = 0; g < 4; g++)
                {
                    float a0 = -h + g * h * 0.5f, a1 = a0 + h * 0.5f;
                    var col = (g + k) % 2 == 0 ? c : WhiteC;
                    Vector3 lo0 = q * new Vector3(a0, eave, h), lo1 = q * new Vector3(a1, eave, h);
                    Vector3 mi0 = q * new Vector3(a0 * 0.4f, eave + (peak - eave) * 0.42f, h * 0.4f), mi1 = q * new Vector3(a1 * 0.4f, eave + (peak - eave) * 0.42f, h * 0.4f);
                    m.Sheet(lo0, lo1, mi1, mi0, col);
                    m.Sheet(mi0, mi1, new Vector3(0f, peak, 0f), new Vector3(0f, peak, 0f), col);
                    m.Sheet(lo0, lo1, lo1 + Vector3.down * 0.35f, lo0 + Vector3.down * 0.35f, col);
                }
            }
            m.Bar(new Vector3(0f, peak - 0.1f, 0f), new Vector3(0f, peak + 0.9f, 0f), 0.05f, Steel);
            m.Box(new Vector3(0f, 0.45f, 0f), new Vector3(w * 0.45f, 0.9f, 0.8f), WhiteC);
            m.Box(new Vector3(0f, 0.95f, 0f), new Vector3(w * 0.5f, 0.1f, 1f), c);
            m.Commit(Root, "marquee");
        }
    }
}
