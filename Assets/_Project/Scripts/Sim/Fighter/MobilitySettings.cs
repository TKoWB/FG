using System;

namespace FG.Sim
{
    // Speeds and gravity are fixed-point raw units per logical tick.
    public readonly struct MobilitySettings
    {
        public readonly int PreJumpTicks, LandingTicks, TapWindow, DashTicks, BackDashTicks, AirDashTicks, MaxAirDashes;
        public readonly Fix JumpSpeed, AirSpeed, Gravity, DashSpeed, BackDashSpeed, AirDashSpeed;

        public static readonly MobilitySettings Default = new MobilitySettings(preJumpTicks: 3);

        public MobilitySettings(int preJumpTicks, int landingTicks = 3, int tapWindow = 10,
            int dashTicks = 8, int backDashTicks = 6, int airDashTicks = 6, int maxAirDashes = 1,
            int jumpSpeed = 240, int airSpeed = 80, int gravity = 16,
            int dashSpeed = 180, int backDashSpeed = 150, int airDashSpeed = 200)
        {
            PreJumpTicks = Positive(preJumpTicks);
            LandingTicks = Positive(landingTicks);
            TapWindow = Positive(tapWindow);
            DashTicks = Positive(dashTicks);
            BackDashTicks = Positive(backDashTicks);
            AirDashTicks = Positive(airDashTicks);
            if (maxAirDashes < 0 || maxAirDashes > 255)
                throw new ArgumentOutOfRangeException(nameof(maxAirDashes));
            MaxAirDashes = maxAirDashes;
            JumpSpeed = Fix.FromRaw(Positive(jumpSpeed));
            AirSpeed = Fix.FromRaw(Positive(airSpeed));
            Gravity = Fix.FromRaw(Positive(gravity));
            DashSpeed = Fix.FromRaw(Positive(dashSpeed));
            BackDashSpeed = Fix.FromRaw(Positive(backDashSpeed));
            AirDashSpeed = Fix.FromRaw(Positive(airDashSpeed));
        }

        // Bounds also keep even the slowest-gravity jump apex representable.
        private static int Positive(int value)
        {
            if (value < 1 || value > 32767) throw new ArgumentOutOfRangeException(nameof(value));
            return value;
        }
    }

    internal struct DashTap
    {
        internal long Tick;
        internal int Axis;
        internal Facing Facing;

        internal void Capture(InputFrame frame, InputFrame previous, Facing facing, long tick,
            int window, InputBuffer buffer)
        {
            if (Axis != 0 && (facing != Facing || tick - Tick > window))
                this = default;

            int axis = frame.AxisX;
            if (frame.AxisY != 0)
            {
                this = default;
                return;
            }
            if (axis == 0 || axis == previous.AxisX) return;
            if (previous.AxisX != 0)
            {
                this = default;
                return;
            }

            if (axis == Axis)
            {
                var command = axis == (int)facing ? BufferCommand.ForwardDash : BufferCommand.BackDash;
                buffer.Request(command, tick);
                this = default;
            }
            else
            {
                Axis = axis;
                Facing = facing;
                Tick = tick;
            }
        }
    }
}
