using SmuckoDome.Core.Yard;

namespace SmuckoDome.App.Yard
{
    /// <summary>scripts/lobby/courts.gd: the basketball half-court and the bowling lane (Core <see cref="CourtRules"/>).</summary>
    public sealed class Courts : YardPart
    {
        public readonly CourtRules R;
        public Courts(LobbyMode mode, YardWorld w) : base(mode, w) { R = new CourtRules(w); }
        public override void ServerStart() => R.ServerStart();
        public override void Tick(double dt) => R.Tick(dt);
        public override string Prompt(string heldToy, System.Numerics.Vector3 pos, Core.Gd.GdDict<string, object?>? me) => CourtRules.Prompt(heldToy);
    }
}
