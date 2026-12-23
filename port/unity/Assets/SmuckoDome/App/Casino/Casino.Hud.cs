using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// casino.gd:1113-1132, 1207-1243, 1345-1360, 1716-1815 + help.gd (P4-CAS-24): what the casino shows you that isn't on
    /// a machine.
    /// - The High Rollers board on the wall (the night's top stacks, biggest win, DOWN BAD, the house's thanks; a callout
    ///   on top for HOT_TIME s): the server redraws it every 3 s (at once on a callout) and sends it only when it changed
    ///   (CasinoBoardMsg); a client that just built the casino gets it with the tables (OnJoin).
    /// - The wallet card (Game/UI/WalletCard, top right): down here it also shows my CHIPS, and flashes on my wins
    ///   (<see cref="HudChips"/>, <see cref="HudInside"/>, <see cref="LastResultAt"/>: ClientUi reads them).
    /// - The Tab card: the rules of the table I'm at (the machine camera's, the one I'm in, my seat's, else the nearest
    ///   within 4.5 m), else the casino's own (Core Help).
    /// - The prompt line: a seat's ("{use} stand up"), nothing while I aim at a machine button (its own label), else the
    ///   tables'.
    /// - Inside: a darker, warmer ambient and no sun on this machine only (the room is a closed box; the sun's shadow
    ///   cascades redrew the whole casino every frame).
    /// Not here: the tables' game cards (table.gd panel: no Unity table has one yet; blackjack's is empty) and the buzz
    /// row (the bar, CAS-38).
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>The night's High Rollers rows (casino/chips.gd; CAS-06's bank keeps them, settle's board_stack).</summary>
        public NightBoard Night = new NightBoard();
        /// <summary>Client: the board's text now (the server's last CasinoBoardMsg).</summary>
        public string BoardText = "";
        public int BoardSends;
        public GameObject? BoardLabel;
        double _boardT;
        string _boardSent = "";
        /// <summary>Client: the wallet card's casino half (ClientUi reads them).</summary>
        public bool HudInside;
        public long HudChips = -1;
        /// <summary>Client: drunk vision (P4-CAS-25), fed my buzz (0..100) and the nap: the bar sets them (CAS-38).</summary>
        public readonly Vision Vision = new Vision();
        public double MyBuzz;
        public bool MyAsleep;
        bool _visionOn;
        /// <summary>Client: the indoor look is on (labs).</summary>
        public bool EnvOn;
        readonly List<Light> _suns = new List<Light>();
        Color _ambient;
        UnityEngine.Rendering.AmbientMode _ambientMode;

        // ------------------------------------------------------------------ the board

        /// <summary>casino.gd:153-157: the board's label on the wall (client: pixel 0.0075, no outline, one-sided).</summary>
        void BuildBoard()
        {
            if (!Game.Roster.Dedicated)
            {
                BoardLabel = Bld.LabelText(Root, "", L.At(CasinoRoom.HighRollers + new Vec3(0, 1.9f, 0.1f)), 30, new Rgba(0.93f, 0.78f, 0.50f), false, 0.0075, 0, null, 0.0, false)?.gameObject;
                ShowBoard(BoardText != "" ? BoardText : "HIGH ROLLERS");
            }
        }

        /// <summary>casino.gd:1113-1124 _tick_board (server).</summary>
        void TickBoard(double dt)
        {
            if (BoardDirty)
            {
                BoardDirty = false;
                _boardT = 0.0;
            }
            _boardT -= dt;
            if (_boardT > 0.0)
                return;
            _boardT = 3.0;
            string txt = ChipsRules.BoardText(Night);
            if (Hot != "")
                txt = "JUST NOW\n" + Hot + "\n\n" + txt;
            if (txt != _boardSent)
            {
                _boardSent = txt;
                BoardSends++;
                ToLoaded(new CasinoBoardMsg { Text = txt }, Delivery.Reliable);
            }
        }

        /// <summary>A joiner (or a client that just built the casino) gets the board (casino.gd:1133).</summary>
        void SendBoard(int pid)
        {
            if (_boardSent != "")
                ToPeer(pid, new CasinoBoardMsg { Text = _boardSent }, Delivery.Reliable);
        }

        /// <summary>casino.gd:1127-1130 _c_board.</summary>
        public void OnBoard(CasinoBoardMsg m)
        {
            BoardText = m.Text;
            ShowBoard(m.Text);
        }

        /// <summary>The text on the slate, as big as fits inside the frame.</summary>
        void ShowBoard(string text)
        {
            if (!(SmuckoDome.Game.World.WorldText.Of(BoardLabel) is SmuckoDome.Game.World.WorldText wt))
                return;
            wt.Text = text;
            wt.Size = Bld.FitFont(text, new System.Numerics.Vector2(CasinoRoom.BoardW - 0.3f, CasinoRoom.BoardH - 0.25f), 0.0075, 14, 34);
        }

        // ------------------------------------------------------------------ the Tab card

        /// <summary>casino.gd:1716-1719 tab_card: the rules of the table here (null: the viewer isn't down here).</summary>
        public TabCardData? TabCard()
        {
            var at = ViewerPos();
            if (at == null || !CasinoRoom.InCasino(at.Value))
                return null;
            string here = TableHere();
            Tables.TryGetValue(here, out var own);
            if (own?.OwnCard() is TabCardData mine)
                return mine;
            var hc = Help.Card(here);
            return new TabCardData { Id = hc.Id, Title = hc.Title, Goal = hc.Goal, How = own?.HowTo ?? hc.How, Tip = hc.Tip, Team = hc.Team };
        }

        /// <summary>casino.gd:1722-1740 table_here.</summary>
        public string TableHere()
        {
            if (CamBy != "")
                return CamBy;
            if (Btn.At != null)
                return Btn.At.Value.Tid;
            if (Me.SeatTid != "")
                return Me.SeatTid;
            var pos = ViewerPos();
            if (pos == null)
                return "";
            string best = "";
            double bd = 4.5;
            foreach (var tid in Tables.Keys())
            {
                double d = TableDist(tid, pos.Value);
                if (d < bd)
                {
                    bd = d;
                    best = tid;
                }
            }
            return best;
        }

        /// <summary>casino.gd:1696-1712 _table_dist: from a table's nearest button (the stage has none: CAS-38).</summary>
        double TableDist(string tid, Vec3 pos)
        {
            double d = double.PositiveInfinity;
            foreach (var k in Btn.All.Keys())
                if (Btn.All[k].Tid == tid)
                {
                    var bp = Btn.PosOf(k);
                    if (float.IsFinite(bp.X))
                        d = Math.Min(d, Vec3.Distance(pos, bp));
                }
            return d;
        }

        /// <summary>casino.gd:1744-1752 _viewer_pos: my body (or the one my camera watches).</summary>
        Vec3? ViewerPos()
        {
            int pid = Area.Viewer();
            return PlayerOf(pid)?.Position;
        }

        // ------------------------------------------------------------------ the prompt line

        /// <summary>casino.gd:1207-1228 prompt (client): "=" + text = only this.</summary>
        public string Prompt(IPlayer p)
        {
            if (!CasinoRoom.InCasino(p.Position))
                return "";
            string sp = SeatPrompt(p);
            if (sp != "")
                return sp;
            if (Btn.Hover != "")
                return "=";   // (aiming at a machine button: its own crosshair label says what it does)
            var outs = new List<string>();
            bool eq = false;
            foreach (var t in Tables.Values())
            {
                string s = t.Prompt(p);
                if (s.StartsWith("=", StringComparison.Ordinal))
                {
                    eq = true;
                    s = s.Substring(1);
                }
                if (s != "")
                    outs.Add(s);
            }
            string txt = string.Join("    ", outs);
            return eq ? "=" + txt : txt;
        }

        /// <summary>casino.gd:1232-1240 seat_prompt: while seated, the table's own prompt.</summary>
        string SeatPrompt(IPlayer p)
        {
            if (Me.SeatTid == "" || !Tables.TryGetValue(Me.SeatTid, out var t))
                return "";
            string txt = t.SeatPrompt(p);
            if (txt == "-")
                return "=";
            return "=" + (txt != "" ? txt : "{use} stand up");
        }

        // ------------------------------------------------------------------ the client's frame: HUD, lighting

        /// <summary>casino.gd _process (the HUD half): the wallet card's casino rows and the indoor look.</summary>
        public void HudTick(bool inside, double dt)
        {
            HudInside = inside;
            HudChips = Me.Chips;
            SetEnv(inside);
            LoungeEnv(inside, dt);
            Smooth(inside && !InLounge);
            // (through the doorway in half a second, not at a step)
            InLoungeEar = Mathf.MoveTowards(InLoungeEar, InLounge ? 1f : 0f, (float)dt / 0.5f);
            if (inside)
                SmuckoDome.Game.Audio.AudioSystem.KeepWalls(_through ??= p => CasinoRoom.SoundThrough(p, InLoungeEar));
            VisionTick(inside, dt);
        }

        Func<Vec3, float>? _through;
        /// <summary>How far into THE LOUNGE my ears are (0 outside, 1 in).</summary>
        public float InLoungeEar { get; private set; }

        /// <summary>The viewer (me, or whom my camera watches) is in THE LOUNGE (this client; set every frame by HudTick).</summary>
        public bool InLounge { get; private set; }
        /// <summary>The lounge's mood on the casino's (0 out, 1 in: eased over <see cref="LoungeFade"/> s by the doorway).</summary>
        public float LoungeMix { get; private set; }
        public const float LoungeFade = 1.2f;
        /// <summary>THE LOUNGE's ambient: a low blood red (2026-12-20: "darker lighting"; candles and the bottle walls do the rest).</summary>
        public static readonly Color LoungeAmbient = new Color(0.58f, 0.29f, 0.26f);
        public const float LoungeReflect = 0.12f;
        float _reflect = 1f;

        /// <summary>LILITH'S room, this client only: in the lounge the ambient eases to a low red and the exposure to the lounge's
        /// (ArtLook.Place "lounge"); its mirror reflects while I'm in there (PlanarMirror.Active).</summary>
        void LoungeEnv(bool inside, double dt)
        {
            var at = ViewerPos();
            InLounge = inside && at != null && CasinoRoom.InLounge(at.Value);
            if (SmuckoDome.Game.World.ShotCam.PinnedPos is Vector3 pin)
                InLounge = inside && CasinoRoom.InLounge(pin.ToGd());   // (a screenshot's pinned camera: the room it looks from)
            SmuckoDome.Game.World.PlanarMirror.Active = InLounge;
            if (!EnvOn)
            {
                LoungeMix = 0f;
                return;
            }
            float was = LoungeMix;
            LoungeMix = Mathf.MoveTowards(LoungeMix, InLounge ? 1f : 0f, (float)dt / LoungeFade);
            if (LoungeMix == was && was == 0f)
                return;
            if (was == 0f)
                _reflect = RenderSettings.reflectionIntensity;
            RenderSettings.ambientLight = Color.Lerp(CasinoAmbient, LoungeAmbient * (SmuckoDome.Game.World.ArtLook.On ? 1f : 0.7f), LoungeMix);
            // (and almost no sky in its reflections: the polished floor and the counter top took a cold blue sheen from it)
            RenderSettings.reflectionIntensity = Mathf.Lerp(_reflect, LoungeReflect, LoungeMix);
            SmuckoDome.Game.World.ArtLook.Place = LoungeMix > 0.5f ? "lounge" : "casino";
        }

        bool _smooth;

        /// <summary>A grain too fine to see on my camera while I'm on the casino floor: soft lamplight on dark walls falls off in steps of the
        /// screen's 8 bits without it, wide bands of colour.</summary>
        void Smooth(bool on)
        {
            if (on == _smooth || Session.RigImpl?.Cam is not UnityEngine.Camera cam)
                return;
            _smooth = on;
            SmuckoDome.Game.World.CameraGrain.Set(cam, on);
        }

        /// <summary>The casino floor's ambient (SetEnv's).</summary>
        static Color CasinoAmbient => new Color(1.06f, 0.84f, 0.74f) * (SmuckoDome.Game.World.ArtLook.On ? 0.8f : 0.55f);

        /// <summary>vision.gd _process: roll and FOV breathing on my camera while I'm down here; off (0) when I'm not.</summary>
        void VisionTick(bool inside, double dt)
        {
            var rig = Session.RigImpl;
            if (!inside)
            {
                if (_visionOn && rig != null)
                {
                    rig.ExtraRoll = 0f;
                    rig.ExtraFov = 0.0;
                }
                _visionOn = false;
                Vision.Drawn = false;
                return;
            }
            Vision.Step(dt, MyBuzz, MyAsleep);
            _visionOn = true;
            if (rig != null)
            {
                rig.ExtraRoll = (float)Vision.Roll;
                rig.ExtraFov = Vision.Fov;
            }
        }

        /// <summary>casino.gd:1764-1795 _set_env: inside, a darker, warmer ambient and no sun (this machine only).</summary>
        public void SetEnv(bool on)
        {
            if (on == EnvOn)
                return;
            EnvOn = on;
            if (on)
            {
                _ambient = RenderSettings.ambientLight;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                // (look C's ACES + contrast crush a dim flat ambient: a brighter one there, plus its casino exposure)
                RenderSettings.ambientLight = CasinoAmbient;
                SmuckoDome.Game.World.ArtLook.Place = "casino";
                _suns.Clear();
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.enabled)
                    {
                        l.enabled = false;
                        _suns.Add(l);
                    }
            }
            else
            {
                Smooth(false);
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.ambientLight = _ambient;
                LoungeMix = 0f;
                SmuckoDome.Game.World.PlanarMirror.Active = false;
                SmuckoDome.Game.World.ArtLook.Place = "";
                foreach (var l in _suns)
                    if (l != null)
                        l.enabled = true;
                _suns.Clear();
            }
        }
    }
}
