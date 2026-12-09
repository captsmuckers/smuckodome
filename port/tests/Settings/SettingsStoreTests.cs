// scripts/prematch_store.gd -> port/core/Settings/Settings.cs SettingsStore, against golden/prematchstore
// (tools/port_export/prematchstore.gd). Needs SettingsSchema (L1-29) and MapVote (L1-30) ported first.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Settings;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Settings.SettingsFixture;

namespace SmuckoDome.Core.Tests.Settings
{
    public class SettingsStoreTests
    {
        /// <summary>Any dictionary as {"keys": [...], "values": {str(key): value}} (export: _keyed).</summary>
        static object K(object? d)
        {
            Assert.IsInstanceOf<IDictionary>(d, "expected a dictionary");
            var keys = new List<object?>();
            var vals = new Dictionary<string, object?>();
            foreach (DictionaryEntry e in (IDictionary)d!)
            {
                keys.Add(e.Key);
                vals[e.Key.ToString()!] = e.Value;
            }
            return new Dictionary<string, object?> { ["keys"] = keys, ["values"] = vals };
        }

        /// <summary>A dictionary of dictionaries (export: _nested).</summary>
        static object KK(object? d)
        {
            Assert.IsInstanceOf<IDictionary>(d, "expected a dictionary");
            var keys = new List<object?>();
            var vals = new Dictionary<string, object?>();
            foreach (DictionaryEntry e in (IDictionary)d!)
            {
                keys.Add(e.Key);
                vals[e.Key.ToString()!] = K(e.Value);
            }
            return new Dictionary<string, object?> { ["keys"] = keys, ["values"] = vals };
        }

        static object State(SettingsStore st, MapVote mv, SettingsSchema s, FakeMemory mem, string mode)
        {
            var fl = new GdDict<string, object?>();
            foreach (var kv in st.Flashes)
                fl[kv.Key] = new List<object?> { kv.Value.Left, kv.Value.Why };
            return new
            {
                values = K(st.Values),
                votes = KK(st.Votes),
                locks = K(st.Locks),
                flash = K(fl),
                n_fit = st.NFit,
                map_votes = K(mv.Votes),
                map_lock = mv.Lock,
                memory = K(mem.Remembered(mode)),
                map_default = s.MapDefault(mode),
            };
        }

        [Test]
        public void Store() => Golden.Run("prematchstore", "store", item =>
        {
            var sc = item.In.Str("scenario");
            var mode = ModeOf(sc);
            var mem = FakeMemory.With(mode, item.In.Get("memory"));
            var run = new FakeRun { Lab = item.In.Str("lab") };
            var s = NewSchema(sc, mem, run);
            var mv = new MapVote(new GodotGlobalRandom(1));
            var st = new SettingsStore(s, mv);
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? r = null;
                switch (op.Str(0))
                {
                    case "mv_begin": mv.Begin(mode, op.Int(1)); break;
                    case "open": st.Open(mode, op.Int(1)); break;
                    case "ask": r = st.Ask(op.Int(1), op.Str(2), op[3].GetBoolean(), op.Int(4), op.Str(5)); break;
                    case "refit": r = st.Refit(op.Int(1)); break;
                    case "tick": st.Tick(op.Double(1)); break;
                    case "value": r = st.Value(op.Str(1), op[2].IntList(), op.Str(3)); break;
                    case "settled": r = K(st.Settled(op[1].IntList(), op.Str(2))); break;
                    case "loaded":
                        st.Loaded.Clear();
                        foreach (var kv in LooseDict(op[1]))
                            st.Loaded[kv.Key] = kv.Value;
                        break;
                    case "level_changed": r = st.LevelChanged(op[1].IntList()); break;
                    case "hud":
                    {
                        var h = st.Hud(op[1].IntList(), op.Str(2));
                        r = new { mode = h["mode"], v = K(h["v"]), s = K(h["s"]), votes = KK(h["votes"]), @lock = K(h["lock"]),
                            flash = K(h["flash"]), np = h["np"] };
                        break;
                    }
                }
                outs.Add(new { r, s = State(st, mv, s, mem, mode) });
            }
            return outs;
        });

        [Test]
        public void RowsAndHasRow()
        {
            var s = NewSchema("paintball", new FakeMemory(), new FakeRun());
            var st = new SettingsStore(s, null);
            st.Open("paintball", 4);
            Assert.AreEqual("paintball", st.ModeId);
            CollectionAssert.AreEqual(s.Schema("paintball").Select(r => r.Id).ToList(), st.Rows().Select(r => r.Id).ToList());
            Assert.IsTrue(st.HasRow("rounds"));
            Assert.IsFalse(st.HasRow("nope"));
            Assert.AreEqual("reject: no map vote", st.Ask(1, "set:map:park", true, 4), "no map vote object: MAP votes are refused");
        }
    }
}
