
using System;
using NUnit.Framework;
using FG.App;

namespace FG.App.Tests
{
    public class TickAccumulatorTests
    {
        // =========================================
        // 01-03. DIFFERENT RENDER FRAME RATES
        // =========================================

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void TenSeconds_ProducesExactly600Ticks(
            int renderFps)
        {
            const long frequency = 10_000_003;
            const int seconds = 10;

            TickAccumulator clock =
                new TickAccumulator(frequency);

            int renderFrames =
                renderFps * seconds;

            long previousTimestamp = 0;
            int totalSteps = 0;

            for (int frame = 1;
                 frame <= renderFrames;
                 frame++)
            {
                // Tính timestamp tuyệt đối,
                // tránh cộng dồn sai số làm tròn.
                long timestamp =
                    (long)frame * frequency / renderFps;

                long elapsed =
                    timestamp - previousTimestamp;

                int steps = clock.Advance(elapsed);

                totalSteps += steps;

                previousTimestamp = timestamp;

                Assert.IsFalse(clock.WasClamped);

                Assert.LessOrEqual(
                    steps,
                    TickAccumulator.MaxCatchUpTicks
                );
            }

            Assert.AreEqual(
                frequency * seconds,
                previousTimestamp
            );

            Assert.AreEqual(600, totalSteps);
            Assert.AreEqual(0L, clock.Remainder);
        }

        // =========================================
        // 04. ACCUMULATE PARTIAL TICKS
        // =========================================

        [Test]
        public void SubTickTime_IsPreserved()
        {
            TickAccumulator clock =
                new TickAccumulator(1000);

            Assert.AreEqual(0, clock.Advance(16));
            Assert.AreEqual(960L, clock.Remainder);

            Assert.AreEqual(1, clock.Advance(1));
            Assert.AreEqual(20L, clock.Remainder);

            Assert.AreEqual(0, clock.Advance(0));
            Assert.AreEqual(20L, clock.Remainder);

            Assert.IsFalse(clock.WasClamped);
        }

        // =========================================
        // 05. IRREGULAR RENDER FRAME TIMES
        // =========================================

        [Test]
        public void IrregularFrameTimes_AreConsistent()
        {
            TickAccumulator clock =
                new TickAccumulator(1000);

            int[] elapsedValues =
            {
                1, 33, 5, 0, 61, 8, 20, 72
            };

            int totalSteps = 0;

            foreach (int elapsed in elapsedValues)
            {
                totalSteps += clock.Advance(elapsed);

                Assert.IsFalse(clock.WasClamped);
            }

            // Tổng thời gian = 200 ms.
            // 0.2 giây * 60 Hz = 12 tick.

            Assert.AreEqual(12, totalSteps);
            Assert.AreEqual(0L, clock.Remainder);
        }

        // =========================================
        // 06. LONG RUN - NO ROUNDING DRIFT
        // =========================================

        [Test]
        public void TenMinutes_HasNoRoundingDrift()
        {
            const long frequency = 10_000_003;
            const int renderFps = 144;
            const int seconds = 600;

            TickAccumulator clock =
                new TickAccumulator(frequency);

            long previousTimestamp = 0;
            long totalSteps = 0;

            int renderFrames =
                renderFps * seconds;

            for (int frame = 1;
                 frame <= renderFrames;
                 frame++)
            {
                long timestamp =
                    (long)frame * frequency / renderFps;

                long elapsed =
                    timestamp - previousTimestamp;

                totalSteps += clock.Advance(elapsed);

                previousTimestamp = timestamp;
            }

            Assert.AreEqual(36000L, totalSteps);
            Assert.AreEqual(0L, clock.Remainder);
        }

        // =========================================
        // 07. CATCH-UP LIMIT
        // =========================================

        [Test]
        public void LargeElapsed_IsClampedToFiveTicks()
        {
            TickAccumulator clock =
                new TickAccumulator(1000);

            // Tích lũy 10 ms trước.
            Assert.AreEqual(0, clock.Advance(10));
            Assert.AreEqual(600L, clock.Remainder);

            // Giả lập lag 1 giây.
            int steps = clock.Advance(1000);

            Assert.AreEqual(5, steps);
            Assert.IsTrue(clock.WasClamped);

            // Phần dư cũ phải được giữ nguyên.
            Assert.AreEqual(600L, clock.Remainder);

            // Update bình thường tiếp theo.
            Assert.AreEqual(1, clock.Advance(7));
            Assert.AreEqual(20L, clock.Remainder);

            Assert.IsFalse(clock.WasClamped);
        }

        // =========================================
        // 08. CATCH-UP BOUNDARY
        // =========================================

        [Test]
        public void CatchUpBoundary_IsCorrect()
        {
            TickAccumulator clock =
                new TickAccumulator(1000);

            // 83 ms * 60 = 4980.
            Assert.AreEqual(4, clock.Advance(83));
            Assert.AreEqual(980L, clock.Remainder);
            Assert.IsFalse(clock.WasClamped);

            // 84 ms * 60 = 5040.
            // Phase mới bị giới hạn còn 5000.
            Assert.AreEqual(5, clock.Advance(84));
            Assert.AreEqual(980L, clock.Remainder);
            Assert.IsTrue(clock.WasClamped);

            // 980 + 60 = 1040.
            Assert.AreEqual(1, clock.Advance(1));
            Assert.AreEqual(40L, clock.Remainder);
        }

        // =========================================
        // 09. OVERFLOW PROTECTION
        // =========================================

        [Test]
        public void ExtremeElapsed_DoesNotOverflow()
        {
            long frequency =
                long.MaxValue /
                (TickAccumulator.MaxCatchUpTicks + 1);

            TickAccumulator clock =
                new TickAccumulator(frequency);

            // Tạo một phần dư nhỏ.
            Assert.AreEqual(0, clock.Advance(1));
            Assert.AreEqual(60L, clock.Remainder);

            // Thời gian cực lớn vẫn chỉ chạy 5 tick.
            Assert.AreEqual(
                5,
                clock.Advance(long.MaxValue)
            );

            Assert.IsTrue(clock.WasClamped);
            Assert.AreEqual(60L, clock.Remainder);
        }

        // =========================================
        // 10. INVALID FREQUENCY
        // =========================================

        [Test]
        public void InvalidFrequency_ThrowsException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = new TickAccumulator(0);
                }
            );

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = new TickAccumulator(-1);
                }
            );

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = new TickAccumulator(long.MaxValue);
                }
            );
        }

        // =========================================
        // 11. NEGATIVE ELAPSED TIME
        // =========================================

        [Test]
        public void NegativeElapsed_ThrowsException()
        {
            TickAccumulator clock =
                new TickAccumulator(1000);

            Assert.Throws<ArgumentOutOfRangeException>(
                () =>
                {
                    _ = clock.Advance(-1);
                }
            );
        }
    }
}
