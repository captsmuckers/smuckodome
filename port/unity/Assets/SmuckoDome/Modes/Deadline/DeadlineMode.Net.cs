using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Card P4-DL-43: the mode's messages (game.gd:4254-4259, 4367-4450, 4632-4664, 4807-4829) and the server's send
    /// helpers: _fx_all (everyone; the host's own copy only when it draws), _fx_skip (everyone but a predicting shooter),
    /// _snd_to, _private_say, the 4 Hz state and the earn pops, the hit marks, the crowd's 10 Hz packet.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        /// <summary>The client's mirror of the server state (game.gd _cl) and the last crowd packet.</summary>
        public DlStateMsg? Cl;
        public int StatesGot, CrowdGot;
        /// <summary>(labs) what this peer received: sound events (_c_sound), marks, earns, shots of others, refusals...</summary>
        public readonly GdDict<string, int> Got = new GdDict<string, int>();
        /// <summary>(labs) the biggest state message so far (deadline_scale checks it fits one packet).</summary>
        public int StateBytes;
        public readonly List<string> Said = new List<string>();

        void NetSetup()
        {
            var n = Game.Net;
            _subs.Add(SmuckoDome.Game.World.LevelSeedSync.Hook((SmuckoDome.Game.GameSession)Game));
            ushort b = MessageIds.Deadline;
            n.Register<DlStateNetMsg>((ushort)(b + 1));
            n.Register<DlCrowdMsg>((ushort)(b + 2));
            n.Register<DlSoundMsg>((ushort)(b + 3));
            n.Register<DlStingMsg>((ushort)(b + 4));
            n.Register<DlUiMsg>((ushort)(b + 5));
            n.Register<DlPrivateSayMsg>((ushort)(b + 6));
            n.Register<DlMarkMsg>((ushort)(b + 7));
            n.Register<DlEarnMsg>((ushort)(b + 8));
            n.Register<DlShotMsg>((ushort)(b + 9));
            n.Register<DlSprayMsg>((ushort)(b + 10));
            n.Register<DlLaserMsg>((ushort)(b + 11));
            n.Register<DlFaxMsg>((ushort)(b + 12));
            n.Register<DlNadeMsg>((ushort)(b + 13));
            n.Register<DlBoomMsg>((ushort)(b + 14));
            n.Register<DlBoardMsg>((ushort)(b + 15));
            n.Register<DlRefuseMsg>((ushort)(b + 16));
            n.Register<DlFiredMsg>((ushort)(b + 17));
            n.Register<DlHurtMsg>((ushort)(b + 18));
            n.Register<DlFxMsg>((ushort)(b + 19));
            n.Register<DlLabRepMsg>((ushort)(b + 20));
            n.Register<DlLabGoMsg>((ushort)(b + 21));
            _subs.Add(n.OnClient<DlStateNetMsg>(m => { Cl = m.M; StatesGot++; OnClState(); }));
            _subs.Add(n.OnClient<DlCrowdMsg>(m => { CrowdGot++; ClCrowd(m.B); }));
            _subs.Add(n.OnClient<DlSoundMsg>(m => { Count("snd:" + m.Ev); GunEchoCheck(m.Ev, m.Pos); SmuckoDome.Game.Audio.AudioSystem.At(m.Ev, m.Pos, m.Size, m.Pitch); }));
            _subs.Add(n.OnClient<DlStingMsg>(m => Count("sting:" + m.Name)));
            _subs.Add(n.OnClient<DlUiMsg>(m => Count("ui:" + m.Ev)));
            _subs.Add(n.OnClient<DlPrivateSayMsg>(m => { Said.Add(m.Text); Count("say"); }));
            _subs.Add(n.OnClient<DlMarkMsg>(m => { Count("mark"); GfMark(m.K); }));
            _subs.Add(n.OnClient<DlEarnMsg>(m => Count("earn")));
            _subs.Add(n.OnClient<DlShotMsg>(m => { Count("shot"); ClShot(m.From, m.To, m.Vis); }));
            _subs.Add(n.OnClient<DlSprayMsg>(m => Count("spray")));
            _subs.Add(n.OnClient<DlLaserMsg>(m => Count("laser")));
            _subs.Add(n.OnClient<DlFaxMsg>(m => Count("fax")));
            _subs.Add(n.OnClient<DlNadeMsg>(m => Count("nade")));
            _subs.Add(n.OnClient<DlBoomMsg>(m => { Count("boom"); SmuckoDome.Game.World.FxTable.Play("boom", m.Pos, 1.0, "deadline"); }));
            _subs.Add(n.OnClient<DlBoardMsg>(m => { Count("board"); ClBoard(m.W, m.K); }));
            _subs.Add(n.OnClient<DlRefuseMsg>(m => { Count("refuse"); GfRefuse(m.Why, m.Mag, m.Fired); }));
            _subs.Add(n.OnClient<DlFiredMsg>(m => { Count("fired"); GfFired(m.N, m.To, m.Vis); }));
            _subs.Add(n.OnClient<DlHurtMsg>(m => { Count("hurt"); GfHurt(m.From); }));
            _subs.Add(n.OnClient<DlFxMsg>(m => { Count("fx:" + m.Kind); SmuckoDome.Game.World.FxTable.Play(m.Kind, m.Pos, m.Size, "deadline"); }));
            _subs.Add(n.OnClient<DlLabGoMsg>(m => LabGo(m)));
            _subs.Add(n.OnServer<DlLabRepMsg>((pid, m) => LabRep(pid, m)));
        }

        void Count(string k) => Got[k] = Got.Get(k, 0) + 1;

        // ------------------------------------------------------------------ server sends

        /// <summary>game.gd _fx_all: every peer (the host's own handler runs when it has a local player).</summary>
        public void SendAll<T>(T msg, Delivery d) where T : INetMessage => Game.Net.ToAll(msg, d);

        /// <summary>To one player: the host's own handler for 1 (unless dedicated), a connected peer, else nobody.</summary>
        public void SendTo<T>(int pid, T msg, Delivery d) where T : INetMessage
        {
            if (pid == 1 && !Game.Net.HasLocalPlayer)
                return;
            if (pid != 1 && !Game.Roster.Players.Has(pid))
                return;
            Game.Net.ToPeer(pid, msg, d);
        }

        /// <summary>game.gd _fx_all("_c_sound") (skip = 0) or _fx_skip (everyone but that shooter's peer).</summary>
        public void FxAllSound(string ev, Vec3 pos, double size, double pitch, int skip)
        {
            if (Lab != "")
                SndSent[ev] = SndSent.Get(ev, 0) + 1;
            var m = new DlSoundMsg { Ev = ev, Pos = pos, Size = (float)size, Pitch = (float)pitch };
            if (skip == 0)
                SendAll(m, Delivery.Unreliable);
            else
                SendSkip(skip, m, Delivery.Unreliable);
        }

        /// <summary>game.gd:1488-1506 _fx_skip's delivery: the host's own client (when the shooter is a client) and every
        /// other connected peer, never the shooter.</summary>
        public void SendSkip<T>(int skip, T msg, Delivery d) where T : INetMessage
        {
            if (skip != 1 && Game.Net.HasLocalPlayer)
                Game.Net.ToPeer(1, msg, d);
            foreach (int q in Game.Net.Audience)
                if (q != skip)
                    Game.Net.ToPeer(q, msg, d);
        }

        /// <summary>A shot's tracer to everyone but a predicting shooter (Core's Host.Shot is only called for shots that
        /// skip nobody; the engine's ShootLine calls <see cref="ShotFx"/>).</summary>
        public void ShotToOthers(int pid, Vec3 from, Vec3 to, int vis) => ShotFx(pid, from, to, vis);

        /// <summary>game.gd _fx_skip(_echo_skip, "_c_shot", ...) + the first tracer's _c_fired note to its shooter.</summary>
        public void ShotFx(int skip, Vec3 from, Vec3 to, int vis)
        {
            var m = new DlShotMsg { From = from, To = to, Vis = vis };
            if (!R.Predicts(skip))
            {
                SendAll(m, Delivery.Unreliable);
                return;
            }
            SendSkip(skip, m, Delivery.Unreliable);
            if (R.FiredNote && skip == R.EchoSkip)
            {
                R.FiredNote = false;
                int n = S.Pl.Has(skip) ? S.Pl[skip].Fired : 0;
                SendTo(skip, new DlFiredMsg { N = n, To = to, Vis = vis }, Delivery.Reliable);
            }
        }

        /// <summary>game.gd:4367-4376 _snd_to.</summary>
        public void SndTo(int pid, string ev, double vol)
        {
            if (Lab != "")
                SndSent[ev] = SndSent.Get(ev, 0) + 1;
            SendTo(pid, new DlUiMsg { Ev = ev, Vol = (float)vol }, Delivery.Reliable);
        }

        /// <summary>game.gd:4393-4400 _private_say.</summary>
        public void PrivateSay(int pid, string text)
        {
            if (pid == 1 || Game.Roster.Players.Has(pid))
                SendTo(pid, new DlPrivateSayMsg { Text = text }, Delivery.Reliable);
        }

        /// <summary>game.gd:4235-4245 _send_marks.</summary>
        void SendMarks()
        {
            foreach (var kv in S.MarksOut)
            {
                S.HitMarks += 1;
                SendTo(kv.Key, new DlMarkMsg { K = kv.Value }, Delivery.Unreliable);
            }
            S.MarksOut.Clear();
        }

        /// <summary>game.gd:4454-4482 _broadcast: the state to everyone, then each earner's pop.</summary>
        void Broadcast()
        {
            var st = DeadlineWire.BuildState(R);
            var msg = new DlStateNetMsg { M = st };
            if (Lab == "deadline_scale")
            {
                var w = new NetWriter();
                msg.Write(w);
                StateBytes = Math.Max(StateBytes, w.ToSegment().Count);
            }
            Game.Net.ToAll(msg, Delivery.UnreliableOrdered, 1);
            foreach (var (pid, n) in DeadlineWire.TakeEarns(R))
                SendTo(pid, new DlEarnMsg { N = n }, Delivery.Unreliable);
        }

        /// <summary>crowd.gd:505-511: the coworkers' packet to every peer (unreliable ordered, its own stream).</summary>
        void SendCrowd(byte[] pkt) => Game.Net.ToAll(new DlCrowdMsg { B = pkt }, Delivery.UnreliableOrdered, 2);
    }
}
