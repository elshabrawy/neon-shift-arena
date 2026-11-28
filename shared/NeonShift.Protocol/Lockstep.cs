using System;
using NeonShift.Core;

namespace NeonShift.Protocol
{
    /// <summary>
    /// Lockstep relay messages. Both clients run the same deterministic Simulation;
    /// the server only pairs players, picks the seed, and relays per-tick inputs.
    /// </summary>
    public static class Lockstep
    {
        public const string ConnectKey = "neon-shift-v1";
        public const int Port = 9050;
        public const int InputDelayTicks = 4;   // ~130 ms: hides network latency

        public const byte MsgHello = 0x02, MsgStart = 0x60, MsgInput = 0x10, MsgEmote = 0x50, MsgLeft = 0x61, MsgHash = 0x62;

        public static byte[] Hello(byte signature) => new[] { MsgHello, signature };

        public static byte[] Start(uint seed, byte yourIndex, byte sig0, byte sig1)
        {
            var b = new byte[8];
            b[0] = MsgStart; BitConverter.GetBytes(seed).CopyTo(b, 1); b[5] = yourIndex; b[6] = sig0; b[7] = sig1;
            return b;
        }
        public static (uint seed, int index, byte sig0, byte sig1) ReadStart(byte[] b) => (BitConverter.ToUInt32(b, 1), b[5], b[6], b[7]);

        public static byte[] Input(int tick, PlayerInput i)
        {
            var b = new byte[8];
            b[0] = MsgInput; BitConverter.GetBytes(tick).CopyTo(b, 1); b[5] = (byte)i.Action; b[6] = i.X; b[7] = i.Z;
            return b;
        }
        public static (int tick, PlayerInput input) ReadInput(byte[] b) =>
            (BitConverter.ToInt32(b, 1), new PlayerInput { Action = (ActionType)b[5], X = b[6], Z = b[7] });

        public static byte[] Hash(int tick, ulong hash)
        {
            var b = new byte[13];
            b[0] = MsgHash; BitConverter.GetBytes(tick).CopyTo(b, 1); BitConverter.GetBytes(hash).CopyTo(b, 5);
            return b;
        }

        public static byte[] Emote(byte kind) => new[] { MsgEmote, kind };
        public static byte[] Left() => new[] { MsgLeft };
    }
}
