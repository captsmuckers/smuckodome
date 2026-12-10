using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// scripts/modes/paintball.gd byte codecs (card P4-PB-05): the server halves 1078-1198 (_queue_tracer,
    /// _flush_tracers, _tell_count, _hit_mark, _hurt_note, _sync, _net_count; sends go to PbState.Log as
    /// ("all", method, args) / ("to", pid, method, args)) and the client decoders 1959-1993 _c_state, 2054-2063
    /// _c_board, 2113-2154 _c_tr (the drawing / sounds they trigger come back as PbCall "tracer" / "audio").
    /// Half floats: GDScript encode_half / decode_half (IEEE binary16, round to nearest even).
    /// Golden: port/golden/paintball_net/{tracers,state,garbage,events}.json.
    /// </summary>
    public static class PaintballCodec
    {
        /// <summary>paintball.gd:1078-1092 _queue_tracer: 25 bytes (+6 with a hit entity) appended to tr.</summary>
        public static void QueueTracer(List<byte> tr, Vector3 from, Vector3 to, Vector3 n, int team, int widx, long shooterEid,
            long hitEid, Vector3 local, bool head, bool sky) => throw new NotImplementedException();

        /// <summary>paintball.gd:1095-1101 _flush_tracers: ("all", "_c_tr", [bytes]) when tr has any; clears tr.</summary>
        public static void FlushTracers(PbState s, List<byte> tr) => throw new NotImplementedException();

        /// <summary>paintball.gd:1176-1177 _net_count.</summary>
        public static void NetCount(PbState s, int payload) => throw new NotImplementedException();

        /// <summary>paintball.gd:1128-1172 _sync: _c_state every call, _c_board when BoardDirty.</summary>
        public static void Sync(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:1107-1116 _tell_count.</summary>
        public static void TellCount(PbState s, PbBody p, PbPlayer ps, int why) => throw new NotImplementedException();

        /// <summary>paintball.gd:1119-1120 _hit_mark.</summary>
        public static void HitMark(PbState s, int pid, int dmg, bool head, bool kill, Vector3 at) => throw new NotImplementedException();

        /// <summary>paintball.gd:1123-1124 _hurt_note.</summary>
        public static void HurtNote(PbState s, int pid, Vector3 from, int dmg) => throw new NotImplementedException();

        /// <summary>paintball.gd:1959-1978 _c_state, the decode half (the rain / leaves / own-state hooks are view code).</summary>
        public static void DecodeState(PbClient c, byte[] b) => throw new NotImplementedException();

        /// <summary>paintball.gd:2054-2060 _c_board.</summary>
        public static void DecodeBoard(PbClient c, byte[] b) => throw new NotImplementedException();

        /// <summary>
        /// paintball.gd:2113-2154 _c_tr: hasMap = map != null; myEid = my body's eid (-1: none); ms = Time.get_ticks_msec();
        /// rtt = _gf_rtt(). Appends ("tracer", from, to, n, team, widx, hit, local-or-null, sky, look) and
        /// ("audio", FIRE_SFX[widx], from, 0.85) to log; counts GfLate / OwnEchoBalls on c.
        /// </summary>
        public static void DecodeTracers(PbClient c, byte[] b, bool hasMap, long myEid, long ms, double rtt, List<PbCall> log)
            => throw new NotImplementedException();
    }
}
