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
            ["radio"] = new YsKind("Radio", 15, 3.0, 0.6, 3),
            ["plant"] = new YsKind("Potted plant", 10, 3.0, 1.0, 2),
            ["gnome"] = new YsKind("Gnome", 20, 8.0, 0.0, 3),
            ["lamp"] = new YsKind("Lamp", 30, 6.0, 0.8, 3),
            ["guitar"] = new YsKind("Guitar", 40, 5.0, 0.6, 2),
            ["speaker"] = new YsKind("Speaker", 35, 10.0, 0.5, 2),
            ["tv"] = new YsKind("TV", 90, 18.0, 0.5, 2),
            ["balloon"] = new YsKind("Helium balloon", 5, 0.5, 0.0, 1),
            ["flamingo"] = new YsKind("Golden Flamingo", 120, 14.0, 0.0, 0),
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
            throw new NotImplementedException();
        }

        /// <summary>game.gd:184-185 round_spawn. <paramref name="everyoneCount"/> = everyone().size().</summary>
        public static Vector3 RoundSpawn(int i, int everyoneCount) => throw new NotImplementedException();

        /// <summary>game.gd:270-286 free_blanket_spot: the ring spot furthest from every blanket (the inner ring too once
        /// the outer one is under BL_GAP).</summary>
        public static Vector3 FreeBlanketSpot(YsState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:310-314 _nm: the roster name, else the body's name if not empty, else "someone".</summary>
        public static string NameOf(YsRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:397-405 _pick_kind: a weighted draw (one randi()).</summary>
        public static string PickKind(GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:410-415 _slots: every table slot (on-table positions).</summary>
        public static List<Vector3> Slots()
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:418-422 _slot_free</summary>
        public static bool SlotFree(YsState s, Vector3 slot)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:450-451 worth: value x health, truncated.</summary>
        public static long Worth(YsItem it) => throw new NotImplementedException();

        /// <summary>game.gd:497-502 _holders: the players holding it, in players() order.</summary>
        public static List<YsBody> Holders(YsRoster r, YsItem it)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:505-512 _blanket_at: whose blanket a point is on (0 = none).</summary>
        public static int BlanketAt(YsState s, Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:515-521 _guarded: the owner stands on their blanket, on their feet.</summary>
        public static bool Guarded(YsState s, YsRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:889-897 _on_table: still for sale (on a table or the pedestal, nobody holding it, not banked,
        /// not the flamingo).</summary>
        public static bool OnTable(YsRoster r, YsItem it)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:902-910 round_lines: the top three hauls ("name $n  ·  ..."), only while playing or after.</summary>
        public static List<string> RoundLines(YsState s, YsRoster r, string phase)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1015-1037 _steer: slide a walking direction along the tables and the pedestal.</summary>
        public static Vector3 Steer(Vector3 pos, Vector3 dir, Vector3 target)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 91 (B)

        /// <summary>game.gd:193-242 setup_round without the labs: the old items, blankets and Barb go, the twists'
        /// times (rt * randf_range for HALF and rain), a blanket for everyone with a body, then the first restock.</summary>
        public static void SetupRound(YsState s, YsRoster r, double roundTime, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:245-259 _give_blanket: the blanket (a new "blanket" prop, the old one despawned), $0, and
        /// the player next to it.</summary>
        public static void GiveBlanket(YsState s, YsBody p, Vector3 c, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:387-394 spawn_item: a new item set down on pos_on (lifted by its HalfH + 0.03); half off if
        /// it is the HALF PRICE kind.</summary>
        public static YsItem SpawnItem(YsState s, string kind, Vector3 posOn, double yaw, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:426-439 _restock: fill up to k free table slots (Array.shuffle of the free ones, then per
        /// item PickKind and a yaw randf_range(-0.2, 0.2), guitars turned PI / 2).</summary>
        public static int Restock(YsState s, YsRoster r, int k, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:442-447 _cleanup_items: drop items that broke.</summary>
        public static void CleanupItems(YsState s) => throw new NotImplementedException();

        /// <summary>game.gd:456-484 _reprice: the item is replaced by one with a new price (holders let go and grab
        /// the new one; health, velocity, bank and raided_from carry over).</summary>
        public static YsItem Reprice(YsState s, YsRoster r, YsItem it, long value, string suffix, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:549-567 round_tick without the labs: cleanup, snatches, drag, banking, bounds, the twists,
        /// Barb, the restock every RESTOCK_EVERY s, and in overtime the first one ahead wins.</summary>
        public static void RoundTick(YsState s, YsRoster r, double dt, bool overtime, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:570-586 _snatch_tick: two hands on one item: the newest grab (least grab_time) keeps it.</summary>
        public static void SnatchTick(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:589-596 _drag_tick: carrying slows you down by weight (a "force").</summary>
        public static void DragTick(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:600-648 _bank_tick: what lies on a blanket counts for its owner (a steal if it was raided
        /// from someone else's), knocked-off things are raided, guarded blankets and fresh snatches can't be grabbed;
        /// Stash and RoundPoints follow.</summary>
        public static void BankTick(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:651-661 _bounds_tick: items over the fence go; players over it go back to their blanket.</summary>
        public static void BoundsTick(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:664-666 on_player_fell: back next to their blanket (no golden case).</summary>
        public static void OnPlayerFell(YsState s, YsBody p)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:676-687 overtime_begin: a Golden Flamingo on the pedestal if there is none (yaw randf() *
        /// TAU), a full restock, "NEXT SALE WINS". Always true.</summary>
        public static bool OvertimeBegin(YsState s, YsRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:690-707 _overtime_check: the first of the tied to pull ahead wins ("end").</summary>
        public static void OvertimeCheck(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:710-722 overtime_pick: the most banked over the match; still tied: round_mode's
        /// overtime_pick (round_mode.gd:153-165: the nearest to the pedestal, flat).</summary>
        public static List<int> OvertimePick(YsState s, YsRoster r, List<int> tied)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:736-747 timeout_winners: bank the round (best haul, match totals), then round_mode's
        /// (the most round points above 0, with a body); nobody: everyone with a blanket and a body.</summary>
        public static List<int> TimeoutWinners(YsState s, YsRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:750-781 _events_tick: Barb arrives, HALF PRICE, the Golden Flamingo, the rain warning, the
        /// rain (its splash fx draw 4 randf_range every 0.2 s), and when it stops everything lying about goes soggy.</summary>
        public static void EventsTick(YsState s, YsRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:784-801 _half_price: one kind on the deck (not the flamingo; Array.shuffle of the kinds) is
        /// half off everywhere.</summary>
        public static void HalfPrice(YsState s, YsRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:804-813 _soak: everything nobody holds and nobody banked goes soggy (x SOAK).</summary>
        public static void SoakAll(YsState s, YsRoster r, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:818-826 _spawn_barb: Barb at her gate ("barb" call), shopping after 1 s.</summary>
        public static void SpawnBarb(YsState s, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:829-886 _barb_tick: Barb walks to the nearest thing for sale (a random one of the nearest
        /// three after she got stuck: randi() % 3), buys it after BARB_BUY_T ("SOLD", despawn), rests, and heads for
        /// her gate in the rain. The walk is a "barb_force" (unless someone holds her) and her turn AngVel.</summary>
        public static void BarbTick(YsState s, YsRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }
    }
}
