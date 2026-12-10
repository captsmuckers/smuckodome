using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-07 (group B1, PHASE4 "BrRick.Ai.cs"): Rick's brain: idle, walking, facing, the attack pick and its tell.
    public static partial class RickRules
    {
        /// <summary>game.gd:767-781 _tick_idle: between courses and after the match (out cold: snores; lost: off to
        /// the party).</summary>
        public static void TickIdle(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:792-811 _tick_rick: one state at a time; every attack is tell -&gt; hit -&gt; recover.</summary>
        public static void TickRick(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:814-827 _tick_state: the states added by MAIN COURSE and DESSERT.</summary>
        public static void TickState(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:830-842 _to_idle.</summary>
        public static void ToIdle(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:845-849 _set_state.</summary>
        public static void SetState(RickState s, string st, string pose = "", bool again = false) => throw new NotImplementedException();

        /// <summary>game.gd:852-853 _face.</summary>
        public static void Face(RickState s, Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:856-871 _idle.</summary>
        public static void Idle(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:874-892 _choose_attack, the real one (it runs _start).</summary>
        public static void ChooseAttack(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:911-931 _start: the voice line, the windup pose, the red decal.</summary>
        public static void Start(RickWorld w, string id, RickBody? tp) => throw new NotImplementedException();

        /// <summary>game.gd:934-937 _tell.</summary>
        public static void TellTick(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2701-2713 _idle_move: course 2+: stagger toward the target (hiccups). True while walking.</summary>
        public static bool IdleMove(RickWorld w, double dt, RickBody tp) => throw new NotImplementedException();

        /// <summary>game.gd:2716-2731 _walk_to: in the yard, off the deck, out of the grill.</summary>
        public static void WalkTo(RickState s, Vector3 goal, double step) => throw new NotImplementedException();

        /// <summary>game.gd:1026-1030 _start_laugh (B2 in the split map; here because _idle needs it).</summary>
        public static void StartLaugh(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:2773-2782 _tell_more: the grab / stomp windups lean / walk in (B2 in the split map; here because _tell needs it).</summary>
        public static void TellMore(RickWorld w, string id, double dt) => throw new NotImplementedException();

        /// <summary>@GlobalScope rotate_toward.</summary>
        public static double RotateToward(double from, double to, double delta) => throw new NotImplementedException();
    }
}
