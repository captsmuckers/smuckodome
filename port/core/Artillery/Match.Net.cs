using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>game.gd:1066-1100 _send_state's packet (the _c_st rpc: <c>a: PackedFloat32Array, st: Dictionary</c>).</summary>
    public sealed class ArtStatePacket
    {
        public float[] Units = Array.Empty<float>();
        public float[] Shots = Array.Empty<float>();
        public float[] Props = Array.Empty<float>();
        public string Ph = "";
        public double Tl;
        public int Au;
        public Vector2 Aim;
        public Vector2 Ap;
        public double Pw;
        public int Wp;
        public int Fz;
        public double Wind;
        public double Sea;
        public int Rot;
        public int Sdr;
        public bool Sd;
        public int Sh;
        public List<int> Lk = new List<int>();
        public bool Fd;
        public int Pid;
        public int Tn;

        public GdDict<string, object?> St() => throw new NotImplementedException();
    }

    /// <summary>The network side of games/artillery/game.gd (card P4-ART-04).</summary>
    public sealed partial class Match
    {
        public int EvN => _evN;
        public GdDict<int, bool> Idle => _idle;

        public void TakeCtl(int pid, int dir, int b, Vector2 ap) => throw new NotImplementedException();
        public void TakePick(int pid, int w, int fz) => throw new NotImplementedException();
        public List<int> FixList(int pid, IReadOnlyList<int> cids) => throw new NotImplementedException();
        public ArtStatePacket PackState() => throw new NotImplementedException();
        public List<string> ExtraResults(IEnumerable<int> lastWinners, ModeScoring scoring) => throw new NotImplementedException();
        public GdDict<int, int> ResultsRank() => throw new NotImplementedException();
        public string ResultsUnit() => throw new NotImplementedException();
        public string DebugSummary() => throw new NotImplementedException();
    }
}
