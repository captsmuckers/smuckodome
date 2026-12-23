
namespace SmuckoDome.Editor
{
    /// <summary>THE YARD: the garage, the vehicles, the kart track (ThirdPartySetup.Yard.cs calls this).</summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>(package file, the paths to take, its folder in the package, its folder under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] YardGaragePackages =
        {
            ("Office Pack - Free.unitypackage", @"^Assets/nappin/OfficeEssentialsPack/(Models/\(Msh\)OfficeChair|Prefabs/\(Prb\)OfficeChair|Materials/|Textures/)", "Assets/nappin/OfficeEssentialsPack/", "OfficePack"),
        };

        /// <summary>The pieces: <c>yard/&lt;name&gt;</c>, facing +Z.</summary>
        static readonly Prop[] YardGarageProps =
        {
            new Prop { Name = "yard/office_chair", Src = new[] { "OfficePack/Prefabs/(Prb)OfficeChair.prefab" } },
        };

        static void YardGarage()
        {
            MakeProps(YardGarageProps);
        }
    }
}
