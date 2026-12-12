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
    ///   camera, with your place and lap, then your item or what's going on (DRIFT: ORANGE, FLOATIE ON, WHOA).
    ///   <see cref="DashLines"/> is its text (drawn as world text on the screen, like every LED).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>The standings board's data (this mode's race: a new mode loads for the next one).</summary>
        public StandingsBoard? Board;
        /// <summary>The dash LED's two lines (my kart): place / lap, then the item or state.</summary>
        public string[] DashLines = { "", "" };
        public GameObject? Dash;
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
                return new[] { ord + "/" + me.N, "GET READY" };
            string head = me.Lap == me.Laps && me.Laps > 1 && me.State == "race" ? ord + "/" + me.N + "  FINAL LAP" : ord + "/" + me.N + "  LAP " + me.Lap + "/" + me.Laps;
            string sub;
            if (me.Roll)
                sub = "? ? ?";
            else if (me.Item != "")
                sub = KartRace.ItemNames.Get(me.Item, me.Item);
            else if (me.Shield)
                sub = "FLOATIE ON";
            else if (me.Drift >= 0)
                sub = new[] { "DRIFT", "DRIFT: BLUE", "DRIFT: ORANGE", "DRIFT: PURPLE!" }[me.Drift];
            else if (me.Spin)
                sub = "WHOA";
            else if (me.Slick)
                sub = "NO GRIP";
            else if (me.Fined)
                sub = "FINED";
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
                _dashText.Text = DashLines[1] == "" ? DashLines[0] : DashLines[0] + "\n" + DashLines[1];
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
            Dash = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
            Dash.name = "KartDash";
            UnityEngine.Object.Destroy(Dash.GetComponent<Collider>());
            Dash.transform.SetParent(mine.transform, false);
            Dash.transform.localPosition = new Vector3(0, 0.62f, 0.55f);   // (on the nose, above the wheel: the chase camera sees it)
            Dash.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            Dash.transform.localScale = new Vector3(0.42f, 0.14f, 0.02f);
            var mt = Dash.GetComponent<Renderer>().material;
            mt.color = new Color(0.03f, 0.05f, 0.04f);
            // the LED's letters: a sibling just in front of the screen (toward the chase camera), not under its scaled box
            _dashText = WorldText.Make(mine.transform, "", Dash.transform.localPosition + Dash.transform.localRotation * new Vector3(0, 0, -0.012f),
                48, new Color(0.45f, 1f, 0.55f), false, 0.001, 0, null, "KartDash text");
            _dashText.transform.localRotation = Dash.transform.localRotation;
            _dashText.Text = DashLines[1] == "" ? DashLines[0] : DashLines[0] + "\n" + DashLines[1];
        }

        /// <summary>kart_race.gd:946-952 _c_standings: the board's data on this screen.</summary>
        void BoardFrom(KartStandings s) => Board = StandingsBoard.From(s, Game.Net.MyId);
    }
}
