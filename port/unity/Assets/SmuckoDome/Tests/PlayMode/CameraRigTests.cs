using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The rig's camera is Camera.main, so a billboard (Build.label / Build.hint: Godot's BILLBOARD_ENABLED) turns to it
    /// every frame and is never read from behind (the mirrored "BACK ALLEY 500" in the kart shots: Camera.main was null
    /// and billboards kept their unrotated facing).
    /// </summary>
    public class CameraRigTests
    {
        [UnityTest]
        public IEnumerator BillboardsFaceTheRigCamera()
        {
            var rig = CameraRig.Create(null!, null);
            var holder = new GameObject("billboard_holder");
            try
            {
                Assert.AreSame(rig.Cam, Camera.main, "the rig's camera is the main camera");
                // the camera looks along Unity +Z from behind the text's readable side (its unrotated facing is the other way)
                rig.Cam.transform.SetPositionAndRotation(new Vector3(0, 1, 10), Quaternion.Euler(0, 180, 0));
                var w = WorldText.Make(holder.transform, "BACK ALLEY 500", new Vector3(0, 1, 0), 30, Color.yellow, true);
                yield return null;
                yield return null;
                Assert.Less(Quaternion.Angle(w.transform.rotation, rig.Cam.transform.rotation), 0.01f, "turned to the camera");
            }
            finally
            {
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(rig.gameObject);
            }
        }
    }
}
