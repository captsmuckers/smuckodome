using System;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-19b wiring (game.gd:313 / 389-392 / 1561 / 1691 / 1784): the critters (LavaEnemies) on every peer;
    /// the server resets them per round at the CRITTERS level (en_lab.gd level_for: LOTS in the critter labs, OFF in
    /// the other lava_* labs), ticks them every server tick and spawns floor f+1's when floor f's hatches open (Core's
    /// "en_open" call); clients get the 10 Hz packet (LavaCritterMsg 704).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public LavaEnemies Enemies = null!;

        void EnemiesSetup()
        {
            Enemies = new LavaEnemies(this);
            Game.Net.Register<LavaCritterMsg>((ushort)(MessageIds.FloorIsLava + 4));
            _subs.Add(Game.Net.OnClient<LavaCritterMsg>(m =>
            {
                if (!Game.IsServer)
                    Enemies.OnPacket(m.Buf);
            }));
        }

        /// <summary>en_lab.gd:63-70 level_for: the setting in play and outside FIL's labs; LOTS in the critter labs, OFF
        /// in the other lava_* labs (they measure routes, pace, feel).</summary>
        public static string LevelFor(string lab, object? v)
        {
            string s = v as string ?? "some";
            if (lab == "" || !lab.StartsWith("lava_", StringComparison.Ordinal) || lab == "lava_en_off")
                return s;
            if (lab.StartsWith("lava_en_", StringComparison.Ordinal) || lab == "lava_climb_en")
                return "lots";
            return "off";
        }

        /// <summary>A sound from the critters (the mode's sfx path: sent, tallied).</summary>
        public void SfxPublic(string ev, Vec3 pos, double size, double pitch) => SfxOut(ev, pos, size, pitch);

        /// <summary>A sound a client makes from a critter's state change (no audio yet: tallied).</summary>
        public void HearPublic(string ev) => Hear(ev);
    }
}
