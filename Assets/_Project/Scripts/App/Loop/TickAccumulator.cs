
using System;
using FG.Sim;

namespace FG.App
{
    /// <summary>
    /// Chuyển thời gian thực thành số tick mô phỏng.
    ///
    /// Không tự đọc đồng hồ hệ thống.
    /// Không sử dụng UnityEngine.
    /// Không sử dụng float hoặc double.
    ///
    /// Caller cung cấp elapsedCounterTicks.
    /// </summary>
    public sealed class TickAccumulator
    {
        // =========================================
        // 1. CONSTANTS
        // =========================================

        public const int TickRate =
            SimInfo.TicksPerSecond;

        public const int MaxCatchUpTicks = 5;

        // =========================================
        // 2. INTERNAL STATE
        // =========================================

        // Số đơn vị đồng hồ trong một giây.
        private readonly long _frequency;

        // Giới hạn lượng phase nhận mỗi lần Advance.
        private readonly long _maxIncomingPhase;

        // Phần thời gian chưa đủ tạo thành một tick.
        private long _phase;

        // =========================================
        // 3. PUBLIC PROPERTIES
        // =========================================

        public long Frequency => _frequency;

        public long Remainder => _phase;

        public bool WasClamped { get; private set; }

        // =========================================
        // 4. CONSTRUCTOR
        // =========================================

        public TickAccumulator(long frequency)
        {
            // Đảm bảo phase trung gian không tràn long.
            if (frequency <= 0 ||
                frequency >
                long.MaxValue / (MaxCatchUpTicks + 1))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(frequency),
                    "Invalid clock frequency."
                );
            }

            _frequency = frequency;

            _maxIncomingPhase =
                frequency * MaxCatchUpTicks;

            _phase = 0;
            WasClamped = false;
        }

        // =========================================
        // 5. ADVANCE CLOCK
        // =========================================

        /// <summary>
        /// Nhận thời gian thực đã trôi qua.
        /// Trả về số Simulation Tick cần thực hiện.
        ///
        /// Kết quả luôn nằm trong khoảng 0..5.
        /// </summary>
        public int Advance(long elapsedCounterTicks)
        {
            if (elapsedCounterTicks < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(elapsedCounterTicks)
                );
            }

            // Kiểm tra trước khi nhân để tránh overflow.
            WasClamped =
                elapsedCounterTicks >
                _maxIncomingPhase / TickRate;

            long incomingPhase;

            if (WasClamped)
            {
                incomingPhase = _maxIncomingPhase;
            }
            else
            {
                incomingPhase =
                    elapsedCounterTicks * TickRate;
            }

            // Tích lũy lượng thời gian mới.
            _phase += incomingPhase;

            // Tính số tick hoàn chỉnh.
            int steps = (int)(_phase / _frequency);

            // Giữ phần dư cho Render Frame tiếp theo.
            _phase %= _frequency;

            return steps;
        }
    }
}
