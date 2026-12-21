using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>scripts/modes/lab.gd's "tape" scenario as a test mode (allow_tape, the 60 m ground, two 8 kg boxes):
    /// grab the first box, push it into the second, Use (scripted: _use_held -> _tape(t, rip) welds it to the box it
    /// touches), hold, drag both back. Plus a phase Godot's lab doesn't have: Use again rips the tape (S-TAPE-02's
    /// second half: nothing new to tape it to = untape).</summary>
    public sealed partial class TapeLabMode : ModeBase
    {
        /// <summary>"tape" (lab.gd) or "snap" (NEW: the cantilever snap model of game.gd _check_tape).</summary>
        public static string Scenario = "tape";
        public readonly Dictionary<string, object> M = new Dictionary<string, object>();
        EntityBase? _plank;
        int _snaps;
        public override void OnTapeSnap(IEntity a, IEntity b) => _snaps++;
        public bool Done;
        PlayerBody? _me;
        EntityBase? _obj, _obj2;
        const int G = 2, U = 8;
        readonly (double Secs, Vec2 M, int B, string Name)[] _tl =
        {
            (0.5, Vec2.Zero, 0, "idle"), (0.5, Vec2.Zero, G, "grab"), (1.0, new Vec2(0, -1), G, "push"), (0.1, Vec2.Zero, G | U, "tape"),
            (0.5, Vec2.Zero, G, "hold"), (2.0, new Vec2(0, 1), G, "drag"), (1.0, Vec2.Zero, 0, "drop"),
            (0.5, Vec2.Zero, G, "regrab"), (0.1, Vec2.Zero, G | U, "rip"), (0.5, Vec2.Zero, 0, "after"),
        };
        int _i;
        double _t;

        public override void Configure()
        {
            Title = "LAB";
            SpawnCenter = new Vec3(1.95f, 1.3f, 0);
            AllowTape = true;
        }

        public override void BuildStatic()
        {
            var g = new GameObject("ground");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, -0.5f, 0);
            g.AddComponent<BoxCollider>().size = new Vector3(60, 1, 60);
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (p.PeerId != 1)
                return;
            _me = (PlayerBody)p;
            var gs = (GameSession)Game;
            if (Scenario == "snap")
            {
                // A frozen 500 kg stake and a 14 kg plank taped to it at one end only, sticking out 1.7 m (Tape Bridge's
                // numbers: flex 7, load 900 N m, 0.5 s). Its own moment (14 * 9.8 * 1.7 = 233) holds; the host walking
                // out to its far end adds 60 kg * 9.8 * ~3 m and snaps it.
                TapeFlexDeg = 7.0;
                TapeSnapLoad = 900.0;
                TapeSnapTime = 0.5;
                var stake = (EntityBase)gs.SpawnAt("prop", new Vec3(0, 0.5f, -2.0f), Quat.Identity, new GdDict<string, object?>
                    { ["size"] = new List<object?> { 0.6, 1.0, 0.6 }, ["mass"] = 500.0, ["frozen"] = true, ["nograb"] = true });
                _plank = (EntityBase)gs.SpawnAt("prop", new Vec3(0, 1.06f, -3.4f), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI / 2)),
                    new GdDict<string, object?> { ["size"] = new List<object?> { 3.4, 0.12, 0.5 }, ["mass"] = 14.0 });
                gs.Tape(_plank, stake, 0);
                return;
            }
            var d = new GdDict<string, object?> { ["size"] = new List<object?> { 0.5, 0.5, 0.5 }, ["mass"] = 8.0 };
            _obj = (EntityBase)gs.SpawnAt("prop", new Vec3(0, 0.26f, -1.1f), Quat.Identity, d);
            _obj2 = (EntityBase)gs.SpawnAt("prop", new Vec3(0, 0.26f, -2.0f), Quat.Identity, new GdDict<string, object?>(d));
        }

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            if (Done || _me == null)
                return;
            if (Scenario == "snap")
            {
                SnapTick(dt);
                return;
            }
            if (_i >= _tl.Length)
            {
                Done = true;
                return;
            }
            var st = _tl[_i];
            Game.Inputs[1] = new InputFrame { Move = st.M, Held = (Buttons)st.B, Aim = Vec3.Zero,
                CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity) };
            var gs = (GameSession)Game;
            // lab.gd:364-369
            if (st.Name == "hold")
                M["joints"] = gs.TapeSys.Count;
            if (st.Name == "drag" && _t > 1.5)
            {
                M["box2_followed_m"] = Math.Round(Vec3.Distance(_obj2!.Position, new Vec3(0, 0.26f, -2.0f)), 1);
                M["boxes_gap"] = Math.Round(Vec3.Distance(_obj!.Position, _obj2.Position), 2);
            }
            if (st.Name == "after")
                M["joints_after_rip"] = gs.TapeSys.Count;
            if (st.Name == "tape" || st.Name == "hold")
                M["taped_meta"] = _obj!.Meta.TryGetValue("taped", out var tp) ? GdVar.Int(tp) : 0L;
            _t += dt;
            if (_t >= st.Secs)
            {
                _i++;
                _t = 0.0;
            }
        }
    }

    public sealed partial class TapeLabMode
    {
        double _st;

        void SnapTick(double dt)
        {
            var gs = (GameSession)Game;
            _st += dt;
            var pl = _plank!;
            if (_st < 2.0)
            {
                // alone: the plank's own weight is under the load
                M["load_alone"] = gs.TapeSys.Count > 0 ? gs.TapeSys.TapeJoints()[0].Load : -1.0;
                M["joints_alone"] = gs.TapeSys.Count;
                Game.Inputs[1] = new InputFrame { CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity) };
                if (_st + dt >= 2.0)
                    Respawn(_me!, new Vec3(0, 2.1f, -4.6f));   // onto the far end
                return;
            }
            if (gs.TapeSys.Count > 0)
                M["max_load"] = Math.Max(M.TryGetValue("max_load", out var ml) ? (double)ml : 0.0, gs.TapeSys.TapeJoints()[0].Load);
            if (_snaps > 0 && !M.ContainsKey("snapped_at"))
                M["snapped_at"] = Math.Round(_st - 2.0, 2);
            if (_st > 5.0)
            {
                M["snaps"] = _snaps;
                M["joints_after"] = gs.TapeSys.Count;
                M["taped_meta_after"] = pl.Meta.TryGetValue("taped", out var tp) ? GdVar.Int(tp) : 0L;
                Done = true;
            }
        }
    }

    public sealed class TapeModes : IModeRegistry
    {
        public bool Has(string id) => id == "lab";
        public ModeBase Create(string id, GameObject host) => host.AddComponent<TapeLabMode>();
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "lab" };
    }

    /// <summary>P4-S-TAPE-01/02: lab.gd "tape" (Godot 4.7.2 here: joints 1, box2_followed_m 7.1, boxes_gap 0.92).</summary>
    public class TapeLabTests
    {
        [UnityTest]
        public IEnumerator Tape()
        {
            TapeLabMode.Scenario = "tape";
            using var srv = SessionPeer.Server(LabPort.At(4), dedicated: false, modes: new TapeModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lab");
            var m = (TapeLabMode)srv.Session.Mode!;
            int ticks = 0;
            while (!m.Done && ticks < 15 * 60)
            {
                for (int i = 0; i < 120 && !m.Done; i++, ticks++)
                    srv.Session.Tick();
                yield return null;
            }
            var parts = new List<string>();
            foreach (var kv in m.M)
                parts.Add(kv.Key + "=" + Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("PCLAB tape: " + string.Join(" ", parts));
            Assert.IsTrue(m.Done);
            Assert.AreEqual(1, (int)m.M["joints"], "one tape while held (Godot 1)");
            Assert.AreEqual(1L, (long)m.M["taped_meta"], "the taped meta counts it");
            Assert.AreEqual(0.92, (double)m.M["boxes_gap"], 0.15, "the boxes stay together (Godot 0.92)");
            Assert.Greater((double)m.M["box2_followed_m"], 3.0, "the taped box is dragged along (Godot 7.1)");
            Assert.AreEqual(0, (int)m.M["joints_after_rip"], "Use with nothing new to tape it to rips it off");
        }

        /// <summary>NEW (no Godot lab): game.gd _check_tape's cantilever. A plank taped at one end holds its own weight
        /// (load under 900 N m) and snaps within about half a second of a player standing on its far end.</summary>
        [UnityTest]
        public IEnumerator TapeSnap()
        {
            TapeLabMode.Scenario = "snap";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(4), dedicated: false, modes: new TapeModes());
                srv.Manual = true;
                srv.Session.ServerLoadMode("lab");
                var m = (TapeLabMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.Done && ticks < 10 * 60)
                {
                    for (int i = 0; i < 120 && !m.Done; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var parts = new List<string>();
                foreach (var kv in m.M)
                    parts.Add(kv.Key + "=" + Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture));
                Debug.Log("PCLAB tape_snap: " + string.Join(" ", parts));
                Assert.IsTrue(m.Done);
                Assert.AreEqual(1, (int)m.M["joints_alone"], "one tape");
                Assert.Less((double)m.M["load_alone"], 900.0, "the plank alone is under the load");
                Assert.Greater((double)m.M["max_load"], 900.0, "a player on the end is over it");
                Assert.AreEqual(1, (int)m.M["snaps"], "the tape snaps once (OnTapeSnap)");
                Assert.Less((double)m.M["snapped_at"], 1.5, "about TapeSnapTime after the load");
                Assert.AreEqual(0, (int)m.M["joints_after"]);
                Assert.AreEqual(0L, (long)m.M["taped_meta_after"], "the taped meta goes back to 0");
            }
            finally
            {
                TapeLabMode.Scenario = "tape";
            }
        }
    }
}
