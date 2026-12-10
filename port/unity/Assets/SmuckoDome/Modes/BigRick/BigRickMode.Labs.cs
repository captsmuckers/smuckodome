using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.BigRick;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>games/big_rick/game.gd's labs (cards P4-BR-19..23): the hooks the server wiring calls. Filled in by
    /// those cards; BR-16 leaves them empty.</summary>
    public sealed partial class BigRickMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;

        /// <summary>(round_tick's lab dispatch, game.gd:633-642)</summary>
        void LabRoundTick(double dt) { }

        /// <summary>(server_tick's _lab_run_report, game.gd:664)</summary>
        void LabServerAfter(double dt) { }

        /// <summary>(labs / tests) the beer hoses out now, as a MAIN COURSE setup does (game.gd:3004-3020).</summary>
        public void LabSpawnHoses()
        {
            SyncIn();
            Core.Modes.BigRick.RickRules.SpawnHoses(W);
            ApplyOut();
        }

        /// <summary>A lab's scripted input for a bot or the host (null: bot_input).</summary>
        RickBotInput? LabBotInput(int pid, double t) => null;
    }
}
