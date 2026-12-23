using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>THE YARD: the ground, the edge, the house, trees and lamps (ThirdPartySetup.Yard.cs calls this).</summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>(package file, the paths to take, its folder in the package, its folder under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] YardLotPackages = Array.Empty<(string, string, string, string)>();

        static Prop AtDusk(string name, string src) => new Prop { Name = "yard/" + name, Src = new[] { Idyl + src + ".prefab" }, Prep = Dusk };

        /// <summary>The pieces: <c>yard/&lt;name&gt;</c>, facing +Z.</summary>
        static readonly Prop[] YardLotProps =
        {
            AtDusk("tree_a", "BroadleafTree_01_Green"), AtDusk("tree_b", "BroadleafTree_02_Green"), AtDusk("tree_c", "BroadleafTree_04_Green"), AtDusk("tree_d", "BroadleafTree_05_Green"),
            AtDusk("bush_a", "Bush_01_01"), AtDusk("bush_b", "Bush_02_01"), AtDusk("weeds_a", "Grass_01"), AtDusk("weeds_b", "Grass_03"), AtDusk("weeds_c", "Plant_03"),
        };

        /// <summary>Idyllic's leaves carry their own bright colours whatever the light is: copies for the evening, dusty and dark.</summary>
        static void Dusk(GameObject g)
        {
            Directory.CreateDirectory(GenDir + "yard");
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null)
                        continue;
                    var path = GenDir + "yard/" + ms[i].name + "_dusk.mat";
                    AssetDatabase.DeleteAsset(path);
                    var m = new Material(ms[i]) { name = ms[i].name + "_dusk" };
                    foreach (var c in new[] { "_TopColor", "_BottomColor", "_Top_Color", "_Bottom_Color" })
                        if (m.HasProperty(c))
                        {
                            var k = m.GetColor(c);
                            float v = k.grayscale;
                            m.SetColor(c, Color.Lerp(new Color(v, v, v, k.a), k, 0.6f) * new Color(0.3f, 0.36f, 0.42f, 1f));
                        }
                    AssetDatabase.CreateAsset(m, path);
                    ms[i] = m;
                }
                r.sharedMaterials = ms;
            }
        }

        static void YardLot()
        {
            MakeProps(YardLotProps);
        }
    }
}
