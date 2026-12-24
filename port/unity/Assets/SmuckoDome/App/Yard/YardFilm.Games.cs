using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// The film's lines for the yard's games (the host's film only; TOY: basketball bowling pin beanbag can, #n the n-th of them from 0):
    /// <code>
    /// hold1 TOY#n                             in my hands
    /// lob TOY#n x,y,z,tx,ty,tz S              from there in an arc that is at t after S seconds (S 0: rolled along at 9 m/s), thrown by me
    /// burst PATH N EVERY [x,y,z,tx,ty,tz fov] N pictures PATH_00.png.., EVERY thirtieths of a second apart
    /// score                                   log what the rules counted
    /// </code>
    /// </summary>
    public sealed partial class YardFilm
    {
        PropBody? Toy(string name)
        {
            var a = name.Split('#');
            int n = a.Length > 1 ? int.Parse(a[1]) : 0;
            foreach (var e in new List<IEntity>(_s.Entities.Values()))
                if (e is PropBody b && b.Valid && b.Data.TryGetValue("toy", out var t) && t as string == a[0] && n-- == 0)
                    return b;
            return null;
        }

        IEnumerator Play(string[] p)
        {
            var yard = (LobbyMode)_s.Mode!;
            if (p[0] == "score")
            {
                var c = yard.Courts.R;
                var th = yard.Throws.R;
                Debug.Log($"YardFilm: score makes {c.Makes} | {yard.HoopBoard.Replace("\n", " / ")} | {yard.LaneBoard.Replace("\n", " / ")} | rolls {c.BowlLog.Count} | holes {th.Holes} on board {th.OnBoardN} | cans down {th.CansDown()}");
                yield break;
            }
            if (p[0] == "burst")
            {
                (Vector3, Quaternion, float)? pin = null;
                if (p.Length > 4)
                {
                    var a = Fs(p[4]);
                    var at = new Vec3(a[0], a[1], a[2]).ToUnity();
                    pin = (at, Quaternion.LookRotation(new Vec3(a[3], a[4], a[5]).ToUnity() - at, Vector3.up), p.Length > 5 ? F(p[5]) : 60f);
                }
                _pin = pin;
                _draw = true;
                int every = int.Parse(p[3]);
                for (int i = 0; i < int.Parse(p[2]); i++)
                {
                    for (int k = 0; k < every; k++)
                        yield return Step();
                    yield return new WaitForEndOfFrame();
                    Save(p[1] + "_" + i.ToString("00") + ".png");
                }
                _draw = false;
                _pin = null;
                Debug.Log("YardFilm: " + p[1]);
                yield break;
            }
            var b = Toy(p[1]);
            if (b == null || Me == null)
            {
                Debug.Log("YardFilm: no " + p[1]);
                yield break;
            }
            if (p[0] == "hold1")
            {
                b.Position = Me.Position + new Vec3(0, 0.35f, -0.8f);
                b.Velocity = Vec3.Zero;
                Me.DoGrab(b);
                Me.GrabLocal = Vec3.Zero;
                yield return Wait(0.6);
                yield break;
            }
            if (ReferenceEquals(Me.GrabTarget, b))
                Me.Release();
            var q = Fs(p[2]);
            float s = F(p[3]);
            Vec3 from = new Vec3(q[0], q[1], q[2]), d = new Vec3(q[3], q[4], q[5]) - from;
            b.Position = from;
            b.Rotation = System.Numerics.Quaternion.Identity;
            b.AngularVelocity = s > 0f ? new Vec3(3f, 0, 0) : new Vec3(-20f, 0, 0);
            b.Velocity = s > 0f ? (d / s + new Vec3(0, 0.5f * -Physics.gravity.y * s, 0)) * (1f + 0.07f * s) : Vec3.Normalize(d) * 9f;
            b.Meta["last_toucher"] = (long)Me.PeerId;
            string toy = p[1].Split('#')[0];
            if (toy == "basketball")
                yard.Courts.R.Shot[b.Eid] = Me.PeerId;
            else if (toy == "beanbag")
                yard.Throws.R.Thrown[b.Eid] = new Core.Yard.ThrowRules.Throw { By = Me.PeerId, T = 0.0, Cans = yard.Throws.R.CansDown() };
        }
    }
}
