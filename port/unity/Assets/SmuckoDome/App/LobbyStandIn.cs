using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// TODO-L2 (PHASE2 step 8, the yard + vote): a stand-in for "lobby" so the builds and tools/unity_smoke.sh have
    /// somewhere to put people. A flat 80 x 80 m yard (top at y = 0, the project default material like a Godot
    /// StaticBody), players spawned in the base ModeBase grid around the origin, bots wander (bots.gd:144-146). No
    /// timer: it never ends (IsOver false), like the yard.
    /// </summary>
    public sealed class LobbyStandIn : ModeBase
    {
        public const float Half = 40f;

        public override void Configure() => Title = "THE YARD";

        public override void BuildStatic()
        {
            var go = new GameObject("yard_ground");
            go.transform.SetParent(transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(Half * 2f, 0.5f, Half * 2f);
            go.transform.position = GdSpace.ToUnity(new Vec3(0, -0.25f, 0));
            if (!Application.isBatchMode)
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Plane);   // (10 x 10 m)
                Object.Destroy(vis.GetComponent<Collider>());
                vis.name = "yard_grass";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = new Vector3(0, 0.25f, 0);
                vis.transform.localScale = new Vector3(Half * 0.2f, 1f, Half * 0.2f);
            }
        }

        public override bool IsOver() => false;

        public override InputFrame? BotInput(int pid, double t) => BotRules.Wander(pid, t);
    }
}
