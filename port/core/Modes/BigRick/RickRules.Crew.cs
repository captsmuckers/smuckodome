using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>mode.gd's view of who is a person (awards, ranking names) for a Big Rick match: Net.players = the roster
    /// names, the bodies, Net.lab. Net.is_bot (a --bot test client) is false here.</summary>
    public sealed class RickRosterView : IRosterView
    {
        readonly RickWorld _w;
        public RickRosterView(RickWorld w) => _w = w;
        public bool IsBotClient(int pid) => false;
        public bool InRoster(int pid) => _w.R.Names.ContainsKey(pid);
        public bool HasBody(int pid) => _w.R.Bodies.Has(pid);
        public bool InLab => _w.S.Lab != "";
        public string NameOf(int pid) => RickRules.PNameOf(_w.R, pid);
    }

    // P4-BR-05 (group A3, PHASE4 "BrRules.Crew.cs"): the players' tick (trampoline, ankle slaps, out of bounds), falls,
    // the HUD, results and awards, voice effects. (DOWN / revives / wipes are RickRules.cs, the earlier port.)
    public static partial class RickRules
    {
        static int InB(RickState s, int pid) => s.InputB.TryGetValue(pid, out int b) ? b : 0;
        static int PrevBOf(RickState s, int pid) => s.PrevB.TryGetValue(pid, out int b) ? b : 0;

        /// <summary>round_mode respawn(p, pos): the body back at pos, still.</summary>
        public static void Respawn(RickWorld w, RickBody p, Vector3 pos)
        {
            p.Pos = pos;
            p.Vel = Vector3.Zero;
            w.Ev.Calls.Add(new RickCall(RickCallKind.Respawn, p.Pid, 0, "", pos));
        }

        static Vector3 LawnSpot(RickWorld w)
        {
            float x = (float)w.G.RandfRange(-8, 8);
            float z = (float)w.G.RandfRange(4, 12);
            return new Vector3(x, 1.5f, z);
        }

        /// <summary>game.gd:1373-1397 _tick_players.</summary>
        public static void TickPlayers(RickWorld w, double dt)
        {
            var s = w.S;
            foreach (var p in w.R.Bodies.Values())
            {
                int pid = p.Pid;
                Vector3 pos = p.Pos;
                // Trampoline: land on the mat and it throws you up ~5 m.
                if (Flat(pos - Tramp).LengthGd() < TrampR - 0.2 && pos.Y < 1.9 && pos.Y > 0.9 && p.Vel.Y <= 0.5)
                {
                    p.Vel.Y = 10.0f;
                    s.TrampT[pid] = s.Now;
                    Sound(w.Ev, "jump", pos, 0.8, 0.7);
                }
                // Slapping his ankle: no damage, but he's mad at you now (the decoy job).
                int b = InB(s, pid);
                if ((b & 4) != 0 && (PrevBOf(s, pid) & 4) == 0 && p.Grab == 0 && p.Knocked <= 0.0
                    && Flat(pos - s.RickPos).LengthGd() < 3.4 && s.Now - s.AnkleT.Get(pid, -9.0) > 0.4)
                {
                    s.AnkleT[pid] = s.Now;
                    AggroAdd(s, pid, AggroAnkle);
                    Gfx(w.Ev, "slap", s.RickPos + GdVec.Up * 0.6f + Flat3(pos - s.RickPos).Normalized() * 1.3f, 0.8);
                }
                // Out of bounds (over the fence, under the world): back on the lawn.
                bool outside = Math.Abs(pos.X) > Half.X + 0.3 || Math.Abs(pos.Z) > Half.Y + 0.3 || pos.Y < -1.5;
                if (outside)
                {
                    s.Oob[pid] = s.Oob.Get(pid, 0.0) + dt;
                    if (s.Oob[pid] > OobT)
                    {
                        s.Oob[pid] = 0.0;
                        Respawn(w, p, LawnSpot(w));
                    }
                }
                else
                    s.Oob[pid] = 0.0;
            }
        }

        /// <summary>game.gd:1400-1401 on_player_fell: back on the lawn.</summary>
        public static void OnPlayerFell(RickWorld w, RickBody p) => Respawn(w, p, LawnSpot(w));

        /// <summary>game.gd:1404-1408 on_prop_fell.</summary>
        public static void OnPropFell(RickWorld w, int eid)
        {
            if (w.S.Food.Has(eid))
                DropFood(w.S, eid, w.Ev);
            else
                Despawn(w, eid);
        }

        /// <summary>game.gd:1413-1415 _bar.</summary>
        public static string Bar(double v, int n = 20)
        {
            int k = (int)GdMath.ClampI(GdMath.RoundI(v * n), 0, n);
            return "[" + new string('#', k) + new string('-', n - k) + "]";
        }

        /// <summary>game.gd:1418-1424 hud.</summary>
        public static RickHud Hud(RickState s)
        {
            int ci = CourseI(s.RoundN);
            string center = "";
            if (s.Phase == "countdown")
                center = GdFormat.F("%s  ·  %d", Courses[ci], GdMath.CeilI(s.PhaseT));
            return new RickHud(s.Title, s.Phase == "play" ? s.RoundLeft : -1.0, new List<string>(), center);
        }

        /// <summary>game.gd:1427-1445 results_text (awards go to <paramref name="sc"/>).</summary>
        public static string ResultsText(RickWorld w, ModeScoring sc)
        {
            var s = w.S;
            var lines = new List<string>();
            if (s.Won)
            {
                lines.Add("BIG RICK IS OUT COLD!  Zzz...");
                lines.Add(GdFormat.F("Finished with %s, %d s left in DESSERT.", s.Finish == "cake" ? "THE CAKE" : "one last bite", GdMath.CeilI(s.RoundLeft)));
                sc.NoteAll(w.R.Everyone.ToList(), "Fed Big Rick into a food coma");
            }
            else
            {
                lines.Add("BIG RICK WENT TO THE AFTER-PARTY.");
                lines.Add(GdFormat.F("He was still %d%% awake.", GdMath.CeilI(100.0 * s.Awake / Math.Max(s.Total, 1.0))));
            }
            if (!s.Dealt.IsEmpty)
            {
                lines.Add("");
                lines.Add("Damage:");
                lines.AddRange(sc.Ranking(s.Dealt, "%d"));
            }
            var extra = ExtraResults(w, sc);
            if (extra.Count > 0)
            {
                lines.Add("");
                lines.AddRange(extra);
            }
            return string.Join("\n", lines);
        }

        static GdDict<int, long> L(GdDict<int, int> d)
        {
            var o = new GdDict<int, long>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>game.gd:1448-1476 extra_results.</summary>
        public static List<string> ExtraResults(RickWorld w, ModeScoring sc)
        {
            var s = w.S;
            var lines = new List<string>();
            sc.AwardTop(lines, s.Dealt, "Head Chef: %s (%d damage)", AwardKind.Fame);
            var far = new GdDict<int, double>();
            foreach (var kv in s.LongShot)
                if (kv.Value >= 12.0)
                    far[kv.Key] = kv.Value;
            sc.AwardTop(lines, far, "Pro Feeder: %s (%d m into the mouth)", AwardKind.Fame);
            sc.AwardTop(lines, L(s.Hero), "Hero Play: %s (%d off the trampoline)", AwardKind.Fame);
            sc.AwardTop(lines, L(s.CakeBoss), "Cake Boss: %s", AwardKind.Fame);
            sc.AwardTop(lines, L(s.Medic), "Medic: %s (%d slap-revives)", AwardKind.Fame);
            var pourPct = new GdDict<int, double>();
            foreach (var kv in s.Poured)
                pourPct[kv.Key] = kv.Value * 100.0;
            sc.AwardTop(lines, pourPct, "Bartender: %s (%d%% WOBBLE poured)", AwardKind.Fame);
            sc.AwardTop(lines, L(s.Rescues), "Lifeguard: %s (%d snack rescues)", AwardKind.Fame);
            sc.AwardTop(lines, L(s.Eaten), "Fed to Rick: %s (eaten %d times)", AwardKind.Shame);
            sc.AwardTop(lines, L(s.FedFriend), "Fed a Friend to Rick: %s (%d)", AwardKind.Shame);
            sc.AwardTop(lines, L(s.Friendly), "Friendly Fire: %s (%d food hits on friends)", AwardKind.Shame);
            sc.AwardTop(lines, L(s.Downs), "Appetizer: %s (downed %d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.MadS, "Rick's Favourite: %s (%d s with his aggro)", AwardKind.Shame);
            sc.AwardTop(lines, L(s.Burped), "Burp Victim: %s (%d burped back)", AwardKind.Shame);
            if (s.Wipes > 0)
                lines.Add(GdFormat.F("Wipes: %d (Rick chugged %d%% back)", s.Wipes, GdMath.RoundI(s.Wipes * WipeHeal * 100.0)));
            if (s.Tips > 0)
                lines.Add(GdFormat.F("Tipped him over: %d time%s", s.Tips, s.Tips == 1 ? "" : "s"));
            return lines;
        }

        /// <summary>game.gd:669-679 voice_fx ("" = the base mode decides).</summary>
        public static string VoiceFx(RickState s, int pid)
        {
            if (pid == s.EatenPid && pid != 0)
                return "muffled";
            if (pid == s.HeldPid && pid != 0)
                return "panic";
            if (s.Won && s.Now - s.WonT < 3.0)
                return "ghost";
            if (s.Down.Has(pid))
                return "zapped";
            return "";
        }

        /// <summary>game.gd:682-694 _voice_range: whoever is lifted or chewed is heard everywhere.</summary>
        public static void VoiceRange(RickWorld w)
        {
            var s = w.S;
            var want = new GdDict<int, bool>();
            foreach (int pid in new[] { s.HeldPid, s.EatenPid })
                if (pid != 0)
                    want[pid] = true;
            foreach (int pid in s.Boosted.Keys())
            {
                if (!want.Has(pid))
                {
                    w.Ev.Calls.Add(new RickCall(RickCallKind.Boost, pid, 0.0, ""));
                    s.Boosted.Remove(pid);
                }
            }
            foreach (int pid in want.Keys())
            {
                if (!s.Boosted.Has(pid))
                {
                    w.Ev.Calls.Add(new RickCall(RickCallKind.Boost, pid, 200.0, ""));
                    s.Boosted[pid] = true;
                }
            }
        }

        /// <summary>game.gd:3808-3814 unstuck_allowed ("" = allowed).</summary>
        public static string UnstuckAllowed(RickState s, int pid)
        {
            if (pid == s.HeldPid || pid == s.EatenPid)
                return "Big Rick has you! Mash to get free.";
            if (s.Spat.Has(pid) || s.Down.Has(pid))
                return "You're down: a friend has to slap you back up.";
            return "";
        }
    }
}
