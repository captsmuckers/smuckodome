namespace SmuckoDome.Net
{
    /// <summary>
    /// Every network message id in one place (INetFacade.Register). Never reuse or renumber an id once a build has
    /// shipped. Core messages 1-99; each mode gets a block of 20 starting at its base below (add a mode by taking the
    /// next free block; if a mode needs more, give it a second block at the end and note it here).
    /// </summary>
    public static class MessageIds
    {
        // ---- core (game.gd / net.gd / world_buttons.gd), Claude, phase 2
        public const ushort Register = 1;        // net.gd:245 register
        public const ushort Players = 2;         // net.gd:483 _c_players
        public const ushort Rejected = 3;        // net.gd:478 _c_rejected
        public const ushort LoadMode = 4;        // game.gd:214 _c_load_mode
        public const ushort Spawn = 5;           // game.gd:251 _c_spawn
        public const ushort Despawn = 6;         // game.gd:290 _c_despawn
        public const ushort Snapshot = 7;        // game.gd:782 _c_snap
        public const ushort Input = 8;           // game.gd:698 _s_input_ex
        public const ushort Hud = 9;             // game.gd:1178 _c_hud
        public const ushort Announce = 10;       // game.gd:1127 _c_announce
        public const ushort Fx = 11;             // game.gd:1081 _c_fx
        public const ushort Sfx = 12;            // game.gd:1103 _c_sfx
        public const ushort Card = 13;           // game.gd:1172 _c_card (results card)
        public const ushort Board = 14;          // game.gd:1139 _c_board
        public const ushort PregameAsk = 15;     // game.gd:586 pregame_ask
        public const ushort AskEndMatch = 16;    // game.gd:452 ask_end_match
        public const ushort OwnState = 17;       // NEW (phase 2): the owner's body state + last applied input (Core.Net.OwnStateMsg)
        public const ushort HaveBody = 18;       // player.gd:285 _s_have_body
        public const ushort Hand = 19;           // player.gd:2085 _c_hand
        public const ushort ButtonPress = 20;    // world_buttons.gd:592 s_press
        public const ushort ButtonHover = 21;    // world_buttons.gd:600 s_hover
        public const ushort ButtonHello = 22;    // world_buttons.gd:606 s_hello
        public const ushort ButtonPressed = 23;  // world_buttons.gd:642 _c_press
        public const ushort ButtonNope = 24;     // world_buttons.gd:650 _c_nope
        public const ushort ButtonLed = 25;      // world_buttons.gd:657 _c_led
        public const ushort ButtonLeds = 26;     // world_buttons.gd:662 _c_leds
        public const ushort ButtonFlash = 27;    // world_buttons.gd:668 _c_flash
        public const ushort SetLook = 28;        // net.gd:350 set_look (P4-YARD-17: the mirror's Body tab)
        public const ushort Wallet = 30;         // net.gd:700 _c_wallet
        public const ushort WalletHello = 31;    // net.gd:612 wallet_hello
        public const ushort ShopBuy = 32;        // net.gd:635
        public const ushort ShopWear = 33;       // net.gd:642
        public const ushort RecordsAsk = 34;     // net.gd:750
        public const ushort Records = 35;        // net.gd:784
        public const ushort BotsMode = 36;       // net.gd:444 / 472
        public const ushort LevelSeed = 40;      // procgen/level_seed.gd rpc
        public const ushort ShotPing = 41;       // NEW (S-SHOOT): Game.Feel.RttTracker, the server's ping (Godot read ENet's round trip)
        public const ushort ShotPong = 42;       // NEW (S-SHOOT): the client's echo
        public const ushort ModeHud = 43;        // game.gd:1178 _c_hud (the mode's hud() at 5 Hz; MessageIds.Hud carries the pre-match screen's)
        public const ushort Teams = 44;          // NEW: player teams as they change (Godot synced player.team as a property; snapshots carry no team)
        public const ushort ChatSay = 50;        // chat.gd:73 _s_say
        public const ushort ChatLine = 51;       // chat.gd:158 _c_line
        public const ushort KickAsk = 60;        // kick.gd ask_kick / ask_votekick / ask_vote
        public const ushort KickState = 61;      // kick.gd _c_state
        public const ushort VoiceFrame = 55;     // voice.gd:438 _s_frame
        public const ushort VoiceRelay = 56;     // voice.gd:518 _c_frame
        public const ushort VoiceFx = 57;        // voice.gd:634 _c_fx
        public const ushort BugReport = 70;      // bugs.gd:272 _s_report
        public const ushort BugAnswer = 71;      // bugs.gd:231 _c_report
        public const ushort UnstuckAsk = 72;     // bugs.gd:278 _s_unstuck
        public const ushort UnstuckAnswer = 73;  // bugs.gd:244 _c_unstuck
        // 45-98 free for core (chat 50-54, voice 55-59, kick 60-69, bugs 70-74)
        public const ushort TestPing = 99;       // TEST ONLY: Tests/PlayMode PingMsg (never sent by a build)

        // ---- mode blocks (base ids; a mode uses base .. base+19)
        public const ushort Template = 100;
        public const ushort Lobby = 120;
        public const ushort Casino = 140;        // casino.gd + casino_area.gd + tables: 140-219 (four blocks)
        public const ushort Elevator = 220;
        public const ushort Fire = 240;
        public const ushort Bridge = 260;
        public const ushort Tug = 280;
        public const ushort Siege = 300;
        public const ushort Paintball = 320;
        public const ushort Kart = 340;
        public const ushort Lunch = 360;         // 360-399 (two blocks)
        public const ushort Ltw = 400;
        public const ushort Tltw = 420;
        public const ushort Derby = 440;
        public const ushort Bombs = 460;
        public const ushort Artillery = 480;
        public const ushort BigRick = 500;
        public const ushort Blackjack = 520;
        public const ushort BucketBrigade = 540;
        public const ushort Bumper = 560;
        public const ushort CookoutLine = 580;
        public const ushort CritterCourt = 600;
        public const ushort Deadline = 620;      // 620-659 (two blocks)
        public const ushort DrivewayAvalanche = 660;
        public const ushort DrivewayHockey = 680;
        public const ushort FloorIsLava = 700;
        public const ushort FuseBox = 720;
        public const ushort GrandmasNap = 740;
        public const ushort LawnChairs = 760;
        public const ushort MowYourStripes = 780;
        public const ushort PatioPanic = 800;
        public const ushort Poker = 820;
        public const ushort PropHunt = 840;
        public const ushort Sentai = 860;
        public const ushort SprinklerJump = 880;
        public const ushort YardSale = 900;
    }
}
