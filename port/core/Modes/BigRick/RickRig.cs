using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>One pose's sockets in Rick's frame (root at the origin, yaw 0, forward +Z, metres).</summary>
    public sealed record RickSockets(Vector3 Mouth, Vector3 Head, Vector3 Hand, Vector3 Lap);

    /// <summary>
    /// Rick's body as the server rules read it (rick.gd mouth_world / head_world / hand_world / lap_world / forward).
    /// Not bones: the pose -&gt; socket table recorded once from the real rig on the PC
    /// (tools/port_export/record_rick_poses.gd -&gt; tools/port_export/big_rick_poses.json). Each socket is the pose's
    /// MEAN offset while the pose is held (game.gd samples mouth_pos() every tick a pose plays, so the time average is
    /// the stand-in; "settled" is one arbitrary phase of the drunk sway, up to 0.2 m off sideways). A socket in the world
    /// = Rick's position + the offset turned by the drawn yaw about +Y. The switch between poses is instant here (the
    /// real rig blends over ~0.3 s). Golden: big_rick/poses (the same fake rick drives every big_rick* golden case).
    /// Unity (BR-15 RickRig.cs) draws the rig from these and is checked against them (mouth y +/- 0.1 m).
    /// </summary>
    public static class RickRig
    {
        /// <summary>The socket table, per pose name (rick.gd POSE_NAMES order).</summary>
        public static readonly GdDict<string, RickSockets> Table = new GdDict<string, RickSockets>
        {
            ["idle"] = new RickSockets(new Vector3(-0.0122f, 3.3601f, 3.4644f), new Vector3(-0.0057f, 4.4875f, 3.4777f), new Vector3(-2.0327f, 2.4543f, 1.359f), new Vector3(0.0007f, 0.0f, 1.5387f)),
            ["walk"] = new RickSockets(new Vector3(-0.0011f, 3.6738f, 3.2685f), new Vector3(-0.0017f, 4.8012f, 3.2818f), new Vector3(-2.1232f, 2.8637f, 1.4557f), new Vector3(0.0005f, 0.0f, 1.4066f)),
            ["swat_tell"] = new RickSockets(new Vector3(-0.1961f, 6.4325f, 2.0161f), new Vector3(-0.2289f, 7.0908f, 0.7816f), new Vector3(-3.0483f, 6.0823f, 2.5127f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["swat"] = new RickSockets(new Vector3(-0.3149f, 6.2382f, 2.6156f), new Vector3(-0.3428f, 6.9818f, 1.4723f), new Vector3(-2.1913f, 2.5362f, 0.1743f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["burp_tell"] = new RickSockets(new Vector3(-0.0189f, 6.5435f, 2.0795f), new Vector3(-0.0123f, 7.0742f, 0.7373f), new Vector3(-2.1347f, 2.5898f, 1.0226f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["burp"] = new RickSockets(new Vector3(-0.0632f, 6.1501f, 2.8313f), new Vector3(-0.0696f, 6.9004f, 1.6961f), new Vector3(-2.0873f, 2.4768f, 0.5176f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["laugh"] = new RickSockets(new Vector3(0.2441f, 3.5829f, 4.0558f), new Vector3(0.1177f, 4.6395f, 4.5597f), new Vector3(-1.8547f, 2.1106f, 1.553f), new Vector3(0.1077f, 0.0f, 2.6304f)),
            ["stomp_tell"] = new RickSockets(new Vector3(0.5458f, 6.2522f, 2.3254f), new Vector3(0.5452f, 6.9089f, 1.0894f), new Vector3(-1.8616f, 3.5667f, 1.93f), new Vector3(0.0008f, 0.0f, 4.4114f)),
            ["stomp"] = new RickSockets(new Vector3(-0.1279f, 6.2318f, 4.1444f), new Vector3(-0.1282f, 6.9196f, 2.9386f), new Vector3(-2.3036f, 4.1917f, 3.7168f), new Vector3(0.0008f, 0.0f, 3.9233f)),
            ["grab_tell"] = new RickSockets(new Vector3(0.5513f, 2.6726f, 2.3368f), new Vector3(0.5499f, 3.7877f, 2.5563f), new Vector3(-1.6322f, 0.1529f, 0.0866f), new Vector3(0.0863f, 0.0f, 0.9691f)),
            ["lift"] = new RickSockets(new Vector3(0.1377f, 3.8795f, 4.2704f), new Vector3(0.0986f, 4.9797f, 4.5951f), new Vector3(-1.4619f, 2.0572f, 3.9632f), new Vector3(0.1077f, 0.0f, 2.7946f)),
            ["chew"] = new RickSockets(new Vector3(-0.0118f, 3.3596f, 3.464f), new Vector3(-0.0054f, 4.487f, 3.4773f), new Vector3(-2.0328f, 2.4533f, 1.3569f), new Vector3(0.0007f, 0.0f, 1.5387f)),
            ["spit"] = new RickSockets(new Vector3(-0.211f, 5.5522f, 3.2986f), new Vector3(-0.2442f, 6.5021f, 2.4798f), new Vector3(-2.2865f, 3.6981f, 1.9388f), new Vector3(0.0008f, 0.0f, 2.2801f)),
            ["tipped"] = new RickSockets(new Vector3(-0.0012f, 2.6985f, 2.8814f), new Vector3(-0.0021f, 3.8097f, 2.6298f), new Vector3(-1.188f, 0.0399f, 1.8625f), new Vector3(0.0f, 0.0f, 2.7241f)),
            ["chug"] = new RickSockets(new Vector3(-0.1629f, 4.3758f, 4.1098f), new Vector3(-0.2281f, 5.4984f, 3.9933f), new Vector3(-1.6507f, 2.9004f, 4.5402f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["flop_tell"] = new RickSockets(new Vector3(-0.1217f, 5.3341f, 3.6955f), new Vector3(-0.1544f, 6.344f, 3.021f), new Vector3(-3.5243f, 7.0965f, 2.556f), new Vector3(0.0007f, 0.0f, 2.5651f)),
            ["flop_lie"] = new RickSockets(new Vector3(-0.0428f, -0.9884f, 6.6755f), new Vector3(-0.0451f, 0.3409f, 7.1113f), new Vector3(-3.4157f, 1.3161f, 7.5089f), new Vector3(0.0007f, 0.0f, 4.9523f)),
            ["run"] = new RickSockets(new Vector3(-0.0287f, 5.9861f, 3.3274f), new Vector3(-0.03f, 6.7316f, 2.1859f), new Vector3(-2.2198f, 2.9005f, 1.2096f), new Vector3(0.0f, 0.0f, 2.3084f)),
            ["cannon_air"] = new RickSockets(new Vector3(0.015f, 5.7994f, 1.9432f), new Vector3(-0.0048f, 6.6926f, 1.0154f), new Vector3(-4.381f, 3.4232f, -1.3093f), new Vector3(0.0255f, 0.0f, 1.8301f)),
            ["pool_sit"] = new RickSockets(new Vector3(-0.0014f, 3.8397f, 2.4621f), new Vector3(-0.0022f, 4.8649f, 1.8306f), new Vector3(-1.1881f, 1.0764f, 2.4073f), new Vector3(0.0f, 0.0f, 2.7241f)),
            ["finale"] = new RickSockets(new Vector3(-0.0016f, 3.3373f, 2.3585f), new Vector3(-0.0024f, 4.3373f, 1.6575f), new Vector3(-1.1882f, 0.5763f, 2.5006f), new Vector3(0.0f, 0.0f, 2.7248f)),
            ["out"] = new RickSockets(new Vector3(-0.0445f, 2.0811f, -8.5501f), new Vector3(-0.0452f, 1.35f, -9.7078f), new Vector3(-4.9563f, 0.2447f, -8.058f), new Vector3(0.0007f, 0.0f, -1.8608f)),
            ["party"] = new RickSockets(new Vector3(-0.0127f, 6.2134f, 2.6372f), new Vector3(-0.0153f, 6.9067f, 1.4373f), new Vector3(-2.2443f, 2.5222f, 0.3371f), new Vector3(0.0003f, 0.0f, 2.5736f)),
        };

        static Vector3 At(Vector3 pos, float yaw, string pose, int which)
        {
            var e = Table.Get(pose, Table["idle"]);
            Vector3 o = which == 0 ? e.Mouth : which == 1 ? e.Head : which == 2 ? e.Hand : e.Lap;
            return pos + o.Rotated(GdVec.Up, yaw);
        }

        /// <summary>rick.gd:281-286 mouth_world.</summary>
        public static Vector3 Mouth(Vector3 pos, float yaw, string pose) => At(pos, yaw, pose, 0);
        /// <summary>rick.gd:288-291 head_world.</summary>
        public static Vector3 Head(Vector3 pos, float yaw, string pose) => At(pos, yaw, pose, 1);
        /// <summary>rick.gd:293-296 hand_world.</summary>
        public static Vector3 Hand(Vector3 pos, float yaw, string pose) => At(pos, yaw, pose, 2);
        /// <summary>rick.gd:298-300 lap_world (the hips on the ground + forward * 2.2: in the table).</summary>
        public static Vector3 Lap(Vector3 pos, float yaw, string pose) => At(pos, yaw, pose, 3);

        /// <summary>rick.gd:303-306 forward: his facing on the ground.</summary>
        public static Vector3 Forward(float yaw)
        {
            Vector3 f = GdVec.Back.Rotated(GdVec.Up, yaw);
            f.Y = 0f;
            return f.LengthGd() > 0.01f ? f.Normalized() : GdVec.Back;
        }

        /// <summary>The sockets of the state's body (position, drawn yaw, drawn pose).</summary>
        public static Vector3 Mouth(RickState s) => Mouth(s.RickPos, s.RigYaw, s.RigPose);
        public static Vector3 Head(RickState s) => Head(s.RickPos, s.RigYaw, s.RigPose);
        public static Vector3 Hand(RickState s) => Hand(s.RickPos, s.RigYaw, s.RigPose);
        public static Vector3 Lap(RickState s) => Lap(s.RickPos, s.RigYaw, s.RigPose);
        public static Vector3 Forward(RickState s) => Forward(s.RigYaw);
    }
}
