using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>casino_load (casino_lab.gd:2557-2647): 12 lab players hammer the casino for 300 s of game time through the
    /// server's button path: 4 on the slots (SPIN / lever every 2 s), 3 on the pachinko (ALL + FIRE whenever the tray runs
    /// dry), 3 at the peg drop (a ball every 2 s from DROP AT 1 / 3 / 5), 1 betting at roulette console 3, 1 drinking at the
    /// bar. The casino's own props stay at 8 or fewer, the casino's messages stay under 8 KB per player-second (the tally is
    /// Casino.CountBytes, plus 18 B a tick per moving casino prop as Godot adds for snapshot records), no peg-drop ball rides
    /// longer than its sim allows, the wallets aren't written more than 3 times a second, and the games really ran.</summary>
    public partial class CasinoLabTests
    {
        const double LoadTime = 300.0;
        const int LoadBots = 12, LoadPid0 = 910;

        static float Flat(Vec3 a, Vec3 b) => new Vec2(a.X - b.X, a.Z - b.Z).Length();

        [UnityTest, Category("Slow")]
        public IEnumerator Load()
        {
            double t = 0.0;
            int maxEnt = 0, maxCasinoEnt = 0, saves0 = 0, pegStuck = 0;
            long propBytes = 0;
            var born = new Dictionary<PegdropTable.Flight, double>();
            var rng = new Random(2557);
            string[] rou = { "red", "black", "odd" };
            return Run("casino_load", LoadTime + 30, (lab, gs, y, me) =>
            {
                var c = y.Casino;
                if (c == null)
                    return;
                var m = lab.M;
                if (lab.At(0.3))
                {
                    c.CountBytes = true;
                    c.SentBytes = 0;
                    c.ByMethod.Clear();
                    saves0 = c.Saves;
                    y.Respawn(me, L.At(new Vec3(0, 1.0f, 4.4f)));
                    for (int k = 0; k < LoadBots; k++)
                    {
                        int pid = LoadPid0 + k;
                        Dummy(gs, pid, L.At(new Vec3(-4 + k * 0.6f, 1.0f, 3.5f)));
                        c.WalletOf(pid)!.Chips = 100000;
                    }
                    return;
                }
                if (lab.T < 0.5)
                    return;
                t += 1.0 / 60.0;
                var S = c.Slots;
                var K = c.Pachinko;
                var P = c.PegDrop;
                var R = c.Roulette;
                for (int k = 0; k < LoadBots; k++)
                {
                    int pid = LoadPid0 + k;
                    if (!gs.PlayersByPeer.TryGetValue(pid, out var bp) || !(bp is PlayerBody b))
                        continue;
                    double phase = (t + k * 0.37) % 2.0;
                    // (where a bot stands: Godot's distances are from the body's origin at its feet; here the flat distance)
                    switch (k)
                    {
                        case 0: case 1: case 2: case 3:   // slots on repeat (their SPIN / lever buttons, through the server path)
                            if (SlotsTable.NearMachine(b.Position) != k)
                                y.Respawn(b, L.StoolPos(k) + new Vec3(0.15f, 1.0f, 0));
                            if (phase < 0.1 && !S.Machines[k].Spin)
                                Bpt(c, pid, SlotsTable.Tid, "m" + k + "." + (k % 2 == 0 ? "spin" : "lever"));
                            break;
                        case 4: case 5: case 6:   // pachinko: ALL (40 balls) and FIRE whenever the tray runs dry
                            if (Flat(b.Position, PachinkoTable.Spot(k - 4)) > 0.8f)
                                y.Respawn(b, PachinkoTable.Spot(k - 4) + new Vec3(0, 1.0f, 0));
                            if (K.Cabs[k - 4].Queue == 0 && phase < 0.1)
                            {
                                Bpt(c, pid, PachinkoTable.Tid, "c" + (k - 4) + ".pALL");
                                c.Btn.Use(pid, PachinkoTable.Tid, "c" + (k - 4) + ".fire");
                            }
                            break;
                        case 7: case 8: case 9:   // the peg drop: a ball every 2 s each, from DROP AT 1 / 3 / 5
                            if (Flat(b.Position, PegdropTable.StandSpot()) > 1.2f)
                                y.Respawn(b, PegdropTable.StandSpot() + new Vec3(-0.6f + (k - 7) * 0.6f, 1.0f, 0.1f));
                            if (phase < 0.02)
                            {
                                Bpt(c, pid, PegdropTable.Tid, "at" + ((k - 7) * 2));
                                c.Btn.Use(pid, PegdropTable.Tid, "drop");
                            }
                            break;
                        case 10:   // roulette: a bet button at console 2 now and then
                            if (RouletteTable.AtConsole(b.Position) != 2)
                                y.Respawn(b, RouletteTable.ConSpot(2) + new Vec3(0, 1.0f, 0));
                            if (phase < 0.02)
                            {
                                int pick = rng.Next(4);
                                Bpt(c, pid, RouletteTable.Tid, "c2." + (pick < 3 ? rou[pick] : "n" + rng.Next(0, 19)));
                            }
                            break;
                        case 11:   // the bar: drinks
                            if (Flat(b.Position, BarTable.DrinkSpot(0)) > 2.0f)
                                y.Respawn(b, BarTable.DrinkSpot(0) + new Vec3(0, 1.0f, 0));
                            if (phase < 0.02)
                                c.Session.Chat.Say(pid, "A SUDS, please.", false);   // (ordered by talking: no drink buttons)
                            break;
                    }
                    gs.Inputs[pid] = InputFrame.Of(Vec2.Zero, Buttons.None);
                }
                int ce = 0;
                foreach (var e in c.Game.Entities.Values())
                    if (e != null && e.Valid && e.Kind != "player" && e.Meta.TryGetValue("zone", out var z) && z as string == "casino")
                    {
                        ce++;
                        if (e.Velocity.Length() > 0.01f)
                            propBytes += 18;   // (snapshot records for casino props that moved: 36 B each, 30 Hz)
                    }
                maxEnt = Math.Max(maxEnt, c.Game.Entities.Count);
                maxCasinoEnt = Math.Max(maxCasinoEnt, ce);
                // a ball that rides longer than the longest sim (plus the drop and a second) is stuck (Godot: land - now > MAX_T + 1)
                var live = new HashSet<PegdropTable.Flight>(P.Flying);
                foreach (var f in new List<PegdropTable.Flight>(born.Keys))
                    if (!live.Contains(f))
                        born.Remove(f);
                foreach (var f in P.Flying)
                {
                    if (!born.ContainsKey(f))
                        born[f] = t;
                    if (t - born[f] > PegdropRules.MaxT + PegdropRules.DropT + 1.0)
                        pegStuck++;
                }
                if (t >= LoadTime)
                {
                    c.CountBytes = false;
                    var by = new GdDict<string, object?>();
                    foreach (var kv in c.ByMethod)
                        by[kv.Key] = kv.Value;
                    m["sim_seconds"] = LoadTime;
                    m["players"] = (long)y.Players().Count;
                    m["casino_entities_max"] = (long)maxCasinoEnt;
                    m["entities_max"] = (long)maxEnt;
                    m["rpc_bytes_per_player_s"] = Math.Round((c.SentBytes + propBytes) / LoadTime);
                    m["prop_bytes_per_s"] = Math.Round(propBytes / LoadTime);
                    m["bytes_by_rpc"] = by;
                    m["wallet_writes_per_s"] = Math.Round((c.Saves - saves0) / LoadTime, 2);
                    m["slot_spins"] = (long)S.Spins;
                    m["pachinko_balls"] = (long)K.St.Balls;
                    m["peg_drops"] = (long)P.St.Drops;
                    m["peg_landed"] = (long)P.St.Landed;
                    m["peg_max_ride_s"] = P.St.MaxRide;
                    m["peg_stuck"] = (long)pegStuck;
                    m["roulette_spins"] = (long)R.Spins;
                    m["served"] = (long)c.Bar.Served;
                    lab.Ok = maxCasinoEnt <= 8 && (double)m["rpc_bytes_per_player_s"]! < 8192.0 && pegStuck == 0
                        && S.Spins > 100 && K.St.Balls > 500 && P.St.Drops > 10 && (double)m["wallet_writes_per_s"]! < 3.0;
                    lab.Done = true;
                }
            }, "players 13, casino_entities_max 6, entities_max 70, rpc_bytes_per_player_s 4901 (top: pachinko._c_cabs 201240, roulette._c_state 56368, pachinko._c_balls 50584, blackjack._c_state 40392 B in 300 s), wallet_writes_per_s 0.0, slot_spins 570, pachinko_balls 1638, peg_drops 450, peg_landed 442, peg_max_ride_s 5.83, peg_stuck 0, roulette_spins 9, served 212, ok", prebuilt: true);
        }
    }
}
