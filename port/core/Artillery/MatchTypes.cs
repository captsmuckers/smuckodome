using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>One squad (game.gd:97 squads: {pid, name, color, look, units: [uid], next, locker, out}).</summary>
    public sealed class ArtSquad
    {
        public int Pid;
        public string Name = "";
        public Rgba Color;
        public List<int> Units = new List<int>();
        /// <summary>Index into Units of the next unit to play.</summary>
        public int Next;
        /// <summary>Weapon index -> rounds left (-1 = unlimited).</summary>
        public GdDict<int, int> Locker = new GdDict<int, int>();
        public bool Out;
        public string Look = "";
    }

    /// <summary>A map hazard (game.gd:99 props: {"id", "kind": "mine"/"drum", "x", "y", "vy", "alive", "fuse"}).</summary>
    public sealed class ArtProp
    {
        public int Id;
        public string Kind = "";
        public double X;
        public double Y;
        public double Vy;
        public bool Alive = true;
        public double Fuse = -1.0;
    }

    /// <summary>Per-squad stats (game.gd:131 stats: {"dmg", "kills", "self", "drowned"}).</summary>
    public sealed class ArtStats
    {
        public int Dmg;
        public int Kills;
        public int Self;
        public int Drowned;
    }

    /// <summary>One squad's controls this tick (game.gd:117 ctl[pid]: {"dir", "b", "aim", ("pw": bot power)}).
    /// Aim null = the key was missing (the default aim point is used).</summary>
    public sealed class ArtCtl
    {
        public int Dir;
        public int B;
        public Vector2? Aim;
        public double? Pw;
    }

    /// <summary>One roster row (game.gd:515-524 _roster).</summary>
    public sealed class ArtRosterSquad
    {
        public int Pid;
        public string Name = "";
        public Rgba Color;
        public string Look = "";
        /// <summary>[unit id, unit name].</summary>
        public List<(int Id, string Name)> Units = new List<(int, string)>();
    }

    /// <summary>A blast's numbers: a weapon row or a hazard row (game.gd _explode reads w.radius, w.dmg, w.knock, w.id).</summary>
    public readonly struct ArtBlast
    {
        public readonly string Id;
        public readonly double Radius;
        public readonly int Dmg;
        public readonly double Knock;

        public ArtBlast(string id, double radius, int dmg, double knock) { Id = id; Radius = radius; Dmg = dmg; Knock = knock; }

        public static ArtBlast Of(WeaponRow w) => new ArtBlast(w.Id, w.Radius ?? 0.0, w.Dmg ?? 0, w.Knock ?? 0.0);

        public static ArtBlast Of(HazardRow h) => new ArtBlast(h.Id, h.Radius, h.Dmg, h.Knock);
    }

    /// <summary>What the match needs from the engine side (the round machine, Net, the game, the view, rpcs).
    /// The Unity mode implements it; the golden tests use a recording fake.</summary>
    public interface IMatchHost
    {
        /// <summary>round_mode everyone(): the ids taking part.</summary>
        List<int> Everyone();
        string PNameOf(int pid);
        bool IsBotId(int pid);
        /// <summary>is_away(pid) (pre-match AWAY).</summary>
        bool IsAway(int pid);
        /// <summary>game.prematch.away.erase(pid).</summary>
        void ClearAway(int pid);
        /// <summary>game.players_by_peer.has(pid).</summary>
        bool HasBody(int pid);
        /// <summary>str(body.look) of the player's body, null when there is no (valid) body.</summary>
        string? BodyLook(int pid);
        /// <summary>Net.players.get(pid): null when absent.</summary>
        GdDict<string, object?>? PlayerInfo(int pid);
        /// <summary>Net.lab ("" outside labs).</summary>
        string LabName { get; }
        /// <summary>The framework's setting(id), else --set=id=value; null when neither has it.</summary>
        object? Setting(string id);
        void Announce(string text, bool big);
        void LogLine(string s);
        /// <summary>round_mode end_round(winner ids).</summary>
        void EndRound(List<int> ids);
        /// <summary>_emit: an ordered event for every screen (view.on_ev + _c_ev rpc).</summary>
        void OnEmit(object?[] ev);
        /// <summary>_c_roster to the audience + view.set_roster (the squads were made).</summary>
        void OnRoster();
        /// <summary>practice_reset's view.reset_match + set_terrain and the _c_reset rpc (the terrain is new).</summary>
        void OnPracticeReset();
        /// <summary>round_tick's 30 Hz _send_state: send <see cref="Match.PackState"/> to the audience (the _c_st rpc).</summary>
        void SendState();
        /// <summary>Time.get_ticks_usec(): the bot's search budget clock.</summary>
        long TicksUsec();
        /// <summary>BotBrain.skill(pid) (scripts/bot_brain.gd:24).</summary>
        double BotSkill(int pid);
        /// <summary>Global randf/randfn (the bot's walk time and aim noise).</summary>
        GodotGlobalRandom Random { get; }
    }

    /// <summary>The lab hooks the match calls (games/artillery/labs.gd: tick, on_started, on_event, drives/drive).</summary>
    public interface IMatchLab
    {
        void Tick(double dt);
        void OnStarted();
        void OnEvent(string kind, GdDict<string, object?> d);
        bool Drives(Unit u);
        ArtCtl Drive(Unit u, double dt);
    }
}
