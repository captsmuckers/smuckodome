using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.YardSale
{
    /// <summary>One KINDS row (game.gd:90-100): name, value, mass, fragility, weight in the restock draw.</summary>
    public sealed record YsKind(string Name, long Value, double Mass, double Fragility, int Weight);

    /// <summary>
    /// games/yard_sale/game.gd, the pure parts (cards 90 and 91): the blanket ring, table slots, the restock draw,
    /// item prices (half off, soggy), snatches, carry drag, live banking and steals, bounds, the twists (Barb, HALF
    /// PRICE, the Golden Flamingo, rain), Bargain Barb's shopping, overtime and the timeout.
    /// Engine side (phase 4, on RoundModeBase): META, build_static, item / blanket / Barb entities from the calls
    /// (_item_data's parts and models; HalfH below is _half_height of those parts), voice_fx (helium balloon), labs,
    /// bots (bot_input / _bot_pick: not carded yet; Steer is), match_winners' tie-break and extra_results (award lines),
    /// prompt_for, on_prop_damaged (broken), recompute_target (blanket removal), the rain fx.
    /// </summary>
    public static class YardRules
    {
        /// <summary>game.gd:57</summary>
        public const double RoundT = 60.0;
        /// <summary>game.gd:58 fence square half size.</summary>
        public const double Half = 12.5;
        /// <summary>game.gd:59 blankets sit on this ring.</summary>
        public const double RingR = 9.0;
        /// <summary>game.gd:60 ...and late joiners on this inner one when the outer ring is full.</summary>
        public const double RingIn = 5.9;
        /// <summary>game.gd:61 centre to centre, the least between two blankets.</summary>
        public const double BlGap = 3.0;
        /// <summary>game.gd:62 blanket radius.</summary>
        public const double BlR = 1.3;
        /// <summary>game.gd:63 owner this close to the blanket centre guards it.</summary>
        public const double GuardR = 1.5;
        /// <summary>game.gd:64</summary>
        public static readonly Vector3 TableSize = new Vector3(2.4f, 0.8f, 0.9f);
        /// <summary>game.gd:65</summary>
        public static readonly Vector3[] Tables = { new Vector3(-2.6f, 0f, -1.8f), new Vector3(2.6f, 0f, -1.8f), new Vector3(-2.6f, 0f, 1.8f), new Vector3(2.6f, 0f, 1.8f) };
        /// <summary>game.gd:66</summary>
        public static readonly double[] SlotX = { -0.8, 0.0, 0.8 };
        /// <summary>game.gd:67</summary>
        public static readonly Vector3 Pedestal = new Vector3(0f, 0f, 0f);
        /// <summary>game.gd:68</summary>
        public const double PedH = 0.7;
        /// <summary>game.gd:69 Barb's gate.</summary>
        public static readonly Vector3 Corner = new Vector3((float)(Half - 1.3), 0f, (float)(Half - 1.3));
        /// <summary>game.gd:70</summary>
        public const double SnatchCd = 1.0;
        /// <summary>game.gd:71 things slower than this stop on a blanket.</summary>
        public const double SettleV = 4.2;
        /// <summary>game.gd:72</summary>
        public const double DragPerKg = 0.6;
        /// <summary>game.gd:73</summary>
        public const double DragMax = 13.0;
        /// <summary>game.gd:74</summary>
        public const double RestockEvery = 5.0;
        /// <summary>game.gd:75 fractions of the round.</summary>
        public const double EvBarb = 0.15;
        /// <summary>game.gd:76</summary>
        public static readonly double[] EvHalf = { 0.3, 0.5 };
        /// <summary>game.gd:77</summary>
        public const double EvFlamingo = 0.55;
        /// <summary>game.gd:78</summary>
        public static readonly double[] EvRain = { 0.64, 0.72 };
        /// <summary>game.gd:79</summary>
        public const double RainWarnT = 3.0;
        /// <summary>game.gd:80</summary>
        public const double RainLen = 7.0;
        /// <summary>game.gd:81</summary>
        public const double Soak = 0.6;
        /// <summary>game.gd:82</summary>
        public const double BarbSpeed = 1.9;
        /// <summary>game.gd:83</summary>
        public const double BarbBuyT = 0.8;
        /// <summary>game.gd:84</summary>
        public const double BarbRestT = 4.5;
        /// <summary>game.gd:86-87</summary>
        public static readonly string[] BotNames = { "Haggler", "Bargain", "Coupon", "Thrifty", "Clutter", "Junky", "Penny", "Dibs",
            "Lowball", "Garage", "Mothball", "Knickknack", "Doodad", "Trinket", "Rummage" };
        /// <summary>game.gd:90-100 kind -&gt; [name, value, mass, fragility, weight], in this order.</summary>
        public static readonly GdDict<string, YsKind> Kinds = new GdDict<string, YsKind>
        {
            ["radio"] = new YsKind("Boombox", 15, 3.0, 0.6, 3),
            ["plant"] = new YsKind("Case of gin", 10, 3.0, 1.0, 2),
            ["gnome"] = new YsKind("Bronze head", 20, 8.0, 0.0, 3),
            ["lamp"] = new YsKind("Water pipe", 30, 6.0, 0.8, 3),
            ["guitar"] = new YsKind("Guitar", 40, 5.0, 0.6, 2),
            ["speaker"] = new YsKind("One-armed bandit", 35, 10.0, 0.5, 2),
            ["tv"] = new YsKind("Strongbox", 90, 18.0, 0.5, 2),
            ["balloon"] = new YsKind("Skull balloon", 5, 0.5, 0.0, 1),
            ["flamingo"] = new YsKind("Golden cobra", 120, 14.0, 0.0, 0),
        };
        /// <summary>game.gd:370-384 _half_height(_item_data(kind)) (from each kind's collision parts, float math).</summary>
        public static readonly GdDict<string, double> HalfH = new GdDict<string, double>
        {
            ["radio"] = 0.14000000059604645,
            ["plant"] = 0.30000001192092896,
            ["gnome"] = 0.27999999932944775,
            ["lamp"] = 0.550000011920929,
            ["guitar"] = 0.05999999865889549,
            ["speaker"] = 0.30000001192092896,
            ["tv"] = 0.2750000059604645,
            ["balloon"] = 0.46000000461935997,
            ["flamingo"] = 0.7650000099092722,
        };
        /// <summary>game.gd:147 _init round_time.</summary>
        public const double RoundTime = RoundT;

        const double Tau = Math.PI * 2.0;

        // ------------------------------------------------------------------ card 90 (A)

        /// <summary>game.gd:188-190 _ring_pos: blanket i of n on the ring.</summary>
        public static Vector3 RingPos(int i, int n)
        {
            double a = Tau * i / Math.Max(n, 2.0) + Math.PI * 0.5;
            return new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)RingR;
        }

        /// <summary>game.gd:184-185 round_spawn. <paramref name="everyoneCount"/> = everyone().size().</summary>
        public static Vector3 RoundSpawn(int i, int everyoneCount) => RingPos(i, Math.Max(everyoneCount, 1)) * 0.85f + GdVec.Up;

        /// <summary>game.gd:270-286 free_blanket_spot: the ring spot furthest from every blanket (the inner ring too once
        /// the outer one is under BL_GAP).</summary>
        public static Vector3 FreeBlanketSpot(YsState s)
        {
            Vector3 best = Vector3.Zero;
            double bd = -1.0;
            foreach (double ring in new[] { RingR, RingIn })
            {
                for (int i = 0; i < 32; i++)
                {
                    double a = Tau * i / 32.0 + Math.PI * 0.5;
                    Vector3 c = new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)ring;
                    double d = 1e9;
                    foreach (var o in s.Blankets.Values())
                        d = Math.Min(d, c.DistanceTo(o));
                    if (d > bd + 0.01)
                    {
                        bd = d;
                        best = c;
                    }
                }
                if (bd >= BlGap)
                    break;
            }
            return best;
        }

        /// <summary>game.gd:310-314 _nm: the roster name, else the body's name if not empty, else "someone".</summary>
        public static string NameOf(YsRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            if (r.Bodies.TryGetValue(pid, out var p) && p.PName != "")
                return p.PName;
            return "someone";
        }

        /// <summary>game.gd:397-405 _pick_kind: a weighted draw (one randi()).</summary>
        public static string PickKind(GodotGlobalRandom g)
        {
            long total = 0;
            foreach (var kv in Kinds)
                total += kv.Value.Weight;
            long r = g.Randi() % total;
            foreach (var kv in Kinds)
            {
                r -= kv.Value.Weight;
                if (r < 0)
                    return kv.Key;
            }
            return "radio";
        }

        /// <summary>game.gd:410-415 _slots: every table slot (on-table positions).</summary>
        public static List<Vector3> Slots()
        {
            var o = new List<Vector3>();
            foreach (var tp in Tables)
                foreach (double sx in SlotX)
                    o.Add(tp + new Vector3((float)sx, TableSize.Y, 0f));
            return o;
        }

        /// <summary>game.gd:418-422 _slot_free</summary>
        public static bool SlotFree(YsState s, Vector3 slot)
        {
            foreach (var it in s.Items)
                if (new Vector2(it.Pos.X - slot.X, it.Pos.Z - slot.Z).LengthGd() < 0.45 && it.Pos.Y > slot.Y - 0.3)
                    return false;
            return true;
        }

        /// <summary>game.gd:450-451 worth: value x health, truncated.</summary>
        public static long Worth(YsItem it) => (long)(it.Value * it.Health);

        /// <summary>game.gd:497-502 _holders: the players holding it, in players() order.</summary>
        public static List<YsBody> Holders(YsRoster r, YsItem it)
        {
            var o = new List<YsBody>();
            foreach (var kv in r.Bodies)
                if (kv.Value.Grab == it.Eid)
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:505-512 _blanket_at: whose blanket a point is on (0 = none).</summary>
        public static int BlanketAt(YsState s, Vector3 pos)
        {
            if (pos.Y > 1.1)
                return 0;
            foreach (var kv in s.Blankets)
                if (new Vector2(pos.X - kv.Value.X, pos.Z - kv.Value.Z).LengthGd() < BlR)
                    return kv.Key;
            return 0;
        }

        /// <summary>game.gd:515-521 _guarded: the owner stands on their blanket, on their feet.</summary>
        public static bool Guarded(YsState s, YsRoster r, int pid)
        {
            if (!r.Bodies.TryGetValue(pid, out var p) || p.Knocked > 0.0 || !s.Blankets.Has(pid))
                return false;
            Vector3 c = s.Blankets[pid];
            return new Vector2(p.Pos.X - c.X, p.Pos.Z - c.Z).LengthGd() < GuardR && p.Pos.Y < 2.2;
        }

        /// <summary>game.gd:889-897 _on_table: still for sale (on a table or the pedestal, nobody holding it, not banked,
        /// not the flamingo).</summary>
        public static bool OnTable(YsRoster r, YsItem it)
        {
            if (Holders(r, it).Count > 0 || it.Bank != 0)
                return false;
            if (it.Kind == "flamingo")
                return false;
            Vector3 p = it.Pos;
            return p.Y > 0.6 && Math.Abs(p.X) < 4.2 && Math.Abs(p.Z) < 2.6;
        }

        /// <summary>game.gd:902-910 round_lines: the top three hauls ("name $n  ·  ..."), only while playing or after.</summary>
        public static List<string> RoundLines(YsState s, YsRoster r, string phase)
        {
            if (phase != "play" && phase != "post")
                return new List<string>();
            var ids = s.Stash.Keys();
            GdSort.Custom(ids, (a, b) => s.Stash[a] > s.Stash[b]);
            var parts = new List<string>();
            for (int i = 0; i < Math.Min(ids.Count, 3); i++)
                parts.Add(GdFormat.F("%s $%d", NameOf(r, ids[i]), s.Stash[ids[i]]));
            return parts.Count > 0 ? new List<string> { string.Join("  ·  ", parts) } : new List<string>();
        }

        /// <summary>game.gd:1015-1037 _steer: slide a walking direction along the tables and the pedestal.</summary>
        public static Vector3 Steer(Vector3 pos, Vector3 dir, Vector3 target)
        {
            var boxes = new List<(Vector3 C, Vector2 H)>();
            foreach (var tp in Tables)
                boxes.Add((tp, new Vector2((float)(TableSize.X * 0.5), (float)(TableSize.Z * 0.5))));
            boxes.Add((Pedestal, new Vector2(0.45f, 0.45f)));
            foreach (var bx in boxes)
            {
                Vector3 c = bx.C;
                Vector2 h = bx.H;
                var q = new Vector3((float)GdMath.Clamp(pos.X, c.X - h.X, c.X + h.X), 0f, (float)GdMath.Clamp(pos.Z, c.Z - h.Y, c.Z + h.Y));
                Vector3 toQ = q - new Vector3(pos.X, 0f, pos.Z);
                if (toQ.LengthGd() > 0.75 || toQ.LengthGd() < 0.01)
                    continue;
                Vector3 n = toQ.Normalized();
                double into = dir.Dot(n);
                if (into <= 0.0)
                    continue;
                Vector3 slide = dir - n * (float)into;
                if (slide.LengthGd() < 0.35)
                {
                    var tang = new Vector3(-n.Z, 0f, n.X);
                    Vector3 tt = target - pos;
                    slide = tang * (tang.Dot(tt) >= 0.0 ? 1.0f : -1.0f);
                }
                dir = slide.Normalized();
            }
            return dir;
        }

        // ------------------------------------------------------------------ card 91 (B)

        /// <summary>game.gd:193-242 setup_round without the labs: the old items, blankets and Barb go, the twists'
        /// times (rt * randf_range for HALF and rain), a blanket for everyone with a body, then the first restock.</summary>
        public static void SetupRound(YsState s, YsRoster r, double roundTime, GodotGlobalRandom g, Func<int> spawnEid)
        {
            foreach (var it in s.Items)
                s.Log.Add(new YsCall("despawn", it.Eid));
            s.Items.Clear();
            foreach (var kv in s.BlanketOf)
                s.Log.Add(new YsCall("despawn", kv.Value));
            s.BlanketOf.Clear();
            if (s.Barb != null)
                s.Log.Add(new YsCall("despawn", s.Barb.Eid));
            s.Barb = null;
            s.BarbState = "away";
            s.BarbTgt = 0;
            s.Blankets.Clear();
            s.Stash.Clear();
            s.HalfKind = "";
            s.RainT = -1.0;
            s.RainWarn = -1.0;
            s.Clock = 0.0;
            s.RestockT = RestockEvery;
            s.EvDone.Clear();
            double rt = roundTime;
            s.Ev = new YsEvents { Barb = rt * EvBarb };
            s.Ev.Half = rt * g.RandfRange(EvHalf[0], EvHalf[1]);
            s.Ev.Flamingo = rt * EvFlamingo;
            s.Ev.Rain = rt * g.RandfRange(EvRain[0], EvRain[1]);
            var ps = new List<YsBody>();
            foreach (int pid in r.Everyone)
                if (r.Bodies.TryGetValue(pid, out var pl))
                    ps.Add(pl);
            for (int i = 0; i < ps.Count; i++)
                GiveBlanket(s, ps[i], RingPos(i, ps.Count), spawnEid);
            Restock(s, r, 99, g, spawnEid);
        }

        /// <summary>game.gd:245-259 _give_blanket: the blanket (a new "blanket" prop, the old one despawned), $0, and
        /// the player next to it.</summary>
        public static void GiveBlanket(YsState s, YsBody p, Vector3 c, Func<int> spawnEid)
        {
            s.Blankets[p.Pid] = c;
            s.Stash[p.Pid] = 0;
            s.RoundPoints[p.Pid] = 0.0;
            if (s.BlanketOf.Has(p.Pid))
                s.Log.Add(new YsCall("despawn", s.BlanketOf[p.Pid]));
            int eid = spawnEid();
            s.Log.Add(new YsCall("blanket", eid, V: c + new Vector3(0f, 0.012f, 0f)));
            s.BlanketOf[p.Pid] = eid;
            s.Log.Add(new YsCall("respawn", p.Pid, V: c - c.Normalized() * 1.8f + GdVec.Up));
        }

        /// <summary>game.gd:387-394 spawn_item: a new item set down on pos_on (lifted by its HalfH + 0.03); half off if
        /// it is the HALF PRICE kind.</summary>
        public static YsItem SpawnItem(YsState s, string kind, Vector3 posOn, double yaw, Func<int> spawnEid)
        {
            var k = Kinds[kind];
            long value = k.Value;
            string name = k.Name;
            if (kind == s.HalfKind)
            {
                value = (long)Math.Ceiling(value * 0.5);
                name = GdFormat.F("%s (half off)", k.Name);
            }
            var it = new YsItem { Eid = spawnEid(), Kind = kind, Base = k.Name, Name = name, Value = value, Mass = k.Mass, Yaw = yaw,
                Pos = posOn + GdVec.Up * (float)(HalfH[kind] + 0.03) };
            s.Log.Add(new YsCall("spawn", it.Eid, V: it.Pos, X: value, Text: kind, Name: name));
            s.Items.Add(it);
            return it;
        }

        /// <summary>game.gd:426-439 _restock: fill up to k free table slots (Array.shuffle of the free ones, then per
        /// item PickKind and a yaw randf_range(-0.2, 0.2), guitars turned PI / 2).</summary>
        public static int Restock(YsState s, YsRoster r, int k, GodotGlobalRandom g, Func<int> spawnEid)
        {
            var free = new List<Vector3>();
            foreach (var sl in Slots())
                if (SlotFree(s, sl))
                    free.Add(sl);
            g.Shuffle(free);
            int made = 0;
            foreach (var sl in free)
            {
                if (made >= k)
                    break;
                string kind = PickKind(g);
                SpawnItem(s, kind, sl, (kind == "guitar" ? Math.PI * 0.5 : 0.0) + g.RandfRange(-0.2, 0.2), spawnEid);
                made += 1;
            }
            return made;
        }

        /// <summary>game.gd:442-447 _cleanup_items: drop items that broke.</summary>
        public static void CleanupItems(YsState s) => s.Items = s.Items.FindAll(it => !it.Dead);

        /// <summary>game.gd:456-484 _reprice: the item is replaced by one with a new price (holders let go and grab
        /// the new one; health, velocity, bank and raided_from carry over).</summary>
        public static YsItem Reprice(YsState s, YsRoster r, YsItem it, long value, string suffix, Func<int> spawnEid)
        {
            var holders = new List<YsBody>();
            foreach (var p in r.Bodies.Values())
            {
                if (p.Grab == it.Eid)
                {
                    holders.Add(p);
                    s.Log.Add(new YsCall("release", p.Pid));
                    p.Grab = 0;
                }
            }
            long v = Math.Max(1, value);
            string name = suffix != "" ? GdFormat.F("%s (%s)", it.Base, suffix) : it.Base;
            s.Items.Remove(it);
            s.Log.Add(new YsCall("despawn", it.Eid));
            var n = new YsItem { Eid = spawnEid(), Kind = it.Kind, Base = it.Base, Name = name, Value = v, Mass = it.Mass,
                Pos = it.Pos, Yaw = it.Yaw, Health = it.Health, Vel = it.Vel, Bank = it.Bank, RaidedFrom = it.RaidedFrom };
            s.Log.Add(new YsCall("spawn", n.Eid, V: n.Pos, X: v, Text: n.Kind, Name: name));
            s.Items.Add(n);
            foreach (var p in holders)
            {
                s.Log.Add(new YsCall("grab", p.Pid, n.Eid));
                p.Grab = n.Eid;
            }
            return n;
        }

        /// <summary>game.gd:549-567 round_tick without the labs: cleanup, snatches, drag, banking, bounds, the twists,
        /// Barb, the restock every RESTOCK_EVERY s, and in overtime the first one ahead wins.</summary>
        public static void RoundTick(YsState s, YsRoster r, double dt, bool overtime, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.Clock += dt;
            CleanupItems(s);
            SnatchTick(s, r);
            DragTick(s, r);
            BankTick(s, r);
            BoundsTick(s, r);
            EventsTick(s, r, dt, g, spawnEid);
            BarbTick(s, r, dt, g);
            s.RestockT -= dt;
            if (s.RestockT <= 0.0)
            {
                s.RestockT = RestockEvery;
                Restock(s, r, 1 + r.Everyone.Count / 2, g, spawnEid);
            }
            if (overtime)
                OvertimeCheck(s, r);
        }

        /// <summary>game.gd:570-586 _snatch_tick: two hands on one item: the newest grab (least grab_time) keeps it.</summary>
        public static void SnatchTick(YsState s, YsRoster r)
        {
            foreach (var it in s.Items)
            {
                var hs = Holders(r, it);
                if (hs.Count < 2)
                    continue;
                var keep = hs[0];
                foreach (var h in hs)
                    if (h.GrabTime < keep.GrabTime)
                        keep = h;
                foreach (var h in hs)
                {
                    if (h != keep)
                    {
                        s.Log.Add(new YsCall("release", h.Pid));
                        h.Grab = 0;
                        h.GrabLock = true;
                    }
                }
                ModeScoring.Bump(s.Snatches, keep.Pid);
                it.SnatchUntil = s.Clock + SnatchCd;
            }
        }

        /// <summary>game.gd:589-596 _drag_tick: carrying slows you down by weight (a "force").</summary>
        public static void DragTick(YsState s, YsRoster r)
        {
            foreach (var p in r.Bodies.Values())
            {
                var t = p.Grab != 0 ? s.Items.Find(x => x.Eid == p.Grab) : null;
                if (t == null || p.Knocked > 0.0)
                    continue;
                double k = GdMath.Clamp((t.Mass - 4.0) * DragPerKg, 0.0, DragMax);
                var hv = new Vector3(p.Vel.X, 0f, p.Vel.Z);
                s.Log.Add(new YsCall("force", p.Pid, V: -hv * (float)k * (float)p.Mass));
            }
        }

        /// <summary>game.gd:600-648 _bank_tick: what lies on a blanket counts for its owner (a steal if it was raided
        /// from someone else's), knocked-off things are raided, guarded blankets and fresh snatches can't be grabbed;
        /// Stash and RoundPoints follow.</summary>
        public static void BankTick(YsState s, YsRoster r)
        {
            var tot = new GdDict<int, long>();
            foreach (var kv in s.Blankets)
                tot[kv.Key] = 0;
            foreach (var it in s.Items)
            {
                int bank = it.Bank;
                var hs = Holders(r, it);
                int on = 0;
                if (hs.Count == 0)
                {
                    var hv = new Vector2(it.Vel.X, it.Vel.Z);
                    if (hv.LengthGd() < SettleV && hv.LengthGd() > 0.05 && BlanketAt(s, it.Pos) != 0)
                    {
                        it.Vel.X = (float)(it.Vel.X * 0.85);
                        it.Vel.Z = (float)(it.Vel.Z * 0.85);
                    }
                    if (it.Vel.LengthGd() < 3.0)
                        on = BlanketAt(s, it.Pos);
                }
                if (hs.Count > 0)
                {
                    int h = hs[0].Pid;
                    if (bank != 0 && h != bank)
                        it.RaidedFrom = bank;
                    else if (bank != 0)
                        it.RaidedFrom = 0;
                    it.Bank = 0;
                }
                else if (on != 0)
                {
                    if (bank != on)
                    {
                        int from = it.RaidedFrom;
                        if (from != 0 && from != on)
                        {
                            ModeScoring.Bump(s.Stolen, on, Worth(it));
                            s.Log.Add(new YsCall("say", Text: GdFormat.F("%s STOLE $%d", NameOf(r, on).ToUpperInvariant(), Worth(it))));
                            s.Log.Add(new YsCall("sfx", Text: "steal", X: 0.8));
                        }
                        it.Bank = on;
                        s.Log.Add(new YsCall("sfx", Text: "cash", X: GdMath.Clamp(0.5 + Worth(it) / 200.0, 0.5, 1.0)));
                        it.RaidedFrom = 0;
                    }
                    tot[on] = tot.Get(on, 0) + Worth(it);
                }
                else if (bank != 0 && it.Vel.LengthGd() >= 3.0)
                {
                }
                else if (bank != 0)
                {
                    it.RaidedFrom = bank;
                    it.Bank = 0;
                }
                if (bank != 0 && on == 0 && hs.Count == 0 && it.Vel.LengthGd() >= 3.0)
                    tot[bank] = tot.Get(bank, 0) + Worth(it);
                int b2 = it.Bank;
                bool locked = (b2 != 0 && Guarded(s, r, b2)) || s.Clock < it.SnatchUntil;
                if (locked != it.NoGrab)
                    it.NoGrab = locked;
            }
            s.Stash = tot;
            foreach (var kv in tot)
                s.RoundPoints[kv.Key] = kv.Value;
        }

        /// <summary>game.gd:651-661 _bounds_tick: items over the fence go; players over it go back to their blanket.</summary>
        public static void BoundsTick(YsState s, YsRoster r)
        {
            foreach (var it in new List<YsItem>(s.Items))
            {
                Vector3 p = it.Pos;
                if (Math.Abs(p.X) > Half + 0.4 || Math.Abs(p.Z) > Half + 0.4 || p.Y < -3.0)
                {
                    s.Items.Remove(it);
                    s.Log.Add(new YsCall("despawn", it.Eid));
                }
            }
            foreach (var p in r.Bodies.Values())
            {
                Vector3 q = p.Pos;
                if (Math.Abs(q.X) > Half + 0.6 || Math.Abs(q.Z) > Half + 0.6)
                {
                    Vector3 c = s.Blankets.Get(p.Pid, new Vector3(0f, 0f, 5f));
                    s.Log.Add(new YsCall("respawn", p.Pid, V: c * 0.8f + GdVec.Up));
                }
            }
        }

        /// <summary>game.gd:664-666 on_player_fell: back next to their blanket (no golden case).</summary>
        public static void OnPlayerFell(YsState s, YsBody p)
        {
            Vector3 c = s.Blankets.Get(p.Pid, new Vector3(0f, 0f, 5f));
            s.Log.Add(new YsCall("respawn", p.Pid, V: c * 0.8f + GdVec.Up));
        }

        /// <summary>game.gd:676-687 overtime_begin: a Golden Flamingo on the pedestal if there is none (yaw randf() *
        /// TAU), a full restock, "NEXT SALE WINS". Always true.</summary>
        public static bool OvertimeBegin(YsState s, YsRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.OtRounds += 1;
            bool hasF = false;
            foreach (var it in s.Items)
                if (it.Kind == "flamingo")
                    hasF = true;
            if (!hasF)
                SpawnItem(s, "flamingo", Pedestal + new Vector3(0f, (float)PedH, 0f), g.Randf() * Tau, spawnEid);
            Restock(s, r, 99, g, spawnEid);
            s.Log.Add(new YsCall("say", Text: "NEXT SALE WINS", Big: true));
            return true;
        }

        /// <summary>game.gd:690-707 _overtime_check: the first of the tied to pull ahead wins ("end").</summary>
        public static void OvertimeCheck(YsState s, YsRoster r)
        {
            long best = -1;
            int lead = 0;
            bool level = false;
            foreach (int pid in s.OtTied)
            {
                if (!r.Bodies.Has(pid))
                    continue;
                long v = s.Stash.Get(pid, 0);
                if (v > best)
                {
                    best = v;
                    lead = pid;
                    level = false;
                }
                else if (v == best)
                    level = true;
            }
            if (lead != 0 && !level)
                s.Log.Add(new YsCall("end", W: new List<int> { lead }));
        }

        /// <summary>game.gd:710-722 overtime_pick: the most banked over the match; still tied: round_mode's
        /// overtime_pick (round_mode.gd:153-165: the nearest to the pedestal, flat).</summary>
        public static List<int> OvertimePick(YsState s, YsRoster r, List<int> tied)
        {
            long best = -1;
            var o = new List<int>();
            foreach (int pid in tied)
            {
                if (!r.Bodies.Has(pid))
                    continue;
                long v = s.MatchBanked.Get(pid, 0) + s.Stash.Get(pid, 0);
                if (v > best)
                {
                    best = v;
                    o = new List<int> { pid };
                }
                else if (v == best)
                    o.Add(pid);
            }
            if (o.Count == 1)
                return o;
            var pool = o.Count > 0 ? o : tied;
            int bestPid = 0;
            double bd = double.PositiveInfinity;
            foreach (int pid in pool)
            {
                if (!r.Bodies.TryGetValue(pid, out var p))
                    continue;
                double d = new Vector2(p.Pos.X - Pedestal.X, p.Pos.Z - Pedestal.Z).LengthGd();
                if (d < bd)
                {
                    bd = d;
                    bestPid = pid;
                }
            }
            return bestPid != 0 ? new List<int> { bestPid } : new List<int>();
        }

        /// <summary>game.gd:736-747 timeout_winners: bank the round (best haul, match totals), then round_mode's
        /// (the most round points above 0, with a body); nobody: everyone with a blanket and a body.</summary>
        public static List<int> TimeoutWinners(YsState s, YsRoster r)
        {
            foreach (var kv in s.Stash)
            {
                s.BestHaul[kv.Key] = Math.Max(s.BestHaul.Get(kv.Key, 0), kv.Value);
                s.BankedTotal += kv.Value;
                s.MatchBanked[kv.Key] = s.MatchBanked.Get(kv.Key, 0) + kv.Value;
            }
            var w = new List<int>();
            if (s.RoundPoints.Count > 0)
            {
                double best = double.NegativeInfinity;
                foreach (var kv in s.RoundPoints)
                    best = Math.Max(best, kv.Value);
                foreach (var kv in s.RoundPoints)
                    if (kv.Value == best && best > 0 && r.Bodies.Has(kv.Key))
                        w.Add(kv.Key);
            }
            if (w.Count == 0)
                foreach (var kv in s.Blankets)
                    if (r.Bodies.Has(kv.Key))
                        w.Add(kv.Key);
            s.RoundWinners.Add(w.Count);
            return w;
        }

        /// <summary>game.gd:750-781 _events_tick: Barb arrives, HALF PRICE, the Golden Flamingo, the rain warning, the
        /// rain (its splash fx draw 4 randf_range every 0.2 s), and when it stops everything lying about goes soggy.</summary>
        public static void EventsTick(YsState s, YsRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            if (s.Clock >= s.Ev.Barb && !s.EvDone.Has("barb"))
            {
                s.EvDone["barb"] = true;
                SpawnBarb(s, spawnEid);
            }
            if (s.Clock >= s.Ev.Half && !s.EvDone.Has("half"))
            {
                s.EvDone["half"] = true;
                HalfPrice(s, r, g, spawnEid);
            }
            if (s.Clock >= s.Ev.Flamingo && !s.EvDone.Has("flamingo"))
            {
                s.EvDone["flamingo"] = true;
                var f = SpawnItem(s, "flamingo", Pedestal + new Vector3(0f, (float)PedH, 0f), g.Randf() * Tau, spawnEid);
                s.Log.Add(new YsCall("say", Text: GdFormat.F("GOLDEN COBRA  $%d", f.Value), Big: true));
            }
            if (s.Clock >= s.Ev.Rain - RainWarnT && !s.EvDone.Has("warn"))
            {
                s.EvDone["warn"] = true;
                s.RainWarn = RainWarnT;
                s.Log.Add(new YsCall("say", Text: GdFormat.F("SPRINKLERS IN %d!", (long)RainWarnT), Big: true));
            }
            if (s.Clock >= s.Ev.Rain && !s.EvDone.Has("rain"))
            {
                s.EvDone["rain"] = true;
                s.RainT = RainLen;
                s.Log.Add(new YsCall("say", Text: "SPRINKLERS!", Big: true));
            }
            if (s.RainWarn > 0.0)
                s.RainWarn -= dt;
            if (s.RainT > 0.0)
            {
                s.RainT -= dt;
                s.RainFx -= dt;
                if (s.RainFx <= 0.0)
                {
                    s.RainFx = 0.2;
                    for (int k = 0; k < 2; k++)
                    {
                        g.RandfRange(-Half, Half);
                        g.RandfRange(-Half, Half);
                    }
                }
                if (s.RainT <= 0.0)
                    SoakAll(s, r, spawnEid);
            }
        }

        /// <summary>game.gd:784-801 _half_price: one kind on the deck (not the flamingo; Array.shuffle of the kinds) is
        /// half off everywhere.</summary>
        public static void HalfPrice(YsState s, YsRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            var counts = new GdDict<string, long>();
            foreach (var it in s.Items)
                if (it.Kind != "" && it.Kind != "flamingo")
                    counts[it.Kind] = counts.Get(it.Kind, 0) + 1;
            if (counts.Count == 0)
                return;
            var ks = counts.Keys();
            g.Shuffle(ks);
            s.HalfKind = ks[0];
            int n = 0;
            foreach (var it in new List<YsItem>(s.Items))
            {
                if (it.Kind == s.HalfKind)
                {
                    Reprice(s, r, it, (long)Math.Ceiling(it.Value * 0.5), "half off", spawnEid);
                    n += 1;
                }
            }
            s.Halved += n;
            s.Log.Add(new YsCall("say", Text: GdFormat.F("HALF PRICE: %s", Kinds[s.HalfKind].Name.ToUpperInvariant()), Big: true));
        }

        /// <summary>game.gd:804-813 _soak: everything nobody holds and nobody banked goes soggy (x SOAK).</summary>
        public static void SoakAll(YsState s, YsRoster r, Func<int> spawnEid)
        {
            int n = 0;
            foreach (var it in new List<YsItem>(s.Items))
            {
                if (Holders(r, it).Count == 0 && it.Bank == 0)
                {
                    Reprice(s, r, it, (long)Math.Ceiling(it.Value * Soak), "soggy", spawnEid);
                    n += 1;
                }
            }
            s.Soaked += n;
            s.Rains += 1;
            if (n > 0)
                s.Log.Add(new YsCall("say", Text: GdFormat.F("WET x%d", n)));
        }

        /// <summary>game.gd:818-826 _spawn_barb: Barb at her gate ("barb" call), shopping after 1 s.</summary>
        public static void SpawnBarb(YsState s, Func<int> spawnEid)
        {
            s.Barb = new YsBarb { Eid = spawnEid(), Pos = Corner + new Vector3(0f, 0.85f, 0f) };
            s.Log.Add(new YsCall("barb", s.Barb.Eid, V: s.Barb.Pos));
            s.BarbState = "shop";
            s.BarbRest = 1.0;
            s.Log.Add(new YsCall("say", Text: "VINNIE THE FENCE!", Big: true));
        }

        /// <summary>game.gd:829-886 _barb_tick: Barb walks to the nearest thing for sale (a random one of the nearest
        /// three after she got stuck: randi() % 3), buys it after BARB_BUY_T ("SOLD", despawn), rests, and heads for
        /// her gate in the rain. The walk is a "barb_force" (unless someone holds her) and her turn AngVel.</summary>
        public static void BarbTick(YsState s, YsRoster r, double dt, GodotGlobalRandom g)
        {
            var barb = s.Barb;
            if (barb == null)
                return;
            Vector3 pos = barb.Pos;
            Vector3 goal = pos;
            YsItem? tgt = s.BarbTgt != 0 ? s.Items.Find(x => x.Eid == s.BarbTgt) : null;
            if (s.RainT > 0.0 || s.RainWarn > 0.0)
            {
                goal = Corner;
                s.BarbTgt = 0;
                tgt = null;
            }
            else
            {
                s.BarbRest -= dt;
                if (s.BarbTgt != 0 && (tgt == null || !OnTable(r, tgt)))
                {
                    s.BarbTgt = 0;
                    tgt = null;
                    s.BarbBuy = 0.0;
                }
                if (pos.DistanceTo(s.BarbLast) > 0.4)
                {
                    s.BarbLast = pos;
                    s.BarbMoved = s.Clock;
                }
                else if (tgt != null && s.Clock - s.BarbMoved > 3.0 && s.BarbBuy <= 0.0)
                {
                    s.BarbTgt = 0;
                    tgt = null;
                    s.BarbMoved = s.Clock;
                    s.BarbRest = 0.3;
                    s.BarbSkip = true;
                }
                if (tgt == null && s.BarbRest <= 0.0)
                {
                    var cands = new List<YsItem>();
                    foreach (var it in s.Items)
                        if (OnTable(r, it))
                            cands.Add(it);
                    GdSort.Custom(cands, (a, b) => a.Pos.DistanceTo(pos) < b.Pos.DistanceTo(pos));
                    if (cands.Count > 0)
                    {
                        tgt = s.BarbSkip ? cands[(int)Math.Min(cands.Count - 1, g.Randi() % 3)] : cands[0];
                        s.BarbTgt = tgt.Eid;
                    }
                    s.BarbSkip = false;
                }
                if (tgt != null)
                    goal = tgt.Pos;
            }
            Vector3 to = goal - pos;
            to.Y = 0f;
            var hv = new Vector3(barb.Vel.X, 0f, barb.Vel.Z);
            Vector3 want = to.LengthGd() > 0.9 ? Steer(pos, to.Normalized(), goal) * (float)BarbSpeed : Vector3.Zero;
            if (barb.Grabbers <= 0)
                s.Log.Add(new YsCall("barb_force", V: (want - hv) * 6.0f * (float)barb.Mass));
            if (to.LengthGd() > 0.3)
            {
                double yaw = Math.Atan2(to.X, to.Z);
                double err = GdMath.Wrapf(yaw - barb.Yaw, -Math.PI, Math.PI);
                barb.AngVel = new Vector3(0f, (float)(err * 5.0), 0f);
            }
            barb.State = tgt != null ? 1 : 0;
            if (tgt != null && to.LengthGd() < 1.5)
            {
                s.BarbBuy += dt;
                if (s.BarbBuy >= BarbBuyT)
                {
                    s.Log.Add(new YsCall("say", Text: GdFormat.F("SOLD  $%d", Worth(tgt))));
                    s.Items.Remove(tgt);
                    s.Log.Add(new YsCall("despawn", tgt.Eid));
                    s.BarbBought += 1;
                    s.BarbTgt = 0;
                    s.BarbBuy = 0.0;
                    s.BarbRest = BarbRestT;
                }
            }
        }
    }
}
