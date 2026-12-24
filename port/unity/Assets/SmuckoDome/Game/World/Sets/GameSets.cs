using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>
    /// Where a minigame takes place (2026-12-23, the owner's grown-up settings): eight sets shared by many games. A game builds its level as
    /// ever (boxes, colliders, sizes: nothing here changes one); then <see cref="Dress"/> looks its id up in <see cref="Table"/> and puts the
    /// set over it: a surface on the ground, something real in place of the field's walls and cover, what stands behind them, sky, fog
    /// and light. Only where something draws: a server and the tests never come here. A game with no row looks as it did.
    /// </summary>
    public static class GameSets
    {
        /// <summary>A game's row: its set's light, how much brighter the picture is made (ArtLook), and what puts the set up.</summary>
        public sealed class Row
        {
            public readonly SetLight Light;
            public readonly Action<SetStage> Build;
            /// <summary>For a game that builds the rest once it knows its players (<see cref="GameSets.Later"/>).</summary>
            public readonly Action<SetStage>? Later;
            public Row(SetLight light, Action<SetStage> build, Action<SetStage>? later = null) { Light = light; Build = build; Later = later; }
        }

        public static readonly Dictionary<string, Row> Table = new Dictionary<string, Row>
        {
            ["driveway_avalanche"] = new Row(Scrapyard.Night, Scrapyard.Avalanche),
            ["sprinkler_jump"] = new Row(Scrapyard.Night, Scrapyard.Sprinkler),
            ["bumper"] = new Row(Scrapyard.Night, Scrapyard.Bumper),
            ["siege"] = new Row(Scrapyard.Night, Scrapyard.Siege),
            ["driveway_hockey"] = new Row(ParkingGarage.Strip, ParkingGarage.Hockey),
            ["fuse_box"] = new Row(ParkingGarage.Strip, ParkingGarage.FuseBox),
            ["tug"] = new Row(Foundry.Heat, Foundry.Tug),
            ["bridge"] = new Row(Foundry.Heat, Foundry.Bridge),
            ["patio_panic"] = new Row(Club.Night, Club.PatioPanic),
            ["lawn_chairs"] = new Row(Club.Night, Club.LawnChairs),
            ["bucket_brigade"] = new Row(Club.Night, Club.BucketBrigade),
            // (cookout_line brings its own: CookoutLineMode.Configure)
            ["big_rick"] = new Row(Club.Night, Club.BigRick),
            ["yard_sale"] = new Row(Warehouse.Strip, PawnShop.Shop),
            ["prop_hunt"] = new Row(Warehouse.Strip, EvidenceRoom.Store, EvidenceRoom.Rooms),
            ["grandmas_nap"] = new Row(Warehouse.Strip, Warehouse.Nap),
            ["mow_your_stripes"] = new Row(CityStreets.Rain, CityStreets.Mow),
            ["lunch"] = new Row(CityStreets.Rain, CityStreets.Lunch),
            ["tltw"] = new Row(CityStreets.Rain, CityStreets.TeamRats),
            ["ltw"] = new Row(CityStreets.Rain, CityStreets.LineRats, CityStreets.LineRatsLanes),
            ["floor_is_lava"] = new Row(Foundry.Tower, Foundry.LavaTower),
            ["critter_court"] = new Row(FightingPit.Torch, FightingPit.Critters),
        };

        /// <summary><c>--sets=0</c>: the games as they were (to compare).</summary>
        public static readonly bool Off = Array.IndexOf(Environment.GetCommandLineArgs(), "--sets=0") >= 0;

        /// <summary>The game has built more of its level: that too gets its set.</summary>
        public static void Later(string id, Transform mode)
        {
            if (Off || !World.Build.Draws || !Table.TryGetValue(id, out var row) || row.Later == null)
                return;
            var st = new SetStage(id, mode, true);
            mode.gameObject.AddComponent<SetDone>();
            row.Later(st);
            st.Done();
        }

        /// <summary>After a mode's BuildStatic (GameSession.ClientLoadMode), on every peer; does nothing where nothing draws.</summary>
        public static SetStage? Dress(string id, Transform mode)
        {
            if (Off || !World.Build.Draws || !Table.TryGetValue(id, out var row))
                return null;
            var st = new SetStage(id, mode);
            row.Build(st);
            st.Done();
            ArtLook.ModeExposure[id] = row.Light.Exposure;
            st.Root.gameObject.AddComponent<SetLightOn>().Look = row.Light.Look();
            return st;
        }
    }

    /// <summary>On a part of the level that got its set by itself (<see cref="GameSets.Later"/>).</summary>
    public sealed class SetDone : MonoBehaviour { }

    /// <summary>A set's sky, fog, sun and shade (Godot degrees for the sun, as the kart tracks have them).</summary>
    public sealed class SetLight
    {
        public Rgba Sky, Fog, Shade, SunColor;
        public double FogFrom = 40, FogTo = 220, Sun = 1.0;
        public Vector3 SunRot;
        public float Exposure;

        public GdDict<string, object?> Look() => new GdDict<string, object?>
        {
            ["horizon"] = Sky, ["fog"] = Fog, ["fog_begin"] = FogFrom, ["fog_end"] = FogTo, ["ambient_color"] = Shade, ["sun"] = Sun, ["sun_color"] = SunColor,
            ["sun_rot"] = new List<object?> { (double)SunRot.x, (double)SunRot.y, (double)SunRot.z },
        };
    }

    /// <summary>The set's light, on from its first frame (the old game's is put back by then) until the game goes.</summary>
    public sealed class SetLightOn : MonoBehaviour
    {
        public GdDict<string, object?> Look = new GdDict<string, object?>();
        readonly SceneLook _look = new SceneLook();
        void Start() => _look.Apply(Look);
        void OnDestroy() => _look.Restore();
    }
}
