using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.Voice;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The voice UI: voice_hud.gd (ON AIR with the team suffix, who is talking, muted grey), voice_players.gd in
    /// the pause menu (join order, HOST, (you), [bot], Mute / Muted), voice_settings.gd (Settings &gt; Voice: input, who
    /// hears you, microphone, the sliders, the meter and its threshold mark, effects / text chat).</summary>
    public class VoiceUiTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        static void Click(Button b) =>
            typeof(Clickable).GetMethod("Invoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(EventBase) }, null)!
                .Invoke(b.clickable, new object?[] { null });

        [Test]
        public void Hud()
        {
            var h = new VoiceHud();
            h.Set(false, 0, -1, new List<VoiceHud.Talker>());
            Assert.IsFalse(h.OnAir);
            h.Set(true, 1, -1, new List<VoiceHud.Talker>());
            Assert.IsTrue(h.OnAir);
            Assert.AreEqual("ON AIR", h.BadgeText, "no team game: no suffix");
            h.Set(true, 1, 0, new List<VoiceHud.Talker>());
            Assert.AreEqual("ON AIR (TEAM)", h.BadgeText);
            h.Set(true, 2, 1, new List<VoiceHud.Talker>());
            Assert.AreEqual("ON AIR (TEAM+NEAR)", h.BadgeText);
            h.Set(false, 0, -1, new List<VoiceHud.Talker>
            {
                new VoiceHud.Talker { Pid = 2, Name = "Ann", Color = Color.red },
                new VoiceHud.Talker { Pid = 5, Name = "Bo", Color = Color.blue, Muted = true },
            });
            Assert.AreEqual(new[] { "Ann", "Bo (muted)" }, h.Names().ToArray());
            var bo = h.Root.Query<Label>("name").ToList()[1];
            Assert.AreEqual(0.6f, bo.style.color.value.r, 0.01f, "muted: grey");
        }

        [Test]
        public void PlayersAndMute()
        {
            var m = new PauseMenu();
            var muted = new List<(string, bool)>();
            m.Mute = (n, on) => muted.Add((n, on));
            m.SetPlayers(new List<PauseMenu.PlayerRow>
            {
                new PauseMenu.PlayerRow { Pid = 1, Name = "Host", Host = true, You = true },
                new PauseMenu.PlayerRow { Pid = 2, Name = "Ann" },
                new PauseMenu.PlayerRow { Pid = 3, Name = "Bot Pip", Bot = true, Muted = true },
            });
            var rows = m.Root.Q("players_scroll").Query(className: null).Where(e => e.name.StartsWith("player_")).ToList();
            Assert.AreEqual(new[] { "player_1", "player_2", "player_3" }, rows.Select(r => r.name).ToArray());
            Assert.AreEqual("Host  (you)", rows[0].Q<Label>("name").text);
            Assert.IsNotNull(rows[0].Q<Label>("host"), "the HOST tag");
            Assert.IsNull(rows[0].Q<Button>("mute"), "no Mute for yourself");
            Assert.AreEqual("Bot Pip  [bot]", rows[2].Q<Label>("name").text);
            Assert.AreEqual("Mute", rows[1].Q<Button>("mute").text);
            Assert.AreEqual("Muted", rows[2].Q<Button>("mute").text);
            Click(rows[1].Q<Button>("mute"));
            Click(rows[2].Q<Button>("mute"));
            Assert.AreEqual(new[] { ("Ann", true), ("Bot Pip", false) }, muted.ToArray());
            Assert.AreEqual("PLAYERS", m.Root.Q<Label>("players_title").text);
            m.SetPlayers(new List<PauseMenu.PlayerRow> { new PauseMenu.PlayerRow { Pid = 1, Name = "Host", You = true } });
            Assert.AreEqual("Nobody else here yet.", m.Root.Q<Label>("players_title").text);
            // the muted list itself
            VoiceNet.SetMuted("Ann", true);
            VoiceNet.SetMuted("Bo", true);
            VoiceNet.SetMuted("Ann", false);
            Assert.AreEqual(new[] { "Bo" }, VoiceNet.Muted().ToArray());
        }

        [Test]
        public void SettingsVoicePage()
        {
            var s = new SettingsScreen();
            int changed = 0;
            double level = 0.0;
            s.VoiceChanged = () => changed++;
            s.MicLevel = () => level;
            s.MicDevices = () => new List<string> { "Default", "USB Mic" };
            s.Open();
            s.Show("Voice");
            Assert.AreEqual(new[] { "Video", "Audio", "Voice", "Controls", "Profile", "Credits" }, SettingsScreen.Tabs, "settings.gd's pages");
            var page = s.Root.Q("page_Voice");
            Assert.AreEqual(DisplayStyle.Flex, page.style.display.value);
            Assert.AreEqual("Push to talk (hold " + SmuckoDome.Game.Input.Bindings.TextFor("voice_ptt", false) + ")", page.Q("opt_input").Q<Label>("value").text);
            Click(page.Q("opt_input").Q<Button>("next"));
            Assert.AreEqual("open", VoiceNet.Pref("input"));
            Assert.AreEqual(1, changed, "applied at once");
            Assert.AreEqual("People near you (3D, ~28 m)", page.Q("opt_voice_mode").Q<Label>("value").text);
            Click(page.Q("opt_voice_mode").Q<Button>("next"));
            Assert.AreEqual("team", VoiceNet.Pref("mode"));
            Assert.AreEqual("System default", page.Q("opt_device").Q<Label>("value").text);
            Click(page.Q("opt_device").Q<Button>("next"));
            Assert.AreEqual("USB Mic", VoiceNet.Pref("device"));
            Assert.AreEqual("100%", page.Q("sl_mic_vol").Q<Label>("pct").text);
            Click(page.Q("sl_mic_vol").Q<Button>("plus"));
            Assert.AreEqual(1.0 + 2.0 / 60, VoiceNet.PrefD("mic_vol"), 1e-9, "60 steps from 0 to 2");
            Assert.AreEqual("-42 dB", page.Q("sl_threshold").Q<Label>("pct").text);
            Click(page.Q("sl_threshold").Q<Button>("minus"));
            Assert.AreEqual(-43.0, VoiceNet.PrefD("threshold"), 1e-9);
            Assert.AreEqual("80%", page.Q("sl_voice_vol").Q<Label>("pct").text);
            // the meter: -70 .. -10 dB; the red mark at the threshold
            level = 0.1;   // -20 dB
            s.DrawMeter();
            Assert.AreEqual((70 - 20) / 60f * 100f, page.Q("meter_fill").style.width.value.value, 0.1f);
            Assert.AreEqual((70 - 43) / 60f * 100f, page.Q("meter_mark").style.left.value.value, 0.1f);
            level = 0;
            s.DrawMeter();
            Assert.AreEqual(0f, page.Q("meter_fill").style.width.value.value, 0.1f, "silence: empty");
            Click(page.Q("chk_fx_on").Q<Button>("toggle"));
            Assert.IsFalse(VoiceNet.PrefB("fx_on"));
            Click(page.Q("chk_chat_on").Q<Button>("toggle"));
            Assert.IsFalse(VoiceNet.PrefB("chat_on"));
            StringAssert.Contains("push to talk", page.Q<Label>("voice_info").text);
        }
    }
}
