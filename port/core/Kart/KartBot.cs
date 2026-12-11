using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>What the CPU driver decided this tick (kart_race.gd r.inp: steer, thr, drift, drift_p).</summary>
    public struct KartBotInput
    {
        public double Steer, Thr;
        public bool Drift, DriftP;
    }

    /// <summary>
    /// P4-KART-08, the CPU driver (kart_race.gd:1773-2032): which shortcuts to take this lap and the route (_reroll),
    /// following it with a look-ahead point, the lane, steering round obstacles and gnomes, the drift line (hop into a
    /// corner that turns hard, hold it round, cash the mini-turbo on the exit), lifting when knocked sideways, stopping
    /// while spinning or held (closed garage doors), and when to use an item (_bot_item_now). Skill (bot_brain.gd) shows
    /// in live races: sharp drivers know the shortcuts, drift more and wait for a shot. It draws the GLOBAL random
    /// (randf / randf_range) in Godot's order. Physics, the kart and the item itself are Unity's.
    /// </summary>
    public partial class KartRace
    {
        public const int ItemBtn = 4 | 8;
        /// <summary>--kart-bot-skill: skill shows in labs too (_bot_vary).</summary>
        public bool BotSkillArg;
        /// <summary>The gnomes on the road (their XZ), for the CPUs to steer round.</summary>
        public List<Vector2> GnomeSpots = new List<Vector2>();
        /// <summary>A CPU decided to use its item (kart_race.gd _use_item).</summary>
        public Action<KartRacer>? UseItem;

        /// <summary>:1778-1779 _bot_vary: skill shows in live races; labs keep the tuned CPUs unless --kart-bot-skill.</summary>
        public bool BotVary() => throw new System.NotImplementedException();

        /// <summary>:1782-1785 _bot_sk (cached per racer).</summary>
        public double BotSk(KartRacer r)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1796-1829 _reroll: decide again (each lap) which shortcuts to take, and build the route.</summary>
        public void Reroll(KartRacer r, GodotGlobalRandom g, bool mainOnly = false)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1833-1938 _bot_drive: one tick of a CPU's driving (r.Inp); uses its item through <see cref="UseItem"/>.</summary>
        public void BotDrive(KartRacer r, double dt, GodotGlobalRandom g)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1942-1945 _route_turn: how much the route turns (radians, + = right) between `from` and `to` m ahead.</summary>
        public static double RouteTurn(List<Vector2> route, int i, Vector2 pos, double from, double to)
            => RouteDir(route, i, pos, from).AngleTo(RouteDir(route, i, pos, to));

        static Vector2 RouteDir(List<Vector2> route, int i, Vector2 pos, double dist)
        {
            throw new System.NotImplementedException();
        }

        public static int NearestSeg(List<Vector2> route, Vector2 pos)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:1979-1996 _bot_item_now: throw at someone actually in front; drop traps when someone's on your tail.</summary>
        public bool BotItemNow(KartRacer r)
        {
            throw new System.NotImplementedException();
        }
    }
}
