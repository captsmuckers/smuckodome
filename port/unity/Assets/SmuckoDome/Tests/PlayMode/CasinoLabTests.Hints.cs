using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// casino_hints (casino_lab.gd:2990-3081; the owner, 2026-11-29 and 2026-12-11: no floating how-to text, the screen
    /// shows no how-to lines). Godot scans every Label3D in the casino for how-to words, the NPCs' floating name tags and
    /// floating labels on the spin / roulette / craps / blackjack tables, and counts the tables' _hints. Unity has no 3D
    /// text yet (Build.Label is TODO-L2), so the same scan runs over every string the casino can put in front of you:
    /// any TextMesh under the casino, every machine button's name, every keypad LED's small line, every PLAY zone's chip
    /// and every table's prompt line; none may carry a how-to phrase.
    /// Then at Lilith's rail (the bar's PLAY zone outside a game; its click shows no chip): a SUDS mug on the counter right
    /// behind the rail's button (the port, 2026-12-20: the BELL, its one button now; drinks are ordered by talking to her).
    /// Aiming at the button picks "@bar|", shows no prompt at all, and {grab} goes to the button
    /// (the body's grab is masked, ~2) though the mug is still the body's grab pick; aiming at the mug picks nothing and
    /// {grab} goes back to the body (mask -1) with the mug its pick. Godot's prompt row there reads "[LMB] grab SUDS";
    /// Unity's prompt line has no grab chip (no how-to line on the screen), so the Unity check is the mask and the pick,
    /// and that the screen prompt (ClientUi's: the machine card, else the mode's prompt_for) never says "grab" on the
    /// button. LabPort +17 (as the other casino labs).
    /// </summary>
    public partial class CasinoLabTests
    {
        static readonly string[] HnHowto = { "aim at", "TYPE A BET, PICK", "TYPE A BET, THEN", "PRESS PLAY", "DEALER STANDS", "NO RAKE", "COME-OUT ROLL ONLY", "PRESS YOUR SNAIL", "{grab}", "(for the audience)" };
        static readonly string[] HnNpcs = { "AUNT DOT", "COUSIN DALE", "GRANDMA", "THE COUNTESS", "UNCLE RICK" };

        static bool HnIsHowto(string s)
        {
            string u = (s ?? "").ToUpperInvariant();
            foreach (var w in HnHowto)
                if (u.Contains(w.ToUpperInvariant()))
                    return true;
            return false;
        }

        /// <summary>The bottom prompt as ClientUi.UiTick builds it in the casino: a machine button / PLAY zone card, else the
        /// mode's prompt_for (a leading "=" dropped).</summary>
        static string HnScreenPrompt(Casino c, LobbyMode y, PlayerBody me)
        {
            var cc = c.Btn.HoverCard(false);
            if (cc != null)
                return cc.Value.Chip;
            string pf = y.PromptFor(me);
            return PromptText.FillPrompt(pf.StartsWith("=", StringComparison.Ordinal) ? pf.Substring(1) : pf, false);
        }

        static bool HnGrabPick(PlayerBody me, IEntity? mug) =>
            mug != null && mug.Valid && ((me.NetFlags >> 8) == mug.Eid || (me.GrabCand != null && me.GrabCand.Eid == mug.Eid));

        [UnityTest]
        public IEnumerator Hints() => Run("casino_hints", 6, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var B = c.Btn;
            B.LabDrive = true;
            var spot = BarTable.BellSpot();   // (the rail's one button: the bell)
            if (lab.At(0.3))
            {
                B.BuildZones();
                var howto = new List<object?>();
                var tags = new List<object?>();
                var floating = new GdDict<string, object?>();
                int texts = 0;
                foreach (var tm in c.Root.GetComponentsInChildren<TextMesh>(true))
                {
                    texts++;
                    if (HnIsHowto(tm.text))
                        howto.Add(tm.text);
                    if (Array.IndexOf(HnNpcs, tm.text) >= 0)
                        tags.Add(tm.text);
                }
                foreach (var tid in new[] { "spin", "roulette", "craps", "blackjack" })
                    if (c.Tables.TryGetValue(tid, out var t) && t.Root != null)
                    {
                        int n = t.Root.GetComponentsInChildren<TextMesh>(true).Length;
                        if (n > 0)
                            floating[tid] = (long)n;
                    }
                int strings = 0;
                foreach (var k in B.All.Keys())
                {
                    strings++;
                    if (HnIsHowto(B.All[k].Label))
                        howto.Add(k + ": " + B.All[k].Label);
                }
                foreach (var kp in B.Keypads.Values())
                {
                    strings++;
                    if (HnIsHowto(kp.LimText))
                        howto.Add(kp.KeyId + ": " + kp.LimText);
                }
                foreach (var pk in B.Places.Keys())
                {
                    B.Hover = "@" + pk;
                    var hc = B.HoverCard(false);
                    strings++;
                    if (hc != null && HnIsHowto(hc.Value.Name + " " + hc.Value.Chip))
                        howto.Add("@" + pk + ": " + hc.Value.Chip);
                }
                B.Hover = "";
                foreach (var t in c.Tables.Values())
                {
                    strings++;
                    string p = t.Prompt(me);
                    if (HnIsHowto(p))
                        howto.Add(t.Id + ": " + p);
                }
                m["texts_3d"] = (long)texts;
                m["strings"] = (long)strings;
                m["howto"] = howto;
                m["npc_tags"] = tags;
                m["floating"] = floating;
                m["_i"] = 0;
                m["_t"] = 0.0;
                return;
            }
            if (lab.T < 0.4)
                return;
            m["_t"] = (double)m["_t"]! + 1.0 / 60.0;
            double st = (double)m["_t"]!;
            int i = (int)m["_i"]!;
            // the rail button in front of the spot (Godot: the bar's button nearest spot + (1, 1, 0); the port's rail has only the bell)
            string key = "";
            double kd = 1e9;
            foreach (var k in B.All.Keys())
                if (B.All[k].Tid == BarTable.Tid)
                {
                    double d = Vec3.Distance(B.PosOf(k), spot + new Vec3(1.0f, 1.0f, 0));
                    if (d < kd)
                    {
                        kd = d;
                        key = k;
                    }
                }
            m["drink_key"] = key;
            var mug = m.TryGetValue("_mug", out var mo) ? mo as IEntity : null;
            Vec3 eye = me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
            void AimAt(Vec3 at)
            {
                var dir = at - eye;
                gs.Inputs[1] = new InputFrame { Aim = Vec3.Normalize(dir), CamOrigin = GdVec.Inf };
                B.LocalTick(me, eye, dir, false, false, false);
            }
            if (i == 0)
            {
                if (st < 0.02)
                {
                    y.Respawn(me, spot + new Vec3(0, 1.0f, 0));
                    var mp = L.At(new Vec3(BarTable.LaneX, CasinoRoom.BarH + 0.12f, 0));   // (on her lane, behind the bell: LILITH'S counter in the lounge)
                    var parts = new List<object?>
                    {
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.085, ["height"] = 0.2, ["color"] = new List<object?> { 1.0, 0.78, 0.25, 1.0 } },
                    };
                    // (LILITH'S counter: the bell stands at its south end, past the last drink's mark, so a drink is never right
                    // behind it; a drink stands beside it, its buyer on the last stool)
                    m["_mug"] = c.SpawnProp(new Vec3(mp.X, mp.Y, L.C.Z + CasinoRoom.BarZ1 - 0.5f), new GdDict<string, object?>
                    {
                        ["toy"] = "drink", ["name"] = "SUDS", ["parts"] = parts, ["mass"] = 0.6, ["friction"] = 0.12, ["bounce"] = 0.1, ["damp"] = 0.05, ["adamp"] = 1.0,
                    });   // (right behind its button: bar.gd _mug_data, the first drink)
                    return;
                }
                AimAt(B.PosOf(key));
                if (st > 0.8)
                {
                    m["hover_button"] = B.Hover;
                    m["card_on_button"] = B.HoverCard(false) == null ? "" : B.HoverCard(false)!.Value.Chip;
                    m["prompt_on_button"] = HnScreenPrompt(c, y, me);
                    m["mask_on_button"] = me.ButtonMask == ~2;
                    m["cand_on_button"] = HnGrabPick(me, mug);
                    m["_i"] = i + 1;
                    m["_t"] = 0.0;
                }
            }
            else if (i == 1)
            {
                if (mug != null && mug.Valid)
                    AimAt(mug.Position);
                if (st > 0.8)
                {
                    m["hover_mug"] = B.Hover;
                    m["prompt_on_mug"] = HnScreenPrompt(c, y, me);
                    m["mask_on_mug"] = me.ButtonMask == -1;
                    m["cand_on_mug"] = HnGrabPick(me, mug);
                    m["_i"] = i + 1;
                    m["_t"] = 0.0;
                }
            }
            else
            {
                bool textOk = ((List<object?>)m["howto"]!).Count == 0 && ((List<object?>)m["npc_tags"]!).Count == 0 && ((GdDict<string, object?>)m["floating"]!).Count == 0
                    && (long)m["strings"]! > 100;
                m["text_ok"] = textOk;
                bool chipOk = (string)m["hover_button"]! == "@bar|" && (string)m["card_on_button"]! == "" && !((string)m["prompt_on_button"]!).ToLowerInvariant().Contains("grab")
                    && (bool)m["mask_on_button"]! && (bool)m["cand_on_button"]!
                    && (string)m["hover_mug"]! == "" && (bool)m["mask_on_mug"]! && (bool)m["cand_on_mug"]! && !HnIsHowto((string)m["prompt_on_mug"]!);
                m["chip_ok"] = chipOk;
                lab.Ok = (string)m["drink_key"]! == "bar|bell" && textOk && chipOk;
                lab.Done = true;
            }
        }, "port: drink_key bar|bell (the rail's one button), table_hints 0, howto [], npc_tags [], floating {}, text_ok, hover_button @bar|, prompt_on_button \"\", cand_on_button, "
            + "hover_mug \"\", prompt_on_mug \"[LMB] grab SUDS\" (Unity: no grab chip on the screen; mask_on_mug -1 + cand_on_mug instead), chip_ok, ok", prebuilt: true);
    }
}
