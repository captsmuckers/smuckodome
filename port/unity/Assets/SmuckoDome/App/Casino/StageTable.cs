using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/stage.gd (P4-CAS-25): the KARAOKE stage. Step on it and your voice reaches the whole room (a
    /// range boost, <see cref="Boost"/>: S-VOICE applies it, Unity has no voice yet), a SING! pop over your head, the
    /// spotlight on for everyone with the casino; while anyone sings a tomato bucket by the stage keeps 3 pies for the
    /// audience. No lyrics on screen. (The Regulars are gone: the owner, 2026-12-04.)
    /// </summary>
    public sealed class StageTable : CasinoTable
    {
        public const double BoostRange = 30.0;
        public const int PieN = 3;
        public override string Id => "stage";
        /// <summary>Server: who is singing now; pid -> the voice range boost (0 = gone back to normal: S-VOICE reads it).</summary>
        public readonly GdDict<int, bool> Singers = new GdDict<int, bool>();
        public readonly GdDict<int, double> Boost = new GdDict<int, double>();
        public int Songs;
        readonly List<int> _piePile = new List<int>();
        double _pieT;
        /// <summary>Client: someone is on stage (the spotlight is on).</summary>
        public bool On;
        public Light? Spot;

        public static bool OnStage(Vec3 pos)
        {
            var d = pos - L.At(CasinoRoom.Stage);
            return Math.Abs(d.X) < CasinoRoom.StageSize.X * 0.5f && Math.Abs(d.Z) < CasinoRoom.StageSize.Z * 0.5f && d.Y > 0.2f && d.Y < 2.5f;
        }

        /// <summary>stage.gd:28-40 build: a step up, the tomato bucket, the spotlight (where something draws).</summary>
        public override void Build()
        {
            var st = CasinoRoom.Stage;
            var sz = CasinoRoom.StageSize;
            // stage.gd:30 echo_zone: voices on the stage get a hall echo (the lobby mode owns it)
            Casino.Mode.EchoZone(L.At(st + new Vec3(0, 1.5f, 0)), new Vec3(sz.X, 3.0f, sz.Z), 0.7);
            Bld.Box(Root, new Vec3(2.0f, 0.2f, 0.5f), L.At(st + new Vec3(0, 0.1f, sz.Z * 0.5f + 0.25f)), new Rgba(0.22f, 0.2f, 0.26f)).Unseen();
            CasinoRoom.StageStep(Root, L.At(st + new Vec3(0, 0, sz.Z * 0.5f + 0.25f)));
            Bld.Cyl(Root, 0.3, 0.5, L.At(st + new Vec3(sz.X * 0.5f + 0.6f, 0.25f, sz.Z * 0.5f + 0.4f)), new Rgba(0.75f, 0.75f, 0.8f));
            if (Bld.Draws && !Casino.Game.Roster.Dedicated)
            {
                var go = new GameObject("StageSpot");
                go.transform.SetParent(Root, false);
                var from = L.At(st + new Vec3(0, 4.5f, 3.0f)).ToUnity();
                var to = L.At(st + new Vec3(0, 0.4f, 0)).ToUnity();
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                Spot = go.AddComponent<Light>();
                Spot.type = LightType.Spot;
                Spot.color = new Color(1, 0.9f, 0.8f);
                Spot.intensity = 0f;
                Spot.range = 8f;
                Spot.spotAngle = 44f;
            }
        }

        /// <summary>stage.gd:45-70 tick (server).</summary>
        public override void Tick(double dt)
        {
            var now = new GdDict<int, bool>();
            foreach (var p in Casino.InsidePlayers())
                if (OnStage(p.Position))
                    now[p.PeerId] = true;
            foreach (var pid in now.Keys())
                if (!Singers.ContainsKey(pid))
                {
                    SetBoost(pid, BoostRange);
                    Songs++;
                    Casino.PopHead(pid, "SING!", Casino.PopPink, 1.2);   // (on stage: the whole room hears you)
                }
            foreach (var pid in Singers.Keys())
                if (!now.ContainsKey(pid))
                    SetBoost(pid, 0.0);
            if (now.Count != Singers.Count)
                Casino.ToLoaded(new CasinoStageMsg { On = now.Count > 0 }, Delivery.Reliable);
            Singers.Clear();
            foreach (var pid in now.Keys())
                Singers[pid] = true;
            if (Singers.Count > 0)
            {
                _pieT -= dt;
                if (_pieT <= 0.0)
                {
                    _pieT = 3.0;
                    StockPies(L.At(CasinoRoom.Stage + new Vec3(CasinoRoom.StageSize.X * 0.5f + 0.6f, 0.6f, CasinoRoom.StageSize.Z * 0.5f + 0.4f)), PieN, 0.15);
                }
            }
        }

        /// <summary>mode.gd:666-678 stock_pies (casino props: the casino zone).</summary>
        void StockPies(Vec3 at, int n, double spread)
        {
            _piePile.RemoveAll(id => !(Casino.Game.Entities.TryGetValue(id, out var e) && e != null && e.Valid));
            var g = Casino.Game.Rng;
            while (_piePile.Count < n)
            {
                var pie = Casino.SpawnProp(at + new Vec3((float)g.RandfRange(-spread, spread), 0.4f, (float)g.RandfRange(-0.6, 0.6)), new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.28, ["height"] = 0.1, ["color"] = new List<object?> { 0.8, 0.6, 0.3 } },
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.24, ["height"] = 0.1, ["offset"] = new List<object?> { 0.0, 0.08, 0.0 },
                            ["color"] = new List<object?> { 1.0, 0.97, 0.9 }, ["nocol"] = true },
                    },
                    ["mass"] = 1.5, ["fragility"] = 0.0, ["splat"] = true, ["name"] = "", ["bounce"] = 0.0,
                });
                _piePile.Add(pie.Eid);
            }
        }

        /// <summary>stage.gd:73-78 teardown: every singer's voice back to normal.</summary>
        public override void Teardown()
        {
            foreach (var pid in Singers.Keys())
                SetBoost(pid, 0.0);
            Singers.Clear();
        }

        /// <summary>stage.gd:52 / :57 / :77 mode.voice_range_boost: the whole room hears a singer.</summary>
        void SetBoost(int pid, double b)
        {
            Boost[pid] = b;
            Casino.Mode.VoiceRangeBoost(pid, b);
        }

        public override void OnJoin(int pid) => Casino.ToPeer(pid, new CasinoStageMsg { On = Singers.Count > 0 }, Delivery.Reliable);

        /// <summary>stage.gd:85-89 _c_state (client): the spotlight.</summary>
        public void OnState(CasinoStageMsg m)
        {
            On = m.On;
            if (Spot != null)
                CalmSpot.On(Spot, m.On ? 6f : 0f);
        }
    }

    /// <summary>Brings a lamp to its level over 1.2 seconds, up or down.</summary>
    sealed class CalmSpot : UnityEngine.MonoBehaviour
    {
        UnityEngine.Light _l = null!;
        float _want, _rate;

        public static void On(UnityEngine.Light l, float want)
        {
            var c = l.TryGetComponent<CalmSpot>(out var had) ? had : l.gameObject.AddComponent<CalmSpot>();
            c._l = l;
            c._want = want;
            c._rate = UnityEngine.Mathf.Max(0.01f, UnityEngine.Mathf.Abs(want - l.intensity)) / 1.2f;
        }

        void Update() => _l.intensity = UnityEngine.Mathf.MoveTowards(_l.intensity, _want, _rate * UnityEngine.Time.deltaTime);
    }
}
