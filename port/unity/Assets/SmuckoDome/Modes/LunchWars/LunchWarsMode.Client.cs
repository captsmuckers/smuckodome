using System;
using System.Collections.Generic;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>P4-LW-39: the client's sounds and keys (lunch_wars.gd 2401-2432 CAST_SFX / on_cast's sounds, 1295-1313
    /// local_input_bits). The 31 audio/lw_* banks come with AssetSync (audio/&lt;event&gt;/*.ogg); the relays' sounds
    /// (sfx / team_cue / cue_to) play through LW-31's messages. prompt_for stays "" (the owner's rule cuts the
    /// instruction text: the lunch box's own label says it is stolen).</summary>
    public sealed partial class LunchWarsMode
    {
        /// <summary>lunch_wars.gd 2401-2412 CAST_SFX: each ability's icon -&gt; [audio/&lt;event&gt;/ folder, pitch].</summary>
        public static readonly Dictionary<string, (string Ev, double Pitch)> CAST_SFX = new Dictionary<string, (string, double)>
        {
            ["bash"] = ("impact_heavy", 1.0),
            ["tape"] = ("tape", 1.0),
            ["flop"] = ("impact_heavy", 0.75),
            ["fort"] = ("clunk", 1.0),
            ["hug"] = ("puff", 1.2),
            ["sticker"] = ("clink", 1.3),
            ["juice"] = ("gulp", 1.0),
            ["notnap"] = ("bell", 1.1),
            ["peas"] = ("kart_pop", 1.4),
            ["hop"] = ("jump", 1.1),
            ["marbles"] = ("clink", 0.85),
            ["slingshot"] = ("kart_boost", 0.8),
            ["pillow"] = ("puff", 1.0),
            ["sneak"] = ("poof", 1.3),
            ["tackle"] = ("oof", 1.0),
            ["pillowfight"] = ("puff", 0.85),
            ["geyser"] = ("steam", 1.0),
            ["fizzbomb"] = ("steam", 1.35),
            ["socks"] = ("kart_charge", 1.2),
            ["volcano"] = ("boom", 0.8),
            ["glue"] = ("splat", 1.0),
            ["turret"] = ("clunk", 1.25),
            ["rally"] = ("whistle", 1.0),
            ["golem"] = ("impact_heavy", 0.65),
            ["bubble"] = ("kart_pop", 0.8),
            ["boost"] = ("kart_boost", 1.2),
            ["suds"] = ("splash", 1.2),
            ["giantbubble"] = ("kart_pop", 0.6),
            ["fetch"] = ("whistle", 1.3),
            ["treat"] = ("gulp", 1.3),
            ["raise"] = ("jingle", 1.0),
            ["dogs"] = ("whistle", 0.85),
            ["taunt"] = ("lw_taunt", 1.0),
        };

        /// <summary>lunch_wars.gd 2426-2432 on_cast's sounds: the hero's own cast sound (ultimates: bigger, over the lw_ult
        /// hit), as a kid's sound (team loudness).</summary>
        void CastSounds(int pid, int slot, LunchHero hero, Vec3 pos)
        {
            string icon = LunchHeroes.AbOf(hero, slot).Icon;
            if (!CAST_SFX.TryGetValue(icon, out var sx))
                return;
            var at = pos + Vec3.UnitY * 0.8f;
            int t = R.Teams.Get(pid, 0);
            var E = (ILunchEngine)this;
            if (slot == 3)   // (ultimates sound BIG: a sub hit with a crash and a long tail under the hero's own sound)
                E.Sfx("lw_ult", at, 1.5, sx.Ev != "lw_taunt" ? sx.Pitch : 1.0, t, pid);
            E.Sfx(sx.Ev, at, slot == 3 ? 1.5 : 1.0, sx.Pitch, t, pid);
        }

        /// <summary>lunch_wars.gd 1298-1312 local_input_bits: on a pad R is B and learning is LB + the ability button (only
        /// while you have a point; otherwise LB is just sprint). The keyboard is untouched.</summary>
        public override Buttons LocalInputBits(Buttons bIn)
        {
            LocalBits = !SmuckoDome.Game.Input.InputDevices.UsingPad ? bIn : PadBits(bIn, PadB(), R.Cs?.Me?.Pts ?? 0);
            return LocalBits;
        }

        /// <summary>This window's own buttons as last sampled (the local swing on the press reads them).</summary>
        public Buttons LocalBits;

        /// <summary>The remap itself (pure): reload and learn come off; B is reload; sprint (LB) with a point is learn.</summary>
        public static Buttons PadBits(Buttons bIn, bool padB, long pts)
        {
            int b = (int)bIn & ~(128 | 256);
            if (padB)
                b |= 128;
            if ((b & 16) != 0 && pts > 0)
                b |= 256;
            return (Buttons)b;
        }

        static bool PadB()
        {
            foreach (var g in UnityEngine.InputSystem.Gamepad.all)
                if (g.buttonEast.isPressed)
                    return true;
            return false;
        }
    }
}
