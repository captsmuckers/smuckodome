using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>The 10 Hz mode state the server sends (game.gd:2869-2899 _sync's dict, the CcStateMsg payload): packed
    /// players (pid -&gt; <see cref="CourtRules.Pack"/>), court size, golden rockets, the ring's radius and warning, the
    /// round, the event and the sprinkler jet's angle (-1 when off), Pete's position (null = no Pete), NEXT HIT WINS.</summary>
    public sealed record CcSync(GdDict<int, long> P, int S, List<Vector3> G, double R, bool W, int N, string E, double J, Vector3? Pt, bool Ot)
    {
        /// <summary>The GDScript dictionary's shape ("pt" and "ot" only when set).</summary>
        public Dictionary<string, object?> ToDict()
        {
            var p = new Dictionary<string, object?>();
            foreach (var kv in P)
                p[kv.Key.ToString()] = kv.Value;
            var d = new Dictionary<string, object?> { ["p"] = p, ["s"] = S, ["g"] = G, ["r"] = R, ["w"] = W, ["n"] = N, ["e"] = E, ["j"] = J };
            if (Pt != null)
                d["pt"] = Pt.Value;
            if (Ot)
                d["ot"] = true;
            return d;
        }
    }

    /// <summary>mode.gd's is_bot_id / award view of a Critter Court match (award names come from game.gd's pname_of).</summary>
    public sealed class CcRosterView : IRosterView
    {
        readonly CcRoster _r;
        readonly CcState _s;

        public CcRosterView(CcRoster r, CcState s)
        {
            _r = r;
            _s = s;
        }

        public bool IsBotClient(int pid) => _r.NetBots.Contains(pid);
        public bool InRoster(int pid) => _r.NetNames.Has(pid);
        public bool HasBody(int pid) => _r.Bodies.Has(pid);
        public bool InLab => _s.Lab != "";
        public string NameOf(int pid) => CourtRules.PNameOf(_r, pid);
    }

    /// <summary>Group B5 (P4-CC-11): the half-time events (SPRINKLERS, ROCKET RAIN, STAMPEDE), animal voices, the
    /// results' award lines, the synced state and the unstuck hooks. (_feed / _announce_feed are in
    /// CourtRules.Rockets.cs, _pack / _unpack in CourtRules.cs.)</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:4008 EVENTS.</summary>
        public static readonly string[] Events = { "sprinklers", "rain", "stampede" };
        /// <summary>game.gd:4009 EVENT_NAMES (in EVENTS order).</summary>
        public static readonly string[] EventNames = { "SPRINKLERS!", "ROCKET RAIN!", "STAMPEDE!" };
        /// <summary>game.gd:4010</summary>
        public const double EventAt = 40.0;
        /// <summary>game.gd:4011</summary>
        public const double EventT = 12.0;
        /// <summary>game.gd:4012</summary>
        public const double JetLen = 7.0;

        /// <summary>game.gd:4024-4031 _event_reset.</summary>
        public static void EventReset(CcCtx c)
        {
            var s = c.S;
            s.Event = "";
            s.EventT = 0.0;
            s.EventDone = false;
            foreach (var cow in s.Cows)
            {
                if (s.Props.Has(cow.Eid))
                {
                    s.Props.Remove(cow.Eid);
                    c.Ev.Add("despawn", cow.Eid);
                }
            }
            s.Cows.Clear();
        }

        /// <summary>game.gd:4034-4080 _tick_event: one half-time event a round from EVENT_AT.</summary>
        public static void TickEvent(CcCtx c, double dt)
        {
            var s = c.S;
            if (SoloLab(s.Lab))
                return;
            if (s.Event == "" && !s.EventDone && s.RoundT >= EventAt && s.RoundLeft > 8.0)
            {
                s.EventDone = true;
                int ei = s.Lab != "critter_event" ? (int)((long)c.G.Randi() % Events.Length) : (int)GdMath.PosMod(s.RoundN - 1, Events.Length);
                s.Event = Events[ei];
                s.EventT = EventT;
                c.Ev.Say(EventNames[ei], true);
                s.EventsSeen.Add(s.Event);
                switch (s.Event)
                {
                    case "rain":
                        s.RainLeft = 12;
                        s.RainCd = 0.0;
                        break;
                    case "stampede":
                        SpawnCows(c);
                        break;
                }
            }
            if (s.Event == "")
                return;
            s.EventT -= dt;
            switch (s.Event)
            {
                case "sprinklers":
                {
                    double a = JetAngle(s);
                    foreach (var p in Players(c.R))
                    {
                        var st = Ensure(s, p.Pid);
                        if (st.Form != 0 || st.Beat > 0.0)
                            continue;
                        for (int t = 0; t < 2; t++)
                        {
                            Vector3 cpos = JetOrigin(s, t);
                            Vector3 dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (t == 0 ? 1.0f : -1.0f);
                            Vector3 rel = p.Pos - cpos;
                            rel.Y = 0.0f;
                            double along = rel.Dot(dir);
                            if (along > 0.3 && along < JetLen && (rel - dir * (float)along).LengthGd() < 0.6 && p.Knocked <= 0.0)
                            {
                                p.Vel += new Vector3(dir.Z, 0, -dir.X) * 5.0f + GdVec.Up * 2.0f;
                                Knock(c, p, 0.8);
                                s.Soaked[p.Pid] = s.Soaked.Get(p.Pid, 0) + 1;
                            }
                        }
                    }
                    break;
                }
                case "rain":
                {
                    s.RainCd -= dt;
                    if (s.RainLeft > 0 && s.RainCd <= 0.0)
                    {
                        s.RainCd = 0.6;
                        s.RainLeft -= 1;
                        var sz = SizeOf(s.SizeI);
                        float x = (float)c.G.RandfRange(-sz.Hx + 1.0, sz.Hx - 1.0);
                        float z = (float)(CourtCz(s.SizeI) + c.G.RandfRange(-sz.Hz + 1.0, sz.Hz - 1.0));
                        Launch(c, 0, new Vector3(x, 14.0f, z), new Vector3(0, -9.0f, 0), -1, false, true);
                    }
                    break;
                }
                case "stampede":
                    TickCows(c, dt);
                    break;
            }
            if (s.EventT <= 0.0)
            {
                EventReset(c);
                s.EventDone = true;
            }
        }

        /// <summary>game.gd:4083-4084 _jet_origin.</summary>
        public static Vector3 JetOrigin(CcState s, int t) => new Vector3((float)(Side(t) * SizeOf(s.SizeI).Hx * 0.5), 0.1f, (float)CourtCz(s.SizeI));

        /// <summary>game.gd:4087-4088 _jet_angle.</summary>
        public static double JetAngle(CcState s) => (EventT - s.EventT) * 1.4;

        /// <summary>game.gd:4091-4101 _spawn_cows: four cows (ICcWorld.Spawn "cow"), alternate ones walking back.</summary>
        public static void SpawnCows(CcCtx c)
        {
            var s = c.S;
            var sz = SizeOf(s.SizeI);
            for (int k = 0; k < 4; k++)
            {
                double x = (k - 1.5) / 1.5 * (sz.Hx - 2.0);
                double z0 = k % 2 == 0 ? EdgeZ + 0.8 : EdgeZ + sz.Hz * 2.0 - 0.8;
                var at = new Vector3((float)x, 0.9f, (float)z0);
                int eid = c.W.Spawn("cow", at, k % 2 == 0 ? 0.0 : Math.PI);
                var cow = new CcProp { Eid = eid, Kind = "cow", Pos = at, Mass = 300.0, CowDir = k % 2 == 0 ? 1.0 : -1.0 };
                s.Props[eid] = cow;
                s.Cows.Add(cow);
            }
        }

        /// <summary>game.gd:4123-4143 _tick_cows: the herd walks; humans in the way get bowled over.</summary>
        public static void TickCows(CcCtx c, double dt)
        {
            var s = c.S;
            foreach (var cow in s.Cows)
            {
                if (!s.Props.Has(cow.Eid))
                    continue;
                var dir = new Vector3(0, 0, (float)cow.CowDir);
                var hv = new Vector3(cow.Vel.X, 0, cow.Vel.Z);
                c.Ev.Add("force", cow.Eid, (dir * 2.6f - hv) * 4.0f * (float)cow.Mass);
                foreach (var p in Players(c.R))
                {
                    var st = Ensure(s, p.Pid);
                    if (st.Form != 0)
                        continue;
                    string key = GdFormat.F("%d:%d", (long)cow.Eid, (long)p.Pid);
                    if (p.Pos.DistanceTo(cow.Pos) < 1.5 && s.Clock - s.CowHit.Get(key, -9.0) > 1.0)
                    {
                        s.CowHit[key] = s.Clock;
                        Vector3 away = p.Pos - cow.Pos;
                        away.Y = 0.0f;
                        p.Vel += away.Normalized() * 6.0f + GdVec.Up * 3.0f;
                        Knock(c, p, 1.0);
                        s.Trampled[p.Pid] = s.Trampled.Get(p.Pid, 0) + 1;
                        AudioAtAll(c, "oof", p.Pos, 1.0);
                    }
                }
            }
        }

        /// <summary>game.gd:2112-2116 voice_fx: the voice.gd preset an animal talks with ("" = none).</summary>
        public static string VoiceFx(CcState s, int pid)
        {
            if (!s.Ps.Has(pid))
                return "";
            var st = s.Ps[pid];
            if (st.Form != 0 && st.InPen && (s.Phase == "play" || s.Phase == "post"))
                return CcAnimals.Voices[Math.Clamp(st.Kind, 0, CcAnimals.Voices.Length - 1)];
            return "";
        }

        /// <summary>game.gd:2158-2177 extra_results: the award lines (and, with a match seed, the court's name: E1's
        /// court_name, passed in).</summary>
        public static List<string> ExtraResults(CcCtx c, ModeScoring sc, string courtName)
        {
            var s = c.S;
            var lines = new List<string>();
            sc.AwardTop(lines, s.Zookeeper, "Zookeeper: %s (%d players turned into animals)");
            sc.AwardTop(lines, s.Catches, "Safe hands: %s (%d catches)");
            sc.AwardTop(lines, s.RocketJumps, "Rocket jumper: %s (%d jumps)");
            sc.AwardTop(lines, s.Butterfingers, "Butterfingers: %s (%d failed catches)", AwardKind.Shame);
            sc.AwardTop(lines, s.ShieldHolder, "Human shield: %s (held up a teammate %d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.ShieldTaken, "Took one for the team: %s (%d times)");
            sc.AwardTop(lines, s.FriendlyFire, "Friendly fire: %s (shoved %d teammates into rockets)", AwardKind.Shame);
            sc.AwardTop(lines, s.Apex, "Apex predator: %s (%d Pen ring-outs)");
            sc.AwardTop(lines, s.ComebackKid, "Comeback kid: %s (came back and was still human at the buzzer, %d times)");
            sc.AwardTop(lines, s.Denied, "Denied: %s (%d comebacks blocked)");
            sc.AwardTop(lines, s.SelfFalls, "Fell off all on their own: %s (%d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.Trampled, "Trampled: %s (bowled over by cows %d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.Soaked, "Soaked: %s (%d sprinkler hits)", AwardKind.Shame);
            if (s.LevelSeed >= 0)
                lines.Add(courtName);
            return lines;
        }

        /// <summary>game.gd:2869-2899 _sync: the state for the clients (also sent as the "_c_state" fx call).</summary>
        public static CcSync Sync(CcCtx c)
        {
            var s = c.S;
            var st = new GdDict<int, long>();
            foreach (var p in Players(c.R))
            {
                var q = Ensure(s, p.Pid);
                int act = 0;
                if (q.Shell)
                    act |= 1;
                if (q.Wind > 0.0)
                    act |= 2;
                if (q.ChargeT > 0.0 || q.DashT > 0.0)
                    act |= 4;
                if (q.DizzyT > 0.0)
                    act |= 8;
                if (q.RootT > 0.0)
                    act |= 16;
                if (s.Clock < q.DeniedT)
                    act |= 32;
                st[p.Pid] = Pack(new CcPack(q.Form, q.Kind, q.Cone, q.Ticket, q.Tube, q.Spare, q.Reload > 0.0, q.Prot > 0.0, q.Gold, q.Beat > 0.0,
                    q.InPen, act, q.MudT > 0.0, q.LaunchT > 0.0, RefillQ(q.Refill)));
            }
            var gl = new List<Vector3>();
            foreach (var g in s.Golds)
                gl.Add(g.Pos);
            var d = new CcSync(st, s.SizeI, gl, PenR(s), PenWarn(s), s.RoundN, s.Event, s.Event == "sprinklers" ? JetAngle(s) : -1.0,
                s.Pete?.Pos, s.CcOt);
            c.Ev.Fx("_c_state", d);
            return d;
        }

        /// <summary>game.gd:4186-4190 unstuck_point: an animal in the Pen goes to the Pen's middle; null = the base
        /// class's spot (round_mode.gd:718).</summary>
        public static Vector3? UnstuckPoint(CcCtx c, CcBody p)
        {
            var st = Ensure(c.S, p.Pid);
            if (st.Form != 0 && st.InPen)
                return Pen + new Vector3((float)(Side(p.Team) * 2.0), (float)(PenY + 1.5), 0);
            return null;
        }

        /// <summary>game.gd:4193-4197 unstuck_allowed: not mid ring-out.</summary>
        public static string UnstuckAllowed(CcCtx c, CcBody p)
        {
            var st = Ensure(c.S, p.Pid);
            if (st.InPen && st.OutT > 0.0)
                return "You're being rung out of the pen!";
            return "";
        }
    }
}
