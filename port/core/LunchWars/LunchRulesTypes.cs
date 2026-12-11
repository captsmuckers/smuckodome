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

        // ---- the world (LW-12..19)
        /// <summary>mode.gd players(): every live player body, in players_by_peer order.</summary>
        IReadOnlyList<ILunchBody> Players();
        /// <summary>game.entities.get(eid) as a body (toys, towers, wall pieces, lunch boxes, panels); null if gone.</summary>
        ILunchBody? Entity(int eid);
        /// <summary>An entity's status state (the HP bar / lunch label): <c>e.state = s</c>.</summary>
        void SetState(int eid, int state);
        /// <summary>A broken wall piece comes loose: <c>freeze = false</c>, no more "nograb".</summary>
        void Loosen(int eid);
        /// <summary>How many kids hold this entity (the "grabbers" meta).</summary>
        int Grabbers(int eid);
        /// <summary>The kid lets go of what it holds (<c>p._release()</c>).</summary>
        void Release(ILunchBody p);
        /// <summary>mode.gd respawn(p, at): moved there, at rest.</summary>
        void Respawn(ILunchBody p, Vector3 at);
        /// <summary>mode.gd reset_prop: the prop back at pos, at rest.</summary>
        void ResetProp(int eid, Vector3 pos);
        void Announce(string text, bool big);
        // spawns: the logic is the rules', the look is the engine's (LW-29)
        int SpawnPiece(int t, int i, Vector3 pos, Vector3 size, bool door);
        int SpawnLunch(int t, Vector3 pos);
        int SpawnTower(int t, int i, string kind, Vector3 pos);
        int SpawnToy(int t, int look, LunchUnit u, Vector3 pos, LunchToyExtra extra, int owner);
        /// <summary>KEV's FORT TIME: one cardboard panel at pos, turned yaw about UP.</summary>
        int SpawnFortPanel(int t, Vector3 pos, double yaw);
        // the net relays (lunch_wars.gd sfx / team_cue / cue_to / coin_fx / shot_fx / zone_fx / line_fx / hit_fx / the
        // _c_feed and _c_callout broadcasts / on_cast): the messages are LW-31's, the sounds LW-39's
        void Sfx(string ev, Vector3 at, double size, double pitch, int team, int byPid);
        void TeamCue(int t, string ev, double vol);
        void CueTo(int pid, string ev, double vol);
        void CoinFx(int pid, Vector3 at, long amount, bool lastHit);
        void ShotFx(Vector3 from, Vector3 to, double dur, string kind);
        void ZoneFx(Vector3 pos, double r, double dur, string kind);
        void LineFx(Vector3 from, Vector3 to, double width, double dur, string kind);
        void HitFx(int kind, int id, Vector3 at, long amount, int flags, int byPid, int victim);
        void Feed(string kind, string an, int ah, string bn, int bh, int team);
        void Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim);
        void OnCast(int pid, int slot);

        // ---- bots and pings (LW-20..25)
        /// <summary>game.inputs[pid].b (0 if none): the heroes read casts and attacks from it (LW-26).</summary>
        long InputButtons(int pid);
        /// <summary>game.inputs[pid].a, null if none.</summary>
        Vector3? InputAim(int pid);
        /// <summary>game.inputs[pid].o (the camera's origin), null if none.</summary>
        Vector3? InputOrigin(int pid);
        /// <summary>A bot's aim: game.inputs[pid].a = aim (the rest kept).</summary>
        void SetInputAim(int pid, Vector3 aim);
        /// <summary>A bot's controls this frame: game.inputs[pid] = {m, r, a, b}.</summary>
        void SetInputs(int pid, Vector2 m, Vector2 r, Vector3 a, long b);
        /// <summary>world_buttons pos_of(key): the button's press point, INF if there's no such button.</summary>
        Vector3 ButtonPos(string key);
        /// <summary>world_buttons spot_for(key, back): where to stand to press it, INF if none.</summary>
        Vector3 ButtonSpot(string key, double back);
        /// <summary>world_buttons press(pid, tid, bid): "" = pressed, else why not.</summary>
        string ButtonPress(int pid, string tid, string bid);
        /// <summary>A ping on this machine's HUD (the host's own kid).</summary>
        void ShowPingLocal(int kind, Vector3 at, int byPid);
        /// <summary>A ping to one remote kid (_c_ping).</summary>
        void PingRpc(int to, int kind, Vector3 at, int byPid);

        // ---- the toys' steering (the physics half is the engine's)
        /// <summary>Where an entity faces: <c>-global_basis.z</c>.</summary>
        Vector3 EntityForward(int eid);
        /// <summary>The turn toward where a toy walks: <c>angular_velocity.y = rate</c>.</summary>
        void SetYawRate(int eid, double rate);

        // ---- the jungle
        /// <summary>A camp monster's body (its look is the engine's): the new eid.</summary>
        int SpawnCampToy(int ci, LunchUnit u, Vector3 pos);
    }

    /// <summary>
    /// A bot slot's brain (lunch_wars.gd s.brain), key for key: null = the key isn't there yet (the GDScript adds them
    /// as it goes). Tgt / Foe can hold a null on purpose: Has* says the key is there. Ping: HasPing with a null Ping is
    /// the emptied {}. Wall: Vector3 INF is a value ("no wall").
    /// </summary>
    public sealed class LunchBrain
    {
        public double? PickAt;
        public double? Think;
        public Vector3? Goal;
        public string? Do;
        public bool HasTgt;
        public ILunchBody? Tgt;
        public long? Pb;
        public double? Front;
        public double? AbT;
        public double? ShopT;
        public double? SendT;
        public bool HasFoe;
        public ILunchBody? Foe;
        public bool? Chase;
        public bool? Sieging;
        public bool? Healing;
        public bool? Inside;
        public int? Held;
        public double? CarrySince;
        public GdDict<int, double>? RepSkip;
        public int? Piece;
        public double? RepSince;
        public string? Key;
        public double? PressUntil;
        public string? Pressed;
        public Vector3? Wall;
        public double? Stuck;
        public double? SideT;
        public Vector2? Side;
        public bool HasPing;
        public LunchPing? Ping;

        public void SetTgt(ILunchBody? b) { HasTgt = true; Tgt = b; }
        public void SetFoe(ILunchBody? b) { HasFoe = true; Foe = b; }
    }

    /// <summary>A bot's answer to a person's ping (brain.ping): where, what, until when, when it got there (-1 not yet).</summary>
    public sealed class LunchPing
    {
        public Vector3 At;
        public string Kind = "";
        public double Until;
        public double Arrived = -1.0;
    }

    /// <summary>A team's group push (_push[t]); null until the first _push_tick. Why / All: null until a push starts.</summary>
    public sealed class LunchPush
    {
        public bool On;
        public double Next;
        public double Until;
        public double Start;
        public int Lane;
        public int Thief;
        public double Gx;
        public int N;
        public int Pushes;
        public string? Why;
        public bool? All;
    }

    /// <summary>A jungle camp (camps[i]): {kind, side (-1 = the truck), pos, ids, back (clock it comes back), killer (team)}.</summary>
    public sealed class LunchCamp
    {
        public string Kind = "";
        public int Side;
        public Vector3 Pos;
        public List<int> Ids = new List<int>();
        public double Back;
        public int Killer = -1;
    }

    /// <summary>WOOF WES's pets (pets[pid]): BISCUIT's toy (0 = none), when he's back, the order, BIG BISCUIT's end, summons.</summary>
    public sealed class LunchPets
    {
        public int Bis;
        public double BisAt;
        /// <summary>The current order; null = {}.</summary>
        public LunchPetOrder? Order;
        public double BigUntil;
        public List<int> Units = new List<int>();
    }

    /// <summary>A pet order: fetch (tgt), guard (spot) or heel, until a clock. HasTgt / HasSpot: the keys there.</summary>
    public sealed class LunchPetOrder
    {
        public string Kind = "";
        public bool HasTgt;
        public ILunchBody? Tgt;
        public Vector3? Spot;
        public double Until;
    }

    /// <summary>A team slot (lunch_wars.gd slots[t][i]): {pid, bot, name, wallet, inc, body, brain, send_t}.</summary>
    public sealed class LunchSlot : LunchWallet
    {
        public bool Bot;
        public string Name = "";
        public double Inc;
        public bool Body;
        public LunchBrain Brain = new LunchBrain();
        public double SendT;
    }

    /// <summary>A kid in the client state (_cs.kids[pid]): hero, team, level, K / D / A, the 6 item slots (ORDER index + 1,
    /// 0 = empty) and their stacks, net worth (in 50s).</summary>
    public sealed class LunchCsKid
    {
        public int H = -1;
        public int T, Lv, K, D, A;
        public int[] It = new int[6], St = new int[6];
        public long Nw;
    }

    /// <summary>lunch_wars.gd 4279-4295 _me_record: your own numbers (wallet, income, energy, ranks, cooldowns, the items'
    /// cooldowns, channel kind / progress, buyback, in your yard, the pet card).</summary>
    public sealed class LunchCsMe
    {
        public long W, Inc, En, Emx, Pts, Xp, Ch, Chp, Bbc, Home;
        public int[] Rk = new int[4];
        public double[] Rd = new double[4], Ird = new double[6];
        public double Bb;
        public long[] Pet = new long[3];
    }

    /// <summary>
    /// The client state (lunch_wars.gd 4313-4358 _client_state, the _cs Dictionary): the host builds it, remote peers
    /// rebuild it from the two wire channels (LunchNet). null = empty (not received yet).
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
        /// <summary>tl (ceil of time_left), kos, wn (waves), recess, ls (lunch states), walls (pieces up), tw (towers' HP %,
        /// -1 = down), truck (when the truck camp is back; 0 = up).</summary>
        public long Tl, Wn;
        public long[] Kos = new long[2];
        public bool Recess;
        public long[] Ls = new long[2], Walls = new long[2];
        public long[][] Tw = { new long[5], new long[5] };
        public double Truck;
        /// <summary>hp % (under 100 only), nap seconds left (over 0 only), flags (KidFlags, non-zero only).</summary>
        public GdDict<int, long> Hp = new GdDict<int, long>(), Nap = new GdDict<int, long>(), Fl = new GdDict<int, long>();
        /// <summary>me (null = {}: not playing).</summary>
        public LunchCsMe? Me;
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
        /// <summary>A pet's kind (biscuit, big, dog, cat); null for every other unit.</summary>
        public string? Kind { get; init; }
        /// <summary>A camp that doesn't walk (the WASP NEST, the ICE CREAM TRUCK).</summary>
        public bool Still { get; init; }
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
