namespace FG.Sim
{
    public static class MoveResolver
    {
        private struct Candidate
        {
            public MoveDefinition Move;
            public long SourceTick;
            public InputButtons Buttons;
            public int TypePriority;
            public int MotionPriority;
            public int ButtonCount;
            public int ButtonRank;
        }

        public static bool TryResolveNormal(
            CharacterDefinition definition,
            FighterState fighter,
            InputBuffer buffer,
            InputHistory history,
            out FighterState nextState)
        {
            return TryResolve(definition, fighter, buffer, history,
                history.NewestTick, null, CancelCondition.None, out nextState, out _);
        }

        public static bool TryResolveNormal(
            FighterState fighter,
            InputBuffer buffer,
            InputHistory history,
            CharacterDefinition definition,
            out FighterState nextState)
        {
            return TryResolveNormal(definition, fighter, buffer, history, out nextState);
        }

        public static bool TryResolve(
            CharacterDefinition definition,
            FighterState fighter,
            InputBuffer buffer,
            InputHistory history,
            long currentTick,
            MoveDefinition activeMove,
            CancelCondition outcome,
            out FighterState nextState,
            out MoveDefinition resolvedMove,
            bool reversalOnly = false)
        {
            nextState = fighter;
            resolvedMove = null;
            Candidate best = default(Candidate);
            bool found = false;

            for (int i = 0; i < definition.MoveCount; i++)
            {
                MoveDefinition move = definition.GetMoveAt(i);
                MoveInputBinding binding = GetBinding(move);
                if (reversalOnly && !move.IsReversal)
                    continue;
                if (binding.Buttons == 0 || !TryGetButtonSource(buffer, binding.Buttons,
                        binding.ButtonLeniencyTicks, out long sourceTick))
                    continue;

                if (binding.Motion != MotionCommand.None &&
                    !MotionParser.TryMatch(binding.Motion, history, sourceTick,
                        binding.MotionWindowTicks, binding.ButtonLeniencyTicks, out _))
                    continue;

                if (move.Type == MoveType.Strike &&
                    IsBuiltInNormalSlot(move.Slot) &&
                    !NormalSlotMatches(move.Slot, fighter, history, sourceTick))
                    continue;

                if (fighter.StateId == FighterStateId.Attack)
                {
                    if (activeMove == null || !activeMove.CanCancelInto(
                            move.Slot, fighter.StateFrame + 1, outcome))
                        continue;
                }
                else if (!CanStartMove(fighter) &&
                    !(reversalOnly && fighter.StateId == FighterStateId.Wakeup))
                {
                    continue;
                }

                Candidate candidate = new Candidate
                {
                    Move = move,
                    SourceTick = sourceTick,
                    Buttons = binding.Buttons,
                    TypePriority = GetTypePriority(move.Type),
                    MotionPriority = GetMotionPriority(binding.Motion),
                    ButtonCount = CountBits(binding.Buttons),
                    ButtonRank = GetButtonRank(binding.Buttons)
                };
                if (!found || IsBetter(candidate, best))
                {
                    best = candidate;
                    found = true;
                }
            }

            if (!found)
                return false;

            for (int bit = 0; bit < 3; bit++)
            {
                InputButtons button = (InputButtons)(1 << (bit + 4));
                if ((best.Buttons & button) != 0 &&
                    !buffer.TryConsume(GetBufferCommand(button), out _))
                    return false;
            }

            nextState = fighter.StartMove(best.Move.Id, currentTick);
            resolvedMove = best.Move;
            return true;
        }

        private static bool CanStartMove(FighterState fighter) =>
            fighter.StateId == FighterStateId.Idle ||
            fighter.StateId == FighterStateId.WalkF ||
            fighter.StateId == FighterStateId.WalkB ||
            fighter.StateId == FighterStateId.Crouch ||
            fighter.StateId == FighterStateId.Air;

        private static MoveInputBinding GetBinding(MoveDefinition move)
        {
            MoveInputBinding binding = move.Input;
            if (binding.Buttons != 0)
                return binding;
            if (move.Type == MoveType.Throw)
                return new MoveInputBinding(InputButtons.Light | InputButtons.Medium);

            InputButtons button = move.Slot.EndsWith("H", System.StringComparison.Ordinal)
                ? InputButtons.Heavy
                : move.Slot.EndsWith("M", System.StringComparison.Ordinal)
                    ? InputButtons.Medium
                    : move.Slot.EndsWith("L", System.StringComparison.Ordinal)
                        ? InputButtons.Light
                        : InputButtons.None;
            return new MoveInputBinding(button);
        }

        private static bool TryGetButtonSource(
            InputBuffer buffer, InputButtons buttons, int leniency, out long sourceTick)
        {
            sourceTick = long.MinValue;
            long oldestTick = long.MaxValue;
            for (int bit = 0; bit < 3; bit++)
            {
                InputButtons button = (InputButtons)(1 << (bit + 4));
                if ((buttons & button) == 0)
                    continue;
                if (!buffer.TryPeek(GetBufferCommand(button), out BufferedInput input))
                    return false;
                long tick = input.SourceTick;
                if (tick > sourceTick) sourceTick = tick;
                if (tick < oldestTick) oldestTick = tick;
            }

            return sourceTick != long.MinValue && sourceTick - oldestTick <= leniency;
        }

        private static bool NormalSlotMatches(
            string slot, FighterState fighter, InputHistory history, long sourceTick)
        {
            if (slot.Length != 2 || (slot[0] != '5' && slot[0] != '2'))
                return slot.StartsWith("j.", System.StringComparison.Ordinal) == fighter.IsAirborne;

            if (fighter.IsAirborne)
                return false;
            if (!history.TryGetTick(sourceTick, out InputHistoryEntry entry))
                return false;
            char expected = Numpad.IsDown(entry.Direction) ? '2' : '5';
            return slot[0] == expected;
        }

        private static bool IsBuiltInNormalSlot(string slot) =>
            slot == "5L" || slot == "5M" || slot == "5H" ||
            slot == "2L" || slot == "2M" || slot == "2H" ||
            slot == "j.L" || slot == "j.M" || slot == "j.H";

        private static int GetTypePriority(MoveType type)
        {
            switch (type)
            {
                case MoveType.Throw: return 4;
                case MoveType.Special:
                case MoveType.Projectile: return 3;
                default: return 2;
            }
        }

        private static int GetMotionPriority(MotionCommand motion)
        {
            switch (motion)
            {
                case MotionCommand.DragonPunch: return 5;
                case MotionCommand.QuarterCircleForward:
                case MotionCommand.QuarterCircleBack: return 4;
                case MotionCommand.DoubleTapForward:
                case MotionCommand.DoubleTapBack: return 3;
                case MotionCommand.None: return 1;
                default: return 0;
            }
        }

        private static bool IsBetter(Candidate candidate, Candidate current)
        {
            if (candidate.TypePriority != current.TypePriority)
                return candidate.TypePriority > current.TypePriority;
            if (candidate.Move.Input.Priority != current.Move.Input.Priority)
                return candidate.Move.Input.Priority > current.Move.Input.Priority;
            if (candidate.MotionPriority != current.MotionPriority)
                return candidate.MotionPriority > current.MotionPriority;
            if (candidate.ButtonCount != current.ButtonCount)
                return candidate.ButtonCount > current.ButtonCount;
            if (candidate.ButtonRank != current.ButtonRank)
                return candidate.ButtonRank > current.ButtonRank;
            if (candidate.SourceTick != current.SourceTick)
                return candidate.SourceTick > current.SourceTick;
            return string.CompareOrdinal(candidate.Move.Key, current.Move.Key) < 0;
        }

        private static int CountBits(InputButtons value)
        {
            int count = 0;
            ushort remaining = (ushort)value;
            while (remaining != 0)
            {
                count += remaining & 1;
                remaining >>= 1;
            }
            return count;
        }

        private static int GetButtonRank(InputButtons buttons) =>
            (buttons & InputButtons.Heavy) != 0 ? 3
                : (buttons & InputButtons.Medium) != 0 ? 2
                : (buttons & InputButtons.Light) != 0 ? 1
                : 0;

        private static BufferCommand GetBufferCommand(InputButtons button)
        {
            if (button == InputButtons.Light) return BufferCommand.Light;
            if (button == InputButtons.Medium) return BufferCommand.Medium;
            return BufferCommand.Heavy;
        }
    }
}
