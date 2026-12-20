
using System;
using NUnit.Framework;
using FG.Sim;

namespace FG.Sim.Tests
{
    public class InputHistoryTests
    {
        private static InputFrame MakeFrame(
            InputButtons held,
            InputButtons pressed = InputButtons.None,
            InputButtons released = InputButtons.None)
        {
            return new InputFrame(
                held,
                pressed,
                released
            );
        }

        // =========================================
        // 01. ALL NUMPAD DIRECTIONS
        // =========================================

        [Test]
        public void Numpad_AllNineDirections_AreCorrect()
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    int expectedRight =
                        5 + x + y * 3;

                    int expectedLeft =
                        5 - x + y * 3;

                    Assert.AreEqual(
                        expectedRight,
                        (int)Numpad.FromAxes(
                            x, y, Facing.Right
                        )
                    );

                    Assert.AreEqual(
                        expectedLeft,
                        (int)Numpad.FromAxes(
                            x, y, Facing.Left
                        )
                    );
                }
            }
        }

        // =========================================
        // 02. SOCD AND DIRECTION QUERIES
        // =========================================

        [Test]
        public void Numpad_SocdAndDirectionQueries_Work()
        {
            Assert.AreEqual(
                NumpadDirection.Neutral,
                Numpad.FromButtons(
                    InputButtons.Left |
                    InputButtons.Right,
                    Facing.Right
                )
            );

            Assert.AreEqual(
                NumpadDirection.Up,
                Numpad.FromButtons(
                    InputButtons.Up |
                    InputButtons.Down,
                    Facing.Left
                )
            );

            for (int i = 1; i <= 9; i++)
            {
                NumpadDirection direction =
                    (NumpadDirection)i;

                Assert.AreEqual(
                    i == 3 || i == 6 || i == 9,
                    Numpad.IsForward(direction)
                );

                Assert.AreEqual(
                    i == 1 || i == 4 || i == 7,
                    Numpad.IsBack(direction)
                );

                Assert.AreEqual(
                    i >= 1 && i <= 3,
                    Numpad.IsDown(direction)
                );

                Assert.AreEqual(
                    i >= 7 && i <= 9,
                    Numpad.IsUp(direction)
                );

                Assert.AreEqual(
                    i == 5,
                    Numpad.IsNeutral(direction)
                );
            }
        }

        // =========================================
        // 03. INVALID NUMPAD INPUT
        // =========================================

        [Test]
        public void Numpad_InvalidInput_ThrowsException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    Numpad.FromAxes(
                        2, 0, Facing.Right
                    );
                }
            );

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    Numpad.FromAxes(
                        0, -2, Facing.Right
                    );
                }
            );

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    Numpad.FromAxes(
                        0, 0, (Facing)0
                    );
                }
            );
        }

        // =========================================
        // 04. DEFAULT CAPACITY
        // =========================================

        [Test]
        public void History_DefaultState_IsEmpty()
        {
            InputHistory history =
                new InputHistory();

            Assert.AreEqual(128, history.Capacity);
            Assert.AreEqual(0, history.Count);

            Assert.IsTrue(history.IsEmpty);
            Assert.IsFalse(history.IsFull);

            Assert.AreEqual(0L, history.NewestTick);
            Assert.AreEqual(0L, history.OldestTick);

            Assert.IsFalse(
                history.TryGetNewest(out _)
            );

            Assert.IsFalse(
                history.TryGetOldest(out _)
            );
        }

        // =========================================
        // 05. INVALID CAPACITY
        // =========================================

        [Test]
        public void History_InvalidCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = new InputHistory(0);
                }
            );

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = new InputHistory(-1);
                }
            );
        }

        // =========================================
        // 06. STORE COMPLETE INPUT FRAME
        // =========================================

        [Test]
        public void History_PreservesFrameAndAttackEdges()
        {
            InputHistory history =
                new InputHistory();

            InputFrame frame = MakeFrame(
                InputButtons.Down |
                InputButtons.Right,

                InputButtons.Light,

                InputButtons.Light
            );

            history.Record(
                10,
                frame,
                Facing.Right
            );

            Assert.IsTrue(
                history.TryGetNewest(
                    out InputHistoryEntry entry
                )
            );

            Assert.AreEqual(10L, entry.Tick);

            Assert.AreEqual(
                Facing.Right,
                entry.Facing
            );

            Assert.AreEqual(
                NumpadDirection.DownForward,
                entry.Direction
            );

            Assert.AreEqual(
                frame.Held,
                entry.Held
            );

            Assert.AreEqual(
                InputButtons.Light,
                entry.Pressed
            );

            Assert.AreEqual(
                InputButtons.Light,
                entry.Released
            );

            Assert.IsFalse(
                entry.Frame.IsHeld(InputButtons.Light)
            );
        }

        // =========================================
        // 07. FACING CHANGE
        // =========================================

        [Test]
        public void History_FacingChange_PreservesOldEntries()
        {
            InputHistory history =
                new InputHistory();

            InputFrame right =
                MakeFrame(InputButtons.Right);

            history.Record(
                1, right, Facing.Right
            );

            history.Record(
                2, right, Facing.Left
            );

            Assert.IsTrue(
                history.TryGetTick(1, out var first)
            );

            Assert.IsTrue(
                history.TryGetTick(2, out var second)
            );

            Assert.AreEqual(
                NumpadDirection.Forward,
                first.Direction
            );

            Assert.AreEqual(
                NumpadDirection.Back,
                second.Direction
            );

            Assert.AreEqual(
                Facing.Right,
                first.Facing
            );

            Assert.AreEqual(
                Facing.Left,
                second.Facing
            );

            Assert.AreEqual(
                InputButtons.Right,
                first.Held
            );

            Assert.AreEqual(
                InputButtons.Right,
                second.Held
            );

            // Đổi facing không tự sinh physical press.
            Assert.AreEqual(
                InputButtons.None,
                second.Pressed
            );
        }

        // =========================================
        // 08. NEWEST AND OLDEST
        // =========================================

        [Test]
        public void History_NewestAndOldest_AreCorrect()
        {
            InputHistory history =
                new InputHistory(4);

            for (long tick = 10; tick <= 12; tick++)
            {
                history.Record(
                    tick,
                    InputFrame.Neutral,
                    Facing.Right
                );
            }

            Assert.AreEqual(3, history.Count);
            Assert.AreEqual(10L, history.OldestTick);
            Assert.AreEqual(12L, history.NewestTick);

            Assert.IsTrue(
                history.TryGetNewest(out var newest)
            );

            Assert.IsTrue(
                history.TryGetOldest(out var oldest)
            );

            Assert.AreEqual(12L, newest.Tick);
            Assert.AreEqual(10L, oldest.Tick);

            Assert.IsTrue(
                history.TryGetFramesAgo(
                    1, out var previous
                )
            );

            Assert.AreEqual(11L, previous.Tick);
        }

        // =========================================
        // 09. RING BUFFER WRAP
        // =========================================

        [Test]
        public void History_WrapsAndOverwritesOldest()
        {
            InputHistory history =
                new InputHistory(4);

            for (long tick = 1; tick <= 1000; tick++)
            {
                history.Record(
                    tick,
                    InputFrame.Neutral,
                    Facing.Right
                );
            }

            Assert.AreEqual(4, history.Count);
            Assert.IsTrue(history.IsFull);

            Assert.AreEqual(997L, history.OldestTick);
            Assert.AreEqual(1000L, history.NewestTick);

            for (int ago = 0; ago < 4; ago++)
            {
                Assert.IsTrue(
                    history.TryGetFramesAgo(
                        ago, out var entry
                    )
                );

                Assert.AreEqual(
                    1000L - ago,
                    entry.Tick
                );
            }

            Assert.IsFalse(
                history.TryGetTick(996, out _)
            );
        }

        // =========================================
        // 10. LOOKUP BY TICK
        // =========================================

        [Test]
        public void History_TickLookup_IsCorrect()
        {
            InputHistory history =
                new InputHistory(3);

            for (long tick = 100; tick <= 105; tick++)
            {
                history.Record(
                    tick,
                    InputFrame.Neutral,
                    Facing.Right
                );
            }

            Assert.IsFalse(
                history.TryGetTick(102, out _)
            );

            Assert.IsTrue(
                history.TryGetTick(103, out var first)
            );

            Assert.IsTrue(
                history.TryGetTick(104, out var second)
            );

            Assert.IsTrue(
                history.TryGetTick(105, out var third)
            );

            Assert.AreEqual(103L, first.Tick);
            Assert.AreEqual(104L, second.Tick);
            Assert.AreEqual(105L, third.Tick);

            Assert.IsFalse(
                history.TryGetTick(106, out _)
            );
        }

        // =========================================
        // 11. INVALID LOOKUPS
        // =========================================

        [Test]
        public void History_InvalidLookups_ReturnFalse()
        {
            InputHistory history =
                new InputHistory();

            Assert.IsFalse(
                history.TryGetFramesAgo(0, out _)
            );

            history.Record(
                1,
                InputFrame.Neutral,
                Facing.Right
            );

            Assert.IsFalse(
                history.TryGetFramesAgo(-1, out _)
            );

            Assert.IsFalse(
                history.TryGetFramesAgo(1, out _)
            );

            Assert.IsFalse(
                history.TryGetFramesAgo(
                    int.MaxValue, out _
                )
            );

            Assert.IsFalse(
                history.TryGetTick(0, out _)
            );

            Assert.IsFalse(
                history.TryGetTick(
                    long.MinValue, out _
                )
            );
        }

        // =========================================
        // 12. CONSECUTIVE TICKS
        // =========================================

        [Test]
        public void History_RejectsNonConsecutiveTicks()
        {
            InputHistory history =
                new InputHistory();

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    history.Record(
                        0,
                        InputFrame.Neutral,
                        Facing.Right
                    );
                }
            );

            history.Record(
                10,
                InputFrame.Neutral,
                Facing.Right
            );

            // Duplicate.
            Assert.Throws<InvalidOperationException>(
                () =>
                {
                    history.Record(
                        10,
                        InputFrame.Neutral,
                        Facing.Right
                    );
                }
            );

            // Backward.
            Assert.Throws<InvalidOperationException>(
                () =>
                {
                    history.Record(
                        9,
                        InputFrame.Neutral,
                        Facing.Right
                    );
                }
            );

            // Skipped tick.
            Assert.Throws<InvalidOperationException>(
                () =>
                {
                    history.Record(
                        12,
                        InputFrame.Neutral,
                        Facing.Right
                    );
                }
            );

            // Invalid facing must not modify History.
            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    history.Record(
                        11,
                        InputFrame.Neutral,
                        (Facing)0
                    );
                }
            );

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(10L, history.NewestTick);

            history.Record(
                11,
                InputFrame.Neutral,
                Facing.Right
            );

            Assert.AreEqual(2, history.Count);
        }

        // =========================================
        // 13. CLEAR AND RESUME
        // =========================================

        [Test]
        public void History_Clear_AllowsNewStartingTick()
        {
            InputHistory history =
                new InputHistory(2);

            history.Record(
                100,
                MakeFrame(InputButtons.Light),
                Facing.Right
            );

            history.Record(
                101,
                InputFrame.Neutral,
                Facing.Right
            );

            history.Clear();

            Assert.AreEqual(0, history.Count);
            Assert.IsTrue(history.IsEmpty);
            Assert.IsFalse(history.IsFull);

            Assert.IsFalse(
                history.TryGetTick(100, out _)
            );

            history.Record(
                500,
                InputFrame.Neutral,
                Facing.Left
            );

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(500L, history.NewestTick);

            Assert.IsFalse(
                history.TryGetFramesAgo(1, out _)
            );
        }

        // =========================================
        // 14. P1 AND P2 ISOLATION
        // =========================================

        [Test]
        public void History_PlayerHistories_AreIndependent()
        {
            InputHistory p1 =
                new InputHistory();

            InputHistory p2 =
                new InputHistory();

            p1.Record(
                1,
                MakeFrame(InputButtons.Light),
                Facing.Right
            );

            p2.Record(
                1,
                MakeFrame(InputButtons.Heavy),
                Facing.Left
            );

            Assert.IsTrue(
                p1.TryGetNewest(out var p1Entry)
            );

            Assert.IsTrue(
                p2.TryGetNewest(out var p2Entry)
            );

            Assert.AreEqual(
                InputButtons.Light,
                p1Entry.Held
            );

            Assert.AreEqual(
                InputButtons.Heavy,
                p2Entry.Held
            );

            p1.Clear();

            Assert.AreEqual(0, p1.Count);
            Assert.AreEqual(1, p2.Count);
        }

        // =========================================
        // 15. CAPACITY ONE
        // =========================================

        [Test]
        public void History_CapacityOne_Works()
        {
            InputHistory history =
                new InputHistory(1);

            history.Record(
                1,
                InputFrame.Neutral,
                Facing.Right
            );

            history.Record(
                2,
                MakeFrame(InputButtons.Left),
                Facing.Right
            );

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(2L, history.OldestTick);
            Assert.AreEqual(2L, history.NewestTick);

            Assert.IsFalse(
                history.TryGetTick(1, out _)
            );

            Assert.IsTrue(
                history.TryGetNewest(out var entry)
            );

            Assert.AreEqual(
                NumpadDirection.Back,
                entry.Direction
            );
        }

        // =========================================
        // 16. EXTREME TICK VALUES
        // =========================================

        [Test]
        public void History_LargeTickValues_Work()
        {
            InputHistory history =
                new InputHistory(4);

            history.Record(
                long.MaxValue - 1,
                InputFrame.Neutral,
                Facing.Right
            );

            history.Record(
                long.MaxValue,
                InputFrame.Neutral,
                Facing.Right
            );

            Assert.IsTrue(
                history.TryGetTick(
                    long.MaxValue,
                    out var entry
                )
            );

            Assert.AreEqual(
                long.MaxValue,
                entry.Tick
            );

            Assert.IsTrue(
                history.TryGetFramesAgo(
                    1, out var previous
                )
            );

            Assert.AreEqual(
                long.MaxValue - 1,
                previous.Tick
            );

            Assert.IsFalse(
                history.TryGetTick(1, out _)
            );
        }
    }
}
