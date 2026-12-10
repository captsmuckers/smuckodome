using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// The labs' hooks inside the mode (game.gd:7741-7848 dispatch; the lab bodies are in the PlayMode test class, which
    /// drives this mode through <see cref="LabTickHook"/> as the GDScript's _lab_tick did inside server_tick).
    /// </summary>
    public sealed partial class DeadlineMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        /// <summary>The test's per-tick script (runs first in the server tick, as _lab_tick did).</summary>
        public Action<double>? LabTickHook;
        /// <summary>The test's set-up (runs at the end of ServerStart, as _lab_start did).</summary>
        public static Action<DeadlineMode>? LabStartHook;
        /// <summary>deadline_shift: the bots that stay for overtime (_lab_stays).</summary>
        public Func<int, bool>? LabStaysHook;
        /// <summary>Reports from lab clients (pid -> the last report's values) and the client's go handler.</summary>
        public readonly Dictionary<int, DlLabRepMsg> LabReps = new Dictionary<int, DlLabRepMsg>();
        public Action<DlLabGoMsg>? LabGoHook;

        void LabStart() => LabStartHook?.Invoke(this);
        void LabTick(double dt) => LabTickHook?.Invoke(dt);
        bool LabStays(int pid) => LabStaysHook != null && LabStaysHook(pid);
        void LabRep(int pid, DlLabRepMsg m) => LabReps[pid] = m;
        void LabGo(DlLabGoMsg m) => LabGoHook?.Invoke(m);

        /// <summary>game.gd:7735-7738 _lab_bot: a bot body the mode drives (driven) or the lab scripts.</summary>
        public void LabBot(int pid, string name, Vec3 pos, bool driven = true)
        {
            SpawnBotBody(pid, pos, name, BotColor(pid));
            if (driven)
                Bots.Add(pid);
            RefreshBodies();
        }

        /// <summary>Labs: a client sends its report to the server.</summary>
        public void LabReport(string text, Dictionary<string, double> v) =>
            Game.Net.ToServer(new DlLabRepMsg { Lab = Lab, Text = text, V = v }, Delivery.Reliable);

        /// <summary>Labs: the server tells a client what to do.</summary>
        public void LabSend(int pid, DlLabGoMsg m) => SendTo(pid, m, Delivery.Reliable);

        /// <summary>deadline_shift / smoke: the host is a bot too (game.gd:8245 _unwedge(1, bot_input(1, _bot_t))).</summary>
        public void LabDriveHost(double dt) => Game.Inputs[1] = Unwedge(1, R.BotInput(1, _botT), dt);

        /// <summary>game.gd:8323-8330 _lab_press: stand at the button's spot, aim, press (the server path).</summary>
        public string LabPress(PlayerBody p, string bid, float side = 0f)
        {
            Respawn(p, WorldBtns.SpotFor("m|" + bid, 1.0) + new Vec3(side, 0.1f, 0));
            RefreshBodies();
            (WorldBtns as SmuckoDome.Game.WorldButtons.WorldButtonsNode)?.LabResetRate(p.PeerId);
            WorldBtns.AimAt(p.PeerId, "m|" + bid);
            string r = WorldBtns.Press(p.PeerId, "m", bid);
            WorldBtns.AimAt(p.PeerId, "");
            return r;
        }

        /// <summary>(labs: deadline_human_lag trust) the server's shot / camera rules on a scripted body view.</summary>
        public Vec3 LabShootLine(DlBody p, double dmg) => ShootLine(p, dmg, 0.0, 1, 0, 26.0, 0.0);
        public Vec2 LabAim(DlBody p, double deg) => AimAssist(p, Muzzle(p), deg);
        public int LabCamState(DlBody p)
        {
            _camOk.Remove(p.Pid);
            return CamState(p);
        }

        /// <summary>Labs: the body view now (refreshed).</summary>
        public DlBody? LabBody(int pid)
        {
            RefreshBodies();
            return R.Host.Body(pid);
        }
    }
}
