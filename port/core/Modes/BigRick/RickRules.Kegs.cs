using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-11 (group B5, PHASE4 "BrRules.Kegs.cs"): kegs, PUMP buttons, beer hoses, WOBBLE, tipping over, face slaps,
    // the keg chug.
    public static partial class RickRules
    {
        /// <summary>game.gd:3033-3035 _pump_pos: where a body stands to work keg i's PUMP button.</summary>
        public static Vector3 PumpPos(RickState s, int i) => throw new NotImplementedException();

        /// <summary>game.gd:3038-3040 _nearest_keg.</summary>
        public static int NearestKeg(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:3043-3044 _kegs_manned.</summary>
        public static bool KegsManned(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:3051-3110 _tick_kegs.</summary>
        public static void TickKegs(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3113-3114 on_button: a click is one stroke.</summary>
        public static void OnButton(RickWorld w, int pid, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3117-3127 on_hold: holding a PUMP button pumps.</summary>
        public static void OnHold(RickWorld w, int pid, string bid, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3130-3131 button_enabled.</summary>
        public static bool ButtonEnabled(RickState s, int pid, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3155-3162 _take_hose.</summary>
        public static void TakeHose(RickWorld w, int i, RickBody p) => throw new NotImplementedException();

        /// <summary>game.gd:3165-3171 _drop_hose.</summary>
        public static void DropHose(RickWorld w, int i) => throw new NotImplementedException();

        /// <summary>game.gd:3174-3177 _place_hose.</summary>
        public static void PlaceHose(RickBody p, RickEnt h, double wobble) => throw new NotImplementedException();

        /// <summary>prop.gd:418-428 spray_points: the beer stream's sample points from a hose at origin pointing fwd.</summary>
        public static List<Vector3> SprayPoints(Vector3 origin, Vector3 fwd, int n, double dt, double up) => throw new NotImplementedException();

        /// <summary>game.gd:3180-3204 _spray.</summary>
        public static void Spray(RickWorld w, RickBody p, RickEnt h, double flow, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3207-3219 _tip_over.</summary>
        public static void TipOver(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3222-3227 _tick_tipped.</summary>
        public static void TickTipped(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3230-3243 _tick_face_slaps.</summary>
        public static void TickFaceSlaps(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3246-3261 _tick_chug.</summary>
        public static void TickChug(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3264-3269 _end_chug.</summary>
        public static void EndChug(RickWorld w, bool stopped) => throw new NotImplementedException();
    }
}
