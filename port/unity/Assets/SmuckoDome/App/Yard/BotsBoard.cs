using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// P4-YARD-09, the yard's BOTS box (scripts/lobby/bots_board.gd): a control box on a post beside the spawn, its LED
    /// saying BOTS ON / BOTS OFF. The host aims at ON or OFF and left-clicks (world buttons); anyone else is refused with
    /// HOST ONLY on the LED, and sees the caps dark with a "host only" chip. The setting is the server's
    /// (Roster.BotsMode, net.gd set_bots_mode_by), so it holds for every game until the host changes it; the vote's
    /// player ranges and every mode's filler read it.
    /// (Built as its own handler "bots" on the yard; YARD-11's part base can take it over.)
    /// </summary>
    public sealed class BotsBoard : IButtonHandler
    {
        public static readonly Vec3 Spot = new Vec3(-2.5f, 0, 0.8f);   // the post's foot (the signpost is at +2.6, 1.2)
        public const float Yaw = 20f;                                  // turned a little toward the spawn (0, z 4)
        public static readonly Rgba OnCol = new Rgba(0.35f, 0.9f, 0.4f), OffCol = new Rgba(1.0f, 0.4f, 0.3f);
        public const string Id = "bots";
        static readonly Rgba SignWood = new Rgba(0.45f, 0.32f, 0.2f);   // build.gd:550 SIGN_WOOD

        readonly IGame _g;
        readonly IWorldButtons _b;
        double _syncT;

        public BotsBoard(IGame g, IWorldButtons b) { _g = g; _b = b; }

        Roster? Ro => _g.Roster as Roster;
        public bool On => Ro == null || Ro.BotsMode != "off";

        /// <summary>bots_board.gd:20-41 build (every peer).</summary>
        public void Build(Transform parent)
        {
            var root = new GameObject("BotsBox").transform;
            root.SetParent(parent, false);
            root.localPosition = Spot.ToUnity();
            root.localRotation = Quaternion.Euler(0, -Yaw, 0);   // (Godot yaw +20 about +Y; Unity's Z flip mirrors the turn)
            var post = SmuckoDome.Game.World.Build.Box(root, new Vec3(0.12f, 1.0f, 0.12f), new Vec3(0, 0.5f, 0), SignWood);
            var box = SmuckoDome.Game.World.Build.Box(root, new Vec3(0.95f, 0.7f, 0.22f), new Vec3(0, 1.25f, 0), new Rgba(0.22f, 0.24f, 0.28f));
            var lid = SmuckoDome.Game.World.Build.Box(root, new Vec3(0.99f, 0.06f, 0.26f), new Vec3(0, 1.62f, 0), new Rgba(0.95f, 0.75f, 0.2f));   // a yellow lid
            if (SmuckoDome.Game.World.Build.Draws)
                YardBoards.SwitchBox(root, post, box, lid);
            var face = new Vec3(0, 1.25f, 0.111f);
            SmuckoDome.Game.World.Build.LabelText(root, "BOTS", face + new Vec3(0, 0.25f, 0.005f), 11, new Rgba(1, 0.95f, 0.8f), false, doubleSided: false);
            _b.Led(this, "state", root, WorldButtonPose.Face(face + new Vec3(0, 0.08f, 0), Vec3.UnitZ, Vec3.UnitY),
                new LedOptions { Size = new Vec2(0.7f, 0.16f), Text = "BOTS ON", Ink = OnCol });
            _b.Add(this, "on", root, WorldButtonPose.Face(face + new Vec3(-0.2f, -0.17f, 0), Vec3.UnitZ, Vec3.UnitY),
                new ButtonOptions { Label = "BOTS ON (every game fills empty places)", Glyph = "ON", Color = OnCol, Size = new Vec3(0.28f, 0.07f, 0.2f), GlyphH = 0.09, LedId = "state" });
            _b.Add(this, "off", root, WorldButtonPose.Face(face + new Vec3(0.2f, -0.17f, 0), Vec3.UnitZ, Vec3.UnitY),
                new ButtonOptions { Label = "BOTS OFF (people only)", Glyph = "OFF", Color = OffCol, Size = new Vec3(0.28f, 0.07f, 0.2f), GlyphH = 0.09, LedId = "state" });
        }

        /// <summary>:44-45 server_start.</summary>
        public void ServerStart() => Show();

        /// <summary>:48-52 tick: the LED follows the setting, whoever changed it.</summary>
        public void Tick(double dt)
        {
            _syncT -= dt;
            if (_syncT <= 0.0)
            {
                _syncT = 0.5;
                Show();
            }
        }

        void Show() => _b.SetLed(Id, "state", On ? "BOTS ON" : "BOTS OFF", On ? OnCol : OffCol);

        // ------------------------------------------------------------------ handler (server)

        string IButtonHandler.HandlerId => Id;

        /// <summary>:63-64 the host (or the listen server's own player).</summary>
        public bool ButtonEnabled(int pid, string bid) => _g.Roster.IsHost(pid) || (pid == 1 && !_g.Roster.Dedicated);

        public void ButtonRefused(int pid, string bid, string why)
        {
            if (why == "disabled")
                _b.Flash(pid, Id, "state", "HOST ONLY");
        }

        public void OnButton(int pid, string bid)
        {
            Ro?.SetBotsModeBy(pid, bid);   // (no on-screen line: the LED says it)
            Show();
        }

        public void OnHold(int pid, string bid, double dt) { }

        // ------------------------------------------------------------------ client

        /// <summary>:83-87 the ON / OFF caps light up for the host only (the one that would change something).</summary>
        public bool ButtonLit(string bid) => _g.Roster.IAmHost && (bid == "on") != On;

        public string ButtonLabel(string bid) => "";

        public string ButtonChip(string bid, bool lit) => _g.Roster.IAmHost ? "" : "host only";

        public LedText? LedTextFor(string lid) => null;
    }
}
