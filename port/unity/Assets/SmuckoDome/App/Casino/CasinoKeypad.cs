using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/keypad.gd:122-170 (the engine half of S-CBTN's keypad, P4-CAS-15): the 4 x 3 keys and the yellow
    /// presets as machine buttons on a table; the pending bets themselves are Core <see cref="Keypad"/> (server), mirrored
    /// to each player alone. Messages flash on that player's LED (flash). The LED's drawing is the client card's.
    /// </summary>
    public sealed partial class CasinoKeypad
    {
        static readonly Rgba KeyCol = new Rgba(0.63f, 0.60f, 0.54f), ClearCol = new Rgba(0.75f, 0.17f, 0.14f), PresetCol = new Rgba(0.76f, 0.57f, 0.15f);   // (mid-tones: paler ones go white under the lamps)
        public readonly Keypad K;
        readonly CasinoButtons _b;
        readonly ICasinoHandler _h;
        /// <summary>keypad.gd key(): "tid|prefix".</summary>
        public string KeyId => _h.Id + "|" + K.Pre;

        public CasinoKeypad(CasinoButtons b, ICasinoHandler h, string prefix, long lo, long hi, long start)
        {
            _b = b;
            _h = h;
            K = new Keypad(prefix, lo, hi, start);
            K.Mirror = pid => _b.Mirror((int)pid, this);
            b.Keypads[KeyId] = this;
        }

        /// <summary>keypad.gd:139-146 build_keys: o = the top-left key's centre, across = right, down = toward the player.</summary>
        public void BuildKeys(Transform parent, Vec3 o, Vec3 across, Vec3 down, Vec3 normal, float ksize = 0.07f, float pitch = 0.082f)
        {
            for (int i = 0; i < Keypad.Keys.Length; i++)
            {
                var pos = o + across * ((i % 3) * pitch) + down * ((i / 3) * pitch);
                string g = Keypad.Keys[i][0];
                _b.Add(_h, K.Pre + Keypad.Keys[i][1], parent, WorldButtonPose.Face(pos, normal, -down), new ButtonOptions
                {
                    Glyph = g, Color = g == "C" ? ClearCol : KeyCol, Size = new Vec3(ksize, ksize * 0.4f, ksize),
                    Label = g == "C" ? "CLEAR" : "KEY " + g, GlyphH = ksize * (g == "000" ? 0.36 : 0.55),
                });
            }
        }

        /// <summary>keypad.gd:150-156 build_presets: a column (o = the top one's centre).</summary>
        public void BuildPresets(Transform parent, Vec3 o, Vec3 across, Vec3 down, Vec3 normal, float ksize = 0.07f, float pitch = 0.082f)
        {
            for (int i = 0; i < Keypad.Presets.Length; i++)
                _b.Add(_h, K.Pre + Keypad.Presets[i][1], parent, WorldButtonPose.Face(o + down * (i * pitch), normal, -down), new ButtonOptions
                {
                    Glyph = Keypad.Presets[i][0], Color = PresetCol, Size = new Vec3(ksize * 1.25f, ksize * 0.4f, ksize), Label = Keypad.Presets[i][2], GlyphH = ksize * 0.38,
                });
        }

        public bool Handles(string bid) => K.Handles(bid);

        /// <summary>keypad.gd:130-131 flash: a message on this player's LED for a moment ("NOT ENOUGH CHIPS", "WIN 250").</summary>
        public void Flash(int pid, string text, Rgba? col = null, double secs = 1.8) =>
            _b.FlashTo(pid, KeyId, text, col ?? new Rgba(1, 0.35f, 0.3f), secs);
    }
}
