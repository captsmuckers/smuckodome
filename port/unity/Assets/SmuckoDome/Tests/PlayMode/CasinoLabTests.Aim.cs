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
        /// A place without a camera of its own keeps the orbit camera, which always turns.</summary>
        [UnityTest]
        public IEnumerator PlayCamerasAim() => WingRun("casino_play_cameras_aim", 240, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var B = c.Btn;
            var plan = new List<WStep>();
            var bad = new List<string>();
            var cams = new List<string>();
            var none = new List<string>();
            foreach (var kv in B.PlayZones)
            {
                string pk = kv.Key, tid = pk.Substring(0, pk.IndexOf('|')), place = pk.Substring(pk.IndexOf('|') + 1);
                var keys = new List<string>();
                var face = Vec3.Zero;
                foreach (var e in B.All)
                    if (e.Value.Tid == tid && ButtonRules.PlaceOf(e.Value.Bid) == place && e.Value.Root != null)
                    {
                        keys.Add(e.Key);
                        face += e.Value.Root.transform.up.ToGd();
                    }
                face.Y = 0;
                if (keys.Count == 0 || face.Length() < 0.01f)
                {
                    none.Add(pk);
                    continue;
                }
                var spot = kv.Value + Vec3.Normalize(face) * 1.0f;
                spot.Y = L.C.Y + 1.0f;
                plan.Add(St("to " + pk, () =>
                {
                    WSetChips(c, 1, 1000);
                    y.Respawn(me, spot);
                    return true;
                }, 0.5));
                plan.Add(St("in " + pk, () =>
                {
                    B.AskEnter("@" + pk);
                    return true;
                }, 0.25));
                plan.Add(St("aim " + pk, () =>
                {
                    if (B.At?.Tid != tid || B.At?.Place != place)
                    {
                        none.Add(pk);   // (a seat, or a place that wants more than a click)
                        return true;
                    }
                    if (!(c.Tables[tid].FocusXf(me) is CasinoFocus f))
                    {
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
        }, m => m["bad"] as string == "" && Convert.ToInt32(m["n"]) >= 25, "");
    }
}
