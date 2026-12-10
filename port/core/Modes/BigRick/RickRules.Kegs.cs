using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-11 (group B5, PHASE4 "BrRules.Kegs.cs"): kegs, PUMP buttons, beer hoses, WOBBLE, tipping over, face slaps,
    // the keg chug.
    public static partial class RickRules
    {
        /// <summary>prop.gd:414-415 SPRAY_SPEED / SPRAY_UP.</summary>
        public const double SpraySpeed = 15.0;
        public const double SprayUpDefault = 0.75;

        /// <summary>game.gd:3033-3035 _pump_pos: where a body stands to work keg i's PUMP button.</summary>
        public static Vector3 PumpPos(RickState s, int i)
        {
            Vector3 at = s.PumpSpot[i];
            return at.IsFinite() ? at : Kegs[i] + new Vector3(0, 0.95f, 1.65f);
        }

        /// <summary>game.gd:3038-3040 _nearest_keg.</summary>
        public static int NearestKeg(RickState s) => s.RickPos.DistanceTo(Kegs[0]) < s.RickPos.DistanceTo(Kegs[1]) ? 0 : 1;

        /// <summary>game.gd:3043-3044 _kegs_manned.</summary>
        public static bool KegsManned(RickState s) => s.HoseBy[0] != 0 || s.HoseBy[1] != 0 || s.Pumping[0] || s.Pumping[1];

        /// <summary>game.gd:3051-3110 _tick_kegs.</summary>
        public static void TickKegs(RickWorld w, double dt)
        {
            var s = w.S;
            s.ChugCd -= dt;
            s.SnackCd -= dt;
            if (s.Hoses.Count == 0)
                return;
            for (int i = 0; i < 2; i++)
            {
                s.Pumping[i] = s.Now - s.PumpT[i] < 0.1;
                s.Psi[i] = s.Pumping[i] ? Math.Min(1.0, s.Psi[i] + dt / PsiUp) : Math.Max(0.0, s.Psi[i] - dt / PsiDown);
            }
            bool selfPump = w.CrewN <= 3;
            foreach (var p in w.R.Bodies.Values())
            {
                int pid = p.Pid;
                int b = InB(s, pid);
                int pressed = b & ~PrevBOf(s, pid);
                int hi = Array.IndexOf(s.HoseBy, pid);
                bool busy = p.Knocked > 0.0 || s.Down.Has(pid) || pid == s.HeldPid || pid == s.EatenPid || p.InVehicle;
                if (hi >= 0)
                {
                    if (busy || (pressed & 8) != 0 || p.Grab != 0)
                        DropHose(w, hi);
                    else
                        p.SlapCd = Math.Max(p.SlapCd, 0.15);   // {slap} sprays now
                    continue;
                }
                if (busy)
                    continue;
                for (int i = 0; i < 2; i++)
                {
                    if ((pressed & 2) != 0 && s.HoseBy[i] == 0 && p.Grab == 0 && i < s.Hoses.Count && s.Hoses[i].Pos.DistanceTo(p.Pos) < 2.3)
                        TakeHose(w, i, p);
                }
            }
            for (int i = 0; i < s.Hoses.Count; i++)
            {
                var h = s.Hoses[i];
                int pid = s.HoseBy[i];
                var p = pid != 0 ? w.Player(pid) : null;
                if (p == null)
                {
                    if (pid != 0)
                        DropHose(w, i);
                    h.State = 0;
                    continue;
                }
                // The hose line holds you back past the tether.
                Vector3 off = Flat3(p.Pos - h.Anchor);
                if (off.LengthGd() > HoseTether)
                {
                    Vector3 f = -off.Normalized() * (float)(off.LengthGd() - HoseTether) * 1800.0f;
                    w.Ev.Calls.Add(new RickCall(RickCallKind.Force, pid, 0, "", f));
                }
                int b = InB(s, pid);
                double flow = Math.Max(s.Psi[i], selfPump ? SelfPump : Trickle);
                bool spraying = (b & 4) != 0 && flow > 0.0;
                PlaceHose(p, h, spraying ? Math.Sin(s.Now * 5.0 + pid) * 0.1 : 0.0);
                if (spraying)
                    Spray(w, p, h, flow, dt);
                h.State = spraying ? 1 + (int)((h.SprayUp ?? SprayUpDefault) * 40.0) : 0;
            }
            if (KegsManned(s))
                s.UnmannedT = 0.0;
            else
                s.UnmannedT += dt;
            if (s.Wobble >= 0.999 && s.St != "tipped" && s.St != "cannon_air" && s.St != "cannon_run" && s.St != "finale_walk")
                TipOver(w);
            else if (s.St != "tipped")
                s.Wobble = Math.Max(0.0, s.Wobble - WobbleDecay * dt);
        }

        /// <summary>game.gd:3113-3114 on_button: a click is one stroke.</summary>
        public static void OnButton(RickWorld w, int pid, string bid) => OnHold(w, pid, bid, 1.0 / 60.0);

        /// <summary>game.gd:3117-3127 on_hold: holding a PUMP button pumps.</summary>
        public static void OnHold(RickWorld w, int pid, string bid, double dt)
        {
            var s = w.S;
            if (!bid.StartsWith("pump", StringComparison.Ordinal))
                return;
            int i = int.Parse(bid.Substring(4), System.Globalization.CultureInfo.InvariantCulture);
            var p = w.Player(pid);
            if (p == null || s.Hoses.Count == 0 || p.Knocked > 0.0 || s.Down.Has(pid) || pid == s.HeldPid || pid == s.EatenPid)
                return;
            if (Array.IndexOf(s.HoseBy, pid) >= 0)
                return;   // (you can't hold the hose and pump at once)
            s.PumpT[i] = s.Now;
            s.Pumped[pid] = s.Pumped.Get(pid, 0.0) + dt;
        }

        /// <summary>game.gd:3130-3131 button_enabled.</summary>
        public static bool ButtonEnabled(RickState s, int pid, string bid) =>
            !bid.StartsWith("pump", StringComparison.Ordinal) || s.Hoses.Count > 0;

        /// <summary>game.gd:3155-3162 _take_hose.</summary>
        public static void TakeHose(RickWorld w, int i, RickBody p)
        {
            var h = w.S.Hoses[i];
            w.S.HoseBy[i] = p.Pid;
            h.Freeze = true;   // (kinematic, no collisions: engine side)
            PlaceHose(p, h, 0.0);
        }

        /// <summary>game.gd:3165-3171 _drop_hose: back on its hook (it keeps its turn; still frozen).</summary>
        public static void DropHose(RickWorld w, int i)
        {
            var s = w.S;
            s.HoseBy[i] = 0;
            if (i >= s.Hoses.Count)
                return;
            var h = s.Hoses[i];
            h.State = 0;
            h.Pos = HoseHome(i);
        }

        /// <summary>game.gd:3174-3177 _place_hose: in front of the holder, pointing where they aim.</summary>
        public static void PlaceHose(RickBody p, RickEnt h, double wobble)
        {
            Vector3 flat = p.AimFlat.LengthGd() > 0.01 ? p.AimFlat : p.Facing;
            flat = flat.Rotated(GdVec.Up, wobble);
            h.Fwd = flat.Normalized();   // Basis.looking_at(flat): -z = flat.normalized()
            h.Pos = p.Pos + flat * 0.55f + GdVec.Up * 0.1f;
        }

        /// <summary>prop.gd:418-428 spray_points: the beer stream's sample points from a hose at origin pointing fwd.</summary>
        public static List<Vector3> SprayPoints(Vector3 origin, Vector3 fwd, int n, double dt, double up)
        {
            Vector3 f = fwd;
            f.Y = 0f;
            f = f.Normalized();
            Vector3 v = (f + GdVec.Up * (float)up).Normalized() * (float)SpraySpeed;
            Vector3 p0 = origin + f * 0.5f;
            var o = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float t = (float)((i + 1) * dt);
                o.Add(p0 + v * t + GdVec.Down * 4.9f * t * t);
            }
            return o;
        }

        /// <summary>game.gd:3180-3204 _spray.</summary>
        public static void Spray(RickWorld w, RickBody p, RickEnt h, double flow, double dt)
        {
            var s = w.S;
            double up = GdMath.Clamp(0.75 + p.Aim.Y * 1.6, 0.1, 1.8);
            h.SprayUp = up;
            var pts = SprayPoints(h.Pos, h.Fwd, 16, 0.07, up);
            Vector3 m = MouthPos(s);
            Vector3 head = RickRig.Head(s);
            bool inMouth = false;
            bool onFace = false;
            foreach (var q in pts)
            {
                if (q.DistanceTo(m) < MouthRadius(s) + 1.0)
                    inMouth = true;
                else if (q.DistanceTo(head) < HeadR + 0.5)
                    onFace = true;
            }
            if (inMouth)
            {
                double add = WobbleRate * flow * dt * (Wide(s) ? 1.5 : 1.0);
                s.Wobble = Math.Min(1.0, s.Wobble + add);
                s.Poured[p.Pid] = s.Poured.Get(p.Pid, 0.0) + add;
            }
            if ((inMouth || onFace) && s.St == "chug")
                EndChug(w, true);
            // Beer shoves people it hits (a little).
            foreach (var q2 in pts)
                foreach (var o in w.R.Bodies.Values())
                    if (o != p && (o.Pos + GdVec.Up * 0.3f).DistanceTo(q2) < 0.7)
                        w.Ev.Calls.Add(new RickCall(RickCallKind.Force, o.Pid, 0, "", Flat3(q2 - p.Pos).Normalized() * 1400.0f));
        }

        /// <summary>game.gd:3207-3219 _tip_over.</summary>
        public static void TipOver(RickWorld w)
        {
            var s = w.S;
            if (s.HeldPid != 0)
                DropHeld(w, true);
            ClearDecals(s, w.Ev);
            SetState(s, "tipped", "tipped", true);
            PlayVoice(s, w.G, w.Ev, "whoa");
            Shake(w.Ev, 0.5, s.RickPos);
            Sound(w.Ev, "impact_heavy", s.RickPos, 2.0, 0.6);
            Sound(w.Ev, "boom", s.RickPos, 1.0, 0.6);
            s.Tips += 1;
            if (!s.Seen.Has("tipped"))
            {
                s.Seen["tipped"] = true;
                Say(w.Ev, "TIPPED OVER!", true);
            }
        }

        /// <summary>game.gd:3222-3227 _tick_tipped.</summary>
        public static void TickTipped(RickWorld w, double dt)
        {
            var s = w.S;
            s.Wobble = 1.0 - s.StT / TippedT;
            if (s.StT >= TippedT)
            {
                s.Wobble = 0.0;
                ToIdle(w);
            }
        }

        /// <summary>game.gd:3230-3243 _tick_face_slaps.</summary>
        public static void TickFaceSlaps(RickWorld w)
        {
            var s = w.S;
            if (s.St != "tipped")
                return;
            Vector3 m = MouthPos(s);
            foreach (var p in w.R.Bodies.Values())
            {
                int pid = p.Pid;
                int b = InB(s, pid);
                if ((b & 4) != 0 && (PrevBOf(s, pid) & 4) == 0 && p.Grab == 0 && p.Knocked <= 0.0
                    && (p.Pos + GdVec.Up * 0.5f).DistanceTo(m) < 3.2)
                {
                    Damage(s, pid, FaceSlap, w.Ev);
                    s.FaceSlaps[pid] = s.FaceSlaps.Get(pid, 0) + 1;
                    Gfx(w.Ev, "splat", m, 0.5);
                    Sound(w.Ev, "slap", m, 1.5, 0.8);
                    FxAll(w.Ev, "_c_jiggle", 0.4);
                }
            }
        }

        /// <summary>game.gd:3246-3261 _tick_chug.</summary>
        public static void TickChug(RickWorld w, double dt)
        {
            var s = w.S;
            int i = s.Atk.Keg ?? 0;
            Vector3 k = Kegs[i];
            if (s.St == "chug_walk")
            {
                Vector3 goal = k + Flat3(s.RickPos - k).Normalized() * 3.2f;
                Face(s, k);
                WalkTo(s, goal, WalkSpeed[CourseI(s.RoundN)] * 1.3 * dt);
                if (Flat(s.RickPos - goal).LengthGd() < 0.5 || s.StT > 8.0)
                {
                    SetState(s, "chug", "chug", true);
                    PlayVoice(s, w.G, w.Ev, "chug");
                }
                return;
            }
            Face(s, k);
            s.Awake = Math.Min(s.Total, s.Awake + ChugHeal * dt);
            s.Chugged += ChugHeal * dt;
            if (s.StT > ChugMax)
                EndChug(w, false);
        }

        /// <summary>game.gd:3264-3269 _end_chug.</summary>
        public static void EndChug(RickWorld w, bool stopped)
        {
            var s = w.S;
            s.ChugCd = 15.0;
            s.UnmannedT = 0.0;
            if (stopped)
                PlayVoice(s, w.G, w.Ev, "whoa");
            ToIdle(w);
        }
    }
}
