using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// game.gd:2725-2814 the client's receiving end (card P4-SEN-17 messages): the state (_c_st), captions, sounds (counted
    /// per event, as game.gd's snd_n: the labs check them), fx (counted per kind), the flattened buildings on a client,
    /// and prompt_for (Core's PromptFor on the state). The view that draws them is SEN-21..23.
    /// </summary>
    public sealed partial class SentaiMode
    {
        public SentaiStateMsg? Cl;
        public readonly GdDict<string, int> SndN = new GdDict<string, int>();
        public readonly GdDict<string, int> FxN = new GdDict<string, int>();
        public readonly List<string> Caps = new List<string>();
        public int StatesGot;
        readonly HashSet<int> _clFlatSet = new HashSet<int>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.Sentai;
            n.Register<SentaiStMsg>((ushort)(b + 1));
            n.Register<SentaiCapMsg>((ushort)(b + 2));
            n.Register<SentaiSndMsg>((ushort)(b + 3));
            n.Register<SentaiFxMsg>((ushort)(b + 4));
            n.Register<SentaiFlatMsg>((ushort)(b + 5));
            n.Register<SentaiLabRepMsg>((ushort)(b + 6));
            _subs.Add(n.OnClient<SentaiStMsg>(OnClientMsg));
            _subs.Add(n.OnClient<SentaiCapMsg>(OnClientMsg));
            _subs.Add(n.OnClient<SentaiSndMsg>(OnClientMsg));
            _subs.Add(n.OnClient<SentaiFxMsg>(OnClientMsg));
            _subs.Add(n.OnClient<SentaiFlatMsg>(OnClientMsg));
            _subs.Add(n.OnServer<SentaiLabRepMsg>((pid, m) => OnLabReport(pid, m)));
        }

        void OnClientMsg(INetMessage m)
        {
            switch (m)
            {
                case SentaiStMsg st:
                    Cl = st.M;
                    S.Cl = st.M;
                    StatesGot++;
                    break;
                case SentaiCapMsg c:
                    Caps.Add(c.Text);
                    ViewCaption(c);
                    if (c.Vo == "st_defeat" || c.Vo == "st_alarm")
                        Play(c.Vo);
                    else
                    {
                        Play("st_telop");
                        if (c.Vo != "") Play(c.Vo);
                    }
                    break;
                case SentaiSndMsg s:
                    SndN[s.Ev] = SndN.Get(s.Ev, 0) + 1;
                    if (s.Ui)
                        SmuckoDome.Game.Audio.AudioSystem.Ui(s.Ev, s.Size);
                    else
                        SmuckoDome.Game.Audio.AudioSystem.At(s.Ev, s.At, s.Size, s.Pitch);
                    break;
                case SentaiFxMsg f:
                    FxN[f.Kind] = FxN.Get(f.Kind, 0) + 1;
                    ViewFx(f);
                    break;
                case SentaiFlatMsg fl:
                    if (Game.IsServer)
                        break;
                    var want = new HashSet<int>(fl.Ids);
                    for (int i = 0; i < City.Count; i++)
                    {
                        bool f2 = want.Contains(i);
                        if (f2 != _clFlatSet.Contains(i))
                            ShowBuilding(i, !f2, true);
                    }
                    _clFlatSet.Clear();
                    foreach (int i in want) _clFlatSet.Add(i);
                    ClFlat.Clear();
                    ClFlat.AddRange(want);
                    break;
            }
        }

        /// <summary>game.gd _play: counted (the labs read the counts), then the sound bank (TODO-L2).</summary>
        void Play(string ev) => CountSound(ev);   // (game.gd _play with at == null: 2D)

        public override string PromptFor(IPlayer p) => SR.PromptFor(Cl, p.PeerId);

        // (the view: SEN-21..23)
        partial void ViewCaptionImpl(SentaiCapMsg c);
        partial void ViewFxImpl(SentaiFxMsg f);
        void ViewCaption(SentaiCapMsg c) => ViewCaptionImpl(c);
        void ViewFx(SentaiFxMsg f) => ViewFxImpl(f);
    }
}
