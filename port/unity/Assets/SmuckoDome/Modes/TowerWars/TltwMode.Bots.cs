using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// team_line_tower_wars.gd:1845-2124, the bots (P4-TW-21): the brains are Core <see cref="TltwBots"/> (the serpentine
    /// plan per race role, defence vs what is coming, research, sends, HOA chips, slapping pests in the yard); this is
    /// their body: where a bot is, its velocity / knocked / facing, and the stick and buttons it pushes. Bots drive bot
    /// yards (BOTS ON), the host's yard on autopilot (labs), and --bot test clients.
    /// </summary>
    public sealed partial class TltwMode : ITltwBotBody
    {
        public TltwBots? Bots;

        bool ITwBotBody.Instant => Instant;
        PlayerBody? Body(long pid) => Game.PlayersByPeer.TryGetValue((int)pid, out var p) && p != null && p.Valid ? p as PlayerBody : null;
        Vec3? ITwBotBody.PosOf(long pid) => Body(pid)?.Position;
        Vec3 ITltwBotBody.VelocityOf(long pid) => Body(pid)?.Velocity ?? Vec3.Zero;
        double ITltwBotBody.KnockedOf(long pid) => Body(pid)?.Knocked ?? 0.0;
        Vec3 ITltwBotBody.FacingOf(long pid) => Body(pid)?.Facing ?? new Vec3(0, 0, -1);

        void ITwBotBody.Steer(long pid, Vec2 move) =>
            Game.Inputs[(int)pid] = new InputFrame { Move = move, Raw = move, Aim = move == Vec2.Zero ? new Vec3(0, 0, -1) : new Vec3(move.X, 0, move.Y), CamOrigin = GdVec.Inf };

        void ITltwBotBody.Press(long pid, Vec2 move, Vec3 aim, int buttons) =>
            Game.Inputs[(int)pid] = new InputFrame { Move = move, Raw = move, Aim = aim, Held = (Buttons)buttons, CamOrigin = GdVec.Inf };

        void BotsSetup() => Bots = new TltwBots(M!, this, _botsOn).Attach();
        void BotForget(int lane) => Bots?.Forget(lane);

        /// <summary>team_line_tower_wars.gd:852-858 _exit_tree: the bots' inputs go with the mode.</summary>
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
