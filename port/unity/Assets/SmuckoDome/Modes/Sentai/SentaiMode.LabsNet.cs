using System;
using System.Collections.Generic;
using System.Linq;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/labs.gd sentai_net (:617-731; game.gd:645 / 678-684 / 2727-2783 / 3253): the host waits for a real
    /// client to join, the bots take the kaiju and the client plays a hero; giants are cut to 110 HP so all three phases
    /// come in ~2 minutes; the client watches (phases seen, the robot, SUPER GATTAI, states, captions, fx, the flattened
    /// buildings, every sound it played) and sends that report (866) when the match is over; the host checks it. Godot's
    /// --join child process is an in-process client here (the test makes it); the host runs in real time (Godot's _pace).
    /// </summary>
    public sealed partial class SentaiMode
    {
        public bool NetWait;
        readonly HashSet<int> _labCut = new HashSet<int>();
        public static readonly string[] SndNet = { "st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_vo_call_*", "st_pose_boom", "st_kaiju_step", "st_roar",
            "st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_lock", "st_gattai_hit", "st_vo_kansei", "st_robot_step",
            "st_vo_final_form", "st_vo_super_gattai", "st_vo_super_kansei" };
        public static readonly string[] CapsNet = { "FIGHT!!", "KYODAIKA!!", "GATTAI!!", "FINAL FORM!!", "SUPER GATTAI!!" };

        string RoundItKey(int pid) => Game.Roster.Players.Has(pid) ? PNameOf(pid) : GdFormat.F("#%d", (long)pid);

        /// <summary>game.gd:678-684: the match starts once a client is in; the bots take the kaiju.</summary>
        bool NetHold()
        {
            if (!NetWait)
                return false;
            foreach (int pid in Game.PlayersByPeer.Keys().ToList())
                if (pid != 1 && pid < 900 && Game.Roster.Players.Has(pid))
                {
                    NetWait = false;
                    foreach (int q in new[] { 1, pid })
                        RoundMachine.ItTurns[RoundItKey(q)] = 9;
                    base.ServerStart();
                    break;
                }
            return true;
        }

        /// <summary>labs.gd:228-237 (net) the giants' HP cut.</summary>
        void NetTick()
        {
            foreach (var kv in S.K)
            {
                var k = kv.Value;
                if (k.St == 2 && !_labCut.Contains(kv.Key))
                {
                    _labCut.Add(kv.Key);
                    k.Hp = Math.Min(k.Hp, 110.0);
                    k.HpMax = k.Hp;
                }
                if (k.St == 5)
                    _labCut.Remove(kv.Key);
            }
        }

        // ------------------------------------------------------------ the client's side (labs.gd:704-731 _net_client)

        public readonly List<int> NcPhases = new List<int>();
        public bool NcRobot, NcSuper, NcSent;
        public int NcFlatMax;
        double _ncT;

        void NetClientFrame(double dt)
        {
            _ncT += dt;
            if (Cl == null)
                return;
            foreach (var k in Cl.K)
                if ((NcPhases.Count == 0 || NcPhases[NcPhases.Count - 1] != k.Phase) && !NcPhases.Contains(k.Phase))
                    NcPhases.Add(k.Phase);
            foreach (var s in Cl.S)
            {
                if (s.St == 2 || s.St == 3) NcRobot = true;
                if (s.Sup == 2) NcSuper = true;
            }
            NcFlatMax = Math.Max(NcFlatMax, ClFlat.Count);
            bool end = Cl.Ph == "post" || _ncT > 200.0;
            if (end && !NcSent)
            {
                NcSent = true;
                var d = new GdDict<string, object?>
                {
                    ["states"] = (long)StatesGot,
                    ["caps"] = (long)Caps.Count,
                    ["cap_list"] = Caps.Cast<object?>().ToList(),
                    ["phases_seen"] = NcPhases.Select(p => (object?)(long)p).ToList(),
                    ["saw_robot"] = NcRobot,
                    ["saw_super"] = NcSuper,
                    ["flat_max"] = (long)NcFlatMax,
                    ["hitstops"] = (long)(View?.NHitstop ?? -1),
                    ["ended_in"] = GdMath.Snapped(_ncT, 0.1),
                };
                foreach (var kv in FxN) d["fx_" + kv.Key] = (long)kv.Value;
                var snd = new GdDict<string, object?>();
                foreach (var kv in SndN) snd[kv.Key] = (long)kv.Value;
                d["snd"] = snd;
                Game.Net.ToServer(new SentaiLabRepMsg { Json = GdJson.Stringify(d) }, Delivery.Reliable);
            }
        }

        // ------------------------------------------------------------ the host's check (labs.gd:682-701 net_report)

        void NetReport(int client, SentaiLabRepMsg msg)
        {
            if (Lab != "sentai_net" || LabDone || !(GdJson.Parse(msg.Json) is GdDict<string, object?> d))
                return;
            d["client_is_peer"] = Game.Roster.Players.Has(client) && client < 900;
            d["client_role"] = S.K.Has(client) ? "kaiju" : S.HR.Has(client) ? "hero" : "none";
            var heard = new GdDict<string, int>();
            if (d.TryGetValue("snd", out var so) && so is GdDict<string, object?> sd)
                foreach (var kv in sd) heard[kv.Key] = Convert.ToInt32(kv.Value);
            var missing = SndMissing(SndNet, heard);
            if (missing.Count > 0)
                d["snd_missing"] = "[" + string.Join(", ", missing) + "]";
            d["snd"] = (long)heard.Count;
            var caps = d.TryGetValue("cap_list", out var cl) && cl is List<object?> cll ? cll.Select(x => x?.ToString() ?? "").ToList() : new List<string>();
            var noCaps = CapsNet.Where(c => !caps.Contains(c)).ToList();
            if (noCaps.Count > 0)
                d["caps_missing"] = "[" + string.Join(", ", noCaps) + "]";
            d.Remove("cap_list");
            var seen = d.TryGetValue("phases_seen", out var ps) && ps is List<object?> psl ? psl.Select(x => Convert.ToInt32(x)).ToList() : new List<int>();
            d["phases_seen"] = "[" + string.Join(", ", seen) + "]";
            double Num(string k) => d.TryGetValue(k, out var v) && v != null && !(v is string) ? Convert.ToDouble(v) : 0.0;
            bool Flag(string k) => d.TryGetValue(k, out var v) && v is bool b && b;
            bool ok = Num("states") > 100 && Flag("saw_robot") && Flag("saw_super") && seen.SequenceEqual(new[] { 1, 2, 3 })
                && Num("fx_hit") > 0 && Num("flat_max") > 0 && Flag("client_is_peer") && missing.Count == 0 && noCaps.Count == 0;
            foreach (var kv in d)
                LabM[kv.Key] = kv.Value;
            Finish(ok, "the client didn't see (or hear) all three phases");
        }
    }
}
