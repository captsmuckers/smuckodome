using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Camera;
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
    /// The lounge as a player uses it (2026-12-21, the owner couldn't work the jukebox or the cigars, and heard Godot's crashes on
    /// sitting: the older labs called the server's Enter / Press, so none of them noticed): the host's own player stands at
    /// ordinary places, the real camera rig looks from behind him, and a mouse and keyboard of the Input System click through the
    /// area's own client frame (CasinoArea.ClientFrame).
    ///   both jukeboxes, the humidor: from every place the crosshair on the machine picks it, and a left-click and then {use} each do
    ///   something at once (the song moves on, twice; a cigar is lit with nothing in the wallet, then stubbed out)
    ///   a bar stool, the booth, an armchair, a Back Room chair: a click sits, {jump} stands, and neither makes any sound
    /// </summary>
    public partial class CasinoLabTests
    {
        static readonly string[] SeatSounds = { "click", "clunk", "jump", "oof", "grab", "slap", "impact_light", "impact_heavy", "impact_soft" };

        internal static int Heard()
        {
            int n = 0;
            foreach (var kv in AudioSystem.Tally)
                if (Array.IndexOf(SeatSounds, kv.Key) >= 0 || kv.Key.StartsWith("impact", StringComparison.Ordinal))
                    n += kv.Value;
            return n;
        }

        [UnityTest]
        public IEnumerator LoungeClick()
        {
            var keepBg = InputSystem.settings.backgroundBehavior;
            var keepEd = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            var kb = InputSystem.AddDevice<Keyboard>();
            var sampler = new InputSampler { IgnoreFocus = true };
            CameraRig? rig = null;
            // (what, its middle in the room, the places to stand, off it)
            var things = new (string Key, Vec3 At, Vec3[] From)[]
            {
                ("@lounge|j1", LoungeTable.Juke2 + new Vec3(0.3f, 1.0f, 0), new[] { new Vec3(0.9f, 0, 0), new Vec3(1.1f, 0, -0.9f), new Vec3(1.7f, 0, -1.8f), new Vec3(2.6f, 0, -1.2f) }),
                ("@cigar|h0", new Vec3(CasinoRoom.LoungeX1 - 0.4f, 1.0f, CigarsTable.StandZ), new[] { new Vec3(-0.6f, 0, 0), new Vec3(-1.4f, 0, 0.3f), new Vec3(-1.6f, 0, -1.0f), new Vec3(-2.6f, 0, 0) }),
                ("@lounge|j0", LoungeTable.Juke + new Vec3(-0.3f, 1.0f, 0), new[] { new Vec3(-0.9f, 0, 0), new Vec3(-1.5f, 0, -1.2f), new Vec3(-2.6f, 0, 0) }),
            };
            int[] seats = { 2, 8, 12, 15 };
            int k = 0, spot = 0, ph = 0, seat = 0, was = 0;
            double t0 = 0.0;
            void Clicker(bool down) { InputSystem.QueueStateEvent(mouse, down ? new MouseState().WithButton(MouseButton.Left) : new MouseState()); InputSystem.Update(); }
            void Keys(params Key[] ks) { InputSystem.QueueStateEvent(kb, new KeyboardState(ks)); InputSystem.Update(); }
            try
            {
                yield return Run("lounge_click", 90, (lab, gs, y, me) =>
                {
                    var c = y.Casino;
                    if (c == null)
                        return;
                    var m = lab.M;
                    if (rig == null)
                    {
                        if (!lab.At(0.3))
                            return;
                        gs.Sampler = sampler;
                        rig = CameraRig.Create(gs, sampler.Controls);
                        gs.RigImpl = rig;
                        rig.ResetFor(y);
                        y.Area.GoIn(me);
                        c.WalletOf(1)!.Chips = 0;
                        c.WalletOf(1)!.Coins = 0;
                        t0 = lab.T;
                        return;
                    }
                    double since = lab.T - t0;
                    void Next() { ph++; t0 = lab.T; }
                    void Aim(Vec3 at)
                    {
                        // (the view turned until the crosshair is on it, as with a mouse: the camera swings round the head as it turns)
                        for (int i = 0; i < 12; i++)
                        {
                            var d = Vec3.Normalize(at - rig!.CamPosition);
                            rig.Yaw = Mathf.Atan2(-d.X, -d.Z);
                            rig.PitchDeg = Mathf.Asin(d.Y) * Mathf.Rad2Deg;
                            rig.Frame(1.0, false);
                        }
                    }
                    bool look = ph > 0;
                    Vec3 target = k < things.Length ? L.At(things[k].At) : seat < seats.Length ? L.At(LoungeTable.Seats()[seats[seat]].At) + Vec3.UnitY * 0.45f : default;
                    if (look)
                        Aim(target);
                    y.Area.ClientFrame(1.0 / 60.0);
                    if (k < things.Length)
                    {
                        var (key, _, from) = things[k];
                        string tag = key + "#" + spot;
                        int Done() => key == "@lounge|j1" ? c.Lounge.LoungeSongs : key == "@lounge|j0" ? c.Lounge.Songs : c.Cigars.Sold + c.Cigars.OutN;
                        if (ph == 0)
                        {
                            var foot = things[k].At + from[spot];
                            y.Respawn(me, L.At(new Vec3(foot.X, 1.0f, foot.Z)));
                            Next();
                        }
                        else if (ph == 1 && since > 0.6)
                        {
                            if (c.Btn.Hover != key)
                                m["fail_aim " + tag] = c.Btn.Hover + " at " + (me.Position - L.C);
                            if (c.Btn.HoverCard(false) != null)
                                m["fail_words " + tag] = c.Btn.HoverCard(false)!.Value.Chip;   // (no words over these: they glow)
                            was = Done();
                            Clicker(true);
                            Next();
                        }
                        else if (ph == 2 && since > 0.12)
                        {
                            Clicker(false);
                            if (Done() != was + 1)
                                m["fail_click " + tag] = (long)(Done() - was);
                            if (key == "@cigar|h0" && !(c.Cigars.H.Lit.Has(1) && c.Cigars.Views.ContainsKey(1) && c.Cigars.MyLeft() > 200.0))
                                m["fail_lit " + tag] = true;
                            Next();
                        }
                        else if (ph == 3 && since > 1.1)   // (again a second later: it counts)
                        {
                            Keys(Key.E);
                            Next();
                        }
                        else if (ph == 4 && since > 0.12)
                        {
                            Keys();
                            if (Done() != was + 2)
                                m["fail_use " + tag] = (long)(Done() - was);
                            if (key == "@cigar|h0" && (c.Cigars.H.Lit.Has(1) || c.Cigars.Views.ContainsKey(1)))
                                m["fail_out " + tag] = true;
                            if (key == "@lounge|j1" && AudioSystem.SongOf(LoungeTable.LoungeMusic) != c.Lounge.LoungeSong)
                                m["fail_song " + tag] = true;
                            if (key == "@lounge|j0" && AudioSystem.SongOf(LoungeTable.FloorMusic) != c.Lounge.CasinoSong)
                                m["fail_song " + tag] = true;
                            m["used"] = (m.TryGetValue("used", out var u) ? (long)u! : 0L) + 1;
                            Next();
                        }
                        else if (ph == 5 && since > 1.0)
                        {
                            ph = 0;
                            if (++spot >= from.Length)
                            {
                                spot = 0;
                                k++;
                            }
                        }
                        return;
                    }
                    if (seat < seats.Length)
                    {
                        int i = seats[seat];
                        if (ph == 0)
                        {
                            y.Respawn(me, c.Lounge.StandSpot(i)!.Value);
                            Next();
                        }
                        else if (ph == 1 && since > 1.0)
                        {
                            was = Heard();
                            Clicker(true);
                            Next();
                        }
                        else if (ph == 2 && since > 0.1)
                        {
                            Clicker(false);
                            Next();
                        }
                        else if (ph == 3 && since > 1.0)
                        {
                            if (SeatOf(c, 1) != "lounge," + i)
                                m["fail_sit" + i] = SeatOf(c, 1) + " hover " + c.Btn.Hover;
                            if (Heard() != was)
                                m["fail_sit_sound" + i] = (long)(Heard() - was);
                            Keys(Key.Space);
                            Next();
                        }
                        else if (ph == 4 && since > 0.1)
                        {
                            Keys();
                            Next();
                        }
                        else if (ph == 5 && since > 1.2)
                        {
                            if (SeatOf(c, 1) != "")
                                m["fail_stand" + i] = SeatOf(c, 1);
                            if (Heard() != was)
                                m["fail_stand_sound" + i] = (long)(Heard() - was);
                            m["sat"] = (m.TryGetValue("sat", out var u) ? (long)u! : 0L) + 1;
                            ph = 0;
                            seat++;
                        }
                        return;
                    }
                    bool fails = false;
                    foreach (var q in m.Keys)
                        fails |= q.StartsWith("fail", StringComparison.Ordinal);
                    m["songs"] = new List<object?> { (long)AudioSystem.PlaylistLength(LoungeTable.LoungeMusic), (long)AudioSystem.PlaylistLength(LoungeTable.FloorMusic) };
                    lab.Ok = !fails && (long)m["used"]! == 11 && (long)m["sat"]! == seats.Length && AudioSystem.PlaylistLength(LoungeTable.FloorMusic) > 1;
                    lab.Done = true;
                }, "port only: used 11 (places x machines), sat 4, no fail_*", prebuilt: true);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(kb);
                InputSystem.settings.backgroundBehavior = keepBg;
                InputSystem.settings.editorInputBehaviorInPlayMode = keepEd;
                sampler.Dispose();
                if (rig != null)
                    UnityEngine.Object.Destroy(rig.gameObject);
                AudioSystem.SetSong(LoungeTable.LoungeMusic, 0);
                AudioSystem.SetSong(LoungeTable.FloorMusic, 0);
            }
        }
    }
}
