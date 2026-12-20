using System;
using NUnit.Framework;

namespace FG.Sim.Tests
{
    public class SimulationHardeningTests
    {
        private static InputFrame Held(InputButtons buttons) =>
            new InputFrame(buttons, InputButtons.None, InputButtons.None);

        private static InputFrame Pressed(InputButtons held, InputButtons pressed) =>
            new InputFrame(held, pressed, InputButtons.None);

        [Test]
        public void SaveAndLoadRestoresInputAndSimulationStateForDeterministicReplay()
        {
            var simulation = new Simulation(historyCapacity: 32);
            SimulationSnapshot snapshot = simulation.CreateSnapshot();
            ulong checkpointChecksum = 0;
            var expected = new ulong[8];
            var expectedStates = new SimulationState[8];
            var expectedP1HistoryCounts = new int[8];
            var expectedP1BufferCounts = new int[8];
            var expectedP1BufferClocks = new long[8];
            for (int tick = 0; tick < 16; tick++)
            {
                simulation.Step(FrameAt(tick), InputFrame.Neutral);
                if (tick == 7)
                {
                    simulation.SaveState(snapshot);
                    checkpointChecksum = simulation.GetChecksum();
                }
                else if (tick >= 8)
                {
                    int index = tick - 8;
                    expected[index] = simulation.GetChecksum();
                    expectedStates[index] = simulation.State;
                    expectedP1HistoryCounts[index] = simulation.GetHistoryCount(PlayerId.P1);
                    expectedP1BufferCounts[index] = simulation.GetInputBufferCount(PlayerId.P1);
                    expectedP1BufferClocks[index] = simulation.GetInputBufferClock(PlayerId.P1);
                }
            }

            for (int tick = 0; tick < 8; tick++)
                simulation.Step(FrameAt(tick + 16), InputFrame.Neutral);

            simulation.LoadState(snapshot);
            Assert.AreEqual(checkpointChecksum, simulation.GetChecksum());
            for (int tick = 0; tick < expected.Length; tick++)
            {
                simulation.Step(FrameAt(tick + 8), InputFrame.Neutral);
                Assert.AreEqual(expectedStates[tick].P1.PositionX.Raw, simulation.State.P1.PositionX.Raw,
                    "P1 position diverged at replay offset " + tick + ".");
                Assert.AreEqual(expectedStates[tick].P1.StateId, simulation.State.P1.StateId);
                Assert.AreEqual(expectedStates[tick].P2.Health, simulation.State.P2.Health);
                Assert.AreEqual(expectedP1HistoryCounts[tick], simulation.GetHistoryCount(PlayerId.P1));
                Assert.AreEqual(expectedP1BufferCounts[tick], simulation.GetInputBufferCount(PlayerId.P1));
                Assert.AreEqual(expectedP1BufferClocks[tick], simulation.GetInputBufferClock(PlayerId.P1));
                Assert.AreEqual(expected[tick], simulation.GetChecksum(), "Replay diverged at offset " + tick);
            }
        }

        [Test]
        public void RollbackRingRestoresExactlySixteenPastTicks()
        {
            var simulation = new Simulation();
            var checksums = new ulong[21];
            checksums[0] = simulation.GetChecksum();
            for (int tick = 1; tick <= 20; tick++)
            {
                simulation.Step(Held(InputButtons.Right), InputFrame.Neutral);
                checksums[tick] = simulation.GetChecksum();
            }

            Assert.IsFalse(simulation.TryRestore(3));
            Assert.IsTrue(simulation.TryRestore(4));
            Assert.AreEqual(4, simulation.CurrentTick);
            Assert.AreEqual(checksums[4], simulation.GetChecksum());
            Assert.IsFalse(simulation.TryRestore(20));
        }

        [Test]
        public void SnapshotFromDifferentSimulationConfigurationIsRejected()
        {
            var source = new Simulation();
            SimulationSnapshot snapshot = source.CreateSnapshot();
            source.SaveState(snapshot);

            var differentConfig = new Simulation(p1Mobility: new MobilitySettings(preJumpTicks: 4));
            Assert.Throws<ArgumentException>(() => differentConfig.LoadState(snapshot));
        }

        [Test]
        public void SteppingSimulationDoesNotAllocateManagedMemory()
        {
            var simulation = Ready(MakeCombatCharacter(ComboRules.Default, KnockdownType.Soft));
            bool emittedMoveEvent = false;
            for (int i = 0; i < 32; i++)
            {
                simulation.Step(AllocationProbeInput(i), InputFrame.Neutral);
                emittedMoveEvent |= ContainsEvent(simulation.State, SimEventType.MoveStarted);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 256; i++)
                simulation.Step(AllocationProbeInput(i), InputFrame.Neutral);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.IsTrue(emittedMoveEvent, "Allocation probe did not exercise move event generation.");
            Assert.AreEqual(0, allocated, "Simulation.Step allocated managed memory: " + allocated + " bytes.");
        }

        [Test]
        public void WakeupThrowProtectionExpiresOnConfiguredStateFrame()
        {
            CharacterDefinition character = MakeCombatCharacter(
                new ComboRules(new[] { 1000, 1000, 900, 800 }, hardKnockdownTicks: 3,
                    wakeupTicks: 3, wakeupThrowInvulnerabilityTicks: 2),
                KnockdownType.Hard);
            Simulation simulation = Ready(character);
            StartKnockdown(simulation);

            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(Pressed(InputButtons.Right | InputButtons.Light | InputButtons.Medium,
                InputButtons.Light | InputButtons.Medium), InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Wakeup, simulation.State.P2.StateId);
            Assert.IsFalse(ContainsEvent(simulation.State, SimEventType.ThrowSuccess));

            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Wakeup, simulation.State.P2.StateId);
            Assert.IsFalse(ContainsEvent(simulation.State, SimEventType.ThrowSuccess));

            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(ContactType.Throw, simulation.State.LastContact.Type);
            Assert.AreEqual(simulation.CurrentTick, simulation.State.LastContact.Tick);
        }

        [Test]
        public void OtgKeepsComboScalingAndCannotResetItsBudgetWithRepeatedKnockdowns()
        {
            ComboRules rules = new ComboRules(new[] { 1000, 700, 400, 200 },
                damageFloorPermille: 200, hardKnockdownTicks: 30,
                maxOtgHitsPerCombo: 1);
            CharacterDefinition character = MakeCombatCharacter(rules, KnockdownType.Soft);
            Simulation simulation = Ready(character);
            StartKnockdown(simulation);

            for (int i = 0; i < 2; i++)
                simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium),
                InputFrame.Neutral);
            simulation.Step(Held(InputButtons.Right | InputButtons.Medium), InputFrame.Neutral);

            Assert.AreEqual(FighterStateId.Knockdown, simulation.State.P2.StateId);
            Assert.AreEqual(2, simulation.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(170, simulation.State.P2.CombatData.ComboDamage);
            Assert.AreEqual(70, simulation.State.LastContact.Damage);
            Assert.AreEqual(1, simulation.State.P2.CombatData.OtgHitsTaken);
            int healthAfterFirstOtg = simulation.State.P2.Health;

            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(InputFrame.Neutral, InputFrame.Neutral);
            simulation.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium),
                InputFrame.Neutral);
            simulation.Step(Held(InputButtons.Right | InputButtons.Medium), InputFrame.Neutral);

            Assert.AreEqual(FighterStateId.Knockdown, simulation.State.P2.StateId);
            Assert.AreEqual(healthAfterFirstOtg, simulation.State.P2.Health);
            Assert.AreEqual(2, simulation.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(1, simulation.State.P2.CombatData.OtgHitsTaken);
        }

        private static InputFrame FrameAt(int tick)
        {
            if (tick % 5 == 0)
                return Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light);
            if (tick % 7 == 0)
                return Pressed(InputButtons.Left, InputButtons.None);
            return Held(tick % 2 == 0 ? InputButtons.Right : InputButtons.None);
        }

        private static InputFrame AllocationProbeInput(int tick) =>
            tick % 8 == 0
                ? Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light)
                : Held(InputButtons.Right);

        private static CharacterDefinition MakeCombatCharacter(ComboRules rules, KnockdownType starterKnockdown)
        {
            var hitbox = new CombatBox(200, 0, 1200, 1450);
            var starter = new MoveDefinition(0, "starter", "Starter", "5L",
                2, 1, 1, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 2, hitbox, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Light),
                knockdown: starterKnockdown);
            var otg = new MoveDefinition(1, "otg", "OTG", "5M",
                2, 1, 1, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 2, hitbox, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Medium),
                knockdown: KnockdownType.Soft,
                canHitKnockdown: true);
            var throwMove = new MoveDefinition(2, "throw", "Throw", "5H",
                1, 3, 2, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(1, 3, hitbox, 10, GuardType.Throw, 0) },
                MoveType.Throw, new MoveInputBinding(InputButtons.Light | InputButtons.Medium));

            return new CharacterDefinition("hardening", "Hardening", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { hitbox },
                new CombatBox(-900, 0, 1800, 1500),
                new[] { starter, otg, throwMove },
                new[] { new MoveSlot("5L", 0), new MoveSlot("5M", 1), new MoveSlot("5H", 2) },
                rules);
        }

        private static Simulation Ready(CharacterDefinition character)
        {
            var simulation = new Simulation(p1Character: character, p2Character: character);
            for (int i = 0; i < 100; i++)
                simulation.Step(Held(InputButtons.Right), InputFrame.Neutral);
            return simulation;
        }

        private static void StartKnockdown(Simulation simulation)
        {
            simulation.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                InputFrame.Neutral);
            simulation.Step(Held(InputButtons.Right | InputButtons.Light), InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Knockdown, simulation.State.P2.StateId);
        }

        private static bool ContainsEvent(SimulationState state, SimEventType type)
        {
            for (int i = 0; i < state.EventCount; i++)
                if (state.GetEvent(i).Type == type)
                    return true;
            return false;
        }
    }
}
