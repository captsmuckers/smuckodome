// Phase 2 network core against the real GDScript (golden/snap, tools/port_export/snap.gd):
//   quat  -> port/core/Gd/GdQuat.cs (Godot Quaternion.normalized / slerp)
//   send  -> port/core/Net/SnapshotSender.cs (game.gd _send_snapshot / snap_refresh)
//   recv  -> port/core/Net/SnapshotReceiver.cs (game.gd _c_snap / _apply_jumps / _apply_ramps + the puppet follow)
//   zones -> port/core/Net/InterestZones.cs (casino_area.gd zone_of_entity / zone_of_peer)
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Net
{
    public class SnapshotTests
    {
        internal static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        internal static Quaternion Q(JsonElement e)
            => new Quaternion((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
        internal static float[] A(Vector3 v) => new[] { v.X, v.Y, v.Z };
        internal static float[] A(Quaternion q) => new[] { q.X, q.Y, q.Z, q.W };

        [Test]
        public void Quat() => Golden.Run("snap", "quat", item =>
        {
            if (item.In.Has("q"))
                return A(Q(item.In.Get("q")).NormalizedGd());
            return A(Q(item.In.Get("a")).SlerpGd(Q(item.In.Get("b")), item.In.Double("t")));
        }, Tol.Float32);

        [Test]
        public void Send() => Golden.Run("snap", "send", item =>
        {
            var s = new SnapshotSender();
            bool zoned = item.In.Bool("zoned");
            var frames = new List<object>();
            var ents = new List<SnapEntity>();
            foreach (var f in item.In.List("frames"))
            {
                if (f.Bool("refresh"))
                    s.Refresh();
                ents.Clear();
                foreach (var e in f.List("ents"))
                    ents.Add(new SnapEntity(e[0].GetInt32(), e[1].GetBoolean(), V3(e[2]), Q(e[3]), e[4].GetInt32(), e[5].GetString()!));
                var chunks = new List<object>();
                s.Send(ents, zoned, c =>
                {
                    var ids = new List<int>();
                    var fl = new List<float>();
                    var flags = new List<int>();
                    foreach (var r in c.Rows)
                    {
                        ids.Add(r.Eid);
                        fl.AddRange(new[] { r.Position.X, r.Position.Y, r.Position.Z, r.Rotation.X, r.Rotation.Y, r.Rotation.Z, r.Rotation.W });
                        flags.Add(r.Flags);
                    }
                    chunks.Add(new object[] { c.Zone, ids, fl, flags });
                    s.Recycle(c);
                });
                frames.Add(chunks);
            }
            return new { chunks = frames, kept = s.Remembered() };
        }, Tol.Exact);

        sealed class Pup : IPuppet
        {
            public bool IsPuppet { get; set; } = true;
            public Vector3 Position { get; set; }
            public Quaternion Rotation { get; set; }
            public Vector3 TgtPos { get; set; }
            public Quaternion TgtRot { get; set; }
            public int NetFlags { get; set; }
            public double Rate;
            public int Resets;
            public void ResetInterpolation() => Resets++;
        }

        [Test]
        public void Recv() => Golden.Run("snap", "recv", item =>
        {
            var ents = new Dictionary<int, Pup>();
            var ids = new List<int>();
            int id = 1;
            foreach (var p in item.In.List("init"))
            {
                var q = Q(p[1]);
                ents[id] = new Pup { Position = V3(p[0]), Rotation = q, TgtPos = V3(p[0]), TgtRot = q, Rate = p[2].GetDouble(), IsPuppet = p[3].GetBoolean() };
                ids.Add(id);
                id++;
            }
            var rx = new SnapshotReceiver(eid => ents.TryGetValue(eid, out var n) ? n : null);
            var outs = new List<object>();
            var rows = new List<SnapRow>();
            foreach (var op in item.In.List("ops"))
            {
                string kind = op.Str(0);
                if (kind == "snap")
                {
                    var rid = op[1];
                    var f = op[2];
                    var fl = op[3];
                    for (int i = 0; i < rid.GetArrayLength(); i++)
                    {
                        int o = i * 7;
                        var row = new SnapRow(rid[i].GetInt32(),
                            new Vector3((float)f[o].GetDouble(), (float)f[o + 1].GetDouble(), (float)f[o + 2].GetDouble()),
                            new Quaternion((float)f[o + 3].GetDouble(), (float)f[o + 4].GetDouble(), (float)f[o + 5].GetDouble(), (float)f[o + 6].GetDouble()),
                            fl[i].GetInt32());
                        if (ents.TryGetValue(row.Eid, out var n))
                            rx.ApplyRow(n, row);
                    }
                }
                else if (kind == "tick")
                {
                    double dt = op.Double(1);
                    rx.TickBegin(dt);
                    foreach (int e in ids)
                        if (ents.TryGetValue(e, out var n) && n.IsPuppet)
                            SnapshotReceiver.Follow(n, n.Rate, dt);
                }
                else
                {
                    ents.Remove(op.Int(1));
                }
                var pup = new List<object?>();
                foreach (int e in ids)
                {
                    if (!ents.TryGetValue(e, out var n))
                    {
                        pup.Add(null);
                        continue;
                    }
                    pup.Add(new object[] { A(n.Position), A(n.Rotation.NormalizedGd().Canonical()), A(n.TgtPos), A(n.TgtRot.Canonical()), n.NetFlags });
                }
                var ramps = new List<object>();
                foreach (int r in rx.RampIds())
                    ramps.Add(new object[] { r, rx.RampOf(r).K });
                outs.Add(new { pup, ramps, jumps = rx.JumpIds() });
            }
            return outs;
        }, Tol.Float32);

        [Test]
        public void Zones() => Golden.Run("snap", "zones", item =>
        {
            var inside = new HashSet<int>(item.In.IntList("inside"));
            var bodies = new HashSet<int>(item.In.IntList("bodies"));
            int kind = item.In.Int("kind");
            string? meta = kind == 1 ? item.In.Str("meta") : null;
            string? dz = kind == 2 ? item.In.Str("dzone") : null;
            string ze = InterestZones.ZoneOfEntity(kind == 0, item.In.Int("peer"), meta, dz, inside);
            int ask = item.In.Int("ask");
            string zp = InterestZones.ZoneOfPeer(ask, bodies.Contains(ask), inside);
            return new { entity = ze, peer = zp };
        }, Tol.Exact);

        // ---- new code (no GDScript source): the wire format, the per-entity tick, recipients

        [Test]
        public void CodecRoundTripAndLayout()
        {
            var rows = new List<SnapRow>
            {
                new SnapRow(7, new Vector3(1, 2, 3), new Quaternion(0, 0, 0, 1), 0x1234),
                new SnapRow(-1, new Vector3(-0.5f, 1e6f, float.Epsilon), new Quaternion(0.5f, -0.5f, 0.5f, -0.5f), -2),
            };
            var buf = new byte[SnapshotCodec.Size(rows.Count)];
            int n = SnapshotCodec.Encode(0xA1B2C3D4u, rows, buf);
            Assert.AreEqual(5 + 2 * 36, n);
            Assert.AreEqual(new byte[] { 0xD4, 0xC3, 0xB2, 0xA1, 2, 7, 0, 0, 0, 0, 0, 0x80, 0x3F }, buf[..13]);
            Assert.AreEqual(new byte[] { 0x34, 0x12, 0, 0 }, buf[37..41]);
            var back = new List<SnapRow>();
            uint tick = SnapshotCodec.Decode(buf, back);
            Assert.AreEqual(0xA1B2C3D4u, tick);
            Assert.AreEqual(rows, back);
            Assert.Throws<System.ArgumentException>(() => SnapshotCodec.Decode(buf[..(n - 1)], back));
            Assert.Throws<System.ArgumentException>(() => SnapshotCodec.Decode(buf[..3], back));
            Assert.AreEqual(32, SnapshotCodec.RowsFor(1392));   // game.gd:712: 32 rows fit the old ENet budget
            Assert.AreEqual(1, SnapshotCodec.RowsFor(10));
            Assert.AreEqual(26, SnapshotCodec.RowsFor(946));
        }

        [Test]
        public void StaleRowsAreDroppedPerEntity()
        {
            var a = new Pup { Position = Vector3.Zero, TgtRot = GdQuat.Identity, Rotation = GdQuat.Identity };
            var b = new Pup { Position = Vector3.Zero, TgtRot = GdQuat.Identity, Rotation = GdQuat.Identity };
            var ents = new Dictionary<int, Pup> { [1] = a, [2] = b };
            var rx = new SnapshotReceiver(e => ents.TryGetValue(e, out var n) ? n : null);
            rx.Apply(10, new[] { new SnapRow(1, new Vector3(1, 0, 0), GdQuat.Identity, 1) });
            rx.Apply(9, new[] { new SnapRow(1, new Vector3(2, 0, 0), GdQuat.Identity, 2), new SnapRow(2, new Vector3(3, 0, 0), GdQuat.Identity, 3) });
            Assert.AreEqual(1, a.NetFlags, "tick 9 arrived after tick 10: entity 1 keeps tick 10's row");
            Assert.AreEqual(3, b.NetFlags, "entity 2 had nothing newer: tick 9 lands");
            rx.Apply(10, new[] { new SnapRow(1, new Vector3(5, 0, 0), GdQuat.Identity, 5) });
            Assert.AreEqual(1, a.NetFlags, "a duplicate tick is dropped");
            rx.Apply(11, new[] { new SnapRow(1, new Vector3(20, 0, 0), GdQuat.Identity, 6) });
            Assert.AreEqual(6, a.NetFlags);
            CollectionAssert.AreEqual(new[] { 1 }, rx.JumpIds(), "20 m away: a teleport (game.gd:789)");
            rx.TickBegin(1.0 / 60.0);
            Assert.AreEqual(new Vector3(20, 0, 0), a.Position);
            Assert.AreEqual(1, a.Resets);
            // Unknown entities are skipped and their tick is not remembered.
            rx.Apply(50, new[] { new SnapRow(3, Vector3.One, GdQuat.Identity, 1) });
            ents[3] = new Pup { Rotation = GdQuat.Identity, TgtRot = GdQuat.Identity };
            rx.Apply(12, new[] { new SnapRow(3, Vector3.One, GdQuat.Identity, 9) });
            Assert.AreEqual(9, ents[3].NetFlags);
        }

        [Test]
        public void TickWrapStaysFresh()
        {
            var rx = new SnapshotReceiver(e => null);
            Assert.IsTrue(rx.Fresh(1, uint.MaxValue - 1));
            Assert.IsTrue(rx.Fresh(1, uint.MaxValue));
            Assert.IsTrue(rx.Fresh(1, 0u), "wraps forward");
            Assert.IsFalse(rx.Fresh(1, uint.MaxValue));
        }

        [Test]
        public void Recipients()
        {
            var aud = new List<int> { 1, 5, 6, 7, 8 };
            var zone = new Dictionary<int, string> { [5] = "yard", [6] = "casino", [7] = "", [8] = "yard" };
            var into = new List<int>();
            InterestZones.Recipients("yard", aud, p => p != 8, p => zone[p], into);
            CollectionAssert.AreEqual(new[] { 5, 7 }, into, "peer 1 never, 8 not connected, 6 elsewhere, 7 a spectator");
            InterestZones.Recipients("", aud, p => true, p => zone[p], into);
            CollectionAssert.AreEqual(new[] { 5, 6, 7, 8 }, into);
        }

        [Test]
        public void SenderPoolsChunks()
        {
            var s = new SnapshotSender();
            var ents = new List<SnapEntity>();
            for (int i = 1; i <= 70; i++)
                ents.Add(new SnapEntity(i, true, new Vector3(i, 0, 0), GdQuat.Identity, 0));
            var sizes = new List<int>();
            var seen = new HashSet<SnapChunk>();
            for (int t = 0; t < 3; t++)
            {
                for (int i = 0; i < ents.Count; i++)
                {
                    var e = ents[i];
                    e.Position.Y += 1;
                    ents[i] = e;
                }
                s.Send(ents, false, c => { sizes.Add(c.Rows.Count); seen.Add(c); s.Recycle(c); });
            }
            CollectionAssert.AreEqual(new[] { 32, 32, 6, 32, 32, 6, 32, 32, 6 }, sizes);
            Assert.LessOrEqual(seen.Count, 4, "chunks are reused, not allocated every tick");
        }

        [Test]
        public void SenderChunkSizeFromMtu()
        {
            var s = new SnapshotSender();
            var ents = new List<SnapEntity>();
            for (int i = 1; i <= 12; i++)
                ents.Add(new SnapEntity(i, true, new Vector3(i, 0, 0), GdQuat.Identity, 0));
            var sizes = new List<int>();
            s.Send(ents, false, c => { sizes.Add(c.Rows.Count); s.Recycle(c); }, chunk: 5);
            CollectionAssert.AreEqual(new[] { 5, 5, 2 }, sizes);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => s.Send(ents, false, c => { }, chunk: 33));
        }

        [Test]
        public void TickInterpDrawsBetweenTicksAndGuardsTeleports()
        {
            // game.gd:875: 1.5 m + 80 m/s x dt
            Assert.AreEqual(1.5 + 80.0 / 60.0, TickInterp.GuardLimit(1.0 / 60.0), 1e-12);
            var t = new TickInterp();
            Assert.IsTrue(t.Push(Vector3.Zero, GdQuat.Identity, 1.0 / 60.0), "the first pose is placed, not slid to");
            Assert.IsFalse(t.Push(new Vector3(0.1f, 0, 0), GdQuat.Identity, 1.0 / 60.0));
            Assert.AreEqual(0.05f, t.Position(0.5).X, 1e-6);
            Assert.AreEqual(0.1f, t.Position(2.0).X, 1e-6, "alpha is clamped: never extrapolated");
            Assert.AreEqual(0f, t.Position(-1).X, 1e-6);
            Assert.IsFalse(t.Push(new Vector3(0.1f + 2.8f, 0, 0), GdQuat.Identity, 1.0 / 60.0), "2.8 m < 2.83 m: still a move");
            Assert.IsTrue(t.Push(new Vector3(10f, 0, 0), GdQuat.Identity, 1.0 / 60.0), "7.1 m in a tick: a teleport");
            Assert.AreEqual(10f, t.Position(0.0).X, 1e-6, "drawn at the new place at once");
            var q = new Quaternion(0, 0.70710677f, 0, 0.70710677f);
            t.Push(new Vector3(10f, 0, 0), q, 1.0 / 60.0);
            Assert.AreEqual(GdQuat.Identity.SlerpGd(q, 0.5).Y, t.Rotation(0.5).Y, 1e-6);
        }
    }
}
