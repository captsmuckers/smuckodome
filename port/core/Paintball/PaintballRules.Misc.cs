using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// Card P4-PB-02 (rules half): loadouts, team helpers, spawn / home / deck points, settings, the bucket, round
    /// length, unstuck, HUD, prompts, results, the client spread. Golden: port/golden/paintball_rules/{misc,jet,hud,spread}.json.
    /// </summary>
    public static partial class PaintballRules
    {
        /// <summary>paintball.gd:430-438 _fresh: a fresh loadout (the shot count carries over).</summary>
        public static PbPlayer Fresh(PbState s, int pid)
        {
            var d = Guns.W("marker");
            var ps = new PbPlayer
            {
                Hp = Guns.Hp, W = "marker", Mag = d.Mag, Res = d.Reserve, Rl = 0.0, Cd = 0.0, Bloom = 0.0, Bt = -10.0, Hurt = -10.0,
                Crouch = false, Ads = false, Slide = 0.0, SlideCd = 0.0, DiveCd = 0.0, Sprint = false, Regen = false, Rf = 0.0,
                Fired = s.Pl.Has(pid) ? s.Pl[pid].Fired : 0,   // (the shot count goes on: the client's never resets)
            };
            s.Pl[pid] = ps;
            return ps;
        }

        /// <summary>paintball.gd:440-441 _ps.</summary>
        public static PbPlayer Ps(PbState s, int pid) => s.Pl.Has(pid) ? s.Pl[pid] : Fresh(s, pid);

        /// <summary>mode.gd:290-295 players(): the bodies in game.players_by_peer order.</summary>
        public static List<PbBody> Players(PbState s)
        {
            var o = new List<PbBody>();
            foreach (var kv in s.Bodies)
                if (!kv.Value.Dead)
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>mode.gd:651-656 team_players(t).</summary>
        public static List<PbBody> TeamPlayers(PbState s, int t)
        {
            var o = new List<PbBody>();
            foreach (var p in Players(s))
                if (s.Teams.Get(p.Pid, -1) == t)
                    o.Add(p);
            return o;
        }

        /// <summary>mode.gd:520-525 team_ids(t).</summary>
        public static List<int> TeamIds(PbState s, int t)
        {
            var o = new List<int>();
            foreach (var kv in s.Teams)
                if (kv.Value == t && s.Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>paintball.gd:232-233 spawn_data -> mode.gd team_spawn_data: (team, hat colour).</summary>
        public static (int Team, Rgba Hat) SpawnData(PbState s, int pid)
        {
            int t = TeamRules.TeamOf(s.Teams, s.TeamPlan, pid);
            return (t, TeamRules.TeamColors[t]);
        }

        /// <summary>paintball.gd:236-237 spawn_point.</summary>
        public static Vector3 SpawnPoint(PbState s, int pid, int idx, GodotGlobalRandom g)
            => s.Map != null ? MapSpawnPoint(s.Map, TeamRules.TeamOf(s.Teams, s.TeamPlan, pid), idx, g) : new Vector3(0f, 1.5f, 0f);

        /// <summary>paintball.gd:241-244 home_dir.</summary>
        public static Vector3 HomeDir(PbState s, int team, Vector3 from)
        {
            if (s.Map == null || team < 0 || team > 1)
                return Vector3.Zero;
            return s.Map.Bases[1 - team] - from;
        }

        /// <summary>paintball.gd:247-248 _deck_point.</summary>
        public static Vector3 DeckPoint(PbState s, double side, GodotGlobalRandom g) => MapDeckPoint(s.Map!, side, g);

        /// <summary>paintball.gd:253-261 settings(): the pre-match rows (loose: the prematch layer reads them).</summary>
        public static List<GdDict<string, object?>> Settings()
        {
            var o = new List<GdDict<string, object?>>();
            foreach (string use in new[] { "map", "rounds" })
            {
                var d = new GdDict<string, object?>();
                d["use"] = use;
                o.Add(d);
            }
            var rt = new GdDict<string, object?>();
            rt["id"] = "round_time";
            rt["label"] = "ROUND TIME";
            rt["default"] = 0L;
            rt["choices"] = new List<object?>
            {
                new List<object?> { 0L, "MAP'S OWN" }, new List<object?> { 60L, "1:00" }, new List<object?> { 90L, "1:30" },
                new List<object?> { 120L, "2:00" },
            };
            rt["help"] = "Each round's clock. MAP'S OWN: bigger maps run longer (80-120 s).";
            o.Add(rt);
            var bots = new GdDict<string, object?>();
            bots["use"] = "bots";
            o.Add(bots);
            return o;
        }

        /// <summary>paintball.gd:264-265 wins_needed.</summary>
        public static int WinsNeeded(PbState s) => (s.RoundsSetting + 1) / 2;

        /// <summary>paintball.gd:547-553 round_time.</summary>
        public static double RoundTime(PbState s)
        {
            double rt = s.Map != null ? s.Map.RoundTime : RoundTimeDefault;
            if (s.RoundTimeSetting > 0)   // (pre-match ROUND TIME; MAP'S OWN = 0)
                return s.RoundTimeSetting;
            if (s.Lab.StartsWith("paintball_map_", StringComparison.Ordinal))
                return rt * 0.5;
            return !s.Lab.StartsWith("paintball", StringComparison.Ordinal) ? rt : 35.0;
        }

        /// <summary>paintball.gd:337-341 button_enabled.</summary>
        public static bool ButtonEnabled(PbState s, int pid, string bid)
        {
            if (!bid.StartsWith("bucket", StringComparison.Ordinal) || s.Out.Get(pid, false) || !s.Pl.Has(pid))
                return false;
            var ps = s.Pl[pid];
            return ps.Res < Guns.W(ps.W).Reserve;
        }

        /// <summary>paintball.gd:349-362 on_hold: the bucket refill.</summary>
        public static void OnHold(PbState s, int pid, string bid, double dt)
        {
            if (!bid.StartsWith("bucket", StringComparison.Ordinal) || s.Out.Get(pid, false) || !s.Pl.Has(pid))
                return;
            var ps = s.Pl[pid];
            var wd = Guns.W(ps.W);
            if (ps.Res >= wd.Reserve)
                return;
            ps.Rf = ps.Rf + BucketRate * dt;
            if (ps.Rf >= 1.0)
            {
                int add = (int)ps.Rf;
                ps.Rf = ps.Rf - add;
                ps.Res = Math.Min(wd.Reserve, ps.Res + add);
            }
            s.BucketFills += 1;
        }

        /// <summary>paintball.gd:538-544 alive_of.</summary>
        public static int AliveOf(PbState s, int t)
        {
            int n = 0;
            foreach (var p in TeamPlayers(s, t))
                if (!s.Out.Get(p.Pid, false))
                    n += 1;
            return n;
        }

        /// <summary>paintball.gd:1020-1021 _wname.</summary>
        public static string WName(PbState s, int pid) => Ps(s, pid).W;

        /// <summary>paintball.gd:1443-1444 jet_angle.</summary>
        public static double JetAngle(int i, double phase) => phase * (i % 2 == 0 ? 1.0 : -1.0) + i * GdMath.PI * 0.5;

        /// <summary>paintball.gd:2903-2906 unstuck_point (modeDefault = mode.gd unstuck_point, the super call).</summary>
        public static Vector3 UnstuckPoint(PbState s, PbBody p, GodotGlobalRandom g, Func<PbBody, Vector3> modeDefault)
        {
            if (s.Out.Get(p.Pid, false) || s.OutT.Has(p.Pid))
                return DeckPoint(s, 1.0, g);
            return modeDefault(p);
        }

        /// <summary>paintball.gd:2909-2915 unstuck_allowed ("" = allowed).</summary>
        public static string UnstuckAllowed(PbState s, PbBody p)
        {
            if (s.Out.Get(p.Pid, false))
                return "";
            foreach (var o in Players(s))
                if (o != p && o.Team != p.Team && !s.Out.Get(o.Pid, false) && o.Pos.DistanceTo(p.Pos) < 10.0)
                    return "Enemies nearby: no free trips back to base.";
            return "";
        }

        /// <summary>paintball.gd:1899-1916 hud.</summary>
        public static PbHud Hud(PbState s)
        {
            var pbp = new List<int>();
            foreach (string pr in s.Active)
                pbp.Add((byte)Array.IndexOf(Problems, pr));   // (PackedByteArray.append)
            long secs = s.Pause <= 0.0 && s.RoundN > 0 ? GdMath.CeilI(Math.Max(0.0, RoundTime(s) - s.RoundT)) : -1;
            if (s.Overtime && s.Pause <= 0.0)
                secs = GdMath.CeilI(Math.Max(0.0, OtMax - s.OtT));
            var pb = new[]
            {
                s.Points[0], s.Points[1], s.RoundN, (int)secs, s.Winner, s.RoundWinner, s.Pause > 0.0 ? (int)GdMath.CeilI(s.Pause) : 0,
                AliveOf(s, 0), AliveOf(s, 1), TeamPlayers(s, 0).Count, TeamPlayers(s, 1).Count, s.Overtime && s.Pause <= 0.0 ? 1 : 0,
            };
            string? center = null;
            if (s.Pause > 0.0 && s.RoundN > 0)
            {
                if (s.Winner >= 0)
                    center = s.Winner < 2 ? GdFormat.F("%s WINS", TeamRules.TeamNames[s.Winner]) : "DRAW";
                else
                    center = GdFormat.F("%s\n%d", s.RoundWinner >= 0
                        ? GdFormat.F("%s TAKES ROUND %d", TeamRules.TeamNames[s.RoundWinner], (long)s.RoundN) : "DRAW", GdMath.CeilI(s.Pause));
            }
            return new PbHud(pb, pbp.ToArray(), center);
        }

        /// <summary>paintball.gd:1875-1892 prompt_for (client: _st, pred_mag, _cl_t, Controls.using_pad).</summary>
        public static string PromptFor(PbClient c, int pid)
        {
            if (!c.St.Has(pid))
                return "=";
            var st = c.St[pid];
            if ((st.Fl & 1) != 0)
                return "={grab} balloon    {slap} throw";
            var wd = Guns.W(Guns.Ids[st.W]);
            int mag = c.PredMag >= 0 && pid == c.Me ? c.PredMag : st.Mag;
            if ((st.Fl & 2) != 0)
                return "=";
            if (mag <= 0 && st.Res <= 0)
                return "=NO PAINT";
            if (mag < wd.Mag * 0.35 && st.Res > 0)
                return "={reload} reload";
            if (c.ClT < 14.0)
                // (aim is {slap} or {rotate}: on a controller that's LT, the shooter's aim trigger, next to RT fire)
                return GdFormat.F("={grab} fire    %s aim    {crouch} crouch", c.Pad ? "{rotate}" : "{slap}");
            return "=";
        }

        /// <summary>paintball.gd:1919-1921 records_stats labels: (outs, hits).</summary>
        public static (string Outs, string Hits) RecordsLabels() => ("Most outs in a match", "Most hits in a match");

        /// <summary>paintball.gd:1924-1946 results_text (awards and notes into s.Scoring).</summary>
        public static string ResultsText(PbState s)
        {
            var sc = s.Scoring!;
            var lines = new List<string> { "BACKYARD PAINTBALL", "" };
            if (s.Winner == 0 || s.Winner == 1)
            {
                var names = new List<string>();
                foreach (int pid in TeamIds(s, s.Winner))
                    names.Add(Nm(s, pid));
                lines.Add(GdFormat.F("%s WINS %d-%d", TeamRules.TeamNames[s.Winner], (long)s.Points[s.Winner], (long)s.Points[1 - s.Winner]));
                lines.Add(string.Join(", ", names));
                sc.NoteAll(TeamIds(s, s.Winner), "Won paintball");
            }
            else
                lines.Add("A DRAW. Everyone is purple now.");
            lines.Add("");
            sc.AwardTop(lines, s.OutsBy, "Eliminator: %s (%d outs)");
            sc.AwardTop(lines, s.Tags, "Sharpshooter: %s (%d hits)");
            sc.AwardTop(lines, s.Heads, "Headhunter: %s (%d headshots)");
            sc.AwardTop(lines, s.BalloonHits, "Heckler of the year: %s (%d balloon hits)");
            sc.AwardTop(lines, s.Dives, "Action hero: %s (%d slides and dives)");
            sc.AwardTop(lines, s.Survived, "Untouchable: %s (survived %d rounds)");
            sc.AwardTop(lines, s.Painted, "Human canvas: %s (painted %d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.Ff, "Friendly fire: %s (%d teammates painted)", AwardKind.Shame);
            sc.AwardTop(lines, s.DogVictims, "Robbed by a dog: %s (%d times)", AwardKind.Shame);
            sc.AwardTop(lines, s.DogCatchers, "Dog catcher: %s (sent Biscuit inside %d times)");
            return string.Join("\n", lines);
        }

        /// <summary>paintball.gd:1949-1953 _nm (mode.gd pname_of: the Net.players name, else the body's, else "someone").</summary>
        public static string Nm(PbState s, int pid)
        {
            if (s.Bodies.Has(pid) && !s.Bodies[pid].Dead)
                return s.Bodies[pid].PName;
            if (s.Roster.Has(pid))
                return s.Roster[pid];
            return "someone";
        }

        /// <summary>
        /// paintball.gd:2520-2535 my_spread. me = the body of my peer id (null: none; _me() is also null when
        /// !c.Multiplayer, which MySpread checks); sndV = its "_snd_v" (null: not a Vector3); puppet = me.puppet.
        /// local_buttons() = c.LocalButtons.
        /// </summary>
        public static double MySpread(PbClient c, PbBody? me, Vector3? sndV, bool puppet)
        {
            if (!c.Multiplayer)
                me = null;
            PbSt? st = c.Multiplayer && c.St.Has(c.Me) ? c.St[c.Me] : null;
            if (me == null || st == null)
                return 2.0;
            int b = c.LocalButtons;
            Vector3 vel = sndV ?? Vector3.Zero;
            if (!puppet)
                vel = me.Vel;
            double hs = new Vector2(vel.X, vel.Z).LengthGd();
            bool ads = (b & (4 | 64)) != 0;
            bool crouch = (b & 256) != 0 || (st.Fl & 16) != 0;
            bool sprint = (b & 16) != 0 && hs > 4.0 && !ads && !crouch;
            return Guns.Spread(Guns.Ids[st.W], c.G.Get("ads", ads ? 1.0 : 0.0), crouch, hs, Math.Abs(vel.Y) > 2.5, sprint,
                c.G.Get("bloom", 0.0));
        }
    }
}
