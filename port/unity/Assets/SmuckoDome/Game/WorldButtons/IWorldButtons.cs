using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.WorldButtons
{
    /// <summary>
    /// Aim-and-LEFT-CLICK buttons that are parts of objects (scripts/world_buttons.gd; owner rule: no floor pads, no E
    /// to press, Space leaves). One per mode (ModeBase.WorldBtns), created in BuildStatic on every peer so ids line up.
    /// Server: presses arrive as a message, pass every check in <see cref="Press"/>, then the handler's OnButton runs.
    /// Client: hover ray from the camera through the crosshair (world_buttons.gd:711-747), outline + name + key chip
    /// under the crosshair, one message when the hovered button changes, local press animation at once (prediction).
    /// Input masking: a grab/use press that starts on a button belongs to the button until released
    /// (world_buttons.gd:382-424 filter), so a click never grabs, throws or fires.
    /// Implemented by WorldButtonsNode (Claude skeleton, phase 3; local model ports the bodies).
    /// </summary>
    public interface IWorldButtons
    {
        /// <summary>world_buttons.gd:115 add(h, bid, parent, xf, opts). pose = WorldButtonPose.Face(...) in the parent's space.</summary>
        void Add(IButtonHandler h, string bid, Transform parent, WorldButtonPose pose, ButtonOptions opts);
        /// <summary>:216 led(h, lid, parent, xf, opts): a text LED next to buttons.</summary>
        void Led(IButtonHandler h, string lid, Transform parent, WorldButtonPose pose, LedOptions opts);
        /// <summary>:426 press(pid, tid, bid): "" or why not ("team", "disabled", "cooldown", "range", "sight", "rate", ...).
        /// THE way in for clients' messages, bots and labs.</summary>
        string Press(int pid, string tid, string bid);
        /// <summary>:577 set_led (synced on change).</summary>
        void SetLed(string tid, string lid, string text, Rgba? col = null);
        /// <summary>:587 flash: one player sees text on an LED for secs.</summary>
        void Flash(int pid, string tid, string lid, string text, double secs = 1.4, Rgba? col = null);
        /// <summary>:554 hovering / :567 hover_of / :572 aim_at (bots and labs).</summary>
        bool Hovering(int pid);
        string HoverOf(int pid);
        void AimAt(int pid, string key);
        /// <summary>:304 pos_of / :313 near / :323 spot_for (where a bot stands to press it).</summary>
        Vec3 PosOf(string key);
        List<string> Near(Vec3 pos, double reach = WorldButtonRules.Reach);
        Vec3 SpotFor(string key, double back = 1.3, double groundY = 0.0);
        /// <summary>world_buttons.gd `all.keys()`: every button's key ("tid|bid"), read-only (labs check placement).</summary>
        IReadOnlyCollection<string> Keys { get; }
        /// <summary>Server, from GameSession before / after the mode's tick (mode.gd:826-844 wb_pre / wb_post).</summary>
        void Filter(GdDict<int, InputFrame> inputs);
        void Tick(double dt);
    }

    /// <summary>The handler a button calls (world_buttons.gd:16-30). ModeBase implements it; a casino table or a lobby
    /// part can be its own handler with its own HandlerId.</summary>
    public interface IButtonHandler
    {
        /// <summary>The handler id ("tid"), default "m".</summary>
        string HandlerId { get; }
        void OnButton(int pid, string bid);
        bool ButtonEnabled(int pid, string bid);
        void ButtonRefused(int pid, string bid, string why);
        void OnHold(int pid, string bid, double dt);
        bool ButtonLit(string bid);
        string ButtonLabel(string bid);
        string ButtonChip(string bid, bool lit);
        LedText? LedTextFor(string lid);
    }

    /// <summary>Optional on a handler (world_buttons.gd:514-526 take_box, Deadline's BLACK BUDGET gun / AUGMENTOR tray):
    /// while something waits there for pid, a pick-only volume round the whole machine is that button too, so the
    /// server checks reach and sight to the volume (any side) instead of the button's face. null = not a take. The
    /// handler builds the volume itself (a collider on PhysicsLayers.ButtonPick with ButtonTag Face = false).</summary>
    public interface ITakeVolumes
    {
        (Vec3 Lo, Vec3 Size)? TakeBox(int pid, string bid);
    }

    /// <summary>An LED's text now (client): text and optional colour. null from LedTextFor = the server's text.</summary>
    public sealed class LedText
    {
        public string Text = "";
        public Rgba? Color;
    }

    /// <summary>world_buttons.gd:98-101 face(pos, normal, text_up): +Y out of the face, text reading up along text_up. Godot space.</summary>
    public struct WorldButtonPose
    {
        public Vec3 Position;
        public Vec3 Normal;
        public Vec3 TextUp;
        public static WorldButtonPose Face(Vec3 pos, Vec3 normal, Vec3 textUp) => new WorldButtonPose { Position = pos, Normal = normal, TextUp = textUp };
    }

    /// <summary>add() opts (world_buttons.gd:107-113).</summary>
    public sealed class ButtonOptions
    {
        public string Label = "";
        public string Glyph = "";
        public Rgba Color = new Rgba(0.9f, 0.2f, 0.2f);
        /// <summary>x across, y how far it stands out, z along the text (default 0.26 m outdoor cap).</summary>
        public Vec3 Size = new Vec3(0.26f, 0.08f, 0.26f);
        public bool Round;
        public double GlyphH;
        public Rgba? Ink;
        public bool Visual = true;
        /// <summary>Not Visual: aimed at, a thin lit line round its edge instead of the ball over its middle (a mirror: you look into it).</summary>
        public bool Rim;
        public bool Sphere;
        /// <summary>-1 = anyone.</summary>
        public int Team = -1;
        public double Cooldown;
        public string LedId = "";
        public bool Hold;
    }

    public sealed class LedOptions
    {
        public Vec2 Size = new Vec2(0.5f, 0.16f);
        public string Text = "";
        public Rgba Ink = WorldButtonRules.LedInk;
    }

    /// <summary>world_buttons.gd:52-58 constants.</summary>
    public static class WorldButtonRules
    {
        public const int GodotLayer = 23;       // 1 << 22: picking only
        public const double Reach = 3.0;
        public const int Rate = 8;
        public const double Eye = 0.65;
        public static readonly Rgba LedInk = new Rgba(1.0f, 0.72f, 0.25f);
    }
}
