using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>A casino table as the machine buttons see it (table.gd: on_button, button_enabled, owner_of, shared_place).</summary>
    public interface ICasinoHandler
    {
        string Id { get; }
        void OnButton(int pid, string bid);
        bool ButtonEnabled(int pid, string bid);
        /// <summary>table.gd owner_of: who a place belongs to right now (0 = nobody): nobody else may enter it.</summary>
        long OwnerOf(string place);
        /// <summary>buttons.gd _free: a place several players share (the bar rail, a stand).</summary>
        bool SharedPlace(string place);
    }

    /// <summary>The picker on a casino button (physics layer 23, as the world buttons'; this tag tells them apart).</summary>
    public sealed class CasinoBtnTag : MonoBehaviour
    {
        public string Key = "";
    }

    /// <summary>
    /// S-CBTN, scripts/lobby/casino/buttons.gd (the server half, P4-CAS-14 / 15): the casino's machine buttons, apart from
    /// the yard's world buttons as the owner wants. A button is a cap on a machine with a picker on physics layer 23 that
    /// nothing collides with; buttons belong to PLACES ("s2.hit" is place "s2" at blackjack; a table without prefixes is
    /// one place). ENTER TO PLAY: you enter a place first (aim-and-LEFT-CLICK its PLAY zone, s_enter), and only that place's
    /// buttons press; a place with a prefix holds one player, and a place someone owns (their hand, their machine) stays
    /// theirs while they step back (fair play). press() is the one way a press is checked: the button exists, you are
    /// under RATE presses a second, in that place, within REACH of it with a clear line from your head (other players
    /// and loose props never block it), and the table says it is enabled. Space (s_leave), walking away, a teleport or
    /// leaving the game takes you out. The client half (hover, outline, label, camera) is the PC's (CAS-15 / CAS-23).
    /// </summary>
    public sealed partial class CasinoButtons
    {
        public const double Reach = ButtonRules.Reach, EnterReach = Reach + 0.5, Away = Reach + 1.6, AwayServer = Reach + 2.6, Eye = 0.65;
        public const int Rate = ButtonRules.Rate;

        public sealed class Btn
        {
            public string Tid = "", Bid = "", Label = "";
            public GameObject Root = null!;
            public Vec3 Size;
            public bool Sphere;
            /// <summary>A round cap: its outline is round too.</summary>
            public bool Round;
            /// <summary>The drawn cap (null where nothing draws): the client half dips it and dims it.</summary>
            public GameObject? Cap;
            /// <summary>The glyph on the cap (null: none, or nothing draws).</summary>
            public WorldText? Glyph;
            public Rgba Color;
        }

        readonly Casino _c;
        IGame G => _c.Game;
        public readonly Dictionary<string, ICasinoHandler> Handlers = new Dictionary<string, ICasinoHandler>();
        public readonly GdDict<string, Btn> All = new GdDict<string, Btn>();
        /// <summary>"tid|place" -&gt; the keys of its buttons (every peer; built in Add).</summary>
        public readonly GdDict<string, List<string>> Places = new GdDict<string, List<string>>();
        public readonly GdDict<string, CasinoKeypad> Keypads = new GdDict<string, CasinoKeypad>();
        /// <summary>Server: pid -&gt; the machine they entered.</summary>
        public readonly GdDict<int, (string Tid, string Place)> Inside = new GdDict<int, (string, string)>();
        /// <summary>Every peer: pid -&gt; {tid: bid} of their last press there (where a win pops up).</summary>
        public readonly GdDict<int, GdDict<string, string>> LastBy = new GdDict<int, GdDict<string, string>>();
        public int Pressed, Entered;
        public readonly GdDict<string, int> Refused = new GdDict<string, int>();
        readonly GdDict<int, (int Sec, int N)> _rate = new GdDict<int, (int, int)>();
        readonly GdDict<int, string> _hoverOf = new GdDict<int, string>();
        readonly HashSet<string> _logged = new HashSet<string>();
        readonly RaycastHit[] _hits = new RaycastHit[16];
        double _clock, _awayT;

        public CasinoButtons(Casino c) { _c = c; }

        public static string Key(string tid, string bid) => tid + "|" + bid;

        /// <summary>buttons.gd:110-206 add (the picker; a cap and its glyph colour when something draws). pose: world
        /// (Godot) space, +Y out of the machine.</summary>
        public Btn Add(ICasinoHandler h, string bid, Transform parent, WorldButtonPose pose, ButtonOptions? o = null)
        {
            o ??= new ButtonOptions { Size = new Vec3(0.09f, 0.035f, 0.09f) };
            string tid = h.Id;
            Handlers[tid] = h;
            var root = new GameObject("Btn_" + bid.Replace(".", "_").Replace("/", "_"));
            root.transform.SetParent(parent, false);
            root.transform.position = pose.Position.ToUnity();
            root.transform.rotation = WorldButtonsNode.FaceRot(pose).ToUnity();
            string key = Key(tid, bid);
            string pk = Key(tid, ButtonRules.PlaceOf(bid));
            if (!Places.TryGetValue(pk, out var list))
                Places[pk] = list = new List<string>();
            list.Add(key);
            var e = new Btn
            {
                Tid = tid, Bid = bid, Root = root, Size = o.Size, Sphere = o.Sphere, Color = o.Color,
                Label = (o.Label != "" ? o.Label : (o.Glyph != "" ? o.Glyph : bid) + " BUTTON").ToUpperInvariant(),
            };
            All[key] = e;
            var body = new GameObject("pick");
            body.layer = PhysicsLayers.ButtonPick;
            body.transform.SetParent(root.transform, false);
            if (e.Sphere)
                body.AddComponent<SphereCollider>().radius = o.Size.X * 0.5f + 0.02f;
            else
            {
                body.transform.localPosition = new Vector3(0, o.Size.Y * 0.5f, 0);
                body.AddComponent<BoxCollider>().size = new Vector3(o.Size.X + 0.03f, o.Size.Y + 0.04f, o.Size.Z + 0.03f);
            }
            body.AddComponent<CasinoBtnTag>().Key = key;
            if (o.Visual && Build.Draws)
                e.Cap = Looks.Part(root.transform, o.Round ? PrimitiveType.Cylinder : PrimitiveType.Cube, new Vector3(0, o.Size.Y * 0.5f, 0),
                    o.Round ? new Vector3(o.Size.X, o.Size.Y * 0.5f, o.Size.Z) : new Vector3(o.Size.X, o.Size.Y, o.Size.Z), o.Color);
            if (o.Visual && Build.Draws && o.Glyph != "")
            {
                // buttons.gd:190-205: the glyph lying on the cap (light ink gets a dark rim so it reads on a bright cap)
                float gh = (float)(o.GlyphH > 0 ? o.GlyphH : Math.Min(o.Size.Z * 0.5f, 0.05f));
                var col = o.Color;
                float lum = 0.2126f * col.R + 0.7152f * col.G + 0.0722f * col.B;
                var ink = o.Ink ?? (lum > 0.55f ? new Rgba(0.12f, 0.08f, 0.06f) : new Rgba(1, 1, 0.96f));
                float il = 0.2126f * ink.R + 0.7152f * ink.G + 0.0722f * ink.B;
                var dk = col.Darkened(0.6);
                var g = SmuckoDome.Game.World.WorldText.Make(root.transform, o.Glyph, new Vector3(0, o.Size.Y + 0.0125f, 0), 64, new Color(ink.R, ink.G, ink.B, ink.A),
                    false, gh / 64.0, il < 0.5f ? 0 : 12, new Color(dk.R, dk.G, dk.B), "glyph");
                g.DoubleSided = false;
                g.transform.localRotation = SmuckoDome.Game.World.WorldText.Facing(Vector3.up, Vector3.forward);
                e.Glyph = g;
            }
            return e;
        }

        /// <summary>buttons.gd:253-258 pos_of: the top of the cap (world, Godot space); NaN when there is no such button.</summary>
        public Vec3 PosOf(string key)
        {
            if (!All.TryGetValue(key, out var e) || e.Root == null)
                return new Vec3(float.NaN);
            var t = e.Root.transform;
            return (e.Sphere ? t.position : t.TransformPoint(new Vector3(0, e.Size.Y * 0.5f, 0))).ToGd();
        }

        static bool Finite(Vec3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        /// <summary>buttons.gd:262-267 near: the buttons within reach of a body position (bots pick from these).</summary>
        public List<string> Near(Vec3 pos, double reach = Reach)
        {
            var o = new List<string>();
            foreach (var k in All.Keys())
            {
                var p = PosOf(k);
                if (Finite(p) && Vec3.Distance(p, pos) <= reach)
                    o.Add(k);
            }
            return o;
        }

        /// <summary>buttons.gd:366-371 place_dist: from a position to the nearest button of a place.</summary>
        public double PlaceDist(string pk, Vec3 pos)
        {
            double d = double.PositiveInfinity;
            if (Places.TryGetValue(pk, out var keys))
                foreach (var k in keys)
                {
                    var p = PosOf(k);
                    if (Finite(p))
                        d = Math.Min(d, Vec3.Distance(pos, p));
                }
            return d;
        }

        /// <summary>buttons.gd:296-308 solid_hit: the first solid thing on the line (only the room counts: players, mugs,
        /// dice and other loose bodies are looked through). null = clear.</summary>
        public Vec3? SolidHit(Vec3 o, Vec3 at)
        {
            var d = at - o;
            float len = d.Length();
            if (len < 1e-5f)
                return null;
            int n = _c.Session.PhysicsScene.Raycast(o.ToUnity(), (d / len).ToUnity(), _hits, len, 1 << 0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vec3? hit = null;
            for (int i = 0; i < n; i++)
            {
                var rb = _hits[i].collider.attachedRigidbody;
                if (rb != null && (!rb.isKinematic || rb.GetComponent<SmuckoDome.Game.Entities.EntityBase>() != null))
                    continue;   // (Godot skips every RigidBody3D: players and props, frozen ones too, never block a press)
                if (_hits[i].distance < best)
                {
                    best = _hits[i].distance;
                    hit = _hits[i].point.ToGd();
                }
            }
            return hit;
        }

        /// <summary>buttons.gd:275-293 pick: the button the camera ray from o along dir points at, out of reach of the body or
        /// hidden behind something solid = "" (clients every frame; labs with a camera pose).</summary>
        public string Pick(Vec3 o, Vec3 dir, Vec3 body, double reach = Reach)
        {
            dir = Vec3.Normalize(dir);
            float len = Vec3.Distance(o, body) + (float)reach + 0.5f;
            int n = _c.Session.PhysicsScene.Raycast(o.ToUnity(), dir.ToUnity(), _hits, len, 1 << PhysicsLayers.ButtonPick, QueryTriggerInteraction.Collide);
            int bi = -1;
            for (int i = 0; i < n; i++)
                if (_hits[i].collider.GetComponent<CasinoBtnTag>() != null && (bi < 0 || _hits[i].distance < _hits[bi].distance))
                    bi = i;
            if (bi < 0)
                return "";
            var at = _hits[bi].point.ToGd();
            if (Vec3.Distance(at, body) > reach)
                return "";
            string key = _hits[bi].collider.GetComponent<CasinoBtnTag>().Key;   // (before SolidHit: it reuses _hits)
            var wall = SolidHit(o, at);
            if (wall != null && Vec3.Distance(wall.Value, at) > 0.12f)
                return "";
            return key;
        }

        // ------------------------------------------------------------------ server

        public void Tick(double dt)
        {
            _clock += dt;
            TickInside(dt);
        }

        /// <summary>buttons.gd:382-389 press: "" = pressed; else unknown / rate / player / outside / range / sight / disabled.</summary>
        public string Press(int pid, string tid, string bid)
        {
            string err = Check(pid, tid, bid);
            if (err != "")
                return Refuse(pid, tid, bid, err);
            Pressed++;
            if (!LastBy.TryGetValue(pid, out var lb))
                LastBy[pid] = lb = new GdDict<string, string>();
            lb[tid] = bid;
            _c.ToLoaded(new CbtnPressedMsg { Tid = tid, Bid = bid, Pid = pid }, Delivery.Reliable);
            Handlers[tid].OnButton(pid, bid);
            return "";
        }

        string Check(int pid, string tid, string bid)
        {
            string key = Key(tid, bid);
            if (!All.ContainsKey(key) || !Handlers.ContainsKey(tid))
                return "unknown";
            int sec = (int)_clock;
            var rt = _rate.Get(pid, (-1, 0));
            if (rt.Sec != sec)
                rt = (sec, 0);
            rt.N++;
            _rate[pid] = rt;
            if (rt.N > Rate)
                return "rate";
            var p = _c.PlayerOf(pid);
            if (p == null)
                return "player";
            if (!Inside.TryGetValue(pid, out var e) || e.Tid != tid || e.Place != ButtonRules.PlaceOf(bid))
                return "outside";   // (you press only the machine you entered)
            var at = PosOf(key);
            if (!Finite(at) || Vec3.Distance(p.Position, at) > Reach)
                return "range";
            if (!Sight(p, at))
                return "sight";
            if (!Handlers[tid].ButtonEnabled(pid, bid))
                return "disabled";
            return "";
        }

        /// <summary>(labs) a fresh rate window for this player (casino_lab.gd bp()).</summary>
        public void LabResetRate(int pid) => _rate.Remove(pid);

        /// <summary>buttons.gd:427-472 enter: a table at a place ("?" = the nearest free one in reach). "" = in; else
        /// unknown / player / range / taken.</summary>
        public string Enter(int pid, string tid, string place = "?", bool strict = false, string nearBid = "")
        {
            if (!Handlers.ContainsKey(tid))
                return Refuse(pid, tid, "", "unknown");
            var p = _c.PlayerOf(pid);
            if (p == null)
                return Refuse(pid, tid, "", "player");
            var pos = p.Position;
            var cands = new List<string>();
            foreach (var pk in Places.Keys())
            {
                int bar = pk.IndexOf('|');
                if (pk.Substring(0, bar) == tid)
                    cands.Add(pk.Substring(bar + 1));
            }
            if (place != "?" && !cands.Contains(place))
                return Refuse(pid, tid, "", "unknown");
            string want = place;
            if (place == "?" || (!strict && (!Free(pid, tid, place) || PlaceDist(Key(tid, place), pos) > EnterReach)))
            {
                want = "";
                double bd = double.PositiveInfinity;
                bool anyNear = false;
                foreach (var c in cands)
                {
                    double d = PlaceDist(Key(tid, c), pos);
                    if (d > EnterReach)
                        continue;
                    anyNear = true;
                    if (c == place)
                        d -= 0.5;   // (the one you aimed at wins a near tie)
                    if (d < bd && Free(pid, tid, c))
                    {
                        bd = d;
                        want = c;
                    }
                }
                if (want == "")
                    return Refuse(pid, tid, "", anyNear ? "taken" : "range");
            }
            if (PlaceDist(Key(tid, want), pos) > EnterReach)
                return Refuse(pid, tid, "", "range");
            if (!Free(pid, tid, want))
                return Refuse(pid, tid, "", "taken");
            string rep = All.ContainsKey(Key(tid, nearBid)) && ButtonRules.PlaceOf(nearBid) == want ? nearBid : "";
            if (rep == "")
            {
                double bd2 = double.PositiveInfinity;
                foreach (var k in Places[Key(tid, want)])
                {
                    double d2 = Vec3.Distance(pos, PosOf(k));
                    if (d2 < bd2)
                    {
                        bd2 = d2;
                        rep = All[k].Bid;
                    }
                }
            }
            Inside[pid] = (tid, want);
            Entered++;
            _c.ToPeer(pid, new CbtnEnteredMsg { Tid = tid, Place = want, Bid = rep }, Delivery.Reliable);
            return "";
        }

        /// <summary>buttons.gd:475-488 _free: a place that's someone else's stays theirs while they step back (fair play).</summary>
        bool Free(int pid, string tid, string place)
        {
            Handlers.TryGetValue(tid, out var h);
            if (h != null)
            {
                long o = h.OwnerOf(place);
                if (o != 0 && o != pid && G.PlayersByPeer.ContainsKey((int)o))
                    return false;
            }
            if (place == "" || (h != null && h.SharedPlace(place)))
                return true;
            foreach (var kv in Inside)
                if (kv.Key != pid && kv.Value.Tid == tid && kv.Value.Place == place)
                    return false;
            return true;
        }

        string Refuse(int pid, string tid, string bid, string err)
        {
            Refused[err] = Refused.Get(err, 0) + 1;
            string lk = pid + "/" + err;
            if (_logged.Add(lk))
                Debug.Log("buttons: refused " + tid + "|" + bid + " from " + _c.Mode.PNameOf(pid) + " (" + err + ")");
            _c.ToPeer(pid, new CbtnNopeMsg { Tid = tid, Bid = bid, Why = err }, Delivery.Reliable);
            return err;
        }

        /// <summary>buttons.gd:502-506 drop: out of whatever machine (Space, walking away, UNSTUCK, gone).</summary>
        public void Drop(int pid, bool tell = true)
        {
            if (Inside.Remove(pid) && tell)
                _c.ToPeer(pid, new CbtnOutMsg(), Delivery.Reliable);
        }

        public (string Tid, string Place)? InOf(int pid) => Inside.TryGetValue(pid, out var e) ? e : ((string, string)?)null;

        /// <summary>buttons.gd:515-524 use: bots and labs enter the machine this button is on (that exact place), then press.</summary>
        public string Use(int pid, string tid, string bid)
        {
            if (!Inside.TryGetValue(pid, out var e) || e.Tid != tid || e.Place != ButtonRules.PlaceOf(bid))
            {
                if (!All.ContainsKey(Key(tid, bid)))
                    return Refuse(pid, tid, bid, "unknown");
                string err = Enter(pid, tid, ButtonRules.PlaceOf(bid), true, bid);
                if (err != "")
                    return err;
            }
            return Press(pid, tid, bid);
        }

        /// <summary>buttons.gd:527-539 _tick_inside: walked away (or gone) = out, checked 4 times a second.</summary>
        void TickInside(double dt)
        {
            _awayT -= dt;
            if (_awayT > 0.0 || Inside.Count == 0)
                return;
            _awayT = 0.25;
            foreach (var pid in Inside.Keys())
            {
                var p = _c.PlayerOf(pid);
                if (p == null)
                {
                    Inside.Remove(pid);
                    continue;
                }
                var e = Inside[pid];
                if (PlaceDist(Key(e.Tid, e.Place), p.Position) > AwayServer)
                    Drop(pid);
            }
        }

        /// <summary>buttons.gd:554-558 sight: a clear line from the player's head (other players and the presser don't block).</summary>
        public bool Sight(IPlayer p, Vec3 at)
        {
            var hit = SolidHit(p.Position + Vec3.UnitY * (float)Eye, at);
            return hit == null || Vec3.Distance(hit.Value, at) < 0.3f;
        }

        /// <summary>buttons.gd:561-571 hovering: is this player aiming at a button in reach? ({use} is the button's then.)</summary>
        public bool Hovering(int pid)
        {
            string k = _hoverOf.Get(pid, "");
            if (k == "")
                return false;
            var p = _c.PlayerOf(pid);
            if (p == null)
                return false;
            if (k.StartsWith("@", StringComparison.Ordinal))
                return PlaceDist(k.Substring(1), p.Position) <= EnterReach + 0.6;
            return Vec3.Distance(p.Position, PosOf(k)) <= Reach + 0.6;
        }

        /// <summary>buttons.gd _hover_of: the key this player aims at ("" = none; pachinko's hold-to-fire).</summary>
        public string HoverOf(int pid) => _hoverOf.Get(pid, "");

        public void SetHover(int pid, string key)
        {
            if (key == "" || !(All.ContainsKey(key) || (key.StartsWith("@", StringComparison.Ordinal) && Places.ContainsKey(key.Substring(1)))))
                _hoverOf.Remove(pid);
            else
                _hoverOf[pid] = key;
        }

        /// <summary>buttons.gd:593-597 mirror: a keypad's pending bet, to that player only.</summary>
        public void Mirror(int pid, CasinoKeypad kp) => _c.ToPeer(pid, new CbtnPendMsg { Key = kp.KeyId, V = kp.K.Value(pid) }, Delivery.Reliable);

        /// <summary>keypad.gd flash / buttons.gd _c_flash: a message on one player's LED.</summary>
        public void FlashTo(int pid, string key, string text, Rgba col, double secs) =>
            _c.ToPeer(pid, new CbtnFlashMsg { Key = key, Text = text, Col = col, Secs = (float)secs }, Delivery.Reliable);

        /// <summary>The client requests (buttons.gd s_press / s_enter / s_leave / s_hover).</summary>
        public void OnPressReq(int pid, CbtnPressReq m) => Press(pid, m.Tid, m.Bid);
        public void OnEnterReq(int pid, CbtnEnterReq m) => ClickIn(pid, m.Tid, m.Place);

        /// <summary>A click on a place from outside: in, and where there's only one button, that one is pressed with it (2026-12-22: the bar's bell took two
        /// clicks, the first did nothing one could see).</summary>
        void ClickIn(int pid, string tid, string place)
        {
            if (Enter(pid, tid, place) == "" && Handlers[tid] is CasinoTable t && t.OnlyButton(place) is { Length: > 0 } bid)
                Press(pid, tid, bid);
        }
        public void OnLeaveReq(int pid)
        {
            _leftAt[pid] = _clock;
            Drop(pid, false);
        }

        readonly GdDict<int, double> _leftAt = new GdDict<int, double>();

        /// <summary>At a machine, or let go of one this moment: a {jump} now is the one that leaves it, not a hop (2026-12-22: you left
        /// every table with a jump, its sound and the thud after it).</summary>
        public bool JumpLeaves(int pid) => Inside.ContainsKey(pid) || _clock - _leftAt.Get(pid, -9.0) < 0.35;
        public void OnHoverReq(int pid, CbtnHoverReq m) => SetHover(pid, m.Key);
    }
}
