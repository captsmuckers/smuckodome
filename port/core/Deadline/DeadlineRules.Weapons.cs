using System;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-22: weapon handling, game.gd:1343-1371, 1397-1548 (spread, frag press, reload, the fire tick, local
    /// prediction, refusals, melee press), plus the ADS / sprint ticks of card 18's range (1289-1319) that the players'
    /// tick runs. Golden: deadline_weapons/sessions (tools/port_export/deadline_weapons.gd, card P4-DL-21): every frame
    /// runs PlayersTick for real, so this gate (DeadlineWeaponTests.Sessions) also covers PlayersTick, UseTick, DownTick and
    /// card 23's Fire.cs. The ray-cast half of shooting is engine (cards 39 / 40) behind <see cref="DlSeams"/>.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:1288 ADS_SPEED (profiles.gd MOVE.shooter.ads).</summary>
        public static readonly double AdsSpeed = Profiles.Move["shooter"].Ads;

        /// <summary>game.gd _headless (DisplayServer is headless): a headless host has no local client drawing shots.
        /// The engine mode sets it; true matches a dedicated / headless server.</summary>
        public bool Headless = true;
        /// <summary>game.gd:1474 _echo_skip: the shooter whose echo the current shot skips (set round a shot; the engine's
        /// shot code (cards 39 / 40) reads it).</summary>
        public int EchoSkip;
        /// <summary>game.gd:1475 _fired_note: the shot's first tracer also tells its shooter the count (_c_fired).</summary>
        public bool FiredNote;
        /// <summary>game.gd:1476 refusals (labs).</summary>
        public int Refusals;
        /// <summary>game.gd shots_by (labs): pid -&gt; shots the server fired for them.</summary>
        public readonly GdDict<int, int> ShotsBy = new GdDict<int, int>();
        /// <summary>game.gd:2249 _sroll: the shot being fired [pid, its number (s.fired), next ray] (seeds its spread in the
        /// engine's shoot line); null between shots.</summary>
        public int[]? SRoll;
        /// <summary>game.gd:2130 shot_void: the last _shoot_line went nowhere (a blocked camera): no blast. The engine's
        /// ShootLine sets it.</summary>
        public bool ShotVoid;

        /// <summary>game.gd:1289-1301 aim down sights (body.FaceAim / SpeedMod).</summary>
        public void AdsTick(DlBody p, DlPlayer s, int b, double dt = 0.0)
        {
            bool ads = (b & DeadlineTables.AdsBit) != 0 && !p.Grabbing && p.Knocked <= 0.0 && !p.InVehicle;
            s.Ads = ads;
            s.AdsK = WeaponFeel.AdsStep(s.AdsK ?? 0.0, ads && s.St == DlSt.Up, WeaponFeel.Deadline, Held(s).W, dt);
            bool slow = ads && s.St == DlSt.Up;
            if (slow && (p.SpeedMod ?? 1.0) != AdsSpeed)
            {
                p.SpeedMod = AdsSpeed;   // p.mods = {"speed": ADS_SPEED} (the whole dict: a boost goes too)
                Host.SetBoost(p.Pid, 1.0);
            }
            else if (!slow && p.SpeedMod != null)
            {
                p.SpeedMod = null;       // p.mods = {}
                Host.SetBoost(p.Pid, 1.0);
            }
            p.FaceAim = ads;
            bool noRun = s.St == DlSt.Up && (ads || S.Now < s.Nosprint);
            p.ButtonMask = noRun ? ~16 : -1;
        }

        /// <summary>game.gd:1302-1319</summary>
        public void SprintTick(DlBody p, DlPlayer s, int b, double dt)
        {
            Vector2 mv = p.Move;
            if ((b & 4) != 0)
                s.Nosprint = S.Now + 0.35;
            bool run = (b & 16) != 0 && mv.LengthGd() > 0.3 && !s.Ads && S.Now >= s.Nosprint && !p.Grabbing;
            if (s.Sprint && !run)
                s.Raise = Math.Max(s.Raise, WeaponFeel.Cls(WeaponFeel.Deadline, Held(s).W).Raise);
            else if (run && !s.Sprint && s.Rl > 0.0)
                CancelReload(s);
            s.Sprint = run;
            s.Raise = Math.Max(0.0, s.Raise - dt);
            if (S.Now - s.Bt > WeaponFeel.DlBloomHold)
                s.Bloom = Math.Max(0.0, s.Bloom - WeaponFeel.DlBloomDecay * dt);
        }

        /// <summary>game.gd:1343-1354</summary>
        public double Spread(DlBody p, DlPlayer s, string kind)
        {
            if (p.Cam == null)
                return kind == "pellets" ? 0.06 : 0.0;
            double ak = s.AdsK ?? (s.Ads ? 1.0 : 0.0);
            if (kind == "pellets")
                return GdMath.Lerp(0.1, 0.06, ak);
            double hv = new Vector2(p.Vel.X, p.Vel.Z).LengthGd();
            return WeaponFeel.DlSpread(Held(s).W, ak, hv, Math.Abs(p.Vel.Y) > 2.5, s.Bloom);
        }

        /// <summary>game.gd:1359-1371</summary>
        public void NadePress(DlBody p, DlPlayer s)
        {
            if (p.Grabbing || p.Knocked > 0.0 || p.InVehicle || s.NadeCd > S.Now)
                return;
            if (s.Nades <= 0)
            {
                Host.Sound("click", p.Pos, 0.5, 1.9);
                s.NadeCd = S.Now + 0.4;
                return;
            }
            s.Nades = s.Nades - 1;
            s.NadeCd = S.Now + DeadlineTables.NadeCd;
            s.Rl = 0.0;
            s.Cd = Math.Max(s.Cd, 0.45);
            s.Thrown = s.Thrown + 1;
            ThrowNade(p, "toner", false);
        }

        /// <summary>game.gd:1397-1415</summary>
        public void ReloadTick(DlBody p, DlPlayer s, int pressed, double dt)
        {
            var w = Held(s);
            var buf = s.Buf;
            if ((pressed & 128) != 0)
                WeaponFeel.BufPress(buf, "reload", S.Now);
            if (s.Rl > 0.0)
            {
                s.Rl = s.Rl - dt;
                if (!s.RlInDone && s.RlMax - s.Rl >= s.RlIn)
                {
                    s.RlInDone = true;
                    int take = Math.Min(MagOf(w) - w.Ammo, w.Res);
                    w.Ammo = w.Ammo + take;
                    w.Res = w.Res - take;
                    FxSkipSound(p.Pid, "dl_reload_done", p.Pos + GdVec.Up * 0.5f, 0.6, 1.0);
                }
                if (s.Rl <= 0.0)
                    s.Rl = 0.0;
                return;
            }
            if (WeaponFeel.BufWant(buf, "reload", S.Now) && CanReload(w))
            {
                WeaponFeel.BufTake(buf, "reload");
                StartReload(p, s, w);
            }
        }

        /// <summary>game.gd:1422-1439</summary>
        public void StartReload(DlBody p, DlPlayer s, DlWeapon w)
        {
            double t = DeadlineTables.Weapons[w.W].Rl * (s.Perks.Contains("QUICKDRAW RYE") ? 0.5 : 1.0);
            var plan = WeaponFeel.ReloadPlanFor(WeaponFeel.Deadline, w.W, t);
            s.Rl = t;
            s.RlMax = t;
            s.RlIn = plan.In;
            s.RlInDone = false;
            s.Reloads = s.Reloads + 1;
            FxSkipSound(p.Pid, "dl_reload_start", p.Pos + GdVec.Up * 0.5f, 0.7, 1.0);
            if (w.Ammo == 0 && s.Perks.Contains("SHOCKWAVE SCHNAPPS"))
            {
                var at = new Vector2(p.Pos.X, p.Pos.Z);
                Crowd.Blast(at, 2.6, 40.0 + 10.0 * S.RoundNo, 7.0, p.Pid, "boom", 0.9);
                Host.Boom(0, p.Pos, "stink");
            }
        }

        /// <summary>game.gd:1442-1466</summary>
        public void FireTick(DlBody p, DlPlayer s, int b, int pressed, double dt)
        {
            var buf = s.Buf;
            bool fresh = (pressed & 4) != 0 || WeaponFeel.BufWant(buf, "fire", S.Now);
            if (p.Grabbing || p.Knocked > 0.0 || p.InVehicle)
            {
                if ((pressed & 4) != 0)
                    Refuse(p, s, 1);
                return;
            }
            if (!((b & 4) != 0 || fresh) || s.Cd > 0.0 || s.Raise > 0.0)
                return;
            WeaponFeel.BufTake(buf, "fire");
            if (fresh)
            {
                int m = Seams.MeleeTarget(p);
                if (m > 0)
                {
                    CancelReload(s);
                    Seams.Melee(p, s, m);
                    Refuse(p, s, 3);
                    return;
                }
            }
            if (s.Rl > 0.0)
            {
                if (fresh)
                    Refuse(p, s, 2);
                return;
            }
            var w = CurWeapon(s);
            Fire(p, s, w, pressed | (fresh ? 4 : 0));
        }

        /// <summary>game.gd:1477-1484 does this shooter's client draw its own shots?</summary>
        public bool Predicts(int pid)
        {
            if (pid <= 0 || IsBot(pid))
                return false;
            var p = Host.Body(pid);
            if (p == null || p.Cam == null)
                return false;
            return pid != 1 || (!Host.Dedicated && !Headless);
        }

        /// <summary>game.gd:1488-1506 _fx_skip(pid, "_c_sound", args): everyone hears it but a predicting shooter (his
        /// client already played it). Not predicting: <see cref="IDeadlineHost.Sound"/> to all. Predicting: the lab's
        /// sound log, then <see cref="DlSeams.SoundSkip"/> (engine: the host's own client and every other peer).</summary>
        public void FxSkipSound(int pid, string ev, Vector3 pos, double size, double pitch)
        {
            if (!Predicts(pid))
            {
                Host.Sound(ev, pos, size, pitch);
                return;
            }
            if (Host.Lab != "")
                S.SndLog[ev] = S.SndLog.Get(ev, 0) + 1;
            Seams.SoundSkip(pid, ev, pos, size, pitch);
        }

        /// <summary>game.gd:1509-1519 the shot count to the shooter on release.</summary>
        public void TellCount(DlBody p, DlPlayer s)
        {
            int pid = p.Pid;
            if (!Predicts(pid))
                return;
            if (pid == 1 || Host.IsPeer(pid))
                Host.Refuse(pid, 0, Held(s).Ammo, s.Fired);
        }

        /// <summary>game.gd:1522-1534 a refused press (Host.Refuse).</summary>
        public void Refuse(DlBody p, DlPlayer s, int why)
        {
            int pid = p.Pid;
            if (!Predicts(pid) || S.Now - s.RefT < 0.15)
                return;
            s.RefT = why != 4 ? S.Now : S.Now - 0.1;
            Refusals += 1;
            var w = Held(s);
            if (pid == 1 || Host.IsPeer(pid))
                Host.Refuse(pid, why, w.Ammo, s.Fired);
        }

        /// <summary>game.gd:1537-1548</summary>
        public bool MeleePress(DlBody p, DlPlayer s)
        {
            if (p.Grabbing || p.Knocked > 0.0 || p.InVehicle)
                return false;
            if (p.SlapCd <= 0.0)
                Host.Slap(p.Pid);
            if (s.Cd > 0.0)
                return false;
            int m = Seams.MeleeTarget(p);
            if (m > 0)
            {
                CancelReload(s);
                Seams.Melee(p, s, m);
            }
            return true;
        }
    }

    /// <summary>The engine half of shooting and the level helpers the weapon rules call (game.gd ranges of cards 26, 36,
    /// 39, 40). The engine mode fills them; the weapon test logs them like the exporter's shims.</summary>
    public partial class DlSeams
    {
        public virtual void OobTick(double dt) { }
        public virtual int MeleeTarget(DlBody p) => throw new NotImplementedException();
        public virtual void Melee(DlBody p, DlPlayer s, int id) => throw new NotImplementedException();
        public virtual Vector3 Muzzle(DlBody p) => throw new NotImplementedException();
        public virtual Vector3 ShootLine(DlBody p, double dmg, double push, int pierce, int vis, double rng = 26.0, double spread = 0.0) => throw new NotImplementedException();
        public virtual void ShotBlast(DlBody p, Vector3 end, double r, double dmg, double push, string how, double stun) => throw new NotImplementedException();
        public virtual void Cone(DlBody p, double rng, double deg, double dmg, double push, double stun, string how, int vis) => throw new NotImplementedException();
        public virtual void Club(DlBody p, double dmg, double push) => throw new NotImplementedException();
        public virtual void Laser(DlBody p) => throw new NotImplementedException();
        public virtual void Shred(DlBody p, DlPlayer s, double dmg, double push) => throw new NotImplementedException();
        public virtual void ThrowFax(DlBody p, double dmg, bool up) => throw new NotImplementedException();
        public virtual void BoardTick(int pid, DlPlayer s, int w, double dt) => R.BoardTick(pid, s, w, dt);
        public virtual int WindowNear(Vector3 pos) => R.WindowNear(pos);
        /// <summary>game.gd:1494-1500 the predicting shooter's echo of a _c_sound: played locally on a non-headless host
        /// whose shooter is a client, and sent to every other connected peer (never back to the shooter). Engine (the
        /// mode's messages); the exporters have no peers to send to, so the default sends nothing.</summary>
        public virtual void SoundSkip(int pid, string ev, Vector3 pos, double size, double pitch) { }
    }
}
