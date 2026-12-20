
using System;

namespace FG.Sim
{
    // =============================================
    // 1. FIGHTER MOVEMENT SETTINGS
    // =============================================

    public readonly struct FighterMovementSettings
    {
        public readonly Fix ForwardWalkSpeed;
        public readonly Fix BackwardWalkSpeed;

        public readonly Fix GroundAcceleration;
        public readonly Fix GroundDeceleration;

        // Default placeholder settings.
        public static readonly FighterMovementSettings Default =
            new FighterMovementSettings(
                forwardWalkSpeed: Fix.FromRaw(60),
                backwardWalkSpeed: Fix.FromRaw(40),
                groundAcceleration: Fix.FromRaw(20),
                groundDeceleration: Fix.FromRaw(20)
            );

        public FighterMovementSettings(
            Fix forwardWalkSpeed,
            Fix backwardWalkSpeed,
            Fix groundAcceleration,
            Fix groundDeceleration)
        {
            ForwardWalkSpeed = forwardWalkSpeed;
            BackwardWalkSpeed = backwardWalkSpeed;

            GroundAcceleration = groundAcceleration;
            GroundDeceleration = groundDeceleration;

            Validate();
        }

        internal void Validate()
        {
            ValidatePositive(
                ForwardWalkSpeed,
                nameof(ForwardWalkSpeed)
            );

            ValidatePositive(
                BackwardWalkSpeed,
                nameof(BackwardWalkSpeed)
            );

            ValidatePositive(
                GroundAcceleration,
                nameof(GroundAcceleration)
            );

            ValidatePositive(
                GroundDeceleration,
                nameof(GroundDeceleration)
            );
        }

        private static void ValidatePositive(
            Fix value,
            string parameterName)
        {
            if (value <= Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Movement values must be positive."
                );
            }
        }
    }

    // =============================================
    // 2. DETERMINISTIC FIGHTER MOVEMENT
    // =============================================

    public static class FighterMovement
    {
        // =========================================
        // 3. ADVANCE GROUND MOVEMENT
        // =========================================

        internal static FighterState Integrate(FighterState fighter, FighterMovementSettings ground,
            MobilitySettings air)
        {
            if (fighter.IsAirborne &&
                fighter.StateId != FighterStateId.PreJump &&
                fighter.StateId != FighterStateId.Landing)
            {
                Fix airborneX = fighter.PositionX + fighter.VelocityX;
                Fix airborneY = fighter.PositionY + fighter.VelocityY;
                if (airborneY <= Fix.Zero)
                {
                    if (fighter.StateId == FighterStateId.Attack)
                        return ApplyLandingOutcome(fighter.FinishMove(FighterStateId.Landing)
                            .WithAirborne(false)
                            .WithKinematics(airborneX, Fix.Zero, Fix.Zero, Fix.Zero), endCombo: true);
                    if (fighter.StateId == FighterStateId.Hitstun ||
                        fighter.StateId == FighterStateId.Blockstun ||
                        fighter.StateId == FighterStateId.Thrown)
                        return ApplyLandingOutcome(fighter.WithAirborne(false)
                            .WithKinematics(airborneX, Fix.Zero, Fix.Zero, Fix.Zero), endCombo: false);
                    return ApplyLandingOutcome(fighter.AdvanceState(FighterStateId.Landing, 0, 0)
                        .WithAirborne(false)
                        .WithKinematics(airborneX, Fix.Zero, Fix.Zero, Fix.Zero), endCombo: true);
                }

                return fighter.WithKinematics(airborneX, airborneY,
                    fighter.VelocityX, fighter.VelocityY - ScaleGravity(air.Gravity,
                        fighter.CombatData.GravityScalePermille));
            }

            switch (fighter.StateId)
            {
                case FighterStateId.PreJump:
                case FighterStateId.Landing:
                    return fighter;
                case FighterStateId.Knockdown:
                case FighterStateId.Wakeup:
                    return fighter.WithKinematics(fighter.PositionX, Fix.Zero, Fix.Zero, Fix.Zero);
                case FighterStateId.Attack:
                case FighterStateId.Hitstun:
                case FighterStateId.Blockstun:
                case FighterStateId.Thrown:
                    return fighter.WithKinematics(fighter.PositionX, Fix.Zero, Fix.Zero, Fix.Zero);
                case FighterStateId.Dash:
                case FighterStateId.Backdash:
                    return fighter.WithKinematics(fighter.PositionX + fighter.VelocityX, Fix.Zero,
                        fighter.VelocityX, Fix.Zero);
                case FighterStateId.Air:
                case FighterStateId.AirDash:
                    var x = fighter.PositionX + fighter.VelocityX;
                    var y = fighter.PositionY + fighter.VelocityY;
                    if (y <= Fix.Zero)
                        return fighter.AdvanceState(FighterStateId.Landing, 0, 0)
                            .WithKinematics(x, Fix.Zero, Fix.Zero, Fix.Zero);
                    return fighter.WithKinematics(x, y, fighter.VelocityX, fighter.VelocityY - air.Gravity);
                default:
                    return AdvanceGround(fighter, ground);
            }
        }

        private static FighterState ApplyLandingOutcome(FighterState fighter, bool endCombo)
        {
            if (fighter.CombatData.PendingKnockdown != KnockdownType.None)
                return fighter.EnterPendingKnockdown();
            return endCombo && fighter.CombatData.ComboActive
                ? fighter.WithCombatData(fighter.CombatData.EndCombo())
                : fighter;
        }

        private static Fix ScaleGravity(Fix gravity, int scalePermille) =>
            Fix.FromRaw((int)((long)gravity.Raw * scalePermille / 1000));

        public static FighterState AdvanceGround(
            FighterState fighter,
            FighterMovementSettings settings)
        {
            settings.Validate();

            Numpad.ValidateFacing(fighter.Facing);

            Fix nextVelocityX;

            switch (fighter.StateId)
            {
                case FighterStateId.Idle:

                    nextVelocityX = MoveTowards(
                        fighter.VelocityX,
                        Fix.Zero,
                        settings.GroundDeceleration
                    );

                    break;

                case FighterStateId.WalkF:

                    nextVelocityX = CalculateWalkVelocity(
                        fighter.VelocityX,
                        GetTargetVelocityX(
                            fighter,
                            settings
                        ),
                        settings
                    );

                    break;

                case FighterStateId.WalkB:

                    nextVelocityX = CalculateWalkVelocity(
                        fighter.VelocityX,
                        GetTargetVelocityX(
                            fighter,
                            settings
                        ),
                        settings
                    );

                    break;

                case FighterStateId.Crouch:

                    // Không trượt khi crouch.
                    nextVelocityX = Fix.Zero;

                    break;

                default:

                    throw new InvalidOperationException(
                        $"Ground movement not implemented " +
                        $"for state: {fighter.StateId}"
                    );
            }

            // =====================================
            // POSITION INTEGRATION
            // =====================================

            Fix nextPositionX =
                fighter.PositionX + nextVelocityX;

            // Bước 8 chỉ xử lý grounded fighter.
            // Ground Y = 0, Vertical Velocity = 0.

            return fighter.WithKinematics(
                positionX: nextPositionX,
                positionY: Fix.Zero,
                velocityX: nextVelocityX,
                velocityY: Fix.Zero
            );
        }

        // =========================================
        // 4. TARGET VELOCITY
        // =========================================

        public static Fix GetTargetVelocityX(
            FighterState fighter,
            FighterMovementSettings settings)
        {
            Numpad.ValidateFacing(fighter.Facing);

            int facingSign = (int)fighter.Facing;

            switch (fighter.StateId)
            {
                case FighterStateId.WalkF:

                    return settings.ForwardWalkSpeed
                        * facingSign;

                case FighterStateId.WalkB:

                    return settings.BackwardWalkSpeed
                        * -facingSign;

                case FighterStateId.Idle:
                case FighterStateId.Crouch:

                    return Fix.Zero;

                default:

                    throw new InvalidOperationException(
                        $"Target velocity not implemented " +
                        $"for state: {fighter.StateId}"
                    );
            }
        }

        // =========================================
        // 5. WALK ACCELERATION / DECELERATION
        // =========================================

        private static Fix CalculateWalkVelocity(
            Fix current,
            Fix target,
            FighterMovementSettings settings)
        {
            if (current == target)
                return target;

            // Khi đảo hướng, phải giảm tốc về 0
            // trước khi tăng tốc theo hướng mới.

            bool oppositeDirection =
                (current > Fix.Zero &&
                 target < Fix.Zero) ||

                (current < Fix.Zero &&
                 target > Fix.Zero);

            if (oppositeDirection)
            {
                return MoveTowards(
                    current,
                    Fix.Zero,
                    settings.GroundDeceleration
                );
            }

            // Dùng long để tránh overflow khi
            // tính trị tuyệt đối của int.MinValue.

            long currentMagnitude =
                Math.Abs((long)current.Raw);

            long targetMagnitude =
                Math.Abs((long)target.Raw);

            Fix delta =
                currentMagnitude > targetMagnitude
                    ? settings.GroundDeceleration
                    : settings.GroundAcceleration;

            return MoveTowards(
                current,
                target,
                delta
            );
        }

        // =========================================
        // 6. FIXED-POINT MOVE TOWARDS
        // =========================================

        public static Fix MoveTowards(
            Fix current,
            Fix target,
            Fix maxDelta)
        {
            if (maxDelta < Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxDelta)
                );
            }

            // Sử dụng long cho phép tính trung gian.
            long difference =
                (long)target.Raw - current.Raw;

            long delta =
                maxDelta.Raw;

            // Không vượt quá target.
            if (difference >= -delta &&
                difference <= delta)
            {
                return target;
            }

            long result;

            if (difference > 0)
            {
                result =
                    (long)current.Raw + delta;
            }
            else
            {
                result =
                    (long)current.Raw - delta;
            }

            return Fix.FromRaw(
                checked((int)result)
            );
        }
    }
}
