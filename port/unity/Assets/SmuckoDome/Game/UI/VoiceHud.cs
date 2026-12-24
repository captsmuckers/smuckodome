using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/voice_hud.gd: while you transmit, a mic + "ON AIR" (plus " (TEAM)" / " (TEAM+NEAR)" in a team game)
    /// at the bottom right; at the top right, each other player talking now with a mic in their team colour (grey and
    /// "(muted)" when you muted them). Rows come and go as people start and stop.
    /// </summary>
    public sealed class VoiceHud
    {
        public readonly VisualElement Root = new VisualElement { name = "voice_hud" };
        readonly VisualElement _badge, _list;
        readonly Label _badgeL;
        string _sig = "";

        public struct Talker
        {
            public int Pid;
            public string Name;
            public Color Color;
            public bool Muted;
        }

        public VoiceHud()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            _badge = new VisualElement { name = "badge", pickingMode = PickingMode.Ignore };
            _badge.style.position = Position.Absolute;
            _badge.style.right = 16;
            _badge.style.bottom = 42;
            _badge.style.flexDirection = FlexDirection.Row;
            _badge.style.alignItems = Align.Center;
            _badge.Add(Mic(32, new Color(0.55f, 1f, 0.55f)));
            _badge.Add(_badgeL = Lab("ON AIR", 17, new Color(0.55f, 1f, 0.55f), "on_air"));
            _badge.style.display = DisplayStyle.None;
            Root.Add(_badge);
            _list = new VisualElement { name = "talkers", pickingMode = PickingMode.Ignore };
            _list.style.position = Position.Absolute;
            _list.style.right = 16;
            _list.style.top = 52;
            _list.style.width = 244;
            _list.style.alignItems = Align.FlexEnd;
            Root.Add(_list);
        }

        static Label Lab(string t, int size, Color c, string name)
        {
            var l = S.Text(t, size, c, true, name);
            l.style.unityTextOutlineWidth = 0.8f;
            l.style.unityTextOutlineColor = Color.black;
            l.pickingMode = PickingMode.Ignore;
            l.style.marginLeft = 6;
            return l;
        }

        /// <summary>voice_hud.gd MicIcon: a rounded capsule on a little stand.</summary>
        static VisualElement Mic(float sz, Color col)
        {
            var m = new VisualElement { name = "mic", pickingMode = PickingMode.Ignore };
            m.style.width = sz * 0.8f;
            m.style.height = sz;
            m.style.alignItems = Align.Center;
            var cap = new VisualElement { pickingMode = PickingMode.Ignore };
            cap.style.width = sz * 0.38f;
            cap.style.height = sz * 0.58f;
            cap.style.backgroundColor = col;
            cap.style.borderTopLeftRadius = cap.style.borderTopRightRadius = cap.style.borderBottomLeftRadius = cap.style.borderBottomRightRadius = sz * 0.19f;
            cap.style.borderTopWidth = cap.style.borderBottomWidth = cap.style.borderLeftWidth = cap.style.borderRightWidth = 2;
            cap.style.borderTopColor = cap.style.borderBottomColor = cap.style.borderLeftColor = cap.style.borderRightColor = Color.black;
            m.Add(cap);
            var stem = new VisualElement { pickingMode = PickingMode.Ignore };
            stem.style.width = 3;
            stem.style.height = sz * 0.22f;
            stem.style.backgroundColor = col;
            m.Add(stem);
            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.width = sz * 0.42f;
            foot.style.height = 3;
            foot.style.backgroundColor = col;
            m.Add(foot);
            return m;
        }

        public bool OnAir => _air;
        bool _air;
        World.CalmLamp _airLit;
        public string BadgeText => _badgeL.text;

        /// <summary>mode: the voice mode (0 proximity, 1 team, 2 both); myTeam &lt; 0 = not a team game.</summary>
        public void Set(bool transmitting, int mode, int myTeam, List<Talker> talking)
        {
            // (an open microphone goes on and off with every word: the badge fades and stays a while after the last one)
            _air = transmitting;
            float lit = _airLit.Step(transmitting, Time.unscaledDeltaTime);
            S.Show(_badge, transmitting || lit > 0f);
            _badge.style.opacity = transmitting ? Mathf.Max(lit, 0.3f) : lit;
            if (transmitting)
                _badgeL.text = "ON AIR" + (myTeam >= 0 ? new[] { "", " (TEAM)", " (TEAM+NEAR)" }[Mathf.Clamp(mode, 0, 2)] : "");
            var sig = new System.Text.StringBuilder();
            foreach (var t in talking)
                sig.Append(t.Pid).Append(t.Muted ? "m" : "").Append(t.Name).Append(t.Color).Append('|');
            if (sig.ToString() == _sig)
                return;
            _sig = sig.ToString();
            _list.Clear();
            foreach (var t in talking)
            {
                var c = t.Muted ? new Color(0.6f, 0.6f, 0.6f) : Color.Lerp(t.Color, Color.white, 0.3f);
                var row = new VisualElement { name = "talker", pickingMode = PickingMode.Ignore };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 2;
                row.Add(Lab(t.Name + (t.Muted ? " (muted)" : ""), 17, c, "name"));
                row.Add(Mic(22, c));
                _list.Add(row);
            }
        }

        public List<string> Names()
        {
            var o = new List<string>();
            _list.Query<Label>("name").ForEach(l => o.Add(l.text));
            return o;
        }
    }
}
