// games/floor_is_lava/game.gd 1797-1975 (round_tick's real path, _last_in, _floor_tick, _parkour_sfx), 2092-2111
// (perches), 2460-2595 (bounds, the end, voice, hud lines, prompt, results, records), 4966-4982 (unstuck)
// (card P4-FIL-11). See LavaRules.cs.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>perches(): {"p": top centre, "r": rough radius, "pc": piece or null}.</summary>
    public sealed record LavaPerch(Vector3 P, double R, LavaPiece? Pc);

    public sealed partial class LavaRules
    {
        /// <summary>game.gd:1797-1885 round_tick, the play path (no lab: the lab dispatch is the PlayMode cards'):
        /// _lava_tick, _lurk_tick, _touch_tick, _floor_tick, _bounds_tick, the end. LAVA_DEBUG printing is not ported.</summary>
        public void RoundTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1888-1901 _last_in</summary>
        public List<int> LastIn(List<int> ids) => throw new NotImplementedException();

        /// <summary>game.gd:1904-1935 _floor_tick</summary>
        public void FloorTick() => throw new NotImplementedException();

        /// <summary>game.gd:1940-1975 _parkour_sfx</summary>
        public void ParkourSfx(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2092-2111 perches</summary>
        public List<LavaPerch> Perches()
        {
            var output = new List<LavaPerch>();
            foreach (var pc in Pieces)
            {
                if (pc.E.Dead)
                    continue;
                var e = pc.E;
                Vector3 s = pc.S;
                var ext = new List<Vector3> { new Vector3(e.BX.X, 0f, e.BX.Z) * s.X, new Vector3(e.BY.X, 0f, e.BY.Z) * s.Y, new Vector3(e.BZ.X, 0f, e.BZ.Z) * s.Z };
                GdSort.Custom(ext, (u, v) => u.LengthGd() > v.LengthGd());
                double r = GdMath.Clamp(ext[1].LengthGd() * 0.5, 0.2, 1.0);
                if (ext[1].LengthGd() < 0.4)
                    continue;
                output.Add(new LavaPerch(new Vector3(e.Pos.X, (float)TopOfPiece(pc), e.Pos.Z), r, pc));
            }
            foreach (var f in Tower.Fixtures)
            {
                Vector3 s = f.S;
                output.Add(new LavaPerch(f.P, GdMath.Clamp(Math.Min(s.X, s.Z) * 0.5, 0.2, 1.0), null));
            }
            return output;
        }

        /// <summary>game.gd:2460-2475 _bounds_tick</summary>
        public void BoundsTick() => throw new NotImplementedException();

        /// <summary>game.gd:2478-2480 timeout_winners</summary>
        public List<int> TimeoutWinners() => throw new NotImplementedException();

        /// <summary>game.gd:2483-2489 on_player_fell (the spawn slot: G.Randi() % 8)</summary>
        public void OnPlayerFell(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2492-2496 on_slap</summary>
        public void OnSlap(LavaPlayer? a, LavaPlayer? b) => throw new NotImplementedException();

        /// <summary>game.gd:2499-2504 voice_fx (super: "")</summary>
        public string VoiceFx(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2518-2522 round_lines</summary>
        public List<string> RoundLines() => throw new NotImplementedException();

        /// <summary>game.gd:2525-2531 prompt_for (reads ClO / ClSw / ClF)</summary>
        public string PromptFor(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2534-2539 results_rank (inRoster: Net.players.has or players_by_peer.has)</summary>
        public SmuckoDome.Core.Gd.GdDict<int, int> ResultsRank() => throw new NotImplementedException();

        /// <summary>game.gd:2542-2543 results_unit</summary>
        public static string ResultsUnit() => throw new NotImplementedException();

        /// <summary>game.gd:2552-2567 extra_results (awards through Scoring)</summary>
        public List<string> ExtraResults() => throw new NotImplementedException();

        /// <summary>game.gd:2575-2576 clip_skip</summary>
        public bool ClipSkip(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2580-2581 tower_name: LevelSeed.label(tower_seed, "Tower") ("Classic tower" / "Tower N").</summary>
        public string TowerName() => throw new NotImplementedException();

        /// <summary>game.gd:4966-4972 unstuck_point (super: where they are)</summary>
        public Vector3 UnstuckPoint(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:4975-4982 unstuck_allowed</summary>
        public string UnstuckAllowed(LavaPlayer p) => throw new NotImplementedException();
    }
}
