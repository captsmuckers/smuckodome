// games/floor_is_lava/game.gd 2122-2458: touching the lava, hot-foot, toast, the lurkers (drag, splash, swap),
// dry spots and the lurker bot (card P4-FIL-10). See LavaRules.cs.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:2114-2119 alive_ids</summary>
        public List<int> AliveIds() => throw new NotImplementedException();

        /// <summary>game.gd:2122-2147 _touch_tick</summary>
        public void TouchTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2157-2180 _hotfoot</summary>
        public void Hotfoot(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2183-2212 _toast</summary>
        public void ToastPlayer(LavaPlayer p, string how = "toasted") => throw new NotImplementedException();

        /// <summary>game.gd:2215-2216 _to_bench (two G.RandfRange draws)</summary>
        public void ToBench(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2219-2232 _to_lurker (at null = where they are)</summary>
        public void ToLurker(LavaPlayer p, Vector3? at = null) => throw new NotImplementedException();

        /// <summary>game.gd:2235-2242 _unlurk</summary>
        public void Unlurk(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2245-2246 _cd_scale</summary>
        public double CdScale() => throw new NotImplementedException();

        /// <summary>game.gd:2249-2290 _lurk_tick</summary>
        public void LurkTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2293-2309 _drag_target</summary>
        public LavaPiece? DragTarget(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2312-2325 _drag_piece</summary>
        public void DragPiece(LavaPlayer p, LavaPiece pc) => throw new NotImplementedException();

        /// <summary>game.gd:2328-2358 lurker_splash (the blob: Spawn("", from, 3.0, vel), Lurker = pid)</summary>
        public void LurkerSplash(LavaPlayer p, Vector3 aim) => throw new NotImplementedException();

        /// <summary>game.gd:2361-2372 on_splat (body null = not a player)</summary>
        public void OnSplat(LavaBody prop, LavaPlayer? body) => throw new NotImplementedException();

        /// <summary>game.gd:2375-2378 _last_perch_tick</summary>
        public void LastPerchTick(LavaPlayer p) => throw new NotImplementedException();

        /// <summary>game.gd:2381-2404 _try_swap</summary>
        public int TrySwap(LavaPlayer victim) => throw new NotImplementedException();

        /// <summary>game.gd:2407-2419 _dry_spot_near</summary>
        public Vector3 DrySpotNear(Vector3 at) => throw new NotImplementedException();

        /// <summary>game.gd:2422-2457 _lurker_bot</summary>
        public LavaInput LurkerBot(LavaPlayer p, int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:2834-2835 _hash01</summary>
        public static double Hash01(double a) => throw new NotImplementedException();
    }
}
