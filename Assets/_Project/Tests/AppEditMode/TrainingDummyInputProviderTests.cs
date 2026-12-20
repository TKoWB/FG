using FG.Sim;
using NUnit.Framework;
using System.Collections.Generic;

namespace FG.App.Tests
{
    public class TrainingDummyInputProviderTests
    {
        private static InputFrame AttackInput() =>
            new InputFrame(InputButtons.Right | InputButtons.Light,
                InputButtons.Light, InputButtons.None);

        private static CharacterDefinition MakeCharacter(bool hardKnockdown = false,
            bool withReversal = false, bool withThrow = false)
        {
            var hitbox = new CombatBox(200, 0, 5000, 1450);
            var jab = new MoveDefinition(0, "training-jab", "Training Jab", "5L",
                1, 3, 2, 100, 10, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(1, 3, hitbox, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Light),
                knockdown: hardKnockdown ? KnockdownType.Hard : KnockdownType.None);
            var moves = new List<MoveDefinition> { jab };
            var slots = new List<MoveSlot> { new MoveSlot("5L", 0) };
            if (withReversal)
            {
                var reversal = new MoveDefinition(1, "training-reversal", "Training Reversal", "623H",
                    3, 1, 4, 100, 10, 8, 0, 0, 0, 0,
                    new[] { new MoveHitbox(3, 3, hitbox, 10, GuardType.Mid, 0) },
                    type: MoveType.Special,
                    input: new MoveInputBinding(InputButtons.Heavy, MotionCommand.DragonPunch),
                    isReversal: true);
                moves.Add(reversal);
                slots.Add(new MoveSlot("623H", 1));
            }
            if (withThrow)
            {
                var throwMove = new MoveDefinition(2, "training-throw", "Training Throw", "THROW",
                    1, 3, 2, 100, 10, 8, 0, 0, 0, 0,
                    new[] { new MoveHitbox(1, 3, hitbox, 10, GuardType.Mid, 0) },
                    type: MoveType.Throw,
                    input: new MoveInputBinding(InputButtons.Light | InputButtons.Medium));
                moves.Add(throwMove);
                slots.Add(new MoveSlot("THROW", 2));
            }
            return new CharacterDefinition("dummy-tests", "Dummy Tests", "Tests",
                1, 1000, FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500), moves.ToArray(), slots.ToArray());
        }

        [Test]
        public void DummyModeCycleVisitsEveryModeAndWrapsToIdle()
        {
            var provider = new TrainingDummyInputProvider();

            Assert.AreEqual(TrainingDummyMode.Crouch, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.BlockStanding, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.BlockCrouch, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.BlockAll, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.RepeatJump, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.WakeupReversal, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.ThrowTech, provider.CycleMode());
            Assert.AreEqual(TrainingDummyMode.Idle, provider.CycleMode());
        }

        [Test]
        public void BlockCrouchHoldsBackAndDownRelativeToFacing()
        {
            var simulation = new Simulation();
            var provider = new TrainingDummyInputProvider();
            provider.SetMode(TrainingDummyMode.BlockCrouch);

            InputFrame input = provider.Sample(simulation.State,
                simulation.GetCharacter(PlayerId.P1), simulation.GetCharacter(PlayerId.P2));

            Assert.AreEqual(InputButtons.Right | InputButtons.Down, input.Held);
            Assert.AreEqual(InputButtons.None, input.Pressed);
        }

        [Test]
        public void RepeatJumpPressesOnlyWhenGroundedAndActionable()
        {
            var simulation = new Simulation();
            var provider = new TrainingDummyInputProvider();
            provider.SetMode(TrainingDummyMode.RepeatJump);

            InputFrame jump = provider.Sample(simulation.State,
                simulation.GetCharacter(PlayerId.P1), simulation.GetCharacter(PlayerId.P2));
            Assert.AreEqual(InputButtons.Up, jump.Pressed);
            simulation.Step(InputFrame.Neutral, jump);

            InputFrame duringPreJump = provider.Sample(simulation.State,
                simulation.GetCharacter(PlayerId.P1), simulation.GetCharacter(PlayerId.P2));
            Assert.AreEqual(InputButtons.None, duringPreJump.Pressed);
        }

        [Test]
        public void WakeupReversalDummyBuffersTheAuthoredMotionIntoWakeup()
        {
            CharacterDefinition character = MakeCharacter(hardKnockdown: true, withReversal: true);
            var simulation = new Simulation(p1Character: character, p2Character: character);
            var provider = new TrainingDummyInputProvider();
            provider.SetMode(TrainingDummyMode.WakeupReversal);

            simulation.Step(AttackInput(), InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Knockdown, simulation.State.P2.StateId);

            for (int i = 0; i < 60 && simulation.State.P2.StateId != FighterStateId.Attack; i++)
            {
                InputFrame p2 = provider.Sample(simulation.State, character, character);
                simulation.Step(InputFrame.Neutral, p2);
            }

            Assert.AreEqual(FighterStateId.Attack, simulation.State.P2.StateId);
            Assert.AreEqual(1, simulation.State.P2.ActiveMoveId);
        }

        [Test]
        public void ThrowTechDummyEmitsOneChordEdgePerIncomingThrow()
        {
            CharacterDefinition character = MakeCharacter(withThrow: true);
            var simulation = new Simulation(p1Character: character, p2Character: character);
            var provider = new TrainingDummyInputProvider();
            provider.SetMode(TrainingDummyMode.ThrowTech);
            InputFrame throwInput = new InputFrame(InputButtons.Light | InputButtons.Medium,
                InputButtons.Light | InputButtons.Medium, InputButtons.None);
            simulation.Step(throwInput, InputFrame.Neutral);

            InputFrame first = provider.Sample(simulation.State, character, character);
            InputFrame repeated = provider.Sample(simulation.State, character, character);

            Assert.AreEqual(InputButtons.Light | InputButtons.Medium, first.Pressed);
            Assert.AreEqual(InputButtons.None, repeated.Pressed);
            Assert.AreEqual(InputButtons.Light | InputButtons.Medium, repeated.Held);
        }
    }
}
