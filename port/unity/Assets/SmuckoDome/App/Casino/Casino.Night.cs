using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// casino.gd:283-285, 431-436, 702-757, 933-936 (the night board, P4-CAS-06's rows kept): the night's High Rollers rows
    /// (<see cref="Night"/>, fed by the bank: stacks, wins, losses, drinks) outlive SMUCKO'S closing (the next build starts
    /// from them, Core Store's role) and the server (casino_night&lt;lab tag&gt;.json next to the wallets, saved with every
    /// flush). Every 30 s, and at the build, the 06:00 reset pays the finished night (ChipsRules.NightPayout: the top three
    /// stacks, DOWN BAD, THE HOUSE THANKS YOU) straight into wallet files, online or not, once: the casino's only
    /// Smuckbucks link (it never takes any away).
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>casino/store.gd night: the rows outlive the casino being freed (server).</summary>
        public static NightBoard? KeptNight;
        /// <summary>Keep the rows across builds and in the file. Off in the editor (the test runner: every lab starts a fresh
        /// night and never writes the player's file); the night lab turns it on.</summary>
        public static bool NightPersist = !Application.isEditor;
        double _nightT;
        /// <summary>(labs) the prizes paid: [key, coins, why].</summary>
        public readonly List<(string Key, long Coins, string Why)> NightPaid = new List<(string, long, string)>();
        /// <summary>(labs) the day the reset compares against ("" = today's).</summary>
        public static string LabDay = "";

        /// <summary>(labs) another file name for the night board.</summary>
        public static string NightFile = "";
        string NightPath => NightFile != "" ? NightFile : "casino_night" + Session.Wallets.Store.LabTag() + ".json";

        /// <summary>casino.gd:283-285 (server_start): the kept rows, else the file's, then the reset check.</summary>
        void StartNight()
        {
            if (!NightPersist)
            {
                Night = new NightBoard { Night = Today() };
                return;
            }
            Night = KeptNight ?? LoadNight();
            KeptNight = Night;
            CheckNight();
        }

        static string Today() => LabDay != "" ? LabDay : ChipsRules.DayId(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0);

        /// <summary>casino.gd:708-713 _load_night.</summary>
        NightBoard LoadNight()
        {
            var b = new NightBoard();
            string? txt = null;
            try { txt = Session.Wallets.Files.ReadOrNull(NightPath); }
            catch (Exception e) { Debug.LogWarning("casino: night board unreadable: " + e.Message); }
            if (txt != null && GdJson.Parse(txt) is GdDict<string, object?> d && d.ContainsKey("night"))
            {
                b.Night = d["night"] as string ?? "";
                if (d.Get("rows", null) is GdDict<string, object?> rows)
                    foreach (var kv in rows)
                        if (kv.Value is GdDict<string, object?> r)
                            b.Rows[kv.Key] = new NightRow
                            {
                                Name = r.Get("name", "") as string ?? "", Stack = GdVar.Int(r.Get("stack", 0L)), Lost = GdVar.Int(r.Get("lost", 0L)),
                                Won = GdVar.Int(r.Get("won", 0L)), Best = GdVar.Int(r.Get("best", 0L)), Drinks = GdVar.Int(r.Get("drinks", 0L)),
                                Played = r.Get("played", false) is bool pl && pl,
                            };
                return b;
            }
            b.Night = Today();
            return b;
        }

        /// <summary>casino.gd:716-719 _save_night.</summary>
        public void SaveNight()
        {
            if (!NightPersist)
                return;
            var rows = new GdDict<string, object?>();
            foreach (var kv in Night.Rows)
            {
                var r = kv.Value;
                rows[kv.Key] = new GdDict<string, object?>
                {
                    ["name"] = r.Name, ["stack"] = r.Stack, ["lost"] = r.Lost, ["won"] = r.Won, ["best"] = r.Best, ["drinks"] = r.Drinks, ["played"] = r.Played,
                };
            }
            try { Session.Wallets.Files.WriteAtomic(NightPath, GdJson.Stringify(new GdDict<string, object?> { ["night"] = Night.Night, ["rows"] = rows })); }
            catch (Exception e) { Debug.LogWarning("casino: night board not saved: " + e.Message); }
        }

        /// <summary>casino.gd:723-733 _check_night: at the 06:00 reset, pay the finished night once.</summary>
        public List<(string Key, long Coins, string Title)> CheckNight(string day = "")
        {
            if (day == "")
                day = Today();
            if (Night.Night == day)
                return new List<(string, long, string)>();
            var paid = ChipsRules.NightPayout(Night);
            foreach (var row in paid)
                PaySmuckbucks(row.Key, row.Coins, row.Title);
            Night = new NightBoard { Night = day };
            if (NightPersist)
                KeptNight = Night;
            BoardDirty = true;
            SaveNight();
            return paid;
        }

        /// <summary>casino.gd:737-757 pay_smuckbucks: the nightly prizes into a wallet (online: saved and sent; offline: its file).</summary>
        public void PaySmuckbucks(string key, long n, string why)
        {
            if (n <= 0)
                return;
            NightPaid.Add((key, n, why));
            var wn = Session.Wallets;
            foreach (var kv in wn.Wallets)
                if (kv.Value.Key == key)
                {
                    var w = kv.Value.W;
                    w.Coins += n;
                    w.Earned += n;
                    wn.Store.Save(key, w);
                    wn.SendWalletEarned(kv.Key, n);
                    Debug.Log("High Rollers: " + Mode.PNameOf(kv.Key) + " +" + n + " Smuckbucks (" + why + ")");
                    return;
                }
            if (key.StartsWith("lab", StringComparison.Ordinal))
                return;
            var fw = wn.Store.Load(key);
            fw.Coins += n;
            fw.Earned += n;
            wn.Store.Save(key, fw);
            Debug.Log("High Rollers: " + key + " +" + n + " Smuckbucks (" + why + ", offline)");
        }

        /// <summary>casino.gd:933-936 (tick): the reset check every 30 s.</summary>
        void TickNight(double dt)
        {
            if (!NightPersist)
                return;
            _nightT += dt;
            if (_nightT > 30.0)
            {
                _nightT = 0.0;
                CheckNight();
            }
        }
    }
}
