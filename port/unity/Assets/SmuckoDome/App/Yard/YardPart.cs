using SmuckoDome.Core.Yard;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// Base for the yard's toy areas (scripts/lobby/part.gd): built on every peer from BuildStatic, started and
    /// ticked by the server. The rules are Core (<see cref="CourtRules"/>, <see cref="ThrowRules"/>,
    /// <see cref="ToyRules"/>); a part owns its rules object and the engine bits (boards, client state). Everything a
    /// part spawns is a session entity, so a match load clears it with the yard (lab yard_cleanup).
    /// part.gd's bcast / to_peer / note / sfx / put / drop_all are <see cref="YardWorld"/>.
    /// </summary>
    public abstract class YardPart
    {
        protected readonly LobbyMode Mode;
        protected readonly YardWorld W;

        protected YardPart(LobbyMode mode, YardWorld w)
        {
            Mode = mode;
            W = w;
        }

        /// <summary>part.gd build: every peer, from BuildStatic (static scenery is in YardLayout).</summary>
        public virtual void Build() { }
        /// <summary>part.gd server_start: spawn the entities.</summary>
        public virtual void ServerStart() { }
        /// <summary>part.gd tick: the server, every physics tick.</summary>
        public virtual void Tick(double dt) { }
        /// <summary>part.gd prompt: the client's line for its own player (toy in hand, the "me" values it was sent).</summary>
        /// <summary>The yard is going away (every peer): drop message handlers.</summary>
        public virtual void Dispose() { }
        public virtual string Prompt(string heldToy, System.Numerics.Vector3 pos, Core.Gd.GdDict<string, object?>? me) => "";
    }
}
