using SmuckoDome.Core.Yard;

namespace SmuckoDome.App.Yard
{
    /// <summary>scripts/lobby/throws.gd: cornhole and the tin cans (Core <see cref="ThrowRules"/>).</summary>
    public sealed class Throws : YardPart
    {
        public readonly ThrowRules R;
        public Throws(LobbyMode mode, YardWorld w) : base(mode, w) { R = new ThrowRules(w); }
        public override void ServerStart() => R.ServerStart();
        public override void Tick(double dt) => R.Tick(dt);
        public override string Prompt(string heldToy, System.Numerics.Vector3 pos, Core.Gd.GdDict<string, object?>? me)
            => ThrowRules.Prompt(heldToy, pos, me != null && me.TryGetValue("pts", out var p) ? Core.Gd.GdVar.Int(p) : (long?)null);
    }
}
