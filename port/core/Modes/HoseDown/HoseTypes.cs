using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.HoseDown
{
    /// <summary>A player body as the rules see it (game.players_by_peer[pid]): position and velocity (Godot space),
    /// the aim and facing, knocked seconds, whether it sits in a vehicle, mass, slap cooldown and the name on the body.</summary>
    public sealed class HdBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 Aim = new Vector3(0, 0, -1);
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double Knocked;
        public bool InVehicle;
        public double Mass = 1.0;
        public double SlapCd;
    }

    /// <summary>Who is in the round: everyone() (round_mode, peer ids in order), the bodies (players_by_peer, in
    /// insertion order: players() iterates them) and the roster names (Net.players[pid].name).</summary>
    public sealed class HdRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, HdBody> Bodies = new GdDict<int, HdBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>The part of an input dictionary (game.inputs[pid]) the rules read: "b", "a" (null when absent) and the
    /// mode's own "hd" mark (game.gd:542-559: the IT input was already rewritten).</summary>
    public sealed class HdInput
    {
        public int B;
        public Vector3? A;
        public bool Hd;

        public HdInput Copy() => new HdInput { B = B, A = A, Hd = Hd };
    }

    /// <summary>One IT's hose (game.gd:486 _hs[pid]; the nozzle entity "noz" stays engine side). NozPos is new: where
    /// TickIt put the nozzle (the engine sets its transform looking along the IT's Facing).</summary>
    public sealed class HdHose
    {
        public double Tank = HoseRules.Tank;
        public bool Dry;
        public int Bal = HoseRules.BalMax;
        public double BalT;
        public double Cd;
        public int Prev;
        public int Pressed;
        public bool On;
        public Vector3 Tgt;
        public Vector3 End;
        public HdInput Raw = new HdInput();
        public double Slot;
        public Vector3 NozPos;
    }

    /// <summary>A bot brain (_bs[pid]): the IT brain (game.gd:977: tgt, re, jit) or the runner brain (game.gd:1026:
    /// lane, wp, wait, last, stuck, side).</summary>
    public sealed class HdBrain
    {
        public bool IsIt;
        public int Tgt;
        public double Re;
        public Vector3 Jit;
        public int Lane;
        public int Wp;
        public double Wait;
        public Vector3 Last;
        public double Stuck;
        public double Side;
    }

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum HdCallKind
    {
        /// <summary>respawn(p, Pos).</summary>
        Respawn,
        /// <summary>end_round(Winners).</summary>
        End,
        /// <summary>add_points(Pid, F).</summary>
        Points,
        /// <summary>_sound(Text, Pos, F (size), F2 (pitch)).</summary>
        Sound,
        /// <summary>_spray(Pid, ..., Pos (nozzle), Vec (target), F (dt)): the engine traces the stream and calls Wet.</summary>
        Spray,
        /// <summary>p.apply_central_force(Vec) on Pid.</summary>
        Force,
        /// <summary>p.apply_central_impulse(Vec) on Pid.</summary>
        Impulse,
        /// <summary>p.knock(F) on Pid (the rules already raised HdBody.Knocked).</summary>
        Knock,
        /// <summary>_throw_balloon: spawn a balloon for thrower Pid at Pos with velocity Vec, colour BALLOON_COLS[Index].</summary>
        Balloon,
        /// <summary>game.fx("splash", Pos, F).</summary>
        Fx,
    }

    /// <summary>One engine call (see <see cref="HdCallKind"/>).</summary>
    public sealed record HdCall(HdCallKind Kind, int Pid, Vector3 Pos, Vector3 Vec, double F, double F2, string Text,
        int Index, List<int>? Winners);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class HdEvents
    {
        public List<HdCall> Calls = new List<HdCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The mode's server state (game.gd:115-139, the vars the rules use; entities and labs left out) plus the
    /// round_mode bits it reads (_its, phase, round_n) and game.inputs.</summary>
    public sealed class HdState
    {
        public List<int> Its = new List<int>();
        public string Phase = "play";
        public int RoundN = 1;
        public GdDict<int, HdInput> Inputs = new GdDict<int, HdInput>();
        public GdDict<int, HdHose> Hs = new GdDict<int, HdHose>();
        public GdDict<int, double> Soak = new GdDict<int, double>();
        public GdDict<int, double> Cont = new GdDict<int, double>();
        public GdDict<int, bool> WetNow = new GdDict<int, bool>();
        public GdDict<int, int> PrevB = new GdDict<int, int>();
        public GdDict<int, double> TrampCd = new GdDict<int, double>();
        public GdDict<int, HdBrain> Bs = new GdDict<int, HdBrain>();
        public List<int> Rang = new List<int>();
        public int Target = 2;
        public GdDict<int, int> RingsBy = new GdDict<int, int>();
        public GdDict<int, int> Hosed = new GdDict<int, int>();
        public GdDict<int, int> BalloonHits = new GdDict<int, int>();
        public GdDict<int, int> SoakedN = new GdDict<int, int>();
        public GdDict<int, int> Bounces = new GdDict<int, int>();
        public int TotRings;
        public int TotSoaks;
        /// <summary>round_mode lab_m: "soaked" (int), "balloons" (int), "balloon_knocked" (bool).</summary>
        public GdDict<string, object> LabM = new GdDict<string, object>();
    }
}
