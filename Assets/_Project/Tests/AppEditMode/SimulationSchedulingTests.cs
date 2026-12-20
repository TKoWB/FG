
using NUnit.Framework;
using FG.App;
using FG.Sim;

namespace FG.App.Tests
{
    public class SimulationSchedulingTests
    {
        // =========================================
        // SCRIPTED INPUT EVENTS
        // =========================================

        private static readonly (
            double Time,
            InputButtons Button,
            bool IsDown
        )[] Events =
        {
            (0.005, InputButtons.Right, true),
            (0.020, InputButtons.Light, true),
            (0.027, InputButtons.Light, false),
            (0.040, InputButtons.Right, false),

            (1.003, InputButtons.Down, true),
            (1.021, InputButtons.Up, true),
            (1.044, InputButtons.Up, false),
            (1.061, InputButtons.Down, false),

            (5.007, InputButtons.Left, true),
            (5.011, InputButtons.Right, true),
            (5.043, InputButtons.Left, false),
            (5.061, InputButtons.Right, false),

            (9.971, InputButtons.Heavy, true),
            (9.989, InputButtons.Heavy, false)
        };

        // =========================================
        // FEED INPUT EVENTS
        // =========================================

        private static void FeedThrough(
            InputTimeline timeline,
            ref int index,
            double now)
        {
            while (index < Events.Length &&
                   Events[index].Time <= now)
            {
                var item = Events[index];

                bool accepted =
                    timeline.TryEnqueue(
                        item.Button,
                        item.IsDown,
                        item.Time
                    );

                Assert.IsTrue(accepted);

                index++;
            }
        }

        // =========================================
        // DIRECT REFERENCE SIMULATION
        // =========================================

        private static ulong[] BuildReferenceTrace(
            int ticks)
        {
            Simulation sim =
                new Simulation();

            InputTimeline timeline =
                new InputTimeline();

            int eventIndex = 0;

            ulong[] checksums =
                new ulong[ticks];

            for (int tick = 1;
                 tick <= ticks;
                 tick++)
            {
                double cutoff =
                    (double)tick /
                    SimInfo.TicksPerSecond;

                FeedThrough(
                    timeline,
                    ref eventIndex,
                    cutoff
                );

                InputFrame input =
                    timeline.ReadThrough(cutoff);

                sim.Step(
                    input,
                    InputFrame.Neutral
                );

                checksums[tick - 1] =
                    sim.GetChecksum();
            }

            return checksums;
        }

        // =========================================
        // ADVANCE SCHEDULED SIMULATION
        // =========================================

        private static void AdvanceAndCompare(
            Simulation sim,
            TickAccumulator clock,
            InputTimeline timeline,
            ref int eventIndex,
            long elapsed,
            double now,
            ulong[] expected)
        {
            FeedThrough(
                timeline,
                ref eventIndex,
                now
            );

            int steps =
                clock.Advance(elapsed);

            Assert.IsFalse(
                clock.WasClamped
            );

            for (int i = 0; i < steps; i++)
            {
                double cutoff =
                    InputTimeline.CutoffForStep(
                        now,
                        steps,
                        i,
                        clock.Remainder,
                        clock.Frequency
                    );

                InputFrame p1 =
                    timeline.ReadThrough(cutoff);

                sim.Step(
                    p1,
                    InputFrame.Neutral
                );

                Assert.LessOrEqual(
                    sim.CurrentTick,
                    (long)expected.Length
                );

                int index =
                    (int)sim.CurrentTick - 1;

                Assert.AreEqual(
                    expected[index],
                    sim.GetChecksum(),
                    $"Mismatch at tick {sim.CurrentTick}"
                );
            }
        }

        // =========================================
        // 01-03. FPS INDEPENDENCE
        // =========================================

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void DifferentRenderFps_MatchReference(
            int renderFps)
        {
            const long frequency = 10_000_003;

            const int seconds = 10;

            const int expectedTicks = 600;

            ulong[] reference =
                BuildReferenceTrace(expectedTicks);

            Simulation sim =
                new Simulation();

            TickAccumulator clock =
                new TickAccumulator(frequency);

            InputTimeline timeline =
                new InputTimeline();

            int eventIndex = 0;

            long previousTimestamp = 0;

            int renderFrames =
                renderFps * seconds;

            for (int frame = 1;
                 frame <= renderFrames;
                 frame++)
            {
                long timestamp =
                    (long)frame *
                    frequency /
                    renderFps;

                long elapsed =
                    timestamp -
                    previousTimestamp;

                previousTimestamp =
                    timestamp;

                double now =
                    (double)timestamp /
                    frequency;

                AdvanceAndCompare(
                    sim,
                    clock,
                    timeline,
                    ref eventIndex,
                    elapsed,
                    now,
                    reference
                );
            }

            Assert.AreEqual(
                600L,
                sim.CurrentTick
            );

            Assert.AreEqual(
                0L,
                clock.Remainder
            );

            Assert.AreEqual(
                Events.Length,
                eventIndex
            );

            Assert.AreEqual(
                0,
                timeline.PendingCount
            );

            Assert.AreEqual(
                reference[599],
                sim.GetChecksum()
            );
        }

        // =========================================
        // 04. IRREGULAR FRAME TIMING
        // =========================================

        [Test]
        public void IrregularFrames_MatchReference()
        {
            const long frequency = 1000;

            int[] frameTimes =
            {
                1, 33, 5, 0, 61, 8, 20, 72
            };

            ulong[] reference =
                BuildReferenceTrace(600);

            Simulation sim =
                new Simulation();

            TickAccumulator clock =
                new TickAccumulator(frequency);

            InputTimeline timeline =
                new InputTimeline();

            int eventIndex = 0;

            long timestamp = 0;

            // Mỗi vòng = 200 ms.
            // 50 vòng = 10 giây.
            for (int cycle = 0;
                 cycle < 50;
                 cycle++)
            {
                foreach (int elapsed in frameTimes)
                {
                    timestamp += elapsed;

                    double now =
                        (double)timestamp /
                        frequency;

                    AdvanceAndCompare(
                        sim,
                        clock,
                        timeline,
                        ref eventIndex,
                        elapsed,
                        now,
                        reference
                    );
                }
            }

            Assert.AreEqual(
                10000L,
                timestamp
            );

            Assert.AreEqual(
                600L,
                sim.CurrentTick
            );

            Assert.AreEqual(
                0L,
                clock.Remainder
            );

            Assert.AreEqual(
                0,
                timeline.PendingCount
            );

            Assert.AreEqual(
                reference[599],
                sim.GetChecksum()
            );
        }

        // =========================================
        // 05. CATCH-UP DOES NOT SKIP GAMEPLAY TICKS
        // =========================================

        [Test]
        public void ClampedSchedule_DoesNotSkipTicks()
        {
            Simulation scheduled =
                new Simulation();

            Simulation direct =
                new Simulation();

            TickAccumulator clock =
                new TickAccumulator(1000);

            // 10ms: chưa đủ một tick.
            Assert.AreEqual(
                0,
                clock.Advance(10)
            );

            // Lag 1 giây: chỉ chạy 5 tick.
            int steps =
                clock.Advance(1000);

            Assert.AreEqual(5, steps);

            Assert.IsTrue(
                clock.WasClamped
            );

            for (int i = 0; i < steps; i++)
            {
                scheduled.Step(
                    InputFrame.Neutral,
                    InputFrame.Neutral
                );
            }

            Assert.AreEqual(
                5L,
                scheduled.CurrentTick
            );

            // Cộng thêm 7ms với phase còn lại.
            steps = clock.Advance(7);

            Assert.AreEqual(1, steps);

            scheduled.Step(
                InputFrame.Neutral,
                InputFrame.Neutral
            );

            // Reference chạy trực tiếp 6 tick.
            for (int i = 0; i < 6; i++)
            {
                direct.Step(
                    InputFrame.Neutral,
                    InputFrame.Neutral
                );
            }

            Assert.AreEqual(
                6L,
                scheduled.CurrentTick
            );

            Assert.AreEqual(
                direct.GetChecksum(),
                scheduled.GetChecksum()
            );

            // Không được bỏ qua bất kỳ tick nào.
            for (long tick = 1; tick <= 6; tick++)
            {
                Assert.IsTrue(
                    scheduled.TryGetHistoryTick(
                        PlayerId.P1,
                        tick,
                        out _
                    )
                );

                Assert.IsTrue(
                    scheduled.TryGetHistoryTick(
                        PlayerId.P2,
                        tick,
                        out _
                    )
                );
            }
        }
    }
}
