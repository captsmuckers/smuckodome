using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Yard;
using SmuckoDome.Net;

namespace SmuckoDome.App.Yard
{
    /// <summary>scripts/lobby/courts.gd: the basketball half-court and the bowling lane (Core <see cref="CourtRules"/>), and
    /// the two chalkboards' text on every peer (courts.gd:311-314 _c_boards; the rules resend it every 3 s for late
    /// joiners, courts.gd:98-102).</summary>
    public sealed class Courts : YardPart
    {
        public readonly CourtRules R;
        readonly List<System.IDisposable> _subs = new List<System.IDisposable>();
        readonly YardBoardsMsg _out = new YardBoardsMsg();

        public Courts(LobbyMode mode, YardWorld w) : base(mode, w) { R = new CourtRules(w); }

        public override void Build()
        {
            var n = Mode.Game.Net;
            n.Register<YardBoardsMsg>((ushort)(MessageIds.Lobby + 4));
            _subs.Add(n.OnClient<YardBoardsMsg>(m => Mode.SetCourtBoards(m.Hoop, m.Lane)));   // (copied out: the facade reuses m)
        }

        public override void Dispose()
        {
            foreach (var s in _subs)
                s.Dispose();
            _subs.Clear();
        }

        /// <summary>Server: courts.gd bcast("_c_boards", [hoop, lane]) to every client (the host shows them directly).</summary>
        public void SendBoards(string hoop, string lane)
        {
            _out.Hoop = hoop;
            _out.Lane = lane;
            Mode.Game.Net.ToSome(pid => pid != 1, _out, Delivery.Reliable);
        }

        public override void ServerStart() => R.ServerStart();
        public override void Tick(double dt) => R.Tick(dt);
        public override string Prompt(string heldToy, System.Numerics.Vector3 pos, Core.Gd.GdDict<string, object?>? me) => CourtRules.Prompt(heldToy);
    }

    /// <summary>courts.gd _c_boards(hoop, lane): BEST STREAK and LAST ROLL (MessageIds.Lobby + 4, reliable).</summary>
    public sealed class YardBoardsMsg : INetMessage
    {
        public string Hoop = "", Lane = "";
        public void Write(NetWriter w) { w.String(Hoop); w.String(Lane); }
        public void Read(NetReader r) { Hoop = r.String(); Lane = r.String(); }
    }
}
