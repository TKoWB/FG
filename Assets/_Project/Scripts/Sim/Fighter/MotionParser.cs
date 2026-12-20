using System;

namespace FG.Sim
{
    public static class MotionParser
    {
        private readonly struct DirectionChange
        {
            public readonly long Tick;
            public readonly NumpadDirection Direction;
            public readonly bool HadNeutralBefore;

            public DirectionChange(long tick, NumpadDirection direction, bool hadNeutralBefore)
            {
                Tick = tick;
                Direction = direction;
                HadNeutralBefore = hadNeutralBefore;
            }
        }

        public static bool TryMatch(MotionCommand motion, InputHistory history, long inputTick,
            int windowTicks, int buttonLeniencyTicks, out long completedTick)
        {
            completedTick = 0;
            if (motion == MotionCommand.None)
            {
                completedTick = inputTick;
                return true;
            }
            if (history == null || inputTick <= 0 || windowTicks < 1 || windowTicks > 30 ||
                buttonLeniencyTicks < 0 || buttonLeniencyTicks > 4)
                return false;

            long firstTick = inputTick - windowTicks - buttonLeniencyTicks + 1;
            if (firstTick < 1)
                firstTick = 1;

            Span<DirectionChange> changes = stackalloc DirectionChange[36];
            int count = 0;
            NumpadDirection previous = NumpadDirection.Neutral;
            bool neutralSinceChange = false;
            for (long tick = firstTick; tick <= inputTick; tick++)
            {
                if (!history.TryGetTick(tick, out InputHistoryEntry entry))
                    continue;

                NumpadDirection direction = entry.Direction;
                if (direction == NumpadDirection.Neutral)
                {
                    neutralSinceChange = true;
                    previous = direction;
                    continue;
                }
                if (direction == previous)
                    continue;
                previous = direction;
                changes[count++] = new DirectionChange(tick, direction, neutralSinceChange);
                neutralSinceChange = false;
            }

            if (count < RequiredDirections(motion))
                return false;

            int last = count - 1;
            DirectionChange endpoint = changes[last];
            if (inputTick - endpoint.Tick > buttonLeniencyTicks || !IsEndpoint(motion, endpoint.Direction))
                return false;

            switch (motion)
            {
                case MotionCommand.QuarterCircleForward:
                    if (MatchesQuarterCircleForward(changes, last))
                    {
                        completedTick = endpoint.Tick;
                        return true;
                    }
                    return false;
                case MotionCommand.QuarterCircleBack:
                    if (MatchesQuarterCircleBack(changes, last))
                    {
                        completedTick = endpoint.Tick;
                        return true;
                    }
                    return false;
                case MotionCommand.DragonPunch:
                    if (MatchesDragonPunch(changes, last))
                    {
                        completedTick = endpoint.Tick;
                        return true;
                    }
                    return false;
                case MotionCommand.DoubleTapForward:
                    if (MatchesDoubleTap(changes, last, true))
                    {
                        completedTick = endpoint.Tick;
                        return true;
                    }
                    return false;
                case MotionCommand.DoubleTapBack:
                    if (MatchesDoubleTap(changes, last, false))
                    {
                        completedTick = endpoint.Tick;
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        private static int RequiredDirections(MotionCommand motion) =>
            motion == MotionCommand.DoubleTapForward || motion == MotionCommand.DoubleTapBack ? 2 : 3;

        private static bool IsEndpoint(MotionCommand motion, NumpadDirection direction)
        {
            switch (motion)
            {
                case MotionCommand.QuarterCircleForward: return direction == NumpadDirection.Forward;
                case MotionCommand.QuarterCircleBack: return direction == NumpadDirection.Back;
                case MotionCommand.DragonPunch: return direction == NumpadDirection.DownForward;
                case MotionCommand.DoubleTapForward: return direction == NumpadDirection.Forward;
                case MotionCommand.DoubleTapBack: return direction == NumpadDirection.Back;
                default: return false;
            }
        }

        private static bool MatchesQuarterCircleForward(Span<DirectionChange> changes, int end)
        {
            return end >= 2 &&
                   IsDown(changes[end - 2].Direction) &&
                   changes[end - 1].Direction == NumpadDirection.DownForward &&
                   changes[end].Direction == NumpadDirection.Forward;
        }

        private static bool MatchesQuarterCircleBack(Span<DirectionChange> changes, int end)
        {
            return end >= 2 &&
                   IsDown(changes[end - 2].Direction) &&
                   changes[end - 1].Direction == NumpadDirection.DownBack &&
                   changes[end].Direction == NumpadDirection.Back;
        }

        private static bool MatchesDragonPunch(Span<DirectionChange> changes, int end)
        {
            return end >= 2 &&
                   IsForward(changes[end - 2].Direction) &&
                   IsDown(changes[end - 1].Direction) &&
                   changes[end].Direction == NumpadDirection.DownForward;
        }

        private static bool MatchesDoubleTap(Span<DirectionChange> changes, int end, bool forward)
        {
            if (end < 1)
                return false;
            NumpadDirection target = forward ? NumpadDirection.Forward : NumpadDirection.Back;
            for (int i = end - 1; i >= 0; i--)
            {
                if (changes[i].Direction == target && changes[end].Tick - changes[i].Tick <= 10)
                    return changes[end].HadNeutralBefore;
                if (changes[i].Direction == target)
                    break;
            }
            return false;
        }

        private static bool IsDown(NumpadDirection direction) =>
            direction == NumpadDirection.Down ||
            direction == NumpadDirection.DownBack ||
            direction == NumpadDirection.DownForward;

        private static bool IsForward(NumpadDirection direction) =>
            direction == NumpadDirection.Forward ||
            direction == NumpadDirection.UpForward ||
            direction == NumpadDirection.DownForward;
    }
}
