using SmuckoDome.Core.Gd;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>The labs' hooks (the scripted ticks come with P4-LW-41..46).</summary>
    public sealed partial class LunchWarsMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone => R.LabDone;
        void LabStart() { }
        void LabTick(double dt) { }
    }
}
