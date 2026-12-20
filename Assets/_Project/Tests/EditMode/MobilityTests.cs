using System;
using NUnit.Framework;

namespace FG.Sim.Tests
{
    public class MobilityTests
    {
        private static InputFrame Hold(InputButtons buttons) => new InputFrame(buttons, 0, 0);
        private static InputFrame Jump(InputButtons direction = 0) =>
            new InputFrame(direction | InputButtons.Up, InputButtons.Up, 0);

        private static FighterState Tick(Simulation sim, InputFrame p1 = default, InputFrame p2 = default)
        {
            sim.Step(p1, p2);
            return sim.State.P1;
        }

        [Test]
        public void GroundWalk_BrakesBeforeReversing_AndCrouchStops()
        {
            var sim = new Simulation();
            var right = Hold(InputButtons.Right);
            var left = Hold(InputButtons.Left);
            foreach (var expected in new[] { 20, 40, 60, 60 })
                Assert.AreEqual(expected, Tick(sim, right).VelocityX.Raw);
            foreach (var expected in new[] { 40, 20, 0, -20, -40 })
                Assert.AreEqual(expected, Tick(sim, left).VelocityX.Raw);
            var x = sim.State.P1.PositionX;
            var crouch = Tick(sim, Hold(InputButtons.Down | InputButtons.Left));
            Assert.AreEqual(FighterStateId.Crouch, crouch.StateId);
            Assert.AreEqual(x, crouch.PositionX);
            Assert.AreEqual(0, crouch.VelocityX.Raw);
            Tick(sim, Jump(InputButtons.Light));
            Assert.AreEqual(FighterStateId.PreJump, sim.State.P1.StateId);
        }

        [Test]
        public void JumpAndNormal_PreserveIndependentBufferWindows()
        {
            var sim = new Simulation();
            var buttons = InputButtons.Up | InputButtons.Light;
            Tick(sim, new InputFrame(buttons, buttons, 0));
            Assert.AreEqual(0, sim.GetInputBufferRemaining(PlayerId.P1, BufferCommand.Jump));
            for (int remaining = 5; remaining >= 0; remaining--)
            {
                Assert.AreEqual(remaining, sim.GetInputBufferRemaining(PlayerId.P1, BufferCommand.Light));
                Tick(sim, Hold(buttons));
            }
        }

        [TestCase(32, false)]
        [TestCase(34, true)]
        public void DashRequest_WaitsForLandingRecoveryOrExpires(int secondTap, bool accepted)
        {
            var sim = new Simulation(p1Mobility: new MobilitySettings(3, maxAirDashes: 0));
            Tick(sim, Jump());
            for (int tick = 2; tick <= 37; tick++)
            {
                bool tap = tick == secondTap - 2 || tick == secondTap;
                Tick(sim, tap ? Hold(InputButtons.Right) : default);
            }
            Assert.AreEqual(accepted ? FighterStateId.Dash : FighterStateId.Idle, sim.State.P1.StateId);
        }

        [Test]
        public void DefaultJump_ExactArcAndRecovery_NoAutoRepeat()
        {
            var sim = new Simulation();
            Tick(sim, Jump());
            Assert.AreEqual(0, sim.GetInputBufferCount(PlayerId.P1));
            for (int t = 1; t <= 75; t++)
            {
                var f = t == 1 ? sim.State.P1 : Tick(sim, Hold(InputButtons.Up));
                Assert.AreEqual(-2000, f.PositionX.Raw);
                if (t <= 3)
                {
                    Assert.AreEqual(FighterStateId.PreJump, f.StateId);
                    Assert.AreEqual(t - 1, f.StateFrame);
                }
                else if (t < 34)
                {
                    int n = t - 3;
                    Assert.AreEqual(FighterStateId.Air, f.StateId);
                    Assert.AreEqual(n - 1, f.StateFrame);
                    Assert.AreEqual(n * (240 - 8 * (n - 1)), f.PositionY.Raw);
                    Assert.AreEqual(240 - 16 * n, f.VelocityY.Raw);
                }
                else
                {
                    Assert.AreEqual(t < 37 ? FighterStateId.Landing : FighterStateId.Idle, f.StateId);
                    Assert.AreEqual(t < 37 ? t - 34 : t - 37, f.StateFrame);
                    Assert.AreEqual(0, f.PositionY.Raw);
                    Assert.AreEqual(0, f.VelocityY.Raw);
                }
            }
        }

        [TestCase(33, false, false)]
        [TestCase(34, false, true)]
        [TestCase(35, true, false)]
        public void LandingBuffer_ExactExpiryAndClear(int pressTick, bool clear, bool accepted)
        {
            var sim = new Simulation();
            Tick(sim, Jump());
            for (int t = 2; t <= 37; t++)
            {
                Tick(sim, t == pressTick ? Jump() : Hold(InputButtons.Left));
                if (t == pressTick && clear)
                {
                    var before = sim.State.P1;
                    sim.ClearInputHistory();
                    Assert.AreEqual(before, sim.State.P1);
                }
            }
            Assert.AreEqual(accepted ? FighterStateId.PreJump : FighterStateId.WalkB, sim.State.P1.StateId);
            if (accepted) Assert.AreEqual(-1, sim.State.P1.JumpAxis);
        }

        [TestCase(InputButtons.Left, -1)]
        [TestCase(InputButtons.Right, 1)]
        public void LaunchLocksWorldDirection_WithIndependentSettings(InputButtons button, int sign)
        {
            var sim = new Simulation(p2Mobility: new MobilitySettings(1, airSpeed: 55));
            Tick(sim, Jump(button), Jump(button));
            for (int i = 0; i < 3; i++) Tick(sim);
            Assert.AreEqual(sign * 80, sim.State.P1.VelocityX.Raw);
            Assert.AreEqual(sign * 55, sim.State.P2.VelocityX.Raw);
            Assert.AreEqual(0, sim.State.P1.StateFrame);
            Assert.AreEqual(2, sim.State.P2.StateFrame);
            Assert.AreNotEqual(new Simulation().GetChecksum(),
                new Simulation(p2Mobility: new MobilitySettings(1)).GetChecksum());
            Assert.Throws<ArgumentOutOfRangeException>(() => new Simulation(p1Mobility: default(MobilitySettings)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MobilitySettings(1, gravity: 0));
        }

        [TestCase(InputButtons.Right, FighterStateId.Dash, 180, 8)]
        [TestCase(InputButtons.Left, FighterStateId.Backdash, -150, 6)]
        public void GroundDash_TwoTaps_LocksVelocityAndExits(InputButtons button,
            FighterStateId state, int speed, int duration)
        {
            var sim = new Simulation();
            var direction = Hold(button);
            Tick(sim, direction);
            Tick(sim);
            int start = sim.State.P1.PositionX.Raw;
            for (int t = 0; t < duration; t++)
            {
                var f = Tick(sim, direction);
                Assert.AreEqual(state, f.StateId);
                Assert.AreEqual(t, f.StateFrame);
                Assert.AreEqual(start + (t + 1) * speed, f.PositionX.Raw);
            }
            Assert.AreNotEqual(state, Tick(sim, direction).StateId);
        }

        [TestCase(10, false, true)]
        [TestCase(11, false, false)]
        [TestCase(4, true, false)]
        public void TapWindow_IndependentOfExecutionBuffer(int gap, bool clear, bool recognized)
        {
            var sim = new Simulation();
            var right = Hold(InputButtons.Right);
            Tick(sim, right);
            if (clear) sim.ClearInputHistory();
            for (int t = 1; t < gap; t++) Tick(sim);
            Assert.AreEqual(recognized, Tick(sim, right).StateId == FighterStateId.Dash);
        }

        [Test]
        public void AirDash_OncePerJump_GravityContinues()
        {
            var sim = new Simulation();
            for (int jump = 0; jump < 2; jump++)
            {
                Tick(sim, Jump());
                Tick(sim);
                Tick(sim);
                var right = Hold(InputButtons.Right);
                Tick(sim, right);
                Tick(sim);
                int vy = sim.State.P1.VelocityY.Raw;
                for (int i = 0; i < 6; i++)
                {
                    var f = Tick(sim, i == 0 ? right : default);
                    Assert.AreEqual(FighterStateId.AirDash, f.StateId);
                    Assert.AreEqual(i, f.StateFrame);
                    Assert.AreEqual(vy - (i + 1) * 16, f.VelocityY.Raw);
                    Assert.AreEqual(200, f.VelocityX.Raw);
                    Assert.AreEqual(1, f.AirDashesUsed);
                }
                Tick(sim, right);
                Tick(sim);
                Assert.AreEqual(FighterStateId.Air, Tick(sim, right).StateId);
                for (int i = 0; i < 35; i++) Tick(sim);
                Assert.AreEqual(FighterStateId.Idle, sim.State.P1.StateId);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Pushbox_TransfersAtEitherCorner(bool right)
        {
            var sim = new Simulation();
            var toward = Hold(right ? InputButtons.Right : InputButtons.Left);
            for (int t = 0; t < 1100; t++)
            {
                Tick(sim, right ? toward : default, right ? default : toward);
                Assert.GreaterOrEqual(sim.State.P2.PositionX.Raw - sim.State.P1.PositionX.Raw, 700);
            }
            Assert.AreEqual(right ? 15650 : -14950, sim.State.P2.PositionX.Raw);
            Assert.AreEqual(right ? 14950 : -15650, sim.State.P1.PositionX.Raw);
        }

        [TestCase(4000, 1650, 2350)]
        [TestCase(4001, 1651, 2351)]
        public void GroundContact_SweepsThroughTieAndOddPenetration(int travel, int p1X, int p2X)
        {
            var speed = Fix.FromRaw(travel);
            var sim = new Simulation(p1MovementSettings: new FighterMovementSettings(speed, speed, speed, speed));
            Tick(sim, Hold(InputButtons.Right));
            Assert.AreEqual(p1X, sim.State.P1.PositionX.Raw);
            Assert.AreEqual(p2X, sim.State.P2.PositionX.Raw);
        }

        [Test]
        public void MirroredDash_ReplayMatchesEveryTick()
        {
            var sim = new Simulation();
            var replay = new Simulation();
            for (int i = 0; i < 160; i++)
            {
                int phase = i % 48;
                var p1 = phase == 0 ? Jump() : default;
                var p2 = p1;
                if (phase == 5 || phase == 7 || phase == 38 || phase == 40)
                {
                    p1 = Hold(InputButtons.Right);
                    p2 = Hold(InputButtons.Left);
                }
                Tick(sim, p1, p2);
                Tick(replay, p1, p2);
                Assert.AreEqual(sim.GetChecksum(), replay.GetChecksum());
                Assert.AreEqual(sim.State.P1.StateId, sim.State.P2.StateId);
                Assert.AreEqual(sim.State.P1.PositionY, sim.State.P2.PositionY);
                Assert.AreEqual(-sim.State.P1.PositionX.Raw, sim.State.P2.PositionX.Raw);
            }
        }

        [Test]
        public void MaxDistAndAirborneCrossUp()
        {
            var sim = new Simulation();
            for (int i = 0; i < 200; i++) Tick(sim, Hold(InputButtons.Left), Hold(InputButtons.Right));
            Assert.AreEqual(-5000, sim.State.P1.PositionX.Raw);
            Assert.AreEqual(5000, sim.State.P2.PositionX.Raw);
            for (int i = 0; i < 200; i++) Tick(sim, Hold(InputButtons.Right), Hold(InputButtons.Left));
            Tick(sim, Jump(InputButtons.Right));
            for (int i = 0; i < 40; i++) Tick(sim);
            Assert.GreaterOrEqual(sim.State.P1.PositionX.Raw - sim.State.P2.PositionX.Raw, 700);
            Assert.AreEqual(Facing.Left, sim.State.P1.Facing);
        }
    }
}
