using System.IO;
using NeonShift.Core;

namespace NeonShift.Protocol
{
    public enum PacketType : byte
    {
        Ping = 0x01, Hello = 0x02,
        Input = 0x10,
        Snapshot = 0x20, OpponentPreview = 0x21,
        ScheduledEffect = 0x30,
        MatchEvent = 0x40,
        Emote = 0x50,
    }

    public struct InputPacket
    {
        public uint Tick; public ushort Seq; public PlayerInput Input;

        public byte[] Write()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)PacketType.Input); w.Write(Tick); w.Write(Seq);
                w.Write((byte)Input.Action); w.Write(Input.X); w.Write(Input.Z);
                return ms.ToArray();
            }
        }

        public static InputPacket Read(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if ((PacketType)r.ReadByte() != PacketType.Input) throw new InvalidDataException("not an input packet");
                var p = new InputPacket { Tick = r.ReadUInt32(), Seq = r.ReadUInt16() };
                p.Input.Action = (ActionType)r.ReadByte(); p.Input.X = r.ReadByte(); p.Input.Z = r.ReadByte();
                return p;
            }
        }
    }

    public struct SnapshotPacket
    {
        public uint ServerTick; public ushort LastProcessedInput;
        public int TimeMs; public int Score; public byte Heat; public byte Combo; public byte Lens;
        public ulong StateHash; public byte[] Grid;

        public byte[] Write()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)PacketType.Snapshot); w.Write(ServerTick); w.Write(LastProcessedInput);
                w.Write(TimeMs); w.Write(Score); w.Write(Heat); w.Write(Combo); w.Write(Lens); w.Write(StateHash);
                w.Write((ushort)Grid.Length); w.Write(Grid);
                return ms.ToArray();
            }
        }

        public static SnapshotPacket Read(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if ((PacketType)r.ReadByte() != PacketType.Snapshot) throw new InvalidDataException("not a snapshot");
                var s = new SnapshotPacket
                {
                    ServerTick = r.ReadUInt32(), LastProcessedInput = r.ReadUInt16(),
                    TimeMs = r.ReadInt32(), Score = r.ReadInt32(), Heat = r.ReadByte(), Combo = r.ReadByte(), Lens = r.ReadByte(),
                    StateHash = r.ReadUInt64(),
                };
                s.Grid = r.ReadBytes(r.ReadUInt16());
                return s;
            }
        }
    }
}
