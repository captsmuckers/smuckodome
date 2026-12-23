using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/table.gd (P4-CAS-16): the base of every SMUCKO'S table. A table takes bets through the casino's
    /// bank (Casino.TryBet: it says when betting is open, who is in range, which kinds are legal, the bet sizes), presses
    /// through the machine buttons (S-CBTN: OnButton / ButtonEnabled / OwnerOf), and settles with Casino.Settle. It is
    /// built on every peer that has the casino (its buttons are pickable on the server too) and ticked by the server.
    /// </summary>
    public abstract class CasinoTable : ICasinoHandler
    {
        public Casino Casino = null!;
        public CasinoButtons Btn = null!;
        /// <summary>table.gd:13 id: the table id (bets, buttons).</summary>
        public abstract string Id { get; }
        /// <summary>table.gd:14-17: legal bet sizes (empty = any whole number from BetMin to BetMax: a keypad table), and the most
        /// one player can have on this table at once.</summary>
        public long[] Steps = { 25 };
        public long BetMin = 1, BetMax = 100, Limit = 1000;
        /// <summary>The table's own root under the casino (every peer).</summary>
        public Transform Root = null!;

        public virtual void Build() { }
        /// <summary>A player's own colour (their chips on a felt); null: not here any more.</summary>
        protected SmuckoDome.Core.Gd.Rgba? ColourOf(int pid) => Casino.Game.Roster.Players.TryGetValue(pid, out var e) && e != null ? e.Color : (SmuckoDome.Core.Gd.Rgba?)null;

        public virtual void ServerStart() { }
        public virtual void Tick(double dt) { }
        public virtual bool BettingOpen() => false;
        public virtual bool InRange(IPlayer p) => false;
        public virtual bool Legal(string kind) => false;
        public virtual void OnBet(int pid, string kind, long amount) { }
        public virtual void OnButton(int pid, string bid) { }
        public virtual bool ButtonEnabled(int pid, string bid) => true;
        public virtual long OwnerOf(string place) => 0;
        public virtual bool SharedPlace(string place) => false;
        /// <summary>The one button of a place that has no other (the bar's bell): the click that takes you there presses it as well. "": none.</summary>
        public virtual string OnlyButton(string place) => "";
        public virtual bool ButtonLit(string bid) => true;
        /// <summary>table.gd play_name: the PLAY label's name (Help.TABLES).</summary>
        public virtual string PlayName() => Id.ToUpperInvariant();
        public virtual void OnSlap(IPlayer a, IEntity b) { }
        /// <summary>table.gd on_gone: the player left the game; true = whatever they had here can be refunded now
        /// (false: it rides on an outcome already and the table settles it).</summary>
        public virtual bool OnGone(int pid) => true;
        public virtual void OnStand(int pid, int idx) { }
        /// <summary>table.gd stand_spot: where standing up from seat idx puts you (null: in front of the seat).</summary>
        public virtual System.Numerics.Vector3? StandSpot(int idx) => null;
        /// <summary>A joiner (or a client that just built the casino) gets the table's state.</summary>
        public virtual void OnJoin(int pid) { }
        /// <summary>fair.gd:95-107: props only the house touches (the craps dice): touch_only -1, apart from every player and
        /// every other prop (CasinoFair).</summary>
        public virtual System.Collections.Generic.IEnumerable<IEntity> HouseProps() => System.Array.Empty<IEntity>();
        /// <summary>casino.gd:563-570: results batched this long before they show (pachinko's balls); a table that shows its
        /// own (no shared effect); pushes not shown (the poker cash-out is chips back, not a push).</summary>
        public virtual double FxBatch => 0.0;
        public virtual bool OwnFx => false;
        public virtual bool QuietPush => false;
        /// <summary>table.gd fx_pos: where this player's result pops up at this table (null: above their last button).</summary>
        public virtual System.Numerics.Vector3? FxPos(int pid) => null;
        /// <summary>table.gd focus_xf (client): this table's camera for me now (null: none; the machine camera, CAS-23).</summary>
        public virtual CasinoFocus? FocusXf(IPlayer me) => null;
        /// <summary>table.gd prompt / seat_prompt (client): this table's part of the prompt line ("=" + text: only this),
        /// and the prompt while seated here ("" = "{use} stand up", "-" = none).</summary>
        public virtual string Prompt(IPlayer me) => "";
        public virtual string SeatPrompt(IPlayer me) => "";
        /// <summary>The table's client side, every rendered frame on a peer that has the casino (table.gd _process).</summary>
        public virtual void ClientTick(double dt) { }
        /// <summary>casino.gd teardown: the lobby is going away.</summary>
        public virtual void Teardown() { }

        public long Chips(int pid) => Casino.ChipsOf(pid);

        // ------------------------------------------------------------------ the table's own client RPCs (table.gd bcast / to_peer)

        /// <summary>table.gd bcast: a table RPC to every peer that has the casino (the host's own copy too).</summary>
        public void Bcast(string op, params object?[] args)
        {
            if (Root == null)
                return;   // (torn down)
            Casino.ToLoaded(new CasinoTableMsg { Tid = Id, Op = op, Args = new System.Collections.Generic.List<object?>(args) }, SmuckoDome.Core.Net.Delivery.Reliable);
        }

        /// <summary>table.gd to_peer: a table RPC to one player.</summary>
        public void ToPeerMsg(int pid, string op, params object?[] args)
        {
            if (Root == null)
                return;
            Casino.ToPeer(pid, new CasinoTableMsg { Tid = Id, Op = op, Args = new System.Collections.Generic.List<object?>(args) }, SmuckoDome.Core.Net.Delivery.Reliable);
        }

        /// <summary>Client: one of this table's RPCs arrived (args are a copy: keep them if you like).</summary>
        public virtual void OnMsg(string op, System.Collections.Generic.List<object?> a) { }

        /// <summary>table.gd zone_useful (client): does a click on this place's PLAY zone do anything for me now?</summary>
        public virtual bool ZoneUseful(string place) => Casino.Me.SeatTid == "" || Casino.Me.SeatTid != Id;

        /// <summary>table.gd play_zone (every peer, buttons.gd:351-354): the table's own extra PLAY boxes for this place, beyond
        /// the box round its buttons (world, Godot space: centre, size, yaw in degrees about Y). The Big Spin's whole wheel,
        /// the lounge's chairs and the jukebox.</summary>
        public virtual System.Collections.Generic.IEnumerable<(System.Numerics.Vector3 Center, System.Numerics.Vector3 Size, float Yaw)> PlayZone(string place) =>
            System.Array.Empty<(System.Numerics.Vector3, System.Numerics.Vector3, float)>();

        /// <summary>table.gd button_label (client, buttons.gd:913-918): the hover name of a button now ("" = its own label).
        /// The Rec Room's live odds come through <see cref="IHoverLabel"/>.</summary>
        public virtual string ButtonLabel(string bid) => this is IHoverLabel h ? h.HoverLabel(bid) : "";

        /// <summary>table.gd play_label (client, buttons.gd:897-899): what a click on this place's PLAY zone does, as a prompt
        /// ("{grab} Sit"; "" = no prompt, the click still works; null = "{grab} Play  NAME").</summary>
        public virtual string? PlayLabel(string place) => null;

        /// <summary>Nothing under the crosshair over this table's buttons: what they do is on them.</summary>
        public virtual bool Wordless => false;

        /// <summary>This table's lines on the Tab card where Unity's differ from Godot's (Core Help, checked against Godot's text).</summary>
        public virtual System.Collections.Generic.List<string>? HowTo => null;

        /// <summary>A whole Tab card of its own, for a table Godot never had (null: Core Help's).</summary>
        public virtual SmuckoDome.Game.Modes.TabCardData? OwnCard() => null;

        /// <summary>table.gd riding (client): chips of mine riding on this table.</summary>
        public long Riding() => Casino.Me.Held.Get(Id, 0);

        protected static long I(object? v) => SmuckoDome.Core.Gd.GdVar.Int(v);
        protected static double F(object? v) => SmuckoDome.Core.Gd.GdVar.Float(v);
    }
}
