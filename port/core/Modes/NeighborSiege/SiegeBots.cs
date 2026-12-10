using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd bots (card P4-NS-05): bot_input 3006-3033 (roles: gunner, shopper, builder), _bot_press
    /// 3036-3061, _bot_shop_pick 3064-3077, _bot_gun 3080-3104, _bot_catch 3107-3143 (arc prediction of enemy shots),
    /// _bot_build 3146-3193, unstuck_allowed 3196-3200. BotBrain calls go through ISiegeBrain, world buttons and the
    /// bucket's shape query through ISiegeWorld; global randf (shop timer, catch pick) through g.
    /// </summary>
    public static class SiegeBots
    {
        /// <summary>neighbor_siege.gd:3006-3033 bot_input</summary>
        public static SgBotInput BotInput(SgState s, ISiegeWorld w, ISiegeBrain brain, int pid, GodotGlobalRandom g)
            => throw new NotImplementedException("P4-NS-05");

        /// <summary>neighbor_siege.gd:3036-3061 _bot_press: walk up to a world button and press it (Empty when done).</summary>
        public static SgBotInput BotPress(SgState s, ISiegeWorld w, ISiegeBrain brain, SgPlayer p, GdDict<string, object?> bm, string bid)
            => throw new NotImplementedException("P4-NS-05");

        /// <summary>neighbor_siege.gd:3064-3077 _bot_shop_pick ("" = save up)</summary>
        public static string BotShopPick(SgState s, int t) => throw new NotImplementedException("P4-NS-05");

        /// <summary>neighbor_siege.gd:3196-3200 unstuck_allowed ("" = allowed)</summary>
        public static string UnstuckAllowed(SgState s, SgPlayer p) => throw new NotImplementedException("P4-NS-05");
    }
}
