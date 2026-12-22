using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>Client -&gt; server: "use this set" (KartTune.Sets); server -&gt; everyone: which one it is now.</summary>
    public sealed class KartTuneMsg : INetMessage
    {
        public byte Set;
        /// <summary>Someone just picked it: its name shows for a second.</summary>
        public bool Show;
        public void Write(NetWriter w) { w.Byte(Set); w.Bool(Show); }
        public void Read(NetReader r) { Set = r.Byte(); Show = r.Bool(); }
    }

    /// <summary>
    /// What driving feels like (2026-12-21): which set of handling numbers holds (<see cref="KartTune"/>; --kart-tune: F5 to F8 pick
    /// one in the race, for everyone), every kart's own life (<see cref="KartLook"/>: leaning, bouncing, tricks; <see cref="KartFx"/>:
    /// smoke, sparks, dust, wind), the wind in my ears.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>--kart-tune (or --kart-tune=calm / quick / fast / wild to start with that one): the playtest's keys work.</summary>
        public static bool TuneKeys = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--kart-tune" || a.StartsWith("--kart-tune=", StringComparison.Ordinal));
        /// <summary>The set races start with, kept from one to the next.</summary>
        public static KartTune TuneNow = Array.Find(KartTune.Sets, t => t.Name.Equals(CmdArg("kart-tune"), StringComparison.OrdinalIgnoreCase)) ?? KartTune.Default;

        /// <summary>The set that holds on this peer.</summary>
        public KartTune Tune { get; private set; } = KartTune.Default;
        /// <summary>Its name on the screen, seconds left (0 = not shown).</summary>
        public double TuneShown { get; private set; }

        void TuneNet()
        {
            Game.Net.Register<KartTuneMsg>((ushort)(MessageIds.Kart + 19));
            _subs.Add(Game.Net.OnClient<KartTuneMsg>(m =>
            {
                Bump("tune");
                if (!Game.IsServer)
                    UseTune(KartTune.Of(m.Set), m.Show);
            }));
            _subs.Add(Game.Net.OnServer<KartTuneMsg>((pid, m) =>
            {
                if (TuneKeys && Game.Roster.Players.Has(pid))
                    PickTune(KartTune.Of(m.Set));
            }));
        }

        /// <summary>Server: this set for everyone, from now on.</summary>
        public void PickTune(KartTune t)
        {
            TuneNow = t;
            UseTune(t, true);
            Game.Net.ToSome(pid => pid != 1, new KartTuneMsg { Set = (byte)t.Index, Show = true }, Delivery.Reliable);
        }

        void SendTuneTo(int pid) => Game.Net.ToPeer(pid, new KartTuneMsg { Set = (byte)Tune.Index }, Delivery.Reliable);

        void UseTune(KartTune t, bool show)
        {
            Tune = t;
            Race?.SetTune(t);
            if (Pc != null)
                Pc.B.Tune = t;
            CamDist = t.CamDist;
            CamPitch = t.CamPitch;
            if (show)
            {
                TuneShown = 1.0;
                if (Gs.RigImpl is SmuckoDome.Game.Camera.CameraRig rig)
                    rig.Distance = (float)t.CamDist;
                AudioSystem.Ui("tick", 0.7);
            }
        }

        /// <summary>Every drawn frame: the playtest's keys.</summary>
        void TuneFrame(double dt)
        {
            TuneShown = Math.Max(0.0, TuneShown - dt);
            if (!TuneKeys || Game.Roster.Dedicated || !Application.isFocused)
                return;
            int i = SmuckoDome.Game.Input.InputDevices.TuneKey() - 5;
            if (i < 0)
                return;
            if (i == 4)
            {
                PhoneKey();
                return;
            }
            if (Game.IsServer)
                PickTune(KartTune.Of(i));
            else
                Game.Net.ToServer(new KartTuneMsg { Set = (byte)i }, Delivery.Reliable);
        }

        /// <summary>F9 (--kart-tune, who hosts): the Bat Phone in my hand, to try her out.</summary>
        public bool PhoneKey()
        {
            bool ok = TuneKeys && Game.IsServer && Race != null && ByPid.TryGetValue(Game.Net.MyId, out var r) && Race.PhoneNow(r.R, Game.Rng.Randi());
            if (ok)
                AudioSystem.Ui("tick", 0.7);
            return ok;
        }

        /// <summary>The set's name, a second long, in the race's lettering.</summary>
        static ModeHudPanel TunePanel(KartRaceMode m) => new ModeHudPanel
        {
            Id = "kart_tune", At = new HudAnchor(0, 0, 1, 0, 0, 120f, 0, 200f), Make = () => new KartTuneName(), Paint = e => ((KartTuneName)e).Set(m.Tune.Name),
            Shown = () => m.TuneShown > 0.0, Model = () => m.Tune.Name,
        };

        // ------------------------------------------------------------------ the karts' own life (peers that draw)

        readonly Dictionary<int, (KartLook Look, KartFx Fx)> _live = new Dictionary<int, (KartLook, KartFx)>();
        KartWind? _wind;
        readonly List<int> _dead = new List<int>();

        /// <summary>(tests) a kart's look on this peer.</summary>
        public KartLook? LookOf(VehicleBody v) => _live.TryGetValue(v.Eid, out var l) ? l.Look : null;
        /// <summary>(tests) a kart's smoke and sparks on this peer.</summary>
        public KartFx? FxOf(VehicleBody v) => _live.TryGetValue(v.Eid, out var l) ? l.Fx : null;

        void FeelFrame(double dt)
        {
            TuneFrame(dt);
            if (!Build.Draws || Game.Roster.Dedicated || T == null)
                return;
            var mine = MyKart();
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is VehicleBody e) || !e.Valid || e.VehicleKind != "kart" || _live.ContainsKey(e.Eid))
                    continue;
                _live[e.Eid] = (KartLook.On(e, this), new KartFx(transform, e) { Dust = KartFx.DustOf(T?.Id ?? "") });
            }
            _dead.Clear();
            foreach (var kv in _live)
            {
                if (!Game.Entities.TryGetValue(kv.Key, out var x) || !(x is VehicleBody e) || !e.Valid)
                {
                    kv.Value.Fx.Dispose();
                    _dead.Add(kv.Key);
                    continue;
                }
                var p = e.DrawnPosition;
                var at = new Vec2(p.X, p.Z);
                bool grass = (e.NetFlags & 256) != 0 || (T.RoadDist(at).D > T.W * 0.5 + 0.3 && T.ShortcutDist(at).D > 3.0);
                kv.Value.Fx.Frame((float)dt, e.NetFlags, Tune, grass, kv.Value.Look, e == mine);
            }
            foreach (int k in _dead)
                _live.Remove(k);
            if (Gs.RigImpl is SmuckoDome.Game.Camera.CameraRig rig && rig.Cam != null)
            {
                _wind ??= new KartWind(transform);
                var who = mine;
                if (rig.WatchPeer != 0)
                    who = KartOf(rig.WatchPeer) ?? mine;
                _wind.Frame((float)dt, rig.Cam, who, Tune, who != null && (who.NetFlags & 32) != 0);
            }
        }

        void FeelCleanup()
        {
            foreach (var l in _live.Values)
                l.Fx.Dispose();
            _live.Clear();
            _wind?.Dispose();
            _wind = null;
        }
    }

    /// <summary>The name of a handling set, for the playtest's keys.</summary>
    public sealed class KartTuneName : UnityEngine.UIElements.VisualElement
    {
        string _text = "";
        public string Shown => _text;

        public KartTuneName()
        {
            name = "kart tune";
            pickingMode = UnityEngine.UIElements.PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                const float H = 46f;
                RaceLetters.Draw(ctx.painter2D, _text, new Vector2((contentRect.width - RaceLetters.Width(_text, H)) * 0.5f, 10f), H, new Color(1f, 0.8f, 0.16f));
            };
        }

        public void Set(string s)
        {
            if (_text == s)
                return;
            _text = s;
            MarkDirtyRepaint();
        }
    }
}
