using System;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/keypad.gd:160-253 (the client half of S-CBTN's keypad, P4-CAS-15): the machine's LED. It shows
    /// a flashed message while it lasts ("NOT ENOUGH CHIPS", "WIN 250"), else the table's standing line (Status: "YOUR TURN
    /// 15"), else my pending bet: "0" dim, the amount, or "Invalid" in red when it's past my chips or the table's limits.
    /// The small line above it reads the table's limits ("BET 10-100"). The text and colour are <see cref="LedText"/> /
    /// <see cref="LedCol"/> on every peer that has the casino; where something draws, the screen is a dark box with the
    /// letters lying on it (WorldText: the LED shrinks long words to fit, the small line sizes itself to the screen).
    /// </summary>
    public sealed partial class CasinoKeypad
    {
        /// <summary>My pending bet (the server's mirror; -1 = not set yet: the default).</summary>
        public long Shown = -1;
        /// <summary>A standing line the table puts on the LED instead of the bet ("" = the bet).</summary>
        public string Status = "";
        public Rgba StatusCol = new Rgba(1f, 0.85f, 0.3f);
        public string LedText = "";
        public Rgba LedCol;
        public string LimText = "";
        /// <summary>The machine's own hint on the small line while I'm at this place ("SPACE: LEAVE": CAS-23), else the limits.</summary>
        public string Hint = "";
        public string LimShown => Hint != "" ? Hint : LimText;
        public GameObject? Screen, Led, Lim;
        WorldText? _led, _lim;
        Vector2 _limBox;
        float _fit = 0.2f;
        string _limDrawn = "", _ledDrawn = "";
        string _msg = "";
        Rgba _msgCol = new Rgba(1, 1, 1);
        double _msgUntil = -1.0;

        /// <summary>keypad.gd:168-205 build_led: the screen on the console (c its centre, up along the text, normal out).</summary>
        public void BuildLed(Transform parent, Vec3 c, Vec3 up, Vec3 normal, float w = 0.2f, float hgt = 0.13f)
        {
            LimText = "BET " + ChipsRules.Fmt(K.Mn) + "-" + ChipsRules.Fmt(K.Mx);
            var pose = WorldButtonPose.Face(c, normal, up);
            var rot = WorldButtonsNode.FaceRot(pose).ToUnity();
            if (Bld.Draws)
            {
                Screen = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
                Screen.name = "Led_" + K.Pre.TrimEnd('.');
                UnityEngine.Object.Destroy(Screen.GetComponent<Collider>());
                Screen.transform.SetParent(parent, false);
                Screen.transform.SetPositionAndRotation((c + normal * 0.006f).ToUnity(), rot);
                Screen.transform.localScale = new Vector3(w, 0.012f, hgt);
                var mt = Screen.GetComponent<Renderer>().material;
                mt.color = new Color(0.03f, 0.05f, 0.04f);
                if (mt.HasProperty("_Smoothness"))
                    mt.SetFloat("_Smoothness", 0.35f);   // (at 0.75 the room's lamps mirrored in it and washed the numbers out)
            }
            if (Bld.Draws)
            {
                // keypad.gd:182-205: labels lying on the face (readable along the normal, text up along up)
                var trot = Quaternion.LookRotation(-normal.ToUnity(), up.ToUnity());
                _limBox = new Vector2(w, hgt);
                _lim = WorldText.Make(parent, "", Vector3.zero, 40, new Color(0.55f, 1.0f, 0.65f, 0.85f), false, 0.001, 0, null, "Lim_" + K.Pre.TrimEnd('.'));
                _lim.DoubleSided = false;
                _lim.transform.SetPositionAndRotation((c + normal * 0.016f - up * (hgt * 0.32f)).ToUnity(), trot);
                _led = WorldText.Make(parent, "", Vector3.zero, 64, new Color(0.4f, 1f, 0.5f), false, hgt * 0.42 / 64.0, 0, null, "LedText_" + K.Pre.TrimEnd('.'));
                _led.DoubleSided = false;
                _led.transform.SetPositionAndRotation((c + normal * 0.016f + up * (hgt * 0.12f)).ToUnity(), trot);
                Lim = _lim.gameObject;
                Led = _led.gameObject;
                _fit = w * 0.9f;
            }
            Redraw(0);
        }

        /// <summary>keypad.gd:160-164 lim_text: the small line, its pixel size fitted to the screen.</summary>
        void LimDraw(string t)
        {
            if (_lim == null || t == _limDrawn)
                return;
            _limDrawn = t;
            _lim.Text = t;
            _lim.PixelSize = Math.Min(_limBox.y * 0.19f, _limBox.x * 0.9f / (Math.Max(t.Length, 4) * 0.6f)) / 40.0;
        }

        /// <summary>keypad.gd:240-253: the LED's letters and colour; long words shrink to fit the screen.</summary>
        void LedDraw()
        {
            LimDraw(LimShown);
            if (_led == null)
                return;
            string k = LedText + "|" + LedCol.R + "," + LedCol.G + "," + LedCol.B + "," + LedCol.A;
            if (k == _ledDrawn)
                return;
            _ledDrawn = k;
            _led.Text = LedText;
            _led.Color = LedCol.ToUnity();
            float em = (float)(0.6 * _led.PixelSize * 64.0);
            int longest = 0, lines = 1;
            foreach (var ln in LedText.Split('\n'))
                longest = Math.Max(longest, ln.Length);
            foreach (char ch in LedText)
                if (ch == '\n')
                    lines++;
            _led.transform.localScale = Vector3.one * Math.Min(Math.Min(1f, _fit / Math.Max(0.001f, longest * em)), (lines > 2 ? 1.25f : 1.6f) / lines);   // (three lines stood out over the top: poker's YOUR TURN)
        }

        /// <summary>keypad.gd:213-216 _flash_now.</summary>
        public void FlashNow(string text, Rgba col, double secs)
        {
            _msg = text;
            _msgCol = col;
            _msgUntil = _b.ClientClock + secs;
        }

        /// <summary>keypad.gd:220-253 redraw: the LED's text and colour now (5 times a second from the buttons, and whenever
        /// my bet changes).</summary>
        public void Redraw(long chips)
        {
            string txt;
            var col = new Rgba(0.4f, 1.0f, 0.5f);
            if (_msg != "" && _b.ClientClock < _msgUntil)
            {
                txt = _msg;
                col = _msgCol;
            }
            else if (Status != "")
            {
                txt = Status;
                col = StatusCol;
            }
            else
            {
                long v = Shown >= 0 ? Shown : K.Dflt;
                if (v == 0)
                {
                    txt = "0";
                    col = new Rgba(0.3f, 0.6f, 0.35f);
                }
                else if (Keypad.Valid(v, K.Mn, K.Mx, chips))
                    txt = ChipsRules.Fmt(v);
                else
                {
                    txt = "Invalid";
                    col = new Rgba(1f, 0.3f, 0.25f);
                }
            }
            LedText = txt;
            LedCol = col;
            LedDraw();
        }
    }
}
