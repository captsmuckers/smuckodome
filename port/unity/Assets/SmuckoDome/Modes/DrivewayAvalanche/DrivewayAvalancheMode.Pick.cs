using System;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.DrivewayAvalanche.AvalancheRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.DrivewayAvalanche
{
    /// <summary>What the IT has picked and what is ready to go (server -> that IT alone; Sel -1: not IT any more).</summary>
    public sealed class DaPickMsg : INetMessage
    {
        public int Sel = -1, Ready;
        public void Write(NetWriter w) { w.Int(Sel); w.Int(Ready); }
        public void Read(NetReader r) { Sel = r.Int(); Ready = r.Int(); }
    }

    /// <summary>
    /// The piece the IT has picked stands next to them, on their own screen only (2026-12-23): full size when it can go, small till then; the
    /// fridge waits on the other side whenever it's ready. No text. The climbers are told nothing: the server sends it to the IT and nobody
    /// else, and only an IT's own screen draws it. It has no collider and is no entity.
    /// </summary>
    public sealed partial class DrivewayAvalancheMode
    {
        const int FridgeBit = 4;   // (after the menu's four)
        readonly System.Collections.Generic.Dictionary<int, (int Sel, int Ready)> _told = new System.Collections.Generic.Dictionary<int, (int, int)>();
        IDisposable? _pickSub;
        /// <summary>What this screen's player has picked (-1: they aren't IT), and what is ready (a bit each, the menu's order, then the fridge).</summary>
        public int PickSel { get; private set; } = -1;
        public int PickReady { get; private set; }
        /// <summary>Told so far (labs).</summary>
        public int PicksTold { get; private set; }
        readonly GameObject?[] _show = new GameObject?[2];
        int _showSel = -1;
        readonly float[] _size = new float[2];
        float _turn;

        void PickSetup()
        {
            Game.Net.Register<DaPickMsg>((ushort)(MessageIds.DrivewayAvalanche + 1));
            _pickSub = Game.Net.OnClient<DaPickMsg>(m => Picked(m.Sel, m.Ready));
        }

        void OnDestroy() => _pickSub?.Dispose();

        void Picked(int sel, int ready)
        {
            PickSel = sel >= 0 && sel < R.Menu.Length ? sel : -1;
            PickReady = ready;
        }

        /// <summary>Server, every tick: each IT hears of their own pick when it changes.</summary>
        void PickTick()
        {
            var its = ItIds();
            foreach (int pid in its)
                if (S.St.TryGetValue(pid, out var st))
                {
                    int ready = 0;
                    for (int i = 0; i < R.Menu.Length; i++)
                        if (st.Cd.Get(R.Menu[i], 0.0) <= 0.0)
                            ready |= 1 << i;
                    if (st.Cd.Get("fridge", 0.0) <= 0.0)
                        ready |= 1 << FridgeBit;
                    Tell(pid, st.Sel, ready);
                }
            foreach (int pid in new System.Collections.Generic.List<int>(_told.Keys))
                if (!its.Contains(pid))
                {
                    Tell(pid, -1, 0);
                    _told.Remove(pid);
                }
        }

        void Tell(int pid, int sel, int ready)
        {
            if (_told.TryGetValue(pid, out var was) && was == (sel, ready))
                return;
            _told[pid] = (sel, ready);
            PicksTold++;
            if (pid == Game.Net.MyId)
                Picked(sel, ready);
            else if (Game.Roster.Players.Has(pid))
                Game.Net.ToPeer(pid, new DaPickMsg { Sel = sel, Ready = ready }, Delivery.Reliable);
        }

        /// <summary>Every drawn frame, on this screen.</summary>
        void PickFrame(float dt)
        {
            if (!Build.Draws)
                return;
            bool on = PickSel >= 0 && Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var ip) && ip is PlayerBody;
            if (on && _showSel != PickSel)
            {
                if (_show[0] != null)
                    Destroy(_show[0]);
                _show[0] = JunkLooks.Stand(transform, R.Menu[PickSel]);
                _size[0] = 0.3f;
                _showSel = PickSel;
            }
            if (on && _show[1] == null)
                _show[1] = JunkLooks.Stand(transform, "fridge");
            _turn = Mathf.Repeat(_turn + dt * 40f, 360f);
            for (int i = 0; i < 2; i++)
            {
                if (!(_show[i] is GameObject g) || g == null)
                    continue;
                if (g.activeSelf != on)
                    g.SetActive(on);
                if (!on)
                    continue;
                bool ready = (PickReady & (1 << (i == 0 ? PickSel : FridgeBit))) != 0;
                float want = ready ? 1f : i == 0 ? 0.45f : 0.3f;
                _size[i] = Mathf.MoveTowards(_size[i], want, dt * (want > _size[i] ? 5f : 9f));
                var me = ((PlayerBody)Game.PlayersByPeer[Game.Net.MyId]!).transform.position;
                float high = i == 0 ? 0.55f : 0.98f;
                g.transform.position = me + new Vec3(i == 0 ? 1.35f : -1.7f, -0.85f + high * _size[i], -0.25f).ToUnity();
                g.transform.localScale = Vector3.one * _size[i];
                g.transform.rotation = i == 0 ? Quaternion.Euler(0, _turn, 0) * Quaternion.Euler(0, 0, 12f) : Quaternion.Euler(0, 24f, 0) * Quaternion.Euler(0, 0, 90f) * Quaternion.Euler(90f, 0, 0);
            }
        }
    }
}
