using System;
using System.Globalization;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd buttons and money (card P4-NS-03): on_button 426-443, button_enabled 446-454,
    /// button_refused 457-463, _buy 1252-1267, _upg_cost 1271-1276, _upgrade 1279-1309, _money_tick 1312-1320,
    /// _damage 1439-1454, _tower_down 1457-1474, _brace 1478-1495. Engine calls go to s.Log (SgCall kinds in
    /// SiegeTypes.cs): _say, _led_tick, buttons.flash, _ammo, _unslot and the tower collider are calls, not code here.
    /// _sync_flags 1369-1385 is here too (SyncFlags): every buy, upgrade and the "set" op of the sessions call it.
    /// </summary>
    public static partial class SiegeRules
    {
        /// <summary>neighbor_siege.gd:421-422 _bkey</summary>
        public static string BKey(string bid) => "m|" + bid;

        /// <summary>neighbor_siege.gd:426-443 on_button: a press that passed reach, sight, team and rate.</summary>
        public static void OnButton(SgState s, int pid, string bid)
        {
            var parts = bid.Split('.');
            int t = PInt(parts[1]);
            switch (parts[0])
            {
                case "shop":
                    Buy(s, t, PInt(parts[2]), pid);
                    break;
                case "upg":
                    Upgrade(s, t, PInt(parts[2]), pid);
                    break;
                case "gun":
                    var c = s.Cats[t];
                    if (c.Gunner == pid)
                        c.Gunner = 0;
                    else if (c.Gunner == 0)
                    {
                        c.Gunner = pid;
                        c.Pull = 1.2;   // (pressed from up to 3 m away: pulled onto the post)
                    }
                    LedTick(s);
                    break;
                case "brace":
                    Brace(s, t, pid);
                    break;
            }
        }

        static int PInt(string x) => int.Parse(x, NumberStyles.Integer, CultureInfo.InvariantCulture);

        static readonly Rgba SayRed = new Rgba(1f, 0.3f, 0.25f);
        static readonly Rgba SayGreen = new Rgba(0.55f, 1.0f, 0.55f);

        /// <summary>_say 541-548 (the shim records the call; the engine side flashes one player or the team).</summary>
        static void Say(SgState s, int pid, string lid, string text, bool team = false, Rgba? col = null)
            => s.Log.Add(new SgCall("say_btn", A: pid, Lid: lid, Text: text, Big: team, Col: col ?? SayRed));

        static void LedTick(SgState s) => s.Log.Add(new SgCall("led_tick"));

        static void Fx(SgState s, string kind, Vector3 p, double scale = 1.0) => s.Log.Add(new SgCall("fx", Text: kind, V: p, X: scale));

        static void Announce(SgState s, string text, bool big = false) => s.Log.Add(new SgCall("say", Text: text, Big: big));

        /// <summary>_ammo 837-856: the engine spawns the junk; the rules count it as team t's ammo.</summary>
        static void Ammo(SgState s, int t, string kind, bool fromSky = false, Vector3? at = null)
        {
            int eid = s.NextEid++;
            s.Log.Add(new SgCall("ammo", A: t, Text: kind, Big: fromSky, At: at, B: eid));
            s.Entities.Add(new SgPiece { Eid = eid, AmmoTeam = t });
        }

        /// <summary>_unslot 722-735 (the engine unfreezes and pushes it).</summary>
        static void Unslot(SgState s, SgPiece piece, Vector3 push)
        {
            s.Log.Add(new SgCall("unslot", A: piece.Eid, V: push));
            if (piece.HasSlot)
                s.Slots[piece.SlotTeam][piece.SlotIdx] = null;
            piece.SlotTeam = -1;
            piece.SlotIdx = -1;
        }

        static int TeamOf(SgState s, int pid) => s.Teams.Get(pid, -1);

        /// <summary>mode.gd:283-287 pname_of (the bodies' names).</summary>
        static string PNameOf(SgState s, int pid)
        {
            foreach (var p in s.Players)
                if (p.Pid == pid && p.Name != "")
                    return p.Name;
            return "someone";
        }

        /// <summary>neighbor_siege.gd:446-454</summary>
        public static bool ButtonEnabled(SgState s, int pid, string bid)
        {
            var parts = bid.Split('.');
            int t = PInt(parts[1]);
            switch (parts[0])
            {
                case "gun":
                    return s.Cats.Length > t && (s.Cats[t].Gunner == 0 || s.Cats[t].Gunner == pid);
                case "brace":
                    return s.BuildT <= 0.0 && s.BraceCd[t] <= 0.0;
            }
            return true;
        }

        /// <summary>neighbor_siege.gd:457-463 (buttons.flash calls)</summary>
        public static void ButtonRefused(SgState s, int pid, string bid, string why)
        {
            var parts = bid.Split('.');
            int t = PInt(parts[1]);
            if (why == "disabled" && parts[0] == "gun")
                Flash(s, pid, bid, "TAKEN");
            else if (why == "disabled" && parts[0] == "brace")
                Flash(s, pid, bid, s.BuildT > 0.0 ? "AFTER BUILD" : GdFormat.Str(GdMath.CeilI(s.BraceCd[t])));
        }

        /// <summary>buttons.flash(pid, "m", lid, text) with its defaults (1.4 s, red).</summary>
        static void Flash(SgState s, int pid, string lid, string text)
            => s.Log.Add(new SgCall("flash", A: pid, Tid: "m", Lid: lid, Text: text, X: 1.4, Col: SayRed));

        /// <summary>neighbor_siege.gd:1252-1267 _buy (team_of(pid) is s.Teams).</summary>
        public static bool Buy(SgState s, int t, int i, int pid)
        {
            string lid = GdFormat.F("shop.%d.%d", (long)t, (long)i);
            if (TeamOf(s, pid) != t)
                return false;
            var it = Shop[i];
            int cost = it.Cost;
            if (s.Money[t] < cost)
            {
                Say(s, pid, lid, GdFormat.F("NEED $%d", GdMath.CeilI(cost - s.Money[t])));
                return false;
            }
            s.Money[t] -= cost;
            s.Spenders[pid] = s.Spenders.Get(pid, 0) + cost;
            Ammo(s, t, it.Id, false, RestBucket(t, Yaw(s, t)) + new Vector3(0f, 0.7f, 0f));
            Fx(s, "poof", RestBucket(t, Yaw(s, t)) + new Vector3(0f, 0.9f, 0f), 1.0);
            Say(s, pid, lid, "IN BUCKET", true, SayGreen);
            SyncFlags(s);
            return true;
        }

        /// <summary>neighbor_siege.gd:1271-1276 what upgrade i costs team t now (patches &lt; 0: the server count).</summary>
        public static int UpgCost(SgState? s, int t, int i, int patches = -1)
        {
            var it = Upgrades[i];
            if (it.Id != "patch")
                return it.Cost;
            int n = patches >= 0 ? patches : (int)s!.Owned[t].Get("patch", 0);
            return it.Cost + PatchStep * n;
        }

        /// <summary>neighbor_siege.gd:1279-1309 _upgrade</summary>
        public static bool Upgrade(SgState s, int t, int i, int pid)
        {
            if (TeamOf(s, pid) != t)
                return false;
            var it = Upgrades[i];
            string id = it.Id;
            int cost = UpgCost(s, t, i);
            string lid = GdFormat.F("upg.%d.%d", (long)t, (long)i);
            if (id == "patch" && (int)s.Owned[t].Get("patch", 0) >= PatchMax)
            {
                Say(s, pid, lid, "SOLD OUT");
                return false;
            }
            if (s.Owned[t].Has(id) && id != "patch")
            {
                Say(s, pid, lid, "OWNED");
                return false;
            }
            if (id == "patch" && s.Hp[t] >= TowerHp)
            {
                Say(s, pid, lid, "FULL HP");
                return false;
            }
            if (s.Money[t] < cost)
            {
                Say(s, pid, lid, GdFormat.F("NEED $%d", GdMath.CeilI(cost - s.Money[t])));
                return false;
            }
            s.Money[t] -= cost;
            s.Spenders[pid] = s.Spenders.Get(pid, 0) + cost;
            if (id == "patch")
            {
                s.Owned[t]["patch"] = (int)s.Owned[t].Get("patch", 0) + 1;
                s.Hp[t] = Math.Min(TowerHp, s.Hp[t] + PatchHp);
                Fx(s, "tape", TowerPos(t) + GdVec.Up * 1.2f, 1.2);
                Say(s, pid, lid, GdFormat.F("%d HP", GdMath.CeilI(s.Hp[t])), true, SayGreen);
            }
            else
            {
                s.Owned[t][id] = 1;
                Say(s, pid, lid, "BOUGHT", true, SayGreen);
            }
            SyncFlags(s);
            return true;
        }

        /// <summary>neighbor_siege.gd:1312-1320 _money_tick: allowance and the junk pile (global randi on a refill).</summary>
        public static void MoneyTick(SgState s, double dt, GodotGlobalRandom g)
        {
            for (int t = 0; t < 2; t++)
            {
                s.Money[t] += dt * (s.BuildT > 0.0 ? BuildIncome : Income);
                // The junk pile tops itself up.
                s.JunkT[t] -= dt;
                if (s.JunkT[t] <= 0.0)
                {
                    s.JunkT[t] = JunkEvery;
                    if (Count(s, t, "ammo") < AmmoCap)
                        Ammo(s, t, AmmoJunk[(int)(g.Randi() % (uint)AmmoJunk.Length)], true);
                }
            }
        }

        /// <summary>neighbor_siege.gd:1439-1454 _damage. scoring.NameOf / IsBotId come from mode.gd.</summary>
        public static void Damage(SgState s, ModeScoring scoring, int t, double dmg, int by, bool quiet = false)
        {
            if (s.Hp[t] <= 0.0 || s.Winner >= 0)
                return;
            if (s.Owned[1 - t].Has("spiked"))
                dmg *= SpikedMul;
            dmg = Math.Min(dmg, s.Hp[t]);
            s.Hp[t] -= dmg;
            s.Money[1 - t] += dmg * PayPerHp;
            s.Money[t] += dmg * PityPerHp;
            if (by != 0 && s.Teams.Get(by, -1) == 1 - t)
                s.Damage[by] = s.Damage.Get(by, 0.0) + dmg;
            Fx(s, "poof", TowerPos(t) + GdVec.Up * 1.6f, dmg > 8.0 ? 0.9 : 0.5);
            if (s.Hp[t] <= 0.0)
                TowerDown(s, scoring, t, by);
            else if (!quiet && dmg >= 12.0)
                Announce(s, GdFormat.F("BIG HIT! %s tower -%d  (%d HP left)", TeamRules.TeamNames[t], GdMath.RoundI(dmg), GdMath.CeilI(s.Hp[t])));
        }

        /// <summary>neighbor_siege.gd:1457-1474 _tower_down</summary>
        public static void TowerDown(SgState s, ModeScoring scoring, int t, int by)
        {
            s.Hp[t] = 0.0;
            s.Winner = 1 - t;
            s.TowerColOn[t] = false;
            s.Log.Add(new SgCall("tower_col_off", A: t));
            Vector3 c = TowerPos(t);
            Fx(s, "boom", c + GdVec.Up * 1.2f, 1.6);
            Fx(s, "poof", c + GdVec.Up * 0.6f, 2.0);
            for (int k = 0; k < Slots.Length; k++)
            {
                var piece = s.Slots[t][k];
                if (piece != null)
                {
                    Vector3 away = piece.Pos - c;
                    away.Y = 0f;
                    Unslot(s, piece, away.Normalized() * 2f + GdVec.Up * 2f);
                }
            }
            string who = by != 0 && s.Teams.Get(by, -1) == 1 - t ? GdFormat.F(" Final blow: %s.", PNameOf(s, by)) : "";
            Announce(s, GdFormat.F("%s's TOWER IS DOWN! %s WINS!%s", TeamRules.TeamNames[t], TeamRules.TeamNames[1 - t], who), true);
            if (s.InLab)
                s.LabM["fell_at"] = GdMath.Snapped(s.Clock, 0.1);
        }

        /// <summary>neighbor_siege.gd:1369-1385 _sync_flags: both cats' BaseFlags (bits 5 build, 6 reloading, 7 manned,
        /// 8-17 money, 18-25 HP, 26 reload, 27 spiked, 28 brace ready, 29-30 patches) and ArmFlags (bits 1-15 dist x10,
        /// 16-21 build seconds).</summary>
        public static void SyncFlags(SgState s)
        {
            for (int t = 0; t < 2; t++)
            {
                if (t >= s.Cats.Length)
                    return;
                var c = s.Cats[t];
                var owned = s.Owned[t];
                c.BaseFlags = ((s.BuildT > 0.0 ? 1 : 0) << 5) | ((c.Cd > 0.0 || c.Swing > 0.0 ? 1 : 0) << 6)
                    | ((c.Gunner != 0 ? 1 : 0) << 7) | ((int)GdMath.ClampI((long)s.Money[t], 0, 999) << 8)
                    | ((int)GdMath.ClampI(GdMath.CeilI(s.Hp[t]), 0, 255) << 18) | ((owned.Has("reload") ? 1 : 0) << 26)
                    | ((owned.Has("spiked") ? 1 : 0) << 27) | ((s.BraceCd[t] <= 0.0 ? 1 : 0) << 28)
                    | ((int)GdMath.ClampI(owned.Get("patch", 0), 0, 3) << 29);
                c.ArmFlags = ((int)GdMath.ClampI(GdMath.RoundI(c.Dist * 10.0), 0, 32767) << 1)
                    | ((int)GdMath.ClampI(GdMath.CeilI(s.BuildT), 0, 63) << 16);
            }
        }

        /// <summary>neighbor_siege.gd:1478-1495 _brace</summary>
        public static void Brace(SgState s, int t, int pid)
        {
            if (s.BraceCd[t] > 0.0)
            {
                Say(s, pid, GdFormat.F("brace.%d", (long)t), GdFormat.Str(GdMath.CeilI(s.BraceCd[t])));
                return;
            }
            int n = 0;
            for (int k = 0; k < Slots.Length; k++)
            {
                var piece = s.Slots[t][k];
                if (piece != null && piece.HasSlot)
                {
                    if (piece.Hp < PieceHp(piece))
                        n++;
                    piece.Hp = PieceHp(piece);
                    Fx(s, "tape", piece.Pos, 0.6);
                }
            }
            s.BraceCd[t] = BraceCd;
            s.Braces[pid] = s.Braces.Get(pid, 0) + 1;
            Fx(s, "tape", TowerPos(t) + GdVec.Up * 1.6f, 1.4);
            Say(s, pid, GdFormat.F("brace.%d", (long)t), GdFormat.F("+%d", (long)n), true, SayGreen);
            LedTick(s);
        }
    }
}
