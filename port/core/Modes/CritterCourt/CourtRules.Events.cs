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
        public static void EventReset(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:4034-4080 _tick_event: one half-time event a round from EVENT_AT.</summary>
        public static void TickEvent(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:4083-4084 _jet_origin.</summary>
        public static Vector3 JetOrigin(CcState s, int t) => throw new NotImplementedException();

        /// <summary>game.gd:4087-4088 _jet_angle.</summary>
        public static double JetAngle(CcState s) => throw new NotImplementedException();

        /// <summary>game.gd:4091-4101 _spawn_cows: four cows (ICcWorld.Spawn "cow"), alternate ones walking back.</summary>
        public static void SpawnCows(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:4123-4143 _tick_cows: the herd walks; humans in the way get bowled over.</summary>
        public static void TickCows(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2112-2116 voice_fx: the voice.gd preset an animal talks with ("" = none).</summary>
        public static string VoiceFx(CcState s, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2158-2177 extra_results: the award lines (and, with a match seed, the court's name).</summary>
        public static List<string> ExtraResults(CcCtx c, ModeScoring sc, string courtName) => throw new NotImplementedException();

        /// <summary>game.gd:2869-2899 _sync: the state for the clients (also sent as the "_c_state" fx call).</summary>
        public static CcSync Sync(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:4186-4190 unstuck_point: an animal in the Pen goes to the Pen's middle; null = the base
        /// class's spot (round_mode.gd:718).</summary>
        public static Vector3? UnstuckPoint(CcCtx c, CcBody p) => throw new NotImplementedException();

        /// <summary>game.gd:4193-4197 unstuck_allowed: not mid ring-out.</summary>
        public static string UnstuckAllowed(CcCtx c, CcBody p) => throw new NotImplementedException();
    }
}
