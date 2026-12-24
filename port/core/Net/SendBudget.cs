using System;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// How much one player's game may send the host over time: so many messages and bytes a second, with a big reserve, so what
    /// was held up on the way (or waited while the host loaded a level) comes in whole. Only a flood finds the end of it.
    /// An honest game sends 60 inputs, 60 kart or machine inputs, 25 voice frames and a few requests a second, 150 messages
    /// and 30 KB at the very most: a quarter of <see cref="Messages"/>, and the reserve holds 40 s of it.
    /// </summary>
    public sealed class SendBudget
    {
        public const double Messages = 600, MessagesKept = 6000;
        public const double Bytes = 200_000, BytesKept = 2_000_000;

        readonly double _rate, _kept;
        double _n, _b = BytesKept, _at;
        bool _any;

        public SendBudget(double messages = Messages, double kept = MessagesKept)
        {
            _rate = messages;
            _kept = kept;
            _n = kept;
        }

        /// <summary>A message of this many bytes came at `now` (seconds, any clock that only goes on). False: too much, drop it.</summary>
        public bool Take(int bytes, double now)
        {
            if (_any && now > _at)
            {
                _n = Math.Min(_kept, _n + (now - _at) * _rate);
                _b = Math.Min(BytesKept, _b + (now - _at) * Bytes);
            }
            _any = true;
            _at = now;
            if (_n < 1 || _b < bytes)
                return false;
            _n -= 1;
            _b -= bytes;
            return true;
        }
    }
}
