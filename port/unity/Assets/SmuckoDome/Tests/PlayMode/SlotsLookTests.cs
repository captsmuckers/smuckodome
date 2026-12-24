using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using UnityEngine;
using S = SmuckoDome.Core.Casino.SlotsRules;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What a slot machine shows is what the server rolled: for every reel and every stop the drum, turned as the view turns it, has that stop's symbol on
    /// the line, the right way up, and the neighbours of the strip above and below; and a whole spin ends there.</summary>
    public class SlotsLookTests
    {
        /// <summary>The symbol the player sees at angle `up` (degrees above the line), and whether it stands upright.</summary>
        static (int Sym, bool Upright) At(Mesh m, Quaternion q, float up)
        {
            var v = m.vertices;
            var uv = m.uv;
            var t = m.triangles;
            var want = new Vector3(Mathf.Cos(up * Mathf.Deg2Rad), Mathf.Sin(up * Mathf.Deg2Rad), 0f);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = q * v[t[i]], b = q * v[t[i + 1]], c = q * v[t[i + 2]];
                var mid = (a + b + c) / 3f;
                if (Vector2.Dot(new Vector2(mid.x, mid.y).normalized, want) < 0.99985f)
                    continue;
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), want), 0f, "it faces the player");
                var u = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
                // up on the drum is up in the picture, and the player's right (+z) its right
                float du = 0f, dv = 0f;
                for (int k = 0; k < 3; k++)
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 pk = q * v[t[i + k]], pj = q * v[t[i + j]];
                        if (Mathf.Abs(pk.y - pj.y) > 0.005f) dv = Mathf.Max(dv, 0f) + Mathf.Sign(pk.y - pj.y) * (uv[t[i + k]].y - uv[t[i + j]].y);
                        if (Mathf.Abs(pk.z - pj.z) > 0.005f) du += Mathf.Sign(pk.z - pj.z) * (uv[t[i + k]].x - uv[t[i + j]].x);
                    }
                for (int s = 0; s < S.Syms.Length; s++)
                    if (SlotsView.Cell(s).Contains(u))
                        return (s, du > 0f && dv > 0f);
            }
            return (-1, false);
        }

        [Test]
        public void EveryStopShowsItsSymbol()
        {
            for (int r = 0; r < 3; r++)
            {
                var m = SlotsView.Drum(r);
                for (int p = 0; p < S.N; p++)
                {
                    var q = SlotsView.Turned(p);
                    Assert.AreEqual((S.Sym(r, p), true), At(m, q, 0.5f), "reel " + r + " stop " + p);
                    Assert.AreEqual(S.Sym(r, p + 1), At(m, q, 18.5f).Sym, "above it the next one");
                    Assert.AreEqual(S.Sym(r, p - 1), At(m, q, -17.5f).Sym, "below it the one before");
                }
            }
        }

        [Test]
        public void ASpinEndsOnTheServersStops()
        {
            var rng = new System.Random(4);
            for (int n = 0; n < 60; n++)
            {
                var stops = new List<int> { rng.Next(S.N), rng.Next(S.N), rng.Next(S.N) };
                var a = new SlotsTable.Anim { Stops = S.Unpack(S.Pack(stops)), Names = S.NamesOf(stops), Old = new[] { rng.NextDouble() * 20, rng.NextDouble() * 20, rng.NextDouble() * 20 } };
                for (int r = 0; r < 3; r++)
                {
                    double end = S.StopAt(r, a.Names) + 0.7, was = SlotsTable.ReelP(a, r, 0.0);
                    Assert.AreEqual(S.Sym(r, stops[r]), At(SlotsView.Drum(r), SlotsView.Turned(SlotsTable.ReelP(a, r, end)), 0.5f).Sym);
                    for (double t = 1 / 120.0; t < end; t += 1 / 120.0)   // (no jump: 15 stops a second, and in the first 0.3 s up to a turn more to come out right, as ReelP has it: 1.24 a picture at 120)
                    {
                        double p = SlotsTable.ReelP(a, r, t);
                        Assert.Less(Math.Abs(SlotsView.Step(was, p)), t < 0.31 ? 1.25 : 0.2, "reel " + r + " at " + t);
                        was = p;
                    }
                }
            }
        }
    }
}
