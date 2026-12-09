using System;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Game.Platform
{
    /// <summary>
    /// The real implementations of the Core platform interfaces (Claude, phase 2; small, the local model may fill them):
    /// IClock from System.DateTime + Time.realtimeSinceStartupAsDouble, IFiles under Application.persistentDataPath
    /// (the user:// folder; the Godot server's files are copied there once by the owner when switching servers),
    /// ILog to Debug.Log and the server log, IRunInfo from the command line (the Godot flags are kept: --host, --server,
    /// --port=, --lab=, --mode=, --set=id=value, --bots=off ...), ICrypto from System.Security.Cryptography.
    /// </summary>
    public sealed class UnityPlatform : IClock, IFiles, ILog, IRunInfo, ICrypto
    {
        public double UnixNow() => throw new NotImplementedException();
        public long TicksMsec() => throw new NotImplementedException();
        public int TimeZoneBiasMinutes() => throw new NotImplementedException();
        public string? ReadOrNull(string path) => throw new NotImplementedException();
        public void WriteAtomic(string path, string text) => throw new NotImplementedException();
        public bool Exists(string path) => throw new NotImplementedException();
        public void Delete(string path) => throw new NotImplementedException();
        public void MakeDir(string path) => throw new NotImplementedException();
        public string[] List(string dir) => throw new NotImplementedException();
        public void Line(string text) => throw new NotImplementedException();
        public void Warn(string text) => throw new NotImplementedException();
        public string Lab => throw new NotImplementedException();
        public bool Dedicated => throw new NotImplementedException();
        public bool ShortRounds => throw new NotImplementedException();
        public string[] UserArgs => throw new NotImplementedException();
        public string Sha256Hex(string text) => throw new NotImplementedException();
        public string HmacSha256Hex(byte[] key, string text) => throw new NotImplementedException();
        public byte[] RandomBytes(int n) => throw new NotImplementedException();
    }
}
