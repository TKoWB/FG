
using System;

namespace FG.Sim
{
    // =============================================
    // 1. BUFFER COMMAND TYPES
    // =============================================

    public enum BufferCommand : byte
    {
        Jump = 0,

        ForwardDash = 1,
        BackDash = 2,

        Light = 3,
        Medium = 4,
        Heavy = 5
    }

    // =============================================
    // 2. BUFFER SETTINGS
    // =============================================

    public readonly struct InputBufferSettings
    {
        public const int MaxWindowTicks = 128;

        public readonly int NormalTicks;
        public readonly int JumpTicks;
        public readonly int DashTicks;

        public static readonly InputBufferSettings Default =
            new InputBufferSettings(
                normalTicks: 5,
                jumpTicks: 4,
                dashTicks: 4
            );

        public InputBufferSettings(
            int normalTicks,
            int jumpTicks,
            int dashTicks)
        {
            NormalTicks = normalTicks;
            JumpTicks = jumpTicks;
            DashTicks = dashTicks;

            Validate();
        }

        internal void Validate()
        {
            ValidateWindow(
                NormalTicks,
                nameof(NormalTicks)
            );

            ValidateWindow(
                JumpTicks,
                nameof(JumpTicks)
            );

            ValidateWindow(
                DashTicks,
                nameof(DashTicks)
            );
        }

        private static void ValidateWindow(
            int ticks,
            string name)
        {
            if (ticks < 1 ||
                ticks > MaxWindowTicks)
            {
                throw new ArgumentOutOfRangeException(
                    name
                );
            }
        }

        public int GetWindow(
            BufferCommand command)
        {
            switch (command)
            {
                case BufferCommand.Jump:
                    return JumpTicks;

                case BufferCommand.ForwardDash:
                case BufferCommand.BackDash:
                    return DashTicks;

                case BufferCommand.Light:
                case BufferCommand.Medium:
                case BufferCommand.Heavy:
                    return NormalTicks;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(command)
                    );
            }
        }
    }

    // =============================================
    // 3. IMMUTABLE BUFFERED INPUT
    // =============================================

    public readonly struct BufferedInput
    {
        public readonly BufferCommand Command;

        // Global Simulation Tick nhận input.
        public readonly long SourceTick;

        // Buffer Clock tại thời điểm bắt đầu
        // tính thời hạn của lệnh.
        public readonly long BufferedAt;

        public readonly int WindowTicks;

        internal BufferedInput(
            BufferCommand command,
            long sourceTick,
            long bufferedAt,
            int windowTicks)
        {
            Command = command;
            SourceTick = sourceTick;
            BufferedAt = bufferedAt;
            WindowTicks = windowTicks;
        }

        public int RemainingAt(long bufferTick)
        {
            if (bufferTick < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bufferTick)
                );
            }

            // Input nhận trong Hitstop có thể
            // bắt đầu tính từ tick hoạt động tiếp theo.
            if (bufferTick <= BufferedAt)
                return WindowTicks;

            long age = bufferTick - BufferedAt;

            if (age >= WindowTicks)
                return 0;

            return WindowTicks - (int)age;
        }
    }

    // =============================================
    // 4. INPUT BUFFER
    // =============================================

    public sealed class InputBuffer
    {
        public const int CommandCount = 6;

        private readonly InputBufferSettings _settings;

        // Một slot riêng cho mỗi loại command.
        private readonly BufferedInput[] _slots;

        private readonly bool[] _occupied;

        private long _clock;

        private bool _frozen;

        // =========================================
        // 5. PUBLIC PROPERTIES
        // =========================================

        public InputBufferSettings Settings =>
            _settings;

        public long Clock => _clock;

        public bool IsFrozen => _frozen;

        public int Count
        {
            get
            {
                int count = 0;

                for (int i = 0;
                     i < CommandCount;
                     i++)
                {
                    if (_occupied[i])
                        count++;
                }

                return count;
            }
        }

        public bool IsEmpty => Count == 0;

        // =========================================
        // 6. CONSTRUCTORS
        // =========================================

        public InputBuffer()
            : this(InputBufferSettings.Default)
        {
        }

        public InputBuffer(
            InputBufferSettings settings)
        {
            settings.Validate();

            _settings = settings;

            _slots =
                new BufferedInput[CommandCount];

            _occupied =
                new bool[CommandCount];

            _clock = 0;
            _frozen = false;
        }

        // =========================================
        // 7. ADVANCE BUFFER CLOCK
        // =========================================

        /// <summary>
        /// Gọi đúng một lần cho mỗi simulation tick.
        ///
        /// Frozen = true:
        /// không tăng buffer clock, không hết hạn lệnh.
        /// </summary>
        public void Advance(bool frozen = false)
        {
            _frozen = frozen;

            if (_frozen)
                return;

            _clock = checked(_clock + 1);

            RemoveExpired();
        }

        private void RemoveExpired()
        {
            for (int i = 0;
                 i < CommandCount;
                 i++)
            {
                if (!_occupied[i])
                    continue;

                int remaining =
                    _slots[i].RemainingAt(_clock);

                if (remaining == 0)
                {
                    ClearSlot(i);
                }
            }
        }

        // =========================================
        // 8. CAPTURE INPUT FRAME
        // =========================================

        /// <summary>
        /// Chuyển input edge thành yêu cầu gameplay.
        ///
        /// Không dùng Held để làm mới buffer.
        /// </summary>
        public void CaptureFrame(
            InputFrame frame,
            long sourceTick,
            int? attackWindowTicks = null)
        {
            ValidateSourceTick(sourceTick);
            int attackWindow = attackWindowTicks ?? _settings.NormalTicks;
            ValidateWindow(attackWindow, nameof(attackWindowTicks));

            if (frame.WasPressed(InputButtons.Up))
            {
                Request(
                    BufferCommand.Jump,
                    sourceTick
                );
            }

            if (frame.WasPressed(InputButtons.Light))
            {
                Request(
                    BufferCommand.Light,
                    sourceTick,
                    attackWindow
                );
            }

            if (frame.WasPressed(InputButtons.Medium))
            {
                Request(
                    BufferCommand.Medium,
                    sourceTick,
                    attackWindow
                );
            }

            if (frame.WasPressed(InputButtons.Heavy))
            {
                Request(
                    BufferCommand.Heavy,
                    sourceTick,
                    attackWindow
                );
            }
        }

        // =========================================
        // 9. REQUEST COMMAND
        // =========================================

        /// <summary>
        /// Tạo yêu cầu mới hoặc thay thế yêu cầu cũ
        /// thuộc cùng một loại command.
        ///
        /// Dash và Motion Parser sẽ sử dụng API này.
        /// </summary>
        public void Request(
            BufferCommand command,
            long sourceTick)
        {
            Request(command, sourceTick, _settings.GetWindow(command));
        }

        private void Request(
            BufferCommand command,
            long sourceTick,
            int window)
        {
            ValidateSourceTick(sourceTick);
            ValidateWindow(window, nameof(window));

            int index = IndexOf(command);

            // Input nhận trong Hitstop bắt đầu
            // tính thời hạn ở tick hoạt động kế tiếp.
            long bufferedAt =
                _frozen
                    ? checked(_clock + 1)
                    : _clock;

            _slots[index] = new BufferedInput(
                command,
                sourceTick,
                bufferedAt,
                window
            );

            _occupied[index] = true;
        }

        private static void ValidateWindow(int ticks, string name)
        {
            if (ticks < 1 || ticks > InputBufferSettings.MaxWindowTicks)
                throw new ArgumentOutOfRangeException(name);
        }

        // =========================================
        // 10. READ WITHOUT CONSUMING
        // =========================================

        public bool TryPeek(
            BufferCommand command,
            out BufferedInput input)
        {
            int index = IndexOf(command);

            if (!_occupied[index])
            {
                input = default;
                return false;
            }

            input = _slots[index];

            return true;
        }

        public bool HasPending(
            BufferCommand command)
        {
            return TryPeek(
                command,
                out _
            );
        }

        public int GetRemainingTicks(
            BufferCommand command)
        {
            if (!TryPeek(command, out var input))
                return 0;

            return input.RemainingAt(_clock);
        }

        // =========================================
        // 11. CONSUME COMMAND
        // =========================================

        /// <summary>
        /// Lấy và xóa yêu cầu.
        ///
        /// Chỉ gọi khi FSM xác nhận có thể thực hiện.
        /// Không consume trong Hitstop.
        /// </summary>
        public bool TryConsume(
            BufferCommand command,
            out BufferedInput input)
        {
            int index = IndexOf(command);

            if (_frozen || !_occupied[index])
            {
                input = default;
                return false;
            }

            input = _slots[index];

            ClearSlot(index);

            return true;
        }

        // =========================================
        // 12. REMOVE SINGLE COMMAND
        // =========================================

        public void Discard(
            BufferCommand command)
        {
            ClearSlot(IndexOf(command));
        }

        // =========================================
        // 13. CLEAR ALL COMMANDS
        // =========================================

        public void Clear()
        {
            Array.Clear(
                _occupied,
                0,
                _occupied.Length
            );

            Array.Clear(
                _slots,
                0,
                _slots.Length
            );

            // Không reset Clock.
            // Clock thuộc timeline của fighter.
        }

        public void Reset()
        {
            Clear();
            _clock = 0;
            _frozen = false;
        }

        internal void CopyStateTo(
            BufferedInput[] slots,
            bool[] occupied,
            out long clock,
            out bool frozen)
        {
            if (slots == null || slots.Length != CommandCount ||
                occupied == null || occupied.Length != CommandCount)
                throw new ArgumentException("Input buffer snapshot capacity mismatch.");

            Array.Copy(_slots, slots, CommandCount);
            Array.Copy(_occupied, occupied, CommandCount);
            clock = _clock;
            frozen = _frozen;
        }

        internal void RestoreStateFrom(
            BufferedInput[] slots,
            bool[] occupied,
            long clock,
            bool frozen)
        {
            if (slots == null || slots.Length != CommandCount ||
                occupied == null || occupied.Length != CommandCount ||
                clock < 0)
                throw new ArgumentException("Input buffer snapshot is invalid.");

            Array.Copy(slots, _slots, CommandCount);
            Array.Copy(occupied, _occupied, CommandCount);
            _clock = clock;
            _frozen = frozen;
        }

        private void ClearSlot(int index)
        {
            _occupied[index] = false;
            _slots[index] = default;
        }

        // =========================================
        // 14. VALIDATION
        // =========================================

        private static int IndexOf(
            BufferCommand command)
        {
            int index = (int)command;

            if (index < 0 ||
                index >= CommandCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(command)
                );
            }

            return index;
        }

        private static void ValidateSourceTick(
            long tick)
        {
            if (tick <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tick)
                );
            }
        }
    }
}
