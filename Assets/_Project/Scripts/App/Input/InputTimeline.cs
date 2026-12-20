
using System;
using FG.Sim;

namespace FG.App
{
    /// <summary>
    /// Hàng đợi sự kiện input theo thời gian thực.
    ///
    /// Thuộc FG.App nên được phép dùng double
    /// cho timestamp, nhưng không dùng UnityEngine.
    ///
    /// InputFrame đầu ra hoàn toàn là dữ liệu nguyên.
    /// </summary>
    public sealed class InputTimeline
    {
        public const int DefaultCapacity = 256;

        // =========================================
        // 1. TRANSITION
        // =========================================

        private readonly struct Transition
        {
            public readonly InputButtons Button;
            public readonly bool IsDown;
            public readonly double Time;

            public Transition(
                InputButtons button,
                bool isDown,
                double time)
            {
                Button = button;
                IsDown = isDown;
                Time = time;
            }
        }

        // =========================================
        // 2. RING QUEUE
        // =========================================

        private readonly Transition[] _events;

        private int _head;
        private int _count;

        // Trạng thái vật lý, chưa qua SOCD.
        private InputButtons _rawHeld;

        // Held đã qua SOCD của tick trước.
        private InputButtons _previousCleanHeld;

        public int Capacity => _events.Length;
        public int PendingCount => _count;
        public InputButtons RawHeld => _rawHeld;

        // =========================================
        // 3. CONSTRUCTOR
        // =========================================

        public InputTimeline(
            int capacity = DefaultCapacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(capacity)
                );
            }

            _events = new Transition[capacity];

            Clear();
        }

        // =========================================
        // 4. ENQUEUE INPUT EVENT
        // =========================================

        public bool TryEnqueue(
            InputButtons button,
            bool isDown,
            double timestamp)
        {
            int bits = (int)button;

            // Chỉ chấp nhận đúng một nút hợp lệ.
            if (bits == 0 ||
                (bits & (bits - 1)) != 0 ||
                (button & InputButtons.All) != button)
            {
                throw new ArgumentException(
                    "Expected a single input button.",
                    nameof(button)
                );
            }

            if (double.IsNaN(timestamp) ||
                double.IsInfinity(timestamp))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timestamp)
                );
            }

            // Không tự ghi đè event chưa được xử lý.
            if (_count == _events.Length)
                return false;

            // Bảo toàn thứ tự callback.
            // Nếu timestamp đến sai thứ tự,
            // điều chỉnh event mới về timestamp cuối.
            if (_count > 0)
            {
                int last =
                    (_head + _count - 1)
                    % _events.Length;

                if (timestamp < _events[last].Time)
                {
                    timestamp = _events[last].Time;
                }
            }

            int tail =
                (_head + _count) % _events.Length;

            _events[tail] = new Transition(
                button,
                isDown,
                timestamp
            );

            _count++;

            return true;
        }

        // =========================================
        // 5. CONSUME EVENTS FOR ONE SIM TICK
        // =========================================

        public InputFrame ReadThrough(double cutoff)
        {
            if (double.IsNaN(cutoff) ||
                double.IsInfinity(cutoff))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cutoff)
                );
            }

            InputButtons attackPressed =
                InputButtons.None;

            InputButtons attackReleased =
                InputButtons.None;

            // Tiêu thụ mọi sự kiện đến hạn của tick.
            while (_count > 0)
            {
                Transition item = _events[_head];

                if (item.Time > cutoff)
                    break;

                _head =
                    (_head + 1) % _events.Length;

                _count--;

                bool wasHeld =
                    (_rawHeld & item.Button)
                    != InputButtons.None;

                // Bỏ qua event trùng trạng thái.
                if (wasHeld == item.IsDown)
                    continue;

                bool isAttack =
                    (item.Button & InputButtons.Attacks)
                    != InputButtons.None;

                if (item.IsDown)
                {
                    _rawHeld |= item.Button;

                    if (isAttack)
                        attackPressed |= item.Button;
                }
                else
                {
                    _rawHeld &= ~item.Button;

                    if (isAttack)
                        attackReleased |= item.Button;
                }
            }

            // SOCD chỉ xử lý sau khi đã áp dụng
            // toàn bộ event thuộc tick này.
            InputButtons cleanHeld =
                SocdCleaner.Clean(_rawHeld);

            // Direction edges là sự thay đổi hướng
            // đã qua SOCD giữa hai tick liên tiếp.
            InputButtons directionPressed =
                cleanHeld
                & ~_previousCleanHeld
                & InputButtons.Directions;

            InputButtons directionReleased =
                _previousCleanHeld
                & ~cleanHeld
                & InputButtons.Directions;

            InputFrame result = new InputFrame(
                cleanHeld,
                attackPressed | directionPressed,
                attackReleased | directionReleased
            );

            _previousCleanHeld = cleanHeld;

            return result;
        }

        // =========================================
        // 6. TICK TIME MAPPING
        // =========================================

        /// <summary>
        /// Ước lượng timestamp ranh giới của từng tick
        /// trong một Unity Update.
        ///
        /// now: thời gian theo timeline của Input System.
        /// remainder/frequency: phase sau Advance().
        /// </summary>
        public static double CutoffForStep(
            double now,
            int steps,
            int stepIndex,
            long remainder,
            long frequency)
        {
            if (steps <= 0 ||
                stepIndex < 0 ||
                stepIndex >= steps)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(stepIndex)
                );
            }

            if (frequency <= 0 ||
                remainder < 0 ||
                remainder >= frequency)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(remainder)
                );
            }

            double fractionalTick =
                (double)remainder / frequency;

            double ticksBehind =
                (steps - 1 - stepIndex)
                + fractionalTick;

            return now -
                ticksBehind / TickAccumulator.TickRate;
        }

        // =========================================
        // 7. CLEAR
        // =========================================

        public void Clear()
        {
            _head = 0;
            _count = 0;

            _rawHeld = InputButtons.None;

            _previousCleanHeld =
                InputButtons.None;
        }
    }
}
