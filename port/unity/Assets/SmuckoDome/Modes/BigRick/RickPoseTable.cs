using System.Collections.Generic;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>One pose (rick.gd:31-54 POSES: clip, speed, bend, drop, pitch, mouth, hold, swell, cheeks) plus where the
    /// mouth / head / hand / lap sit in it (Rick's frame: root at the origin, yaw 0, forward +Z, metres).</summary>
    public sealed class RickPose
    {
        public readonly string Name, Clip;
        public readonly double Speed, Bend, Drop, Pitch, MouthOpen, Hold, Swell, Cheeks;
        public readonly Vec3 Mouth, Head, Hand, Lap;

        public RickPose(string name, string clip, double speed, double bend, double drop, double pitch, double mouthOpen, double hold,
            double swell, double cheeks, Vec3 mouth, Vec3 head, Vec3 hand, Vec3 lap)
        {
            Name = name; Clip = clip; Speed = speed; Bend = bend; Drop = drop; Pitch = pitch; MouthOpen = mouthOpen; Hold = hold;
            Swell = swell; Cheeks = cheeks; Mouth = mouth; Head = head; Hand = hand; Lap = lap;
        }
    }

    /// <summary>
    /// GENERATED from big_rick_poses.json (recorded from games/big_rick/rick.gd with its Kenney skeleton, card P4-BR-15):
    /// each pose's offsets are the mean over 4 s after 2.5 s in the pose (from a settled idle) at dt 1/60, the same
    /// procedure as the boss_mouth_reach lab. The JSON also has the 2.5 s "settled" sample and min / max; Core's copy comes
    /// with BR-01 / BR-02.
    /// </summary>
    public static class RickPoseTable
    {
        public static readonly string[] PoseNames = { "idle", "walk", "swat_tell", "swat", "burp_tell", "burp", "laugh", "stomp_tell", "stomp", "grab_tell", "lift", "chew", "spit", "tipped", "chug", "flop_tell", "flop_lie", "run", "cannon_air", "pool_sit", "finale", "out", "party" };

        public static readonly Dictionary<string, RickPose> Poses = new Dictionary<string, RickPose>
        {
            ["idle"] = new RickPose("idle", "crouch", 0.8, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0122f, 3.3601f, 3.4644f), new Vec3(-0.0057f, 4.4875f, 3.4777f), new Vec3(-2.0327f, 2.4543f, 1.359f), new Vec3(0.0007f, 0.0f, 1.5387f)),
            ["walk"] = new RickPose("walk", "crouch-walk", 0.6, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0011f, 3.6738f, 3.2685f), new Vec3(-0.0017f, 4.8012f, 3.2818f), new Vec3(-2.1232f, 2.8637f, 1.4557f), new Vec3(0.0005f, 0.0f, 1.4066f)),
            ["swat_tell"] = new RickPose("swat_tell", "attack-swing", 1.0, 4.0, 0.0, 0.0, 0.0, 0.35, 0.0, 0.0,
                new Vec3(-0.1961f, 6.4325f, 2.0161f), new Vec3(-0.2289f, 7.0908f, 0.7816f), new Vec3(-3.0483f, 6.0823f, 2.5127f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["swat"] = new RickPose("swat", "attack-swing", 1.3, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.3149f, 6.2382f, 2.6156f), new Vec3(-0.3428f, 6.9818f, 1.4723f), new Vec3(-2.1913f, 2.5362f, 0.1743f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["burp_tell"] = new RickPose("burp_tell", "idle", 0.5, -8.0, 0.0, 0.0, 0.2, -1.0, 1.0, 0.0,
                new Vec3(-0.0189f, 6.5435f, 2.0795f), new Vec3(-0.0123f, 7.0742f, 0.7373f), new Vec3(-2.1347f, 2.5898f, 1.0226f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["burp"] = new RickPose("burp", "idle", 1.0, 6.0, 0.0, 0.0, 0.45, -1.0, 0.0, 0.0,
                new Vec3(-0.0632f, 6.1501f, 2.8313f), new Vec3(-0.0696f, 6.9004f, 1.6961f), new Vec3(-2.0873f, 2.4768f, 0.5176f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["laugh"] = new RickPose("laugh", "emote-yes", 1.0, 70.0, 0.0, 0.0, 1.0, -1.0, 0.0, 0.0,
                new Vec3(0.2441f, 3.5829f, 4.0558f), new Vec3(0.1177f, 4.6395f, 4.5597f), new Vec3(-1.8547f, 2.1106f, 1.553f), new Vec3(0.1077f, 0.0f, 2.6304f)),
            ["stomp_tell"] = new RickPose("stomp_tell", "attack-kick-right", 1.0, 0.0, 0.0, 0.0, 0.0, 0.55, 0.0, 0.0,
                new Vec3(0.5458f, 6.2522f, 2.3254f), new Vec3(0.5452f, 6.9089f, 1.0894f), new Vec3(-1.8616f, 3.5667f, 1.93f), new Vec3(0.0008f, 0.0f, 4.4114f)),
            ["stomp"] = new RickPose("stomp", "attack-kick-right", 1.4, 0.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.1279f, 6.2318f, 4.1444f), new Vec3(-0.1282f, 6.9196f, 2.9386f), new Vec3(-2.3036f, 4.1917f, 3.7168f), new Vec3(0.0008f, 0.0f, 3.9233f)),
            ["grab_tell"] = new RickPose("grab_tell", "pick-up", 1.0, 10.0, 0.0, 0.0, 0.3, 1.1, 0.0, 0.0,
                new Vec3(0.5513f, 2.6726f, 2.3368f), new Vec3(0.5499f, 3.7877f, 2.5563f), new Vec3(-1.6322f, 0.1529f, 0.0866f), new Vec3(0.0863f, 0.0f, 0.9691f)),
            ["lift"] = new RickPose("lift", "interact-right", 0.25, 60.0, 0.0, 0.0, 0.6, 0.85, 0.0, 0.0,
                new Vec3(0.1377f, 3.8795f, 4.2704f), new Vec3(0.0986f, 4.9797f, 4.5951f), new Vec3(-1.4619f, 2.0572f, 3.9632f), new Vec3(0.1077f, 0.0f, 2.7946f)),
            ["chew"] = new RickPose("chew", "crouch", 1.0, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 1.0,
                new Vec3(-0.0118f, 3.3596f, 3.464f), new Vec3(-0.0054f, 4.487f, 3.4773f), new Vec3(-2.0328f, 2.4533f, 1.3569f), new Vec3(0.0007f, 0.0f, 1.5387f)),
            ["spit"] = new RickPose("spit", "attack-melee-right", 1.0, 20.0, 0.0, 0.0, 0.7, -1.0, 0.0, 0.0,
                new Vec3(-0.211f, 5.5522f, 3.2986f), new Vec3(-0.2442f, 6.5021f, 2.4798f), new Vec3(-2.2865f, 3.6981f, 1.9388f), new Vec3(0.0008f, 0.0f, 2.2801f)),
            ["tipped"] = new RickPose("tipped", "sit", 1.0, 40.0, 2.2, 0.0, 1.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0012f, 2.6985f, 2.8814f), new Vec3(-0.0021f, 3.8097f, 2.6298f), new Vec3(-1.188f, 0.0399f, 1.8625f), new Vec3(0.0f, 0.0f, 2.7241f)),
            ["chug"] = new RickPose("chug", "holding-both", 1.0, 50.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0,
                new Vec3(-0.1629f, 4.3758f, 4.1098f), new Vec3(-0.2281f, 5.4984f, 3.9933f), new Vec3(-1.6507f, 2.9004f, 4.5402f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["flop_tell"] = new RickPose("flop_tell", "fall", 1.0, 28.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0,
                new Vec3(-0.1217f, 5.3341f, 3.6955f), new Vec3(-0.1544f, 6.344f, 3.021f), new Vec3(-3.5243f, 7.0965f, 2.556f), new Vec3(0.0007f, 0.0f, 2.5651f)),
            ["flop_lie"] = new RickPose("flop_lie", "fall", 0.4, 0.0, -0.4, 80.0, 1.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0428f, -0.9884f, 6.6755f), new Vec3(-0.0451f, 0.3409f, 7.1113f), new Vec3(-3.4157f, 1.3161f, 7.5089f), new Vec3(0.0007f, 0.0f, 4.9523f)),
            ["run"] = new RickPose("run", "sprint", 0.8, 14.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0287f, 5.9861f, 3.3274f), new Vec3(-0.03f, 6.7316f, 2.1859f), new Vec3(-2.2198f, 2.9005f, 1.2096f), new Vec3(0.0f, 0.0f, 2.3084f)),
            ["cannon_air"] = new RickPose("cannon_air", "jump", 0.6, 0.0, 0.0, 0.0, 0.5, -1.0, 0.0, 0.0,
                new Vec3(0.015f, 5.7994f, 1.9432f), new Vec3(-0.0048f, 6.6926f, 1.0154f), new Vec3(-4.381f, 3.4232f, -1.3093f), new Vec3(0.0255f, 0.0f, 1.8301f)),
            ["pool_sit"] = new RickPose("pool_sit", "sit", 1.0, 25.0, 1.6, 0.0, 1.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0014f, 3.8397f, 2.4621f), new Vec3(-0.0022f, 4.8649f, 1.8306f), new Vec3(-1.1881f, 1.0764f, 2.4073f), new Vec3(0.0f, 0.0f, 2.7241f)),
            ["finale"] = new RickPose("finale", "sit", 0.6, 22.0, 2.2, 0.0, 0.45, -1.0, 0.0, 0.0,
                new Vec3(-0.0016f, 3.3373f, 2.3585f), new Vec3(-0.0024f, 4.3373f, 1.6575f), new Vec3(-1.1882f, 0.5763f, 2.5006f), new Vec3(0.0f, 0.0f, 2.7248f)),
            ["out"] = new RickPose("out", "die", 0.4, 0.0, 0.0, 0.0, 0.2, -1.0, 0.0, 0.0,
                new Vec3(-0.0445f, 2.0811f, -8.5501f), new Vec3(-0.0452f, 1.35f, -9.7078f), new Vec3(-4.9563f, 0.2447f, -8.058f), new Vec3(0.0007f, 0.0f, -1.8608f)),
            ["party"] = new RickPose("party", "walk", 0.7, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0,
                new Vec3(-0.0127f, 6.2134f, 2.6372f), new Vec3(-0.0153f, 6.9067f, 1.4373f), new Vec3(-2.2443f, 2.5222f, 0.3371f), new Vec3(0.0003f, 0.0f, 2.5736f)),
        };

        /// <summary>POSES.get(n, POSES["idle"]).</summary>
        public static RickPose Get(string n) => Poses.TryGetValue(n, out var p) ? p : Poses["idle"];
    }
}
