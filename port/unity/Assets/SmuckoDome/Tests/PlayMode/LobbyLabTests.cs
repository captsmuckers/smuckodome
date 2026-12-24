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
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A stand-in game for the vote labs (Godot's labs pick "tug" and "bridge"; tug is tabled, so elevator stands in).</summary>
    public sealed class VoteTargetMode : ModeBase
    {
        public override void Configure() => Title = "TARGET";
        public override void BuildStatic()
        {
            var g = new GameObject("ground");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, -0.5f, 0);
            g.AddComponent<BoxCollider>().size = new Vector3(60, 1, 60);
        }
        public override bool IsOver() => false;
    }

    public sealed class LobbyLabModes : IModeRegistry
    {
        public bool Has(string id) => id == "lobby" || id == "elevator" || id == "bridge" || id == "wbl";
        public ModeBase Create(string id, GameObject host) => id switch
        {
            "lobby" => host.AddComponent<LobbyMode>(),
            "wbl" => host.AddComponent<WbtnLabMode>(),
            _ => host.AddComponent<VoteTargetMode>(),
        };
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "lobby", "elevator", "bridge" };
    }

    /// <summary>world_buttons_lab.gd wbtn_basic, ported (the handler is the lab itself, tid "wbl").</summary>
    public sealed class WbtnLabMode : ModeBase, IButtonHandler
    {
        public readonly Dictionary<string, object> M = new Dictionary<string, object>();
        public readonly Dictionary<string, int> Presses = new Dictionary<string, int>();
        public bool Done, Pass;
        double _t, _prev, _held;
        int _pc;
        PlayerBody? _me;
        EntityBase? _crate;
        const string Id = "wbl";
        GameSession Gs => (GameSession)Game;
        WorldButtonsNode B => Gs.Buttons!;

        public override void Configure() { Title = "WBTN LAB"; SpawnCenter = new Vec3(1.95f, 1.3f, 0); }
        public override void BuildStatic()
        {
            var g = new GameObject("ground");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, -0.5f, 0);
            g.AddComponent<BoxCollider>().size = new Vector3(60, 1, 60);
        }
        public override bool IsOver() => false;

        string IButtonHandler.HandlerId => Id;
        void IButtonHandler.OnButton(int pid, string bid) { Presses[bid] = (Presses.TryGetValue(bid, out var n) ? n : 0) + 1; M["last_by"] = pid; }
        bool IButtonHandler.ButtonEnabled(int pid, string bid) => bid != "off";
        void IButtonHandler.ButtonRefused(int pid, string bid, string why) { }
        void IButtonHandler.OnHold(int pid, string bid, double dt) { if (bid == "hold") _held += dt; }
        bool IButtonHandler.ButtonLit(string bid) => true;
        string IButtonHandler.ButtonLabel(string bid) => "";
        string IButtonHandler.ButtonChip(string bid, bool lit) => "";
        LedText? IButtonHandler.LedTextFor(string lid) => null;

        bool At(double s) => _prev < s && _t >= s;
        static string K(string bid) => Id + "|" + bid;

        void Inp(int b, int pc = -1)
        {
            var f = new InputFrame { Held = (Buttons)b, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            if (pc >= 0)
            {
                f.PressCounters = pc;
                f.Human = true;
                f.Aim = Vec3.Normalize(new Vec3(0, -0.35f, -1));
            }
            Game.Inputs[1] = f;
        }

        void BuildBoard()
        {
            var o = _me!.Position;
            o.Y = 0;
            var board = new GameObject("board");
            board.transform.SetParent(transform, false);
            board.transform.position = (o + new Vec3(1.0f, 1.0f, -1.5f)).ToUnity();
            board.AddComponent<BoxCollider>().size = new Vector3(1.4f, 0.9f, 0.1f);
            float fz = o.Z - 1.45f;
            WorldButtonPose F(float x, float y) => WorldButtonPose.Face(new Vec3(o.X + x, y, fz), new Vec3(0, 0, 1), Vec3.UnitY);
            var h = (IButtonHandler)this;
            B.Add(h, "a", transform, F(0.5f, 1.2f), new ButtonOptions { Label = "PLAIN", Glyph = "A" });
            B.Add(h, "red", transform, F(0.85f, 1.2f), new ButtonOptions { Label = "RED BOARD", Glyph = "R", Team = 0 });
            B.Add(h, "cd", transform, F(1.2f, 1.2f), new ButtonOptions { Label = "COOLDOWN", Glyph = "C", Cooldown = 1.0 });
            B.Add(h, "off", transform, F(1.55f, 1.2f), new ButtonOptions { Label = "OFF", Glyph = "X" });
            B.Add(h, "hold", transform, F(0.5f, 0.8f), new ButtonOptions { Label = "PUMP", Glyph = "H", Hold = true });
            B.Add(h, "back", transform, WorldButtonPose.Face(new Vec3(o.X + 1.55f, 0.75f, o.Z - 1.56f), new Vec3(0, 0, -1), Vec3.UnitY), new ButtonOptions { Label = "BEHIND" });
            B.Add(h, "far", transform, WorldButtonPose.Face(o + new Vec3(7.0f, 1.0f, -1.0f), new Vec3(0, 0, 1), Vec3.UnitY), new ButtonOptions { Label = "FAR" });
            B.Led(h, "led", transform, F(1.2f, 0.8f), new LedOptions { Size = new Vec2(0.5f, 0.16f), Text = "--" });
            _crate = (EntityBase)Gs.SpawnAt("prop", o + new Vec3(0, 0.26f, -1.1f), Quat.Identity,
                new GdDict<string, object?> { ["size"] = 0.5, ["mass"] = 8.0, ["value"] = 40L });
        }

        void ResetCrate()
        {
            if (_crate == null) return;
            _crate.Position = new Vec3(0, 0.26f, -1.1f);
            _crate.Rotation = Quat.Identity;
            _crate.Velocity = Vec3.Zero;
            _crate.AngularVelocity = Vec3.Zero;
        }

        Dictionary<string, object> D(string k) => (Dictionary<string, object>)M[k];

        public override void ServerTick(double dt)
        {
            if (Done || !Game.PlayersByPeer.TryGetValue(1, out var ip))
                return;
            _me = (PlayerBody)ip;
            _prev = _t;
            _t += dt;
            var t = _t;
            if (At(0.3)) { Respawn(_me, new Vec3(0, 1.0f, 0)); Inp(0); }
            else if (At(0.5)) { BuildBoard(); Inp(0); }
            else if (At(0.8))
            {
                var body = _me.Position;
                var cam = body + new Vec3(0.6f, 2.6f, 6.0f);
                var ex = new List<Collider>(_me.GetComponents<Collider>());
                M["pick"] = new Dictionary<string, object>
                {
                    ["a"] = B.Pick(cam, B.PosOf(K("a")) - cam, body, ex), ["back"] = B.Pick(cam, B.PosOf(K("back")) - cam, body, ex),
                    ["far"] = B.Pick(cam, B.PosOf(K("far")) - cam, body, ex), ["none"] = B.Pick(cam, new Vec3(-3, 1, -2) - cam, body, ex),
                };
                var r = new Dictionary<string, object>();
                r["range"] = B.Press(1, Id, "far");
                r["sight"] = B.Press(1, Id, "back");
                Teams[1] = 1;
                r["team"] = B.Press(1, Id, "red");
                Teams[1] = 0;
                r["team_ok"] = B.Press(1, Id, "red");
                r["disabled"] = B.Press(1, Id, "off");
                r["unknown"] = B.Press(1, Id, "nope");
                r["cd1"] = B.Press(1, Id, "cd");
                r["cd2"] = B.Press(1, Id, "cd");
                M["refuse"] = r;
                B.SetLed(Id, "led", "$25");
                B.ClientLed(K("led"), "$25");   // (a host draws its own: bcast runs here too)
                Inp(0);
            }
            else if (At(1.05))
            {
                M["led"] = new Dictionary<string, object> { ["srv"] = B.LedShown(K("led")) };
                B.Flash(1, Id, "led", "NOPE", 0.3);
                D("led")["flash"] = B.LedShown(K("led"));
            }
            else if (At(1.5))
            {
                D("led")["after"] = B.LedShown(K("led"));
                int okN = 0;
                string last = "";
                for (int i = 0; i < 9; i++)
                {
                    last = B.Press(1, Id, "a");
                    okN += last == "" ? 1 : 0;
                }
                M["rate"] = new Dictionary<string, object> { ["ok"] = okN, ["last"] = last };
            }
            else if (At(2.2)) { D("refuse")["cd_after"] = B.Press(1, Id, "cd"); B.AimAt(1, K("a")); Inp(2); }
            else if (t > 2.2 && t < 2.7) Inp(2);
            else if (At(2.7))
            {
                M["mask"] = new Dictionary<string, object> { ["grabbed_on_button"] = _me.GrabTarget != null, ["hovering"] = B.Hovering(1) };
                B.AimAt(1, "");
                Inp(2);
            }
            else if (t > 2.7 && t < 3.0) Inp(2);
            else if (At(3.0)) { D("mask")["grabbed_after_aim_left"] = _me.GrabTarget != null; Inp(0); }
            else if (t > 3.0 && t < 3.2) Inp(0);
            else if (t >= 3.2 && t < 3.6) Inp(2);
            else if (At(3.6)) { D("mask")["control_grabbed"] = _me.GrabTarget != null && ReferenceEquals(_me.GrabTarget, _crate); Inp(0); }
            else if (t > 3.6 && t < 4.2) { Inp(0); if (_me.GrabTarget != null && t > 4.0) _me.Release(); }
            else if (At(4.2)) { Respawn(_me, new Vec3(0, 1.0f, 0)); ResetCrate(); _pc = 5; Inp(0, _pc); }
            else if (t > 4.2 && t < 4.5) Inp(0, _pc);
            else if (At(4.5)) { B.AimAt(1, K("a")); _pc += 1; Inp(2, _pc); }
            else if (t > 4.5 && t < 4.6) Inp(2, _pc);
            else if (t >= 4.6 && t < 4.8) Inp(0, _pc);
            else if (At(4.8)) { B.AimAt(1, ""); M["mask_pc"] = new Dictionary<string, object> { ["grabbed_on_button"] = _me.GrabTarget != null }; Inp(0, _pc); }
            else if (t > 4.8 && t < 5.2) Inp(0, _pc);
            else if (At(5.2)) { D("mask_pc")["phantom_grab"] = _me.GrabTarget != null; _pc += 1; Inp(2, _pc); }
            else if (t > 5.2 && t < 5.3) Inp(2, _pc);
            else if (t >= 5.3 && t < 5.6) Inp(0, _pc);
            else if (At(5.6)) { D("mask_pc")["control_grabbed"] = _me.GrabTarget != null; if (_me.GrabTarget != null) _me.Release(); Inp(0); }
            else if (At(5.8)) { Respawn(_me, new Vec3(0, 1.0f, 0)); B.AimAt(1, K("hold")); Inp(0); }
            else if (At(5.85)) { M["hold_press"] = B.Press(1, Id, "hold"); _held = 0.0; Inp(2); }
            else if (t > 5.85 && t < 6.85) Inp(2);
            else if (At(6.85)) { Inp(0); M["hold"] = new Dictionary<string, object> { ["held_s"] = Math.Round(_held, 2), ["pressed"] = Presses.TryGetValue("hold", out var hp) ? hp : 0 }; B.AimAt(1, ""); }
            else if (At(7.0))
            {
                D("hold")["after_release_s"] = Math.Round(_held, 2);
                var r = D("refuse");
                var pk = D("pick");
                var mk = D("mask");
                var mp = D("mask_pc");
                var hd = D("hold");
                var ld = D("led");
                var rt = D("rate");
                Pass = (string)pk["a"] == K("a") && (string)pk["back"] == "" && (string)pk["far"] == "" && (string)pk["none"] == ""
                    && (string)r["range"] == "range" && (string)r["sight"] == "sight" && (string)r["team"] == "team" && (string)r["team_ok"] == ""
                    && (string)r["disabled"] == "disabled" && (string)r["unknown"] == "unknown" && (string)r["cd1"] == "" && (string)r["cd2"] == "cooldown"
                    && (string)r["cd_after"] == "" && (int)rt["ok"] <= 8 && (string)rt["last"] == "rate"
                    && !(bool)mk["grabbed_on_button"] && (bool)mk["hovering"] && !(bool)mk["grabbed_after_aim_left"] && (bool)mk["control_grabbed"]
                    && !(bool)mp["grabbed_on_button"] && !(bool)mp["phantom_grab"] && (bool)mp["control_grabbed"]
                    && (double)hd["held_s"] > 0.85 && (double)hd["held_s"] < 1.1 && (double)hd["after_release_s"] == (double)hd["held_s"]
                    && (string)M["hold_press"] == "" && (int)hd["pressed"] == 1
                    && (string)ld["srv"] == "$25" && (string)ld["flash"] == "NOPE" && (string)ld["after"] == "$25";
                Done = true;
            }
        }
    }

    /// <summary>port/PHASE2.md 4.3 step 8: lobby.gd vote / vote_hoststart, world_buttons_lab.gd wbtn_basic.</summary>
    public class LobbyLabTests
    {
        static string Dump(object o)
        {
            if (o is Dictionary<string, object> d)
            {
                var parts = new List<string>();
                foreach (var kv in d)
                    parts.Add(kv.Key + ":" + Dump(kv.Value));
                return "{" + string.Join(",", parts) + "}";
            }
            return o is string s ? "\"" + s + "\"" : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture) ?? "null";
        }

        [SetUp]
        public void EveryGame() => LobbyMode.Everything = true;   // (the labs vote for games that needn't be finished)

        [TearDown]
        public void OnlyFinishedOnes() => LobbyMode.Everything = false;

        /// <summary>The owner, 2026-12-23: a game that isn't finished isn't available.</summary>
        [Test]
        public void OnlyFinishedGamesAreOffered()
        {
            LobbyMode.Everything = false;
            using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            var games = ((LobbyMode)srv.Session.Mode!).AllGames();
            CollectionAssert.AreEquivalent(SmuckoDome.Core.Yard.YardVote.Ready, games);
        }

        static IEnumerator VoteLab(ushort port, Action<GameSession, LobbyMode> drive, string want, string name)
        {
            LobbyMode.LastPlayed = "";
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new LobbyLabModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            var lobby = (LobbyMode)srv.Session.Mode!;
            int ticks = 0;
            while (srv.Session.ModeId == "lobby" && ticks < 40 * 60)
            {
                for (int i = 0; i < 60 && srv.Session.ModeId == "lobby"; i++, ticks++)
                {
                    drive(srv.Session, lobby);
                    srv.Session.Tick();
                }
                yield return null;
            }
            var res = lobby.LastResult;
            Debug.Log("PCLAB " + name + ": " + (res != null ? GdJson.Stringify(res) : "(no vote closed)") + " loaded=" + srv.Session.ModeId + " after_s=" + (ticks / 60.0).ToString("F2"));
            Assert.IsNotNull(res, "the vote closed");
            Assert.AreEqual(want, (string)res!["picked"]!, "picked");
            Assert.AreEqual(want, srv.Session.ModeId, "that mode loaded");
        }

        /// <summary>lobby.gd:203-205 --lab=vote: the host votes for the last game and expects it to load (Godot's last
        /// GAMES entry is TOWER WARS; here the last one this registry has: GAMES order puts BRIDGE after ELEVATOR).</summary>
        [UnityTest]
        public IEnumerator Vote() => VoteLab(LabPort.At(5), (gs, lobby) =>
        {
            if (!lobby.Votes.ContainsKey(1) && gs.PlayersByPeer.ContainsKey(1))
            {
                var games = lobby.AllGames();
                lobby.Cast(1, games[games.Count - 1]);
            }
        }, "bridge", "vote");

        /// <summary>lobby.gd:214-226 --lab=vote_hoststart: the host has BRIDGE selected, the AFK guest voted TUG (a tie
        /// that used to roll at random), the host's own vote never arrived: Start now must load BRIDGE.</summary>
        [UnityTest]
        public IEnumerator VoteHostStart()
        {
            bool started = false;
            return VoteLab(LabPort.At(6), (gs, lobby) =>
            {
                if (!gs.PlayersByPeer.ContainsKey(901) && gs.PlayersByPeer.ContainsKey(1))
                {
                    gs.SpawnAt("player", new Vec3(2, 1.5f, 0), Quat.Identity, new GdDict<string, object?> { ["peer"] = 901L, ["name"] = "AFK" });
                    ((GdDict<int, RosterEntry>)gs.Roster.Players)[901] = new RosterEntry { Name = "AFK" };
                }
                if (gs.PlayersByPeer.ContainsKey(901) && !started && lobby.Countdown < 0)
                {
                    lobby.Cast(901, "elevator");
                    lobby.StartNowBy(1, "bridge");
                    started = true;
                }
            }, "bridge", "vote_hoststart");
        }

        [UnityTest]
        public IEnumerator WbtnBasic()
        {
            using var srv = SessionPeer.Server(LabPort.At(7), dedicated: false, modes: new LobbyLabModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("wbl");
            var lab = (WbtnLabMode)srv.Session.Mode!;
            int ticks = 0;
            while (!lab.Done && ticks < 15 * 60)
            {
                for (int i = 0; i < 60 && !lab.Done; i++, ticks++)
                    srv.Session.Tick();
                yield return null;
            }
            var b = srv.Session.Buttons!;
            Debug.Log("PCLAB wbtn_basic: " + Dump(lab.M) + " stats=pressed " + b.Pressed + " masked " + b.Masked + " held " + b.Held);
            Assert.IsTrue(lab.Done, "finished");
            Assert.IsTrue(lab.Pass, "every wbtn_basic check (see the PCLAB line)");
        }
    }
}
