
using System;

namespace FG.Sim
{
    // =============================================
    // 1. INPUT BUTTON BITMASK
    // =============================================

    [Flags]
    public enum InputButtons : ushort
    {
        None = 0,

        Left  = 1 << 0,
        Right = 1 << 1,
        Down  = 1 << 2,
        Up    = 1 << 3,

        Light  = 1 << 4,
        Medium = 1 << 5,
        Heavy  = 1 << 6,

        Horizontal = Left | Right,
        Vertical = Down | Up,

        Directions = Horizontal | Vertical,
        Attacks = Light | Medium | Heavy,

        All = Directions | Attacks
    }

    // =============================================
    // 2. SOCD CLEANER
    // =============================================

    /// <summary>
    /// Xử lý các hướng đối nghịch trước khi đưa
    /// input vào simulation.
    ///
    /// Left + Right = Neutral.
    /// Up + Down = Up.
    /// </summary>
    public static class SocdCleaner
    {
        public static InputButtons Clean(
            InputButtons raw)
        {
            // Loại bỏ những bit không được định nghĩa.
            InputButtons result =
                raw & InputButtons.All;

            // Left + Right -> Neutral.
            if ((result & InputButtons.Horizontal)
                == InputButtons.Horizontal)
            {
                result &= ~InputButtons.Horizontal;
            }

            // Up + Down -> Up.
            if ((result & InputButtons.Vertical)
                == InputButtons.Vertical)
            {
                result &= ~InputButtons.Down;
            }

            return result;
        }
    }

    // =============================================
    // 3. IMMUTABLE INPUT FRAME
    // =============================================

    /// <summary>
    /// Input của một fighter trong một simulation tick.
    ///
    /// Không chứa timestamp, UnityEngine hoặc số thực.
    /// </summary>
    public readonly struct InputFrame
    {
        public readonly InputButtons Held;
        public readonly InputButtons Pressed;
        public readonly InputButtons Released;

        public static readonly InputFrame Neutral =
            default;

        public InputFrame(
            InputButtons held,
            InputButtons pressed,
            InputButtons released)
        {
            Held = SocdCleaner.Clean(held);

            Pressed =
                pressed & InputButtons.All;

            Released =
                released & InputButtons.All;
        }

        // =========================================
        // 4. BUTTON QUERIES
        // =========================================

        private static bool ContainsAll(
            InputButtons source,
            InputButtons buttons)
        {
            return buttons != InputButtons.None
                && (source & buttons) == buttons;
        }

        public bool IsHeld(InputButtons buttons)
        {
            return ContainsAll(Held, buttons);
        }

        public bool WasPressed(InputButtons buttons)
        {
            return ContainsAll(Pressed, buttons);
        }

        public bool WasReleased(InputButtons buttons)
        {
            return ContainsAll(Released, buttons);
        }

        // =========================================
        // 5. ABSOLUTE DIRECTIONS
        // =========================================

        /// <summary>
        /// -1 = Left, 0 = Neutral, 1 = Right.
        /// Chưa tính Facing.
        /// </summary>
        public int AxisX
        {
            get
            {
                if (IsHeld(InputButtons.Left))
                    return -1;

                if (IsHeld(InputButtons.Right))
                    return 1;

                return 0;
            }
        }

        /// <summary>
        /// -1 = Down, 0 = Neutral, 1 = Up.
        /// </summary>
        public int AxisY
        {
            get
            {
                if (IsHeld(InputButtons.Up))
                    return 1;

                if (IsHeld(InputButtons.Down))
                    return -1;

                return 0;
            }
        }

        public bool HasDirection =>
            (Held & InputButtons.Directions)
            != InputButtons.None;

        public bool HasAnyPress =>
            Pressed != InputButtons.None;

        public bool HasAnyRelease =>
            Released != InputButtons.None;
    }
}
