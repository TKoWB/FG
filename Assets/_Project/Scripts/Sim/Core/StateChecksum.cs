
using System;

namespace FG.Sim
{
    /// <summary>
    /// Stable 64-bit checksum dành cho simulation.
    ///
    /// Không sử dụng GetHashCode của object,
    /// HashCode.Combine hoặc dữ liệu Unity.
    /// </summary>
    internal static class StateChecksum
    {
        // =========================================
        // 1. CONSTANTS
        // =========================================

        private const ulong OffsetBasis =
            14695981039346656037UL;

        private const ulong Prime =
            1099511628211UL;

        // Tăng version khi thay đổi cấu trúc checksum.
        private const ulong ChecksumVersion = 1UL;

        // =========================================
        // 2. COMPUTE SIMULATION CHECKSUM
        // =========================================

        public static ulong Compute(
            SimulationState state,
            InputHistory p1History,
            InputHistory p2History)
        {
            ulong hash = OffsetBasis;

            // Schema version.
            Add(ref hash, ChecksumVersion);

            // Global simulation tick.
            Add(ref hash, (ulong)state.Tick);

            // P1.
            Add(ref hash, (ulong)PlayerId.P1);

            AddFacing(
                ref hash,
                state.P1Facing
            );

            AddFrame(
                ref hash,
                state.P1Input
            );

            AddHistory(
                ref hash,
                p1History
            );

            // P2.
            Add(ref hash, (ulong)PlayerId.P2);

            AddFacing(
                ref hash,
                state.P2Facing
            );

            AddFrame(
                ref hash,
                state.P2Input
            );

            AddHistory(
                ref hash,
                p2History
            );

            return hash;
        }

        // =========================================
        // 3. ADD INTEGER
        // =========================================

        /// <summary>
        /// Đưa 8 byte vào hash theo thứ tự cố định.
        /// Byte thấp trước, byte cao sau.
        /// </summary>
        private static void Add(
            ref ulong hash,
            ulong value)
        {
            // Overflow ở đây là chủ đích
            // của thuật toán FNV-1a.
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    hash ^= value & 0xFFUL;

                    hash *= Prime;

                    value >>= 8;
                }
            }
        }

        // =========================================
        // 4. ADD FACING
        // =========================================

        private static void AddFacing(
            ref ulong hash,
            Facing facing)
        {
            // Facing.Left  = -1 -> 0
            // Facing.Right =  1 -> 2

            Add(
                ref hash,
                (ulong)((int)facing + 1)
            );
        }

        // =========================================
        // 5. ADD INPUT FRAME
        // =========================================

        private static void AddFrame(
            ref ulong hash,
            InputFrame frame)
        {
            Add(ref hash, (ulong)frame.Held);

            Add(ref hash, (ulong)frame.Pressed);

            Add(ref hash, (ulong)frame.Released);
        }

        // =========================================
        // 6. ADD INPUT HISTORY
        // =========================================

        private static void AddHistory(
            ref ulong hash,
            InputHistory history)
        {
            Add(ref hash, (ulong)history.Capacity);

            Add(ref hash, (ulong)history.Count);

            // Hash theo thứ tự tick cũ -> mới.
            for (int ago = history.Count - 1;
                 ago >= 0;
                 ago--)
            {
                if (!history.TryGetFramesAgo(
                    ago,
                    out InputHistoryEntry entry))
                {
                    throw new InvalidOperationException(
                        "Invalid input history state."
                    );
                }

                Add(ref hash, (ulong)entry.Tick);

                AddFacing(
                    ref hash,
                    entry.Facing
                );

                Add(
                    ref hash,
                    (ulong)entry.Direction
                );

                AddFrame(
                    ref hash,
                    entry.Frame
                );
            }
        }
    }
}
