// scripts/modes/lunch_wars.gd 6188-6800 (WOOF WES's pets; the jungle) -> port/core/LunchWars/LunchRules.Pets / .Jungle.cs
// (P4-LW-21 / 22), against golden/lunch_pets (tools/port_export/lunch_pets.gd: lunch_world.gd's fake world with
// _toys_tick and the real pet / camp functions; server_start keeps _camps_setup). The world replay is LunchWorldTests'.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;
using W = SmuckoDome.Core.Tests.LunchWars.LunchWorldTests;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchPetsTests
    {
        static Dictionary<string, object?> Order(LunchPetOrder? o)
        {
            var d = new Dictionary<string, object?>();
            if (o == null)
                return d;
            d["kind"] = o.Kind;
            if (o.HasTgt) d["tgt"] = W.RefOrNull(o.Tgt);
            if (o.Spot != null) d["spot"] = W.V(o.Spot.Value);
            d["until"] = o.Until;
            return d;
        }

        static void ExtraSnap(LunchRules r, W.WEngine g, Dictionary<string, object?> s)
        {
            s["pets"] = W.D(r.Pets, p => (object?)new Dictionary<string, object?>
            {
                ["bis"] = p.Bis, ["bis_at"] = p.BisAt, ["order"] = Order(p.Order), ["big_until"] = p.BigUntil, ["units"] = p.Units.Select(u => (object?)u).ToList(),
            });
            s["camps"] = r.Camps.Select(c => (object?)new Dictionary<string, object?>
            {
                ["kind"] = c.Kind, ["side"] = c.Side, ["pos"] = W.V(c.Pos), ["ids"] = c.Ids.Select(i => (object?)i).ToList(), ["back"] = c.Back, ["killer"] = c.Killer,
            }).ToList();
            s["truck_n"] = (int[])r.TruckN.Clone();
            s["rush_until"] = (double[])r.RushUntil.Clone();
            s["buffs"] = W.D(r.Heroes!.K, k => (object?)W.D(k.Buffs, v => v));
        }

        static (bool, object?) ExtraOp(LunchRules r, W.WEngine g, JsonElement op)
        {
            int I(int k) => op[k].GetInt32();
            switch (op[0].GetString())
            {
                case "toys_tick":
                    r.Clock += op[1].GetDouble();
                    r.ToysTick(op[1].GetDouble());
                    r.LaterTick();
                    return (true, null);
                case "pets_tick": r.PetsTick(); return (true, null);
                case "camps_tick": r.CampsTick(op[1].GetDouble()); return (true, null);
                case "pet_card": return (true, r.PetCard(I(1)).Select(x => (object?)x).ToList());
                case "wrecks_near": return (true, r.WrecksNear(W.Vec(op[1]), op[2].GetDouble()));
                case "heel": r.PetHeel(I(1)); return (true, null);
                case "truck_up": return (true, r.TruckUp());
                case "bis_hurt": return (true, r.HurtToy(r.Pets[I(1)].Bis, op[2].GetDouble(), I(3), I(4)));
                case "bis_hp_frac":
                {
                    var bd = r.Toys[r.Pets[I(1)].Bis];
                    bd.Hp = bd.Max * op[2].GetDouble();
                    return (true, null);
                }
                case "camp_kill":
                    foreach (int id in r.Camps[I(1)].Ids.ToList())
                        r.HurtToy(id, 99999.0, I(2), I(3));
                    return (true, null);
                case "leave":
                    g.Despawn(g.ByPeer[I(1)].Eid);
                    return (true, null);
            }
            return (false, null);
        }

        [Test] public void Pets() => Golden.Run("lunch_pets", "pets", item => W.Session(item, ExtraOp, ExtraSnap));
        [Test] public void Jungle() => Golden.Run("lunch_pets", "jungle", item => W.Session(item, ExtraOp, ExtraSnap));
        [Test] public void Probes() => Golden.Run("lunch_pets", "probes", item => W.Session(item, ExtraOp, ExtraSnap));
    }
}
