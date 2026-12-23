using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>The yard's vehicles (kart, cart, chair, mower, tub, hottub): the preset, and what only the yard's look different by.
    /// Each asks for a model by name: the race's kart, or "yard/KIND" (the tub: "yard/bathtub"). An art model of that name (Assets/ThirdParty/Resources/Models) is drawn when
    /// it's installed, else the one <see cref="YardVehicles"/> welds together.</summary>
    public static partial class YardProps
    {
        /// <summary>The four karts' paint, one after the other (the server deals it out; everybody gets it with the kart).</summary>
        static readonly double[][] KartPaint = { new[] { 0.55, 0.09, 0.05 }, new[] { 0.78, 0.46, 0.05 }, new[] { 0.06, 0.24, 0.36 }, new[] { 0.16, 0.30, 0.13 } };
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
            d["model"] = "car/gokart";   // (the race's: KartRaceMode.KartModel, KartLen, KartYaw)
            d["model_len"] = 1.95;
            d["model_yaw"] = 90.0;
            return d;
        }
    }
}
