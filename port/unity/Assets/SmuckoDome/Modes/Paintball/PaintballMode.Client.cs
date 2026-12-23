using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game.Entities;
using Codec = SmuckoDome.Core.Paintball.PaintballCodec;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Cards P4-PB-15/16, the client's state side: _c_state's own-state hooks (1981-2041: the reload sounds, going out),
    /// _c_tr decoded by Core into tracer calls (2113-2154), and the per-frame clock. The host ticks its view inside its
    /// server tick (HostViewTick); a client in ClientFrame. Drawing (tracers, splats, rain, gun models, the HUD) only when
    /// something draws; what was drawn is kept as data for the labs.
    /// </summary>
    public sealed partial class PaintballMode
    {
        /// <summary>(labs) tracer calls the view got: (from, to, team, weapon, hit eid, look 0 / 2 = drawn on the press).</summary>
        public readonly List<(Vec3 From, Vec3 To, int Team, int W, long Hit, int Look)> TracersSeen = new List<(Vec3, Vec3, int, int, long, int)>();
        /// <summary>(labs) sounds the local view played: event -&gt; count.</summary>
        public readonly Dictionary<string, int> Heard = new Dictionary<string, int>();
        public int HitMarks, Hurts, Washes, Revs, Clears, Refuses;
        bool _wasReloading, _wasOut;
        readonly Dictionary<long, bool> _clRl = new Dictionary<long, bool>();
        bool _viewBuilt;

        /// <summary>paintball.gd:302-308 (not dedicated): the client fx and the HUD.</summary>
        void ClientBuild()
        {
            if (Game.Roster.Dedicated && Game.IsServer)
                return;
            _viewBuilt = true;
            ViewBuild();
        }

        void ClientCleanup() => ViewCleanup();

        public override void ClientFrame(double dt)
        {
            if (Game.IsServer && !(HostFrames && _viewBuilt))
                return;   // (ticks run by hand: the host's view runs in its server tick)
            ViewTick(dt);
        }

        void HostViewTick(double dt)
        {
            if (Game.Roster.Dedicated || HostFrames || !_viewBuilt)
                return;
            ViewTick(dt);
        }

        /// <summary>paintball.gd:2353-2470 _process's state part: the clock, my spread inputs.</summary>
        void ViewTick(double dt)
        {
            C.ClT += dt;
            C.Me = Game.Net.MyId;
            C.Multiplayer = true;
            ViewFrame(dt);
        }

        /// <summary>A player's team as this client knows it: the body's (GameSession syncs teams as they change), else the
        /// board's (before the first team packet).</summary>
        public int ClTeam(PlayerBody p) => p.Team >= 0 ? p.Team : C.Board.Has(p.PeerId) ? C.Board[p.PeerId][5] : -1;

        /// <summary>A sound on this peer: the labs' tally, then the shared player (at a point, or 2D when at is null).</summary>
        public void Hear(string ev, Vec3? at = null, double size = 1.0, double pitch = 1.0)
        {
            Heard[ev] = (Heard.TryGetValue(ev, out var n) ? n : 0) + 1;
            if (at is Vec3 p)
                SmuckoDome.Game.Audio.AudioSystem.At(ev, p, size, pitch);
            else
                SmuckoDome.Game.Audio.AudioSystem.Ui(ev, size);
        }

        /// <summary>paintball.gd:1979-2041 _on_my_state + _others_reload after a state packet.</summary>
        void OnState()
        {
            int my = Game.Net.MyId;
            if (C.St.Has(my))
                OnMyState(C.St[my]);
            foreach (var kv in C.St)
            {
                if (kv.Key == my)
                    continue;
                bool rl = (kv.Value.Fl & 2) != 0;
                bool was = _clRl.TryGetValue(kv.Key, out var w) && w;
                _clRl[kv.Key] = rl;
                if (rl == was || (kv.Value.Fl & 1) != 0)
                    continue;
                if (Game.PlayersByPeer.TryGetValue((int)kv.Key, out var p) && p is PlayerBody pb && pb.Valid)
                    Hear(rl ? "pnt_reload" : "pnt_reload_done", pb.Position, 0.55);   // (paintball.gd:2038: at their body, quieter)
            }
            ViewState();
        }

        /// <summary>paintball.gd:1995-2028 _on_my_state: reconcile the predicted magazine, my reload sounds, going out.</summary>
        void OnMyState(PbSt mine)
        {
            bool rl = (mine.Fl & 2) != 0;
            bool mineRl = PredictMyState(mine);
            var meB = MyBody();
            if (rl && !_wasReloading && !mineRl && meB != null)
                Hear("pnt_reload", meB.Position, 0.8);
            else if (!rl && _wasReloading && (mine.Fl & 1) == 0 && !mineRl && meB != null)
                Hear("pnt_reload_done", meB.Position, 0.8);
            _wasReloading = rl;
            bool isOut = (mine.Fl & 1) != 0;
            if (isOut && !_wasOut)
                ViewOut();
            _wasOut = isOut;
        }

        void ViewFeed(PbFeedMsg f)
        {
            if (f.Pid == Game.Net.MyId && !(Game.IsServer && Game.Roster.Dedicated))
                Hear("pnt_out");   // (2D, only the one going out)
            var vp = Game.PlayersByPeer.TryGetValue(f.Pid, out var vb) && vb is PlayerBody vpb && vpb.Valid ? vpb.Position : (Vec3?)null;
            if (vp != null)
                Hear("splat", vp, 1.2, 0.8);   // (everyone: a wet splat at the one going out)
        }

        void ViewHitMark(PbHitMarkMsg hm)
        {
            HitMarks++;
            bool head = (hm.Fl & 1) != 0, kill = (hm.Fl & 2) != 0;   // (the sounds: the hit marker's own, Hitmarker.SoundCb)
            ShotConfirm(hm.Dmg, head, kill, hm.At);
        }

        void ViewHurt(PbHurtMsg h)
        {
            Hurts++;
            var meH = MyBody();
            if (meH != null)
                Hear("splat", meH.Position, 0.8, 0.9);
            ShotHurt(h.From, h.Dmg);
        }

        void ViewRev(double dir)
        {
            Revs++;
            UiGust(dir);
        }

        /// <summary>paintball.gd:2113-2154 _c_tr: Core decodes, the view draws each tracer and plays one fire sound a shooter.</summary>
        void ViewTracers(byte[] b)
        {
            var me = MyBody();
            var log = new List<PbCall>();
            Codec.DecodeTracers(C, b, Map != null, me != null ? me.Eid : -1, (long)(UnityEngine.Time.realtimeSinceStartupAsDouble * 1000.0), MyRtt(), log);
            foreach (var c in log)
            {
                var a = c.Args;
                if (c.Kind == "tracer")
                {
                    var t = ((Vec3)a[0]!, (Vec3)a[1]!, Convert.ToInt32(a[3]), Convert.ToInt32(a[4]), Convert.ToInt64(a[5]), Convert.ToInt32(a[8]));
                    TracersSeen.Add(t);
                    if (TracersSeen.Count > 512)
                        TracersSeen.RemoveAt(0);
                    DrawTracer((Vec3)a[0]!, (Vec3)a[1]!, (Vec3)a[2]!, t.Item3, t.Item4, t.Item5, a[6] is Vec3 lv ? lv : (Vec3?)null, (bool)a[7]!, t.Item6);
                }
                else if (c.Kind == "audio")
                    Hear((string)a[0]!, (Vec3)a[1]!, Convert.ToDouble(a[2]));
            }
        }

        void ViewWash(int eid)
        {
            Washes++;
            WashPaint(eid);
        }

        void ViewClear()
        {
            Clears++;
            ClearMarks();
        }

        void ViewRefuse(PbRefuseMsg rf)
        {
            Refuses++;
            ShotRefused(rf);
        }

        // ---- the view's parts (PaintballMode.View.cs / .LocalShot.cs)
        partial void ViewBuildImpl();
        partial void ViewCleanupImpl();
        partial void ViewFrameImpl(double dt);
        partial void ViewStateImpl();
        partial void ViewOutImpl();
        partial void DrawTracerImpl(Vec3 from, Vec3 to, Vec3 n, int team, int widx, long hit, Vec3? local, bool sky, int look);
        partial void ClearMarksImpl();
        partial void ShotConfirmImpl(int dmg, bool head, bool kill, Vec3 at);
        partial void ShotHurtImpl(Vec3 from, int dmg);
        partial void ShotRefusedImpl(PbRefuseMsg rf);
        partial void PredictMyStateImpl(PbSt mine, ref bool mineRl);
        partial void MyRttImpl(ref double rtt);

        void ViewBuild() => ViewBuildImpl();
        void ViewCleanup() => ViewCleanupImpl();
        void ViewFrame(double dt) => ViewFrameImpl(dt);
        void ViewState() => ViewStateImpl();
        void ViewOut() => ViewOutImpl();
        void DrawTracer(Vec3 from, Vec3 to, Vec3 n, int team, int widx, long hit, Vec3? local, bool sky, int look) => DrawTracerImpl(from, to, n, team, widx, hit, local, sky, look);
        void ClearMarks() => ClearMarksImpl();
        void ShotConfirm(int dmg, bool head, bool kill, Vec3 at) => ShotConfirmImpl(dmg, head, kill, at);
        void ShotHurt(Vec3 from, int dmg) => ShotHurtImpl(from, dmg);
        void ShotRefused(PbRefuseMsg rf) => ShotRefusedImpl(rf);
        bool PredictMyState(PbSt mine) { bool r = false; PredictMyStateImpl(mine, ref r); return r; }
        double MyRtt() { double r = 0.0; MyRttImpl(ref r); return r; }
    }
}
