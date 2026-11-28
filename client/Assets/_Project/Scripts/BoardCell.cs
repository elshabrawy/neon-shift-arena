using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>Tags a block's collider with its board column so taps can be mapped back to (x, z).</summary>
    public sealed class BoardCell : MonoBehaviour
    {
        public int X, Z;
    }
}
