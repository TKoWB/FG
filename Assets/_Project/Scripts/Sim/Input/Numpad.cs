
using System;

namespace FG.Sim
{
    // =============================================
    // 1. FACING
    // =============================================

    public enum Facing : sbyte
    {
        Left = -1,
        Right = 1
    }

    // =============================================
    // 2. NUMPAD DIRECTION
    // =============================================

    public enum NumpadDirection : byte
    {
        DownBack = 1,
        Down = 2,
        DownForward = 3,

        Back = 4,
        Neutral = 5,
        Forward = 6,

        UpBack = 7,
        Up = 8,
        UpForward = 9
    }

    // =============================================
    // 3. NUMPAD CONVERSION
    // =============================================

    public static class Numpad
    {
        public static NumpadDirection FromFrame(
            InputFrame frame,
            Facing facing)
        {
            return FromAxes(
                frame.AxisX,
                frame.AxisY,
                facing
            );
        }

        public static NumpadDirection FromButtons(
            InputButtons buttons,
            Facing facing)
        {
            InputFrame frame = new InputFrame(
                buttons,
                InputButtons.None,
                InputButtons.None
            );

            return FromFrame(frame, facing);
        }

        public static NumpadDirection FromAxes(
            int absoluteX,
            int absoluteY,
            Facing facing)
        {
            ValidateFacing(facing);

            if (absoluteX < -1 || absoluteX > 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(absoluteX)
                );
            }

            if (absoluteY < -1 || absoluteY > 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(absoluteY)
                );
            }

            int relativeX =
                absoluteX * (int)facing;

            int direction =
                5 + relativeX + absoluteY * 3;

            return (NumpadDirection)direction;
        }

        // =========================================
        // 4. DIRECTION QUERIES
        // =========================================

        public static bool IsForward(
            NumpadDirection direction)
        {
            return
                direction == NumpadDirection.Forward ||
                direction == NumpadDirection.DownForward ||
                direction == NumpadDirection.UpForward;
        }

        public static bool IsBack(
            NumpadDirection direction)
        {
            return
                direction == NumpadDirection.Back ||
                direction == NumpadDirection.DownBack ||
                direction == NumpadDirection.UpBack;
        }

        public static bool IsDown(
            NumpadDirection direction)
        {
            return
                direction == NumpadDirection.Down ||
                direction == NumpadDirection.DownBack ||
                direction == NumpadDirection.DownForward;
        }

        public static bool IsUp(
            NumpadDirection direction)
        {
            return
                direction == NumpadDirection.Up ||
                direction == NumpadDirection.UpBack ||
                direction == NumpadDirection.UpForward;
        }

        public static bool IsNeutral(
            NumpadDirection direction)
        {
            return direction ==
                NumpadDirection.Neutral;
        }

        // =========================================
        // 5. VALIDATION
        // =========================================

        public static void ValidateFacing(
            Facing facing)
        {
            if (facing != Facing.Left &&
                facing != Facing.Right)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(facing)
                );
            }
        }
    }
}
