using FG.Sim;

namespace FG.App
{
    public enum TrainingPlayerTarget : byte
    {
        P1,
        P2,
        Both
    }

    public enum TrainingDummyMode : byte
    {
        Idle,
        Crouch,
        BlockStanding,
        BlockCrouch,
        BlockAll,
        RepeatJump,
        WakeupReversal,
        ThrowTech
    }

    public sealed class TrainingDummyInputProvider
    {
        private TrainingDummyMode _mode;
        private bool _reversalSequenceActive;
        private int _reversalSequencePhase;
        private long _nextReversalSequenceTick;
        private MoveDefinition _activeReversal;
        private bool _throwWasActive;

        public TrainingDummyMode Mode => _mode;

        public TrainingDummyMode CycleMode()
        {
            _mode = (TrainingDummyMode)(((int)_mode + 1) % 8);
            ResetReversalSequence();
            _throwWasActive = false;
            return _mode;
        }

        public void SetMode(TrainingDummyMode mode)
        {
            if (mode < TrainingDummyMode.Idle || mode > TrainingDummyMode.ThrowTech)
                throw new System.ArgumentOutOfRangeException(nameof(mode));
            if (_mode == mode)
                return;
            _mode = mode;
            ResetReversalSequence();
            _throwWasActive = false;
        }

        public void Reset()
        {
            ResetReversalSequence();
            _throwWasActive = false;
        }

        public InputFrame Sample(SimulationState state,
            CharacterDefinition p1Character, CharacterDefinition p2Character)
        {
            FighterState p1 = state.P1;
            FighterState p2 = state.P2;
            InputButtons back = BackButtons(p2.Facing);

            switch (_mode)
            {
                case TrainingDummyMode.Idle:
                    return InputFrame.Neutral;
                case TrainingDummyMode.Crouch:
                    return Frame(InputButtons.Down);
                case TrainingDummyMode.BlockStanding:
                    return Frame(back);
                case TrainingDummyMode.BlockCrouch:
                    return Frame(back | InputButtons.Down);
                case TrainingDummyMode.BlockAll:
                    GuardType incomingGuard;
                    return Frame(back | (TryGetIncomingGuard(state, p1Character, p2Character,
                        out incomingGuard) && incomingGuard == GuardType.Low
                            ? InputButtons.Down
                            : InputButtons.None));
                case TrainingDummyMode.RepeatJump:
                    return IsGroundedActionable(p2)
                        ? new InputFrame(InputButtons.Up, InputButtons.Up, InputButtons.None)
                        : InputFrame.Neutral;
                case TrainingDummyMode.WakeupReversal:
                    return SampleWakeupReversal(state, p2Character, p2);
                case TrainingDummyMode.ThrowTech:
                    bool incomingThrow = IsIncomingThrow(p1, p1Character);
                    bool pressTech = incomingThrow && !_throwWasActive;
                    _throwWasActive = incomingThrow;
                    return incomingThrow && p2.StateId != FighterStateId.Thrown
                        ? new InputFrame(InputButtons.Light | InputButtons.Medium,
                            pressTech ? InputButtons.Light | InputButtons.Medium : InputButtons.None,
                            InputButtons.None)
                        : InputFrame.Neutral;
                default:
                    return InputFrame.Neutral;
            }
        }

        private InputFrame SampleWakeupReversal(SimulationState state,
            CharacterDefinition character, FighterState fighter)
        {
            ComboRules rules = character.ComboRules;
            if (fighter.StateId != FighterStateId.Knockdown &&
                fighter.StateId != FighterStateId.Wakeup)
            {
                ResetReversalSequence();
                return InputFrame.Neutral;
            }
            if (fighter.StateId == FighterStateId.Knockdown &&
                fighter.StunRemaining > rules.ReversalBufferTicks + rules.WakeupTicks)
                return InputFrame.Neutral;

            if (!_reversalSequenceActive)
            {
                if (state.Tick < _nextReversalSequenceTick ||
                    !TryGetReversal(character, out MoveDefinition reversal))
                    return InputFrame.Neutral;
                if (fighter.StateId == FighterStateId.Knockdown &&
                    fighter.StunRemaining > GetSequenceLength(reversal.Input.Motion))
                    return InputFrame.Neutral;
                _activeReversal = reversal;
                _reversalSequenceActive = true;
                _reversalSequencePhase = 0;
            }

            MoveInputBinding binding = _activeReversal.Input;
            int sequenceLength = GetSequenceLength(binding.Motion);
            NumpadDirection direction = GetSequenceDirection(binding.Motion, _reversalSequencePhase);
            bool finalFrame = _reversalSequencePhase == sequenceLength - 1;
            InputButtons held = DirectionButtons(direction, fighter.Facing);
            InputButtons pressed = InputButtons.None;
            if (finalFrame)
            {
                held |= binding.Buttons;
                pressed = binding.Buttons;
            }

            _reversalSequencePhase++;
            if (_reversalSequencePhase >= sequenceLength)
            {
                _reversalSequenceActive = false;
                _nextReversalSequenceTick = state.Tick + 4;
                _activeReversal = null;
            }

            return new InputFrame(held, pressed, InputButtons.None);
        }

        private static bool TryGetReversal(CharacterDefinition character, out MoveDefinition reversal)
        {
            for (int id = 0; id < 64; id++)
            {
                if (character.TryGetMove(id, out reversal) && reversal.IsReversal)
                    return true;
            }
            reversal = null;
            return false;
        }

        private static int GetSequenceLength(MotionCommand motion) =>
            motion == MotionCommand.None ? 1 : 3;

        private static NumpadDirection GetSequenceDirection(MotionCommand motion, int phase)
        {
            switch (motion)
            {
                case MotionCommand.None:
                    return NumpadDirection.Neutral;
                case MotionCommand.QuarterCircleForward:
                    return phase == 0 ? NumpadDirection.Down
                        : phase == 1 ? NumpadDirection.DownForward : NumpadDirection.Forward;
                case MotionCommand.QuarterCircleBack:
                    return phase == 0 ? NumpadDirection.Down
                        : phase == 1 ? NumpadDirection.DownBack : NumpadDirection.Back;
                case MotionCommand.DragonPunch:
                    return phase == 0 ? NumpadDirection.Forward
                        : phase == 1 ? NumpadDirection.Down : NumpadDirection.DownForward;
                case MotionCommand.DoubleTapForward:
                    return phase == 1 ? NumpadDirection.Neutral : NumpadDirection.Forward;
                case MotionCommand.DoubleTapBack:
                    return phase == 1 ? NumpadDirection.Neutral : NumpadDirection.Back;
                default:
                    return NumpadDirection.Neutral;
            }
        }

        private static InputButtons DirectionButtons(NumpadDirection direction, Facing facing)
        {
            InputButtons horizontal = facing == Facing.Right
                ? InputButtons.Right
                : InputButtons.Left;
            InputButtons back = facing == Facing.Right
                ? InputButtons.Left
                : InputButtons.Right;
            switch (direction)
            {
                case NumpadDirection.DownBack: return InputButtons.Down | back;
                case NumpadDirection.Down: return InputButtons.Down;
                case NumpadDirection.DownForward: return InputButtons.Down | horizontal;
                case NumpadDirection.Back: return back;
                case NumpadDirection.Forward: return horizontal;
                case NumpadDirection.UpBack: return InputButtons.Up | back;
                case NumpadDirection.Up: return InputButtons.Up;
                case NumpadDirection.UpForward: return InputButtons.Up | horizontal;
                default: return InputButtons.None;
            }
        }

        private static bool IsIncomingThrow(FighterState attacker, CharacterDefinition character) =>
            attacker.StateId == FighterStateId.Attack &&
            character.TryGetMove(attacker.ActiveMoveId, out MoveDefinition move) &&
            move.Type == MoveType.Throw;

        private static bool IsGroundedActionable(FighterState fighter) =>
            !fighter.IsAirborne &&
            (fighter.StateId == FighterStateId.Idle ||
             fighter.StateId == FighterStateId.WalkF ||
             fighter.StateId == FighterStateId.WalkB ||
             fighter.StateId == FighterStateId.Crouch);

        private static bool TryGetIncomingGuard(SimulationState state,
            CharacterDefinition p1Character, CharacterDefinition p2Character, out GuardType guard)
        {
            FighterState attacker = state.P1;
            FighterState defender = state.P2;
            if (attacker.StateId == FighterStateId.Attack &&
                p1Character.TryGetMove(attacker.ActiveMoveId, out MoveDefinition move) &&
                move.Type != MoveType.Throw)
            {
                int authoredFrame = attacker.StateFrame + 1;
                for (int i = 0; i < move.HitboxCount; i++)
                {
                    MoveHitbox hitbox = move.GetHitbox(i);
                    if (authoredFrame < hitbox.FrameStart || authoredFrame > hitbox.FrameEnd)
                        continue;
                    for (int hurt = 0; hurt < p2Character.HurtboxCount; hurt++)
                    {
                        if (hitbox.Box.Overlaps(attacker.PositionX, attacker.PositionY, attacker.Facing,
                            p2Character.GetHurtbox(hurt), defender.PositionX, defender.PositionY, defender.Facing))
                        {
                            guard = hitbox.Guard;
                            return true;
                        }
                    }
                }
            }

            for (int i = 0; i < state.ProjectileCount; i++)
            {
                ProjectileState projectile = state.GetProjectile(i);
                if (projectile.Owner != PlayerId.P1 ||
                    !p1Character.TryGetMove(projectile.MoveId, out MoveDefinition projectileMove))
                    continue;
                MoveHitbox hitbox = projectileMove.GetHitbox(0);
                Facing facing = projectile.VelocityX >= Fix.Zero ? Facing.Right : Facing.Left;
                for (int hurt = 0; hurt < p2Character.HurtboxCount; hurt++)
                {
                    if (hitbox.Box.Overlaps(projectile.PositionX, projectile.PositionY, facing,
                        p2Character.GetHurtbox(hurt), defender.PositionX, defender.PositionY, defender.Facing))
                    {
                        guard = hitbox.Guard;
                        return true;
                    }
                }
            }

            guard = GuardType.Mid;
            return false;
        }

        private static InputButtons BackButtons(Facing facing) =>
            facing == Facing.Right ? InputButtons.Left : InputButtons.Right;

        private static InputFrame Frame(InputButtons held) =>
            new InputFrame(held, InputButtons.None, InputButtons.None);

        private void ResetReversalSequence()
        {
            _reversalSequenceActive = false;
            _reversalSequencePhase = 0;
            _nextReversalSequenceTick = 0;
            _activeReversal = null;
        }
    }
}
