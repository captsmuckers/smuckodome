using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using LR = SmuckoDome.Core.Casino.LoungeRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/lounge.gd (P4-CAS-40, over Core <see cref="LoungeRules"/>): every seat in the casino you can sit in,
    /// and the jukebox. EARL'S stools (five along the drink rail, three at the counter's north return), THE SNUG's booth
    /// (four places), the jukebox corner's three club chairs, two pairs in the Back Room. Aim at a seat and LEFT-CLICK (the
    /// seat is a machine-button PLAY zone): you sit (the casino's own seat, S-SEAT); {jump} stands you up in front of it.
    /// Seated you can still order from the rail, hold a drink and sip it. It isn't a gambling seat, so it isn't guarded
    /// (CasinoFair.OpenTables): a slap knocks you off your stool, the hijinks spot. The jukebox: LEFT-CLICK it and the music
    /// moves on for everyone inside. The chairs' and booth's colliders are here; their looks are CasinoRoom's decor
    /// (stools, club chairs, the booth, the tables), the jukebox's dressing is the PC's view.
    /// </summary>
    public sealed class LoungeTable : CasinoTable
    {
        public const string Tid = "lounge";
        public override string Id => Tid;
        public static readonly Vec3 Juke = new Vec3(14.62f, 0, 9.85f);
        /// <summary>The jukebox model (ThirdPartySetup.Props) and its height.</summary>
        public const string JukeModel = "bar/jukebox";
        const float JukeH = 1.6f;
        public const float SnugN = -6.25f, SnugS = -3.75f, SnugX = 13.65f;

        /// <summary>A seat's floor point (room space) and where standing up puts you (from it).</summary>
        public sealed class SeatAt
        {
            public string Kind = "";
            public Vec3 At, Out;
            public float Yaw, H;
        }

        static List<SeatAt>? _seats;
        double _jukeCd, _syncT;
        string _sent = "";
        public int Sat, Stood, Songs, RefusedN;
        /// <summary>Client: who sits where (pid -&gt; seat), as the server sent it; jukebox skips heard here.</summary>
        public readonly GdDict<int, int> Sitters = new GdDict<int, int>();
        readonly HashSet<int> _posed = new HashSet<int>();
        public int SongsHeard;

        /// <summary>lounge.gd:48-72 seats(): positions here, the kinds / yaws / heights from Core (the same order).</summary>
        public static List<SeatAt> Seats()
        {
            if (_seats != null)
                return _seats;
            var core = LR.Seats();
            var at = new List<(Vec3 At, Vec3? Out)>();
            foreach (var z in new[] { -0.7f, 0.6f, 1.9f, 3.2f, 4.5f })
                at.Add((new Vec3(10.35f, 0, z), new Vec3(-0.75f, 0, 0)));
            foreach (var x in new[] { 11.8f, 12.75f, 13.7f })
                at.Add((new Vec3(x, 0, CasinoRoom.BarZ0 - 0.55f), new Vec3(0, 0, -0.75f)));
            foreach (var x in new[] { 13.05f, 14.25f })
            {
                at.Add((new Vec3(x, 0, SnugN), new Vec3(11.85f - x, 0, 0)));
                at.Add((new Vec3(x, 0, SnugS), new Vec3(11.85f - x, 0, 0)));
            }
            at.Add((new Vec3(12.9f, 0, 8.8f), new Vec3(-1.0f, 0, -0.1f)));
            at.Add((new Vec3(12.9f, 0, 10.95f), new Vec3(-1.0f, 0, 0.1f)));
            at.Add((new Vec3(11.8f, 0, 9.85f), new Vec3(0, 0, -1.05f)));
            foreach (var o in new[] { new Vec3(-3.7f, 0, 28.7f), new Vec3(-5.1f, 0, 29.45f), new Vec3(-14.1f, 0, 13.25f), new Vec3(-14.15f, 0, 14.6f) })
                at.Add((o, null));
            var s = new List<SeatAt>();
            for (int i = 0; i < core.Count; i++)
            {
                float y = (float)(core[i].Yaw * Math.PI / 180.0);
                s.Add(new SeatAt
                {
                    Kind = core[i].Kind, At = at[i].At, Yaw = (float)core[i].Yaw, H = (float)core[i].H,
                    Out = at[i].Out ?? new Vec3(-MathF.Sin(y), 0, -MathF.Cos(y)) * (float)LR.StandOut,
                });
            }
            _seats = s;
            return s;
        }

        public static Vec3 FacingOf(int i)
        {
            float y = Seats()[i].Yaw * MathF.PI / 180f;
            return new Vec3(-MathF.Sin(y), 0, -MathF.Cos(y));
        }

        /// <summary>lounge.gd:86-90 seat_xf: where a sitter's body is held (world).</summary>
        public static (Vec3 Pos, Quat Rot) SeatXf(int i)
        {
            var s = Seats()[i];
            return (L.At(s.At) + Vec3.UnitY * (s.H + (float)LR.SitUp) - FacingOf(i) * (float)LR.SitBack, Quat.CreateFromAxisAngle(Vec3.UnitY, s.Yaw * MathF.PI / 180f));
        }

        public override Vec3? StandSpot(int idx) => L.At(Seats()[idx].At) + Seats()[idx].Out + Vec3.UnitY * 1.0f;

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>lounge.gd:103-140 build: a SIT button (invisible: its PLAY zone) per seat, the chairs', the booth's and the
        /// tables' colliders (and their decor looks), the jukebox.</summary>
        public override void Build()
        {
            var all = Seats();
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                var top = L.At(s.At) + Vec3.UnitY * s.H;
                var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, s.Yaw * MathF.PI / 180f);
                Btn.Add(this, "c" + i + ".sit", Root, WorldButtonPose.Face(top - Vec3.UnitY * 0.06f, Vec3.UnitY, Vec3.Transform(-Vec3.UnitZ, rot)),
                    new ButtonOptions { Visual = false, Size = new Vec3(0.42f, 0.1f, 0.42f), Label = "SIT" });
                if (s.Kind == "club")
                {
                    Bld.Collider(Root, new Vec3(0.9f, 0.45f, 0.8f), L.At(s.At) + new Vec3(0, 0.225f, 0), s.Yaw);
                    if (Bld.Draws)
                        CasinoRoom.ClubChair(Root, L.At(s.At), s.Yaw);
                }
                else if (s.Kind == "stool" && Bld.Draws)
                    CasinoRoom.Stool(Root, L.At(s.At), s.Yaw);
            }
            float blen = L.Half.X - 12.3f;
            foreach (var (bz, yaw) in new[] { (SnugN, 180f), (SnugS, 0f) })
            {
                float back = bz + (yaw == 180f ? -0.33f : 0.33f);
                Bld.Collider(Root, new Vec3(blen, 0.48f, 0.56f), L.At(new Vec3(SnugX, 0.24f, bz)));
                Bld.Collider(Root, new Vec3(blen, 1.3f, 0.12f), L.At(new Vec3(SnugX, 0.65f, back)));
                if (Bld.Draws)
                    CasinoRoom.Booth(Root, L.At(new Vec3(SnugX, 0, bz)), yaw, blen);
            }
            float tz = (SnugN + SnugS) * 0.5f;
            Bld.Collider(Root, new Vec3(blen - 0.3f, 0.76f, 0.8f), L.At(new Vec3(SnugX + 0.1f, 0.38f, tz)));
            Bld.Collider(Root, new Vec3(0.7f, 0.5f, 0.7f), L.At(new Vec3(12.9f, 0.25f, 9.85f)));
            if (Bld.Draws)
            {
                CasinoRoom.LowTable(Root, L.At(new Vec3(SnugX + 0.1f, 0, tz)), 0.76f, 0.4f, blen - 0.3f);
                CasinoRoom.LowTable(Root, L.At(new Vec3(12.9f, 0, 9.85f)), 0.5f, 0.38f);
                CasinoRoom.Pendant(Root, L.C + new Vec3(SnugX + 0.15f, 0, tz), 1.95f, 0.24f);
                var sn = CasinoRoom.Neon(Root, "THE SNUG", L.C + new Vec3(L.Half.X - 0.05f, 2.75f, tz), 44, new Rgba(1.0f, 0.5f, 0.45f), -90f);   // (lounge.gd:152-153)
                if (SmuckoDome.Game.World.WorldText.Of(sn) is SmuckoDome.Game.World.WorldText sw)
                    sw.PixelSize = 0.008;
            }
            var o = L.At(Juke);
            Bld.Collider(Root, new Vec3(0.62f, 1.75f, 1.0f), o + new Vec3(0, 0.875f, 0));
            Btn.Add(this, "j0.next", Root, WorldButtonPose.Face(o + new Vec3(-0.33f, 0.9f, 0), new Vec3(-1, 0, 0), Vec3.UnitY), new ButtonOptions
            {
                Glyph = "NEXT", Label = "NEXT SONG", Color = new Rgba(1.0f, 0.35f, 0.5f), Size = new Vec3(0.17f, 0.05f, 0.17f), Round = true, GlyphH = 0.045,
            });
            if (Bld.Draws)
            {
                // the jukebox: the model (Assets/ThirdParty, bar/jukebox: the diner kit's Wurlitzer-style Starlane) facing the
                // room, its front just behind the NEXT button; else the code-made cabinet
                bool real = Bld.Model(Root, JukeModel, o + new Vec3(0.04f, 0, 0), new Vec3(0, JukeH, 0), CasinoRoom.KitFaceCustomers) != null;
                if (!real)
                    Bld.Box(Root, new Vec3(0.6f, 1.25f, 0.98f), o + new Vec3(0, 0.625f, 0), CasinoRoom.Wood, default, false);
                var jt = CasinoRoom.Neon(Root, "JUKEBOX", o + new Vec3(-0.32f - 0.03f, real ? JukeH + 0.12f : 1.6f, 0), 40, new Rgba(1.0f, 0.85f, 0.4f), -90f);   // (lounge.gd:185-186)
                if (SmuckoDome.Game.World.WorldText.Of(jt) is SmuckoDome.Game.World.WorldText jw)
                    jw.PixelSize = 0.0045;
            }
        }

        public override string PlayName() => "THE LOUNGE";

        /// <summary>lounge.gd:205-207 play_label: what the crosshair says over a seat / the jukebox ("[LMB] Sit").</summary>
        public override string? PlayLabel(string place) => place == "j0" ? "{grab} Next song  JUKEBOX" : "{grab} Sit";

        /// <summary>lounge.gd:190-202 play_zone: a seat's whole chair or stool; the jukebox's whole cabinet.</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            if (place == "j0")
            {
                yield return (L.At(Juke) + new Vec3(0, 0.9f, 0), new Vec3(0.66f, 1.8f, 1.04f), 0f);
                yield break;
            }
            if (!place.StartsWith("c", StringComparison.Ordinal) || !int.TryParse(place.Substring(1), out int i) || i < 0 || i >= Seats().Count)
                yield break;
            var s = Seats()[i];
            var sz = s.Kind == "stool" ? new Vec3(0.5f, s.H + 0.15f, 0.5f) : new Vec3(0.8f, 0.95f, 0.75f);
            yield return (L.At(s.At) + Vec3.UnitY * sz.Y * 0.5f, sz, s.Yaw);
        }

        /// <summary>lounge.gd:214-219 zone_useful: no "Sit" over the seat I'm in.</summary>
        public override bool ZoneUseful(string place) =>
            !(place.StartsWith("c", StringComparison.Ordinal) && Casino.Me.SeatTid == Id && int.TryParse(place.Substring(1), out int i) && Casino.Me.SeatIdx == i);

        /// <summary>lounge.gd:222-227 owner_of: a seat is its sitter's.</summary>
        public override long OwnerOf(string place)
        {
            if (!place.StartsWith("c", StringComparison.Ordinal) || !int.TryParse(place.Substring(1), out int i))
                return 0;
            return Casino.SeatedIn(Id, i)?.PeerId ?? 0;
        }

        // ------------------------------------------------------------------ server

        /// <summary>lounge.gd:230-256 tick: a click on a seat (or the jukebox) enters its place: sit there (play the next song);
        /// {jump} stands you up (in a machine from your seat, the first {jump} leaves that).</summary>
        public override void Tick(double dt)
        {
            _jukeCd = LR.JukeTick(_jukeCd, dt);
            foreach (var pid in Btn.Inside.Keys())
            {
                var e = Btn.Inside[pid];
                if (e.Tid != Id)
                    continue;
                Btn.Drop(pid);
                var p = Casino.PlayerOf(pid);
                if (p == null)
                    continue;
                if (e.Place == "j0")
                    NextSong(pid);
                else if (e.Place.StartsWith("c", StringComparison.Ordinal) && int.TryParse(e.Place.Substring(1), out int i))
                    SitDown(p, i);
            }
            foreach (var pid in Casino.Seats.Keys())
                if (Casino.Seats[pid].Tid == Id && (Casino.PressedOf(pid) & 1) != 0)
                {
                    if (Btn.InOf(pid) != null)
                    {
                        Btn.Drop(pid);
                        continue;
                    }
                    if (Casino.PlayerOf(pid) is IPlayer p)
                        Casino.Stand(p);
                }
            Sync(dt);
        }

        /// <summary>lounge.gd:259-274 sit_down: "" = seated; else seat / seated / busy / taken.</summary>
        public string SitDown(IPlayer p, int i)
        {
            string seatedTid = Casino.Seats.TryGetValue(p.PeerId, out var cur) ? cur.Tid : "";
            bool taken = Casino.SeatedIn(Id, i) != null;
            bool busy = p.Vehicle != null || (p is PlayerBody pb && pb.Knocked > 0.0);
            if (i < 0 || i >= Seats().Count)
                return "seat";
            if (seatedTid != "" && (seatedTid != Id || taken))
                return "seated";
            if (seatedTid != "")
                Casino.Stand(p, true);   // (from one lounge seat to another: just move over)
            if (busy)
            {
                RefusedN++;
                return "busy";
            }
            var (pos, rot) = SeatXf(i);
            if (!Casino.Sit(p, Id, i, pos, rot))
            {
                RefusedN++;
                return "taken";
            }
            Sat++;
            _syncT = 1.0;   // (everyone sees the pose now)
            return "";
        }

        public override void OnButton(int pid, string bid)
        {
            if (bid == "j0.next")
                NextSong(pid);
        }

        /// <summary>lounge.gd:283-291 next_song: "" = done, "wait" = too soon.</summary>
        public string NextSong(int pid)
        {
            string r = LR.NextSong(ref _jukeCd);
            if (r != "")
            {
                RefusedN++;
                return r;
            }
            Songs++;
            Casino.Game.Sfx("click", L.At(Juke) + new Vec3(-0.3f, 1.0f, 0), 0.6, 0.7);
            Bcast("_c_juke", (long)pid);
            return "";
        }

        public override void OnStand(int pid, int idx)
        {
            Stood++;
            _syncT = 1.0;
        }

        GdDict<string, object?> Now()
        {
            var d = new GdDict<string, object?>();
            foreach (var kv in Casino.Seats)
                if (kv.Value.Tid == Id)
                    d[kv.Key.ToString()] = (long)kv.Value.Idx;
            return d;
        }

        void Sync(double dt)
        {
            _syncT += dt;
            if (_syncT < 0.2)
                return;
            _syncT = 0.0;
            var now = Now();
            string key = GdJson.Stringify(now);
            if (key == _sent)
                return;
            _sent = key;
            Bcast("_c_sit", now);
        }

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_sit", Now());

        // ------------------------------------------------------------------ client

        public override void OnMsg(string op, List<object?> a)
        {
            if (op == "_c_sit" && a[0] is GdDict<string, object?> d)
            {
                Sitters.Clear();
                foreach (var kv in d)
                    if (int.TryParse(kv.Key, out int pid))
                        Sitters[pid] = (int)I(kv.Value);
            }
            else if (op == "_c_juke")
            {
                var me = Casino.PlayerOf(Casino.Game.Net.MyId);
                if (me == null || !L.Inside(me.Position))
                    return;
                SongsHeard++;
                if (!Casino.Game.Roster.Dedicated)
                    AudioSystem.SkipTrack();
            }
        }

        /// <summary>lounge.gd:334-349: everyone seated in a lounge seat plays the sit pose (anim_override "sit").</summary>
        public override void ClientTick(double dt)
        {
            foreach (var pid in new List<int>(_posed))
            {
                var p = Casino.PlayerOf(pid);
                if (!Sitters.ContainsKey(pid) || p == null)
                {
                    if (p != null && p.Meta.TryGetValue("anim_override", out var ao) && ao as string == "sit")
                        p.Meta.Remove("anim_override");
                    _posed.Remove(pid);
                }
            }
            foreach (var pid in Sitters.Keys())
            {
                var p = Casino.PlayerOf(pid);
                if (p != null && !p.Meta.ContainsKey("anim_override"))
                {
                    p.Meta["anim_override"] = "sit";
                    _posed.Add(pid);
                }
            }
        }

        /// <summary>lounge.gd:352-360 seat_prompt (the drink in your hands: the bar's mug chip).</summary>
        public override string SeatPrompt(IPlayer me)
        {
            if (Btn.At != null)
                return "-";
            int mug = Casino.MyMug;
            return mug == 1 ? "{use} sip   {jump} stand up" : (mug == 2 ? "{use} scratch   {jump} stand up" : "{jump} stand up");
        }
    }
}
