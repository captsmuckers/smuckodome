using System;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.InputSystem;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Camera
{
    /// <summary>
    /// P4-S-RTS-01 (part), camera_rig.gd 45-56 / 112-118 + ltw_hud.gd 739-749 / 823-862: the RTS view a cursor mode
    /// (ModeBase.CursorMode: Tower Wars) drives with the free mouse: the ground point under a screen point, wheel zoom
    /// (CameraRig.Distance within DistMaxNow; the rig itself only zooms while the mouse is captured), and edge pan (the
    /// cursor within EDGE_PX of the window edge: 14 + distance x 0.8 m/s along the camera's yaw, at most 70 m from your
    /// body). The pan is kept here (Pan) and handed to PanSink: the modes point it at CameraRig.FocusOffset (camera_rig.gd 48
    /// focus_offset), which moves the view.
    /// </summary>
    public sealed class CursorRig
    {
        public const float EDGE_PX = 10f, PAN_MAX = 70f;
        public CameraRig? Rig;
        /// <summary>camera_rig.gd focus_offset: the view's offset from your body (Godot metres, y = 0).</summary>
        public Vec3 Pan, HomePan;
        /// <summary>What the view may look at (Godot x and z, the least and the most), and where my body is: the pan stops there. With the mouse left at the window's edge the
        /// camera ran on over the fence, up to PAN_MAX, and showed nothing but grass (2026-12-23).</summary>
        public (float X0, float X1, float Z0, float Z1)? Field;
        public Vec3 Me;
        bool _panSet;
        /// <summary>The middle button is turning the camera (no edge pan meanwhile).</summary>
        public bool Dragging;
        /// <summary>Where the pan goes (the modes: CameraRig.FocusOffset); null: kept as data.</summary>
        public Action<Vec3>? PanSink;

        /// <summary>ltw_hud.gd 739-749 ground_ray: the ground point (y = 0) under a screen point (pixels, origin bottom
        /// left), or null when the ray doesn't come down (looking at the sky).</summary>
        public static Vec3? GroundRay(UnityEngine.Camera? cam, Vector2 screen)
        {
            if (cam == null)
                return null;
            var r = cam.ScreenPointToRay(screen);
            var o = r.origin.ToGd();
            var d = r.direction.ToGd();
            if (d.Y > -0.02f)
                return null;
            float t = -o.Y / d.Y;
            return o + d * t;
        }

        /// <summary>The camera ray through a screen point, in Godot space (origin, unit direction).</summary>
        public static (Vec3 O, Vec3 D)? RayOf(UnityEngine.Camera? cam, Vector2 screen)
        {
            if (cam == null)
                return null;
            var r = cam.ScreenPointToRay(screen);
            return (r.origin.ToGd(), Vec3.Normalize(r.direction.ToGd()));
        }

        /// <summary>The distance from point p to the ray (o, unit d) as Godot computes it: |p - o| x sin(angle(d, p - o)).</summary>
        public static double RayDist(Vec3 p, Vec3 o, Vec3 d)
        {
            var v = p - o;
            double len = v.Length();
            if (len < 1e-9)
                return 0.0;
            double cos = Math.Clamp(Vec3.Dot(v, d) / (len * d.Length()), -1.0, 1.0);
            return len * Math.Sin(Math.Acos(cos));
        }

        /// <summary>The pan step for an edge push e (-1..1 each way) over dt at camera yaw and distance.</summary>
        public static Vec3 PanStep(Vector2 e, float yaw, float dist, double dt)
        {
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            var v = new Vec3(e.x * c + e.y * s, 0, -e.x * s + e.y * c);   // (Basis(UP, yaw) * (e.x, 0, e.y))
            return v * (float)(dt * (14.0 + dist * 0.8));
        }

        /// <summary>The edge push of a cursor (ltw_hud.gd 842-861): within EDGE_PX of the window's edge (the controller's
        /// cursor: 1.5 x that, and not over a panel), -1 / +1 each way; the top edge pans forward (-y).</summary>
        public static Vector2 EdgeOf(Vector2 p, Vector2 screen, bool on, bool pad)
        {
            var e = Vector2.zero;
            if (!on || p.x < 0 || p.y < 0 || p.x > screen.x || p.y > screen.y)
                return e;
            float px = pad ? EDGE_PX * 1.5f : EDGE_PX;
            if (p.x < px) e.x = -1;
            else if (p.x > screen.x - px) e.x = 1;
            if (p.y > screen.y - px) e.y = -1;   // (Unity's screen y is up)
            else if (p.y < px) e.y = 1;
            return e;
        }

        public static Vec3 Clamp(Vec3 p) => p.Length() > PAN_MAX ? Vec3.Normalize(p) * PAN_MAX : p;

        /// <summary>Per frame (cursor mode, not over a panel): wheel zoom, edge pan.</summary>
        public void Tick(double dt, Vector2 mouse, Vector2 screenSize, bool focused, bool overUi, bool pad = false)
        {
            if (!_panSet)
            {
                _panSet = true;
                Pan = HomePan;
            }
            var m = Mouse.current;
            if (Rig != null && m != null && focused && !overUi)
            {
                float wheel = m.scroll.ReadValue().y;
                if (wheel > 0f) Rig.Distance = Mathf.Clamp(Rig.Distance * 0.88f, (float)CameraMath.DistMin, (float)Rig.DistMaxNow);
                else if (wheel < 0f) Rig.Distance = Mathf.Clamp(Rig.Distance * 1.14f, (float)CameraMath.DistMin, (float)Rig.DistMaxNow);
            }
            // ltw_hud.gd 965-980: middle-drag turns the camera (yaw, pitch -80..-25); F1 recenters (1000-1002).
            Dragging = focused && m != null && m.middleButton.isPressed;
            if (Dragging && Rig != null)
            {
                var rel = m!.delta.ReadValue();
                Rig.Yaw -= rel.x * 0.006f;
                Rig.PitchDeg = Mathf.Clamp(Rig.PitchDeg + rel.y * 0.25f, -80f, -25f);   // (Unity's mouse y is up)
            }
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            if (focused && ((kb != null && kb.f1Key.wasPressedThisFrame) || (gp != null && gp.rightStickButton.wasPressedThisFrame)))
                Recenter();   // (F1 / R-stick click)
            var e = Vector2.zero;
            e = EdgeOf(mouse, screenSize, focused && !Dragging && !(pad && overUi), pad);
            if (e != Vector2.zero && Rig != null)
                Pan += PanStep(e, Rig.Yaw, Rig.Distance, dt);
            Pan = Keep(Clamp(Pan));
            PanSink?.Invoke(new Vec3(Pan.X, 0, Pan.Z));
        }

        /// <summary>ltw_hud.gd 950-959 look_at_world / recenter.</summary>
        public void LookAt(Vec3 at, Vec3 me) => Pan = Clamp(new Vec3(at.X - me.X, 0, at.Z - me.Z));

        /// <summary>The pan p, cut back so that my body plus it stays on the field.</summary>
        public Vec3 Keep(Vec3 p) => Field is { } f
            ? new Vec3(Math.Clamp(Me.X + p.X, f.X0, f.X1) - Me.X, p.Y, Math.Clamp(Me.Z + p.Z, f.Z0, f.Z1) - Me.Z) : p;
        public void Recenter() => Pan = HomePan;
    }
}
