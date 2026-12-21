using System;
using System.Collections;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using Audio = SmuckoDome.Game.Audio.AudioSystem;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-29, scripts/modes/ltw_sfx.gd: Tower Wars' sounds (both modes, every race), played on each client from what
    /// it already gets: the shot list in the pest packet, pests vanishing, its own yard's state. No extra network
    /// traffic. A shot = a launch sound by the gadget's damage type at the gadget, then its special where it lands
    /// (splash, chain crackle, stun bonk, chill tinkle, trampoline boing, or a soft hit). Shots more than NEAR metres
    /// from the camera are skipped (no camera: always played, as audio.gd near). AudioSystem.Tally counts every one
    /// (the ltw_sfx / tltw_sfx labs read it).
    /// </summary>
    public static class TwSfx
    {
        public const double NEAR = 32.0;
        static readonly (string Dt, string Ev)[] FIRE = { ("water", "ltw_water"), ("impact", "ltw_impact"), ("fire", "ltw_fire"), ("zap", "ltw_zap"), ("toxic", "ltw_toxic") };
        static readonly Random Rnd = new Random();

        /// <summary>audio.gd near: within d of the camera (no camera: yes).</summary>
        public static bool Near(Vec3 at, double d)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null)
                return true;
            return (cam.transform.position - at.ToUnity()).sqrMagnitude < d * d;
        }

        /// <summary>ltw_sfx.gd 16-22 fire: a gadget fired (S = its stat dictionary).</summary>
        public static void Fire(Vec3 at, GdDict<string, object?> S)
        {
            if (!Near(at, NEAR))
                return;
            var (ev, size, pitch) = FireOf(S);
            Audio.At(ev, at, size, pitch);
        }

        /// <summary>The launch sound, size and pitch for a gadget (pure).</summary>
        public static (string Ev, double Size, double Pitch) FireOf(GdDict<string, object?> S)
        {
            string dt = S.Get("dt", "impact") as string ?? "impact";
            string ev = "ltw_impact";
            foreach (var (d, e) in FIRE)
                if (d == dt)
                    ev = e;
            double big = Num(S.Get("dmg", 10.0));
            return (ev, Math.Clamp(0.35 + big / 220.0, 0.35, 0.8), Math.Clamp(1.15 - big / 900.0, 0.8, 1.15));
        }

        /// <summary>ltw_sfx.gd 26-40 hit: what the shot does where it lands.</summary>
        public static void Hit(Vec3 to, GdDict<string, object?> S)
        {
            if (!Near(to, NEAR))
                return;
            Audio.At(HitOf(S), to, 0.5, 1.0);
            SmuckoDome.Game.World.FxTable.Play(HitOf(S), to, 1.0, "tw");   // (import pass 2: the magic hit it lands with)
        }

        /// <summary>The landing event (pure): stun, chain, back, splash (water: "splash"), chill, else a soft hit.</summary>
        public static string HitOf(GdDict<string, object?> S)
        {
            if (Has(S, "stun")) return "ltw_stun";
            if (Num(S.Get("chain", 0L)) > 1.0) return "ltw_chain";
            if (Has(S, "back")) return "ltw_boing";
            if (Has(S, "splash")) return (S.Get("dt", "") as string) == "water" ? "splash" : "ltw_splash";
            if (Has(S, "chill")) return "ltw_chill";
            return "ltw_hit";
        }

        /// <summary>ltw_sfx.gd 44-48 pest_died: a pop where it was; its killer's owner hears a gold tick.</summary>
        public static void PestDied(Vec3 at, bool mine)
        {
            if (Near(at, NEAR + 10.0))
            {
                Audio.At("ltw_pop", at, 0.55, 0.9 + Rnd.NextDouble() * 0.35);
                SmuckoDome.Game.World.FxTable.Play("pop", at, 1.0, "tw");
            }
            if (mine)
                Audio.Ui("ltw_gold", 0.45);
        }

        /// <summary>ltw_sfx.gd 52-61: a pest got into your house; a payout; research done.</summary>
        public static void Leak() => Audio.Ui("ltw_leak", 0.8);
        public static void Income() => Audio.Ui("ltw_income", 0.7);
        public static void ResearchDone() => Audio.Ui("ltw_research", 0.8);

        /// <summary>ltw_sfx.gd 65-69 boss: a boss walked in at a gate (in your yard: a UI sound).</summary>
        public static void Boss(Vec3 at, bool mine, string ev = "truck_horn")
        {
            if (mine)
                Audio.Ui(ev, 0.6);
            else
                Audio.At(ev, at, 0.8, 1.0);
        }

        /// <summary>ltw_sfx.gd 73-76 _num: a number, or a list's first entry (Team's splash = [radius, share]).</summary>
        public static double Num(object? v) => v switch
        {
            IList l => l.Count > 0 ? Num(l[0]) : 0.0,
            double d => d,
            float f => f,
            long n => n,
            int i => i,
            _ => 0.0,
        };

        static bool Has(GdDict<string, object?> S, string key) => Num(S.Get(key, 0.0)) > 0.0;
    }
}
