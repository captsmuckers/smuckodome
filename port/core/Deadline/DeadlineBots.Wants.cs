using System;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-30: the bots' wants and moves, game.gd:7202-7341, 7382-7416. Golden: deadline_bots/helpers
    /// (tools/port_export/deadline_bots.gd, card P4-DL-21); gate: DeadlineBotTests.Helpers (with card 31).
    /// bot_input / _bot_input_raw (card 29, 6948-7198) drive bodies through buttons and rays: the engine labs (shift,
    /// buttons) gate them; its stub is <see cref="BotInput"/>.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:6948-6964 + 6971-7198 (card 29): this tick's input for bot pid (engine-gated).</summary>
        public DlBody BotInput(int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:7202-7217</summary>
        public static double GunScore(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:7220-7228</summary>
        public bool BotWants(DlPlayer s, string item) => throw new NotImplementedException();

        /// <summary>game.gd:7231-7232</summary>
        public static bool Dry(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:7235-7241</summary>
        public static bool Owns(DlPlayer s, string wname) => throw new NotImplementedException();

        /// <summary>game.gd:7244-7265</summary>
        public void BotFreeHand(DlPlayer s, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:7268-7286</summary>
        public bool BotRides(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:7292-7321 (_train_dir per bot).</summary>
        public Vector2 BotTrain(int pid, Vector2 pos) => throw new NotImplementedException();

        /// <summary>game.gd:7324-7341</summary>
        public Vector2 BotFlee(Vector2 pos, Vector2 threat) => throw new NotImplementedException();

        /// <summary>game.gd:7387-7391</summary>
        public static Vector2 ZSpot(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:7394-7405</summary>
        public int NearestZ(Vector2 pos, double rng, bool insideOnly = false) => throw new NotImplementedException();

        /// <summary>game.gd:7408-7416</summary>
        public int BotWindow(Vector2 pos) => throw new NotImplementedException();
    }
}
