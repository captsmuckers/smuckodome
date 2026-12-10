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
        public static List<int> Everyone(SentaiState s) => s.Bodies.Keys();

        /// <summary>it_ids()</summary>
        public static List<int> ItIds(SentaiState s) => s.Its;

        public static bool IsIt(SentaiState s, int pid) => s.Its.Contains(pid);

        /// <summary>crowd_ids(): everyone who is not IT.</summary>
        public static List<int> CrowdIds(SentaiState s) => Everyone(s).Where(p => !s.Its.Contains(p)).ToList();

        /// <summary>pname_of (game.gd:306 + mode.gd:283): a body with no roster entry (a filler) by its body's name.</summary>
        public static string PNameOf(SentaiState s, int pid)
        {
            if (s.Bodies.TryGetValue(pid, out var p) && !s.NetPlayers.Has(pid))
                return p.PName;
            if (s.NetPlayers.TryGetValue(pid, out var np))
                return np.Name;
            return s.Bodies.TryGetValue(pid, out var b) && b.PName != "" ? b.PName : "someone";
        }

        /// <summary>round_mode _names(ids)</summary>
        public static string Names(SentaiState s, IEnumerable<int> ids) => string.Join(", ", ids.Select(p => PNameOf(s, p)));

        /// <summary>round_mode _it_key(pid)</summary>
        public static string ItKey(SentaiState s, int pid) => s.NetPlayers.TryGetValue(pid, out var np) ? np.Name : "#" + pid;

        /// <summary>mode.gd bump(d, pid, n): d[pid] += n, moved to the end ("who got there first" order).</summary>
        public static void Bump(GdDict<int, double> d, int pid, double n = 1.0)
        {
            double v = d.Get(pid, 0.0) + n;
            d.Remove(pid);
            d[pid] = v;
        }

        /// <summary>_pl(pid): the body, or null.</summary>
        public static SentaiBody? Pl(SentaiState s, int pid) => s.Bodies.TryGetValue(pid, out var p) ? p : null;

        // ------------------------------------------------------------------ the city (server copy)

        /// <summary>_build_city's rules part (game.gd:359-395 with _building 479-515): every building of the layout in
        /// order (city indices match on every peer), its value s.y * (s.x * s.z) / 10, hit points, standing.</summary>
        public static void BuildCity(SentaiState s, SentaiLayout L)
        {
            s.Layout = L;
            s.LevelSeed = L.Seed;
            foreach (var e in L.Bld)
            {
                double v = (double)e.S.Y * ((double)e.S.X * e.S.Z) / 10.0;
                s.City.Add(new SentaiCityBuilding { P = e.At, S = e.S, V = v, Hp = e.Hp, Hp0 = e.Hp, Up = true });
                s.CityTotal += v;
            }
        }

        /// <summary>_bhp(h): a building's hit points from its height.</summary>
        public static int Bhp(double h) => SentaiProcgen.Bhp(h);

        /// <summary>_bdist(i, at): footprint distance from a point to building i (0 inside).</summary>
        public static double Bdist(SentaiState s, int i, Vector3 at)
        {
            var b = s.City[i];
            double dx = Math.Max(0.0, Math.Abs((double)at.X - b.P.X) - (double)b.S.X * 0.5);
            double dz = Math.Max(0.0, Math.Abs((double)at.Z - b.P.Z) - (double)b.S.Z * 0.5);
            return new Vector2((float)dx, (float)dz).LengthGd();
        }

        // ------------------------------------------------------------------ the round

        /// <summary>_round_result_text</summary>
        public static string RoundResultText(SentaiState s)
        {
            if (s.LastWinners.Count == 0)
                return "Nobody wins";
            return IsIt(s, s.LastWinners[0]) ? "THE KAIJU WINS!" : "THE SQUAD WINS!";
        }

        /// <summary>timeout_winners: the clock is a backstop only (the city has been burning): the kaiju.</summary>
        public static List<int> TimeoutWinners(SentaiState s) => ItIds(s);

        /// <summary>hud(): the mode's additions to the round machine's HUD dict.</summary>
        public static SentaiHud Hud(SentaiState s)
        {
            var d = new SentaiHud();
            if (s.Its.Count > 0)
                d.Lines.Add("IT: " + Names(s, s.Its));
            if (s.Phase == "play")
                d.Timer = Math.Max(0.0, MatchT - s.Now);
            if (s.Phase == "countdown")
                d.Center = ((long)Math.Ceiling(s.PhaseT)).ToString();
            return d;
        }

        /// <summary>_repick_kaiju (game.gd:425-461): the kaiju picked again with everyone's body in the match, before
        /// the first play tick only. Needs s.PickIts (round_mode _pick_its).</summary>
        public static void RepickKaiju(SentaiState s)
        {
            if (s.Phase != "countdown" || s.RoundN != 1 || s.Bodies.Count == 0)
                return;
            var here = Everyone(s);
            here.Sort();
            bool awayKaiju = s.Its.Any(q => s.Away.Contains(q)) && !here.All(q => s.Away.Contains(q));
            if (here.SequenceEqual(s.PickedFrom) && !awayKaiju)
                return;
            bool keep = s.PickedFrom.Count > 0 && s.Its.Count > 0 && s.Its.All(q => here.Contains(q))
                && s.Its.Count == (here.Count >= 8 ? 2 : 1) && !awayKaiju;
            s.PickedFrom = here;
            string was = Names(s, s.Its);
            if (!keep)
            {
                foreach (int pid in s.Its)
                {
                    string key = ItKey(s, pid);
                    s.ItTurns[key] = Math.Max(0L, s.ItTurns.Get(key, 0L) - 1);
                    s.WasIt.Remove(pid);
                }
                s.PickIts?.Invoke(s);
                s.Repicks++;
            }
            else
            {
                s.Kept++;
            }
            int i = 0;
            foreach (var p in s.Bodies.Values())
            {
                Respawn(s, p, RoundSpawn(s, p.Pid, i) + Up * 0.5f);
                i++;
            }
            s.QuietSetup = true;
            SetupRound(s, s.RoundN);
            s.QuietSetup = false;
            BenchTick(s);
            if (Names(s, s.Its) != was && s.Its.Count > 0)
                Announce(s, RoundBanner() + "   IT: " + Names(s, s.Its), true);
        }

        /// <summary>round_spawn: the kaiju at the north edge of town (the layout's spawn spots), the squad round HQ.</summary>
        public static Vector3 RoundSpawn(SentaiState s, int pid, int i)
        {
            if (IsIt(s, pid))
            {
                int k = s.Its.IndexOf(pid);
                if (s.Lab.StartsWith("sentai_shot"))
                    return new Vector3(0, 1, -7.5f);
                return s.Layout != null ? SentaiProcgen.SpawnAt(s.Layout, k, s.Its.Count) : KaijuSpawn;
            }
            double a = GdMath.TAU * i / 12.0;
            return Plaza + V3(Math.Cos(a) * 3.2, 0, -4.0 + Math.Sin(a) * 2.0);
        }

        /// <summary>setup_round (game.gd:730-782): everyone released, the city up again, the squads dealt (heroes in
        /// pid order, round robin over one squad per kaiju), each kaiju's HP from its squad. Two global draws: randi
        /// (the first kaiju's name) and randf_range per kaiju (its mood). The labs' --sentai-dmg / --sentai-people
        /// switches are engine side: set LabDmg / LabPeople after this.</summary>
        public static void SetupRound(SentaiState s, int n)
        {
            ReleaseAll(s);
            s.K.Clear();
            s.SQ.Clear();
            s.HR.Clear();
            s.Prev.Clear();
            s.Pend.Clear();
            s.Now = 0.0;
            s.Ending = -1.0;
            s.EndIds = new List<int>();
            s.Flat = 0.0;
            s.FlatList.Clear();
            s.BurnT = 0.0;
            s.Burning = false;
            for (int i = 0; i < s.City.Count; i++)
            {
                s.City[i].Hp = s.City[i].Hp0;
                s.City[i].CrushT = null;
                ShowBuilding(s, i, true, false);
            }
            FlatAll(s, new List<int>());
            if (!s.QuietSetup)
                SndUi(s, "st_vo_title", 0.9);
            var its = ItIds(s);
            var heroes = CrowdIds(s);
            heroes.Sort();
            int nsq = Math.Max(1, its.Count);
            for (int k = 0; k < nsq; k++)
                s.SQ.Add(NewSquad());
            for (int i = 0; i < heroes.Count; i++)
                s.SQ[i % nsq].Ids.Add(heroes[i]);
            for (int k = 0; k < nsq; k++)
            {
                var ids = s.SQ[k].Ids;
                for (int j = 0; j < ids.Count; j++)
                    s.HR[ids[j]] = NewHero(k, Math.Min(j, 5));
            }
            s.LabPeople.Clear();
            int nbase = (int)(s.Rng.Randi() % (uint)Kaiju.Length);
            for (int j = 0; j < its.Count; j++)
            {
                int sq = Math.Min(j, nsq - 1);
                int cnt = s.SQ[sq].Ids.Count;
                double hp = (SmallHp[0] + SmallHp[1] * cnt) * SquadW(s, sq);
                var k = new SentaiKaiju
                {
                    Hp = hp, HpMax = hp, Sq = sq, Nm = (nbase + j * 3) % Kaiju.Length, N = cnt,
                };
                k.Mood = s.Rng.RandfRange(0.45, 0.85);
                s.K[its[j]] = k;
            }
        }

        /// <summary>_assign_late: someone in the match with no role (their body spawned after setup_round) joins the
        /// smallest squad with the next free colour.</summary>
        public static void AssignLate(SentaiState s)
        {
            if (s.SQ.Count == 0)
                return;
            foreach (int pid in Everyone(s))
            {
                if (s.K.Has(pid) || s.HR.Has(pid) || IsIt(s, pid))
                    continue;
                int k = 0;
                for (int j = 0; j < s.SQ.Count; j++)
                    if (s.SQ[j].Ids.Count < s.SQ[k].Ids.Count)
                        k = j;
                var used = new HashSet<int>();
                foreach (int q in s.SQ[k].Ids)
                    if (s.HR.TryGetValue(q, out var hq))
                        used.Add(hq.Ci);
                int ci = 0;
                while (used.Contains(ci) && ci < 5)
                    ci++;
                s.SQ[k].Ids.Add(pid);
                s.HR[pid] = NewHero(k, ci);
            }
        }

        /// <summary>on_player_left (game.gd:841-856; the round machine's own part first, as a Left call). A kaiju who
        /// left during round 1's countdown: picked again.</summary>
        public static void OnPlayerLeft(SentaiState s, int pid)
        {
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Left, Pid = pid });
            s.Fill.Remove(pid);
            s.K.Remove(pid);
            s.HR.Remove(pid);
            foreach (var q in s.SQ)
            {
                q.Ids.Remove(pid);
                foreach (string slot in q.Slots.Keys())
                    if (q.Slots[slot] == pid)
                        q.Slots[slot] = 0;
            }
            if (s.Phase == "countdown" && s.RoundN == 1 && s.Its.Contains(pid))
            {
                s.Its.Remove(pid);
                if (s.Its.Count == 0)
                    RepickKaiju(s);
            }
        }

        /// <summary>_pilot_sq(pid): the squad whose robot this hero is inside (assembling, up, or finishing), or -1.</summary>
        public static int PilotSq(SentaiState s, int pid)
        {
            if (!s.HR.TryGetValue(pid, out var h))
                return -1;
            int k = h.Sq;
            if (k < s.SQ.Count && (s.SQ[k].St == 1 || s.SQ[k].St == 2 || s.SQ[k].St == 3))
                return k;
            return -1;
        }

        /// <summary>kphase(k): 1 street, 2 giant, 3 final form.</summary>
        public static int KPhase(SentaiKaiju k)
        {
            switch (k.St)
            {
                case 0: return 1;
                case 1: return 2;
                case 5: case 3: case 4: return 3;
            }
            return k.Form <= 1 ? 2 : 3;
        }
    }
}
