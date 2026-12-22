using SmuckoDome.Game.Space;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// NEON CITY's signs (2026-12-21, the owner: no more words on the buildings): every tower gets a street front from the sign
    /// kit (Game/World/Signs/SignKit.cs): a shop with a lit window at the pavement, and over it, by turns, a neon picture, a
    /// blade sign, a video wall, a billboard. Dense near the road, thinning out above. Visual only; no game random number is
    /// drawn, so every peer keeps the same city.
    /// </summary>
    public sealed partial class NeonView
    {
        SignKit? _kit;
        static readonly char[] Rims = { 'p', 'c', 'y', 'v', 'g', 'o' };
        static readonly string[] Pictures = { "flame", "eye", "cherries", "crown", "heart", "cat", "tooth", "moon", "fish", "pizza", "shades", "tiki", "rocket", "bottle", "mic", "pin" };

        static Vector3 Dir(Vec2 v) => new Vector3(v.X, 0f, -v.Y);

        /// <summary>Tower k's front: `front` its foot at the street, facing `face`, w wide, h high.</summary>
        void StreetFront(int k, Vec2 front, Vec2 face, double w, double h)
        {
            if (!Draws)
                return;
            _kit ??= new SignKit(Root, 7203);
            var f = Dir(face);
            var foot = U(front);
            var side = Vector3.Cross(Vector3.up, f);   // (the front's own right)
            var shop = SignKit.Shops[k * 3 % SignKit.Shops.Length];
            float fw = (float)w - 0.4f;
            bool marquee = k % 7 == 3;
            _kit.ShopFront(shop, foot, f, fw, !marquee);
            var ledge = foot + f * SignKit.FrontD * 0.72f + Vector3.up * SignKit.FrontH;
            float s = (k & 1) == 0 ? 1f : -1f;
            if (marquee)
                _kit.Marquee(foot + f * SignKit.FrontD + Vector3.up * 3.05f, f, fw * 0.7f, new Color(0.35f, 0.04f, 0.1f), "crown");
            switch (k % 4)
            {
                case 0:   // the shop's own picture in neon, and its blade at the corner
                    _kit.Neon(shop.Neon, ledge + side * (-s * 1.2f), f, 3.6f);
                    _kit.Blade(shop.Blade, ledge + side * (s * (fw * 0.5f - 0.5f)) + Vector3.up * 0.3f, f, 5.4f, Rims[k % Rims.Length]);
                    break;
                case 1:   // a billboard over the roof of the shop
                    _kit.Billboard(SignKit.Billboards[k / 4 % SignKit.Billboards.Length], ledge, f, Mathf.Min(fw - 0.6f, 10f), 0.9f);
                    break;
                case 2:   // two blades, one higher
                    _kit.Blade(shop.Blade, ledge + side * (s * (fw * 0.5f - 0.5f)) + Vector3.up * 0.2f, f, 6.0f, Rims[(k + 1) % Rims.Length]);
                    _kit.Neon(Pictures[k / 2 % Pictures.Length], ledge + side * (-s * fw * 0.22f), f, 3.2f);
                    break;
                default:
                    _kit.Video(SignKit.Videos[k / 4 % SignKit.Videos.Length], ledge + Vector3.up * 0.3f, f, 5.6f, 5.6f);
                    _kit.Blade(SignKit.Blades[(k + 3) % SignKit.Blades.Length], ledge + side * (s * (fw * 0.5f - 0.4f)), f, 4.5f, Rims[(k + 3) % Rims.Length]);
                    break;
            }
            // (a real light for every other front: the pavement and the karts take its colour; 1/d2, so close and warm)
            if (k % 2 == 0)
                Light((foot + f * 3.2f + Vector3.up * 3.0f).ToGd(), Neons[k % Neons.Length], 13.0, 14.0);
        }

        /// <summary>Pole signs in the gaps between the towers (visual only, off everything solid).</summary>
        void PoleSigns()
        {
            if (!Draws)
                return;
            _kit ??= new SignKit(Root, 7203);
            string[] shapes = { "rocket", "cherries", "dice", "shades", "crown", "fish", "bolt", "heart", "tiki", "bowl", "moon", "eye" };
            int n = 0;
            AlongRoad(W * 0.5 + 8.0, 11.0, (p, face, f) =>
            {
                if (n >= 20 || !DressOk(p, 1.6) || Vec2.Distance(p, SmuckoDome.Core.Kart.NeonTrack.RingC) < SmuckoDome.Core.Kart.NeonTrack.RingR + W + 3.0)
                    return;
                Claim(p, 1.6);
                // (no arrows here: a driver would follow them) (turned to meet the driver: half way between the road and where he comes from)
                _kit!.Pole(shapes[n % shapes.Length], U(p), Dir(Vec2.Normalize(face * 0.8f - f)), 2.6f, 2.6f + n % 3 * 0.8f, n % 2 == 1);
                n++;
            }, 0.25);
        }

        /// <summary>The tower behind the plaza: a big video wall, a rocket on the roof, two billboards' worth of tubes.</summary>
        void PlazaTower(Vec2 at)
        {
            if (!Draws)
                return;
            _kit ??= new SignKit(Root, 7203);
            var f = Dir(new Vec2(0, 1));
            var foot = U(at + new Vec2(0, 2.02f));
            _kit.Video("vw_kart", foot + Vector3.up * 7.2f, f, 13f, 13f);
            _kit.Rooftop("rocket", U(at, 22.0), f, 9f);
            foreach (float s in new[] { -1f, 1f })
                _kit.Blade(s < 0 ? "bl_arcade" : "bl_hotel", foot + new Vector3(s * 8.4f, 8f, 0), f, 9f, s < 0 ? 'g' : 'c');
            _kit.ShopFront(SignKit.Shops[1], foot, f, 17f);
        }
    }
}
