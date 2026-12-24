using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using WorldText = SmuckoDome.Game.World.WorldText;
using Audio = SmuckoDome.Game.Audio.AudioSystem;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-32 / 33, scripts/modes/lunch_feel.gd 1-545: Lunch Wars' combat feel, client presentation only (nothing here
    /// changes the game). From the relays (LunchWarsMode.ClientFx; the host's own window gets the same calls):
    /// hit flash (white, orange on a crit), hit stop (~70 ms when you're in it), squash on toys, sparks and a pop, the
    /// impact sound by what was hit, numbers that punch in (white, orange "!" crit, violet ability, gold killing blow, red
    /// on yourself), the hurt edge, screen shake on big hits only (trauma squared), the cast ring in the hero's colour,
    /// ground telegraph lines, the KO callout banner.
    /// Placeholder looks (primitives, the built-in font); the hurt edge and the banner are data the HUD draws
    /// (LW-34..38: Hurt, Banner*). Not here yet: the target ring and local swing (612-690) and the toy models'
    /// walk / idle (546-611: TOY_MODELS aren't imported). Settings > Video > Screen effects is FxScale (1 = "full").
    /// </summary>
    public sealed class LunchFeel : MonoBehaviour
    {
        public const double FLASH_T = 0.08, STOP_T = 0.07, SQUASH_T = 0.16, NUM_T = 1.6, SHAKE_MAX = 0.35, NEAR = 40.0;
        public static readonly Rgba C_CRIT = new Rgba(1.0f, 0.55f, 0.15f), C_ABIL = new Rgba(0.78f, 0.55f, 1.0f),
            C_KILL = new Rgba(1.0f, 0.85f, 0.2f), C_HURT = new Rgba(1.0f, 0.3f, 0.25f), C_PLAIN = new Rgba(1f, 0.95f, 0.75f), C_TOWER = new Rgba(0.6f, 0.85f, 1.0f);

        public LunchWarsMode M = null!;
        /// <summary>video.gd screen_fx: 1 full, 0.4 reduced, 0 off (shake only).</summary>
        public static double FxScale => SmuckoDome.Game.UI.UserSettings.FxScale;   // (Settings > Video > Screen effects)
        /// <summary>lunch_feel.gd stats (labs / screenshots).</summary>
        public readonly GdDict<string, long> Stats = new GdDict<string, long> { ["hits"] = 0, ["flashes"] = 0, ["stops"] = 0, ["shakes"] = 0, ["nums"] = 0, ["callouts"] = 0, ["casts"] = 0, ["lines"] = 0 };
        public double Trauma, Hurt;
        SmuckoDome.Game.World.CalmLamp _hurt;
        /// <summary>How visible the red edge is, 0..1.</summary>
        public float HurtLit;
        /// <summary>The KO banner for the HUD: the word, both kids (name, hero, team), how long it has shown (-1 = none).</summary>
        public string BannerWord = "", BannerA = "", BannerB = "";
        public int BannerAh = -1, BannerBh = -1, BannerTeam;
        public double BannerT = -1.0;
        /// <summary>The numbers shown now (text, colour) and the live sparks / lines (labs).</summary>
        public readonly List<(string Text, Rgba C)> NumsShown = new List<(string, Rgba)>();
        public int SparksLive => _sparks.Count;
        public int LinesLive => _lines.Count;

        Transform _root = null!;
        readonly Dictionary<int, (double Until, List<(Renderer R, Material[] Saved)> Saved)> _flash = new Dictionary<int, (double, List<(Renderer, Material[])>)>();
        readonly List<(AnimationState S, float Speed, double Until)> _stops = new List<(AnimationState, float, double)>();
        readonly Dictionary<int, (Transform Node, double T, double Amt, List<(Transform C, Vector3 S)> Base)> _squash = new Dictionary<int, (Transform, double, double, List<(Transform, Vector3)>)>();
        sealed class Spark { public GameObject Go = null!; public Vector3 V; public double T, Life, Ring, Base; public bool Pop, Fade; public Rgba C; }
        readonly List<Spark> _sparks = new List<Spark>();
        sealed class Num { public WorldText L = null!; public double T, Base, Dx; }
        readonly List<Num> _nums = new List<Num>();
        sealed class Line { public GameObject Go = null!; public double Born, Dur; public Rgba C; }
        readonly List<Line> _lines = new List<Line>();
        readonly Dictionary<Rgba, Material> _mats = new Dictionary<Rgba, Material>();
        double Now => Time.realtimeSinceStartupAsDouble;
        static readonly System.Random Rnd = new System.Random();
        static float Rf(double a, double b) => (float)(a + Rnd.NextDouble() * (b - a));

        public static LunchFeel Attach(LunchWarsMode m)
        {
            var f = m.gameObject.AddComponent<LunchFeel>();
            f.M = m;
            f._root = new GameObject("LunchFeel").transform;
            f._root.SetParent(m.transform, false);
            m.ClientFx += f.OnFx;
            return f;
        }

        /// <summary>lunch_feel.gd 680-689 _exit_tree: the camera back where the rig puts it, every flash off, squashes undone.</summary>
        void OnDestroy()
        {
            if (M != null)
            {
                M.ClientFx -= OnFx;
                if (M.Game?.Rig is SmuckoDome.Game.Camera.CameraRig rig && rig != null)
                    rig.ShakeOffset = Vector2.zero;
            }
            foreach (var f in _flash.Values)
                foreach (var (r, saved) in f.Saved)
                    if (r != null)
                        r.sharedMaterials = saved;
            _flash.Clear();
            foreach (var s in _squash.Values)
                foreach (var (c, b) in s.Base)
                    if (c != null)
                        c.localScale = b;
            _squash.Clear();
            foreach (var (st, speed, _) in _stops)
                if (st != null)
                    st.speed = speed;
            _stops.Clear();
        }

        /// <summary>The relays this draws (lunch_ui.gd hands these four to the feel).</summary>
        public void OnFx(string kind, object? rec)
        {
            switch (rec)
            {
                case LwHitMsg h when kind == "hit": Hit(h.Kind, h.Id, h.At, h.Amount, h.Flags, h.By, h.Victim); break;
                case LwCastMsg c when kind == "cast": CastRing(c.Pid, c.Slot, c.At, c.C); break;
                case LwLineMsg l when kind.StartsWith("line:"): DrawLine(l.From, l.To, l.Width, l.Dur, l.Kind); break;
                case LwCalloutMsg o when kind == "callout": Callout(o.Word, o.An, o.Ah, o.Bn, o.Bh, o.Team, o.Killer, o.Victim); break;
            }
        }

        int MyId => M.Game.Net.MyId;

        EntityBase? NodeOf(int kind, int id)
        {
            if (kind == 0)
                return M.Game.PlayersByPeer.TryGetValue(id, out var p) && p is EntityBase pb && pb.Valid ? pb : null;
            return M.Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid ? eb : null;
        }

        // ------------------------------------------------------------------ hits (lunch_feel.gd 168-218)

        public void Hit(int kind, int id, Vec3 at, long amount, int flags, int byPid, int victim)
        {
            int me = MyId;
            bool mine = byPid == me && me != 0, onMe = victim == me && me != 0;
            M.Game.PlayersByPeer.TryGetValue(me, out var meBody);
            if (!mine && !onMe && (meBody == null || !meBody.Valid || Vec3.Distance(meBody.Position, at) > NEAR))
                return;
            Stats["hits"] += 1;
            bool crit = (flags & LunchHeroes.HF_CRIT) != 0, abil = (flags & LunchHeroes.HF_ABIL) != 0, kill = (flags & LunchHeroes.HF_KILL) != 0;
            bool big = (flags & LunchHeroes.HF_BIG) != 0, tower = (flags & LunchHeroes.HF_TOWER) != 0;
            var n = NodeOf(kind, id);
            if (n != null)
            {
                at = n.transform.position.ToGd();   // (Interp.drawn_pos)
                Flash(n, crit ? C_CRIT : new Rgba(1, 1, 1), FLASH_T * (crit || kill ? 1.5 : 1.0));
                if (kind == 1)
                    Squash(n.transform, crit || kill ? 1.6 : 1.0);
            }
            var mid = at + Vec3.UnitY * (kind == 0 ? 0.7f : 0.4f);
            var c = crit ? C_CRIT : (abil ? C_ABIL : (tower ? C_TOWER : C_PLAIN));
            Sparks(mid, c, crit || kill ? 9 : 5, crit || kill ? 1.4 : 1.0);
            double loud = mine || onMe ? 1.0 : 0.55;
            if (!M.Game.Roster.Dedicated)
            {
                if (crit || kill)
                    Audio.At("impact_heavy", mid, 1.1 * loud, crit ? 1.1 : 0.9);
                else if (kind == 0)
                    Audio.At("oof", mid, 0.7 * loud, 1.0);
                else
                    Audio.At("impact_light", mid, 0.8 * loud, 1.1);
            }
            if (mine || onMe)
            {
                double tStop = STOP_T * (crit || kill ? 1.6 : 1.0);
                HitStop(n, tStop);
                if (mine && M.Game.PlayersByPeer.TryGetValue(byPid, out var att) && att is EntityBase ab)
                    HitStop(ab, tStop);
            }
            if (mine)
                Number(mid, amount + (crit ? "!" : ""), kill ? C_KILL : c, crit ? 1.45 : (kill ? 1.25 : 1.0));
            if (onMe)
            {
                Number(mid + new Vec3(0.35f, 0.2f, 0f), "-" + amount, C_HURT, 0.85);
                double mx = Math.Max(1, M.R.Cs != null ? ClientMaxHp(me) : 250);
                Hurt = Math.Clamp(Hurt + 0.25 + 2.0 * amount / mx, 0.0, 0.9);
            }
            if (onMe && (big || tower || kill))
                Shake(kill ? 0.35 : 0.22);
            else if (mine && (crit || kill || (big && abil)))
                Shake(crit ? 0.1 : 0.2);
        }

        /// <summary>lunch_wars.gd 4624-4633 client_max_hp: the hero and level from the slow channel, items' HP.</summary>
        int ClientMaxHp(int pid)
        {
            if (M.R.Cs == null || !M.R.Cs.Kids.TryGetValue(pid, out var k) || k.H < 0 || k.H >= LunchHeroes.HEROES.Length)
                return 250;
            var h = LunchHeroes.HEROES[k.H];
            double mx = h.Hp + h.Hpl * (k.Lv - 1);
            foreach (int i in k.It)
                if (i > 0 && i - 1 < LunchItems.Order.Length && LunchItems.Items.TryGetValue(LunchItems.Order[i - 1], out var it))
                    mx += it.Stats.Get("hp", 0.0);
            return (int)mx;
        }

        Material Mat(Rgba c, bool add = false)
        {
            var key = new Rgba(c.R, c.G, c.B, add ? -c.A : c.A);
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            var col = new Color(c.R, c.G, c.B, c.A);
            m = SmuckoDome.Game.World.Mats.Unlit(col, "lunch_feel", false, add && c.A < 1f);
            if (c.A < 1f)
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 2;
            return _mats[key] = m;
        }

        /// <summary>lunch_feel.gd 221-238 flash: an extra pass in c over every visible mesh of n for secs. (Reduce flashing: only counted; the
        /// number, the sound and the health bar say it.)</summary>
        public void Flash(EntityBase n, Rgba c, double secs)
        {
            Stats["flashes"] += 1;
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
                return;
            int key = n.GetInstanceID();
            var mat = Mat(new Rgba(c.R, c.G, c.B, 0.55f), true);
            if (_flash.TryGetValue(key, out var f))
            {
                _flash[key] = (Now + secs, f.Saved);
                return;
            }
            var saved = new List<(Renderer, Material[])>();
            foreach (var r in n.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is ParticleSystemRenderer)
                    continue;
                var mats = r.sharedMaterials;
                saved.Add((r, mats));
                var nm = new Material[mats.Length + 1];
                mats.CopyTo(nm, 0);
                nm[mats.Length] = mat;
                r.sharedMaterials = nm;
            }
            _flash[key] = (Now + secs, saved);
        }

        /// <summary>lunch_feel.gd 241-250 hit_stop: the playing animations of n freeze for secs.</summary>
        public void HitStop(EntityBase? n, double secs)
        {
            if (n == null)
                return;
            foreach (var a in n.GetComponentsInChildren<Animation>(false))
                foreach (AnimationState s in a)
                    if (a.IsPlaying(s.name) && s.speed != 0f)
                    {
                        _stops.Add((s, s.speed, Now + secs));
                        s.speed = 0f;
                        Stats["stops"] += 1;
                    }
        }

        /// <summary>lunch_feel.gd 253-263 squash: a toy's children squash and spring back over SQUASH_T.</summary>
        public void Squash(Transform n, double amt)
        {
            int key = n.GetInstanceID();
            if (_squash.TryGetValue(key, out var s))
            {
                _squash[key] = (s.Node, 0.0, Math.Max(s.Amt, amt), s.Base);
                return;
            }
            var bs = new List<(Transform, Vector3)>();
            foreach (Transform ch in n)
                if (ch.GetComponentInChildren<Collider>(true) == null && ch.GetComponent<WorldText>() == null)   // (looks only: never a collider, the game's shape)
                    bs.Add((ch, ch.localScale));
            _squash[key] = (n, 0.0, amt, bs);
        }

        GameObject Prim(PrimitiveType t, Vec3 at, float size, Material mat)
        {
            var go = SmuckoDome.Game.World.Mats.Prim(t);
            var col = go.GetComponent<Collider>();
            if (col != null)
                DestroyImmediate(col);   // (now: a queued Destroy leaves it in the physics for the rest of the frame, and labs tick ~120 steps a frame)
            go.transform.SetParent(_root, false);
            go.transform.position = at.ToUnity();
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>lunch_feel.gd 266-286 sparks: count cubes flung out (gravity 12) and a pop on top. (Reduce flashing: slower, dim, no pop, six bursts within two seconds.)</summary>
        public void Sparks(Vec3 at, Rgba c, int count, double size, bool always = false)
        {
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            if (_sparks.Count > 160 || (calm && !always && !_bursts.Take(Time.time)))   // (calm: in a big fight not every hit throws some)
                return;
            var mat = calm ? Mat(new Rgba(c.R * 0.7f, c.G * 0.7f, c.B * 0.7f, c.A)) : Mat(c, true);
            for (int i = 0; i < count; i++)
            {
                var v = new Vector3(Rf(-1, 1), Rf(0.2, 1.2), Rf(-1, 1)).normalized * (calm ? Rf(1.5, 2.8) : Rf(3.0, 5.5)) * (float)size;
                _sparks.Add(new Spark { Go = Prim(PrimitiveType.Cube, at, 0.07f * (float)size, mat), V = v, Life = calm ? Rf(0.6, 0.9) : Rf(0.16, 0.26) });
            }
            if (!calm)
                _sparks.Add(new Spark { Go = Prim(PrimitiveType.Sphere, at, 0.32f * (float)size, Mat(new Rgba(c.R, c.G, c.B, 0.4f), true)), Life = 0.14, Pop = true });
        }

        readonly SmuckoDome.Game.World.CalmBudget _bursts = new SmuckoDome.Game.World.CalmBudget(6);

        /// <summary>lunch_feel.gd 289-299 trail: a puff left behind a flying shot (fades in 0.18 s).</summary>
        public void Trail(Vec3 at, Rgba c, double size)
        {
            if (_sparks.Count > 200)
                return;
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            var go = Prim(PrimitiveType.Sphere, at, 0.14f * (float)size, calm ? Mat(new Rgba(c.R, c.G, c.B, 0.3f)) : Mat(new Rgba(c.R, c.G, c.B, 0.5f), true));
            _sparks.Add(new Spark { Go = go, Life = calm ? 0.6 : 0.18, Fade = true, Base = 0.14 * size });
        }

        /// <summary>lunch_feel.gd 302-319 number: a billboard number that punches in, drifts up and fades in 1 s.</summary>
        public void Number(Vec3 at, string txt, Rgba c, double size)
        {
            if (_nums.Count > 40)
                return;
            // lunch_feel.gd 305-317: billboard, no depth test, fixed size (pixel 0.0009 x size), outline 10
            var l = WorldText.Make(_root, txt, Vector3.zero, 36, new Color(c.R, c.G, c.B, 1f), true, 0.0009 * size, 10, new Color(0.12f, 0.04f, 0.06f), "num " + txt);
            l.Overlay = true;
            l.FixedSize = true;
            l.transform.position = (at + new Vec3(Rf(-0.35, 0.35), 0.45f, Rf(-0.35, 0.35))).ToUnity();
            _nums.Add(new Num { L = l, Base = 0.0009 * size, Dx = Rf(-0.6, 0.6) });
            NumsShown.Add((txt, c));
            Stats["nums"] += 1;
        }

        /// <summary>lunch_feel.gd 322-327 shake (trauma; screen effects off: none).</summary>
        public void Shake(double amt)
        {
            double k = FxScale;
            if (k <= 0.0)
                return;
            Trauma = Math.Min(1.0, Trauma + amt * k);
            Stats["shakes"] += 1;
        }

        /// <summary>lunch_feel.gd 332-351 cast_ring: a ring in the hero's colour bursts out along the ground (an ultimate:
        /// two, bigger, and a shake for the caster), with sparks.</summary>
        public void CastRing(int pid, int slot, Vec3 at, Rgba c)
        {
            bool ult = slot == 3, calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            for (int k = 0; k < (ult ? 2 : 1); k++)
            {
                var go = Prim(PrimitiveType.Cylinder, new Vec3(at.X, at.Y - 0.75f + 0.1f, at.Z), 1f, Mat(new Rgba(c.R, c.G, c.B, calm ? 0.22f : 0.5f), true));
                go.transform.localScale = new Vector3(0.3f, 0.01f, 0.3f);
                go.SetActive(k == 0);
                _sparks.Add(new Spark { Go = go, T = -0.08 * k, Life = calm ? (ult ? 1.4 : 1.1) : ult ? 0.55 : 0.35, Ring = ult ? 3.0 : 1.8 });
            }
            Sparks(at + Vec3.UnitY * 0.4f, c.Lerp(new Rgba(1, 1, 1), 0.3f), ult ? 10 : 5, ult ? 1.2 : 0.9, ult);
            Stats["casts"] += 1;
            if (ult && pid == MyId)
                Shake(0.18);
        }

        /// <summary>lunch_feel.gd 354-367 line: a ground telegraph from `from` to `to` (red for "warn"), pulsing for dur.</summary>
        public void DrawLine(Vec3 from, Vec3 to, double width, double dur, string kind)
        {
            float len = new System.Numerics.Vector2(to.X - from.X, to.Z - from.Z).Length();
            var c = kind == "warn" ? new Rgba(1.0f, 0.3f, 0.2f, 0.4f) : new Rgba(1, 1, 1, 0.3f);
            var mid = (from + to) * 0.5f;
            var go = Prim(PrimitiveType.Cube, new Vec3(mid.X, 0.07f, mid.Z), 1f, Mat(c));
            go.transform.localScale = new Vector3((float)width, 0.03f, Math.Max(0.01f, len));
            var dir = new Vec3(to.X - from.X, 0, to.Z - from.Z).ToUnity();
            if (dir.sqrMagnitude > 1e-6f)
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            _lines.Add(new Line { Go = go, Born = Now, Dur = dur, C = c });
            Stats["lines"] += 1;
        }

        /// <summary>lunch_feel.gd 370-400 callout: the KO banner (the HUD draws it from Banner*), its sound, and a shake
        /// (and coins) when you're the killer or the victim.</summary>
        public void Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim)
        {
            Stats["callouts"] += 1;
            BannerWord = word;
            BannerA = an;
            BannerAh = ah;
            BannerB = bn;
            BannerBh = bh;
            BannerTeam = team;
            BannerT = 0.0;
            bool snd = !M.Game.Roster.Dedicated;
            if (snd)
                Audio.Ui(word != "KO" ? "announce_big" : "announce", 0.8);
            int me = MyId;
            if (killer == me || victim == me)
            {
                Shake(0.3);
                if (killer == me && snd)
                    Audio.Ui("slot_coins", 0.7);
            }
        }

        // ------------------------------------------------------------------ the target ring (lunch_feel.gd 612-677)

        /// <summary>What the ring sits under now (-1 none) and where (holder of the ring's position, Godot space).</summary>
        public int TargetEid = -1;
        public Vec3 RingAt;
        GameObject? _ring;

        /// <summary>lunch_feel.gd 668-677 _score: within r and deg of the aim (anything within 0.8 m counts as straight
        /// ahead); lower is better (the angle plus twice the distance); 1e9 = out.</summary>
        public static double Score(Vec3 pos, Vec3 fa, Vec3 at, double r, double deg)
        {
            var to = new Vec3(at.X - pos.X, 0, at.Z - pos.Z);
            double d = to.Length();
            if (d > r)
                return 1e9;
            double ang = d < 0.8 ? 0.0 : Math.Acos(Math.Clamp(Vec3.Dot(fa, to / (float)d), -1.0, 1.0)) * 180.0 / Math.PI;
            if (ang > deg)
                return 1e9;
            return ang + d * 2.0;
        }

        /// <summary>lunch_feel.gd 627-650: the basic attack's target the way the server picks it (target_at_aim): enemy
        /// kids within the hero's reach + 0.4 first, then the enemy toys within reach + half their radius; inside 50
        /// degrees of the aim for melee, 18 for throws. Returns the eid, or -1.</summary>
        public static int PickTarget(Vec3 pos, Vec3 aim, double rng, bool ranged,
            IEnumerable<(int Eid, Vec3 Pos)> kids, IEnumerable<(int Eid, Vec3 Pos, double Radius)> toys)
        {
            var fa = new Vec3(aim.X, 0, aim.Z);
            fa = fa.LengthSquared() > 0f ? Vec3.Normalize(fa) : new Vec3(0, 0, -1);
            double deg = ranged ? 18.0 : 50.0;
            int best = -1;
            double bs = 1e9;
            foreach (var (eid, p) in kids)
            {
                double sc = Score(pos, fa, p, rng + 0.4, deg);
                if (sc < bs) { bs = sc; best = eid; }
            }
            if (best >= 0)
                return best;
            foreach (var (eid, p, r) in toys)
            {
                double sc = Score(pos, fa, p, rng + r * 0.5, deg);
                if (sc < bs) { bs = sc; best = eid; }
            }
            return best;
        }

        /// <summary>lunch_feel.gd 655-667, the local swing on the press (pure): a fresh press of the attack (slap) with the
        /// cooldown over and nothing held starts the swing now (a client's server swing is a round trip later); the
        /// cooldown is 0.9 x the hero's attack time; the pose comes off after 0.22 s.</summary>
        public sealed class Swing
        {
            public double Cd, Off;
            bool _was;

            /// <summary>Returns +1 when the swing starts this frame, -1 when its pose ends, 0 otherwise.</summary>
            public int Tick(double dt, bool slap, bool free, double acd)
            {
                int o = 0;
                Cd -= dt;
                if (slap && !_was && Cd <= 0.0 && free)
                {
                    Cd = acd * 0.9;
                    Off = 0.22;
                    o = 1;
                }
                _was = slap;
                if (o == 0 && Off > 0.0)
                {
                    Off -= dt;
                    if (Off <= 0.0)
                        o = -1;
                }
                return o;
            }
        }

        public const string SWING_POSE = "attack-melee-right";
        public readonly Swing LocalSwing = new Swing();
        /// <summary>(labs) swings started on the press.</summary>
        public int LocalSwings;

        /// <summary>The local swing on this window's own body (a remote client only, not under the free mouse).</summary>
        void SwingTick(IPlayer mb, LunchHero h, double dt)
        {
            bool slap = (M.LocalBits & SmuckoDome.Core.Net.Buttons.Slap) != 0 && !M.CursorMode && !M.Game.IsServer;
            int s = LocalSwing.Tick(dt, slap, mb.GrabTarget == null, h.Acd);
            if (!(mb is PlayerBody pb))
                return;
            if (s > 0)
            {
                pb.Meta["anim_override"] = SWING_POSE;
                LocalSwings++;
            }
            else if (s < 0 && pb.Meta.TryGetValue("anim_override", out var ov) && ov as string == SWING_POSE)
                pb.Meta.Remove("anim_override");
        }

        /// <summary>lunch_feel.gd 615-667 _target_tick: the ring (your hero from the client state, the enemy kids (not down)
        /// and the enemy team's toys) and the local swing on the press.</summary>
        void TargetTick()
        {
            TargetEid = -1;
            int me = MyId;
            if (M.R.Cs == null || !M.R.Cs.Kids.TryGetValue(me, out var k) || k.H < 0 || k.H >= LunchHeroes.HEROES.Length
                || !M.Game.PlayersByPeer.TryGetValue(me, out var mb) || mb == null || !mb.Valid || (mb.NetFlags & 2) != 0 || M.Game.Rig == null)
            {
                if (_ring != null) _ring.SetActive(false);
                return;
            }
            var h = LunchHeroes.HEROES[k.H];
            SwingTick(mb, h, Time.deltaTime);
            int foe = 1 - k.T;
            var kids = new List<(int, Vec3)>();
            foreach (var kv in M.Game.PlayersByPeer)
            {
                var q = kv.Value;
                if (q == null || !q.Valid || kv.Key == me || (q.NetFlags & 2) != 0)
                    continue;
                int qt = M.R.Cs.Kids.TryGetValue(kv.Key, out var qk) ? qk.T : -1;
                if (qt == foe)
                    kids.Add((q.Eid, q.Position));
            }
            var toys = new List<(int, Vec3, double)>();
            string tn = LunchRules.TEAM_NAMES[foe];
            IEnumerable<int> ids = M.R.Toys.Count > 0 ? M.R.Toys.Keys() : M.ToyHp.Keys();
            foreach (int eid in ids)
                if (M.Game.Entities.TryGetValue(eid, out var e) && e is PropBody pb && pb.Valid && pb.PName.StartsWith(tn))
                    toys.Add((eid, pb.Position, pb.Radius));
            TargetEid = PickTarget(mb.Position, M.Game.Rig.Aim(), h.Rng, h.Ranged, kids, toys);
            if (TargetEid < 0 || !M.Game.Entities.TryGetValue(TargetEid, out var t) || t == null)
            {
                TargetEid = -1;
                if (_ring != null) _ring.SetActive(false);
                return;
            }
            bool kid = t is PlayerBody;
            double drop = kid ? 0.9 : (t is PropBody tp ? tp.Radius * 0.7 : 0.35);
            RingAt = new Vec3(t.Position.X, (float)Math.Max(0.06, t.Position.Y - drop), t.Position.Z);
            if (_ring == null)
            {
                _ring = Prim(PrimitiveType.Cylinder, RingAt, 1f, Mat(new Rgba(1.0f, 0.25f, 0.2f, 0.85f)));
                _ring.transform.localScale = new Vector3(1.2f, 0.01f, 1.2f);
            }
            _ring.SetActive(true);
            _ring.transform.position = RingAt.ToUnity();
        }

        // ------------------------------------------------------------------ per frame (lunch_feel.gd 436-541)

        void Update() => Tick(Time.deltaTime);

        public void Tick(double dt)
        {
            double now = Now;
            foreach (var key in new List<int>(_flash.Keys))
                if (now >= _flash[key].Until)
                {
                    foreach (var (r, saved) in _flash[key].Saved)
                        if (r != null)
                            r.sharedMaterials = saved;
                    _flash.Remove(key);
                }
            for (int i = _stops.Count - 1; i >= 0; i--)
                if (now >= _stops[i].Until)
                {
                    if (_stops[i].S != null)
                        _stops[i].S.speed = _stops[i].Speed;
                    _stops.RemoveAt(i);
                }
            foreach (var key in new List<int>(_squash.Keys))
            {
                var s = _squash[key];
                double t = s.T + dt;
                double f = Math.Clamp(t / SQUASH_T, 0.0, 1.0);
                float k = SmuckoDome.Game.Feel.Flashing.Reduced ? 0f : (float)(Math.Sin(f * Math.PI) * 0.2 * s.Amt * (1.0 - f * 0.5));
                foreach (var (c, b) in s.Base)
                    if (c != null)
                        c.localScale = Vector3.Scale(b, new Vector3(1f + k, 1f - k, 1f + k));
                if (f >= 1.0 || s.Node == null)
                {
                    foreach (var (c, b) in s.Base)
                        if (c != null)
                            c.localScale = b;
                    _squash.Remove(key);
                }
                else
                    _squash[key] = (s.Node, t, s.Amt, s.Base);
            }
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var sp = _sparks[i];
                sp.T += dt;
                double f2 = sp.T / sp.Life;
                if (f2 >= 1.0 || sp.Go == null)
                {
                    if (sp.Go != null)
                        Destroy(sp.Go);
                    _sparks.RemoveAt(i);
                    continue;
                }
                var tr = sp.Go.transform;
                if (sp.Ring > 0.0)
                {
                    double rf = Math.Max(0.0, f2);
                    sp.Go.SetActive(sp.T >= 0.0);
                    float d = (float)(0.3 + sp.Ring * rf) * 2f;
                    tr.localScale = new Vector3(d, 0.01f, d);
                }
                else if (sp.Fade)
                    tr.localScale = Vector3.one * (float)(sp.Base * (1.0 - f2));
                else if (sp.Pop)
                    tr.localScale = Vector3.one * 0.32f * (float)(0.6 + f2);
                else
                {
                    sp.V += Vector3.down * (SmuckoDome.Game.Feel.Flashing.Reduced ? 5f : 12f) * (float)dt;
                    tr.position += sp.V * (float)dt;
                    tr.localScale = Vector3.one * 0.07f * (float)(1.0 - f2);
                }
            }
            bool soft = SmuckoDome.Game.Feel.Flashing.Reduced;
            double numT = soft ? NUM_T : 1.0;
            var cam = Camera.main;
            for (int i = _nums.Count - 1; i >= 0; i--)
            {
                var nm = _nums[i];
                nm.T += dt;
                if (nm.L == null || nm.T > numT)
                {
                    if (nm.L != null)
                        Destroy(nm.L.gameObject);
                    _nums.RemoveAt(i);
                    continue;
                }
                double punch = soft ? 1.0 : 1.0 + 0.8 * Math.Max(0.0, 1.0 - nm.T / 0.12);
                nm.L.PixelSize = nm.Base * punch;
                nm.L.transform.position += new Vector3((float)(nm.Dx * dt), (float)((soft ? Math.Max(0.2, 1.1 - nm.T * 0.9) : 1.6 - nm.T * 1.4) * dt), 0f);
                var col = nm.L.Color;
                col.a = (float)(soft ? Math.Clamp(0.35 + nm.T / 0.5, 0.0, 1.0) * Math.Clamp((NUM_T - nm.T) / 0.6, 0.0, 1.0) : Math.Clamp((1.0 - nm.T) / 0.35, 0.0, 1.0));
                nm.L.Color = col;
            }
            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                var ln = _lines[i];
                double f3 = (now - ln.Born) / Math.Max(1e-3, ln.Dur);
                if (f3 >= 1.0 || ln.Go == null)
                {
                    if (ln.Go != null)
                        Destroy(ln.Go);
                    _lines.RemoveAt(i);
                }
            }
            // camera shake (trauma squared: small hits barely move it)
            var rig = M.Game.Rig as SmuckoDome.Game.Camera.CameraRig;
            if (Trauma > 0.0)
            {
                float a = soft ? 0f : (float)(Trauma * Trauma * SHAKE_MAX);   // (Reduce flashing: the picture doesn't tremble)
                if (rig != null)
                    rig.ShakeOffset = new Vector2(Rf(-a, a), Rf(-a, a) * 0.7f);
                Trauma = Math.Max(0.0, Trauma - dt * 1.8);
            }
            else if (rig != null && rig.ShakeOffset != Vector2.zero)
                rig.ShakeOffset = Vector2.zero;
            HurtLit = _hurt.Step(Hurt > 0.05, (float)dt);   // (hits in a row: one steady red edge)
            Hurt = Math.Max(0.0, Hurt - dt * 1.6);
            TargetTick();
            if (BannerT >= 0.0)
            {
                BannerT += dt;
                if (BannerT > 2.6)
                    BannerT = -1.0;
            }
        }
    }
}
