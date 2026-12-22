using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-25 / 26 (kart_race.gd:946-952 + standings_ui.gd; 2414-2496): what your screen shows of the race.
    /// - The standings board between cup races (Game/UI/StandingsBoard; ClientUi shows <see cref="Board"/>).
    /// - The prompt line stays Core's drive_prompt_for on the shared S-UI-03 bar (key chips: "{slap} BANANA", "{sprint}
    ///   drift").
    /// - The dash (the owner's diegetic rule, a candidate): an LED on your own kart's nose, facing you in the chase
    ///   camera (on a mast over the driver's head line), with your place and lap, then what's going on (DRIFT: ORANGE, WHOA), and
    ///   a picture of the weapon you hold (KartArmsView's, never its name).
    ///   <see cref="DashLines"/> is its text (drawn as world text on the screen, like every LED).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>The standings board's data (this mode's race: a new mode loads for the next one).</summary>
        public StandingsBoard? Board;
        /// <summary>The dash LED's two lines (my kart): place / lap, then the state.</summary>
        public string[] DashLines = { "", "" };
        public GameObject? Dash;
        static readonly Color DashGreen = new Color(0.45f, 1f, 0.55f);
        /// <summary>The rescue's screen dip (0 = none): black over the screen as my kart is put back, clearing in
        /// <see cref="RescueFadeT"/> s (ClientUi shows it on the shared fade).</summary>
        public double FadeAlpha;
        public const double RescueFadeT = 0.6;
        double _rescueT = 99.0;
        bool _offWas;

        /// <summary>My status says I was just rescued: start the dip on its first frame.</summary>
        void RescueFade(double dt)
        {
            bool off = Me != null && Me.Off && !Me.Fin;
            if (off && !_offWas)
                _rescueT = 0.0;
            _offWas = off;
            _rescueT += dt;
            FadeAlpha = _rescueT < RescueFadeT ? 0.85 * (1.0 - _rescueT / RescueFadeT) : 0.0;
        }
        WorldText? _dashText;
        VehicleBody? _dashOn;

        /// <summary>kart_race.gd:2466-2494 drive_prompt_for's information, as the dash shows it.</summary>
        public static string[] DashOf(KartMe? me)
        {
            if (me == null)
                return new[] { "", "" };
            string ord = KartRace.Ord(me.Pos);
            if (me.Fin)
                return new[] { ord + "  FINISHED", "" };
            if (me.State == "grid")
                return new[] { ord + "/" + me.N, "" };   // (the start lights say the rest)
            string head = me.Lap == me.Laps && me.Laps > 1 && me.State == "race" ? ord + "/" + me.N + "  FINAL LAP" : ord + "/" + me.N + "  LAP " + me.Lap + "/" + me.Laps;
            string sub;
            if (me.Off)
                sub = "OFF TRACK";
            else if (me.Drift >= 0)
                sub = new[] { "DRIFT", "DRIFT: BLUE", "DRIFT: ORANGE", "DRIFT: PURPLE!" }[me.Drift];
            else if (me.Spin)
                sub = "WHOA";
            else if (me.Slick)
                sub = "NO GRIP";
            else
                sub = "";
            return new[] { head, sub.ToUpperInvariant() };
        }

        /// <summary>The dash on my kart (built once per kart, where something draws), its text every frame.</summary>
        void DashTick()
        {
            DashLines = DashOf(Me);
            var mine = MyKart();
            if (_dashText != null)
            {
                _dashText.Text = DashLines[1] == "" ? DashLines[0] : DashLines[0] + "\n" + DashLines[1];
                // just rescued: the LED blinks red (else its green)
                bool blink = Me != null && Me.Off && !Me.Fin && Math.Sin(Time.realtimeSinceStartup * 18.0) > -0.2;
                _dashText.Color = blink ? new Color(1f, 0.25f, 0.2f) : DashGreen;
            }
            DashPictures();
            if (mine == _dashOn)
                return;
            _dashOn = mine;
            if (Dash != null)
                UnityEngine.Object.Destroy(Dash);
            if (_dashText != null)
                UnityEngine.Object.Destroy(_dashText.gameObject);
            Dash = null;
            _dashText = null;
            if (mine == null || !Build.Draws)
                return;
            // On a short mast at the nose, up over the driver's head line: Godot draws the driver in the kart from the chase
            // camera too (no hidden body: camera_rig.gd only keeps the arm clear of it), so a dash low on the nose (y 0.62)
            // sat behind the body. The chase camera (7 m back, pitch -14, aimed 0.9 m over the body) looks over the head to
            // a panel 1.75 m up at the front edge (seat y 0.55, head top ~1.3), big enough to read from 8 m.
            Dash = new GameObject("KartDash");
            Dash.transform.SetParent(mine.transform, false);
            Dash.transform.localPosition = new Vector3(0, 1.75f, 1.0f);
            Dash.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);   // (its face, -Z, turned up toward the camera behind and above)
            Part(Dash.transform, "mast", new Vector3(0, -0.85f, 0.02f), new Vector3(0.05f, 1.5f, 0.05f), new Color(0.15f, 0.15f, 0.17f));
            Part(Dash.transform, "screen", Vector3.zero, new Vector3(0.95f, 0.3f, 0.03f), new Color(0.03f, 0.05f, 0.04f));
            // the LED's letters just in front of the screen (toward the chase camera)
            _dashText = WorldText.Make(Dash.transform, "", new Vector3(0, 0, -0.018f), 48, DashGreen, false, 0.0022, 0, null, "KartDash text");
            _dashText.Text = DashLines[1] == "" ? DashLines[0] : DashLines[0] + "\n" + DashLines[1];
            // the two weapons' screens beside it, a big one for the one that fires next
            Part(Dash.transform, "screen front", new Vector3(0.74f, 0.05f, 0f), new Vector3(0.46f, 0.42f, 0.03f), new Color(0.03f, 0.05f, 0.04f));
            Part(Dash.transform, "screen back", new Vector3(1.13f, 0f, 0f), new Vector3(0.28f, 0.28f, 0.03f), new Color(0.03f, 0.05f, 0.04f));
            _pics[0] = _pics[1] = null;
            _picId[0] = _picId[1] = "";
        }

        readonly GameObject?[] _pics = new GameObject?[2];
        readonly string[] _picId = { "", "" };

        /// <summary>The dash's pictures of what I carry (while one rolls: its kind's color, flickering).</summary>
        void DashPictures()
        {
            if (Dash == null || !Arms.TryGetValue(Game.Net.MyId, out var s))
                return;
            for (int i = 0; i < 2; i++)
            {
                string want = s.Roll[i] >= 0 ? "roll" + s.Roll[i] : s.Id[i];
                if (want != _picId[i])
                {
                    _picId[i] = want;
                    if (_pics[i] != null)
                        UnityEngine.Object.Destroy(_pics[i]);
                    _pics[i] = null;
                    if (want != "")
                    {
                        _pics[i] = s.Roll[i] >= 0 ? Items.KartKit.Put(Dash.transform, "rolling", Items.KartKit.Star, Items.KartKit.Solid, false)
                            : Items.KartArmsView.Picture(Dash.transform, want, i == 0 ? 0.24f : 0.15f);
                        _pics[i]!.transform.localPosition = i == 0 ? new Vector3(0.74f, 0.05f, -0.045f) : new Vector3(1.13f, 0f, -0.04f);
                        if (s.Roll[i] >= 0)
                            _pics[i]!.transform.localScale = new Vector3(0.22f, 0.22f, 0.01f) * (i == 0 ? 1f : 0.65f);
                    }
                }
                if (s.Roll[i] >= 0 && _pics[i] != null)
                {
                    _pics[i]!.transform.localRotation = Quaternion.Euler(0f, 0f, Time.realtimeSinceStartup * 700f);
                    Items.KartKit.Tint(_pics[i]!.GetComponent<Renderer>(), Items.KartWeaponArt.Of((KartClass)s.Roll[i]) * 1.6f);
                }
            }
        }

        static void Part(Transform parent, string name, Vector3 at, Vector3 size, Color c)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
            g.name = name;
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().material.color = c;
        }

        /// <summary>kart_race.gd:946-952 _c_standings: the board's data on this screen.</summary>
        void BoardFrom(KartStandings s) => Board = StandingsBoard.From(s, Game.Net.MyId);
    }
}
