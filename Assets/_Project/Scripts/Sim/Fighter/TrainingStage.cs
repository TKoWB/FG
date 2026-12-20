using System;

namespace FG.Sim
{
    public static class TrainingStage
    {
        public const int HalfWidth = 16000;
        public const int HalfBody = 350;
        public const int BodyHeight = 1500;
        public const int MaxDistance = 10000;
        internal static void Resolve(FighterState oldP1, FighterState oldP2,
            ref FighterState p1, ref FighterState p2)
        {
            Resolve(oldP1, oldP2, new CombatBox(-HalfBody, 0, HalfBody * 2, BodyHeight),
                new CombatBox(-HalfBody, 0, HalfBody * 2, BodyHeight), ref p1, ref p2);
        }

        internal static void Resolve(FighterState oldP1, FighterState oldP2,
            CombatBox p1Pushbox, CombatBox p2Pushbox, ref FighterState p1, ref FighterState p2)
        {
            // Preserve start order while bodies overlap vertically. When clear,
            // order follows the airborne crossing. P1 owns the exact initial tie.
            long p1Bottom = (long)p1.PositionY.Raw + p1Pushbox.Y;
            long p1Top = p1Bottom + p1Pushbox.Height;
            long p2Bottom = (long)p2.PositionY.Raw + p2Pushbox.Y;
            long p2Top = p2Bottom + p2Pushbox.Height;
            bool overlapY = p1Bottom < p2Top && p1Top > p2Bottom;
            bool p1Left = overlapY ? oldP1.PositionX <= oldP2.PositionX : p1.PositionX <= p2.PositionX;
            int p1Edge = HalfWidth - (p1Pushbox.Width + 1) / 2;
            int p2Edge = HalfWidth - (p2Pushbox.Width + 1) / 2;
            int edge = Math.Min(p1Edge, p2Edge);
            int left = ClampX(p1Left ? p1.PositionX : p2.PositionX, edge);
            int right = ClampX(p1Left ? p2.PositionX : p1.PositionX, edge);
            int gap = right - left;
            int minGap = overlapY ? (p1Pushbox.Width + p2Pushbox.Width + 1) / 2 : 0;
            int required = Math.Min(MaxDistance, Math.Max(minGap, gap));
            if (required != gap)
            {
                // Share correction; transfer any blocked share at a corner.
                // The right fighter takes the odd raw unit.
                left += (gap - required) / 2;
                left = Math.Max(-edge, Math.Min(edge - required, left));
                right = left + required;
            }
            p1 = Place(p1, p1Left ? left : right);
            p2 = Place(p2, p1Left ? right : left);
        }

        private static int ClampX(Fix x, int edge) => Math.Min(edge, Math.Max(-edge, x.Raw));

        private static FighterState Place(FighterState fighter, int rawX) =>
            fighter.WithKinematics(Fix.FromRaw(rawX), fighter.PositionY, fighter.VelocityX, fighter.VelocityY);
    }
}
