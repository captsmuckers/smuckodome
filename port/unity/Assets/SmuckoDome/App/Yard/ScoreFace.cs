using System;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Yard
{
    /// <summary>What the court's slate (best streak, in chalk) and the lane's lit box (who bowled last, and what) say: read from the yard's own two
    /// texts (<see cref="LobbyMode.HoopBoard"/>, <see cref="LobbyMode.LaneBoard"/>), so a joined player's say the same.</summary>
    public sealed class ScoreFace : MonoBehaviour
    {
        LobbyMode _yard = null!;
        bool _hoop;
        string _was = "";
        WorldText? _a, _b;

        public static void On(Transform parent, Vector3 at, bool hoop)
        {
            var g = new GameObject(hoop ? "HoopBoard" : "LaneBoard");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            var s = g.AddComponent<ScoreFace>();
            s._yard = parent.GetComponentInParent<LobbyMode>();
            s._hoop = hoop;
            if (hoop)
            {
                var chalk = new Color(0.86f, 0.88f, 0.82f);
                s._a = s.Text(new Vector3(-0.47f, -0.02f, 0), 60, chalk);
                s._b = s.Text(new Vector3(0.22f, -0.07f, 0), 30, chalk);
                s.Text(new Vector3(0.24f, 0.22f, 0), 11, new Color(0.62f, 0.66f, 0.6f)).Text = "BEST STREAK";
            }
            else
            {
                s._a = s.Text(new Vector3(0, 0.16f, 0), 26, new Color(1f, 0.72f, 0.25f));
                s._b = s.Text(new Vector3(0, -0.12f, 0), 40, new Color(1f, 0.25f, 0.12f));
            }
        }

        WorldText Text(Vector3 at, int size, Color c)
        {
            var w = WorldText.Make(transform, "", at, size, c, false, 0.01, 0);
            w.DoubleSided = false;
            return w;
        }

        /// <summary>The rules' "BEST STREAK\n7 by Ann" as (7, ANN), "LAST ROLL\nAnn: STRIKE!" as (ANN, STRIKE!); "-" before anybody has.</summary>
        public static (string A, string B) Read(string text, bool hoop)
        {
            int nl = text.IndexOf('\n');
            string s = nl < 0 ? text : text.Substring(nl + 1), by = hoop ? " by " : ": ";
            int k = hoop ? s.IndexOf(by, StringComparison.Ordinal) : s.LastIndexOf(by, StringComparison.Ordinal);
            return k < 0 ? (hoop ? "0" : "", hoop ? "nobody yet" : "- - -") : hoop ? (s.Substring(0, k), s.Substring(k + by.Length)) : (s.Substring(0, k), s.Substring(k + by.Length));
        }

        void LateUpdate()
        {
            string t = _hoop ? _yard.HoopBoard : _yard.LaneBoard;
            if (t == _was)
                return;
            _was = t;
            var (a, b) = Read(t, _hoop);
            Fit(_a!, a, _hoop ? 0.5f : 1.16f, _hoop ? 0.6f : 0.24f, _hoop ? 60 : 24);
            Fit(_b!, b, _hoop ? 0.86f : 1.16f, _hoop ? 0.34f : 0.34f, _hoop ? 30 : 34);
        }

        static void Fit(WorldText w, string s, float wide, float high, int most)
        {
            w.Text = s;
            w.Size = WorldText.Fit(s, new System.Numerics.Vector2(wide, high), 0.01, 6, most);
        }
    }
}
