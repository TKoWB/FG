
using System;

namespace FG.Sim
{
    // =============================================
    // 1. INPUT HISTORY ENTRY
    // =============================================

    public readonly struct InputHistoryEntry
    {
        public readonly long Tick;

        public readonly InputFrame Frame;

        public readonly Facing Facing;

        public readonly NumpadDirection Direction;

        public InputHistoryEntry(
            long tick,
            InputFrame frame,
            Facing facing)
        {
            Tick = tick;
            Frame = frame;
            Facing = facing;

            Direction = Numpad.FromFrame(
                frame,
                facing
            );
        }

        public InputButtons Held =>
            Frame.Held;

        public InputButtons Pressed =>
            Frame.Pressed;

        public InputButtons Released =>
            Frame.Released;
    }

    // =============================================
    // 2. INPUT HISTORY RING BUFFER
    // =============================================

    public sealed class InputHistory
    {
        public const int DefaultCapacity = 128;

        private readonly InputHistoryEntry[] _entries;

        // Vị trí sẽ ghi entry tiếp theo.
        private int _nextWrite;

        // Số entry hợp lệ hiện có.
        private int _count;

        // =========================================
        // 3. PUBLIC PROPERTIES
        // =========================================

        public int Capacity => _entries.Length;

        public int Count => _count;

        public bool IsEmpty => _count == 0;

        public bool IsFull => _count == Capacity;

        public long NewestTick
        {
            get
            {
                if (TryGetFramesAgo(0, out var entry))
                    return entry.Tick;

                return 0;
            }
        }

        public long OldestTick
        {
            get
            {
                if (TryGetFramesAgo(
                    _count - 1,
                    out var entry))
                {
                    return entry.Tick;
                }

                return 0;
            }
        }

        // =========================================
        // 4. CONSTRUCTOR
        // =========================================

        public InputHistory(
            int capacity = DefaultCapacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(capacity)
                );
            }

            _entries =
                new InputHistoryEntry[capacity];

            _nextWrite = 0;
            _count = 0;
        }

        // =========================================
        // 5. RECORD ONE SIMULATION TICK
        // =========================================

        public void Record(
            long tick,
            InputFrame frame,
            Facing facing)
        {
            if (tick <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tick)
                );
            }

            // History chỉ chấp nhận các tick liên tiếp.
            // Tick đầu tiên có thể là bất kỳ tick dương nào.
            if (_count > 0)
            {
                long newest = NewestTick;

                if (tick <= newest ||
                    tick - newest != 1)
                {
                    throw new InvalidOperationException(
                        "InputHistory requires consecutive ticks."
                    );
                }
            }

            // Tạo entry trước khi sửa ring buffer.
            // Facing không hợp lệ sẽ không làm hỏng History.
            InputHistoryEntry entry =
                new InputHistoryEntry(
                    tick,
                    frame,
                    facing
                );

            _entries[_nextWrite] = entry;

            _nextWrite++;

            if (_nextWrite == Capacity)
            {
                _nextWrite = 0;
            }

            if (_count < Capacity)
            {
                _count++;
            }
        }

        // =========================================
        // 6. READ BY FRAME OFFSET
        // =========================================

        /// <summary>
        /// framesAgo = 0: entry mới nhất.
        /// framesAgo = 1: entry trước đó.
        /// </summary>
        public bool TryGetFramesAgo(
            int framesAgo,
            out InputHistoryEntry entry)
        {
            if (framesAgo < 0 ||
                framesAgo >= _count)
            {
                entry = default;
                return false;
            }

            int index =
                _nextWrite - 1 - framesAgo;

            if (index < 0)
            {
                index += Capacity;
            }

            entry = _entries[index];

            return true;
        }

        // =========================================
        // 7. READ BY TICK
        // =========================================

        public bool TryGetTick(
            long tick,
            out InputHistoryEntry entry)
        {
            entry = default;

            if (_count == 0 || tick <= 0)
                return false;

            long newest = NewestTick;

            if (tick > newest)
                return false;

            long framesAgo =
                newest - tick;

            if (framesAgo >= _count)
                return false;

            return TryGetFramesAgo(
                (int)framesAgo,
                out entry
            );
        }

        // =========================================
        // 8. READ NEWEST / OLDEST
        // =========================================

        public bool TryGetNewest(
            out InputHistoryEntry entry)
        {
            return TryGetFramesAgo(
                0,
                out entry
            );
        }

        public bool TryGetOldest(
            out InputHistoryEntry entry)
        {
            return TryGetFramesAgo(
                _count - 1,
                out entry
            );
        }

        internal void CopyStateTo(
            InputHistoryEntry[] destination,
            out int nextWrite,
            out int count)
        {
            if (destination == null || destination.Length != Capacity)
                throw new ArgumentException("Input history snapshot capacity mismatch.", nameof(destination));

            Array.Copy(_entries, destination, Capacity);
            nextWrite = _nextWrite;
            count = _count;
        }

        internal void RestoreStateFrom(
            InputHistoryEntry[] source,
            int nextWrite,
            int count)
        {
            if (source == null || source.Length != Capacity ||
                nextWrite < 0 || nextWrite >= Capacity ||
                count < 0 || count > Capacity)
                throw new ArgumentException("Input history snapshot is invalid.", nameof(source));

            Array.Copy(source, _entries, Capacity);
            _nextWrite = nextWrite;
            _count = count;
        }

        // =========================================
        // 9. RESET HISTORY
        // =========================================

        public void Clear()
        {
            _nextWrite = 0;
            _count = 0;
        }
    }
}
