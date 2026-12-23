using SmuckoDome.Core.Gd;

namespace SmuckoDome.App.Yard
{
    /// <summary>The yard's vehicles (kart, cart, chair, mower, tub, hottub): the preset, and what only the yard's look different by.</summary>
    public static partial class YardProps
    {
        static GdDict<string, object?> Vehicle(string kind) => new GdDict<string, object?> { ["kind"] = kind };
    }
}
