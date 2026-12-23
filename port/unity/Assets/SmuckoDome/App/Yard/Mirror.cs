using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using B = SmuckoDome.Game.World.Build;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// P4-YARD-17, the yard's mirror booth (lobby.gd:122-127 WARDROBE, hud.gd:459-530 the picker). Owner rule (PHASE4 6.1):
    /// the floor pad and its "press Use to change your look" hint go. Instead the booth's mirror is a world button:
    /// aim at it and LEFT CLICK to open THE MIRROR (the shop panel) on your own screen. While it's open the camera is the booth's close-up (from the open side, looking a little to the right of
    /// you so you stand clear of the panel). Nothing happens on the server: the shop's requests (look, buy, wear) are
    /// checked there one by one.
    /// </summary>
    public sealed class Mirror : IButtonHandler
    {
        /// <summary>lobby.gd:191 WARDROBE.</summary>
        public static readonly Vec3 Wardrobe = new Vec3(-5.5f, 0, 3.5f);
        public const string Id = "mirror";
        static readonly Rgba Frame = new Rgba(0.65f, 0.4f, 0.85f);

        readonly IWorldButtons _b;
        public Mirror(IWorldButtons b) { _b = b; }

        /// <summary>The booth (every peer): its wall and the coat rack's post collide; YardBoards.Booth draws a dressing room over them,
        /// with two real mirrors, whose glasses are the buttons.</summary>
        public void Build(Transform parent)
        {
            var wall = B.Box(parent, new Vec3(5.2f, 2.2f, 0.12f), Wardrobe + new Vec3(0, 1.1f, -1.66f), Frame);   // the booth's back wall
            var rack = B.Box(parent, new Vec3(0.08f, 2.0f, 0.08f), Wardrobe + new Vec3(-2.3f, 1.0f, -1.3f), new Rgba(0.45f, 0.32f, 0.2f));   // coat rack
            if (B.Draws)
                YardBoards.Booth(parent, wall, rack, Wardrobe, new[] { Wardrobe + new Vec3(-1f, 1.35f, 0), Wardrobe + new Vec3(1f, 1.35f, 0) }, 0.9f, 1.5f);
            foreach (float mx in new[] { -1f, 1f })
                _b.Add(this, mx < 0 ? "left" : "right", parent, WorldButtonPose.Face(Wardrobe + new Vec3(mx, 1.35f, -1.55f), Vec3.UnitZ, Vec3.UnitY),
                    new ButtonOptions { Label = "THE MIRROR (change your look, the shop)", Visual = false, Rim = true, Size = new Vec3(0.9f, 0.05f, 1.5f) });
        }

        /// <summary>hud.gd:518-527: the close-up while the mirror is open (Godot space -&gt; Unity space for the rig).</summary>
        /// <summary>hud.gd:525-527: while the mirror is open your character turns to face the close-up camera (on your
        /// screen only): Godot's visual yaw atan2(-d.x, -d.z) of d = camera - chest, as a Unity world rotation.</summary>
        public static Quaternion FaceCamera(Vec3 chest)
        {
            var cam = new Vec3(chest.X, chest.Y + 0.9f, Wardrobe.Z + 4.6f);
            var d = cam - chest;
            float yaw = Mathf.Atan2(-d.X, -d.Z);
            return Quaternion.Euler(0, -yaw * Mathf.Rad2Deg, 0);   // (Godot -> Unity: z flips, a yaw turns the other way)
        }

        public static (Vector3 Pos, Quaternion Rot) CloseUp(Vec3 chest)
        {
            var camPos = new Vec3(chest.X, chest.Y + 0.9f, Wardrobe.Z + 4.6f);
            var look = chest + new Vec3(1.35f, 0.25f, 0);
            var p = camPos.ToUnity();
            var fwd = (look.ToUnity() - p).normalized;
            return (p, Quaternion.LookRotation(fwd, Vector3.up));
        }

        // ------------------------------------------------------------------ handler: nothing on the server

        string IButtonHandler.HandlerId => Id;
        public void OnButton(int pid, string bid) { }
        public bool ButtonEnabled(int pid, string bid) => true;
        public void ButtonRefused(int pid, string bid, string why) { }
        public void OnHold(int pid, string bid, double dt) { }
        public bool ButtonLit(string bid) => true;
        public string ButtonLabel(string bid) => "";
        public string ButtonChip(string bid, bool lit) => "";
        public LedText? LedTextFor(string lid) => null;
    }
}
