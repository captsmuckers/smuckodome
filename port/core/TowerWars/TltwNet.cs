using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>Your yard's record in the client state (team_line_tower_wars.gd:3790 me[pid] =
    /// [gold, inc, kit, L, stock (bytes), refill % (bytes), research state per card slot, research s left per card slot, race]).</summary>
    public sealed class TltwMeRow
    {
        public long Gold;
        public long Inc;
        public long Kit;
        public int L;
        public byte[] Stock = new byte[0];
        public byte[] Refill = new byte[0];
        public List<long> Res = new List<long>();
        public List<long> ResLeft = new List<long>();
        public int Race;
    }

    /// <summary>A yard's row (team_line_tower_wars.gd:3791 lanes[L] = [owner name, pid, pests in, queued, send log, income, race shown]).</summary>
    public sealed class TltwLaneRow
    {
        public string Name = "";
        public long Pid;
        public long N;
        public long Q;
        public List<string> Log = new List<string>();
        public long Inc;
        public int Race;
    }

    /// <summary>A team's row (team_line_tower_wars.gd:3799 [flamingos, max, pressure, flamingos bought, HOA fund [3], income, pests]).</summary>
    public sealed class TltwTeamRow
    {
        public long Lives;
        public long Max;
        public long Pressure;
        public long Flamingos;
        public long[] Fund = new long[3];
        public long Inc;
        public long N;
    }

    /// <summary>
    /// The client state (team_line_tower_wars.gd:3769-3804 _client_state), and the same in its packed per-peer form
    /// (_peer_state :3864-3884: no Feed / Lanes / Team, but Ln and TeamPacked, and only that peer's Me entry). The keys
    /// "me", "lanes", "team", "ts", "inc_t", "unl", "pace", "party_unl", "wave_t", "wave_n", "party", "feed", "el", "pick"
    /// (and "ln" packed) are the fields; null = the dictionary has no such key.
    /// </summary>
    public sealed class TltwClientState
    {
        public GdDict<long, TltwMeRow> Me = new GdDict<long, TltwMeRow>();
        public GdDict<int, TltwLaneRow>? Lanes;
        public List<TltwTeamRow>? Team;
        public int[]? TeamPacked;          // _peer_state's "team" (9 ints a team)
        public int[]? Ln;                  // _peer_state's "ln" (5 ints a yard)
        public long Ts;
        public long IncT;
        public int[] Unl = new int[0];
        public double Pace;
        public long PartyUnl;
        public long WaveT;
        public long WaveN;
        public bool Party;
        public List<(int T, string Line)>? Feed;
        public long El;
        public long? Pick;
    }

    /// <summary>The reliable text part of the state (team_line_tower_wars.gd:3825-3829 in _send_state): names, send logs, feed.</summary>
    public sealed class TltwText
    {
        public GdDict<int, string> Names = new GdDict<int, string>();
        public GdDict<int, List<string>> Logs = new GdDict<int, List<string>>();
        public List<(int T, string Line)> Feed = new List<(int T, string Line)>();
    }

    public static partial class TltwRules
    {
        public const int StateMax = 1100;   // :3814 STATE_MAX
    }
}
