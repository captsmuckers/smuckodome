using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>One track straight after another (a cup): the old mode goes only after the new track has set its look. Each has its own fog and sun,
    /// also when the one before had changed them in its hazards; and in the end the scene is as it was. (All twelve after one another, in the game
    /// itself: measured 2026-12-23, 76 of 133 were wrong.)</summary>
    public class KartLightsBackTests
    {
        /// <summary>A track whose hazard turns the light down, as eight of ours do: remembered at its first frame, put back when it goes.</summary>
        sealed class Dark : TrackView
        {
            readonly Light _sun;
            bool _has;
            Color _fog;
            float _was;
            public int Went;
            public Dark(Light sun) => _sun = sun;
            public override void Frame(double t, double dt)
            {
                if (!_has)
                    (_has, _fog, _was) = (true, RenderSettings.fogColor, _sun.intensity);
                RenderSettings.fogColor = Color.black;
                _sun.intensity = 0.01f;
            }
            public override void Gone()
            {
                Went++;
                if (_has)
                    (RenderSettings.fogColor, _sun.intensity) = (_fog, _was);
            }
        }

        static GdDict<string, object?> Look(Rgba fog, double sun) => new GdDict<string, object?> { ["fog"] = fog, ["sun"] = sun };

        [TearDown]
        public void Clean() => SceneLook.ForTests = false;

        [Test]
        public void EachHasItsOwn()
        {
            SceneLook.ForTests = true;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                    l.enabled = false;
            var g = new GameObject("sun");
            var sun = g.AddComponent<Light>();
            sun.type = LightType.Directional;
            var (fog0, sun0) = (RenderSettings.fogColor, sun.intensity);
            (SceneLook Look, Dark View)? old = null;
            for (int i = 0; i < 4; i++)
            {
                var c = new Rgba(0.1f + 0.2f * i, 0.5f, 0.3f);
                var look = new SceneLook();
                var view = new Dark(sun);
                look.Apply(Look(c, 1.0 + i));
                look.Before = view.GoOnce;
                if (old is { } o)
                {
                    o.View.Leave();   // (its mode is destroyed at the end of the frame)
                    o.Look.Restore();
                    o.View.Move(1.0, 0.1);   // (a last frame of it, whatever for)
                    Assert.AreEqual(1, o.View.Went);
                }
                Assert.AreEqual(c.R, RenderSettings.fogColor.r, 0.001f, "its own fog, race " + i);
                Assert.AreEqual(1f + i, sun.intensity, 0.001f, "its own sun, race " + i);
                view.Move(0.0, 0.1);
                Assert.AreEqual(0.01f, sun.intensity, 0.001f);
                old = (look, view);
            }
            old!.Value.View.Leave();
            old.Value.Look.Restore();
            Assert.AreEqual(fog0, RenderSettings.fogColor);
            Assert.AreEqual(sun0, sun.intensity, 0.001f);
            Object.DestroyImmediate(g);
        }
    }
}
