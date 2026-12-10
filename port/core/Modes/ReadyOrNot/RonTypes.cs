using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.ReadyOrNot
{
    /// <summary>A player body as the rules see it (game.players_by_peer[pid]): position and velocity (Godot space),
    /// facing, knocked seconds, whether it sits in a vehicle, what it holds (<see cref="GrabTarget"/>), its voice level
    /// (mode.gd voice_level) and the name on the body.</summary>
    public sealed class RonBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double Knocked;
        public bool InVehicle;
        /// <summary>grab_target: null = nothing, <see cref="GrabProp"/> = a prop (not a player), else the held player's pid.</summary>
        public int? GrabTarget;
        public double Voice;

        /// <summary>GrabTarget value for a held prop that is not a player.</summary>
        public const int GrabProp = -1;
    }

    /// <summary>Who is in the round: everyone() (round_mode, peer ids in order), the bodies (players_by_peer, in
    /// insertion order: players() iterates them) and the roster names (Net.players[pid].name).</summary>
    public sealed class RonRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, RonBody> Bodies = new GdDict<int, RonBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>The part of an input (game.inputs[pid]) the rules touch: "b" and "m". Held = _hold_seekers replaced it
    /// with the empty input (m, r zero, a (0, 0, -1), b 0).</summary>
    public sealed class RonInput
    {
        public int B;
        public Vector2 M;
        public bool Held;
    }

    /// <summary>A bot brain (game.gd:999-1002 _brain).</summary>
    public sealed class RonBrain
    {
        public int Spot = -1;
        public int Leg;
        public int FleeFrom;
        public double Re;
        public int Tgt;
        public Vector3 Goal = GdVec.Inf;
        public List<Vector3> Visited = new List<Vector3>();
        public double Stuck;
        public double NoiseT = -10.0;
    }

    /// <summary>A recent noise (game.gd:118 _noises): where and when (_now).</summary>
    public sealed record RonNoise(Vector3 Pos, double T);

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum RonCallKind
    {
        /// <summary>respawn(p, Pos).</summary>
        Respawn,
        /// <summary>round_mode end_round(Winners) (after the mode's own bookkeeping in <see cref="RonRules.EndRound"/>).</summary>
        End,
        /// <summary>_sound(Text, Pos, F (size), F2 (pitch)) on every peer.</summary>
        Sound,
        /// <summary>_fx_all("_c_puff", [Pos, "tag"]): a puff of leaves on every peer.</summary>
        Puff,
        /// <summary>_fx_all("_c_noise", [Text (kind), Pos]): a rustle / step noise on every peer.</summary>
        Noise,
        /// <summary>p.knock(F) on Pid (the rules already raised RonBody.Knocked).</summary>
        Knock,
        /// <summary>p._release() on Pid (the rules already cleared RonBody.GrabTarget).</summary>
        Release,
    }

    /// <summary>One engine call (see <see cref="RonCallKind"/>).</summary>
    public sealed record RonCall(RonCallKind Kind, int Pid, Vector3 Pos, double F, double F2, string Text, List<int>? Winners);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class RonEvents
    {
        public List<RonCall> Calls = new List<RonCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The mode's server state (game.gd:114-131, the vars the rules use; entities, client and labs left out)
    /// plus the round_mode bits it reads (_its, phase, _phase_t, Net.lab) and game.inputs.</summary>
    public sealed class RonState
    {
        public List<int> Its = new List<int>();
        public string Phase = "play";
        public double PhaseT;
        public string Lab = "";
        public GdDict<int, RonInput> Inputs = new GdDict<int, RonInput>();
        public List<int> Found = new List<int>();
        public double PlayT;
        public bool Released;
        public GdDict<int, double> NoiseCd = new GdDict<int, double>();
        public List<RonNoise> Noises = new List<RonNoise>();
        public GdDict<int, RonBrain> Bs = new GdDict<int, RonBrain>();
        public GdDict<int, int> Taken = new GdDict<int, int>();
        public GdDict<int, double> TrampCd = new GdDict<int, double>();
        public double Now;
        public GdDict<int, int> TagsBy = new GdDict<int, int>();
        public GdDict<int, int> Survived = new GdDict<int, int>();
        public GdDict<int, int> Rustles = new GdDict<int, int>();
        public GdDict<int, int> FirstFound = new GdDict<int, int>();
        public int SideIt;
        public int SideCrowd;
        /// <summary>round_mode lab_m: "tags", "talk_noises", "noises" (ints).</summary>
        public GdDict<string, int> LabM = new GdDict<string, int>();
    }
}
