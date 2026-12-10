using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Sentai;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>What hud() adds to the round machine's HUD (game.gd:333-340): lines, the match clock (play only), the
    /// countdown's number (countdown only).</summary>
    public sealed class SentaiHud
    {
        public List<string> Lines = new List<string>();
        public double? Timer;
        public string? Center;
    }

    /// <summary>Group A1 (port/PHASE4.md P4-SEN-03): roles and the round: names, the result text, the HUD, the
    /// pre-game kaiju re-pick, spawns, setup_round (squads, heroes, the kaiju), late joiners, leavers, the city's
    /// server copy and the small queries (_pl, _pilot_sq, kphase, _bdist, _bhp).</summary>
    public static partial class SentaiRules
    {
        // ------------------------------------------------------------------ round machine / roster helpers

        /// <summary>round_mode everyone(): the bodies' pids in spawn order (in_round is always true for Sentai: no
        /// bench mid-match; an engine with a bench filters before calling).</summary>
        public static List<int> Everyone(SentaiState s) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>it_ids()</summary>
        public static List<int> ItIds(SentaiState s) => throw new System.NotImplementedException("P4-SEN-03");

        public static bool IsIt(SentaiState s, int pid) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>crowd_ids(): everyone who is not IT.</summary>
        public static List<int> CrowdIds(SentaiState s) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>pname_of (game.gd:306 + mode.gd:283): a body with no roster entry (a filler) by its body's name.</summary>
        public static string PNameOf(SentaiState s, int pid)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>round_mode _names(ids)</summary>
        public static string Names(SentaiState s, IEnumerable<int> ids) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>round_mode _it_key(pid)</summary>
        public static string ItKey(SentaiState s, int pid) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>mode.gd bump(d, pid, n): d[pid] += n, moved to the end ("who got there first" order).</summary>
        public static void Bump(GdDict<int, double> d, int pid, double n = 1.0)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>_pl(pid): the body, or null.</summary>
        public static SentaiBody? Pl(SentaiState s, int pid) => throw new System.NotImplementedException("P4-SEN-03");

        // ------------------------------------------------------------------ the city (server copy)

        /// <summary>_build_city's rules part (game.gd:359-395 with _building 479-515): every building of the layout in
        /// order (city indices match on every peer), its value s.y * (s.x * s.z) / 10, hit points, standing.</summary>
        public static void BuildCity(SentaiState s, SentaiLayout L)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>_bhp(h): a building's hit points from its height.</summary>
        public static int Bhp(double h) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>_bdist(i, at): footprint distance from a point to building i (0 inside).</summary>
        public static double Bdist(SentaiState s, int i, Vector3 at)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        // ------------------------------------------------------------------ the round

        /// <summary>_round_result_text</summary>
        public static string RoundResultText(SentaiState s)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>timeout_winners: the clock is a backstop only (the city has been burning): the kaiju.</summary>
        public static List<int> TimeoutWinners(SentaiState s) => throw new System.NotImplementedException("P4-SEN-03");

        /// <summary>hud(): the mode's additions to the round machine's HUD dict.</summary>
        public static SentaiHud Hud(SentaiState s)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>_repick_kaiju (game.gd:425-461): the kaiju picked again with everyone's body in the match, before
        /// the first play tick only. Needs s.PickIts (round_mode _pick_its).</summary>
        public static void RepickKaiju(SentaiState s)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>round_spawn: the kaiju at the north edge of town (the layout's spawn spots), the squad round HQ.</summary>
        public static Vector3 RoundSpawn(SentaiState s, int pid, int i)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>setup_round (game.gd:730-782): everyone released, the city up again, the squads dealt (heroes in
        /// pid order, round robin over one squad per kaiju), each kaiju's HP from its squad. Two global draws: randi
        /// (the first kaiju's name) and randf_range per kaiju (its mood). The labs' --sentai-dmg / --sentai-people
        /// switches are engine side: set LabDmg / LabPeople after this.</summary>
        public static void SetupRound(SentaiState s, int n)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>_assign_late: someone in the match with no role (their body spawned after setup_round) joins the
        /// smallest squad with the next free colour.</summary>
        public static void AssignLate(SentaiState s)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>on_player_left (game.gd:841-856; the round machine's own part first, as a Left call). A kaiju who
        /// left during round 1's countdown: picked again.</summary>
        public static void OnPlayerLeft(SentaiState s, int pid)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>_pilot_sq(pid): the squad whose robot this hero is inside (assembling, up, or finishing), or -1.</summary>
        public static int PilotSq(SentaiState s, int pid)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }

        /// <summary>kphase(k): 1 street, 2 giant, 3 final form.</summary>
        public static int KPhase(SentaiKaiju k)
        {
            throw new System.NotImplementedException("P4-SEN-03");
        }
    }
}
