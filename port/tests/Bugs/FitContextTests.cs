// A bug report as the client sends it (port/core/Bugs/BugRules.FitContext): never longer than can be sent. New code, no GDScript source.
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Bugs;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Tests.Bugs
{
    public class FitContextTests
    {
        static GdDict<string, object?> Ctx(int lines, string line)
        {
            var log = new List<object?>();
            for (int i = 0; i < lines; i++) log.Add(i + " " + line);
            return new GdDict<string, object?> { ["where"] = "The yard", ["log"] = log, ["errors"] = log.GetRange(0, lines / 3) };
        }

        static int Bytes(string s) => Encoding.UTF8.GetByteCount(s);

        [Test]
        public void AShortOneStaysWhole()
        {
            var c = Ctx(30, new string('x', 200));
            Assert.AreEqual(GdJson.Stringify(c), BugRules.FitContext(c, "Other", "it broke"));
        }

        [Test]
        public void ALongOneLosesItsOldestLinesAndNothingElse()
        {
            string text = new string('ж', BugRules.MaxText);
            foreach (string line in new[] { new string('ж', 398), new string('"', 398), new string('語', 398) })
            {
                var c = Ctx(BugRules.LogLines, line);
                Assert.Greater(Bytes(GdJson.Stringify(c)) + Bytes(text), 20_480, "more than can be sent");
                string s = BugRules.FitContext(c, "Other", text);
                Assert.LessOrEqual(Bytes(s) + Bytes("Other") + Bytes(text), BugRules.MaxRpcBytes);
                var got = (GdDict<string, object?>)GdJson.Parse(s)!;
                Assert.AreEqual("The yard", got["where"]);
                var log = (List<object?>)got["log"]!;
                Assert.Greater(log.Count, 0);
                Assert.AreEqual("29 " + line, log[log.Count - 1], "the newest line is there");
                Assert.AreEqual(BugRules.LogLines, ((List<object?>)c["log"]!).Count, "the caller's own is as it was");
            }
        }
    }
}
