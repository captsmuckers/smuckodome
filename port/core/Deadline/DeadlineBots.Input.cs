using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A bot's input for one tick, game.gd bot_input's {"m", "a", "b"}: the camera-relative move (x, z), the aim
    /// and the buttons (the same bits a person's input carries).</summary>
    public sealed class DlBotInput
    {
        public Vector2 M;
        public Vector3 A;
        public int B;
    }

    /// <summary>
    /// Card P4-DL-29: the bots' input, game.gd:6948-7198 (bot_input, _bot_vary, _bot_input_raw) and _team_center
    /// 7344-7352 (pure; card 51's range). The world-button half (_bot_press: reach, sight, buttons.press), the pie pile
    /// (_bot_heckle), buttons.aim_at and the bot brain's skill are <see cref="DlSeams"/> (engine). Golden:
    /// deadline_botinput/sessions (tools/port_export/deadline_botinput.gd); gate: DeadlineBotInputTests.Sessions.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:7617 _bwhy: what the bot being driven is walking for (labs: wedge reports).</summary>
        public string BWhy = "";
        /// <summary>BotBrain.mem(self, pid): per-bot memory for this mode ("fire_last", "fire_from"; the engine's
        /// _bot_press keeps "press_&lt;bid&gt;" here too).</summary>
        public readonly Dictionary<int, Dictionary<string, double>> BotMem = new Dictionary<int, Dictionary<string, double>>();

        /// <summary>game.gd:6948-6964 this tick's input for bot pid (null = no body / no player state).</summary>
        public DlBotInput? BotInput(int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:6971-7198</summary>
        public DlBotInput? BotInputRaw(int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:7344-7352 the middle of the standing squad on the floor (none: the bot's own spot).</summary>
        public Vector2 TeamCenter(int pid) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:7526-7537 _bot_press(pid, s, bid): press a world button the way a person would (engine:
        /// world buttons' reach, sight and press; its rate memory is <see cref="DeadlineRules.BotMem"/>).</summary>
        public virtual void BotPress(int pid, DlPlayer s, string bid) => throw new NotImplementedException();
        /// <summary>game.gd:7355-7380 _bot_heckle(p, t): a benched bot throws the balcony's pies (engine: entities).</summary>
        public virtual DlBotInput BotHeckle(DlBody p, double t) => throw new NotImplementedException();
        /// <summary>buttons.aim_at(pid, key): which world button the bot is aiming at ("" = none; engine).</summary>
        public virtual void AimAt(int pid, string key) => throw new NotImplementedException();
        /// <summary>BotBrain.skill(pid) (0.35..1.0).</summary>
        public virtual double BotSkill(int pid) => Bots.BotRules.Skill(pid, R.Host.Body(pid)?.PName ?? "", null, R.Rand);
    }
}
