// Card P4-DL-20: games/deadline/game.gd deaths, voice, records -> port/core/Deadline/DeadlineRules.Deaths.cs, against
// golden/deadline_deaths (tools/port_export/deadline_deaths.gd, card P4-DL-11). Needs cards 05 (PState) and 06 (Earn, Mark).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class DeathSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public DeathSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override void ReplyAll(DlZed d, int by) => _log.Add(new object?[] { "reply_all", d.Id, by });
        public override void MaybeDrop(DlZed d) => _log.Add(new object?[] { "maybe_drop", d.Id });
    }

    public class DeadlineDeathsTests
    {
        static DlRig Rig(JsonElement players)
        {
            var rig = new DlRig();
            rig.R.Seams = new DeathSeams(rig.R, rig.Log);
            rig.Host.Lab = "";
            foreach (var row in players.EnumerateArray())
            {
                var s = rig.R.PState(row.Int("pid"));
                s.St = (DlSt)row.Int("st");
                s.Kills = row.Int("kills");
                if (!DlJson.IsNull(row, "best"))
                    s.Best = row.Int("best");
                if (!DlJson.IsNull(row, "pa_t"))
                    s.PaT = row.Double("pa_t");
                if (!DlJson.IsNull(row, "speak_t"))
                    s.SpeakT = row.Double("speak_t");
            }
            return rig;
        }

        [Test]
        public void Deaths() => Golden.Run("deadline_deaths", "deaths", item =>
        {
            var i = item.In;
            var rig = Rig(i.Get("players"));
            var s = rig.S;
            rig.Host.Lab = i.Str("lab");
            s.DoubleT = i.Double("double_t");
            s.Egg.Dropped = i.Int("egg_dropped");
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                var dj = op[0];
                var d = new DlZed { Id = dj.Int("id"), K = dj.Int("k"), X = dj.Double("x"), Z = dj.Double("z") };
                if (dj.Has("grab"))
                {
                    d.Grab = dj.Int("grab");
                    s.Pl[d.Grab].GrabbedBy = d.Id;
                }
                if (d.K == 5)
                {
                    s.CeoId = d.Id;
                    rig.Crowd.Z[d.Id] = new DlZed { Id = d.Id, X = d.X };
                }
                rig.R.CrowdDied(d, op.Int(1), op.Str(2), DlJson.ToV2(op[3]));
                var stats = new Dictionary<string, object> { ["shots"] = s.StatShots, ["kills"] = s.StatKills, ["downs"] = s.StatDowns };
                if (s.StatCeo > 0)
                    stats["ceo"] = s.StatCeo;
                steps.Add(new Dictionary<string, object>
                {
                    ["players"] = s.Pl.Select(kv => new object[] { kv.Key, kv.Value.Kills, kv.Value.Money, kv.Value.Earn, kv.Value.FreeSpin, kv.Value.GrabbedBy }).ToList(),
                    ["stats"] = stats, ["egg_dropped"] = s.Egg.Dropped,
                    ["drops"] = s.Drops.Select(x => new Dictionary<string, object> { ["k"] = x.K, ["pos"] = DlJson.V2(x.Pos), ["t"] = x.T }).ToList(),
                    ["last_kill"] = DlJson.V2(s.LastKill), ["marks"] = s.MarksOut.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                    ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });

        [Test]
        public void Voice() => Golden.Run("deadline_deaths", "voice", item =>
        {
            var rig = Rig(item.In.Get("players"));
            var pids = rig.S.Pl.Keys().Concat(new[] { 77 }).ToList();
            var vs = new List<object>();
            foreach (double now in new[] { 0.0, 0.2, 3.0 })
            {
                rig.S.Now = now;
                foreach (int pid in pids)
                    vs.Add(new object[] { now, pid, rig.R.VoiceFx(pid) });
            }
            return new Dictionary<string, object> { ["voice"] = vs };
        });

        [Test]
        public void Records() => Golden.Run("deadline_deaths", "records", item =>
        {
            var rig = Rig(item.In.Get("players"));
            rig.S.RoundNo = item.In.Int("round");
            var o = new Dictionary<string, object>();
            foreach (var kv in rig.R.RecordsStats())
            {
                var row = new Dictionary<string, object> { ["label"] = kv.Value.Label, ["fmt"] = kv.Value.Fmt };
                if (kv.Value.Prefix != null)
                    row["prefix"] = kv.Value.Prefix;
                if (kv.Value.Suffix != null)
                    row["suffix"] = kv.Value.Suffix;
                row["by"] = kv.Value.By.ToDictionary(b => b.Key.ToString(), b => (object)b.Value);
                o[kv.Key] = row;
            }
            return o;
        });
    }
}
