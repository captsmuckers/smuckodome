using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// casino.gd:838-892 (P4-CAS-25): --casino-smoke (server, network tests: tools/casino_smoke.sh). --bot clients are taken
    /// into the casino, get lab-only chips (topped back to 1,000 under 200), and are moved round the tables every 4 s
    /// (the stats go to the log then), pressing {use} now and then and the machine buttons in reach by id through the
    /// server path (keypads, SPIN, PLAY / HIT / STAND...: mostly the action buttons), so every table's client messages
    /// run over the real network.
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>--casino-smoke on the command line (labs set it).</summary>
        public static bool Smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "--casino-smoke") >= 0;
        /// <summary>--smoke-bar (with --casino-smoke; screenshots): the first bot stays at the bar, in front of the bartender, and
        /// orders a SUDS every 8 s.</summary>
        public static bool SmokeBar = Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-bar") >= 0;
        static readonly Vec3 BarSpot = new Vec3(CasinoRoom.PatronX + 0.1f, 1, 2.0f);
        /// <summary>--smoke-lounge (with --casino-smoke; screenshots of LILITH'S): every bot stays in THE LOUNGE, at her counter's
        /// places (the first in front of her, as --smoke-bar).</summary>
        public static bool SmokeLounge = Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-lounge") >= 0;
        static readonly Vec3[] LoungeSpots = { new Vec3(CasinoRoom.PatronX + 0.1f, 1, 1.1f), new Vec3(CasinoRoom.PatronX + 0.1f, 1, 2.9f), new Vec3(CasinoRoom.PatronX, 1, 0.2f), new Vec3(CasinoRoom.PatronX, 1, 3.8f) };
        public int SmokeMoves, SmokePresses, SmokeUses;
        double _smokeT;
        readonly System.Random _smokeRng = new System.Random(1234);

        static readonly Vec3[] SmokeSpots =
        {
            new Vec3(-12.6f, 1, -3.0f), new Vec3(-12.6f, 1, -0.75f), new Vec3(-0.75f, 1, 2.4f), new Vec3(2.25f, 1, 2.4f), new Vec3(CasinoRoom.PatronX, 1, 0.65f),
            new Vec3(CasinoRoom.PatronX, 1, 3.35f), new Vec3(19.6f, 1, -3.0f), new Vec3(10.13f, 1, 9.0f), CasinoRoom.Pit + new Vec3(-1.4f, 1, -2.72f), CasinoRoom.Pit + new Vec3(1.4f, 1, -2.72f),
            CasinoRoom.Pit + new Vec3(-3.9f, 1, 0), new Vec3(-11.0f, 1, 8.9f), new Vec3(-11.0f, 1, 8.2f), new Vec3(CasinoRoom.Peg.X, 1, -8.8f), new Vec3(-10.3f, 1, -8.85f),
            new Vec3(-12.8f, 1, -8.6f), new Vec3(-8.0f, 1, 4.6f), new Vec3(-5.1f, 1, -10.35f),
            new Vec3(-10.46f, 1, 4.2f), new Vec3(-12.0f, 1, 0.9f),   // (poker places 0 and 4)
            new Vec3(4.55f, 1, 15.8f), new Vec3(4.55f, 1, 21.2f), new Vec3(13.05f, 1, 15.8f), new Vec3(13.05f, 1, 21.2f), new Vec3(6.27f, 1, 24.82f), new Vec3(7.86f, 1, 23.83f),
            new Vec3(9.74f, 1, 23.83f), new Vec3(11.33f, 1, 24.82f),   // (these 8: the Rec Room's machines and Balloon Pop stations)
            new Vec3(-5.4f, 1, 23.6f), new Vec3(-9.8f, 1, 23.6f), new Vec3(CigarsTable.StandX - 0.75f, 1, CigarsTable.StandZ),   // (the Back Room's derby consoles 1 and 3; the humidor)
        };

        /// <summary>A keypad key or preset id (keypad.gd _IDS): the smoke bots mostly press the action buttons instead.</summary>
        static bool KeypadId(string bid)
        {
            int dot = bid.IndexOf('.');
            string k = dot >= 0 ? bid.Substring(dot + 1) : bid;
            foreach (var e in Keypad.Keys)
                if (e[1] == k)
                    return true;
            foreach (var e in Keypad.Presets)
                if (e[1] == k)
                    return true;
            return false;
        }

        /// <summary>casino.gd:856-891 _smoke_tick (server).</summary>
        void SmokeTick(double dt)
        {
            _smokeT -= dt;
            bool move = _smokeT <= 0.0;
            if (move)
            {
                _smokeT = 4.0;
                Debug.Log("casino smoke: bets " + Bets + " entered " + EnteredN + " presses " + Btn.Pressed + " refused " + Btn.Refused.Count + " bot_presses " + SmokePresses);
            }
            var roster = (Roster)Session.Roster;
            int k = 0;
            long slot = (long)(_clock / 4.0);
            foreach (var p in Mode.Players())
            {
                int pid = p.PeerId;
                if (SmokeLounge && move && pid == Game.Net.MyId && !Game.Roster.Dedicated && !Seats.ContainsKey(pid) && Vec3.Distance(p.Position, L.At(BarSpot)) > 0.6f)
                {
                    Mode.Respawn(p, L.At(BarSpot));   // (--smoke-lounge: a --host run's own player, the shots' customer, at her counter)
                    continue;
                }
                if (!roster.Players.TryGetValue(pid, out var re) || !re.Bot)
                    continue;
                k++;
                if (move && !Seats.ContainsKey(pid))
                {
                    Mode.Respawn(p, L.At(SmokeLounge ? LoungeSpots[(k - 1) % LoungeSpots.Length] : k == 1 && SmokeBar ? BarSpot : SmokeSpots[(int)((k * 3 + slot) % SmokeSpots.Length)]));
                    SmokeMoves++;
                }
                if (move && k == 1 && SmokeBar && slot % 2 == 1)
                {
                    Bar.Talk.OnChat(pid, "A SUDS, please.", false);   // (--smoke-bar: the bar's customer asks her for a SUDS every 8 s; no drink buttons)
                }
                if (_smokeRng.NextDouble() < 0.04)
                {
                    var inp = Game.Inputs.TryGetValue(pid, out var f) ? f : default;
                    inp.Held |= Buttons.Use;
                    Game.Inputs[pid] = inp;
                    SmokeUses++;
                }
                if (_smokeRng.NextDouble() < 0.06)
                {
                    var near = Btn.Near(p.Position);
                    var acts = near.FindAll(key => !KeypadId(Btn.All[key].Bid));
                    if (acts.Count > 0 && _smokeRng.NextDouble() < 0.6)
                        near = acts;   // (mostly the action buttons: SPIN, PLAY, HIT, segments...)
                    if (near.Count > 0)
                    {
                        var e = Btn.All[near[_smokeRng.Next(near.Count)]];
                        if (Btn.Use(pid, e.Tid, e.Bid) == "")   // (enters that machine first, like a player clicking PLAY)
                            SmokePresses++;
                    }
                }
                var w = WalletOf(pid);
                if (w != null && w.Chips < 200)
                    w.Chips = 1000;
            }
        }
    }
}
