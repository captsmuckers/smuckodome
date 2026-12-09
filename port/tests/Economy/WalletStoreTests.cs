// scripts/wallet.gd files and signed backups -> port/core/Economy/Economy.cs WalletStore, against golden/wallet
// (tools/port_export/wallet.gd) plus plain checks for lab_tag and the secret file. Card L1-26b.
// Needs: WalletRules (L1-26a), Players.Cosmetics (L1-25), GdJson (L1-00b), GdVar (L1-00a).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.Players;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Economy.WalletTestData;

namespace SmuckoDome.Core.Tests.Economy
{
    public class WalletStoreTests
    {
        // ---- in-memory fakes (private to this test class) ----
        sealed class MemFiles : IFiles
        {
            public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
            public readonly List<string> Dirs = new List<string>();
            public int Reads;
            public string? ReadOrNull(string path) { Reads++; return Files.TryGetValue(path, out var t) ? t : null; }
            public void WriteAtomic(string path, string text) => Files[path] = text;
            public bool Exists(string path) => Files.ContainsKey(path);
            public void Delete(string path) => Files.Remove(path);
            public void MakeDir(string path) => Dirs.Add(path);
            public string[] List(string dir) => Files.Keys.Where(k => k.StartsWith(dir.TrimEnd('/') + "/", StringComparison.Ordinal))
                .Select(k => k.Substring(dir.TrimEnd('/').Length + 1)).Where(k => !k.Contains('/')).ToArray();
        }

        sealed class RealCrypto : ICrypto
        {
            public byte NextByte = 0x10;
            public string Sha256Hex(string text) => Hex(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            public string HmacSha256Hex(byte[] key, string text) => Hex(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(text)));
            public byte[] RandomBytes(int n) { var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = NextByte++; return b; }
            static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();
        }

        sealed class Run : IRunInfo
        {
            public string Lab { get; set; } = "";
            public bool Dedicated => false;
            public bool ShortRounds => false;
            public string[] UserArgs { get; set; } = Array.Empty<string>();
        }

        static (WalletStore Store, MemFiles Files, RealCrypto Crypto) Make(string? secretHex = null, string lab = "", params string[] args)
        {
            var files = new MemFiles();
            var run = new Run { Lab = lab, UserArgs = args };
            if (secretHex != null)
                files.Files["wallet_secret.txt"] = secretHex;
            var crypto = new RealCrypto();
            return (new WalletStore(files, crypto, run, Cosmetics.Catalog), files, crypto);
        }

        static SignedCopy? CopyOf(System.Text.Json.JsonElement e)
        {
            if (e.ValueKind != System.Text.Json.JsonValueKind.Object)
                return null;
            return new SignedCopy
            {
                Server = e.Has("server") ? e.Str("server") : "",
                Data = e.Has("data") ? e.Str("data") : "",
                Sig = e.Has("sig") ? e.Str("sig") : "",
            };
        }

        // ---- golden ----
        [Test]
        public void KeyOf() => Golden.Run("wallet", "key_of", item => Make().Store.KeyOf(item.In.Str("token")));

        [Test]
        public void ServerId() => Golden.Run("wallet", "server_id", item => Make(item.In.Str("secret")).Store.ServerId());

        [Test]
        public void SignedCopies() => Golden.Run("wallet", "signed_copy", item =>
        {
            var c = Make(item.In.Str("secret")).Store.SignedCopy(item.In.Str("key"), ToWallet(item.In.Get("w")));
            return new { server = c.Server, data = c.Data, sig = c.Sig };
        });

        [Test]
        public void CheckCopy() => Golden.Run("wallet", "check_copy", item =>
        {
            var w = Make(item.In.Str("secret")).Store.CheckCopy(CopyOf(item.In.Get("copy")), item.In.Str("key"));
            return w == null ? new Dictionary<string, object?>() : FromWallet(w);
        });

        /// <summary>load_wallet = FromJson(parsed file) (golden from_json): the file text goes through IFiles.</summary>
        [Test]
        public void Load() => Golden.Run("wallet", "from_json", item =>
        {
            var (store, files, _) = Make();
            files.Files["wallets/abc.json"] = item.In.Str("text");
            return FromWallet(store.Load("abc"));
        });

        [Test]
        public void Save() => Golden.Run("wallet", "save_text", item =>
        {
            var (store, files, _) = Make();
            var w = ToWallet(item.In.Get("w"));
            string key = item.In.Str("key");
            store.Save(key, w);
            Assert.That(files.Files.Keys, Is.EquivalentTo(new[] { "wallets/" + key + ".json" }), "written path");
            return new { rev = w.Rev, text = files.Files["wallets/" + key + ".json"] };
        });

        // ---- plain checks (wallet.gd:32-38, 56-59, 209-221) ----
        [TestCase("", new string[0], ExpectedResult = "")]
        [TestCase("", new[] { "--port=7810" }, ExpectedResult = "")]
        [TestCase("round_basic", new string[0], ExpectedResult = "_lab")]
        [TestCase("round_basic", new[] { "--port=7810" }, ExpectedResult = "_lab_7810")]
        [TestCase("x", new[] { "--name=a", "--port=7820", "--port=7830" }, ExpectedResult = "_lab_7820")]
        [TestCase("x", new[] { "--port=abc", "--port=7840" }, ExpectedResult = "_lab_7840")]
        [TestCase("x", new[] { "--port=abc" }, ExpectedResult = "_lab")]
        [TestCase("x", new[] { "--port=" }, ExpectedResult = "_lab")]
        [TestCase("x", new[] { "--port=+5" }, ExpectedResult = "_lab_5")]
        [TestCase("x", new[] { "--port=-5" }, ExpectedResult = "_lab_-5")]
        [TestCase("x", new[] { "--port=007" }, ExpectedResult = "_lab_7")]
        [TestCase("x", new[] { "--port=12a" }, ExpectedResult = "_lab")]
        [TestCase("x", new[] { "--port= 7" }, ExpectedResult = "_lab")]
        [TestCase("x", new[] { "port=7810" }, ExpectedResult = "_lab")]
        public string LabTag(string lab, string[] args) => Make(null, lab, args).Store.LabTag();

        [Test]
        public void LabTagPaths()
        {
            var (store, files, _) = Make(null, "x", "--port=7810");
            files.Files["wallet_secret_lab_7810.txt"] = new string('a', 64);
            var w = new Wallet { Coins = 5 };
            store.Save("k", w);
            Assert.That(files.Files.ContainsKey("wallets_lab_7810/k.json"), "lab wallets folder");
            Assert.That(files.Dirs, Does.Contain("wallets_lab_7810").Or.Contain("wallets_lab_7810/"), "MakeDir before the write");
            Assert.That(store.Load("k").Coins, Is.EqualTo(5));
            Assert.That(store.Load("missing").Coins, Is.EqualTo(WalletRules.StartCoins), "missing file = fresh wallet");
            Assert.That(BitConverter.ToString(store.Secret()), Does.StartWith("AA-AA"), "secret from the lab-tagged file");
        }

        [Test]
        public void SecretFromFile()
        {
            string hex = "0123456789abcdef".PadRight(64, '7');
            var (store, files, _) = Make(hex);
            var s = store.Secret();
            Assert.That(s.Length, Is.EqualTo(32));
            Assert.That(Convert.ToHexString(s).ToLowerInvariant(), Is.EqualTo(hex));
            files.Files["wallet_secret.txt"] = new string('f', 64);
            Assert.That(store.Secret(), Is.EqualTo(s), "cached after the first read");
        }

        [Test]
        public void SecretCaseAndWhitespace()
        {
            string hex = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            string lowerId = Make(hex).Store.ServerId();
            Assert.That(Make(hex.ToUpperInvariant()).Store.ServerId(), Is.EqualTo(lowerId), "upper-case hex file");
            Assert.That(Make("  " + hex + "\n").Store.ServerId(), Is.EqualTo(lowerId), "strip_edges");
            Assert.That(lowerId.Length, Is.EqualTo(12));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("0123456789abcdef")]
        [TestCase("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcde")]          // 63
        [TestCase("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0")]        // 65
        [TestCase("g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]         // not hex
        public void SecretMadeWhenMissingOrBad(string? content)
        {
            var (store, files, crypto) = Make(content);
            var s = store.Secret();
            var want = Enumerable.Range(0x10, 32).Select(i => (byte)i).ToArray();
            Assert.That(s, Is.EqualTo(want), "crypto.RandomBytes(32)");
            Assert.That(files.Files["wallet_secret.txt"], Is.EqualTo(Convert.ToHexString(want).ToLowerInvariant()), "written as lowercase hex");
            Assert.That(store.Secret(), Is.EqualTo(want), "made once");
            Assert.That(crypto.NextByte, Is.EqualTo((byte)(0x10 + 32)), "only one RandomBytes(32) call");
        }

        [Test]
        public void SignedCopyRoundTrip()
        {
            var (store, _, _) = Make(new string('3', 64));
            var w = new Wallet { Coins = 777, Name = "Zoë", Rev = 4, Chips = 12 };
            w.Owned.Add("cone");
            w.Outfit["head"] = "cone";
            var c = store.SignedCopy("key1", w);
            var back = store.CheckCopy(c, "key1");
            Assert.That(back, Is.Not.Null);
            Assert.That(back!.Coins, Is.EqualTo(777));
            Assert.That(back.Outfit["head"], Is.EqualTo("cone"));
            Assert.That(store.CheckCopy(c, "key2"), Is.Null);
            Assert.That(store.CheckCopy(null, "key1"), Is.Null);
        }
    }
}
