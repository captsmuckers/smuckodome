using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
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
    /// and the jukeboxes. Since 2026-12-20 most of them are in THE LOUNGE, LILITH'S own room (CasinoRoom.Lounge.cs): her bar's
    /// five stools, three stools at the drink ledge on the south wall (once the counter return's), THE SNUG's red velvet booth
    /// (four places), three velvet armchairs round the royal table (once the casino's jukebox corner); two pairs in the Back
    /// Room. Aim at a seat and LEFT-CLICK (the seat is a machine-button PLAY zone): you sit (the casino's own seat, S-SEAT);
    /// {jump} stands you up in front of it. Seated you can still order (talk to her), hold a drink and sip it. It isn't a
    /// gambling seat, so it isn't guarded (CasinoFair.OpenTables): a slap knocks you off your stool, the hijinks spot. Two
    /// jukeboxes: the casino's and the lounge's: LEFT-CLICK (or {use}) anywhere on the cabinet = the next song of that room's
    /// playlist ("Arroz Con Pollo" first, "Just As Soon" first) for everyone in the room: the server keeps the song, so the room
    /// hears the same one. (2026-12-21, the owner: "i couldn't interact with the jukebox". The click did work, but aiming at it
    /// showed nothing, a press moved nothing, the song crossfaded in slowly, a second press within 6 s was ignored, and the
    /// casino's had one song, which it started again. Now AimGlow lights it up, JukeLook changes the record, the song cuts in at
    /// once, and each has a playlist.) The chairs' and booth's colliders are here; their looks are CasinoRoom's decor.
    /// </summary>
    public sealed class LoungeTable : CasinoTable
    {
        public const string Tid = "lounge";
        public override string Id => Tid;
        /// <summary>The casino's jukebox (room space; the casino floor's east wall, north of the lounge's doorway's... south).</summary>
        public static readonly Vec3 Juke = new Vec3(14.62f, 0, 9.85f);
        /// <summary>THE LOUNGE's jukebox (room space; its west wall, south of the doorway, facing in).</summary>
        public static readonly Vec3 Juke2 = new Vec3(CasinoRoom.LoungeX0 + 0.38f, 0, 5.0f);
        /// <summary>Seconds between songs at a jukebox (Core's JukeGap, Godot's, was 6: a second press did nothing).</summary>
        public const double JukeWait = 0.9;
        /// <summary>The press's crossfade (s).</summary>
        const double JukeFade = 0.2;
        JukeLook? _look, _look2;
        /// <summary>The jukebox model (ThirdPartySetup.Props) and its height.</summary>
        public const string JukeModel = "bar/jukebox";
        const float JukeH = 1.6f;
        /// <summary>THE SNUG in the lounge: the booth pair's z (north and south benches) and the table's middle x.</summary>
        public const float SnugN = -4.35f, SnugS = -1.75f, SnugX = CasinoRoom.LoungeX1 - 1.35f;
        /// <summary>The royal table the armchairs are round (room space).</summary>
        public static readonly Vec3 Royal = new Vec3(18.0f, 0, -3.0f);
        /// <summary>The drink ledge on the lounge's south wall (room x from / to, its top's height).</summary>
        public const float LedgeX0 = 21.3f, LedgeX1 = 24.3f, LedgeH = 1.05f;

        /// <summary>A seat's floor point (room space) and where standing up puts you (from it).</summary>
        public sealed class SeatAt
        {
            public string Kind = "";
            public Vec3 At, Out;
            public float Yaw, H;
        }

        /// <summary>LILITH'S five stools along her counter (room z).</summary>
        public static readonly float[] StoolZ = { 0.2f, 1.1f, 2.0f, 2.9f, 3.8f };

        static List<SeatAt>? _seats;
        double _jukeCd, _jukeCd2, _syncT;
        /// <summary>The lounge's song now (an index into its playlist, AudioSystem.Playlist("lounge"): the server's, every client in
        /// the lounge plays it).</summary>
        public int LoungeSong;
        /// <summary>The casino floor's song now (the "casino" playlist's).</summary>
        public int CasinoSong;
        string _sent = "";
        public int Sat, Stood, Songs, LoungeSongs, RefusedN;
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
            float sx = CasinoRoom.BarX - CasinoRoom.BarD * 0.5f - 0.85f;
            foreach (var z in StoolZ)
                at.Add((new Vec3(sx, 0, z), new Vec3(-0.75f, 0, 0)));
            foreach (var x in new[] { 21.8f, 22.8f, 23.8f })
                at.Add((new Vec3(x, 0, CasinoRoom.LoungeZ1 - 0.85f), new Vec3(0, 0, -0.75f)));
            foreach (var x in new[] { SnugX - 0.6f, SnugX + 0.6f })
            {
                at.Add((new Vec3(x, 0, SnugN), new Vec3(SnugX - 1.8f - x, 0, 0)));
                at.Add((new Vec3(x, 0, SnugS), new Vec3(SnugX - 1.8f - x, 0, 0)));
            }
            at.Add((Royal + new Vec3(0, 0, -1.05f), new Vec3(1.0f, 0, 0.1f)));
            at.Add((Royal + new Vec3(0, 0, 1.05f), new Vec3(1.0f, 0, -0.1f)));
            at.Add((Royal + new Vec3(-1.05f, 0, 0), new Vec3(0, 0, 1.05f)));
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
                    if (Bld.Draws && (s.At.X < CasinoRoom.LoungeX0 || Bld.Model(Root, "lounge/armchair", L.At(s.At), new Vec3(0, 1.05f, 0), s.Yaw) == null))
                        CasinoRoom.ClubChair(Root, L.At(s.At), s.Yaw);   // (the lounge's: SimViz's red velvet armchair where it's installed)
                }
                else if (s.Kind == "stool" && Bld.Draws)
                    CasinoRoom.Stool(Root, L.At(s.At), s.Yaw);
            }
            float blen = CasinoRoom.LoungeX1 - (SnugX - 1.35f);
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
            Bld.Collider(Root, new Vec3(0.7f, 0.6f, 0.7f), L.At(Royal + new Vec3(0, 0.3f, 0)));
            // the drink ledge on the lounge's south wall (its three stools face it)
            float lx = (LedgeX0 + LedgeX1) * 0.5f, lz = CasinoRoom.LoungeZ1 - 0.17f;
            Bld.Collider(Root, new Vec3(LedgeX1 - LedgeX0, LedgeH, 0.34f), L.At(new Vec3(lx, LedgeH * 0.5f, lz)));
            if (Bld.Draws)
            {
                CasinoRoom.LowTable(Root, L.At(new Vec3(SnugX + 0.1f, 0, tz)), 0.76f, 0.4f, blen - 0.3f);
                if (SmuckoDome.Game.World.Build.Model(Root, "lounge/royal_table", L.At(Royal), new Vec3(0, 0.62f, 0), 0.0) == null)
                    CasinoRoom.LowTable(Root, L.At(Royal), 0.6f, 0.38f);
                Bld.Box(Root, new Vec3(LedgeX1 - LedgeX0 + 0.06f, 0.06f, 0.4f), L.At(new Vec3(lx, LedgeH - 0.03f, lz - 0.03f)), CasinoRoom.CounterTop, default, false);
                foreach (float bx in new[] { LedgeX0 + 0.3f, lx, LedgeX1 - 0.3f })
                    Bld.Box(Root, new Vec3(0.05f, 0.3f, 0.05f), L.At(new Vec3(bx, LedgeH - 0.2f, lz + 0.12f)), CasinoRoom.BarBrass, new Vec3(-35, 0, 0), false);
            }
            var o = L.At(Juke);
            Bld.Collider(Root, new Vec3(0.62f, 1.75f, 1.0f), o + new Vec3(0, 0.875f, 0));
            // (2026-12-21, the owner: no NEXT button: aim at the jukebox itself and interact, LEFT-CLICK or {use}, as every
            // machine. An invisible button makes its PLAY zone, PlayZone's whole cabinet)
            Btn.Add(this, "j0.play", Root, WorldButtonPose.Face(o + new Vec3(-0.33f, 0.9f, 0), new Vec3(-1, 0, 0), Vec3.UnitY),
                new ButtonOptions { Visual = false, Size = new Vec3(0.6f, 0.05f, 0.9f), Label = "" });
            var o2 = L.At(Juke2);
            Bld.Collider(Root, new Vec3(0.62f, 1.75f, 1.0f), o2 + new Vec3(0, 0.875f, 0));
            Btn.Add(this, "j1.play", Root, WorldButtonPose.Face(o2 + new Vec3(0.33f, 0.9f, 0), new Vec3(1, 0, 0), Vec3.UnitY),
                new ButtonOptions { Visual = false, Size = new Vec3(0.6f, 0.05f, 0.9f), Label = "" });
            if (Bld.Draws)
            {
                // the jukeboxes: the model (Assets/ThirdParty, bar/jukebox: the diner kit's Wurlitzer-style Starlane), the casino's
                // facing the casino floor, the lounge's facing into the lounge, clicked anywhere on the cabinet; else
                // code-made cabinets
                UnityEngine.GameObject? cab = Bld.Model(Root, JukeModel, o + new Vec3(0.04f, 0, 0), new Vec3(0, JukeH, 0), CasinoRoom.KitFaceCustomers);
                float win = cab != null ? 0.2f : 0.31f;   // (the window's glass, out from the cabinet's middle)
                if (cab == null)
                    cab = Bld.Box(Root, new Vec3(0.6f, 1.25f, 0.98f), o + new Vec3(0, 0.625f, 0), CasinoRoom.Wood, default, false);
                _look = JukeLook.Make(Root, o + new Vec3(-win + 0.04f, 1.2f, 0), new Vec3(-1, 0, 0), 0.2f);
                Btn.Glows[Id + "|j0"] = AimGlow.Make(Root, (o + new Vec3(-0.9f, 1.3f, 0)).ToUnity(), 0.6f, cab);
                // (2026-12-21: no word over it: a neon note on the wall says it)
                new SmuckoDome.Game.World.Signs.SignKit(Root, 7301).Neon("note", (L.At(new Vec3(L.Half.X - 0.03f, JukeH + 0.35f, Juke.Z))).ToUnity(), UnityEngine.Vector3.left, 0.85f);
                UnityEngine.GameObject? cab2 = Bld.Model(Root, JukeModel, o2 + new Vec3(-0.04f, 0, 0), new Vec3(0, JukeH, 0), CasinoRoom.KitFaceStaff);
                bool real2 = cab2 != null;
                if (cab2 == null)
                {
                    // (the lounge's without the pack: a black lacquered cabinet with a blood-red glowing face)
                    cab2 = Bld.Box(Root, new Vec3(0.6f, 1.3f, 0.98f), o2 + new Vec3(0, 0.65f, 0), CasinoRoom.CounterTop, default, false);
                    CasinoRoom.Glow(Root, new Vec3(0.02f, 0.5f, 0.7f), o2 + new Vec3(0.31f, 1.0f, 0), CasinoRoom.BloodRed, 1.4f);
                }
                _look2 = JukeLook.Make(Root, o2 + new Vec3(real2 ? 0.16f : 0.33f, 1.2f, 0), new Vec3(1, 0, 0), 0.2f);
                Btn.Glows[Id + "|j1"] = AimGlow.Make(Root, (o2 + new Vec3(0.9f, 1.3f, 0)).ToUnity(), 0.6f, cab2);
            }
        }

        public override List<string>? HowTo => Help.Tables.TryGetValue(Id, out var h)
            ? h.How.ConvertAll(l => l.Contains("JUKEBOX") ? "The JUKEBOX, here and out on the casino floor: {grab} it and the next record plays for everyone in the room." : l) : null;

        public override string PlayName() => "THE LOUNGE";

        /// <summary>lounge.gd:205-207 play_label: what the crosshair says over a seat / the jukebox ("[LMB] Sit").</summary>
        public override string? PlayLabel(string place) => place == "j0" || place == "j1" ? "" : "{grab} Sit";   // (the jukeboxes: no prompt, the aim highlight is the cue)

        /// <summary>Sitting down, and the jukebox (its own sound): no click. Several may press a jukebox at once.</summary>
        public override bool QuietEnter(string place) => true;
        public override bool SharedPlace(string place) => place == "j0" || place == "j1";

        /// <summary>lounge.gd:190-202 play_zone: a seat's whole chair or stool; the jukebox's whole cabinet.</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            if (place == "j0" || place == "j1")
            {
                yield return (L.At(place == "j0" ? Juke : Juke2) + new Vec3(0, 0.9f, 0), new Vec3(0.66f, 1.8f, 1.04f), 0f);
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
            _jukeCd2 = LR.JukeTick(_jukeCd2, dt);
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
                else if (e.Place == "j1")
                    NextLoungeSong(pid);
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
            if (bid == "j0.play")
                NextSong(pid);
            else if (bid == "j1.play")
                NextLoungeSong(pid);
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
            _jukeCd = JukeWait;
            Songs++;
            CasinoSong = (CasinoSong + 1) % Math.Max(1, AudioSystem.PlaylistLength(FloorMusic));
            Casino.Game.Sfx("click", L.At(Juke) + new Vec3(-0.3f, 1.0f, 0), 0.6, 0.7);
            Bcast("_c_juke", (long)pid, (long)CasinoSong);
            return "";
        }

        /// <summary>The lounge's jukebox: "" = the lounge's next song (in its playlist's order, round again after the last) for
        /// everyone in the lounge, "wait" = too soon (its own cooldown, as the casino's).</summary>
        public string NextLoungeSong(int pid)
        {
            string r = LR.NextSong(ref _jukeCd2);
            if (r != "")
            {
                RefusedN++;
                return r;
            }
            _jukeCd2 = JukeWait;
            LoungeSongs++;
            int n = Math.Max(1, SmuckoDome.Game.Audio.AudioSystem.PlaylistLength(LoungeMusic));
            LoungeSong = (LoungeSong + 1) % n;
            Casino.Game.Sfx("click", L.At(Juke2) + new Vec3(0.3f, 1.0f, 0), 0.6, 0.7);
            Bcast("_c_juke2", (long)pid, (long)LoungeSong);
            return "";
        }

        /// <summary>THE LOUNGE's music set (audio/music.txt "lounge": "Just As Soon" first).</summary>
        public const string LoungeMusic = "lounge";
        /// <summary>The casino floor's (audio/music.txt "casino": "Arroz Con Pollo" first; it plays until somebody presses).</summary>
        public const string FloorMusic = "casino";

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

        public override void OnJoin(int pid)
        {
            ToPeerMsg(pid, "_c_sit", Now());
            ToPeerMsg(pid, "_c_juke", 0L, (long)CasinoSong);
            ToPeerMsg(pid, "_c_juke2", 0L, (long)LoungeSong);
        }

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
            else if (op == "_c_juke" && a.Count >= 2)
            {
                CasinoSong = (int)I(a[1]);
                Heard(FloorMusic, CasinoSong, I(a[0]) != 0, _look);
            }
            else if (op == "_c_juke2" && a.Count >= 2)
            {
                LoungeSong = (int)I(a[1]);
                Heard(LoungeMusic, LoungeSong, I(a[0]) != 0, _look2);
            }
        }

        /// <summary>Client: a room's song (every client keeps it; its music set plays it while you're in there), pressed now or as it
        /// was when I came; its jukebox shows it.</summary>
        void Heard(string set, int song, bool pressed, JukeLook? look)
        {
            if (pressed)
                SongsHeard++;
            if (look != null && pressed)
                look.Flip(song);
            else if (look != null)
                look.Song(song);
            if (!Casino.Game.Roster.Dedicated)
                AudioSystem.SetSong(set, song, JukeFade);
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
