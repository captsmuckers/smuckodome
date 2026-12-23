using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    public partial class CasinoLabTests
    {
        /// <summary>At every place of every table: I step up to it and in, as a player does, and from the camera the table then gives me
        /// the crosshair can reach every button of that place: the view turns (a fixed camera points at one spot for good), the button lies
        /// within how far it tips, and the ray from the camera finds it with nothing in the way. (2026-12-23: seven games gave a camera
        /// that couldn't be turned, so nobody could press anything there, and every other test pressed the buttons for the player.)
        /// A table without a camera of its own (the bar, the lounge's chairs) keeps the orbit camera, which always turns; at one that has
        /// one, every place has to let me in and give it.</summary>
        [UnityTest]
        public IEnumerator PlayCamerasAim() => WingRun("casino_play_cameras_aim", 240, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var B = c.Btn;
            var plan = new List<WStep>();
            var bad = new List<string>();
            var cams = new List<string>();
            var none = new List<string>();
            foreach (var kv in B.Places)
            {
                string pk = kv.Key, tid = pk.Substring(0, pk.IndexOf('|')), place = pk.Substring(pk.IndexOf('|') + 1);
                var keys = new List<string>();
                Vec3 face = Vec3.Zero, mid = Vec3.Zero;
                foreach (var k in kv.Value)
                    if (B.All.TryGetValue(k, out var e) && e.Root != null)
                    {
                        keys.Add(k);
                        face += e.Root.transform.up.ToGd();
                        mid += B.PosOf(k);
                    }
                face.Y = 0;
                if (keys.Count == 0 || face.Length() < 0.01f)
                {
                    none.Add(pk);
                    continue;
                }
                bool has = c.Tables[tid].GetType().GetMethod(nameof(CasinoTable.FocusXf))!.DeclaringType != typeof(CasinoTable);
                mid /= keys.Count;
                var to = Vec3.Normalize(face);
                var side = Vec3.Cross(to, Vec3.UnitY);
                // (where a player may stand to it: straight in front, nearer, further, to either side; the first that lets me in)
                var spots = new[] { to * 1.0f, to * 0.7f, to * 1.4f, to * 1.0f + side * 0.5f, to * 1.0f - side * 0.5f, to * 1.8f };
                string why = "";
                for (int i = 0; i < spots.Length; i++)
                {
                    var spot = mid + spots[i];
                    spot.Y = L.C.Y + 1.0f;
                    plan.Add(St("to " + pk, () =>
                    {
                        if (B.At?.Tid == tid && B.At?.Place == place)
                            return true;
                        WSetChips(c, 1, 1000);
                        y.Respawn(me, spot);
                        return true;
                    }, i == 0 ? 0.5 : 0.0));
                    plan.Add(St("in " + pk, () =>
                    {
                        if (B.At?.Tid == tid && B.At?.Place == place)
                            return true;
                        if (Vec3.Distance(me.Position, spot) > 1.2f && (double)m["_since"]! < 0.5)
                            return false;
                        c.Btn.LabResetRate(1);
                        why = B.Enter(1, tid, place);
                        return true;
                    }, i == 0 ? 0.25 : 0.05));
                }
                plan.Add(St("aim " + pk, () =>
                {
                    if (B.At?.Tid != tid || B.At?.Place != place)
                    {
                        if (has)
                            bad.Add(pk + " never let me in (" + why + ")");
                        else
                            none.Add(pk);
                        return true;
                    }
                    if (!(c.Tables[tid].FocusXf(me) is CasinoFocus f))
                    {
                        if (has)
                            bad.Add(pk + " gives no camera");
                        else
                            none.Add(pk);
                        return true;
                    }
                    cams.Add(pk);
                    foreach (var k in keys)
                    {
                        if (!B.All[k].Root.activeInHierarchy)
                            continue;
                        var d = Vec3.Normalize(B.PosOf(k) - f.Pos);
                        double off = Math.Acos(Math.Clamp(Vec3.Dot(d, f.Fw), -1f, 1f)) * 180.0 / Math.PI, tip = Math.Asin(d.Y) * 180.0 / Math.PI;
                        if (!f.Look && off > 1.0)
                            bad.Add(k + " fixed camera, " + off.ToString("0") + " deg off");
                        else if (tip < CameraMath.PitchMin || tip > CameraMath.PitchMax)
                            bad.Add(k + " tips " + tip.ToString("0"));
                        else
                        {
                            string got = B.PickNow(f.Pos, d, me.Position);
                            if (got != k)
                                bad.Add(k + " aims at [" + got + "]");
                        }
                    }
                    return true;
                }));
                plan.Add(St("out " + pk, () =>
                {
                    B.Release();
                    return true;
                }, 0.1));
            }
            plan.Add(St("all", () =>
            {
                m["bad"] = string.Join("; ", bad);
                m["cameras"] = string.Join(" ", cams);
                m["no_camera"] = string.Join(" ", none);
                m["n"] = cams.Count;
                return true;
            }));
            return plan;
        }, m => m["bad"] as string == "" && Convert.ToInt32(m["n"]) >= 40, "");
    }
}
