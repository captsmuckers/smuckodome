using System;
using System.Collections.Generic;
using SmuckoDome.Core.Audio;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/settings.gd (+ controls.gd's rebinding, credits.gd's music list) in UI Toolkit: the SETTINGS card over a
    /// dim, with its pages.
    ///   Video: the window, its size (windowed only), VSync, the frame cap, 3D resolution, anti-aliasing, quality, shadows,
    ///     screen effects (UserSettings, applied at once).
    ///   Audio: Master / Sound effects / Music / Menus and announcer, 0-100 % in 5 % steps (AudioSystem's volumes), a click
    ///     on change (not for Music).
    ///   Controls: Tower Wars' grid hotkeys, mouse sensitivity, controller look speed, invert; then every action with its
    ///     keyboard / mouse and controller bindings: click one, press the new key / mouse button / controller button (the
    ///     keyboard column takes keys and the mouse, the controller column the pad); Esc (Back on a controller) cancels,
    ///     unless you're rebinding that very key; Reset to defaults.
    ///   Profile: your profile code (copy it), or paste another PC's to use it on the next join (the old one is kept).
    ///   Credits: the music (title, author, where it plays, the licence).
    /// Done or Esc (Start / B on a controller) closes it. Godot's Voice page has no Unity voice / text chat to set yet.
    /// UiRoot has no theme sheet, so the controls are drawn ones (option cyclers, ON / OFF chips, bars with - / +).
    /// </summary>
    public sealed class SettingsScreen
    {
        public static readonly string[] Tabs = { "Video", "Audio", "Voice", "Controls", "Profile", "Credits" };
        public readonly VisualElement Root = new VisualElement { name = "settings" };
        public string Page = "Video";
        public bool IsOpen => Root.style.display != DisplayStyle.None;
        /// <summary>The binding being changed: (action, "kb" / "pad"); null = not listening.</summary>
        public (string Action, string Col)? Listen;
        int _listenWait;
        /// <summary>Closed (Done / Esc): the pause menu takes the focus back.</summary>
        public Action? Closed;
        /// <summary>The camera to update live (mouse sensitivity, look speed, invert).</summary>
        public Func<SmuckoDome.Game.Camera.CameraRig?> Rig = () => null;
        /// <summary>The profile code and how to change it (WalletNet.LocalToken / UseToken).</summary>
        public Func<string> Token = () => "";
        /// <summary>A voice setting changed (voice.gd set_pref -&gt; apply_prefs).</summary>
        public Action VoiceChanged = () => { };
        /// <summary>The mic's level now (RMS of what it just captured; the Voice page's meter).</summary>
        public Func<double> MicLevel = () => 0.0;
        /// <summary>The microphones to pick from ("Default" first).</summary>
        public Func<List<string>> MicDevices = () => new List<string> { "Default" };
        /// <summary>The game list, for the credits' "where it plays" (credits.gd places: a game's META name).</summary>
        public SmuckoDome.Game.Modes.IModeRegistry? Modes;
        /// <summary>Where a controller's focus goes (the shown page's tab; the button just rebound).</summary>
        public Action<VisualElement> FocusTo = _ => { };

        /// <summary>settings.gd:93 the page's tab takes the focus.</summary>
        public Button? TabButton(string p) => _tabs.TryGetValue(p, out var b) ? b : null;
        public Action<string>? UseToken;
        /// <summary>(labs) the last message the Profile page showed.</summary>
        public string ProfileMsg = "";

        readonly Dictionary<string, VisualElement> _pages = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();
        VisualElement? _controlsBox;

        public SettingsScreen()
        {
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            Root.style.display = DisplayStyle.None;
            var dim = new VisualElement { name = "dim" };
            dim.style.position = Position.Absolute;
            dim.style.left = dim.style.right = dim.style.top = dim.style.bottom = 0;
            dim.style.backgroundColor = new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.55f);
            Root.Add(dim);
            var center = new VisualElement();
            center.style.position = Position.Absolute;
            center.style.left = center.style.right = center.style.top = center.style.bottom = 0;
            center.style.alignItems = Align.Center;
            center.style.justifyContent = Justify.Center;
            Root.Add(center);
            var card = S.Pad(S.Box(new VisualElement { name = "card" }, S.Cream, 22, 4, 8), 24, 18);
            card.style.width = 820;
            card.style.height = 540;
            center.Add(card);
            var head = Row(10);
            head.style.marginBottom = 12;
            card.Add(head);
            var t = S.Text("SETTINGS", 28, S.Ink, true, "title");
            t.style.flexGrow = 1;
            t.style.flexShrink = 0;
            t.style.whiteSpace = WhiteSpace.NoWrap;   // (six tabs since Voice: nothing wraps, the tabs are a little smaller)
            head.Add(t);
            foreach (var p in Tabs)
            {
                string pp = p;
                var b = S.Btn(p, S.Paper, S.Ink, () => Show(pp), 15, "tab_" + p);
                S.Pad(b, 8, 4);
                b.style.marginLeft = 4;
                b.style.flexShrink = 0;
                b.style.whiteSpace = WhiteSpace.NoWrap;
                head.Add(b);
                _tabs[p] = b;
            }
            var done = S.Btn("Done", S.Green, Color.white, Close, 17, "done");
            done.style.flexShrink = 0;
            done.style.whiteSpace = WhiteSpace.NoWrap;
            S.Pad(done, 12, 4);
            done.style.marginLeft = 8;
            head.Add(done);
            var stack = new VisualElement { name = "pages" };
            stack.style.flexGrow = 1;
            stack.style.flexShrink = 1;
            stack.style.minHeight = 0;
            stack.style.overflow = Overflow.Hidden;   // (the card is a fixed 540: a long page scrolls inside it)
            card.Add(stack);
            _pages["Video"] = VideoPage();
            _pages["Audio"] = AudioPage();
            _pages["Voice"] = VoicePage();
            _pages["Controls"] = ControlsPage();
            _pages["Profile"] = ProfilePage();
            _pages["Credits"] = CreditsPage();
            foreach (var kv in _pages)
            {
                kv.Value.name = "page_" + kv.Key;
                kv.Value.style.flexGrow = 1;
                kv.Value.style.flexShrink = 1;
                kv.Value.style.minHeight = 0;
                stack.Add(kv.Value);
            }
            Show("Video");
        }

        public void Open()
        {
            Root.style.display = DisplayStyle.Flex;
            Listen = null;
            FillControls();
            Show(Page);
        }

        public void Close()
        {
            Listen = null;
            Root.style.display = DisplayStyle.None;
            Closed?.Invoke();
        }

        /// <summary>settings.gd:89-93 _show.</summary>
        public void Show(string p)
        {
            Page = p;
            if (p == "Voice")
                FillVoice(((ScrollView)_pages["Voice"]).contentContainer);   // (the devices and values as they are now)
            if (p == "Credits" && Modes != null)
                FillCredits(((ScrollView)_pages["Credits"]).contentContainer);
            foreach (var kv in _pages)
                S.Show(kv.Value, kv.Key == p);
            foreach (var kv in _tabs)
            {
                kv.Value.style.backgroundColor = kv.Key == p ? S.Yellow : S.Paper;
            }
            if (_tabs.TryGetValue(p, out var tb))
                FocusTo(tb);
            Click();
        }

        static void Click()
        {
            if (!Application.isBatchMode)
                AudioSystem.Ui("click", 1.0);
        }

        // ------------------------------------------------------------------ building blocks

        static VisualElement Row(float gap = 0f, string name = "")
        {
            var r = new VisualElement { name = name };
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.flexShrink = 0;   // (rows keep their height: the bindings list scrolls instead)
            return r;
        }

        static Label RowLabel(VisualElement row, string text, float w = 330)
        {
            var l = S.Text(text, 17, S.Ink, true, "label");
            l.style.width = w;
            l.style.whiteSpace = WhiteSpace.Normal;
            row.Add(l);
            return l;
        }

        /// <summary>settings.gd _option, drawn: ‹ value › stepping through the items (wraps); onPick gets the value.</summary>
        public static VisualElement Option<T>(VisualElement parent, string label, IList<(T V, string Name)> items, T current, Action<T> onPick, string name)
        {
            var row = Row(0, name);
            row.style.marginBottom = 10;
            RowLabel(row, label);
            int at = 0;
            for (int i = 0; i < items.Count; i++)
                if (Equals(items[i].V, current) || (items[i].V is double dv && current is double dc && Math.Abs(dv - dc) < 0.01))
                    at = i;
            var val = S.Text(items[at].Name, 16, S.Ink, true, "value");
            val.style.width = 200;
            val.style.unityTextAlign = TextAnchor.MiddleCenter;
            void Step(int d)
            {
                at = ((at + d) % items.Count + items.Count) % items.Count;
                val.text = items[at].Name;
                onPick(items[at].V);
                Click();
            }
            var prev = S.Btn("‹", S.Paper, S.Ink, () => Step(-1), 18, "prev");
            var next = S.Btn("›", S.Paper, S.Ink, () => Step(1), 18, "next");
            S.Pad(prev, 12, 2);
            S.Pad(next, 12, 2);
            row.Add(prev);
            row.Add(val);
            row.Add(next);
            parent.Add(row);
            return row;
        }

        /// <summary>settings.gd _check, drawn: an ON / OFF chip.</summary>
        public static VisualElement Check(VisualElement parent, string label, bool on, Action<bool> onToggle, string name)
        {
            var row = Row(0, name);
            row.style.marginBottom = 10;
            RowLabel(row, label);
            Button? b = null;
            b = S.Btn(on ? "ON" : "OFF", on ? S.Green : S.Paper, on ? Color.white : S.Ink, () =>
            {
                on = !on;
                b!.text = on ? "ON" : "OFF";
                b.style.backgroundColor = on ? S.Green : S.Paper;
                b.style.color = on ? Color.white : S.Ink;
                onToggle(on);
                Click();
            }, 15, "toggle");
            S.Pad(b, 14, 3);
            row.Add(b);
            parent.Add(row);
            return row;
        }

        /// <summary>Kart's steering help, switched on and off: here and on Kart's pre-match screen.</summary>
        public static VisualElement SteerHelpRow(VisualElement parent)
        {
            var row = Check(parent, "Kart steering help", UserSettings.SteerHelp, on => UserSettings.SteerHelp = on, "chk_steer_help");
            row.style.marginBottom = 0;
            var what = S.Text("Calmer steering that helps you stay on the road.", 13, S.Muted, false, "steer_help_what");
            what.style.whiteSpace = WhiteSpace.Normal;
            what.style.marginBottom = 10;
            parent.Add(what);
            return row;
        }

        // ------------------------------------------------------------------ pages

        static string Mode(string v) => v == "" ? (Screen.fullScreenMode == FullScreenMode.Windowed ? "windowed" : Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? "fullscreen" : "borderless") : v;

        VisualElement VideoPage()
        {
            var v = new VisualElement();
            Option(v, "Window", UserSettings.Modes, Mode(UserSettings.Video("mode")), x => UserSettings.SetVideo("mode", x), "opt_mode");
            var res = new List<(string, string)>();
            foreach (var r in UserSettings.Resolutions)
                res.Add((r, r.Replace("x", " x ")));
            Option(v, "Window size", res, UserSettings.Video("resolution"), x => UserSettings.SetVideo("resolution", x), "opt_resolution");
            Check(v, "VSync (no tearing)", UserSettings.Video("vsync") == "1", on => UserSettings.SetVideo("vsync", on ? "1" : "0"), "chk_vsync");
            Option(v, "Frame rate limit", UserSettings.Fps, UserSettings.Video("max_fps"), x => UserSettings.SetVideo("max_fps", x), "opt_fps");
            Option(v, "3D resolution", UserSettings.Scales, UserSettings.Video("scale"), x => UserSettings.SetVideo("scale", x), "opt_scale");
            Option(v, "Anti-aliasing", UserSettings.Msaa, UserSettings.Video("msaa"), x => UserSettings.SetVideo("msaa", x), "opt_msaa");
            Option(v, "Graphics quality", UserSettings.Quality, UserSettings.Video("quality"), x => UserSettings.SetVideo("quality", x), "opt_quality");
            Check(v, "Shadows", UserSettings.Video("shadows") == "1", on => UserSettings.SetVideo("shadows", on ? "1" : "0"), "chk_shadows");
            Option(v, "Screen effects", UserSettings.ScreenFxs, UserSettings.Video("screen_fx"), x => UserSettings.SetVideo("screen_fx", x), "opt_screen_fx");
            Check(v, "Reduce flashing", UserSettings.Video("reduce_flashing") == "1", on => UserSettings.SetVideo("reduce_flashing", on ? "1" : "0"), "chk_reduce_flashing").style.marginBottom = 0;
            var what = S.Text("Steady lights and signs, softer explosions and hits, no camera shake.", 13, S.Muted, false, "reduce_flashing_what");
            what.style.whiteSpace = WhiteSpace.Normal;
            what.style.marginBottom = 10;
            v.Add(what);
            return v;
        }

        static readonly (string Name, string Bus)[] Buses = { ("Master", "Master"), ("Sound effects", "SFX"), ("Music", "Music"), ("Menus and announcer", "UI") };

        /// <summary>settings.gd:238-262 _audio: a bar a bus (click or drag to set; - / + in 5 % steps), its percent.</summary>
        VisualElement AudioPage()
        {
            var v = new VisualElement();
            foreach (var (nm, bus) in Buses)
            {
                var row = Row(0, "vol_" + bus);
                row.style.marginBottom = 12;
                RowLabel(row, nm);
                var bar = S.Box(new VisualElement { name = "bar" }, S.Paper, 8, 2, 0);
                bar.style.width = 300;
                bar.style.height = 22;
                var fill = new VisualElement { name = "fill", pickingMode = PickingMode.Ignore };
                fill.style.position = Position.Absolute;
                fill.style.left = fill.style.top = fill.style.bottom = 0;
                fill.style.backgroundColor = S.Blue;
                fill.style.borderTopLeftRadius = fill.style.borderBottomLeftRadius = 6;
                bar.Add(fill);
                var pct = S.Text("", 16, S.Ink, true, "pct");
                pct.style.width = 56;
                pct.style.marginLeft = 10;
                void Draw()
                {
                    double val = Volumes.Get(bus);
                    fill.style.width = Length.Percent((float)(val * 100.0));
                    pct.text = (long)Math.Round(val * 100.0) + "%";
                }
                void SetV(double x)
                {
                    x = Math.Round(Math.Clamp(x, 0.0, 1.0) / 0.05) * 0.05;
                    Volumes.Set(bus, x);
                    Draw();
                    if (bus != "Music")
                        Click();
                }
                bar.RegisterCallback<PointerDownEvent>(e => { SetV(e.localPosition.x / Math.Max(1f, bar.layout.width)); bar.CapturePointer(e.pointerId); });
                bar.RegisterCallback<PointerMoveEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) SetV(e.localPosition.x / Math.Max(1f, bar.layout.width)); });
                bar.RegisterCallback<PointerUpEvent>(e => bar.ReleasePointer(e.pointerId));
                var minus = S.Btn("-", S.Paper, S.Ink, () => SetV(Volumes.Get(bus) - 0.05), 16, "minus");
                var plus = S.Btn("+", S.Paper, S.Ink, () => SetV(Volumes.Get(bus) + 0.05), 16, "plus");
                S.Pad(minus, 10, 2);
                S.Pad(plus, 10, 2);
                row.Add(minus);
                row.Add(bar);
                row.Add(plus);
                row.Add(pct);
                Draw();
                v.Add(row);
            }
            return v;
        }

        /// <summary>voice_settings.gd _slider: a bar from lo to hi in 60 steps (click / drag, - / +), its value as fmt says.</summary>
        VisualElement Slider(VisualElement parent, string label, double lo, double hi, Func<double> get, Action<double> set, Func<double, string> fmt, string name)
        {
            var row = Row(0, name);
            row.style.marginBottom = 10;
            RowLabel(row, label);
            var bar = S.Box(new VisualElement { name = "bar" }, S.Paper, 8, 2, 0);
            bar.style.width = 300;
            bar.style.height = 22;
            var fill = new VisualElement { name = "fill", pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = fill.style.top = fill.style.bottom = 0;
            fill.style.backgroundColor = S.Blue;
            fill.style.borderTopLeftRadius = fill.style.borderBottomLeftRadius = 6;
            bar.Add(fill);
            var pct = S.Text("", 16, S.Ink, true, "pct");
            pct.style.width = 70;
            pct.style.marginLeft = 10;
            double step = (hi - lo) / 60.0;
            void Draw()
            {
                double v = get();
                fill.style.width = Length.Percent((float)((v - lo) / (hi - lo) * 100.0));
                pct.text = fmt(v);
            }
            void SetV(double x)
            {
                x = lo + Math.Round((Math.Clamp(x, lo, hi) - lo) / step) * step;
                set(x);
                Draw();
                VoiceChanged();
            }
            bar.RegisterCallback<PointerDownEvent>(e => { SetV(lo + (hi - lo) * e.localPosition.x / Math.Max(1f, bar.layout.width)); bar.CapturePointer(e.pointerId); });
            bar.RegisterCallback<PointerMoveEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) SetV(lo + (hi - lo) * e.localPosition.x / Math.Max(1f, bar.layout.width)); });
            bar.RegisterCallback<PointerUpEvent>(e => bar.ReleasePointer(e.pointerId));
            var minus = S.Btn("-", S.Paper, S.Ink, () => SetV(get() - step), 16, "minus");
            var plus = S.Btn("+", S.Paper, S.Ink, () => SetV(get() + step), 16, "plus");
            S.Pad(minus, 10, 2);
            S.Pad(plus, 10, 2);
            row.Add(minus);
            row.Add(bar);
            row.Add(plus);
            row.Add(pct);
            Draw();
            parent.Add(row);
            return row;
        }

        VisualElement? _meterFill, _meterMark;

        /// <summary>scripts/ui/voice_settings.gd: voice chat input, who hears you, the microphone, its volume, the open-mic
        /// threshold with a live level meter (the red mark = the threshold), others' volume, voice effects, text chat.</summary>
        VisualElement VoicePage()
        {
            var v = Scroll("voice");
            FillVoice(v.contentContainer);
            return v;
        }

        void FillVoice(VisualElement p)
        {
            p.Clear();
            string ptt = SmuckoDome.Game.Input.Bindings.TextFor("voice_ptt", false);
            Option(p, "Voice chat", new List<(string, string)> { ("ptt", "Push to talk (hold " + ptt + ")"), ("open", "Open mic"), ("off", "Off") },
                SmuckoDome.Game.Voice.VoiceNet.Pref("input"), x => { SmuckoDome.Game.Voice.VoiceNet.SetPref("input", x); VoiceChanged(); }, "opt_input");
            Option(p, "Who hears you", new List<(string, string)> { ("proximity", "People near you (3D, ~" + (int)SmuckoDome.Core.Net.VoiceRules.Range + " m)"),
                    ("team", "Your team only (team games)"), ("both", "Your team + people near you") },
                SmuckoDome.Game.Voice.VoiceNet.Pref("mode"), x => { SmuckoDome.Game.Voice.VoiceNet.SetPref("mode", x); VoiceChanged(); }, "opt_voice_mode");
            var devs = new List<(string, string)>();
            foreach (var d in MicDevices())
                devs.Add((d, d == "Default" ? "System default" : d));
            Option(p, "Microphone", devs, SmuckoDome.Game.Voice.VoiceNet.Pref("device"), x => { SmuckoDome.Game.Voice.VoiceNet.SetPref("device", x); VoiceChanged(); }, "opt_device");
            Slider(p, "Mic volume", 0.0, 2.0, () => SmuckoDome.Game.Voice.VoiceNet.PrefD("mic_vol"), x => SmuckoDome.Game.Voice.VoiceNet.SetPref("mic_vol", UserSettings.Str(x)),
                x => (long)Math.Round(x * 100) + "%", "sl_mic_vol");
            Slider(p, "Open mic sensitivity", -70.0, -10.0, () => SmuckoDome.Game.Voice.VoiceNet.PrefD("threshold"), x => { SmuckoDome.Game.Voice.VoiceNet.SetPref("threshold", UserSettings.Str(x)); DrawMeter(); },
                x => (long)x + " dB", "sl_threshold");
            var mrow = Row(0, "meter");
            mrow.style.marginBottom = 10;
            RowLabel(mrow, "Mic level");
            var meter = S.Box(new VisualElement { name = "meter_bar" }, S.Paper, 8, 2, 0);
            meter.style.width = 320;
            meter.style.height = 22;
            _meterFill = new VisualElement { name = "meter_fill", pickingMode = PickingMode.Ignore };
            _meterFill.style.position = Position.Absolute;
            _meterFill.style.left = _meterFill.style.top = _meterFill.style.bottom = 0;
            _meterFill.style.backgroundColor = S.Green;
            meter.Add(_meterFill);
            _meterMark = new VisualElement { name = "meter_mark", pickingMode = PickingMode.Ignore };
            _meterMark.style.position = Position.Absolute;
            _meterMark.style.top = _meterMark.style.bottom = 0;
            _meterMark.style.width = 3;
            _meterMark.style.backgroundColor = S.Red;
            meter.Add(_meterMark);
            mrow.Add(meter);
            p.Add(mrow);
            Slider(p, "Voice volume (others)", 0.0, 1.0, () => SmuckoDome.Game.Voice.VoiceNet.PrefD("voice_vol"), x => SmuckoDome.Game.Voice.VoiceNet.SetPref("voice_vol", UserSettings.Str(x)),
                x => (long)Math.Round(x * 100) + "%", "sl_voice_vol");
            Check(p, "Voice effects", SmuckoDome.Game.Voice.VoiceNet.PrefB("fx_on"), on => { SmuckoDome.Game.Voice.VoiceNet.SetPref("fx_on", on ? "1" : "0"); VoiceChanged(); }, "chk_fx_on");
            Check(p, "Text chat", SmuckoDome.Game.Voice.VoiceNet.PrefB("chat_on"), on => { SmuckoDome.Game.Voice.VoiceNet.SetPref("chat_on", on ? "1" : "0"); VoiceChanged(); }, "chk_chat_on");
            var info = S.Text(GdFormatInfo(ptt), 13, S.Muted, false, "voice_info");
            info.style.whiteSpace = WhiteSpace.Normal;
            p.Add(info);
            DrawMeter();
        }

        static string GdFormatInfo(string ptt) =>
            "Keys (Controls tab): chat " + SmuckoDome.Core.Gd.GdStrings.GetSlice(SmuckoDome.Game.Input.Bindings.TextFor("chat", false), " /", 0) + ", team chat "
            + SmuckoDome.Game.Input.Bindings.TextFor("chat_team", false) + ", push to talk " + ptt + ". Tab switches All / Team while typing. Mute someone from the pause menu ("
            + SmuckoDome.Game.Input.Bindings.TextFor("menu", false) + ").\nOpen mic sends when the level passes the red mark. Voice effects: games make people sound underwater, on helium, ghostly... (off = everyone as they are).";

        /// <summary>voice_settings.gd _process: the meter (-70 .. -10 dB) and the threshold's mark.</summary>
        public void DrawMeter()
        {
            if (_meterFill == null || _meterMark == null)
                return;
            double db = Math.Clamp(SmuckoDome.Core.Net.VoiceRules.LinearToDb(Math.Max(MicLevel(), 0.00001)), -70.0, -10.0);
            _meterFill.style.width = Length.Percent((float)((db + 70.0) / 60.0 * 100.0));
            double th = Math.Clamp(SmuckoDome.Game.Voice.VoiceNet.PrefD("threshold"), -70.0, -10.0);
            _meterMark.style.left = Length.Percent((float)((th + 70.0) / 60.0 * 100.0));
        }

        /// <summary>A ScrollView that scrolls with no theme stylesheet (UiRoot has none): the viewport clips and shrinks, the
        /// content keeps its height, the wheel moves it (the bar isn't drawn: no theme).</summary>
        static ScrollView Scroll(string name)
        {
            var sc = new ScrollView(ScrollViewMode.Vertical) { name = name };
            sc.style.minHeight = 0;
            sc.style.overflow = Overflow.Hidden;
            sc.contentViewport.style.flexGrow = 1;
            sc.contentViewport.style.flexShrink = 1;
            sc.contentViewport.style.minHeight = 0;
            sc.contentViewport.style.overflow = Overflow.Hidden;
            sc.contentContainer.style.flexShrink = 0;
            sc.verticalScrollerVisibility = ScrollerVisibility.Auto;   // (Theme.uss draws it: theme.gd's thin VScrollBar)
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.mouseWheelScrollSize = 40;
            return sc;
        }

        /// <summary>settings.gd:265-305 _controls.</summary>
        VisualElement ControlsPage()
        {
            var v = new VisualElement();
            Check(v, "Tower Wars: grid hotkeys (QWER / ASDF / ZXCV)", UserSettings.LtwGrid, on => UserSettings.LtwGrid = on, "chk_ltw_grid");
            SteerHelpRow(v);
            Option(v, "Mouse sensitivity", UserSettings.MouseSens, UserSettings.MouseSensNow, x =>
            {
                UserSettings.SetCamera("mouse_sens", UserSettings.Str(x));
                UserSettings.ApplyCamera(Rig());
            }, "opt_mouse_sens");
            Option(v, "Controller look speed", UserSettings.PadSens, UserSettings.PadSensNow, x =>
            {
                UserSettings.SetCamera("pad_sens", UserSettings.Str(x));
                UserSettings.ApplyCamera(Rig());
            }, "opt_pad_sens");
            Check(v, "Invert look up / down", UserSettings.InvertYNow, on =>
            {
                UserSettings.SetCamera("invert_y", on ? "1" : "0");
                UserSettings.ApplyCamera(Rig());
            }, "chk_invert");
            var sc = Scroll("bindings");
            sc.style.flexGrow = 1;
            sc.style.flexShrink = 1;
            sc.style.minHeight = 0;
            sc.style.marginTop = 4;
            _controlsBox = sc.contentContainer;
            v.Add(sc);
            var foot = Row(10);
            foot.style.marginTop = 6;
            var hint = S.Text("Click a binding, then press the new key / mouse button / controller button. Esc (Back) cancels.", 13, S.Muted, false, "hint");
            hint.style.flexGrow = 1;
            hint.style.whiteSpace = WhiteSpace.Normal;
            foot.Add(hint);
            var reset = S.Btn("Reset to defaults", S.Red, Color.white, () =>
            {
                Bindings.Reset();
                UserSettings.LtwGrid = false;
                FillControls();
            }, 15, "reset");
            S.Pad(reset, 12, 4);
            reset.style.flexShrink = 0;
            foot.Add(reset);
            v.Add(foot);
            FillControls();
            return v;
        }

        /// <summary>settings.gd:324-351 _fill_controls: ACTION / KEYBOARD / MOUSE / CONTROLLER, then a row an action.</summary>
        public void FillControls()
        {
            if (_controlsBox == null)
                return;
            _controlsBox.Clear();
            var head = Row();
            foreach (var (h, w) in new[] { ("ACTION", 300f), ("KEYBOARD / MOUSE", 210f), ("CONTROLLER", 210f) })
            {
                var l = S.Text(h, 13, S.Muted, true);
                l.style.width = w;
                head.Add(l);
            }
            _controlsBox.Add(head);
            foreach (var action in Bindings.Order)
            {
                var row = Row(0, "row_" + action);
                row.style.marginTop = 6;
                var l = S.Text(Bindings.Defaults[action].Label, 15, S.Ink, true, "label");
                l.style.width = 300;
                l.style.whiteSpace = WhiteSpace.Normal;
                row.Add(l);
                foreach (var col in new[] { "kb", "pad" })
                {
                    string a = action, c = col;
                    bool on = Listen is { } ls && ls.Action == a && ls.Col == c;
                    var b = S.Btn(on ? (c == "pad" ? "Press a controller button..." : "Press a key or mouse button...") : Bindings.TextFor(a, c == "pad"),
                        on ? S.Yellow : S.Paper, S.Ink, () => StartListen(a, c), 14, "bind_" + c);
                    S.Pad(b, 8, 3);
                    b.style.width = 210;
                    b.style.overflow = Overflow.Hidden;
                    b.style.marginRight = 6;
                    row.Add(b);
                }
                _controlsBox.Add(row);
            }
        }

        /// <summary>settings.gd:354-360 _start_listen (from the next frames on, so the click that opened it doesn't bind).</summary>
        public void StartListen(string action, string col)
        {
            Listen = (action, col);
            _listenWait = 2;
            FillControls();
        }

        /// <summary>settings.gd:363-385 _input while listening, given the pressed control's code (Bindings.CodeOf): Esc /
        /// Back cancel (unless that's the key being rebound); the keyboard column takes keys and the mouse, the controller
        /// column the pad; then the rebind. True when it took the press.</summary>
        /// <summary>settings.gd:388-393 _refocus: after the rows are rebuilt a controller keeps its place.</summary>
        void Refocus(string action, string col)
        {
            var b = Root.Q("row_" + action)?.Q<Button>(col == "pad" ? "bind_pad" : "bind_kb");
            if (b != null)
                FocusTo(b);
        }

        public bool Offer(string code)
        {
            if (Listen is not { } ls || code == "")
                return false;
            if ((code == "<Keyboard>/escape" && ls.Action != "menu") || (code == "<Gamepad>/select" && ls.Col == "pad" && ls.Action != "scores"))
            {
                Listen = null;
                FillControls();
                Refocus(ls.Action, ls.Col);
                return true;
            }
            if ((ls.Col == "pad") != Bindings.IsPad(code))
                return false;
            Bindings.Rebind(ls.Action, code);
            Listen = null;
            FillControls();
            Refocus(ls.Action, ls.Col);
            return true;
        }

        /// <summary>Per frame while open: the listening press (any key, mouse button, wheel, pad button or stick / trigger
        /// past 0.6). Returns true while it is listening (Esc must not close the window then).</summary>
        public bool Tick()
        {
            if (!IsOpen || Listen == null)
                return false;
            if (_listenWait > 0)
            {
                _listenWait--;
                return true;
            }
            var kb = Keyboard.current;
            if (kb != null)
                foreach (var k in kb.allKeys)
                    if (k != null && k.wasPressedThisFrame && Offer(Bindings.CodeOf(k.path, true, false, false)))
                        return Listen != null;
            var m = Mouse.current;
            if (m != null)
            {
                foreach (var b in new[] { m.leftButton, m.rightButton, m.middleButton, m.backButton, m.forwardButton })
                    if (b.wasPressedThisFrame && Offer(Bindings.CodeOf(b.path, false, true, false)))
                        return Listen != null;
                float wy = m.scroll.ReadValue().y;
                if (wy != 0f && Offer(wy > 0f ? "<Mouse>/scroll/up" : "<Mouse>/scroll/down"))
                    return Listen != null;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                foreach (var c in g.allControls)
                    if (c is ButtonControl bc && bc.wasPressedThisFrame && !(c.parent is StickControl) && Offer(Bindings.CodeOf(c.path, false, false, true)))
                        return Listen != null;
                foreach (var (stick, name) in new[] { (g.leftStick, "leftStick"), (g.rightStick, "rightStick") })
                {
                    var v = stick.ReadValue();
                    string dir = v.y > 0.6f ? "up" : v.y < -0.6f ? "down" : v.x < -0.6f ? "left" : v.x > 0.6f ? "right" : "";
                    if (dir != "" && Offer("<Gamepad>/" + name + "/" + dir))
                        return Listen != null;
                }
            }
            return true;
        }

        /// <summary>settings.gd:115-164 _profile.</summary>
        VisualElement ProfilePage()
        {
            var v = new VisualElement();
            var info = S.Text("Your Smuckbucks and everything you've bought are saved on the server, under your profile code.\nYour name doesn't matter. Playing on a new PC, or reinstalled? Copy this code first, then paste it there.", 16, S.Ink, false, "info");
            info.style.whiteSpace = WhiteSpace.Normal;
            info.style.marginBottom = 12;
            v.Add(info);
            var row = Row(10);
            row.style.marginBottom = 12;
            var code = S.Text("", 22, S.Ink, true, "code");
            code.style.flexGrow = 1;
            row.Add(code);
            Button? copy = null;
            copy = S.Btn("Copy", S.Blue, Color.white, () =>
            {
                GUIUtility.systemCopyBuffer = Token();
                copy!.text = "Copied!";
            }, 16, "copy");
            S.Pad(copy, 12, 4);
            row.Add(copy);
            v.Add(row);
            var row2 = Row(10);
            var edit = new TextField { name = "paste" };
            edit.style.flexGrow = 1;
            edit.style.minHeight = 32;
            edit.style.backgroundColor = Color.white;
            edit.style.color = S.Ink;
            edit.style.borderTopWidth = edit.style.borderBottomWidth = edit.style.borderLeftWidth = edit.style.borderRightWidth = 2;
            edit.style.borderTopColor = edit.style.borderBottomColor = edit.style.borderLeftColor = edit.style.borderRightColor = S.Ink;
            edit.style.borderTopLeftRadius = edit.style.borderTopRightRadius = edit.style.borderBottomLeftRadius = edit.style.borderBottomRightRadius = 8;
            edit.style.fontSize = 15;
            edit.style.marginRight = 8;
            edit.style.paddingLeft = 8;
            edit.style.unityTextAlign = TextAnchor.MiddleLeft;
            edit.style.justifyContent = Justify.Center;
            row2.Add(edit);
            var msg = S.Text("", 15, S.Ink, false, "msg");
            msg.style.whiteSpace = WhiteSpace.Normal;
            msg.style.marginTop = 10;
            var use = S.Btn("Use this code", S.Orange, Color.white, () =>
            {
                ProfileMsg = TryUse(edit.value);
                msg.text = ProfileMsg;
                code.text = Pretty(Token());
                if (ProfileMsg.StartsWith("Done", StringComparison.Ordinal))
                    edit.value = "";
            }, 16, "use");
            S.Pad(use, 12, 4);
            row2.Add(use);
            v.Add(row2);
            v.Add(msg);
            v.RegisterCallback<AttachToPanelEvent>(_ => code.text = Pretty(Token()));
            code.text = Pretty(Token());
            return v;
        }

        /// <summary>settings.gd:151-163: a 32-hex code (dashes / spaces ignored) becomes the profile on the next join.</summary>
        public string TryUse(string text)
        {
            string t = text.Trim().Replace("-", "").Replace(" ", "").ToLowerInvariant();
            bool hex = t.Length == 32;
            foreach (char ch in t)
                hex &= (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f');
            if (!hex)
                return "That doesn't look like a profile code (32 letters and numbers).";
            UseToken?.Invoke(t);
            return "Done. Leave and rejoin the server to load that profile. (Your old code is kept as profile_token.old.txt, just in case.)";
        }

        /// <summary>settings.gd:167-171 _pretty: groups of four, upper case.</summary>
        public static string Pretty(string t)
        {
            var parts = new List<string>();
            for (int i = 0; i < t.Length; i += 4)
                parts.Add(t.Substring(i, Math.Min(4, t.Length - i)).ToUpperInvariant());
            return string.Join("-", parts);
        }

        /// <summary>credits.gd:98-123 page(), the MUSIC part: by author and licence, each track with where it plays.</summary>
        VisualElement CreditsPage()
        {
            var sc = Scroll("credits");
            FillCredits(sc.contentContainer);
            return sc;
        }

        void FillCredits(VisualElement v)
        {
            v.Clear();
            v.Add(S.Text("MUSIC", 20, S.Ink, true, "head"));
            var by = new Dictionary<string, List<MusicTrack>>();
            var order = new List<string>();
            foreach (var r in AudioSystem.MusicTracks())
            {
                string k = r.Author + "|" + r.Licence;
                if (!by.ContainsKey(k))
                {
                    by[k] = new List<MusicTrack>();
                    order.Add(k);
                }
                by[k].Add(r);
            }
            foreach (var k in order)
            {
                foreach (var r in by[k])
                {
                    v.Add(S.Text("\"" + r.Title + "\" " + r.Author, 15, S.Ink, true, "track"));
                    var where = new List<string>();
                    foreach (var st in r.Sets)
                        where.Add(PlaceName(st, Modes));
                    v.Add(S.Text("    " + string.Join(", ", where), 13, S.Muted, false, "where"));
                }
                string lic = by[k][0].Licence;
                v.Add(S.Text(Licence(lic), 14, S.Ink, false, "licence"));
                v.Add(S.Text(by[k][0].LicenceUrl, 14, S.Ink, false));
            }
            v.Add(S.Text("Some tracks are trimmed, faded and volume-matched.", 13, S.Muted, false));
            // credits.gd:129-142: the attribution models (CC BY), then every other sound / model line
            var files = CreditFiles();
            var models = SmuckoDome.Core.Credits.CreditsText.CcByModels(files);
            if (models.Count > 0)
            {
                v.Add(Head("MODELS (CC BY)"));
                foreach (var r in models)
                {
                    var l2 = Wrap(S.Text("\"" + r["title"] + "\" " + r["author"], 15, S.Ink, false, "model"));
                    l2.tooltip = (string)r["url"]!;
                    v.Add(l2);
                    v.Add(Wrap(S.Text("    " + r["where"] + "  ·  " + r["url"], 13, S.Muted, false, "model_where")));
                    v.Add(Wrap(S.Text(SmuckoDome.Core.Credits.CreditsText.LicenceText((string)r["licence"]!), 14, S.Ink, false)));
                    v.Add(Wrap(S.Text((string)r["licence_url"]!, 14, S.Ink, false)));
                }
            }
            v.Add(Head("SOUNDS AND MODELS"));
            foreach (var line in SmuckoDome.Core.Credits.CreditsText.OtherLines(files))
                v.Add(Wrap(S.Text(line, 14, S.Ink, false, "other")));
        }

        static Label Head(string t)
        {
            var l = S.Text(t, 20, S.Ink, true, "head");
            l.style.marginTop = 12;
            return l;
        }

        static Label Wrap(Label l)
        {
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        /// <summary>The Unity build's own credits file, after credits.gd FILES (a "res://models/..." path, so its CC BY block
        /// lists under MODELS (CC BY)): Resources/Credits/models_thirdparty.txt.</summary>
        public const string UnityModelCredits = "res://models/thirdparty/CREDITS.txt";

        /// <summary>credits.gd FILES as the build carries them (Resources/Credits/&lt;name&gt;, Editor/AssetSync); a missing
        /// one reads as empty. Tests can swap it.</summary>
        public static Func<List<(string Path, string? Text)>> CreditFiles = () =>
        {
            var o = new List<(string, string?)>();
            foreach (var f in SmuckoDome.Core.Credits.CreditsText.Files)
                o.Add((f, Resources.Load<TextAsset>("Credits/" + SmuckoDome.Core.Credits.CreditsText.ResourceName(f))?.text));
            // the Unity build's own models (Assets/ThirdParty; the list is SmuckoDome/Resources/Credits/models_thirdparty.txt)
            o.Add((UnityModelCredits, Resources.Load<TextAsset>("Credits/" + SmuckoDome.Core.Credits.CreditsText.ResourceName(UnityModelCredits))?.text));
            return o;
        };

        /// <summary>credits.gd:30-37 places(): a set's place name, else the game's META name (capitalized), else the id.</summary>
        public static string PlaceName(string set, SmuckoDome.Game.Modes.IModeRegistry? modes)
        {
            if (SetNames.TryGetValue(set, out var nm))
                return nm;
            if (modes != null && modes.Has(set) && modes.MetaOf(set) is { } m)
                return SmuckoDome.Core.Gd.GdStrings.Capitalize(m.Name != "" ? m.Name : set);
            return set;
        }

        /// <summary>credits.gd:9-16 SET_NAMES: where a set plays.</summary>
        public static readonly Dictionary<string, string> SetNames = new Dictionary<string, string>
        {
            ["menu"] = "Main menu", ["lobby"] = "The yard", ["casino"] = "SMUCKO'S (the casino)", ["party"] = "Party games", ["racing"] = "Racing games",
            ["tense"] = "Big battles", ["sporty"] = "Sports", ["sneaky"] = "Sneaky games", ["results"] = "Results", ["moving"] = "Moving Day",
            ["elevator"] = "Elevator of Doom", ["fire"] = "Fire Wars", ["bridge"] = "Duct Tape Bridge", ["hottub"] = "Hot Tub Rally", ["tug"] = "Tug of War",
            ["siege"] = "Neighbor Siege", ["kart"] = "Smuckodome Grand Prix", ["paintball"] = "Backyard Paintball", ["lunch"] = "Lunch Wars", ["ltw"] = "Tower Wars",
            ["tltw"] = "Tower Wars (teams)", ["derby"] = "Cart Derby", ["bombs"] = "Bomb Squad", ["lab"] = "The lab",
        };

        /// <summary>credits.gd:19-21 LICENCE_TEXT.</summary>
        public static string Licence(string l) => l switch
        {
            "CC BY 4.0" => "Licensed under Creative Commons: By Attribution 4.0",
            "CC BY 3.0" => "Licensed under Creative Commons: By Attribution 3.0",
            "CC0 1.0" => "Creative Commons Zero (CC0)",
            _ => l,
        };
    }
}
