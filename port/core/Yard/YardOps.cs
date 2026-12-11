using System;
using System.Numerics;

namespace SmuckoDome.Core.Yard
{
    /// <summary>part.gd's body helpers as the rules use them: change the <see cref="YardBody"/>, then tell the world.</summary>
    public static class YardOps
    {
        /// <summary>part.gd put: global_transform = (basis from rotDeg, pos), linear and angular velocity zero.</summary>
        public static void Put(IYardWorld w, YardBody e, Vector3 pos, Vector3 rotDeg)
        {
            e.Pos = pos;
            e.Up = UpOf(rotDeg);
            e.Vel = Vector3.Zero;
            e.AngVel = Vector3.Zero;
            w.Put(e, pos, rotDeg);
        }

        public static void SetFreeze(IYardWorld w, YardBody e, bool on)
        {
            e.Freeze = on;
            w.Freeze(e, on);
        }

        /// <summary>The y axis of Basis.from_euler(rotDeg in degrees, YXZ): R = Ry * Rx * Rz applied to (0, 1, 0).</summary>
        public static Vector3 UpOf(Vector3 rotDeg)
        {
            if (rotDeg.X == 0 && rotDeg.Z == 0)
                return new Vector3(0, 1, 0);   // (a yaw keeps the up axis)
            double x = rotDeg.X * Math.PI / 180.0, y = rotDeg.Y * Math.PI / 180.0, z = rotDeg.Z * Math.PI / 180.0;
            // Rz * (0,1,0) = (-sin z, cos z, 0); then Rx; then Ry
            double ux = -Math.Sin(z), uy = Math.Cos(z), uz = 0.0;
            double uy2 = uy * Math.Cos(x) - uz * Math.Sin(x), uz2 = uy * Math.Sin(x) + uz * Math.Cos(x);
            double ux3 = ux * Math.Cos(y) + uz2 * Math.Sin(y), uz3 = -ux * Math.Sin(y) + uz2 * Math.Cos(y);
            return new Vector3((float)ux3, (float)uy2, (float)uz3);
        }
    }
}
