using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.DrivewayHockey
{
    /// <summary>A player body as the hockey rules see it (game.players_by_peer[pid]). Godot space.
    /// Vel = linear_velocity (the car's hit sets it); Facing is set by a shot.</summary>
    public sealed class HkBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public Vector3 Facing;
        public bool Benched;
        /// <summary>p.vehicle != null</summary>
        public bool InVehicle;
        public double Knocked;
        public bool Eliminated;
        public bool Frozen;
        /// <summary>p.grab_target != null</summary>
        public bool Grabbing;
    }

    /// <summary>The soup can (a physics prop): position, linear and angular velocity, mass.</summary>
    public sealed class HkProp
    {
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public double Mass = 1.2;
    }

    /// <summary>Teams and bodies (mode.gd teams / team_plan, game.players_by_peer, Net.players names, the filler bots).</summary>
    public sealed class HkRoster
    {
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public GdDict<int, int> TeamPlan = new GdDict<int, int>();
        public GdDict<int, HkBody> Bodies = new GdDict<int, HkBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public List<int> MyBots = new List<int>();

        /// <summary>mode.gd:623 team_of (writes into Teams).</summary>
        public int TeamOf(int pid) => TeamRules.TeamOf(Teams, TeamPlan, pid);

        /// <summary>mode.gd:520-525 team_ids: Teams order, only those with a body.</summary>
        public List<int> TeamIds(int t)
        {
            var o = new List<int>();
            foreach (var kv in Teams)
                if (kv.Value == t && Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>mode.gd:290 players(): every body, in players_by_peer order.</summary>
        public List<HkBody> Players() => Bodies.Values();

        /// <summary>mode.gd:651-656 team_players.</summary>
        public List<HkBody> TeamPlayers(int t)
        {
            var o = new List<HkBody>();
            foreach (var kv in Bodies)
                if (Teams.Get(kv.Key, -1) == t)
                    o.Add(kv.Value);
            return o;
        }
    }

    /// <summary>One engine call the rules made, in order. Kind: "respawn" (Pid, V = where), "reset" (Prop = "puck",
    /// V = where: reset_prop), "force" (Prop = "puck", V = apply_central_force), "knock" (Pid, X = seconds),
    /// "say" (Text, Big: game.announce), "end" (Winners: end_round).</summary>
    public sealed record HkCall(string Kind, int Pid = 0, string Prop = "", Vector3 V = default, double X = 0.0,
        string Text = "", bool Big = false, List<int>? Winners = null);

    /// <summary>The mode's server state (game.gd:94-123; the entity handles and labs left out). The car is the
    /// z of the kinematic at (0, 0, CarZ); HasCar = it exists.</summary>
    public sealed class HkState
    {
        public int[] Goals = { 0, 0 };
        public int[] TotalGoals = { 0, 0 };
        public HkProp Puck = new HkProp();
        public double Clock;
        public double Pause;
        public double FreezeT;
        public bool Ot;
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        public GdDict<int, double> ShotCd = new GdDict<int, double>();
        public int LastTouch;
        public Vector3 ShotV;
        public double IdleT;
        public GdDict<int, double> Oob = new GdDict<int, double>();
        public string CarState = "park_n";
        public double CarT = HockeyRules.CarFirst;
        public double CarDir = -1.0;
        public bool HasCar;
        public float CarZ;
        public GdDict<int, double> CarHitCd = new GdDict<int, double>();
        public int Crossings;
        public GdDict<int, long> GoalsBy = new GdDict<int, long>();
        public GdDict<int, long> OwnGoals = new GdDict<int, long>();
        public GdDict<int, long> Shots = new GdDict<int, long>();
        public GdDict<int, long> CarHits = new GdDict<int, long>();
        /// <summary>Net.lab: the hockey_shot/hockey_goal labs skip the face-off respawn and freeze (game.gd:618-619).</summary>
        public string Lab = "";
        public List<HkCall> Calls = new List<HkCall>();
    }
}
