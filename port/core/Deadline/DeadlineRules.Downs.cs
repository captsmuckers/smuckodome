using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-17: hurting, going down, reviving and benching, game.gd:3749-3930 (_down_tick 3832-3887 too, but its
    /// golden comes with the weapons area, card P4-DL-21). Golden: deadline_downs/sessions
    /// (tools/port_export/deadline_downs.gd, card P4-DL-11); gate: DeadlineDownsTests.Sessions.
    /// The labs' down_log (deadline_squad) and _hurt_kind are kept as fields.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:3781 _hurt_kind (labs).</summary>
        public string HurtKind = "";
        /// <summary>game.gd:3782 down_log (labs): [round, name, room, what did it, coworkers within 4 m].</summary>
        public readonly List<object[]> DownLog = new List<object[]>();

        /// <summary>game.gd:3749-3778 (body impulse, knock, the "oof", _c_hurt, interrupts revives, goes down at 0).</summary>
        public void Hurt(int pid, int n, Vector2 from, double knock = 0.35, double push = 4.0) => throw new NotImplementedException();

        /// <summary>game.gd:3784-3829</summary>
        public void GoDown(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:3832-3887 one tick of being down (crawl, the loaner, bleeding out). Gate: card P4-DL-21's area.</summary>
        public void DownTick(DlBody p, DlPlayer s, Vector2 move, int b, int pressed, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3890-3908 (pays the reviver 50).</summary>
        public void Revive(int pid, int by) => throw new NotImplementedException();

        /// <summary>game.gd:3915-3920</summary>
        public void Bench(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:3923-3930 park the body on the balcony (two randf_range draws).</summary>
        public void ToBalcony(DlBody p) => throw new NotImplementedException();
    }
}
