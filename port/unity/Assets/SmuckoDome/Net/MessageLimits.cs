namespace SmuckoDome.Net
{
    /// <summary>The largest body the host takes from a client, by message. Almost everything a client sends is under 300 bytes; what can be
    /// long is listed. (FishNet itself takes no more than 20 KB from a client.)</summary>
    public static class MessageLimits
    {
        public const int Usual = 4096, Long = 24000;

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
