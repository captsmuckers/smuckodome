using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>The yard's vehicles (kart, cart, chair, mower, tub, hottub): the preset, and what only the yard's look different by.
    /// Each asks for a model by name: a lighter copy of the race's kart, or "yard/KIND" (the tub: "yard/bathtub"). An art model of that name (Assets/ThirdParty/Resources/Models) is drawn when
    /// it's installed, else the one <see cref="YardVehicles"/> welds together.</summary>
    public static partial class YardProps
    {
        /// <summary>The four karts' paint, one after the other (the server deals it out; everybody gets it with the kart).</summary>
        static readonly double[][] KartPaint = { new[] { 0.72, 0.08, 0.05 }, new[] { 0.90, 0.52, 0.05 }, new[] { 0.10, 0.42, 0.66 }, new[] { 0.26, 0.50, 0.16 } };
        static int _karts;

        static GdDict<string, object?> Vehicle(string kind)
        {
            var d = new GdDict<string, object?> { ["kind"] = kind };
            if (kind != "kart")
            {
                d["model"] = "yard/" + (kind == "tub" ? "bathtub" : kind);
                return d;
            }
            var c = KartPaint[_karts++ % KartPaint.Length];
            d["color"] = L(c);
            d["model"] = "yard/kart";   // (the race's with fewer triangles; placed as there: KartRaceMode.KartLen, KartYaw)
            d["model_len"] = 1.95;
            d["model_yaw"] = 90.0;
            return d;
        }
    }
}
