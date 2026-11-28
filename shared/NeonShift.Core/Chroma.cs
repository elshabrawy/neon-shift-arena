namespace NeonShift.Core
{
    /// <summary>
    /// One byte per cell. Bits 0-2 = red/green/blue light (mix additively), plus special kinds and modifiers.
    /// </summary>
    [System.Flags]
    public enum Chroma : byte
    {
        None = 0,
        Red = 1, Green = 2, Blue = 4,
        Yellow = Red | Green, Magenta = Red | Blue, Cyan = Green | Blue,
        White = Red | Green | Blue,
        /// <summary>Wildcard: counts as any missing colour.</summary>
        Prism = 8,
        /// <summary>Junk sent by the opponent. Only a red+green+blue row clears it.</summary>
        Static = 16,
        /// <summary>Modifier: when its row clears, it also blasts every neighbouring block.</summary>
        Bomb = 32,
        /// <summary>Modifier: survives its first clear (the ice melts), cleared on the second.</summary>
        Ice = 64,
        /// <summary>Queue-only: on landing it copies the colour of the block beneath it.</summary>
        Mirror = 128,
    }

    public static class ChromaRules
    {
        /// <summary>Colour without Bomb/Ice/Mirror modifiers.</summary>
        public static Chroma Base(Chroma c) => (Chroma)((byte)c & 0x1F);
        public static bool IsBomb(Chroma c) => (c & Chroma.Bomb) != 0;
        public static bool IsIce(Chroma c) => (c & Chroma.Ice) != 0;

        public static Chroma Mix(Chroma a, Chroma b)
        {
            a = Base(a); b = Base(b);
            if (a == Chroma.Static || b == Chroma.Static) return Chroma.Static;
            if (a == Chroma.Prism) return b;
            if (b == Chroma.Prism) return a;
            return (Chroma)(((byte)a | (byte)b) & 7);
        }

        public static bool IsPrimary(Chroma c) => c == Chroma.Red || c == Chroma.Green || c == Chroma.Blue;
        public static bool IsWhite(Chroma c) => c == Chroma.White;
    }
}
