using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd:1600-1902, the bots (P4-TW-11): the brains are Core <see cref="LtwBots"/> (the serpentine maze plan,
    /// defence vs threat, launchers for drones, research, sends); this is their body: where a bot stands and the stick it
    /// pushes to walk to the tile (or the driveway) before it acts. Bots drive bot yards (BOTS ON), the host's yard on
    /// autopilot (labs), and --bot test clients.
    /// </summary>
    public sealed partial class LtwMode : ITwBotBody
    {
        public LtwBots? Bots;

        bool ITwBotBody.Instant => Instant;

        Vec3? ITwBotBody.PosOf(long pid) => Game.PlayersByPeer.TryGetValue((int)pid, out var p) && p != null && p.Valid ? p.Position : (Vec3?)null;

        void ITwBotBody.Steer(long pid, Vec2 move)
        {
            if (move == Vec2.Zero)
                Game.Inputs[(int)pid] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf };
            else
                Game.Inputs[(int)pid] = new InputFrame { Move = move, Raw = move, Aim = new Vec3(move.X, 0, move.Y), CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf };
        }

        void BotsSetup() => Bots = new LtwBots(M!, this, _botsOn).Attach();
        void BotForget(int lane) => Bots?.Forget(lane);
        List<(int Cell, int Kind)> BotPlan(int lane) => LtwBots.BotPlan(M!, lane);

        /// <summary>line_tower_wars.gd:2009-2013 _exit_tree: the bots' inputs go with the mode.</summary>
        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Game == null)
                return;
            foreach (var k in new List<int>(Game.Inputs.Keys()))
                if (k < 0)
                    Game.Inputs.Remove(k);
        }
    }
}
