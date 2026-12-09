using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PatioPanic
{
    /// <summary>
    /// games/patio_panic/game.gd, the pure parts (cards 82 and 83): the deck grid, the colour calls (pick, squeeze,
    /// the calm / warn / drop / rise cycle), the position judgement, board states, splash-outs, the lounge, the round
    /// end, overtime, the light bump and the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static / _scenery / _flag_spots, board and flag entities
    /// (_board_parts, _shape_parts, _set_flags: a "flags" call; _reskin: a "reskin" call), board transforms while they
    /// shake / fall / rise (from TState / TT and the server clock), _flag's tint (Lit), splash fx, server_tick wiring
    /// (bot inputs, then the round machine, then TilesTick, BumpTick, PendingTick), voice_fx's base case, labs,
    /// extra_results (award lines over ShovesIn / Survived / FirstIn), prompt_for. Global randomness comes in as a
    /// GodotGlobalRandom; every draw the GDScript makes is kept (the creak's pitch too).
    /// </summary>
    public static class PatioRules
    {
        /// <summary>game.gd:60 board size.</summary>
        public const double T = 2.0;
        /// <summary>game.gd:61</summary>
        public const double BoardH = 0.25;
        /// <summary>game.gd:62 half size of the pool.</summary>
        public const double PoolH = 9.6;
        /// <summary>game.gd:63</summary>
        public const double WaterY = -1.3;
        /// <summary>game.gd:64</summary>
        public const double FloorY = -3.2;
        /// <summary>game.gd:65 where dropped boards wait (under the water).</summary>
        public const double DownY = -3.8;
        /// <summary>game.gd:66 player centre below this = in the water.</summary>
        public const double OutY = -0.4;
        /// <summary>game.gd:67 how long the dropped boards stay down.</summary>
        public const double DownHold = 1.8;
        /// <summary>game.gd:68</summary>
        public const double Rise = 1.1;
        /// <summary>game.gd:69 boards fall faster than people, so you drop off them.</summary>
        public const double FallG = 16.0;
        /// <summary>game.gd:70 splash, then you're sent to the lounge.</summary>
        public const double OutDelay = 1.0;
        /// <summary>game.gd:71</summary>
        public static readonly Vector3 Lounge = new Vector3(0f, 0.0f, (float)(PoolH + 4.0));
        /// <summary>game.gd:72-75 the colour names (the colours themselves are engine side).</summary>
        public static readonly string[] ColNames = { "RED", "BLUE", "GREEN", "PURPLE", "PINK", "WHITE" };
        /// <summary>game.gd:76 the stock slap: facing * 6 + up * 2.5 (m/s).</summary>
        public const double SlapV = 6.0;
        /// <summary>game.gd:77</summary>
        public const double SlapUp = 2.5;
        /// <summary>game.gd:78 the light bump's glide starts at this speed (m/s) ...</summary>
        public const double BumpV = 5.5;
        /// <summary>game.gd:79 ... and eases to nothing over this long.</summary>
        public const double BumpT = 0.7;
        /// <summary>game.gd:80 a little hop (m/s).</summary>
        public const double BumpUp = 1.0;
        /// <summary>game.gd:81 a bump never carries you closer than this to the deck edge.</summary>
        public const double EdgeKeep = 0.5;
        /// <summary>game.gd:83 this long after the drop, anyone not over a called board that's up is out.</summary>
        public const double JudgeT = 0.5;
        /// <summary>game.gd:84 from here every call leaves only SQUEEZE_SAFE boards of the colour.</summary>
        public const double SqueezeAt = 40.0;
        /// <summary>game.gd:85</summary>
        public const int SqueezeSafe = 2;
        /// <summary>game.gd:86 overtime: one safe board a call, and quick calls.</summary>
        public const double OtWarn = 1.2;
        /// <summary>game.gd:87</summary>
        public const double OtCalm = 0.6;
        /// <summary>game.gd:89 a shape per colour.</summary>
        public static readonly string[] Shapes = { "circle", "square", "plus", "diamond", "ring", "bars" };
        /// <summary>game.gd:90-91</summary>
        public static readonly string[] BotNames = { "Noodle", "Floatie", "Cannonball", "Chlorine", "Lifeguard", "Belly Flop",
            "Sunscreen", "Goggles", "Splash", "Towel", "Deep End", "Inflatable", "Snorkel", "Dive", "Ripple" };
        /// <summary>game.gd:133 _init round_time.</summary>
        public const double RoundTime = 60.0;
        /// <summary>game.gd:137 _init kill_y.</summary>
        public const double KillY = -8.0;

        const double Tau = Math.PI * 2.0;

        // ------------------------------------------------------------------ card 82 (A)

        /// <summary>game.gd:224-232 _grid_for: boards per side for n players.</summary>
        public static int GridFor(int n)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:235-238 _headcount: players about to play. <paramref name="netPlayers"/> = Net.players.size().</summary>
        public static int Headcount(bool suddenDeath, int roundN, int everyoneCount, int netPlayers)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:241-245 _tile_pos: the centre of board i (top at y = 0).</summary>
        public static Vector3 TilePos(int grid, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:248-254 _tile_at: the board under p, -1 off the deck.</summary>
        public static int TileAt(int grid, Vector3 p)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:307-312 round_spawn: a ring on the deck. <paramref name="everyoneCount"/> = everyone().size(),
        /// <paramref name="headcount"/> = _headcount().</summary>
        public static Vector3 RoundSpawn(int i, int everyoneCount, int headcount)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:393-394 colours_now: 4 colours, a new one every 3 calls, up to 6.</summary>
        public static int ColoursNow(int k) => throw new NotImplementedException();

        /// <summary>game.gd:397-398 warn_time</summary>
        public static double WarnTime(int k) => throw new NotImplementedException();

        /// <summary>game.gd:401-402 calm_time</summary>
        public static double CalmTime(int k) => throw new NotImplementedException();

        /// <summary>game.gd:825-826 _hash01</summary>
        public static double Hash01(double a) => throw new NotImplementedException();

        /// <summary>game.gd:728-729 overtime_center: the last safe board of an overtime squeeze, else the middle.</summary>
        public static Vector3 OvertimeCenter(PpState s) => throw new NotImplementedException();

        /// <summary>game.gd:705-711 voice_fx: "muffled" while in the water (true here); otherwise the base voice_fx.</summary>
        public static bool InWater(Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:741-742 bench_spot (and _to_lounge's spot): somewhere in the lounge. Two draws, x then z.</summary>
        public static Vector3 LoungeSpot(GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:405-423 _pick_call: a colour in play that's on the deck and not the last call (later calls:
        /// one of the two scarcest); one randi() for the pick (none when there is no option).</summary>
        public static int PickCall(PpState s, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:536-558 _squeeze: leave only <paramref name="keep"/> boards of the called colour up (nearest
        /// the middle); the rest are reskinned another colour (one randi() each). No such board: the up board nearest
        /// the middle takes the colour first.</summary>
        public static void Squeeze(PpState s, int keep, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:637-641 _reskin: board i becomes colour ci (a new entity at pos: a "reskin" call; its Lit is 0).</summary>
        public static void Reskin(PpState s, int i, int ci, Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:832-891 bot_input: head for the nearest safe board once the call is in (after a reaction
        /// time while it warns; sometimes the second nearest), sprint when far, shove a neighbour while boards are
        /// down. <paramref name="skill"/> = BotBrain.skill(pid). Null = no body.</summary>
        public static InputFrame? BotInput(PpState s, int pid, double t, string phase, PpRoster roster, double skill)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:757-763 on_slap: remember the shove, then the light bump.</summary>
        public static void OnSlap(PpState s, PpBody a, PpBody b)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:766-775 _light_bump: take the stock slap's impulse back, a little hop, stand them up, start
        /// the glide. Two "imp" calls (per unit mass).</summary>
        public static void LightBump(PpState s, PpBody a, PpBody b)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:778-800 _bump_tick: the glide, easing off over BUMP_T, never out past the deck edge.</summary>
        public static void BumpTick(PpState s, double dt, PpRoster roster)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 83 (B)

        /// <summary>game.gd:315-374 setup_round without the labs and entities: the grid for the headcount, the deal
        /// (a bag of i % colours, Array.shuffle on the global generator), boards up, flags idle (a "flags" -1 call),
        /// the cycle reset, everyone's eliminated flag cleared. <paramref name="netPlayers"/> = Net.players.size().</summary>
        public static void SetupRound(PpState s, PpRoster roster, int roundN, bool suddenDeath, int netPlayers, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:452-473 round_tick without the labs: the clock, the call cycle, the judgement, splash-outs,
        /// then the round end ("end" call) when one or nobody is dry (several in together: OvertimePick).</summary>
        public static void RoundTick(PpState s, double dt, bool overtime, PpRoster roster, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:476-533 _cycle_tick: calm -&gt; (call: the other boards shake, the flags, "RED!", a creak
        /// with a random pitch) warn -&gt; (they fall, the judgement clock starts) drop -&gt; (they rise) rise -&gt; (the
        /// dry survive a call) calm.</summary>
        public static void CycleTick(PpState s, double dt, bool overtime, PpRoster roster, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:561-575 _judge_tick: JUDGE_T after the drop, everyone dry not over a called board that's up
        /// splashes out.</summary>
        public static void JudgeTick(PpState s, double dt, PpRoster roster)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:578-609 _tiles_tick, the state part (transforms are engine side): shaking boards blink
        /// (Lit), falling ones reach DOWN_Y and are reskinned (one randi() % colours_now(calls + 1)) and wait, rising
        /// ones come up after RISE. Off "play" mid-call: ResetBoards.</summary>
        public static void TilesTick(PpState s, double dt, string phase, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:612-623 _reset_boards: shaking boards back up, sunk ones rise, the cycle back to calm,
        /// flags idle.</summary>
        public static void ResetBoards(PpState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:626-634 _flag: the board's net_flags (Lit) = on ? 1 : 0.</summary>
        public static void Flag(PpState s, int i, bool on)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:644-651 _pending_tick: the splashed go to the lounge after OUT_DELAY.</summary>
        public static void PendingTick(PpState s, double dt, PpRoster roster, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:654-656 _to_lounge: respawn in the lounge, eliminated.</summary>
        public static void ToLounge(PpState s, PpBody p, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:659-666 _out_tick: in the water or off the deck = splash.</summary>
        public static void OutTick(PpState s, PpRoster roster)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:669-684 _splash_out: out, pending for the lounge, first-in and shoved-in credits, the call.</summary>
        public static void SplashOut(PpState s, PpBody p, PpRoster roster)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:687-693 pname_of: the roster name, else the body's name if not empty, else "someone".</summary>
        public static string PNameOf(PpRoster roster, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:696-701 alive_ids: everyone not out who has a body. (timeout_winners :714-716 is the same.)</summary>
        public static List<int> AliveIds(PpState s, PpRoster roster)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:721-725 overtime_begin: count it; a calm wait shortens to 0.3 s. Always true.</summary>
        public static bool OvertimeBegin(PpState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>round_mode.gd:153-165 overtime_pick: of the tied, the one nearest OvertimeCenter (flat), else none.</summary>
        public static List<int> OvertimePick(PpState s, PpRoster roster, List<int> tied)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:745-748 on_player_fell: out (while playing) and to the lounge.</summary>
        public static void OnPlayerFell(PpState s, PpBody p, string phase, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:751-754 on_player_spawned: joined mid-round = out, watches from the lounge.</summary>
        public static void OnPlayerSpawned(PpState s, PpBody p, int roundN, string phase, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }
    }
}
