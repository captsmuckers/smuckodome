using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Net;
using UnityEngine;
using CR = SmuckoDome.Core.Modes.CritterCourt.CourtRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>
    /// game.gd:2188-2414, 3016-3136 the client side's receiving end (card P4-CC-14 messages): the unpacked state (_cl per
    /// player, golds, pen radius, round, event, jet, Pete, overtime), the court size and the platform radius on a client,
    /// and counters for every rpc. The visuals they drive are cards CC-15 (rockets, booms, turn spins), CC-16 (court),
    /// CC-17 (looks) and CC-18 (UI, fx).
    /// </summary>
    public sealed partial class CritterCourtMode
    {
        public readonly GdDict<int, CcPack> Cl = new GdDict<int, CcPack>();
        public List<Vec3> ClGolds = new List<Vec3>();
        public double ClPenR = 6.0, ClJet = -1.0;
        public bool ClWarn, ClOt, ClHasPete;
        public int ClRound, ClSize = -1;
        public string ClEvent = "";
        public Vec3 ClPete;
        public int StatesGot, RocketsGot, BoomsGot, TurnsGot, FxGot, TellsGot;
        public readonly GdDict<string, int> FxBy = new GdDict<string, int>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.CritterCourt;
            n.Register<CcStateMsg>((ushort)(b + 1));
            n.Register<CcTellMsg>((ushort)(b + 2));
            n.Register<CcRocketMsg>((ushort)(b + 3));
            n.Register<CcBoomMsg>((ushort)(b + 4));
            n.Register<CcTurnMsg>((ushort)(b + 5));
            n.Register<CcFxMsg>((ushort)(b + 6));
            n.Register<CcSeedRepMsg>((ushort)(b + 7));
            _subs.Add(n.OnClient<CcStateMsg>(OnClientMsg));
            _subs.Add(n.OnClient<CcTellMsg>(m => { TellsGot++; Game.Announce(m.Text, false); }));
            _subs.Add(n.OnClient<CcRocketMsg>(OnClientMsg));
            _subs.Add(n.OnClient<CcBoomMsg>(OnClientMsg));
            _subs.Add(n.OnClient<CcTurnMsg>(OnClientMsg));
            _subs.Add(n.OnClient<CcFxMsg>(OnClientMsg));
            _subs.Add(n.OnServer<CcSeedRepMsg>((pid, m) => OnSeedRep(pid, m)));
        }

        /// <summary>One handler for every fx message (the host calls it for its own copy: _fx_all's callv).</summary>
        void OnClientMsg(INetMessage m)
        {
            switch (m)
            {
                case CcStateMsg st:
                    OnState(st);
                    break;
                case CcRocketMsg r:
                    RocketsGot++;
                    ClientRocket(r);
                    break;
                case CcBoomMsg bm:
                    BoomsGot++;
                    ClientBoom(bm);
                    break;
                case CcTurnMsg t:
                    TurnsGot++;
                    ClientTurn(t);
                    break;
                case CcFxMsg f:
                    FxGot++;
                    FxBy[f.Method] = FxBy.Get(f.Method, 0) + 1;
                    ClientFx(f);
                    break;
            }
        }

        /// <summary>game.gd:2214-2235 _c_state.</summary>
        void OnState(CcStateMsg d)
        {
            StatesGot++;
            Cl.Clear();
            foreach (var kv in d.P)
                Cl[kv.Key] = CR.Unpack(kv.Value);
            ClGolds = d.G;
            ClPenR = d.R;
            ClWarn = d.W;
            ClRound = d.N;
            ClEvent = d.E;
            ClJet = d.J;
            ClHasPete = d.HasPt;
            ClPete = d.Pt;
            ClOt = d.Ot;
            if (d.S != ClSize)
            {
                ClSize = d.S;
                if (!Game.IsServer)
                    ApplySize(d.S);
            }
            if (!Game.IsServer)
                SetPenRadius(d.R);
        }

        public CcPack? ClOf(int pid) => Cl.TryGetValue(pid, out var p) ? p : null;

        // (the visuals: CC-15 .. CC-18)
        partial void ClientRocketVisual(CcRocketMsg r);
        partial void ClientBoomVisual(CcBoomMsg b);
        partial void ClientTurnVisual(CcTurnMsg t);
        partial void ClientFxVisual(CcFxMsg f);
        void ClientRocket(CcRocketMsg r) => ClientRocketVisual(r);
        void ClientBoom(CcBoomMsg b) => ClientBoomVisual(b);
        void ClientTurn(CcTurnMsg t) => ClientTurnVisual(t);
        void ClientFx(CcFxMsg f) => ClientFxVisual(f);
    }
}
