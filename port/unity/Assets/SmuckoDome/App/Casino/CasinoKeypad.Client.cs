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
    /// <see cref="LedCol"/> on every peer that has the casino; the screen is a dark box, the letters wait for 3D text
    /// (Build.Label, TODO-L2) like the yard's LEDs.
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
                    mt.SetFloat("_Smoothness", 0.75f);
            }
            var face = normal * 0.016f;
            Lim = Bld.Label(parent, LimText, c + face - up * (hgt * 0.32f), 40, new Rgba(0.55f, 1.0f, 0.65f, 0.85f), false);
            Led = Bld.Label(parent, "", c + face + up * (hgt * 0.12f), 64, new Rgba(0.4f, 1f, 0.5f), false);
            Redraw(0);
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
        }
    }
}
