
using System;

namespace FG.Sim
{
    public static class FighterFsm
    {
        public static Facing FacingToward(
            Fix selfX,
            Fix opponentX,
            Facing currentFacing)
        {
            Numpad.ValidateFacing(currentFacing);

            if (opponentX > selfX)
                return Facing.Right;

            if (opponentX < selfX)
                return Facing.Left;

            return currentFacing;
        }

        public static FighterState Advance(
            FighterState fighter,
            InputFrame input)
        {
            switch (fighter.StateId)
            {
                case FighterStateId.Idle:
                case FighterStateId.WalkF:
                case FighterStateId.WalkB:
                case FighterStateId.Crouch:

                    return AdvanceGround(
                        fighter,
                        input
                    );

                default:

                    throw new InvalidOperationException(
                        $"FSM state not implemented: " +
                        $"{fighter.StateId}"
                    );
            }
        }

        internal static FighterState Resolve(FighterState fighter, InputFrame input, InputBuffer buffer,
            InputHistory history, CharacterDefinition character, MobilitySettings settings, long currentTick)
        {
            var state = fighter.StateId;
            switch (state)
            {
                case FighterStateId.Attack:
                    if (!character.TryGetMove(fighter.ActiveMoveId, out MoveDefinition move))
                        throw new InvalidOperationException($"Active move ID {fighter.ActiveMoveId} is not present in character '{character.Id}'.");
                    if (MoveResolver.TryResolve(character, fighter, buffer, history, currentTick,
                            move, fighter.MoveOutcome, out FighterState canceledMove, out _))
                        return canceledMove;
                    if (fighter.StateFrame < move.TotalFrames - 1)
                        return fighter.AdvanceState(FighterStateId.Attack);
                    return fighter.FinishMove(fighter.IsAirborne ? FighterStateId.Air : FighterStateId.Idle);

                case FighterStateId.Hitstun:
                case FighterStateId.Blockstun:
                case FighterStateId.Thrown:
                    if (fighter.StunRemaining > 0)
                        return fighter.AdvanceState(state).WithStunRemaining(fighter.StunRemaining - 1);
                    fighter = fighter.WithCombatData(fighter.CombatData.EndCombo());
                    if (fighter.IsAirborne)
                        fighter = fighter.AdvanceState(FighterStateId.Air);
                    else
                        fighter = fighter.AdvanceState(FighterStateId.Idle)
                            .WithKinematics(fighter.PositionX, Fix.Zero, Fix.Zero, Fix.Zero);
                    break;

                case FighterStateId.Knockdown:
                    if (fighter.CombatData.QuickRiseAvailable && input.WasPressed(InputButtons.Up))
                    {
                        buffer.TryConsume(BufferCommand.Jump, out _);
                        return fighter.AdvanceState(state)
                            .WithStunRemaining(Math.Min(fighter.StunRemaining, character.ComboRules.QuickRiseTicks))
                            .WithCombatData(fighter.CombatData.ConsumeQuickRise());
                    }
                    buffer.TryConsume(BufferCommand.Jump, out _);
                    if (fighter.StunRemaining > 1)
                        return fighter.AdvanceState(state).WithStunRemaining(fighter.StunRemaining - 1);
                    return fighter.StartWakeup(character.ComboRules.WakeupTicks);

                case FighterStateId.Wakeup:
                    if (MoveResolver.TryResolve(character, fighter, buffer, history, currentTick,
                            null, CancelCondition.None, out FighterState reversal, out _, reversalOnly: true))
                        return reversal;
                    if (fighter.StunRemaining > 1)
                        return fighter.AdvanceState(state).WithStunRemaining(fighter.StunRemaining - 1);
                    buffer.TryConsume(BufferCommand.Light, out _);
                    buffer.TryConsume(BufferCommand.Medium, out _);
                    buffer.TryConsume(BufferCommand.Heavy, out _);
                    return fighter.AdvanceState(FighterStateId.Idle)
                        .WithStunRemaining(0)
                        .WithCombatData(fighter.CombatData.EndCombo());

                case FighterStateId.PreJump:
                    if (fighter.StateFrame < settings.PreJumpTicks - 1) return fighter.AdvanceState(state);
                    return fighter.AdvanceState(FighterStateId.Air).WithAirborne(true)
                        .WithKinematics(fighter.PositionX, Fix.Zero,
                            settings.AirSpeed * fighter.JumpAxis, settings.JumpSpeed);

                case FighterStateId.AirDash:
                    if (fighter.StateFrame < settings.AirDashTicks - 1) return fighter.AdvanceState(state);
                    goto case FighterStateId.Air;

                case FighterStateId.Air:
                    if (fighter.AirDashesUsed < settings.MaxAirDashes &&
                        TryDash(buffer, fighter.Facing, out int airAxis))
                    {
                        // Consecutive air dashes are separate actions, each starting at frame zero.
                        return fighter.StartAirDash(airAxis, settings.AirDashSpeed);
                    }
                    if (state == FighterStateId.AirDash)
                        fighter = fighter.WithKinematics(fighter.PositionX, fighter.PositionY,
                            settings.AirSpeed * fighter.JumpAxis, fighter.VelocityY);
                    if (MoveResolver.TryResolve(character, fighter, buffer, history, currentTick,
                            null, CancelCondition.None, out FighterState airAttack, out _))
                        return airAttack;
                    return fighter.AdvanceState(FighterStateId.Air);

                case FighterStateId.Landing:
                    if (fighter.StateFrame < settings.LandingTicks - 1) return fighter.AdvanceState(state);
                    break;
                case FighterStateId.Dash:
                case FighterStateId.Backdash:
                    int duration = state == FighterStateId.Dash ? settings.DashTicks : settings.BackDashTicks;
                    if (fighter.StateFrame < duration - 1) return fighter.AdvanceState(state);
                    fighter = fighter.WithKinematics(fighter.PositionX, Fix.Zero, Fix.Zero, Fix.Zero);
                    break;
            }

            if (buffer.TryConsume(BufferCommand.Jump, out _))
                return fighter.AdvanceState(FighterStateId.PreJump, input.AxisX, 0)
                    .WithKinematics(fighter.PositionX, Fix.Zero, Fix.Zero, Fix.Zero);

            if (TryDash(buffer, fighter.Facing, out int axis))
            {
                bool forward = axis == (int)fighter.Facing;
                var dash = forward ? FighterStateId.Dash : FighterStateId.Backdash;
                var speed = forward ? settings.DashSpeed : settings.BackDashSpeed;
                return new FighterState(fighter.PositionX, Fix.Zero, speed * axis, Fix.Zero,
                    fighter.Facing, dash, 0);
            }

            if (fighter.StateId == FighterStateId.Idle ||
                fighter.StateId == FighterStateId.WalkF ||
                fighter.StateId == FighterStateId.WalkB ||
                fighter.StateId == FighterStateId.Crouch ||
                fighter.StateId == FighterStateId.Air)
            {
                if (                MoveResolver.TryResolve(character, fighter, buffer, history, currentTick,
                    null, CancelCondition.None, out FighterState attacking, out _))
                    return attacking;
            }

            return AdvanceGround(fighter, input);
        }

        private static bool TryDash(InputBuffer buffer, Facing facing, out int axis)
        {
            axis = (int)facing;
            if (buffer.TryConsume(BufferCommand.ForwardDash, out _)) return true;
            axis = -axis;
            return buffer.TryConsume(BufferCommand.BackDash, out _);
        }

        private static FighterState AdvanceGround(
            FighterState fighter,
            InputFrame input)
        {
            NumpadDirection direction =
                Numpad.FromFrame(
                    input,
                    fighter.Facing
                );

            FighterStateId nextState;

            if (Numpad.IsDown(direction))
            {
                nextState = FighterStateId.Crouch;
            }
            else if (Numpad.IsForward(direction))
            {
                nextState = FighterStateId.WalkF;
            }
            else if (Numpad.IsBack(direction))
            {
                nextState = FighterStateId.WalkB;
            }
            else
            {
                nextState = FighterStateId.Idle;
            }

            return fighter.AdvanceState(nextState);
        }
    }
}
