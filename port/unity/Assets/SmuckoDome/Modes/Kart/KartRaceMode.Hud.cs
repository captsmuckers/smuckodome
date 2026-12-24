using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using UnityEngine;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-25 / 26, what my screen shows of the race (2026-12-21, the owner: no boards over the kart, no title or clock at the
    /// top): the badge in the bottom right corner (KartBadge.cs: place, laps, the seconds left once someone is home), the track's name
    /// across the grid before the lights, the button hints on the grid of my first few races, the standings board between
    /// cup races (Game/UI/StandingsBoard; ClientUi shows <see cref="Board"/>). What a kart carries, what's wrong with it and how its drift
    /// is doing show on the kart itself (Items/KartArmsView.cs, the sparks).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>The standings board's data (this mode's race: a new mode loads for the next one).</summary>
        public StandingsBoard? Board;
        /// <summary>The rescue's screen dip (0 = none): black over the screen as my kart is put back, clearing in
        /// <see cref="RescueFadeT"/> s (ClientUi shows it on the shared fade).</summary>
        public double FadeAlpha;
        public static double RescueFadeT => Calm.On ? 1.4 : 0.6;
        double _rescueT = 99.0;
        bool _offWas;
        /// <summary>The badge and the title, as data (tests read it).</summary>
        public readonly KartHudModel HudNow = new KartHudModel();
        /// <summary>(every peer) seconds the rest have left to get home, -1 = nobody is home yet.</summary>
        public double LeftHome { get; private set; } = -1.0;
        /// <summary>The countdown shows from here.</summary>
        public const double LeftShows = 30.0;
        /// <summary>The track's name: in as the grid forms, gone this long before the green.</summary>
        public const double TitleIn = 0.45, TitleOut = 0.35, TitleGone = 1.0;
        /// <summary>The button hints show on the grid of this many races, then never again (kept with the settings).</summary>
        public const int HintRaces = 3;
        const string RacesKey = "kart.races";
        int _racesRun = -1;
        bool _counted;

        /// <summary>My status says I was just rescued: start the dip on its first frame.</summary>
        void RescueFade(double dt)
        {
            bool off = Me != null && Me.Off && !Me.Fin;
            if (off && !_offWas)
                _rescueT = 0.0;
            _offWas = off;
            _rescueT += dt;
            FadeAlpha = _rescueT < RescueFadeT ? (Calm.On ? 0.6 * Calm.Swell((float)_rescueT, 0.5f, 0.9f) : 0.85 * (1.0 - _rescueT / RescueFadeT)) : 0.0;
        }

        /// <summary>Server: how long the rest have.</summary>
        double LeftNow()
        {
            var R = Race!;
            if (R.State != "race")
                return -1.0;
            double left = TimeLeft > 0.0 && TimeLeft <= LeftShows ? TimeLeft : -1.0;
            if (R.FirstFinT >= 0.0)
            {
                double w = FinishWindow - (R.RaceT - R.FirstFinT);
                left = left < 0.0 ? w : Math.Min(left, w);
            }
            return left;
        }

        /// <summary>Every drawn frame: the data for the badge and the title.</summary>
        void HudFrame(double dt)
        {
            if (!Game.IsServer && LeftHome > 0.0)
                LeftHome = Math.Max(0.0, LeftHome - dt);
            var h = HudNow;
            bool racing = Me != null && (Me.State == "race" || Me.State == "done");
            h.Place = racing ? (int)Me!.Pos : 0;
            h.Laps = racing ? (int)Me!.Laps : 0;
            h.Home = racing && Me!.Fin;
            h.Done = !racing ? 0 : h.Home ? h.Laps : (int)Me!.Lap - 1;
            h.Left = racing && !h.Home && Me!.State == "race" && LeftHome >= 0.0 && LeftHome <= LeftShows ? (int)Math.Ceiling(LeftHome) : -1;
            double green = Start.ToGreen ?? 0.0;
            h.Track = T != null && green > TitleGone ? T.Title : "";
            h.In = Mathf.Clamp01((float)((GridSecs - green) / TitleIn));
            h.Out = Mathf.Clamp01((float)((TitleGone + TitleOut - green) / TitleOut));
            h.Accent = Accents.TryGetValue(TrackId, out var c) ? c : new Color(0.86f, 0.12f, 0.16f);
            Screen_(racing);
            if (racing && !_counted)
            {
                _counted = true;
                if (RacesRun < HintRaces)
                    UserSettings.Set(RacesKey, (RacesRun + 1).ToString());
            }
        }

        /// <summary>My items, the lap, the map, as data (tests read it).</summary>
        public readonly KartScreenModel ScreenNow = new KartScreenModel();

        readonly KartWay _way = new KartWay();

        void Screen_(bool racing)
        {
            var m = ScreenNow;
            Arms.TryGetValue(Game.Net.MyId, out var mine);
            for (int i = 0; i < 2; i++)
            {
                m.Item[i] = mine?.Id[i] ?? "";
                m.Ammo[i] = mine?.Ammo[i] ?? 0;
                m.Roll[i] = mine?.Roll[i] ?? -1;
            }
            m.Firing = mine != null && mine.Has(KartArmsState.Firing);
            m.Laps = racing ? (int)Me!.Laps : 0;
            m.Lap = racing ? Math.Clamp((int)Me!.Lap, 1, Math.Max(1, m.Laps)) : 0;
            m.Track = T;
            m.Karts.Clear();
            bool seen = false;
            foreach (var s in Arms.Values)
            {
                if (s.Eid < 0 || !Game.Entities.TryGetValue(s.Eid, out var e) || !(e is SmuckoDome.Game.Entities.VehicleBody v) || !v.Valid)
                    continue;
                var at = v.DrawnPosition;
                var f = SmuckoDome.Game.Space.GdSpace.ToGd(v.DrawnPose.rotation * Vector3.forward);
                if (s.Pid == Game.Net.MyId)
                {
                    seen = true;
                    _way.Step(T!, new System.Numerics.Vector2(at.X, at.Z), new System.Numerics.Vector2(f.X, f.Z),
                        racing && Me!.State == "race" && !Me.Fin && !Me.Off && !Me.Spin, Time.unscaledDeltaTime);
                }
                var col = Gs.PlayersByPeer.TryGetValue(s.Pid, out var p) && p is SmuckoDome.Game.Entities.PlayerBody b ? new Color(b.Color.R, b.Color.G, b.Color.B) : Color.gray;
                m.Karts.Add((new System.Numerics.Vector2(at.X, at.Z), new System.Numerics.Vector2(f.X, f.Z), col, s.Pid == Game.Net.MyId));
            }
            if (!seen)
                _way.Clear();
            m.Turn = _way.Wrong ? _way.Turn : 0;
        }

        /// <summary>The color behind the track's name.</summary>
        static readonly Dictionary<string, Color> Accents = new Dictionary<string, Color>
        {
            ["court"] = new Color(0.86f, 0.12f, 0.16f), ["volcano"] = new Color(1f, 0.36f, 0.05f), ["alley"] = new Color(0.95f, 0.62f, 0.05f), ["haunted"] = new Color(0.2f, 0.75f, 0.2f),
            ["park"] = new Color(0.8f, 0.42f, 0.08f), ["jungle"] = new Color(0.1f, 0.6f, 0.3f), ["beach"] = new Color(0.05f, 0.65f, 0.8f), ["snow"] = new Color(0.25f, 0.55f, 0.95f),
            ["neon"] = new Color(0.95f, 0.1f, 0.7f), ["space"] = new Color(0.45f, 0.25f, 0.95f), ["harbour"] = new Color(0.1f, 0.4f, 0.7f), ["factory"] = new Color(0.85f, 0.5f, 0.1f),
        };

        /// <summary>Races this player has started (kept with the settings).</summary>
        int RacesRun
        {
            get
            {
                if (_racesRun < 0)
                    _racesRun = int.TryParse(UserSettings.Get(RacesKey), out int n) ? n : 0;   // (as this race began: its own start doesn't count yet)
                return _racesRun;
            }
        }

        /// <summary>The button hints: on the grid of my first races only.</summary>
        string Hints() => Me != null && Me.State == "grid" && RacesRun < HintRaces ? "{kart_drive}    {kart_drift} drift    {kart_item} item" : "";

        IReadOnlyList<ModeHudPanel>? _panels;
        public override IReadOnlyList<ModeHudPanel> HudPanels()
        {
            if (_panels != null)
                return _panels;
            var o = new List<ModeHudPanel>(Panels());
            if (TuneKeys)
                o.Add(TunePanel(this));   // (the playtest's keys: KartRaceMode.Feel.cs)
            return _panels = o;
        }

        ModeHudPanel[] Panels() => new[]
        {
            new ModeHudPanel
            {
                Id = "kart_badge", At = new HudAnchor(1, 1, 1, 1, -KartBadge.W - 8f, -KartBadge.H - 6f, -8f, -6f), Make = () => new KartBadge(),
                Paint = e => ((KartBadge)e).Set(Copy(HudNow), Time.unscaledDeltaTime), Shown = () => HudNow.Place > 0, Model = () => HudNow,
            },
            new ModeHudPanel
            {
                Id = "kart_slots", At = new HudAnchor(0, 0, 0, 0, 10f, 8f, 10f + KartSlots.W, 8f + KartSlots.H), Make = () => new KartSlots(),
                Paint = e => ((KartSlots)e).Set(ScreenNow, Time.unscaledDeltaTime), Shown = () => HudNow.Place > 0 && !HudNow.Home, Model = () => ScreenNow,
            },
            new ModeHudPanel
            {
                Id = "kart_lap", At = new HudAnchor(0, 1, 0, 1, 14f, -KartLap.H - 10f, 14f + KartLap.W, -10f), Make = () => new KartLap(),
                Paint = e => ((KartLap)e).Set(ScreenNow.Lap, ScreenNow.Laps, Time.unscaledDeltaTime), Shown = () => HudNow.Place > 0, Model = () => ScreenNow,
            },
            new ModeHudPanel
            {
                Id = "kart_map", At = new HudAnchor(1, 1, 1, 1, -KartMap.W - 12f, -KartMap.H - 172f, -12f, -172f), Make = () => new KartMap(),
                Paint = e => ((KartMap)e).Set(ScreenNow), Shown = () => HudNow.Place > 0, Model = () => ScreenNow,
            },
            new ModeHudPanel
            {
                Id = "kart_way", At = new HudAnchor(0.5f, 0, 0.5f, 0, -KartWaySign.W * 0.5f, 96f, KartWaySign.W * 0.5f, 96f + KartWaySign.H), Make = () => new KartWaySign(),
                Paint = e => ((KartWaySign)e).Set(ScreenNow.Turn, Time.unscaledDeltaTime), Shown = () => ScreenNow.Turn != 0, Model = () => ScreenNow,
            },
            new ModeHudPanel
            {
                Id = "kart_title", At = new HudAnchor(0, 0, 1, 0, 0, 286f, 0, 460f)   /* (under the start lights, over my kart) */, Make = () => new KartTitle(), Paint = e => ((KartTitle)e).Set(HudNow),
                Shown = () => HudNow.Track != "", Model = () => HudNow,
            },
        };

        static KartHudModel Copy(KartHudModel m) => new KartHudModel { Place = m.Place, Done = m.Done, Laps = m.Laps, Home = m.Home, Left = m.Left };

        /// <summary>kart_race.gd:946-952 _c_standings: the board's data on this screen.</summary>
        void BoardFrom(KartStandings s) => Board = StandingsBoard.From(s, Game.Net.MyId);
    }
}
