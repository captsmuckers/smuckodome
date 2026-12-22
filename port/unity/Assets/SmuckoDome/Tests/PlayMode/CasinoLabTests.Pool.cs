using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The lounge's games as a player plays them (2026-12-22): a mouse and a keyboard of the Input System, the real camera rig, from
    /// ordinary standing places (as LoungeClick). A script of steps, one after the other.
    /// </summary>
    public partial class CasinoLabTests
    {
        /// <summary>A player's hands and eyes for the script: what a step may use.</summary>
        sealed class Hand
        {
            public Mouse Mouse = null!;
            public Keyboard Kb = null!;
            public CameraRig Rig = null!;
            public Lab Lab = null!;
            public GameSession Gs = null!;
            public LobbyMode Y = null!;
            public PlayerBody Me = null!;
            public Casino C => Y.Casino!;
            public bool L, R;
            public Vector2 Move;
            public Key[] Keys = Array.Empty<Key>();
            public void Fail(string what, object? v = null) => Lab.M["fail_" + what] = v == null ? true : v is string ? v : v.ToString();
            public void Check(string what, bool ok, object? v = null) { if (!ok) Fail(what, v); }
            public void Look(Vec3 at)
            {
                for (int i = 0; i < 12; i++)
                {
                    var d = Vec3.Normalize(at - Rig.CamPosition);
                    Rig.Yaw = Mathf.Atan2(-d.X, -d.Z);
                    Rig.PitchDeg = Mathf.Asin(d.Y) * Mathf.Rad2Deg;
                    Rig.Frame(1.0, false);
                }
            }
        }

        /// <summary>Runs the script (each yield = one tick at 60 Hz) as the host's own player, down in the casino.</summary>
        static IEnumerator Played(string name, double maxSecs, Func<Hand, IEnumerator> script)
        {
            var keepBg = InputSystem.settings.backgroundBehavior;
            var keepEd = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var h = new Hand { Mouse = InputSystem.AddDevice<Mouse>(), Kb = InputSystem.AddDevice<Keyboard>() };
            var sampler = new InputSampler { IgnoreFocus = true };
            IEnumerator? run = null;
            var stack = new Stack<IEnumerator>();
            try
            {
                yield return Run(name, maxSecs, (lab, gs, y, me) =>
                {
                    if (y.Casino == null)
                        return;
                    if (run == null)
                    {
                        if (!lab.At(0.3))
                            return;
                        gs.Sampler = sampler;
                        h.Rig = CameraRig.Create(gs, sampler.Controls);
                        gs.RigImpl = h.Rig;
                        h.Rig.ResetFor(y);
                        y.Area.GoIn(me);
                        (h.Lab, h.Gs, h.Y, h.Me) = (lab, gs, y, me);
                        run = script(h);
                        stack.Push(run);
                        return;
                    }
                    h.Me = me;
                    while (stack.Count > 0)
                    {
                        if (!stack.Peek().MoveNext())
                        {
                            stack.Pop();
                            continue;
                        }
                        if (stack.Peek().Current is IEnumerator deeper)
                        {
                            stack.Push(deeper);
                            continue;
                        }
                        break;
                    }
                    var ms = new MouseState { delta = h.Move };
                    if (h.L) ms = ms.WithButton(MouseButton.Left);
                    if (h.R) ms = ms.WithButton(MouseButton.Right);
                    h.Move = Vector2.zero;
                    InputSystem.QueueStateEvent(h.Mouse, ms);
                    InputSystem.QueueStateEvent(h.Kb, new KeyboardState(h.Keys));
                    InputSystem.Update();
                    h.Rig.Frame(1.0 / 60.0, false);
                    y.Area.ClientFrame(1.0 / 60.0);
                    if (stack.Count > 0)
                        return;
                    bool fails = false;
                    foreach (var q in lab.M.Keys)
                        fails |= q.StartsWith("fail", StringComparison.Ordinal);
                    lab.Ok = !fails;
                    lab.Done = true;
                }, "port only: no fail_*", prebuilt: true);
            }
            finally
            {
                InputSystem.RemoveDevice(h.Mouse);
                InputSystem.RemoveDevice(h.Kb);
                InputSystem.settings.backgroundBehavior = keepBg;
                InputSystem.settings.editorInputBehaviorInPlayMode = keepEd;
                sampler.Dispose();
                if (h.Rig != null)
                    UnityEngine.Object.Destroy(h.Rig.gameObject);
            }
        }

        static IEnumerator Secs(double s)
        {
            for (int i = 0; i < Math.Max(1, (int)Math.Round(s * 60)); i++)
                yield return null;
        }

        static IEnumerator Until(Hand h, Func<bool> c, double most, string what)
        {
            for (int i = 0; i < most * 60; i++)
            {
                if (c())
                    yield break;
                yield return null;
            }
            h.Fail("never " + what);
        }

        static IEnumerator Click(Hand h)
        {
            h.L = true;
            yield return Secs(0.06);
            h.L = false;
            yield return Secs(0.06);
        }

        static IEnumerator Press(Hand h, Key k)
        {
            h.Keys = new[] { k };
            yield return Secs(0.06);
            h.Keys = Array.Empty<Key>();
            yield return Secs(0.06);
        }

        /// <summary>The mouse moved by so much over s seconds.</summary>
        static IEnumerator Slide(Hand h, float dx, float dy, double s)
        {
            int n = Math.Max(1, (int)Math.Round(s * 60));
            for (int i = 0; i < n; i++)
            {
                h.Move = new Vector2(dx / n, dy / n);
                yield return null;
            }
        }

        /// <summary>Stand there, crosshair on that, click.</summary>
        static IEnumerator ClickOn(Hand h, Vec3 stand, Vec3 at, string hover)
        {
            h.Y.Respawn(h.Me, L.At(stand));
            yield return Secs(0.7);
            h.Look(L.At(at));
            yield return Secs(0.05);
            h.Check("aim " + hover + stand, h.C.Btn.Hover == hover, h.C.Btn.Hover);
            h.Check("words " + hover, h.C.Btn.HoverCard(false) == null);
            yield return Click(h);
        }

        /// <summary>A cap on my slate, by the crosshair.</summary>
        static IEnumerator PressCap(Hand h, string tid, string bid)
        {
            string key = CasinoButtons.Key(tid, bid);
            h.C.Btn.LabResetRate(1);
            h.Look(h.C.Btn.PosOf(key));
            yield return Secs(0.05);
            h.Check("cap " + bid, h.C.Btn.Hover == key, h.C.Btn.Hover);
            h.Check("no words over " + bid, h.C.Btn.HoverCard(false) == null);
            yield return Click(h);
        }

        /// <summary>Half a second of a quiet tone, 24 kHz, as a line's file.</summary>
        static byte[] Beep()
        {
            var ms = new System.IO.MemoryStream();
            var w = new System.IO.BinaryWriter(ms);
            int n = 12000;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++)
                w.Write((short)(Math.Sin(i * 0.06) * 3000));
            return ms.ToArray();
        }

        [UnityTest]
        public IEnumerator PoolAlone() => Played("pool_alone", 120, PoolAloneScript);

        static IEnumerator PoolAloneScript(Hand h)
        {
            var p = h.C.Pool;
            p.LabSeed(5);
            h.C.WalletOf(1)!.Chips = 100;
            // from every side of the table the crosshair takes it, and it's one place or the other
            foreach (var from in new[] { new Vec3(16.7f, 1, 6.0f), new Vec3(18.2f, 1, 4.4f), new Vec3(20.1f, 1, 7.2f), new Vec3(18.6f, 1, 8.6f), new Vec3(16.6f, 1, 7.6f) })
            {
                h.Y.Respawn(h.Me, L.At(from));
                yield return Secs(0.7);
                h.Look(L.At(CasinoRoom.PoolAt + new Vec3((from.X < 18.4f ? -1 : 1) * 0.25f, 0.8f, 0)));
                yield return Secs(0.05);
                h.Check("aim " + from, h.C.Btn.Hover == "@pool|a1" || h.C.Btn.Hover == "@pool|b1", h.C.Btn.Hover);
                yield return Click(h);
                yield return Secs(0.4);
                h.Check("place " + from, p.Mine >= 0 && h.C.CamBy == "pool", p.Mine + " " + h.C.CamBy);
                yield return Press(h, Key.Space);
                yield return Secs(0.3);
                h.Check("leave " + from, p.Mine < 0 && h.C.CamBy == "" && !h.Me.Freeze && h.C.Btn.At == null, p.Mine + " " + h.C.CamBy + " " + h.Me.Freeze);
            }
            yield return ClickOn(h, new Vec3(16.7f, 1, 5.9f), CasinoRoom.PoolAt + new Vec3(-0.25f, 0.8f, -0.3f), "@pool|a1");
            yield return Secs(1.2);
            h.Check("mine", p.Mine == 0 && p.V.Stage == DuelStage.Setup);
            yield return PressCap(h, "pool", "a1.go");
            yield return Until(h, () => p.V.Stage == DuelStage.Practice && p.Seen, 1, "practising");
            h.Check("free", h.C.WalletOf(1)!.Chips == 100);
            h.Check("placing", p.Placing && p.MyShot);
            yield return Secs(1.0);
            yield return Slide(h, 60, 0, 0.3);
            h.Check("ball moved right", p.C.Sim.X[0] > 0.03, p.C.Sim.X[0]);
            yield return Slide(h, 0, 900, 0.3);
            h.Check("in the kitchen", p.C.Sim.Y[0] <= PoolTableShape.Head + 1e-6, p.C.Sim.Y[0]);
            yield return Click(h);
            yield return Secs(1.0);
            h.Check("put down", !p.Placing);
            // a little left, back at the rack
            var a0 = p.AimDir;
            yield return Slide(h, -30, 0, 0.2);
            h.Check("aim turns", Math.Abs(p.AimDir.X - a0.X) > 0.02 && p.AimDir.X < a0.X, p.AimDir);
            // drawn and let go: no shot
            h.L = true;
            yield return Slide(h, 0, -200, 0.4);
            h.Check("drawn", p.Pull > 0.6, p.Pull);
            h.L = false;
            yield return Secs(0.6);
            h.Check("let go", p.ShotsTaken == 0 && p.Pull < 0.01, p.ShotsTaken + " " + p.Pull);
            // drawn and eased back in slowly: no shot either
            h.L = true;
            yield return Slide(h, 0, -120, 0.4);
            yield return Slide(h, 0, 100, 2.5);
            h.Check("eased", p.ShotsTaken == 0, p.ShotsTaken);
            h.L = false;
            yield return Secs(0.5);
            // the shooter stands behind the cue ball, outside the rail, out of anybody's hands
            var stance = PoolTable.Stance(p.C.Sim.X[0], p.C.Sim.Y[0], p.AimDir.X, p.AimDir.Y).Foot;
            h.Check("stands there", Vec3.Distance(new Vec3(h.Me.Position.X, stance.Y, h.Me.Position.Z), stance) < 0.4f, h.Me.Position - L.C);
            h.Check("my head out of my eyes", h.Me.GetComponent<PlayPose>() is PlayPose pp0 && pp0.Headless);
            var card = h.C.TabCard();
            h.Check("tab card", card != null && card.Id == "casino:pool" && card.How.Count == 4, card?.Id);
            h.Check("guarded", h.C.Fair.IsGuarded(1) && h.Me.Freeze);
            // the shot
            h.L = true;
            yield return Slide(h, 0, -260, 0.4);
            yield return Slide(h, 0, 260, 0.08);
            h.L = false;
            yield return Until(h, () => p.ShotsTaken == 1, 1, "struck");
            yield return Until(h, () => !p.Rolling && !p.Playing, 25, "still");
            h.Check("same", p.Wrong == 0 && p.Played == 1 && p.C.Sim.Hash() == p.Gm.Sim.Hash(), p.Wrong + " " + p.Played);
            int spread = 0;
            for (int i = 1; i < 16; i++)
                spread += !p.C.Sim.On[i] || p.C.Sim.Y[i] < PoolTableShape.Foot - 0.05 ? 1 : 0;
            h.Check("spread", spread >= 3, spread);
            // side on the tip, fine aim, another
            if (p.Placing)
                yield return Click(h);
            yield return Secs(0.8);
            h.R = true;
            yield return Slide(h, 120, 60, 0.3);
            h.R = false;
            h.Check("tip", p.Tip.Side > 0.15 && p.Tip.Up > 0.05, p.Tip);
            var a1 = p.AimDir;
            h.Keys = new[] { Key.LeftShift };
            yield return Slide(h, 60, 0, 0.3);
            h.Keys = Array.Empty<Key>();
            double turned = Math.Abs(p.AimDir.X * a1.Y - p.AimDir.Y * a1.X);
            h.Check("fine", turned > 0.002 && turned < 0.03, turned);
            h.L = true;
            yield return Slide(h, 0, -120, 0.3);
            yield return Slide(h, 0, 160, 0.06);
            h.L = false;
            yield return Until(h, () => p.ShotsTaken == 2, 1, "struck twice");
            yield return Until(h, () => !p.Rolling && !p.Playing, 25, "still again");
            h.Check("same again", p.Wrong == 0 && p.C.Sim.Hash() == p.Gm.Sim.Hash());
            // a ball lying right behind the white: the cue goes over it, not through it
            if (p.Placing)
                yield return Click(h);
            yield return Secs(0.5);
            double bx = p.C.Sim.X[0] - p.AimDir.X * 0.14, by = p.C.Sim.Y[0] - p.AimDir.Y * 0.14;
            p.C.Sim.Put(14, bx, by);
            yield return Secs(0.8);
            var over = PoolTable.W(bx, by, PoolTableShape.R);
            var axis = (p.CueTip - p.CueButt).normalized;
            var toBall = new Vector3(over.X, over.Y, -over.Z) - p.CueButt;
            float clear = Vector3.Cross(toBall, axis).magnitude;
            h.Check("cue not over my head", p.CueButt.y - p.CueTip.y < (p.CueButt - p.CueTip).magnitude * 0.29f, p.CueButt.y - p.CueTip.y);
            h.Check("cue over the ball", p.CueShown && clear > (float)PoolTableShape.R + 0.006f, clear);
            // LILITH: without recordings not a word (nor on the screen); with them, one remark, then she keeps still
            // (where her own recordings are installed, a shot above may have earned a word: that one's over first)
            yield return Until(h, () => h.C.Bar.Talk.OnLeft <= 0, 9, "her last word over");
            LoungeVoice.Dir = System.IO.Path.Combine(Application.temporaryCachePath, "no_such_lines");
            h.C.Voice.LabForget();
            int said = h.C.Bar.Talk.Said, before = h.C.Voice.Remarks;
            h.C.Voice.Tick(60);
            for (int i = 0; i < 20; i++)
                h.C.Voice.Offer(1, LoungeMoment.Scratch, false);
            h.Check("silent", h.C.Voice.Remarks == before && h.C.Bar.Talk.Said == said, h.C.Voice.Remarks);
            var c2 = new LoungeVoice(h.C);
            LoungeVoice.Dir = System.IO.Path.Combine(Application.temporaryCachePath, "lines_lab");
            System.IO.Directory.CreateDirectory(LoungeVoice.Dir);
            foreach (var l in LoungeLines.All)
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(LoungeVoice.Dir, l.File), Beep());
            c2.Tick(60);
            c2.Tick(60);
            yield return Until(h, () => c2.Free, 60, "she stands still");
            for (int i = 0; i < 20; i++)
                c2.Offer(1, LoungeMoment.Scratch, false);
            h.Check("one remark", c2.Remarks == 1 && h.C.Bar.Talk.Said == said + 1 && h.C.Bar.Talk.LastReply!.Say == c2.Last!.Text, c2.Remarks);
            yield return Secs(1.0);
            h.Check("heard", h.C.Bar.Talk.LastSay == c2.Last!.Text && h.C.Bar.Talk.LastFrames > 0, h.C.Bar.Talk.LastFrames);
            System.IO.Directory.Delete(LoungeVoice.Dir, true);
            LoungeVoice.Dir = System.IO.Path.Combine(Application.streamingAssetsPath, "lilith_lounge");
            yield return RemarkAndGlance(h, p, LoungeMoment.Scratch);
            // the cue down, the slate again, gone
            yield return Press(h, Key.C);
            yield return Until(h, () => p.V.Stage == DuelStage.Setup, 1, "the slate");
            yield return Press(h, Key.Space);
            yield return Secs(0.4);
            h.Check("my head back", !(h.Me.GetComponent<PlayPose>() is PlayPose pp1 && pp1.Headless));
            h.Check("gone", p.Mine < 0 && !h.Me.Freeze && !h.C.Fair.IsGuarded(1) && h.C.WalletOf(1)!.Chips == 100);
        }

        /// <summary>With her recordings there, the way the game has it: she says it, she looks at who it's for on every screen, and the table goes on (2026-12-22: the
        /// place couldn't be sent, and the first remark stopped the table for good; without recordings nobody saw it).</summary>
        static IEnumerator RemarkAndGlance(Hand h, DuelTable t, LoungeMoment m)
        {
            LoungeVoice.Dir = System.IO.Path.Combine(Application.temporaryCachePath, "lines_lab2");
            System.IO.Directory.CreateDirectory(LoungeVoice.Dir);
            foreach (var l in LoungeLines.All)
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(LoungeVoice.Dir, l.File), Beep());
            var v = h.C.Voice;
            v.LabForget();
            LoungeVoice.Looked = null;
            int was = v.Remarks, said = h.C.Bar.Talk.Said, wrote = h.C.Bar.Talk.Written;
            for (int i = 0; i < 60 * 20 && v.Remarks == was; i++)   // (she may be on her way to a glass)
            {
                yield return null;
                v.Tick(60);
                t.LabHer(1, m);
            }
            h.Check("a remark at " + t.Id, v.Remarks == was + 1, v.Remarks);
            h.Check("heard, not written", h.C.Bar.Talk.Said == said + 1 && h.C.Bar.Talk.Written == wrote, h.C.Bar.Talk.Written - wrote);
            yield return Secs(0.5);
            h.Check("she looks over", LoungeVoice.Looked is Vec3 q && Vec3.Distance(q, h.Me.Position + new Vec3(0, 0.66f, 0)) < 0.5f, LoungeVoice.Looked?.ToString());
            v.LabForget();
            System.IO.Directory.Delete(LoungeVoice.Dir, true);
            LoungeVoice.Dir = System.IO.Path.Combine(Application.streamingAssetsPath, "lilith_lounge");
        }

        [UnityTest]
        public IEnumerator DartsAlone() => Played("darts_alone", 180, DartsAloneScript);

        static IEnumerator DartsAloneScript(Hand h)
        {
            var d = h.C.Darts;
            d.LabSeed(3);
            float z = CasinoRoom.DartsAt.Z;
            foreach (var from in new[] { new Vec3(23.9f, 1, z - 0.2f), new Vec3(23.4f, 1, z + 0.9f), new Vec3(22.6f, 1, z), new Vec3(22.9f, 1, z - 0.4f) })
            {
                h.Y.Respawn(h.Me, L.At(from));
                yield return Secs(0.7);
                h.Look(L.At(new Vec3(CasinoRoom.LoungeX1 - 0.15f, 1.7f, z + 0.1f)));
                yield return Secs(0.05);
                h.Check("aim " + from, h.C.Btn.Hover == "@darts|a1" || h.C.Btn.Hover == "@darts|b1", h.C.Btn.Hover);
                yield return Click(h);
                yield return Secs(0.4);
                h.Check("place " + from, d.Mine >= 0 && h.C.CamBy == "darts", d.Mine + " " + h.C.CamBy);
                yield return Press(h, Key.Space);
                yield return Secs(0.3);
                h.Check("leave " + from, d.Mine < 0 && h.C.CamBy == "" && !h.Me.Freeze, d.Mine + " " + h.C.CamBy);
            }
            yield return ClickOn(h, new Vec3(23.6f, 1, z - 0.3f), new Vec3(CasinoRoom.LoungeX1 - 0.15f, 1.7f, z - 0.1f), "@darts|a1");
            yield return Secs(1.2);
            yield return PressCap(h, "darts", "a1.go");
            yield return Until(h, () => d.V.Stage == DuelStage.Practice && d.Seen, 1, "practicing");
            yield return Secs(0.1);
            h.Check("walking up to the line I'm not in my own way", d.MyThrow || h.C.SelfHidden);
            yield return Until(h, () => d.MyThrow, 4, "at the line, a dart up");
            h.Check("301", d.C.Left[0] == 301);
            h.Check("tab card", h.C.TabCard()?.Id == "casino:darts", h.C.TabCard()?.Id);
            // a dart let go at once: it's a throw, and a poor one
            // then three good ones at the 20, the breath held
            double off = 0;
            for (int k = 0; k < 6; k++)
            {
                yield return Until(h, () => d.MyThrow, 9, "dart " + k);
                yield return Secs(0.1);
                var want = DartBoard.Bed(20, 1);
                yield return Slide(h, (float)((want.X - d.AimAt.X) / 0.00045), (float)((want.Y - d.AimAt.Y) / 0.00045), 0.3);
                h.Check("aimed", Math.Abs(d.AimAt.Y - want.Y) < 0.004, d.AimAt);
                h.R = true;
                yield return Secs(0.25);
                h.L = true;
                yield return Secs(0.7);
                h.Check("drawn", d.Drawn > 0.95, d.Drawn);
                h.L = false;
                yield return Secs(0.1);
                h.R = false;
                int n = k + 1;
                yield return Until(h, () => d.ThrownN == n && d.LandedN == n, 2, "landed " + n);
                off += Math.Sqrt(Math.Pow(d.LastDart.X - want.X, 2) + Math.Pow(d.LastDart.Y - want.Y, 2)) / 6;
                yield return Secs(0.1);
                h.Check("chalked " + n, d.C.Left[0] == d.Gm.Left[0] && d.C.Thrown[0] == n, d.C.Left[0] + " " + d.Gm.Left[0]);
            }
            h.Lab.M["off_mm"] = off * 1000;
            h.Check("a steady hand", off < 0.03, off);
            h.Check("scored", d.C.Left[0] < 301 - 60, d.C.Left[0]);
            // drunk: the same hand goes all over (the bar's own number)
            h.C.Bar.Buzz[1] = 85;
            yield return Until(h, () => d.MyThrow && d.Buzz > 60, 9, "drunk at the line");
            double most = 0;
            for (int i = 0; i < 300; i++)
            {
                var (sx, sy) = DartHand.Sway(12345, i * 0.02, d.Buzz);
                most = Math.Max(most, Math.Sqrt(sx * sx + sy * sy));
            }
            h.Check("sways", most > 0.05, most);
            h.C.Bar.Buzz[1] = 0;
            yield return RemarkAndGlance(h, d, LoungeMoment.Bullseye);
            // the leg played out from 20
            d.Gm.Left[0] = d.Gm.TurnFrom = 20;
            for (int k = 0; k < 40 && d.V.Stage == DuelStage.Practice; k++)
            {
                yield return Until(h, () => d.MyThrow || d.V.Stage != DuelStage.Practice, 9, "another");
                if (!d.MyThrow)
                    break;
                yield return Secs(0.8);
                int left = d.Gm.Left[0];
                var (bx, by) = DartBoard.Bed(left <= 20 ? left : 20, 1);
                d.LabThrow(bx, by);
                yield return Secs(0.4);
            }
            yield return Until(h, () => d.V.Stage == DuelStage.Setup, 6, "out");
            h.Check("best kept", d.BestOf(1) > 6 && d.BestOf(1) == d.Gm.Thrown[0], d.BestOf(1));
            yield return Press(h, Key.Space);
            yield return Secs(0.4);
            h.Check("gone", d.Mine < 0 && !h.Me.Freeze);
        }
    }
}
