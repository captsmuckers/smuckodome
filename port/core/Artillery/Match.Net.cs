using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>game.gd:1074-1100 _send_state's packet: the _c_st rpc (<c>a: PackedFloat32Array, st: Dictionary</c>),
    /// sent at 30 Hz, unreliable ordered. <see cref="Units"/> is <c>a</c>; <see cref="St"/> builds <c>st</c> with Godot's
    /// keys, key order and value types (the Unity client decodes the same layout).</summary>
    public sealed class ArtStatePacket
    {
        /// <summary>Unit flag bits (a[k*5+4]).</summary>
        public const int FlAlive = 1, FlGround = 2, FlFacingRight = 4, FlWalking = 8, FlJet = 16, FlDrowned = 32;
        /// <summary>Props row kinds (pr[k*5+1]).</summary>
        public const int PropMine = 0, PropDrum = 1;

        /// <summary>a: 5 floats per unit, every unit (dead ones too): id, x, y, hp, flags (Fl*).</summary>
        public float[] Units = Array.Empty<float>();
        /// <summary>"sp": 3 floats per shot in flight: id, x, y.</summary>
        public float[] Shots = Array.Empty<float>();
        /// <summary>"pr": 5 floats per LIVE prop: id, kind (0 mine, 1 drum), x, y, lit (1 = its fuse is burning).</summary>
        public float[] Props = Array.Empty<float>();
        /// <summary>"ph": the turn phase (wait / start / aim / retreat / settle / over).</summary>
        public string Ph = "";
        /// <summary>"tl": phase time left (s).</summary>
        public double Tl;
        /// <summary>"au": the active unit while start / aim / retreat, else -1.</summary>
        public int Au;
        /// <summary>"aim": the aim direction (unit vector).</summary>
        public Vector2 Aim;
        /// <summary>"ap": the aim point (world m).</summary>
        public Vector2 Ap;
        /// <summary>"pw": the charge 0..1 while charging, else -1.</summary>
        public double Pw;
        /// <summary>"wp": the weapon index (weapons.gd LIST).</summary>
        public int Wp;
        /// <summary>"fz": the grenade fuse (1..5 s).</summary>
        public int Fz;
        public double Wind;
        public double Sea;
        /// <summary>"rot": rotations done.</summary>
        public int Rot;
        /// <summary>"sdr": the sd_rotations setting.</summary>
        public int Sdr;
        /// <summary>"sd": sudden death is on.</summary>
        public bool Sd;
        /// <summary>"sh": shots left this turn (shotgun).</summary>
        public int Sh;
        /// <summary>"lk": the active squad's locker by weapon index (-1 unlimited); empty when no squad is active.</summary>
        public List<int> Lk = new List<int>();
        /// <summary>"fd": the active unit fired this turn.</summary>
        public bool Fd;
        /// <summary>"pid": the active squad's owner (0 when none).</summary>
        public int Pid;
        /// <summary>"tn": the turn number.</summary>
        public int Tn;

        /// <summary>The <c>st</c> dictionary exactly as Godot builds it (PackedFloat32Array -> float[], Vector2 values).</summary>
        public GdDict<string, object?> St() => new GdDict<string, object?>
        {
            ["sp"] = Shots, ["pr"] = Props, ["ph"] = Ph, ["tl"] = Tl, ["au"] = Au, ["aim"] = Aim, ["ap"] = Ap, ["pw"] = Pw, ["wp"] = Wp,
            ["fz"] = Fz, ["wind"] = Wind, ["sea"] = Sea, ["rot"] = Rot, ["sdr"] = Sdr, ["sd"] = Sd, ["sh"] = Sh, ["lk"] = Lk, ["fd"] = Fd,
            ["pid"] = Pid, ["tn"] = Tn,
        };
    }

    /// <summary>The network side of games/artillery/game.gd (card P4-ART-04): the client requests (_take_ctl 994-1009,
    /// _take_pick/pick 1012-1023, fix_list 1026-1056), the event counter and state packing (_emit/_send_state
    /// 1066-1100) and the results (1146-1190). The rpc plumbing (_s_* / _c_*) is the engine mode's (P4-ART-09):
    /// it calls these with the sender id. (_end_turn / _next_turn / _on_rotation, 887-985, are in Match.Turn.cs.)</summary>
    public sealed partial class Match
    {
        /// <summary>game.gd:144 _fixed: pid -> turn_n of their last chunk repair request (one per turn).</summary>
        readonly GdDict<int, int> _fixed = new GdDict<int, int>();

        /// <summary>game.gd:129 _ev_n: events emitted so far.</summary>
        public int EvN => _evN;

        /// <summary>game.gd _idle: owners whose squad is on autopilot (a whole turn with nothing pressed).</summary>
        public GdDict<int, bool> Idle => _idle;

        /// <summary>game.gd:999-1009 _take_ctl (the _s_ctl rpc; the host's own view calls it directly): the active
        /// squad's owner's controls. Non-finite aim points and other senders are dropped; a press wakes an idle / AWAY
        /// owner; AI-driven squads keep the bot's controls; the aim point is clamped to the map plus AimMargin.</summary>
        public void TakeCtl(int pid, int dir, int b, Vector2 ap)
        {
            if (!(float.IsFinite(ap.X) && float.IsFinite(ap.Y)) || ActiveSq < 0 || ActiveSq >= Squads.Count || Squads[ActiveSq].Pid != pid)
                return;   // (a NaN / INF aim point would make a shot that never ends)
            if (dir != 0 || (b & 15) != 0)
                Wake(pid);
            if (IsAi(pid))
                return;
            // the aim point stays near the map (strikes and plates use it directly)
            ap = new Vector2((float)GdMath.Clamp(ap.X, -AimMargin, Terrain.WidthM() + AimMargin),
                (float)GdMath.Clamp(ap.Y, -AimMargin, Terrain.HeightMeters() + AimMargin));
            Ctl[pid] = new ArtCtl { Dir = (int)GdMath.ClampI(dir, -1, 1), B = b & 15, Aim = ap };
        }

        /// <summary>game.gd:1017-1023 _take_pick (the _s_pick rpc): the owner picks a weapon / fuse while aiming, before
        /// firing or charging.</summary>
        public void TakePick(int pid, int w, int fz)
        {
            if (ActiveSq < 0 || ActiveSq >= Squads.Count || Squads[ActiveSq].Pid != pid)
                return;
            Wake(pid);
            if (IsAi(pid) || TPhase != "aim" || Fired || Charge >= 0.0)
                return;
            Pick(w, fz);
        }

        /// <summary>game.gd:1041-1056 fix_list (the _s_fix rpc): the chunks a repair request may get: valid ids, each
        /// once, at most the chunk count; one request per peer per turn (a client asks once, after the turn's hashes).</summary>
        public List<int> FixList(int pid, IReadOnlyList<int> cids)
        {
            var output = new List<int>();
            if (Terrain == null || _fixed.Get(pid, -1) == TurnN)
                return output;
            _fixed[pid] = TurnN;
            int n = Terrain.ChunksX() * Terrain.ChunksY();
            var seen = new HashSet<int>();
            foreach (int cid in cids)
            {
                if (output.Count >= n)
                    break;
                if (cid >= 0 && cid < n && seen.Add(cid))
                    output.Add(cid);
            }
            return output;
        }

        /// <summary>game.gd:1029-1036 _s_fix's reply (the _c_chunks rpc: cids, data, seq): null when the request gets
        /// nothing (Godot sends no reply).</summary>
        public (List<int> Cids, List<byte[]> Data, long Seq)? FixReply(int pid, IReadOnlyList<int> cids)
        {
            var ok = FixList(pid, cids);
            if (ok.Count == 0)
                return null;
            var data = new List<byte[]>();
            foreach (int cid in ok)
                data.Add(Terrain.ChunkBytes(cid));
            return (ok, data, Terrain.Seq);
        }

        /// <summary>game.gd:1074-1100 _send_state's packing (the sending is the host's <see cref="IMatchHost.SendState"/>).</summary>
        public ArtStatePacket PackState()
        {
            var p = new ArtStatePacket();
            var a = new List<float>(Units.Count * 5);
            foreach (var u in Units)
            {
                int fl = (u.Alive ? 1 : 0) | (u.Ground ? 2 : 0) | (u.Facing > 0 ? 4 : 0) | (u.Walking ? 8 : 0) | (u.Jet ? 16 : 0) | (u.Drowned ? 32 : 0);
                a.Add(u.Id);
                a.Add((float)u.X);
                a.Add((float)u.Y);
                a.Add(u.Hp);
                a.Add(fl);
            }
            p.Units = a.ToArray();
            ArtSquad? sq = ActiveSq >= 0 && ActiveSq < Squads.Count ? Squads[ActiveSq] : null;
            if (sq != null)
            {
                for (int i = 0; i < Weapons.List.Count; i++)
                    p.Lk.Add(sq.Locker.Get(i, -1));
            }
            var sp = new List<float>();
            foreach (var s in Shots)
            {
                sp.Add(s.Id);
                sp.Add((float)s.X);
                sp.Add((float)s.Y);
            }
            p.Shots = sp.ToArray();
            var pr = new List<float>();
            foreach (var pp in Props)
            {
                if (!pp.Alive)
                    continue;
                pr.Add(pp.Id);
                pr.Add(pp.Kind == "mine" ? 0 : 1);
                pr.Add((float)pp.X);
                pr.Add((float)pp.Y);
                pr.Add(pp.Fuse >= 0.0 ? 1 : 0);
            }
            p.Props = pr.ToArray();
            p.Ph = TPhase;
            p.Tl = PhaseT;
            p.Au = TPhase == "start" || TPhase == "aim" || TPhase == "retreat" ? Active : -1;
            p.Aim = Aim;
            p.Ap = AimPt;
            p.Pw = Charge >= 0.0 ? GdMath.Clamp(Charge / ChargeT, 0.0, 1.0) : -1.0;
            p.Wp = Weapon;
            p.Fz = Fuse;
            p.Wind = Wind;
            p.Sea = Sea;
            p.Rot = RotationN;
            p.Sdr = (int)GdVar.Int(Opt("sd_rotations"));
            p.Sd = Sudden;
            p.Sh = ShotsLeft;
            p.Fd = Fired;
            p.Pid = sq != null ? sq.Pid : 0;
            p.Tn = TurnN;
            return p;
        }

        /// <summary>game.gd:1146-1172 extra_results. <paramref name="lastWinners"/> is round_mode's _last_winners;
        /// <paramref name="scoring"/> does the award lines (mode.gd award: top human, notes, hover detail).</summary>
        public List<string> ExtraResults(IEnumerable<int> lastWinners, ModeScoring scoring)
        {
            var lines = new List<string>();
            var winSet = new HashSet<int>(lastWinners);
            var win = new List<string>();
            foreach (var sq in Squads)
            {
                if (winSet.Contains(sq.Pid))
                    win.Add(GdFormat.F("%s (%s)", sq.Name, Host.PNameOf(sq.Pid)));
            }
            if (win.Count > 0)
                lines.Add("Last squad standing: " + string.Join(", ", win));
            lines.Add(GdFormat.F("%d turns, %d rounds%s", TurnN, RotationN, Sudden ? ", the sea came up" : ""));
            var dmg = new GdDict<int, long>();
            var selfd = new GdDict<int, long>();
            var drown = new GdDict<int, long>();
            foreach (var kv in Stats)
            {
                int pid = Squads[kv.Key].Pid;
                if (kv.Value.Dmg > 0)
                    dmg[pid] = kv.Value.Dmg;
                if (kv.Value.Self > 0)
                    selfd[pid] = kv.Value.Self;
                if (kv.Value.Drowned > 0)
                    drown[pid] = kv.Value.Drowned;
            }
            scoring.AwardTop(lines, dmg, "Demolition: %s (%d damage)");
            scoring.AwardTop(lines, selfd, "Friendly Fire: %s (%d to own squad)", AwardKind.Shame);
            scoring.AwardTop(lines, drown, "Swimming Lessons: %s (%d drowned)", AwardKind.Shame);
            lines.Add(SeedLabel(LevelSeed, "Islands", "Test range"));
            return lines;
        }

        /// <summary>scripts/procgen/level_seed.gd:138-141 label: "" while unknown (&lt; 0), the classic name for 0.</summary>
        static string SeedLabel(long s, string noun, string classic = "")
        {
            if (s < 0)
                return "";
            return s == 0 ? (classic != "" ? classic : "Classic " + noun.ToLowerInvariant()) : GdFormat.F("%s %d", noun, s);
        }

        /// <summary>game.gd:1175-1183 results_rank: owner pid -> the squad's living HP.</summary>
        public GdDict<int, int> ResultsRank()
        {
            var d = new GdDict<int, int>();
            foreach (var sq in Squads)
            {
                int hp = 0;
                foreach (int id in sq.Units)
                {
                    var u = UnitById(id);
                    if (u != null && u.Alive)
                        hp += u.Hp;
                }
                d[sq.Pid] = hp;
            }
            return d;
        }

        /// <summary>game.gd:1186-1187 results_unit.</summary>
        public string ResultsUnit() => "HP";

        /// <summary>game.gd:1190-1191 debug_summary.</summary>
        public string DebugSummary() =>
            GdFormat.F("turn %d (%s), rotation %d, sea %.1f, squads %d alive", TurnN, TPhase, RotationN, Sea, AliveSquads().Count);
    }
}
