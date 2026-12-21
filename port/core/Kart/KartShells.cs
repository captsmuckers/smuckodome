using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>Something hollow the main road goes through that isn't a room (port-only: the park's redwood, cave and bridge, the
    /// city's parked trains): from S0 to S1 metres round the lap, its inside walls HalfW either side of the centre line, High m
    /// of clear height over the road. Data only, for the view and the tests: nothing here is solid in Core.</summary>
    public sealed class KartShell
    {
        public string Id = "";
        public double S0, S1, HalfW = 8.0, High = 10.0;
    }

    /// <summary>A person or an animal the course wants (port-only): a name for the view to hang a model on, stand-in or real.
    /// Size is along, high, across (m). Hazard: the <see cref="KartHazard.Id"/> it is, "" = only scenery.</summary>
    public sealed class KartSlot
    {
        public readonly string Id, Hazard, Moves;
        public readonly Vector3 Size;
        /// <summary>How many at once.</summary>
        public readonly int Count;
        public KartSlot(string id, string hazard, int count, double along, double high, double across, string moves)
        {
            Id = id;
            Hazard = hazard;
            Count = count;
            Size = new Vector3((float)along, (float)high, (float)across);
            Moves = moves;
        }
    }

    public partial class KartTrack
    {
        public List<KartShell> Shells = new List<KartShell>();
        public List<KartSlot> Slots = new List<KartSlot>();

        /// <summary>A shell's inside walls, left and right of the road (with the road's bends).</summary>
        public (List<Vector2> Left, List<Vector2> Right) ShellWalls(KartShell sh) => (Offset(sh.S0, sh.S1, -sh.HalfW), Offset(sh.S0, sh.S1, sh.HalfW));

        /// <summary>How far round the lap t of the way along segment i is, before <see cref="Cum"/> is made (for Define).</summary>
        protected double LapAt(int i, double t)
        {
            double s = 0.0;
            for (int k = 0; k < i; k++)
                s += Wp[k].DistanceTo(Wp[(k + 1) % Wp.Count]);
            return s + Wp[i].DistanceTo(Wp[(i + 1) % Wp.Count]) * t;
        }
    }
}
