using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;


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
            // the race's kart (car/gokart) with a third of its 13,600 triangles: four of them stand in the garage whether anybody drives or not
            new Prop { Name = "yard/kart", Src = new[] { KartingDir + "Models/Kart_Classic/KartClassic_Body.fbx", KartingDir + "Models/Kart_Classic/KartClassic_Wheels.fbx" },
                Yaw = 90f, Prep = g => { KartingKart(g); Lighter(g, "kart", 0.34f); } },
        };

        /// <summary>Each mesh in g becomes a copy with `keep` of its triangles (<see cref="MeshLighter"/>).</summary>
        static void Lighter(GameObject g, string name, float keep)
        {
            Directory.CreateDirectory(GenDir + "yard");
            int was = 0, now = 0;
            var made = new Dictionary<Mesh, Mesh>();
            foreach (var f in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null)
                    continue;
                if (!made.TryGetValue(f.sharedMesh, out var m))
                {
                    var path = GenDir + "yard/" + name + "_light_" + made.Count + ".asset";
                    AssetDatabase.DeleteAsset(path);
                    made[f.sharedMesh] = m = MeshLighter.Make(f.sharedMesh, keep, f.sharedMesh.name + " light");
                    AssetDatabase.CreateAsset(m, path);
                }
                was += (int)Count(f.sharedMesh);
                now += (int)Count(m);
                f.sharedMesh = m;
            }
            Debug.Log("ThirdPartySetup: " + name + ": " + was + " triangles, now " + now);
            static uint Count(Mesh m)
            {
                uint n = 0;
                for (int i = 0; i < m.subMeshCount; i++)
                    n += m.GetIndexCount(i) / 3;
                return n;
            }
        }

        static void YardGarage()
        {
            MakeProps(YardGarageProps);
        }
    }
}
