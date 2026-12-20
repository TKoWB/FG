using NUnit.Framework;
using System.Collections.Generic;

namespace FG.Sim.Tests
{
    public class TrainingSimulationTests
    {
        private static InputFrame AttackInput() =>
            new InputFrame(InputButtons.Right | InputButtons.Light,
                InputButtons.Light, InputButtons.None);
        private static InputFrame ThrowInput() =>
            new InputFrame(InputButtons.Light | InputButtons.Medium,
                InputButtons.Light | InputButtons.Medium, InputButtons.None);

        private static CharacterDefinition MakeCharacter(bool hardKnockdown = false,
            bool withReversal = false, bool withThrow = false, bool longThrowbox = false)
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
            return new CharacterDefinition("training-controls", "Training Controls", "Tests",
                1, 1000, FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, longThrowbox ? 5000 : 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500),
                moves.ToArray(), slots.ToArray());
        }

        [Test]
        public void InfiniteHealthRestoresOnEnableAndStillAppliesCombatReactions()
        {
            CharacterDefinition character = MakeCharacter();
            var simulation = new Simulation(p1Character: character, p2Character: character);
            simulation.Step(AttackInput(), InputFrame.Neutral);
            Assert.AreEqual(900, simulation.State.P2.Health);

            simulation.SetInfiniteHealth(PlayerId.P2, true);
            Assert.AreEqual(1000, simulation.State.P2.Health);
            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(AttackInput(), InputFrame.Neutral);

            Assert.AreEqual(1000, simulation.State.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, simulation.State.P2.StateId);
            Assert.AreEqual(100, simulation.State.LastContact.Damage);
        }

        [Test]
        public void FullInvulnerabilityIsPerPlayerAndRejectsIncomingContacts()
        {
            CharacterDefinition character = MakeCharacter();
            var simulation = new Simulation(p1Character: character, p2Character: character);
            simulation.SetFullInvulnerability(PlayerId.P2, true);

            simulation.Step(AttackInput(), InputFrame.Neutral);

            Assert.IsTrue(simulation.IsFullInvulnerabilityEnabled(PlayerId.P2));
            Assert.IsFalse(simulation.IsFullInvulnerabilityEnabled(PlayerId.P1));
            Assert.AreEqual(1000, simulation.State.P2.Health);
            Assert.AreEqual(FighterStateId.Idle, simulation.State.P2.StateId);
            Assert.AreEqual(ContactType.None, simulation.State.LastContact.Type);
        }

        [Test]
        public void FullInvulnerabilityRejectsIncomingThrows()
        {
            CharacterDefinition character = MakeCharacter(withThrow: true, longThrowbox: true);
            var simulation = new Simulation(p1Character: character, p2Character: character);
            simulation.SetFullInvulnerability(PlayerId.P2, true);

            simulation.Step(ThrowInput(), InputFrame.Neutral);

            Assert.AreEqual(1000, simulation.State.P2.Health);
            Assert.AreEqual(FighterStateId.Idle, simulation.State.P2.StateId);
            Assert.AreEqual(ContactType.None, simulation.State.LastContact.Type);
        }

        [Test]
        public void TrainingProtectionSettingsRestoreFromSnapshotAndAffectChecksum()
        {
            var simulation = new Simulation();
            ulong initialChecksum = simulation.GetChecksum();
            simulation.SetInfiniteHealth(PlayerId.P2, true);
            simulation.SetFullInvulnerability(PlayerId.P1, true);
            ulong protectedChecksum = simulation.GetChecksum();
            Assert.AreNotEqual(initialChecksum, protectedChecksum);

            SimulationSnapshot snapshot = simulation.CreateSnapshot();
            simulation.SaveState(snapshot);
            simulation.SetInfiniteHealth(PlayerId.P2, false);
            simulation.SetFullInvulnerability(PlayerId.P1, false);
            simulation.LoadState(snapshot);

            Assert.IsTrue(simulation.IsInfiniteHealthEnabled(PlayerId.P2));
            Assert.IsTrue(simulation.IsFullInvulnerabilityEnabled(PlayerId.P1));
            Assert.AreEqual(protectedChecksum, simulation.GetChecksum());
        }

        [Test]
        public void ResetRestoresBothFightersAndClearsAllTransientTimelineState()
        {
            CharacterDefinition character = MakeCharacter();
            var simulation = new Simulation(p1Character: character, p2Character: character);
            simulation.SetInfiniteHealth(PlayerId.P2, true);
            simulation.SetFullInvulnerability(PlayerId.P2, true);
            for (int i = 0; i < 12; i++)
                simulation.Step(new InputFrame(InputButtons.Right, InputButtons.None, InputButtons.None),
                    InputFrame.Neutral);
            long oldTick = simulation.CurrentTick;
            Assert.Greater(simulation.GetHistoryCount(PlayerId.P1), 0);
            Assert.Greater(simulation.GetInputBufferClock(PlayerId.P1), 0);

            simulation.Reset(Fix.FromRaw(-15650), Fix.FromRaw(-11650));

            Assert.AreEqual(0, simulation.CurrentTick);
            Assert.AreEqual(-15650, simulation.State.P1.PositionX.Raw);
            Assert.AreEqual(-11650, simulation.State.P2.PositionX.Raw);
            Assert.AreEqual(FighterStateId.Idle, simulation.State.P1.StateId);
            Assert.AreEqual(FighterStateId.Idle, simulation.State.P2.StateId);
            Assert.AreEqual(1000, simulation.State.P1.Health);
            Assert.AreEqual(1000, simulation.State.P2.Health);
            Assert.AreEqual(0, simulation.GetHistoryCount(PlayerId.P1));
            Assert.AreEqual(0, simulation.GetHistoryCount(PlayerId.P2));
            Assert.AreEqual(0, simulation.GetInputBufferClock(PlayerId.P1));
            Assert.AreEqual(0, simulation.GetInputBufferClock(PlayerId.P2));
            Assert.IsFalse(simulation.TryRestore(oldTick));
            Assert.IsTrue(simulation.IsInfiniteHealthEnabled(PlayerId.P2));
            Assert.IsTrue(simulation.IsFullInvulnerabilityEnabled(PlayerId.P2));
        }

        [Test]
        public void MotionParserDoesNotAllocateWhileMatchingCommands()
        {
            var history = new InputHistory();
            history.Record(1, new InputFrame(InputButtons.Down, InputButtons.None, InputButtons.None),
                Facing.Right);
            history.Record(2, new InputFrame(InputButtons.Down | InputButtons.Right,
                InputButtons.None, InputButtons.None), Facing.Right);
            history.Record(3, new InputFrame(InputButtons.Right, InputButtons.None, InputButtons.None),
                Facing.Right);

            for (int i = 0; i < 16; i++)
                MotionParser.TryMatch(MotionCommand.QuarterCircleForward, history, 3, 20, 0, out _);

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 256; i++)
                MotionParser.TryMatch(MotionCommand.QuarterCircleForward, history, 3, 20, 0, out _);
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated, "Motion parsing allocated managed memory: " + allocated + " bytes.");
        }

        [Test]
        public void InvalidResetPositionsAreRejectedWithoutChangingState()
        {
            var simulation = new Simulation();
            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            ulong checksum = simulation.GetChecksum();

            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                simulation.Reset(Fix.FromInt(-20), Fix.FromInt(20)));

            Assert.AreEqual(1, simulation.CurrentTick);
            Assert.AreEqual(checksum, simulation.GetChecksum());
        }
    }
}
