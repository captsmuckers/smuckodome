using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Codec = SmuckoDome.Core.Paintball.PaintballCodec;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// pb_lab.gd card P4-PB-24: paintball_sfx (1124-1211: the sounds on the host through the real paths: one fire sound
    /// per gun and per shot, never my own echoed back; hit / headshot / kill confirm only for the shooter, the out sting
    /// only for the one out; reloads; the dry click) and the server half of paintball_sfx_net (1219-1321: a real client
    /// on BLUE; the host paints it out with the MARKER, it paints the host out with the SLUGGER; its tally comes back
    /// twice a second, or from <see cref="LabHeardSource"/> in an in-process test). paintball_gunfeel's server half is a
    /// test script (PaintballNetLabTests) through <see cref="LabTickHook"/>, as Deadline's.
    /// </summary>
    public sealed partial class PaintballMode
    {
        /// <summary>(tests) runs every server tick of a mechanic lab this file doesn't script (gunfeel).</summary>
        public Action<double>? LabTickHook;
        /// <summary>(in-process tests) the --join client's tally, instead of its PbLabHeardMsg.</summary>
        public Func<IReadOnlyDictionary<string, int>>? LabHeardSource;

        int Tal(string ev) => Heard.TryGetValue(ev, out var n) ? n : 0;
        static string Arr(params int[] v) => "[" + string.Join(", ", v) + "]";

        partial void LabMechanicMoreImpl(PlayerBody host, double dt)
        {
            switch (Lab)
            {
                case "paintball_sfx": LabSfx(host); break;
                case "paintball_sfx_net": LabSfxNet(host, dt); break;
                default: LabTickHook?.Invoke(dt); break;
            }
        }

        /// <summary>pb_lab.gd:1097-1110 _shot_at: a server shot from p at a point (the input's aim and camera set first).</summary>
        public void ShotAt(PlayerBody p, string w, Vec3 pt)
        {
            var s = Ps(p.PeerId);
            s.W = w;
            s.Mag = Math.Max(s.Mag, 3);
            s.Rl = 0.0;
            s.Cd = 0.0;
            s.Bloom = 0.0;
            s.Ads = true;
            s.AdsK = 1.0;
            var ca = CamAt(p, pt);
            Game.Inputs[p.PeerId] = new InputFrame { Aim = ca.Aim.Normalized(), CamOrigin = ca.Cam, Human = p.PeerId == 1 };
            SyncIn();
            ((IPbFire)this).Fire(S.Bodies[p.PeerId], s, Guns.W(w));
            Codec.FlushTracers(S, _tr);
            FlushOut();
        }

        void Verdict(List<string> f)
        {
            LabM["ok"] = f.Count == 0;
            if (f.Count > 0)
                LabM["FAIL"] = string.Join("; ", f);
            LabReport();
        }

        /// <summary>pb_lab.gd:1124-1211 _lab_sfx / _sfx_step.</summary>
        void LabSfx(PlayerBody host)
        {
            var e1 = _labD[0];
            var e2 = _labD[1];
            var mate = _labD[2];
            double t = _t;
            Place(host, V(-4, 1.0, 6));
            HoldDummies(new Vec3?[] { IsOut(e1.PeerId) ? (Vec3?)null : V(4, 1.0, 6), V(4, 1.0, 2), IsOut(mate.PeerId) ? (Vec3?)null : V(-12, 1.0, -11) });
            switch (_ph)
            {
                case 0:
                {
                    if (t < 0.6)
                        return;
                    Heard.Clear();
                    var sky = e2.Position + V(-3, 30, -3);
                    foreach (var w in Guns.Ids)   // an enemy fires each gun once at the sky: one sound per shot (not per pellet)
                        ShotAt(e2, w, sky);
                    LabM["others_shots"] = Arr(Tal("pnt_marker"), Tal("pnt_slugger"), Tal("pnt_splatter"));
                    ShotAt(host, "splatter", host.Position + V(3, 30, -3));   // my own: not echoed back
                    LabM["own_echo"] = (long)(Tal("pnt_splatter") - 1);
                    break;
                }
                case 1:   // a body shot on e1, then the one that takes it out
                    if (t < 0.3)
                        return;
                    ShotAt(host, "marker", e1.Position);
                    LabM["hit_after_body"] = Arr(Tal("pnt_hit"), Tal("pnt_confirm"));
                    Ps(e1.PeerId).Hp = 5.0;
                    ShotAt(host, "marker", e1.Position);
                    LabM["after_kill"] = Arr(Tal("pnt_hit"), Tal("pnt_confirm"), Tal("pnt_out"));
                    LabM["splats"] = (long)Tal("splat");
                    break;
                case 2:   // a headshot on e2; then someone else's kill (e2 takes out my teammate): nothing private for me
                    if (t < 0.3)
                        return;
                    ShotAt(host, "marker", e2.Position + Vec3.UnitY * 0.68f);
                    LabM["head"] = (long)Tal("pnt_head");
                    SyncIn();
                    R.Damage(S, S.Bodies[mate.PeerId], S.Bodies[e2.PeerId], 500.0, new Vec3(0, 0, -1), false, Guns.W("marker"), Game.Rng);
                    Codec.HitMark(S, e2.PeerId, 500, false, true, mate.Position);
                    FlushOut();
                    LabM["others_kill"] = Arr(Tal("pnt_confirm"), Tal("pnt_out"));
                    // reloads: mine (from my state) and e2's (at its body)
                    Ps(1).Rl = 1.0;
                    Ps(1).Mag = 3;
                    Ps(e2.PeerId).Rl = 1.0;
                    break;
                case 3:
                    if (t < 1.6)
                        return;
                    LabM["reload"] = Arr(Tal("pnt_reload"), Tal("pnt_reload_done"));
                    // dry: no paint at all, the trigger held (the client's predicted shot path)
                    Ps(1).Mag = 0;
                    Ps(1).Res = 0;
                    break;
                case 4:   // (once my client has the dry state)
                    if (t < 0.4)
                        return;
                    LabM["_m0"] = (long)Tal("pnt_marker");
                    C.PredMag = -1;
                    PoseB = 2;
                    break;
                case 5:
                {
                    if (t < 0.6)
                        return;
                    PoseB = 0;
                    LabM["empty"] = (long)Tal("pnt_empty");
                    LabM["fires_while_dry"] = Tal("pnt_marker") - Li("_m0");
                    SyncIn();
                    R.Damage(S, S.Bodies[1], S.Bodies[e2.PeerId], 500.0, new Vec3(0, 0, -1), false, Guns.W("marker"), Game.Rng);   // I go out
                    FlushOut();
                    LabM["out"] = (long)Tal("pnt_out");
                    var f = new List<string>();
                    if ((string)LabM["others_shots"]! != "[1, 1, 1]")
                        f.Add("each gun's shot should sound once: " + LabM["others_shots"]);
                    if (Li("own_echo") != 0)
                        f.Add("my own shot came back from the tracer");
                    if ((string)LabM["hit_after_body"]! != "[1, 0]")
                        f.Add("body hit: " + LabM["hit_after_body"]);
                    if ((string)LabM["after_kill"]! != "[1, 1, 0]")
                        f.Add("kill: " + LabM["after_kill"]);
                    if (Li("head") != 1)
                        f.Add("no headshot marker");
                    if ((string)LabM["others_kill"]! != "[1, 0]")
                        f.Add("someone else's kill played a private cue: " + LabM["others_kill"]);
                    if (Tal("pnt_reload") < 2 || Tal("pnt_reload_done") < 2)
                        f.Add("reloads (mine + theirs): " + LabM["reload"]);
                    if (Li("empty") < 1 || Li("fires_while_dry") != 0)
                        f.Add(GdFormat.F("dry trigger: %d clicks, %d shots", Li("empty"), Li("fires_while_dry")));
                    if (Li("out") != 1)
                        f.Add("no out sting when I went out");
                    if (Li("splats") < 1)
                        f.Add("no splat at the one going out");
                    Verdict(f);
                    return;
                }
            }
            _ph++;
            _t = 0.0;
        }

        /// <summary>pb_lab.gd:1313-1321 _revive.</summary>
        void Revive(PlayerBody p, int team)
        {
            S.Out.Remove(p.PeerId);
            S.OutT.Remove(p.PeerId);
            p.Eliminated = false;
            p.Knocked = 0.0;
            p.Team = team;
            Teams[p.PeerId] = team;
            R.Fresh(S, p.PeerId);
        }

        IReadOnlyDictionary<string, int> ClientHeard()
        {
            if (LabHeardSource != null)
                return LabHeardSource();
            var d = new Dictionary<string, int>();
            foreach (var part in LabHeard.Split(';'))
            {
                int i = part.IndexOf('=');
                if (i > 0 && int.TryParse(part.Substring(i + 1), out var n))
                    d[part.Substring(0, i)] = n;
            }
            return d;
        }

        Dictionary<string, int>? _sfxBase;
        double _sfxAllT;

        /// <summary>pb_lab.gd:1219-1310 _lab_sfx_net (the client is joined by the test, not spawned here).</summary>
        void LabSfxNet(PlayerBody host, double dt)
        {
            double t = _t;
            Place(host, V(-4, 1.0, 6));
            HoldDummies(new Vec3?[] { V(12, 1.0, 10), V(4, 1.0, -6), V(-12, 1.0, -11) });
            if (!Game.Inputs.TryGetValue(1, out var hi) || !hi.CamOrigin.IsFinite())
                HostInput(V(0, -0.1, -1), 0, host.Position + V(0.6, 1.1, 3.0));
            PlayerBody? cp = null;
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Key != 1 && !Game.Roster.IsBot(kv.Key) && kv.Value is PlayerBody pb && pb.Valid)
                    cp = pb;
            var heard = ClientHeard();
            _sfxAllT += dt;
            if (_sfxAllT > 150.0)
            {
                Verdict(new List<string> { GdFormat.F("timeout (phase %d, client %s)", (long)_ph, cp != null ? "in" : "never joined") });
                return;
            }
            if (cp != null && _ph > 0)
            {
                if (!IsOut(cp.PeerId))
                {
                    Place(cp, V(4, 1.0, 6));
                    cp.Rotation = System.Numerics.Quaternion.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI * 0.5));
                }
                LabRttMs[cp.PeerId] = 0.0;
            }
            int H(IReadOnlyDictionary<string, int> d, string k) => d.TryGetValue(k, out var n) ? n : 0;
            switch (_ph)
            {
                case 0:   // wait for the client's body, then for its reports to start
                    if (cp == null || heard.Count == 0 || t < 3.0)
                        return;
                    Revive(cp, 1);
                    LabM["client_is_peer"] = !Game.Roster.IsBot(cp.PeerId);
                    break;
                case 1:   // let its state settle, then snapshot both tallies
                    if (t < 1.0)
                        return;
                    _sfxBase = new Dictionary<string, int>();
                    foreach (var kv in heard) _sfxBase[kv.Key] = kv.Value;
                    Heard.Clear();
                    break;
                case 2:   // the host paints the client out with the MARKER (hit, hit, out)
                {
                    if (t < 0.3)
                        return;
                    if (_n >= 2)
                        Ps(cp!.PeerId).Hp = 5.0;
                    ShotAt(host, "marker", cp!.Position);
                    _n++;
                    _t = 0.0;
                    if (_n < 3)
                        return;
                    break;
                }
                case 3:   // another player reloading near it (e2)
                    if (t < 0.5)
                        return;
                    Ps(_labD[1].PeerId).Rl = 1.0;
                    break;
                case 4:   // the client back in; it takes the host out with the SLUGGER
                    if (t < 2.5)
                        return;
                    Revive(cp!, 1);
                    Place(cp!, V(4, 1.0, 6));
                    Ps(1).Hp = 30.0;
                    ShotAt(cp!, "slugger", host.Position);
                    LabM["host_out"] = IsOut(1);
                    break;
                case 5:   // the last reports
                {
                    if (t < 2.5)
                        return;
                    var b = _sfxBase ?? new Dictionary<string, int>();
                    var cl = new Dictionary<string, int>();
                    foreach (var ev in new[] { "pnt_marker", "pnt_slugger", "pnt_hit", "pnt_head", "pnt_confirm", "pnt_out", "pnt_reload", "splat" })
                        cl[ev] = H(heard, ev) - H(b, ev);
                    LabM["client_heard"] = string.Join(",", cl.Keys) + "=" + string.Join(",", cl.Values);
                    var hs = new Dictionary<string, int>();
                    foreach (var ev in new[] { "pnt_marker", "pnt_slugger", "pnt_hit", "pnt_confirm", "pnt_out" })
                        hs[ev] = Tal(ev);
                    LabM["host_heard"] = string.Join(",", hs.Keys) + "=" + string.Join(",", hs.Values);
                    var f = new List<string>();
                    if (!(LabM.TryGetValue("client_is_peer", out var cip) && cip is bool cb && cb))
                        f.Add("the client isn't a real network peer");
                    if (cl["pnt_marker"] < 1) f.Add("the client didn't hear the host's MARKER");
                    if (cl["pnt_out"] != 1) f.Add("the client's out sting: " + cl["pnt_out"]);
                    if (cl["pnt_confirm"] != 1) f.Add("the client's kill confirm: " + cl["pnt_confirm"]);
                    if (cl["pnt_hit"] != 0 || cl["pnt_head"] != 0) f.Add("the client heard the host's hit markers");
                    if (cl["pnt_slugger"] != 0) f.Add("the client heard its own SLUGGER echoed back");
                    if (cl["pnt_reload"] < 1) f.Add("the client didn't hear the other player reload");
                    if (cl["splat"] < 1) f.Add("no splat at the client going out");
                    if (!(LabM.TryGetValue("host_out", out var ho) && ho is bool hb && hb)) f.Add("the client's SLUGGER shot didn't take the host out");
                    if (hs["pnt_slugger"] < 1) f.Add("the host didn't hear the client's SLUGGER");
                    if (hs["pnt_hit"] < 1 || hs["pnt_confirm"] != 1) f.Add(GdFormat.F("the host's own hit / confirm: %d / %d", (long)hs["pnt_hit"], (long)hs["pnt_confirm"]));
                    if (hs["pnt_out"] != 1) f.Add("the host's out sting: " + hs["pnt_out"]);
                    Verdict(f);
                    return;
                }
            }
            _ph++;
            _t = 0.0;
        }
    }
}
