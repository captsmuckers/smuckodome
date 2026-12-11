using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-LW-39: the cast sounds (lunch_wars.gd 2401-2432: each ability's icon -> its sound; an ultimate adds lw_ult
    /// under it, louder) and the pad keys (1298-1312 local_input_bits).
    /// </summary>
    public class LunchSoundTests
    {
        [Test]
        public void PadKeys()
        {
            var b = Buttons.Reload | Buttons.Crouch | Buttons.Sprint | Buttons.Jump;
            Assert.AreEqual(Buttons.Sprint | Buttons.Jump, LunchWarsMode.PadBits(b, false, 0), "R and learn come off the shared map");
            Assert.AreEqual(Buttons.Sprint | Buttons.Jump | Buttons.Reload, LunchWarsMode.PadBits(b, true, 0), "B is R");
            Assert.AreEqual(Buttons.Sprint | Buttons.Jump | Buttons.Crouch, LunchWarsMode.PadBits(b, false, 1), "LB with a point to spend is learn");
            Assert.AreEqual(Buttons.Jump, LunchWarsMode.PadBits(Buttons.Jump | Buttons.Crouch, false, 3), "no LB: no learn");
        }

        [UnityTest]
        public IEnumerator CastSounds()
        {
            using var srv = SessionPeer.Server(LabPort.At(11), dedicated: false, modes: new ModeRegistry());
            var gs = srv.Session;
            gs.ServerLoadMode("lunch");
            yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode lm && lm.R.Heroes != null && gs.PlayersByPeer.ContainsKey(1) && lm.R.SlotOf(1) != null, 20, "the host in a slot");
            var m = (LunchWarsMode)gs.Mode!;
            var E = (ILunchEngine)m;
            // the keyboard is untouched
            SmuckoDome.Game.Input.InputDevices.UsingPad = false;
            Assert.AreEqual(Buttons.Reload | Buttons.Crouch, m.LocalInputBits(Buttons.Reload | Buttons.Crouch));
            var missing = new List<string>();
            for (int hi = 0; hi < LunchHeroes.HEROES.Length; hi++)
                for (int s = 0; s < 4; s++)
                {
                    string icon = LunchHeroes.AbOf(LunchHeroes.HEROES[hi], s).Icon;
                    if (!LunchWarsMode.CAST_SFX.ContainsKey(icon))
                        missing.Add(LunchHeroes.HEROES[hi].Id + "." + s + ":" + icon);
                }
            m.R.Heroes!.Kid(1).Hero = 0;
            var h = LunchHeroes.HEROES[0];
            var s0 = LunchWarsMode.CAST_SFX[LunchHeroes.AbOf(h, 0).Icon];
            var s3 = LunchWarsMode.CAST_SFX[LunchHeroes.AbOf(h, 3).Icon];
            long Sfx(string ev) => m.Relays.Get("sfx:" + ev, 0L);
            long a0 = Sfx(s0.Ev), u0 = Sfx("lw_ult");
            E.OnCast(1, 0);
            Assert.AreEqual(a0 + 1, Sfx(s0.Ev), "slot 0: " + h.Id + "'s cast sound (" + s0.Ev + ")");
            Assert.AreEqual(u0, Sfx("lw_ult"), "no ultimate hit for a basic ability");
            long a3 = Sfx(s3.Ev);
            E.OnCast(1, 3);
            Assert.AreEqual(u0 + 1, Sfx("lw_ult"), "the ultimate's sub hit");
            Assert.AreEqual(a3 + 1, Sfx(s3.Ev), "and its own sound (" + s3.Ev + ")");
            var d = new GdDict<string, object?> { ["hero"] = h.Id, ["s0"] = s0.Ev, ["s3"] = s3.Ev, ["icons_without_sound"] = string.Join(" ", missing) };
            Debug.Log("PCLAB lunch_cast_sfx " + GdJson.Stringify(d) + "   (Godot plays nothing for an icon missing from CAST_SFX either)");
        }
    }
}
