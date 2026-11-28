using System;

namespace NeonShift.Core
{
    public readonly struct Int3 : IEquatable<Int3>
    {
        public readonly int X, Y, Z;
        public Int3(int x, int y, int z) { X = x; Y = y; Z = z; }
        public static Int3 operator +(Int3 a, Int3 b) => new Int3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public bool Equals(Int3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Int3 o && Equals(o);
        public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);
        public override string ToString() => $"({X},{Y},{Z})";
    }

    /// <summary>Snapped camera viewpoint. 4 yaw steps; the lens decides which axis is "depth".</summary>
    public enum Lens : byte { North = 0, East = 1, South = 2, West = 3, Top = 4 }

    /// <summary>Integer-only voxel grid; one byte per cell (Chroma). Deterministic and cheap to hash/serialize.</summary>
    public sealed class VoxelGrid
    {
        public readonly int Size;
        private readonly byte[] _cells;

        public VoxelGrid(int size = 8) { Size = size; _cells = new byte[size * size * size]; }

        private int Index(int x, int y, int z) => x + Size * (y + Size * z);
        public bool InBounds(Int3 p) => p.X >= 0 && p.Y >= 0 && p.Z >= 0 && p.X < Size && p.Y < Size && p.Z < Size;
        public Chroma Get(Int3 p) => InBounds(p) ? (Chroma)_cells[Index(p.X, p.Y, p.Z)] : Chroma.None;
        public void Set(Int3 p, Chroma c) { if (InBounds(p)) _cells[Index(p.X, p.Y, p.Z)] = (byte)c; }
        public ReadOnlySpan<byte> Raw => _cells;

        public VoxelGrid Clone()
        {
            var g = new VoxelGrid(Size);
            Array.Copy(_cells, g._cells, _cells.Length);
            return g;
        }

        /// <summary>FNV-1a 64 — used for client/server desync detection.</summary>
        public ulong Hash()
        {
            ulong h = 14695981039346656037UL;
            foreach (var b in _cells) { h ^= b; h *= 1099511628211UL; }
            return h;
        }
    }
}
