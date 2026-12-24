using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Card P4-PB-16: paintball.gd:2182-2352, 2371-2470 the client's look. Tracers fly from the muzzle at the gun's ball
    /// speed with a little drop (_start_tracer / _process), then land: paint stuck on the entity they hit (its local
    /// point, 14 a body), a splat decal on a wall or the ground (450 kept), or nothing into the sky; washes and the
    /// round's clear take the paint off. Everyone's marker rides their body (gun_parts primitives), swapped with the
    /// weapon, hidden when out or knocked. The flights, splats and paint are kept as data (the labs read them); the
    /// objects exist only when something draws. Placeholder looks (TODO-L2): flat-colour balls / streaks / discs, no
    /// rain / leaves / sprinkler jets particles (their state is C.ClRain / ClWind / ClSprk), no head-bone scaling for
    /// BIG HEAD (C.ClHeads), no two-handed grip IK (pb_grip.gd, INVENTORY C).
    /// </summary>
    public sealed partial class PaintballMode
    {
        public sealed class Flight
        {
            public GameObject? Ball, Streak;
            public Vec3 From, To, N;
            public double T, Life, Drop;
            public int Team, Look;
            public long Hit;
            public Vec3? Local;
            public bool Sky;
        }

        public readonly List<Flight> Flying = new List<Flight>();
        /// <summary>(labs) splats landed (wall / ground decals), paint blobs on entities, landings.</summary>
        public int SplatsMade, PaintStuck, Landed;
        readonly List<GameObject> _splatGos = new List<GameObject>();
        readonly Dictionary<long, List<GameObject>> _paint = new Dictionary<long, List<GameObject>>();
        readonly Dictionary<int, (GameObject Go, string W)> _gunGos = new Dictionary<int, (GameObject, string)>();
        Transform? _fxRoot;

        Transform FxRoot()
        {
            if (_fxRoot == null)
            {
                var g = new GameObject("pb_fx");
                g.transform.SetParent(transform, false);
                _fxRoot = g.transform;
            }
            return _fxRoot;
        }

        GameObject? Prim(PrimitiveType t, Vector3 scale, Rgba c)
        {
            if (!Build.Draws)
                return null;
            var g = SmuckoDome.Game.World.Mats.Prim(t);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(FxRoot(), false);
            g.transform.localScale = scale;
            SmuckoDome.Game.World.Mats.SetColor(g.GetComponent<Renderer>(), new Color(c.R, c.G, c.B, c.A));
            return g;
        }

        /// <summary>paintball.gd:2212-2239 _start_tracer (look 1 = my predicted ball, 2 = the server's copy of one I drew).</summary>
        public Flight? StartTracer(Vec3 from, Vec3 to, Vec3 n, int team, int widx, long hit, Vec3? local, bool sky, int look = 0)
        {
            var col = TeamCol[Math.Clamp(team, 0, 1)];
            var wd = Guns.W(Guns.Ids[Math.Clamp(widx, 0, Guns.Ids.Length - 1)]);
            double dist = from.DistanceTo(to);
            float r = widx != 1 ? 0.13f : 0.19f, th = widx != 1 ? 0.09f : 0.13f;
            var f = new Flight
            {
                From = from, To = to, N = n, Team = team, Hit = hit, Local = local, Sky = sky, Look = look,
                Life = Math.Max(0.03, dist / wd.Speed), Drop = dist * 0.008,
                Ball = look == 2 ? null : Prim(PrimitiveType.Sphere, Vector3.one * r * 2f, col),
                Streak = look == 2 || SmuckoDome.Game.Feel.Flashing.Reduced ? null : Prim(PrimitiveType.Cube, new Vector3(th, th, 1f), col.Lightened(0.3f)),   // (a bright streak a shot, eight a second)
            };
            if (f.Ball != null)
                f.Ball.transform.position = from.ToUnity();
            if (f.Streak != null)
                f.Streak.SetActive(false);
            Flying.Add(f);
            return f;
        }

        partial void DrawTracerImpl(Vec3 from, Vec3 to, Vec3 n, int team, int widx, long hit, Vec3? local, bool sky, int look)
            => StartTracer(from, to, n, team, widx, hit, local, sky, look);

        /// <summary>paintball.gd:2379-2405: the tracers in flight.</summary>
        void TickFlights(double dt)
        {
            for (int i = Flying.Count - 1; i >= 0; i--)
            {
                var f = Flying[i];
                f.T += dt;
                double k = GdMath.Clamp(f.T / f.Life, 0.0, 1.0);
                var pos = Vec3.Lerp(f.From, f.To, (float)k) + new Vec3(0, -(float)(Math.Sin(k * Math.PI) * f.Drop), 0);
                if (f.Ball != null)
                    f.Ball.transform.position = pos.ToUnity();
                if (f.Streak != null)
                {
                    var tail = Vec3.Lerp(f.From, f.To, (float)Math.Max(0.0, k - 0.3));
                    float len = tail.DistanceTo(pos);
                    f.Streak.SetActive(len > 0.2f);
                    if (len > 0.2f)
                    {
                        f.Streak.transform.position = ((pos + tail) * 0.5f).ToUnity();
                        f.Streak.transform.rotation = Quaternion.LookRotation((pos - tail).ToUnity());
                        f.Streak.transform.localScale = new Vector3(f.Streak.transform.localScale.x, f.Streak.transform.localScale.y, len);
                    }
                }
                if (k >= 1.0)
                {
                    if (f.Ball != null) UnityEngine.Object.Destroy(f.Ball);
                    if (f.Streak != null) UnityEngine.Object.Destroy(f.Streak);
                    Flying.RemoveAt(i);
                    Land(f);
                }
            }
        }

        /// <summary>paintball.gd:2242-2275 _land.</summary>
        void Land(Flight f)
        {
            if (f.Look == 1)
                return;   // (my own predicted ball: the server's copy does the splat)
            if (f.Sky)
                return;   // into the sky
            Landed++;
            var col = TeamCol[Math.Clamp(f.Team, 0, 1)];
            if (f.Hit != 0 && f.Local is Vec3 lp && Game.Entities.TryGetValue((int)f.Hit, out var ie) && ie is EntityBase ent && ent.Valid)
            {
                PaintStuck++;
                if (!_paint.TryGetValue(f.Hit, out var list))
                    _paint[f.Hit] = list = new List<GameObject>();
                var blob = Prim(PrimitiveType.Sphere, new Vector3(0.3f, 0.18f, 0.3f), col);
                if (blob != null)
                {
                    blob.transform.SetParent(ent.transform, false);
                    blob.transform.localPosition = lp.ToUnity();
                    list.Add(blob);
                    if (list.Count > 14)
                    {
                        UnityEngine.Object.Destroy(list[0]);
                        list.RemoveAt(0);
                    }
                }
            }
            else
                SplatAt(f.To, f.N, col, 0.22 + UnityEngine.Random.value * 0.18);
            Hear("splat", f.To, 0.35, 1.5);
        }

        /// <summary>paintball.gd:2278-2297 _splat_at: a paint decal on a wall or the ground (the oldest go after 450).</summary>
        void SplatAt(Vec3 pos, Vec3 normal, Rgba col, double r)
        {
            SplatsMade++;
            var n = normal.Length() > 0.1f ? Vec3.Normalize(normal) : Vec3.UnitY;
            // import pass 2: a burst of the team's paint where it lands, and a real paint-splatter decal (Free Surface
            // Decals) in place of the flat disc when the pack is installed
            SmuckoDome.Game.World.FxTable.Play("splat", pos, 1.0 + r, "paintball", n, new Color(col.R, col.G, col.B));
            var mi = SplatDecal(col, r) ?? Prim(PrimitiveType.Cylinder, new Vector3((float)r * 2f, 0.01f, (float)r * 2f), col);
            if (mi == null)
                return;
            mi.transform.position = (pos + n * 0.015f).ToUnity();
            mi.transform.rotation = Quaternion.FromToRotation(Vector3.up, n.ToUnity()) * Quaternion.AngleAxis(UnityEngine.Random.value * 360f, Vector3.up);
            _splatGos.Add(mi);
            if (_splatGos.Count > 450)
            {
                UnityEngine.Object.Destroy(_splatGos[0]);
                _splatGos.RemoveAt(0);
            }
        }

        readonly Dictionary<Rgba, Material> _splatMats = new Dictionary<Rgba, Material>();

        /// <summary>The paint-splatter decal (Models/decal/paint_splat: a quad lying face-up, whitened) in the team's colour,
        /// a little bigger than the disc it replaces (its paint fades out before the texture's edge); null without the pack.</summary>
        GameObject? SplatDecal(Rgba col, double r)
        {
            var prefab = SmuckoDome.Game.World.Models.Load("decal/paint_splat");
            if (prefab == null)
                return null;
            var go = UnityEngine.Object.Instantiate(prefab, FxRoot());
            go.transform.localScale = Vector3.one * (float)(r * 2.0 * 2.6);
            var rend = go.GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                if (!_splatMats.TryGetValue(col, out var m) || m == null)
                {
                    m = new Material(rend.sharedMaterial);
                    m.SetColor("_BaseColor", new Color(col.R, col.G, col.B, 1f));
                    _splatMats[col] = m;
                }
                rend.sharedMaterial = m;
            }
            return go;
        }

        /// <summary>paintball.gd:2156-2163 _c_wash: the paint on that body comes off.</summary>
        void WashPaint(long eid)
        {
            if (_paint.TryGetValue(eid, out var list))
            {
                foreach (var g in list) if (g != null) UnityEngine.Object.Destroy(g);
                _paint.Remove(eid);
            }
        }

        /// <summary>paintball.gd:2167-2181 _c_clear: a new round, a clean yard.</summary>
        partial void ClearMarksImpl()
        {
            foreach (var g in _splatGos) if (g != null) UnityEngine.Object.Destroy(g);
            _splatGos.Clear();
            foreach (var kv in _paint)
                foreach (var g in kv.Value) if (g != null) UnityEngine.Object.Destroy(g);
            _paint.Clear();
        }

        /// <summary>paintball.gd:2408-2468: everyone's marker on their body (swapped with the weapon, hidden when out).</summary>
        void TickGuns(double dt)
        {
            if (!Build.Draws)
                return;
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid)
                    continue;
                var st = C.St.Has(kv.Key) ? C.St[kv.Key] : null;
                string wid = Guns.Ids[st != null ? st.W : 0];
                if (!_gunGos.TryGetValue(p.Eid, out var g) || g.Go == null || g.W != wid)
                {
                    if (g.Go != null)
                        UnityEngine.Object.Destroy(g.Go);
                    var nd = new GameObject("pb_gun");
                    nd.transform.SetParent(p.transform, false);
                    PropBody.BuildParts(nd.transform, GunParts(wid, TeamCol[Math.Max(0, p.Team) % 2], true), new PhysicsMaterial());
                    nd.transform.localPosition = new Vec3(0.36f, 0.28f, -0.32f).ToUnity();
                    g = (nd, wid);
                    _gunGos[p.Eid] = g;
                }
                bool isOut = st != null && (st.Fl & 1) != 0;
                // rig part (c): the two-handed hold (pb_grip.gd) and BIG HEAD (_scale_head) on a body with a character rig
                PbGrip? grip = null;
                if (p.Rig != null)
                {
                    grip = p.GetComponent<PbGrip>() ?? p.gameObject.AddComponent<PbGrip>();
                    grip.Body = p;
                    grip.Gun = g.Go.transform;
                    grip.Kind = wid;
                    bool shown = st != null && !isOut && (p.NetFlags & 1) == 0;
                    grip.Active = shown && p.Knocked <= 0.0;
                    double want = Math.Asin(Math.Clamp(st != null ? st.Ay : 0.0, -1.0, 1.0));
                    if (kv.Key == Game.Net.MyId && Gs.RigImpl != null)
                        want = Math.Asin(Math.Clamp(Gs.RigImpl.Aim().Y, -1.0, 1.0));   // my own: the camera, no lag
                    grip.Pitch = GdMath.Lerp(grip.Pitch, want, Math.Clamp(dt * 14.0, 0.0, 1.0));
                    grip.HeadWant = p.Team >= 0 && p.Team < 2 && C.ClHeads[p.Team] ? PbGrip.BigHead : 1.0;
                }
                g.Go.SetActive(st != null && !isOut && (p.Knocked <= 0.0 || grip == null));   // (knocked flat: the marker is out of your hands)
                bool crouch = st != null && (st.Fl & 4) != 0 && !isOut;
                g.Go.transform.localPosition = new Vec3(0.36f, crouch ? -0.05f : 0.28f, -0.32f).ToUnity();
                // paintball.gd:2458-2465: the crouch pose through the body's anim_override (taken off when standing)
                if (crouch && p.Knocked <= 0.0)
                {
                    string anim = p.Anim.Speed > 0.6 ? "crouch-walk" : "crouch";
                    if (!(p.Meta.TryGetValue("anim_override", out var ov) && ov as string == anim))
                        p.Meta["anim_override"] = anim;
                }
                else if (p.Meta.ContainsKey("anim_override"))
                    p.Meta.Remove("anim_override");
            }
        }

        partial void ViewBuildImpl() { }

        partial void ViewCleanupImpl()
        {
            ClearMarksImpl();
            foreach (var f in Flying)
            {
                if (f.Ball != null) UnityEngine.Object.Destroy(f.Ball);
                if (f.Streak != null) UnityEngine.Object.Destroy(f.Streak);
            }
            Flying.Clear();
        }

        /// <summary>paintball.gd:2371-2470 _process.</summary>
        partial void ViewFrameImpl(double dt)
        {
            if (Map == null)
                return;
            if (Lab == "paintball_sfx_client" && !Game.IsServer)
            {
                _labRepT -= dt;
                if (_labRepT <= 0.0)
                {
                    _labRepT = 0.5;
                    var parts = new List<string>();
                    foreach (var kv in Heard) parts.Add(kv.Key + "=" + kv.Value);
                    Game.Net.ToServer(new PbLabHeardMsg { Tally = string.Join(";", parts) }, SmuckoDome.Core.Net.Delivery.Reliable);
                }
            }
            TickFlights(dt);
            TickGuns(dt);
            if (Game.IsServer && ((GameSession)Game).Sampler == null && ((GameSession)Game).LocalBot == null)
                PbLocal(PoseB);   // (a hand-ticked host has no input sampler: its marker still runs, for the labs' poses)
            LocalShooter(dt);
        }

        double _labRepT;

        partial void ViewStateImpl() { }
        partial void ViewOutImpl() => UiOutT = UnityEngine.Time.realtimeSinceStartupAsDouble;
    }
}
