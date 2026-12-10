using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-04 (group A2, PHASE4 "BrRules.Food.cs"): thrown food: the mouth, boops, friendly fire, aim assist.
    public static partial class RickRules
    {
        /// <summary>game.gd:1122-1128 _push_rick: his body shows the server's yaw / pose / restart (the rent prop's
        /// transform and flags are engine side: yaw, pose id | (restart &amp; 7) &lt;&lt; 5).</summary>
        public static void PushRick(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:1217-1265 _tick_food: every loose food: held, thrown (assist), in the mouth, a boop, a friend
        /// hit, landed.</summary>
        public static void TickFood(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1268-1274 _hits_friend.</summary>
        public static bool HitsFriend(RickWorld w, int by, Vector3 a, Vector3 b) => throw new NotImplementedException();

        /// <summary>game.gd:1277-1279 _near_body: by his belly.</summary>
        public static bool NearBody(RickState s, Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:1282-1284 _airborne: up in the air off the trampoline.</summary>
        public static bool Airborne(RickWorld w, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:1288-1310 _assist: if a throw from p0 at v passes within radius of the mouth m, the velocity
        /// bent toward it (lerp ASSIST_K); null when it does not.</summary>
        public static Vector3? AssistVel(Vector3 p0, Vector3 v, Vector3 m, double radius) => throw new NotImplementedException();

        /// <summary>game.gd:1313-1320 _flip_bonk: grill food coming down on heads.</summary>
        public static void FlipBonk(RickWorld w, Vector3 a, Vector3 b) => throw new NotImplementedException();

        /// <summary>game.gd:1323-1344 _eat: in the mouth.</summary>
        public static void Eat(RickWorld w, RickEnt e, RickFoodState st, Vector3 m) => throw new NotImplementedException();

        /// <summary>game.gd:1347-1359 _boop: a hit on his head or belly.</summary>
        public static void BoopHit(RickWorld w, int by, Vector3 pos) => throw new NotImplementedException();
    }
}
