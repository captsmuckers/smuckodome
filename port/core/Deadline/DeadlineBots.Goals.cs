using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A bot's goal: where to stand and which button to press there (game.gd's [spot, bid]).</summary>
    public readonly struct BotGoal
    {
        public readonly Vector2 Spot;
        public readonly string Bid;

        public BotGoal(Vector2 spot, string bid)
        {
            Spot = spot;
            Bid = bid;
        }
    }

    /// <summary>
    /// Card P4-DL-31: the bots' spending goals and paths, game.gd:7420-7607 (minus _bot_press / _bot_press_ok, which press
    /// world buttons: engine) and _bot_go 7690-7704. _drive_bots 7707-7727 drives bodies (engine labs). Golden:
    /// deadline_bots/helpers; gate: DeadlineBotTests.Helpers (with card 30). The button spots come from
    /// <see cref="DlSeams.BotSpot"/> (engine: buttons.spot_for).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>_train_dir (game.gd:7289): pid -&gt; the bot's current lap direction.</summary>
        public readonly Dictionary<int, Vector2> TrainDir = new Dictionary<int, Vector2>();
        /// <summary>_bot_goals: pid -&gt; [field, time] of a cached path field.</summary>
        public readonly Dictionary<string, (int[] Field, double T)> BotGoals = new Dictionary<string, (int[], double)>();

        /// <summary>game.gd:7420-7500 what to spend on next (null = nothing).</summary>
        public BotGoal? BotSpendGoal(int pid, DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:7503-7518</summary>
        public bool BotNadeOk(Vector2 pos, Vector2 zp) => throw new NotImplementedException();

        /// <summary>game.gd:7564-7571 a door's buy spot and button (null = none).</summary>
        public BotGoal? BotDoor(int d) => throw new NotImplementedException();

        /// <summary>game.gd:7574-7582</summary>
        public int BotBoxDoor() => throw new NotImplementedException();

        /// <summary>game.gd:7585-7589</summary>
        public int PerkIndex(string pk) => throw new NotImplementedException();

        /// <summary>game.gd:7592-7594</summary>
        public Vector2 BotPos(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:7597-7599</summary>
        public int RoomOfPos(Vector2 v) => throw new NotImplementedException();

        /// <summary>game.gd:7602-7618</summary>
        public Vector2 DoorSide(int d, int r) => throw new NotImplementedException();

        /// <summary>game.gd:7690-7704 the next step toward `to` on the walk grid (a cached flow field per target).</summary>
        public Vector2 BotGo(Vector2 from, Vector2 to) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:7558-7561 _bot_spot(bid): where to stand to press a button (engine: buttons.spot_for).</summary>
        public virtual Vector2 BotSpot(string bid) => throw new NotImplementedException();
    }
}
