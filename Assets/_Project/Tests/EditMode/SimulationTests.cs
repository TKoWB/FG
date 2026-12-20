
using System;
using NUnit.Framework;
using FG.Sim;

namespace FG.Sim.Tests
{
    public class SimulationTests
    {
        // =========================================
        // TEST INPUT GENERATOR
        // =========================================

        private static InputButtons HeldAt(
            long tick,
            int offset)
        {
            if (tick <= 0)
                return InputButtons.None;

            long phase = (tick + offset) % 12;

            InputButtons held =
                InputButtons.None;

            if (phase < 3)
            {
                held = InputButtons.Down;
            }
            else if (phase < 6)
            {
                held =
                    InputButtons.Down |
                    InputButtons.Right;
            }
            else if (phase < 9)
            {
                held = InputButtons.Right;
            }

            if ((tick + offset) % 19 == 1 ||
                (tick + offset) % 19 == 2)
            {
                held |= InputButtons.Light;
            }

            if ((tick + offset) % 23 == 1)
            {
                held |= InputButtons.Medium;
            }

            if ((tick + offset) % 31 == 1)
            {
                held |= InputButtons.Heavy;
            }

            return held;
        }

        private static InputFrame MakeInput(
            long tick,
            int offset = 0)
        {
            InputButtons held =
                HeldAt(tick, offset);

            InputButtons previous =
                HeldAt(tick - 1, offset);

            return new InputFrame(
                held,
                held & ~previous,
                previous & ~held
            );
        }

        private static ulong RunSequence(
            int ticks)
        {
            Simulation sim =
                new Simulation();

            for (int tick = 1;
                 tick <= ticks;
                 tick++)
            {
                sim.Step(
                    MakeInput(tick),
                    MakeInput(tick, 7)
                );
            }

            return sim.GetChecksum();
        }

        // =========================================
        // MIRROR HELPERS
        // =========================================

        private static InputButtons MirrorButtons(
            InputButtons buttons)
        {
            InputButtons result =
                buttons & ~InputButtons.Horizontal;

            if ((buttons & InputButtons.Left)
                != InputButtons.None)
            {
                result |= InputButtons.Right;
            }

            if ((buttons & InputButtons.Right)
                != InputButtons.None)
            {
                result |= InputButtons.Left;
            }

            return result;
        }

        private static InputFrame MirrorFrame(
            InputFrame frame)
        {
            return new InputFrame(
                MirrorButtons(frame.Held),
                MirrorButtons(frame.Pressed),
                MirrorButtons(frame.Released)
            );
        }

        private static void AssertFrameEqual(
            InputFrame expected,
            InputFrame actual)
        {
            Assert.AreEqual(
                expected.Held,
                actual.Held
            );

            Assert.AreEqual(
                expected.Pressed,
                actual.Pressed
            );

            Assert.AreEqual(
                expected.Released,
                actual.Released
            );
        }

        // =========================================
        // 01. INITIAL STATE
        // =========================================

        [Test]
        public void InitialState_IsNeutral()
        {
            Simulation sim =
                new Simulation();

            Assert.AreEqual(0L, sim.CurrentTick);

            Assert.AreEqual(
                Facing.Right,
                sim.State.P1Facing
            );

            Assert.AreEqual(
                Facing.Left,
                sim.State.P2Facing
            );

            AssertFrameEqual(
                InputFrame.Neutral,
                sim.State.P1Input
            );

            AssertFrameEqual(
                InputFrame.Neutral,
                sim.State.P2Input
            );

            Assert.AreEqual(
                0,
                sim.GetHistoryCount(PlayerId.P1)
            );

            Assert.AreEqual(
                0,
                sim.GetHistoryCount(PlayerId.P2)
            );

            Assert.AreEqual(
                128,
                sim.HistoryCapacity
            );

            Simulation another =
                new Simulation();

            Assert.AreEqual(
                sim.GetChecksum(),
                another.GetChecksum()
            );
        }

        // =========================================
        // 02. STEP BOTH PLAYERS
        // =========================================

        [Test]
        public void Step_RecordsBothPlayers()
        {
            Simulation sim =
                new Simulation();

            InputFrame p1 = new InputFrame(
                InputButtons.Down |
                InputButtons.Right,

                InputButtons.Light,

                InputButtons.Light
            );

            InputFrame p2 = new InputFrame(
                InputButtons.Left |
                InputButtons.Heavy,

                InputButtons.Left |
                InputButtons.Heavy,

                InputButtons.None
            );

            sim.Step(p1, p2);

            Assert.AreEqual(
                1L,
                sim.CurrentTick
            );

            AssertFrameEqual(
                p1,
                sim.State.P1Input
            );

            AssertFrameEqual(
                p2,
                sim.State.P2Input
            );

            Assert.IsTrue(
                sim.TryGetHistory(
                    PlayerId.P1,
                    0,
                    out var entryP1
                )
            );

            Assert.IsTrue(
                sim.TryGetHistory(
                    PlayerId.P2,
                    0,
                    out var entryP2
                )
            );

            Assert.AreEqual(1L, entryP1.Tick);
            Assert.AreEqual(1L, entryP2.Tick);

            Assert.AreEqual(
                NumpadDirection.DownForward,
                entryP1.Direction
            );

            Assert.AreEqual(
                NumpadDirection.Forward,
                entryP2.Direction
            );

            AssertFrameEqual(
                p1,
                entryP1.Frame
            );

            AssertFrameEqual(
                p2,
                entryP2.Frame
            );
        }

        // =========================================
        // 03. FACING CHANGE
        // =========================================

        [Test]
        public void FacingChange_PreservesOldHistory()
        {
            Simulation sim =
                new Simulation();

            InputFrame right = new InputFrame(
                InputButtons.Right,
                InputButtons.None,
                InputButtons.None
            );

            sim.Step(
                right,
                InputFrame.Neutral
            );

            sim.StepWithFacing(
                right,
                InputFrame.Neutral,
                Facing.Left,
                Facing.Right
            );

            Assert.IsTrue(
                sim.TryGetHistoryTick(
                    PlayerId.P1,
                    1,
                    out var first
                )
            );

            Assert.IsTrue(
                sim.TryGetHistoryTick(
                    PlayerId.P1,
                    2,
                    out var second
                )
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
                Facing.Left,
                sim.State.P1Facing
            );

            // Step thông thường sử dụng Facing
            // hiện tại của Simulation.
            sim.Step(
                right,
                InputFrame.Neutral
            );

            Assert.IsTrue(
                sim.TryGetHistory(
                    PlayerId.P1,
                    0,
                    out var third
                )
            );

            Assert.AreEqual(
                NumpadDirection.Back,
                third.Direction
            );
        }

        // =========================================
        // 04. INVALID FACING
        // =========================================

        [Test]
        public void InvalidFacing_DoesNotModifyState()
        {
            Simulation sim =
                new Simulation();

            sim.Step(
                MakeInput(1),
                MakeInput(1, 7)
            );

            ulong before =
                sim.GetChecksum();

            Assert.Throws<
                ArgumentOutOfRangeException>(
                () =>
                {
                    sim.StepWithFacing(
                        MakeInput(2),
                        MakeInput(2, 7),
                        Facing.Right,
                        (Facing)0
                    );
                }
            );

            Assert.AreEqual(
                1L,
                sim.CurrentTick
            );

            Assert.AreEqual(
                1,
                sim.GetHistoryCount(PlayerId.P1)
            );

            Assert.AreEqual(
                1,
                sim.GetHistoryCount(PlayerId.P2)
            );

            Assert.AreEqual(
                before,
                sim.GetChecksum()
            );
        }

        // =========================================
        // 05. CLEAR AND RESUME
        // =========================================

        [Test]
        public void ClearInputHistory_PreservesTick()
        {
            Simulation sim =
                new Simulation();

            sim.StepWithFacing(
                MakeInput(1),
                MakeInput(1, 7),
                Facing.Left,
                Facing.Right
            );

            sim.ClearInputHistory();

            Assert.AreEqual(
                1L,
                sim.CurrentTick
            );

            Assert.AreEqual(
                Facing.Left,
                sim.State.P1Facing
            );

            Assert.AreEqual(
                Facing.Right,
                sim.State.P2Facing
            );

            AssertFrameEqual(
                InputFrame.Neutral,
                sim.State.P1Input
            );

            AssertFrameEqual(
                InputFrame.Neutral,
                sim.State.P2Input
            );

            Assert.AreEqual(
                0,
                sim.GetHistoryCount(PlayerId.P1)
            );

            Assert.AreEqual(
                0,
                sim.GetHistoryCount(PlayerId.P2)
            );

            sim.Step(
                InputFrame.Neutral,
                InputFrame.Neutral
            );

            Assert.AreEqual(
                2L,
                sim.CurrentTick
            );

            Assert.IsTrue(
                sim.TryGetHistory(
                    PlayerId.P1,
                    0,
                    out var entry
                )
            );

            Assert.AreEqual(2L, entry.Tick);

            Assert.AreEqual(
                1,
                sim.GetHistoryCount(PlayerId.P1)
            );
        }

        // =========================================
        // 06. HISTORY CAPACITY
        // =========================================

        [Test]
        public void HistoryWrap_KeepsBothPlayersAligned()
        {
            Simulation sim =
                new Simulation();

            for (int tick = 1;
                 tick <= 150;
                 tick++)
            {
                sim.Step(
                    MakeInput(tick),
                    MakeInput(tick, 7)
                );
            }

            Assert.AreEqual(
                150L,
                sim.CurrentTick
            );

            Assert.AreEqual(
                128,
                sim.GetHistoryCount(PlayerId.P1)
            );

            Assert.AreEqual(
                128,
                sim.GetHistoryCount(PlayerId.P2)
            );

            for (int ago = 0; ago < 128; ago++)
            {
                Assert.IsTrue(
                    sim.TryGetHistory(
                        PlayerId.P1,
                        ago,
                        out var p1
                    )
                );

                Assert.IsTrue(
                    sim.TryGetHistory(
                        PlayerId.P2,
                        ago,
                        out var p2
                    )
                );

                Assert.AreEqual(
                    150L - ago,
                    p1.Tick
                );

                Assert.AreEqual(
                    p1.Tick,
                    p2.Tick
                );

                AssertFrameEqual(
                    MakeInput(p1.Tick),
                    p1.Frame
                );

                AssertFrameEqual(
                    MakeInput(p2.Tick, 7),
                    p2.Frame
                );
            }

            Assert.IsFalse(
                sim.TryGetHistoryTick(
                    PlayerId.P1,
                    22,
                    out _
                )
            );

            Assert.IsTrue(
                sim.TryGetHistoryTick(
                    PlayerId.P1,
                    23,
                    out _
                )
            );
        }

        // =========================================
        // 07. DETERMINISM EVERY TICK
        // =========================================

        [Test]
        public void SameInputs_MatchEveryTick()
        {
            Simulation first =
                new Simulation();

            Simulation second =
                new Simulation();

            for (int tick = 1;
                 tick <= 300;
                 tick++)
            {
                InputFrame p1 =
                    MakeInput(tick);

                InputFrame p2 =
                    MakeInput(tick, 7);

                first.Step(p1, p2);
                second.Step(p1, p2);

                Assert.AreEqual(
                    first.CurrentTick,
                    second.CurrentTick
                );

                AssertFrameEqual(
                    first.State.P1Input,
                    second.State.P1Input
                );

                AssertFrameEqual(
                    first.State.P2Input,
                    second.State.P2Input
                );

                Assert.AreEqual(
                    first.GetChecksum(),
                    second.GetChecksum(),
                    $"Mismatch at tick {tick}"
                );
            }
        }

        // =========================================
        // 08. 1000 REPEATED RUNS
        // =========================================

        [Test]
        public void SameSequence_1000Runs_MatchChecksum()
        {
            const int ticks = 180;

            ulong expected =
                RunSequence(ticks);

            for (int run = 1;
                 run <= 1000;
                 run++)
            {
                ulong actual =
                    RunSequence(ticks);

                Assert.AreEqual(
                    expected,
                    actual,
                    $"Run {run} diverged."
                );
            }
        }

        // =========================================
        // 09. CHECKSUM INCLUDES HISTORY
        // =========================================

        [Test]
        public void Checksum_DetectsHistoryDifferences()
        {
            Simulation first =
                new Simulation();

            Simulation second =
                new Simulation();

            InputFrame shortTap = new InputFrame(
                InputButtons.None,
                InputButtons.Light,
                InputButtons.Light
            );

            first.Step(
                shortTap,
                InputFrame.Neutral
            );

            second.Step(
                InputFrame.Neutral,
                InputFrame.Neutral
            );

            first.Step(
                InputFrame.Neutral,
                InputFrame.Neutral
            );

            second.Step(
                InputFrame.Neutral,
                InputFrame.Neutral
            );

            // Trạng thái input hiện tại giống nhau.
            AssertFrameEqual(
                first.State.P1Input,
                second.State.P1Input
            );

            Assert.AreEqual(
                first.CurrentTick,
                second.CurrentTick
            );

            // Nhưng History khác nhau.
            Assert.AreNotEqual(
                first.GetChecksum(),
                second.GetChecksum()
            );

            first.ClearInputHistory();
            second.ClearInputHistory();

            Assert.AreEqual(
                first.GetChecksum(),
                second.GetChecksum()
            );
        }

        // =========================================
        // 10. PLAYER SYMMETRY
        // =========================================

        [Test]
        public void MirrorAndSwap_PreservesRelativeInput()
        {
            Simulation original =
                new Simulation();

            Simulation mirrored =
                new Simulation();

            for (int tick = 1;
                 tick <= 180;
                 tick++)
            {
                InputFrame p1 =
                    MakeInput(tick);

                InputFrame p2 =
                    MakeInput(tick, 7);

                original.Step(p1, p2);

                // Đổi P1/P2 và phản chiếu trục X.
                mirrored.Step(
                    MirrorFrame(p2),
                    MirrorFrame(p1)
                );

                Assert.IsTrue(
                    original.TryGetHistory(
                        PlayerId.P1,
                        0,
                        out var originalP1
                    )
                );

                Assert.IsTrue(
                    original.TryGetHistory(
                        PlayerId.P2,
                        0,
                        out var originalP2
                    )
                );

                Assert.IsTrue(
                    mirrored.TryGetHistory(
                        PlayerId.P1,
                        0,
                        out var mirroredP1
                    )
                );

                Assert.IsTrue(
                    mirrored.TryGetHistory(
                        PlayerId.P2,
                        0,
                        out var mirroredP2
                    )
                );

                Assert.AreEqual(
                    originalP1.Direction,
                    mirroredP2.Direction
                );

                Assert.AreEqual(
                    originalP2.Direction,
                    mirroredP1.Direction
                );

                AssertFrameEqual(
                    MirrorFrame(originalP1.Frame),
                    mirroredP2.Frame
                );

                AssertFrameEqual(
                    MirrorFrame(originalP2.Frame),
                    mirroredP1.Frame
                );

                Assert.AreEqual(
                    original.CurrentTick,
                    mirrored.CurrentTick
                );
            }
        }
    }
}
