using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// S-SHOOT (card P4-S-SHOOT-01): the client's own copy of its gun's timers, so a shot / a reload / a swap starts on
    /// the frame of the press and fires when the server will (game_feel_guide.md tier 1; games/deadline/game.gd:6315-6560
    /// _gun_local's state `_g`, scripts/modes/paintball.gd's `_g` the same idea). The server still decides hits, damage
    /// and ammo; this only predicts. A mode keeps one per local player and, every physics tick (the frame its input is
    /// sampled): <see cref="Edges"/> (fresh presses into the input buffer), <see cref="AdsStep"/>, <see cref="SprintStep"/>,
    /// <see cref="ReloadStep"/> (staged: the rounds count when the magazine goes in), then its own trigger rule with
    /// <see cref="Ready"/> / <see cref="TakeShot"/>; on each state packet it takes the server's magazine where its own
    /// can't be better (<see cref="InFlight"/> = rounds still on their way). All times on <see cref="T"/> (the physics clock).
    /// Bits: the mode's own (Deadline: 4 fire, 128 reload, 64 swap, 512 melee, 1024 ADS, 16 sprint).
    /// </summary>
    public sealed class GunPredict
    {
        public double T;
        public int Prev;
        /// <summary>Magazine / reserve as I predict them (-1 = unknown: take the server's).</summary>
        public int Mag = -1, Res = -1;
        public double Cd, Raise, Ads, Bloom, Bt = -9.0, NoSprint;
        public bool Run;
        /// <summary>Reload: seconds left, the total, when the magazine goes in, whether it has, and when the last one ended.</summary>
        public double Rl, RlMax, RlIn, RlEnd = -9.0, RlSeenBy;
        public bool RlInDone = true;
        public readonly Dictionary<string, double> Buf = new Dictionary<string, double>();
        readonly List<(long Ms, int N)> _fly = new List<(long, int)>();
        public Func<long> Ms = () => (long)(UnityEngine.Time.realtimeSinceStartupAsDouble * 1000.0);

        /// <summary>The tick's start: advance the clock, the cooldowns, and buffer the fresh presses of `named` bits.
        /// Returns the pressed bits.</summary>
        public int Edges(int b, double dt, IReadOnlyList<(int Bit, string Name)> named)
        {
            T += dt;
            int pressed = b & ~Prev;
            Prev = b;
            foreach (var (bit, name) in named)
                if ((pressed & bit) != 0)
                    WeaponFeel.BufPress(Buf, name, T);
            Cd = Math.Max(0.0, Cd - dt);
            Raise = Math.Max(0.0, Raise - dt);
            return pressed;
        }

        public bool Want(string action) => WeaponFeel.BufWant(Buf, action, T);
        public void Take(string action) => WeaponFeel.BufTake(Buf, action);

        /// <summary>The ADS blend (weapon_feel.gd ads_step with the gun's weight class).</summary>
        public void AdsStep(bool on, IReadOnlyDictionary<string, FeelRow> table, string wname, double dt) =>
            Ads = WeaponFeel.AdsStep(Ads, on, table, wname, dt);

        /// <summary>Sprinting as the server's sprint tick: firing blocks it for 0.35 s, ADS blocks it; leaving a sprint
        /// raises the gun (the weight class's raise time); starting one stops a reload.</summary>
        public void SprintStep(bool firing, bool sprintHeld, bool moving, bool adsOn, bool blocked, IReadOnlyDictionary<string, FeelRow> table, string wname)
        {
            if (firing)
                NoSprint = T + 0.35;
            bool run = sprintHeld && moving && !adsOn && T >= NoSprint && !blocked;
            if (Run && !run)
                Raise = Math.Max(Raise, WeaponFeel.Cls(table, wname).Raise);
            else if (run && !Run && Rl > 0.0)
                StopReload();
            Run = run;
        }

        /// <summary>Bloom decays once the trigger rests (Deadline's numbers by default).</summary>
        public void BloomStep(double dt, double hold = WeaponFeel.DlBloomHold, double decay = WeaponFeel.DlBloomDecay)
        {
            if (T - Bt > hold)
                Bloom = Math.Max(0.0, Bloom - decay * dt);
        }

        /// <summary>Start a staged reload of `total` s (its stages from the feel table).</summary>
        public ReloadPlan StartReload(IReadOnlyDictionary<string, FeelRow> table, string wname, double total, double rtt)
        {
            var plan = WeaponFeel.ReloadPlanFor(table, wname, total);
            Rl = total;
            RlMax = total;
            RlIn = plan.In;
            RlInDone = false;
            RlSeenBy = T + 0.6 + rtt;
            return plan;
        }

        public void StopReload()
        {
            if (Rl > 0.0)
            {
                Rl = 0.0;
                RlEnd = T;
            }
        }

        /// <summary>One tick of a running reload. Returns true on the tick the magazine goes in (the mode moves the
        /// rounds: <see cref="MagIn"/>).</summary>
        public bool ReloadStep(double dt)
        {
            if (Rl <= 0.0)
                return false;
            Rl -= dt;
            bool inNow = false;
            if (!RlInDone && RlMax - Rl >= RlIn)
            {
                RlInDone = true;
                inNow = true;
            }
            if (Rl <= 0.0)
            {
                Rl = 0.0;
                RlEnd = T;
            }
            return inNow;
        }

        /// <summary>The magazine goes in: as many rounds as fit from the reserve.</summary>
        public void MagIn(int full)
        {
            int take = Math.Min(full - Math.Max(0, Mag), Math.Max(0, Res));
            Mag = Math.Max(0, Mag) + take;
            Res -= take;
        }

        public bool Reloading => Rl > 0.0;

        /// <summary>Can the trigger fire this tick (no cooldown, no raise, no reload)?</summary>
        public bool Ready(bool blocked) => Cd <= 0.0 && Raise <= 0.0 && !blocked && Rl <= 0.0;

        /// <summary>A shot of `rounds` left the gun: the cooldown, the magazine (rounds in flight noted), the bloom.</summary>
        public void TakeShot(double cd, int rounds, double bloomAdd, double bloomMax)
        {
            Cd = cd;
            if (Mag > 0)
            {
                int n = Math.Min(Mag, rounds);
                Mag = Math.Max(0, Mag - rounds);
                Flew(n);
            }
            Bloom = Math.Min(bloomMax, Bloom + bloomAdd);
            Bt = T;
        }

        /// <summary>Rounds of mine on their way to the server (drawn within the last round trip).</summary>
        public void Flew(int n)
        {
            _fly.Add((Ms(), n));
            if (_fly.Count > 24)
                _fly.RemoveAt(0);
        }

        /// <summary>Rounds drawn within the last round trip (+50 ms): a state packet can't show them yet.</summary>
        public int InFlight(double rtt)
        {
            long lim = Ms() - (long)((rtt + 0.05) * 1000.0);
            int n = 0;
            foreach (var f in _fly)
                if (f.Ms > lim)
                    n += f.N;
            return n;
        }

        /// <summary>A server magazine count arrived: take it unless mine is lower by the rounds still in flight.</summary>
        public void Reconcile(int srvMag, int srvRes, double rtt)
        {
            if (Mag < 0 || Rl > 0.0)
            {
                if (Rl <= 0.0)
                {
                    Mag = srvMag;
                    Res = srvRes;
                }
                return;
            }
            int fly = InFlight(rtt);
            int want = Math.Max(0, srvMag - fly);
            if (Math.Abs(want - Mag) > 0 && T - RlEnd > 0.7)
                Mag = want;
            Res = srvRes;
        }
    }
}
