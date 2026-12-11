using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// The game and net side of Lunch Wars as lunch_wars.gd sees it (P4-LW-01, the rules part): game.spawn / despawn /
    /// fx / inputs / players_by_peer / entities, Net.players / is_bot / lab / my_id, buttons.flash, the shop RPC and
    /// mode.gd's pname_of. ILunchHost is the other side: the mode as the heroes see it (LunchRules implements it in
    /// LW-26). The exporter's fake game records the calls that change something.
    /// </summary>
    public interface ILunchEngine
    {
        // Net
        int NetPlayerCount { get; }
        bool NetHas(int pid);
        bool IsBot(int pid);
        string Lab { get; }
        /// <summary>The LW_FULL environment variable is set (whole bot matches for balance passes).</summary>
        bool LwFull { get; }
        int MyId { get; }
        /// <summary>scripts/bots.gd on(): the yard's BOTS box.</summary>
        bool BotsOn();
        /// <summary>mode.gd pname_of: Net's name, else the body's, else "someone".</summary>
        string BasePnameOf(int pid);
        // game
        ILunchBody? PlayerByPeer(int pid);
        /// <summary>A player body's team as the client sees it (p.team), -1 if no body.</summary>
        int BodyTeam(int pid);
        /// <summary>game.spawn(kind, pos, data): the new entity's eid (a "player" spawn makes the body).</summary>
        int Spawn(string kind, Vector3 pos, GdDict<string, object?> data);
        void Despawn(int eid);
        /// <summary>game.entities.get(eid).global_position, null if gone.</summary>
        Vector3? EntityPos(int eid);
        void EraseInput(int pid);
        void Fx(string kind, Vector3 pos, double size);
        // buttons / the shop
        void Flash(int pid, string mode, string bid, string text);
        /// <summary>The SNACK SHACK opens here (pid == my_id): _c_shop().</summary>
        void ShopLocal();
        /// <summary>The SNACK SHACK opens on pid's client: rpc_id(pid, "_c_shop").</summary>
        void ShopRpc(int pid);
    }

    /// <summary>A bot slot's brain (lunch_wars.gd s.brain): the keys read so far (more come with the bot cards).</summary>
    public sealed class LunchBrain
    {
        public double? PickAt;
    }

    /// <summary>A team slot (lunch_wars.gd slots[t][i]): {pid, bot, name, wallet, inc, body, brain, send_t}.</summary>
    public sealed class LunchSlot
    {
        public int Pid;
        public bool Bot;
        public string Name = "";
        public double Wallet;
        public double Inc;
        public bool Body;
        public LunchBrain Brain = new LunchBrain();
        public double SendT;
    }

    /// <summary>A kid in the client state (_cs.kids[pid]): its hero.</summary>
    public sealed class LunchCsKid
    {
        public int H = -1;
    }

    /// <summary>
    /// The client state (lunch_wars.gd _cs) as far as the buttons and LEDs read it: pick, clk, kids, me.w, boss, broken,
    /// q, wave. null = empty (not received yet). The wire cards (LW-27) fill it.
    /// </summary>
    public sealed class LunchCs
    {
        public bool Pick;
        public double Clk;
        public GdDict<int, LunchCsKid> Kids = new GdDict<int, LunchCsKid>();
        /// <summary>me.w (absent = 0).</summary>
        public long MeW;
        public double[][] Boss = { new double[2], new double[2] };
        public bool[][] Broken = { new bool[2], new bool[2] };
        public long[][] Q = { new long[2], new long[2] };
        public double Wave;
    }

    /// <summary>A toy kind (UNITS / WAVE_* / TURRET). The optional flags are false / null when the key is absent.</summary>
    public sealed record LunchUnit
    {
        public string Name { get; init; } = "";
        public long Hp { get; init; }
        public long Dmg { get; init; }
        public string Atk { get; init; } = "";
        public string Arm { get; init; } = "";
        public double Spd { get; init; }
        public double Rng { get; init; }
        public double Cd { get; init; }
        public long Mass { get; init; }
        public Vector3 Size { get; init; }
        public long Sup { get; init; }
        public long Gold { get; init; }
        public long Xp { get; init; }
        public bool Ranged { get; init; }
        public bool Once { get; init; }
        public bool Small { get; init; }
        public bool Hop { get; init; }
        public bool Boss { get; init; }
        public bool Hug { get; init; }
        public bool Magnet { get; init; }
        public bool Stomp { get; init; }
        public bool Glue { get; init; }
        public bool Mega { get; init; }
        public bool Turret { get; init; }
        public double? Heal { get; init; }
        public double? Fly { get; init; }
    }

    /// <summary>A SEND (TOY CHEST button): units = [[look, tier, count]], cost, inc (allowance a tick for good), at (unlock clock).</summary>
    public sealed record LunchSend
    {
        public string Key { get; init; } = "";
        public string Name { get; init; } = "";
        public int[][] Units { get; init; } = Array.Empty<int[]>();
        public long Cost { get; init; }
        public long Inc { get; init; }
        public double At { get; init; }
    }

    /// <summary>A tower spot (TOWERS): where, lane (-1 = the clubhouse), kind.</summary>
    public sealed record LunchTowerDef(Vector2 Pos, int Lane, string Kind);

    /// <summary>A clubhouse wall slot (_wall_layout): centre, size, the door.</summary>
    public sealed record LunchWallSlot(Vector2 Pos, Vector3 Size, bool Door);

    /// <summary>An LED text: the text and its colour.</summary>
    public sealed record LunchLed(string Text, Rgba Color);
}
