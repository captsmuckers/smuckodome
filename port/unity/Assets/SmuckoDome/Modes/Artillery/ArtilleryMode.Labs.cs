using System;
using System.Collections.Generic;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Quat = System.Numerics.Quaternion;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Modes.Artillery
{
    /// <summary>
    /// games/artillery/labs.gd as <see cref="IMatchLab"/> (the labs that need no messages yet): configure 62-94,
    /// start 96-106 (bot bodies 900+), tick 118-149, on_event 151-233, art_weapons' drives/drive/_drive_plate/_jet_tick/
    /// _weapons_report 235-320, _prac_started 431-445, _sudden_report 446-462, _report 700-709. LabM is lab_m, LabDone
    /// ends the test's loop. art_terrain is dotnet (TerrainGridTests / ART-06); art_human, art_guard and art_net come with
    /// ART-09 (they go through the messages).
    /// </summary>
    public sealed partial class ArtilleryMode : IMatchLab
    {
        static readonly string[] Seq = { "rocket", "grenade", "shotgun", "airstrike", "jetpack", "plate" };
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly List<string> _fails = new List<string>();
        readonly List<object?> _seaLog = new List<object?>();
        readonly GdDict<int, (double T, string W, double Fuse)> _launchT = new GdDict<int, (double, string, double)>();
        double _labT;
        int _wi = -1;
        bool _sgCheck;
        // art_weapons: the jump pack / plate turns
        bool _jetOn, _plOn;
        double _jetY0, _jetMax, _jetT, _plT;
        Vec2 _plAt;
        bool _plWas;
        int _plSeq;

        long LI(string k) => GdVar.Int(LabM.Get(k, 0L));

        /// <summary>labs.gd:62-94 configure</summary>
        void LabCfgure()
        {
            var c = M.LabCfg;
            switch (Lab)
            {
                case "art_ffa_2": c["squads"] = 2L; break;
                case "art_ffa_4": c["squads"] = 4L; break;
                case "art_ffa_6": c["squads"] = 6L; break;
                case "art_weapons":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["map"] = "test", ["seed"] = 0L, ["units"] = 2L, ["hp"] = 1000L, ["sd_rotations"] = 99L,
                        ["skill"] = 1.0, ["think"] = 0.3, ["first"] = 0L, ["wind_fixed"] = 4.0, ["hazards"] = "off",
                        ["spawns"] = new List<object?> { new List<object?> { 17.0, 78.0 }, new List<object?> { 22.0, 84.0 } } });
                    break;
                case "art_sudden":
                case "art_practice":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["map"] = "test", ["seed"] = 0L, ["units"] = 1L, ["hp"] = 1000L,
                        ["sd_rotations"] = 1L, ["think"] = 0.2, ["weapon"] = "skip", ["hazards"] = "off" });
                    break;
                case "art_empty":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["order"] = new List<object?>() });
                    break;
                case "art_terrain":
                    c["squads"] = 2L;
                    break;
            }
        }

        /// <summary>labs.gd:96-106 start: the bot bodies 900, 901, ... (the host is 1).</summary>
        void LabStart()
        {
            long n = GdVar.Int(M.LabCfg.Get("squads", 2L));
            for (int k = 0; k < n - 1; k++)
            {
                int pid = 900 + k;
                var col = Rgba.FromHsv(k * 0.27, 0.6, 0.9);
                Gs.SpawnAt("player", RoundSpawn(pid, k + 1), Quat.Identity,
                    new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot" + k, ["color"] = new List<object?> { (double)col.R, (double)col.G, (double)col.B } });
            }
            if (Lab == "art_practice")
                Rounds.Practicing = true;   // (as the pre-match screen's practice sets it)
        }

        void IMatchLab.OnStarted()
        {
            if (Lab == "art_practice")
            {
                PracStarted();
                return;
            }
            LabM["squads"] = (long)M.Squads.Count;
            LabM["units"] = (long)M.Units.Count;
            LabM["map"] = M.Terrain.MapId;
            LabM["seed"] = M.LevelSeed;
        }

        /// <summary>labs.gd:118-149 tick</summary>
        void IMatchLab.Tick(double dt)
        {
            _labT += dt;
            switch (Lab)
            {
                case "art_practice":
                    if (_labT > 1800.0) { Fail("practice didn't start over"); Report(); }
                    break;
                case "art_ffa_2":
                case "art_ffa_4":
                case "art_ffa_6":
                    if (_labT > 2400.0) { Fail(GdFormat.F("no winner after %.0f s of play (turn %d, rotation %d)", _labT, (long)M.TurnN, (long)M.RotationN)); Report(); }
                    break;
                case "art_weapons":
                    if (_sgCheck)
                    {
                        _sgCheck = false;
                        LabM["shotgun_turn_ended"] = M.TPhase == "retreat" || M.TPhase == "settle";
                    }
                    if (_labT > 400.0) { Fail(GdFormat.F("weapon sequence stuck at %d", (long)_wi)); Report(); }
                    break;
                case "art_sudden":
                    if (_labT > 900.0) { Fail(GdFormat.F("the sea never finished it (rotation %d, sea %.1f)", (long)M.RotationN, M.Sea)); Report(); }
                    break;
            }
        }

        static double Sn(double v, double s) => GdMath.Snapped(v, s);
        static List<object?> P2(Vec2 p) => new List<object?> { Sn(p.X, 0.01), Sn(p.Y, 0.01) };

        /// <summary>labs.gd:151-233 on_event</summary>
        void IMatchLab.OnEvent(string what, GdDict<string, object?> d)
        {
            switch (what)
            {
                case "turn":
                    _seaLog.Add(Sn(M.Sea, 0.01));
                    if (Lab == "art_weapons")
                    {
                        _wi += 1;
                        M.LabCfg["weapon"] = _wi < Seq.Length ? Seq[_wi] : "skip";
                        if (_wi >= Seq.Length)
                            WeaponsReport();
                    }
                    break;
                case "launch":
                {
                    int id = (int)GdVar.Int(d["id"]);
                    _launchT[id] = (_labT, GdVar.Str(d["w"]), GdVar.Float(d["fuse"]));
                    LabM["launched"] = GdVar.Str(d["w"]);
                    LabM["power"] = Sn(GdVar.Float(d["power"]), 0.01);
                    if (Lab == "art_weapons" && GdVar.Str(d["w"]) == "rocket" && M.CurrentBot != null)
                        LabM["rocket_pred"] = P2(M.CurrentBot.Pred);
                    break;
                }
                case "boom":
                {
                    string w = GdVar.Str(d["w"]);
                    if (w == "mine" || w == "drum")
                        LabM["hazard_booms"] = LI("hazard_booms") + 1;
                    int sid = (int)GdVar.Int(d["sid"]);
                    if (_launchT.TryGetValue(sid, out var l))
                    {
                        var p = (Vec2)d["p"]!;
                        if (l.W == "rocket" && !LabM.Has("rocket_hit"))
                            LabM["rocket_hit"] = P2(p);
                        if (l.W == "grenade" && !LabM.Has("grenade_fuse_s"))
                        {
                            LabM["grenade_fuse_s"] = Sn(_labT - l.T, 0.01);
                            LabM["grenade_fuse_set"] = l.Fuse;
                        }
                        if (l.W == "airstrike")
                            LabM["airstrike_booms"] = LI("airstrike_booms") + 1;
                    }
                    break;
                }
                case "hitscan":
                    LabM["shotgun_shots"] = LI("shotgun_shots") + 1;
                    if (GdVar.Int(d["left"]) <= 0)
                        _sgCheck = true;   // (checked next tick: the turn moves on right after this event)
                    if (GdVar.Int(d["unit"]) != 0)
                        LabM["shotgun_hits"] = LI("shotgun_hits") + 1;
                    break;
                case "strike":
                    LabM["airstrike_bombs"] = GdVar.Int(d["n"]);
                    if (d["ids"] is System.Collections.IEnumerable ids)
                        foreach (var o in ids)
                            _launchT[(int)GdVar.Int(o)] = (_labT, "airstrike", -1.0);
                    break;
                case "sudden":
                    LabM["sudden_at_rotation"] = GdVar.Int(d["rot"]);
                    LabM["sea_rate"] = Sn(GdVar.Float(d["rate"]), 0.01);
                    LabM["map_top"] = Sn(GdVar.Float(d["top"]), 0.1);
                    break;
                case "drown":
                    LabM["drowned"] = LI("drowned") + 1;
                    break;
                case "practice_reset":
                    LabM["resets"] = LI("resets") + 1;
                    LabM["reset_clean"] = !M.Started && M.Squads.Count == 0 && M.Units.Count == 0 && M.Shots.Count == 0 && M.Props.Count == 0
                        && M.Terrain.Seq == 0 && M.Terrain.FullHash() == GdVar.Int(LabM.Get("_hash0", -1L))
                        && M.TurnN == 0 && M.RotationN == 0 && !M.Sudden && GdMath.IsEqualApprox(M.Sea, Terrain.Sea0);
                    break;
                case "over":
                {
                    int winners = d["squads"] is System.Collections.ICollection sq ? sq.Count : 0;
                    LabM["winners"] = (long)winners;
                    LabM["turns"] = (long)M.TurnN;
                    LabM["rotations"] = (long)M.RotationN;
                    LabM["sudden"] = M.Sudden;
                    LabM["game_s"] = Sn(_labT, 0.1);
                    switch (Lab)
                    {
                        case "art_empty":
                            LabM["phase"] = Phase == RoundPhase.Post ? "post" : Phase.ToString().ToLowerInvariant();
                            if (winners != 0 || M.Squads.Count != 0 || Phase != RoundPhase.Post)
                                Fail("an empty match didn't end at once");
                            Report();
                            break;
                        case "art_practice":
                            LabM["overs"] = LI("overs") + 1;
                            break;
                        case "art_ffa_2":
                        case "art_ffa_4":
                        case "art_ffa_6":
                            if (winners < 1 || winners > 2)
                                Fail(GdFormat.F("%d winners", (long)winners));
                            Report();
                            break;
                        case "art_sudden":
                            SuddenReport();
                            break;
                        case "art_weapons":
                            if (_wi < Seq.Length)
                                Fail(GdFormat.F("the match ended before the weapon sequence (%d)", (long)_wi));
                            Report();
                            break;
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ art_weapons (labs.gd:235-320)

        /// <summary>The lab drives the jump pack and plate turns itself (bots don't fly).</summary>
        bool IMatchLab.Drives(Unit u)
        {
            string w = GdVar.Str(M.LabCfg.Get("weapon", ""));
            return Lab == "art_weapons" && (w == "jetpack" || w == "plate") && M.TPhase == "aim";
        }

        ArtCtl IMatchLab.Drive(Unit u, double dt)
        {
            if (GdVar.Str(M.LabCfg["weapon"]) == "plate")
                return DrivePlate(u, dt);
            if (!_jetOn)
            {
                _jetOn = true;
                _jetY0 = _jetMax = u.Y;
                _jetT = 0.0;
                M.Pick(Weapons.IndexOf("jetpack"), 3);
            }
            _jetT += dt;
            _jetMax = Math.Max(_jetMax, u.Y);
            if (!LabM.Has("jet_done"))
                LabM["jet_rise_m"] = Sn(_jetMax - _jetY0, 0.01);
            int b = 0;
            if (_jetT > 0.3 && _jetT < 0.4)
                b = 2;   // switch it on
            else if (_jetT > 0.5 && _jetT < 2.0)
                b = 1;   // thrust up
            if (_jetT > 2.0 && u.Ground && !LabM.Has("jet_done"))
            {
                LabM["jet_done"] = true;
                M.Pick(Weapons.IndexOf("skip"), 3);
            }
            if (LabM.Has("jet_done") && _jetT > 2.2)
                b = GdMath.FMod(_jetT, 0.2) < 0.1 ? 2 : 0;   // Hold Position: end the turn
            return new ArtCtl { Dir = 0, B = b, Aim = M.Muzzle(u) + new Vec2(1, 0) };
        }

        /// <summary>The plate turn: a plate 3 m ahead and 2.5 m up, where there was air; then end the turn.</summary>
        ArtCtl DrivePlate(Unit u, double dt)
        {
            if (!_plOn)
            {
                _plOn = true;
                _plAt = M.Muzzle(u) + new Vec2(u.Facing * 3.0f, 2.5f);
                _plT = 0.0;
                _plWas = M.Terrain.IsSolid(_plAt.X, _plAt.Y);
                _plSeq = (int)M.Terrain.Seq;
                M.Pick(Weapons.IndexOf("plate"), 3);
            }
            _plT += dt;
            int b = 0;
            if (_plT > 0.2 && _plT < 0.3)
                b = 2;
            if (_plT > 0.6 && !LabM.Has("plate_solid"))
            {
                LabM["plate_solid"] = M.Terrain.IsSolid(_plAt.X, _plAt.Y) && !_plWas;
                LabM["plate_seq"] = (long)(M.Terrain.Seq - _plSeq);
                LabM["plate_turn_kept"] = M.TPhase == "aim";
                M.Pick(Weapons.IndexOf("skip"), 3);
            }
            if (LabM.Has("plate_solid") && _plT > 0.8)
                b = GdMath.FMod(_plT, 0.2) < 0.1 ? 2 : 0;
            return new ArtCtl { Dir = 0, B = b, Aim = _plAt };
        }

        void WeaponsReport()
        {
            if (LabM.Get("rocket_pred", null) is List<object?> rp && LabM.Get("rocket_hit", null) is List<object?> rh)
            {
                double miss = Vec2.Distance(new Vec2((float)GdVar.Float(rp[0]), (float)GdVar.Float(rp[1])), new Vec2((float)GdVar.Float(rh[0]), (float)GdVar.Float(rh[1])));
                LabM["rocket_miss_m"] = Sn(miss, 0.01);
                if (miss > 0.5)
                    Fail(GdFormat.F("rocket landed %.2f m from the solve", miss));
            }
            else
                Fail("no rocket solve/hit");
            if (Math.Abs(GdVar.Float(LabM.Get("grenade_fuse_s", 0.0)) - GdVar.Float(LabM.Get("grenade_fuse_set", 3.0))) > 0.1)
                Fail("grenade went off after " + GdVar.Str(LabM.Get("grenade_fuse_s", null)) + " s");
            if (LI("shotgun_shots") != 2 || !GdVar.Truthy(LabM.Get("shotgun_turn_ended", false)))
                Fail(GdFormat.F("shotgun: %d shots, turn ended %s", LI("shotgun_shots"), GdVar.Str(LabM.Get("shotgun_turn_ended", null))));
            if (LI("airstrike_booms") < 4 || LI("airstrike_bombs") != 5)
                Fail(GdFormat.F("airstrike: %d bombs, %d booms", LI("airstrike_bombs"), LI("airstrike_booms")));
            if (GdVar.Float(LabM.Get("jet_rise_m", 0.0)) < 2.0)
                Fail("jump pack rose " + GdVar.Str(LabM.Get("jet_rise_m", null)) + " m");
            if (!GdVar.Truthy(LabM.Get("plate_solid", false)) || LI("plate_seq") != 1 || !GdVar.Truthy(LabM.Get("plate_turn_kept", false)))
                Fail("steel plate");
            Report();
        }

        // ------------------------------------------------------------------ art_practice / art_sudden

        void PracStarted()
        {
            LabM["starts"] = LI("starts") + 1;
            if (LI("starts") == 1)
            {
                LabM["_hash0"] = M.Terrain.FullHash();
                LabM["squads"] = (long)M.Squads.Count;
                return;
            }
            LabM["squads_again"] = (long)M.Squads.Count;
            if (LI("overs") < 1 || LI("resets") < 1 || !GdVar.Truthy(LabM.Get("reset_clean", false)) || LI("squads_again") != LI("squads"))
                Fail("practice restart");
            Report();
        }

        void SuddenReport()
        {
            long sdr = GdVar.Int(M.LabCfg["sd_rotations"]);
            LabM["sea_by_turn"] = new List<object?>(_seaLog);
            if (!LabM.Has("sudden_at_rotation"))
                Fail("sudden death never started");
            for (int i = 1; i < _seaLog.Count; i++)
                if (GdVar.Float(_seaLog[i]) < GdVar.Float(_seaLog[i - 1]))
                    Fail("the sea went down");
            if (LI("drowned") < 1)
                Fail("nobody drowned");
            if (M.RotationN > sdr + 5)
                Fail(GdFormat.F("took %d rotations (sudden death at %d)", (long)M.RotationN, sdr));
            Report();
        }

        void Fail(string why) => _fails.Add(why);

        /// <summary>labs.gd:700-709 _report (once).</summary>
        void Report()
        {
            if (LabDone)
                return;
            LabDone = true;
            if (_fails.Count > 0)
                LabM["FAIL"] = string.Join("; ", _fails.GetRange(0, Math.Min(6, _fails.Count)));
        }
    }
}
