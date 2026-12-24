namespace SmuckoDome.Net
{
    /// <summary>The largest body the host takes from a client, by message. Almost everything a client sends is under 300 bytes; what can be
    /// long is listed. (FishNet itself takes no more than 20 KB from a client.)</summary>
    public static class MessageLimits
    {
        public const int Usual = 4096, Long = 24000;

        /// <summary>What makes the host tell everybody, write a file or a line in the log each time: so many a second of each kind (nobody clicks
        /// faster for long), and a reserve for a burst of clicks.</summary>
        public const double DearRate = 5, DearKept = 40;

        /// <summary>Those.</summary>
        public static readonly ushort[] Dear = { MessageIds.SetLook, MessageIds.ShopBuy, MessageIds.ShopWear, MessageIds.KickAsk, MessageIds.PregameAsk, MessageIds.Lobby };

        public static int MaxBytes(ushort id)
        {
            switch (id)
            {
                case MessageIds.BugReport:      // (a report with the log's last lines)
                case MessageIds.UnstuckAsk:     // (the same)
                case MessageIds.WalletHello:    // (up to 8 signed copies)
                case MessageIds.Artillery + 3:  // the labs' reports
                case MessageIds.Kart + 9:
                case MessageIds.Deadline + 20:
                case MessageIds.FloorIsLava + 2:
                case MessageIds.Paintball + 12:
                case MessageIds.Sentai + 6:
                    return Long;
                default:
                    return Usual;
            }
        }
    }
}
