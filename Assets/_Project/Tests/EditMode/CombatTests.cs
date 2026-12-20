using NUnit.Framework;

namespace FG.Sim.Tests
{
    public class CombatTests
    {
        private static InputFrame Held(InputButtons held) => new InputFrame(held, InputButtons.None, InputButtons.None);
        private static InputFrame Pressed(InputButtons held, InputButtons pressed) => new InputFrame(held, pressed, InputButtons.None);

        private static CharacterDefinition Character(
            GuardType guard = GuardType.Mid,
            int hitstun = 5,
            int blockstun = 5,
            int damage = 100,
            int active = 2,
            bool lowSlot = false,
            bool secondHitIndex = false,
            int hitstop = 0)
        {
            string slot = lowSlot ? "2L" : "5L";
            var box = new CombatBox(200, 650, 1000, 600);
            var hitboxes = secondHitIndex
                ? new[]
                {
                    new MoveHitbox(2, 1 + active, box, 10, guard, 0),
                    new MoveHitbox(2, 1 + active, box, 5, guard, 1)
                }
                : new[] { new MoveHitbox(2, 1 + active, box, 10, guard, 0) };
            var move = new MoveDefinition(0, "test-jab", "Test Jab", slot,
                2, active, 2, damage, hitstun, blockstun,
                hitstop, 0, 0, 0, hitboxes);
            return new CharacterDefinition(
                "test", "Test Fighter", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500),
                new[] { move },
                new[] { new MoveSlot(slot, 0) });
        }

        private static Simulation Ready(GuardType guard = GuardType.Mid, int hitstun = 5, int blockstun = 5,
            int damage = 100, int active = 2, bool lowSlot = false, bool secondHitIndex = false,
            int hitstop = 0)
        {
            var character = Character(guard, hitstun, blockstun, damage, active, lowSlot, secondHitIndex, hitstop);
            var sim = new Simulation(p1Character: character, p2Character: character);
            var approach = Held(InputButtons.Right);
            for (int i = 0; i < 100; i++)
                sim.Step(approach, InputFrame.Neutral);
            Assert.AreEqual(700, sim.State.P2.PositionX.Raw - sim.State.P1.PositionX.Raw);
            return sim;
        }

        [Test]
        public void NormalSlotStartsFromBufferedEdgeAndHitsOnAuthoredStartupFrame()
        {
            var sim = Ready();
            var attack = Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light);
            sim.Step(attack, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Attack, sim.State.P1.StateId);
            Assert.AreEqual(0, sim.State.P1.StateFrame);

            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.IsTrue(sim.State.HasContact);
            Assert.AreEqual(2, sim.State.LastContact.Tick - 100);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
            Assert.AreEqual(900, sim.State.P2.Health);
            Assert.AreEqual(100, sim.State.LastContact.Damage);
            Assert.AreEqual(2, sim.State.LastContact.FrameAdvantage);
            Assert.AreEqual(FighterStateId.Hitstun, sim.State.P2.StateId);
        }

        [Test]
        public void MeasuredHitAdvantageMatchesFirstActionableTicks()
        {
            var sim = Ready();
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(2, sim.State.LastContact.FrameAdvantage);

            for (int i = 0; i < 4; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P1.StateId);
            Assert.AreEqual(FighterStateId.Hitstun, sim.State.P2.StateId);

            sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Hitstun, sim.State.P2.StateId);
            sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P2.StateId);
            Assert.AreEqual(0, sim.State.P2.StunRemaining);
        }

        [Test]
        public void BackGuardBlocksMidWithoutDamageAndRecordsMeasuredAdvantage()
        {
            var sim = Ready(hitstun: 5, blockstun: 6);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                Held(InputButtons.Right));
            sim.Step(Held(InputButtons.Right), Held(InputButtons.Right));

            Assert.AreEqual(ContactType.Block, sim.State.LastContact.Type);
            Assert.AreEqual(0, sim.State.LastContact.Damage);
            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(FighterStateId.Blockstun, sim.State.P2.StateId);
            Assert.AreEqual(3, sim.State.LastContact.FrameAdvantage);

            for (int i = 0; i < 4; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P1.StateId);
            Assert.AreEqual(FighterStateId.Blockstun, sim.State.P2.StateId);
            for (int i = 0; i < 3; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P2.StateId);
        }

        [Test]
        public void LowMoveRequiresDownBackAndStunCannotGuard()
        {
            var sim = Ready(guard: GuardType.Low, lowSlot: true);
            var downAttack = Pressed(InputButtons.Right | InputButtons.Down | InputButtons.Light, InputButtons.Light);
            sim.Step(downAttack, Held(InputButtons.Right | InputButtons.Down));
            sim.Step(Held(InputButtons.Right | InputButtons.Down), Held(InputButtons.Right | InputButtons.Down));
            Assert.AreEqual(ContactType.Block, sim.State.LastContact.Type);

            var stunned = sim.State.P2;
            Assert.AreEqual(FighterStateId.Blockstun, stunned.StateId);
            Assert.AreEqual(1000, stunned.Health);
        }

        [Test]
        public void HighMoveCannotBeCrouchBlocked()
        {
            var sim = Ready(guard: GuardType.High);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                Held(InputButtons.Right | InputButtons.Down));
            sim.Step(Held(InputButtons.Right), Held(InputButtons.Right | InputButtons.Down));
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
            Assert.AreEqual(900, sim.State.P2.Health);
        }

        [Test]
        public void ActiveWindowDoesNotApplySameHitIndexTwice()
        {
            var sim = Ready(active: 3);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(900, sim.State.P2.Health);
            Assert.AreEqual(1u, sim.State.P1.HitboxMask);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(900, sim.State.P2.Health);
        }

        [Test]
        public void HitstunCannotBlockASeparateHitIndex()
        {
            var sim = Ready(active: 3, secondHitIndex: true);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(900, sim.State.P2.Health);

            sim.Step(Held(InputButtons.Right), Held(InputButtons.Right));

            Assert.AreEqual(800, sim.State.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, sim.State.P2.StateId);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
        }
        [Test]
        public void IntegerBoxEdgesAreStrictAndMirrored()
        {
            var box = new CombatBox(0, 0, 100, 100);
            Assert.IsFalse(box.Overlaps(Fix.Zero, Fix.Zero, Facing.Right,
                box, Fix.FromRaw(100), Fix.Zero, Facing.Right));
            Assert.IsTrue(box.Overlaps(Fix.Zero, Fix.Zero, Facing.Right,
                new CombatBox(-50, 0, 100, 100), Fix.FromRaw(100), Fix.Zero, Facing.Left));
        }

        [Test]
        public void CharacterDefinitionParticipatesInDeterministicChecksum()
        {
            var standard = Character();
            var changed = Character(damage: 101);
            var first = new Simulation(p1Character: standard, p2Character: standard);
            var second = new Simulation(p1Character: changed, p2Character: standard);
            Assert.AreNotEqual(first.GetChecksum(), second.GetChecksum());
        }

        [Test]
        public void SimultaneousEqualPriorityAttacksClashWithoutDamage()
        {
            var character = Character();
            var sim = new Simulation(p1Character: character, p2Character: character);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), Held(InputButtons.Left));

            var p1Attack = Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light);
            var p2Attack = Pressed(InputButtons.Left | InputButtons.Light, InputButtons.Light);
            sim.Step(p1Attack, p2Attack);
            sim.Step(Held(InputButtons.Right), Held(InputButtons.Left));

            Assert.AreEqual(1000, sim.State.P1.Health);
            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P1.StateId);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P2.StateId);
            Assert.AreEqual(ContactType.Clash, sim.State.LastContact.Type);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.Clash));
        }

        [Test]
        public void HigherPriorityAttackWinsAClash()
        {
            MoveDefinition low = MakeMove(0, "low-priority", "5L",
                new MoveInputBinding(InputButtons.Light), hitPriority: 5);
            MoveDefinition high = MakeMove(0, "high-priority", "5L",
                new MoveInputBinding(InputButtons.Light), hitPriority: 20);
            var sim = new Simulation(
                p1Character: MakeCharacter(new[] { low }, new[] { new MoveSlot("5L", 0) }),
                p2Character: MakeCharacter(new[] { high }, new[] { new MoveSlot("5L", 0) }));
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), Held(InputButtons.Left));

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                Pressed(InputButtons.Left | InputButtons.Light, InputButtons.Light));
            sim.Step(Held(InputButtons.Right), Held(InputButtons.Left));

            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(900, sim.State.P1.Health);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
            Assert.AreEqual(PlayerId.P2, sim.State.LastContact.Attacker);
        }

        [Test]
        public void MotionParserDistinguishesQuarterCircleFromDragonPunchAndUsesRecordedFacing()
        {
            var qcf = new InputHistory();
            qcf.Record(1, DirectionFrame(NumpadDirection.Forward, Facing.Right), Facing.Right);
            qcf.Record(2, DirectionFrame(NumpadDirection.Down, Facing.Right), Facing.Right);
            qcf.Record(3, DirectionFrame(NumpadDirection.DownForward, Facing.Right), Facing.Right);
            qcf.Record(4, DirectionFrame(NumpadDirection.Forward, Facing.Left), Facing.Left);

            Assert.IsTrue(MotionParser.TryMatch(MotionCommand.QuarterCircleForward, qcf, 4, 20, 1, out _));
            Assert.IsFalse(MotionParser.TryMatch(MotionCommand.DragonPunch, qcf, 4, 20, 1, out _));

            var dp = new InputHistory();
            dp.Record(1, DirectionFrame(NumpadDirection.Forward, Facing.Right), Facing.Right);
            dp.Record(2, DirectionFrame(NumpadDirection.Down, Facing.Right), Facing.Right);
            dp.Record(3, DirectionFrame(NumpadDirection.DownForward, Facing.Right), Facing.Right);
            Assert.IsTrue(MotionParser.TryMatch(MotionCommand.DragonPunch, dp, 3, 20, 0, out _));
            Assert.IsFalse(MotionParser.TryMatch(MotionCommand.QuarterCircleForward, dp, 3, 20, 0, out _));
        }

        [Test]
        public void DoubleTapRequiresARealNeutralGap()
        {
            var history = new InputHistory();
            history.Record(1, DirectionFrame(NumpadDirection.Forward, Facing.Right), Facing.Right);
            history.Record(2, DirectionFrame(NumpadDirection.Forward, Facing.Right), Facing.Right);
            Assert.IsFalse(MotionParser.TryMatch(MotionCommand.DoubleTapForward, history, 2, 10, 0, out _));

            history.Record(3, InputFrame.Neutral, Facing.Right);
            history.Record(4, DirectionFrame(NumpadDirection.Forward, Facing.Right), Facing.Right);
            Assert.IsTrue(MotionParser.TryMatch(MotionCommand.DoubleTapForward, history, 4, 10, 0, out _));
        }

        [Test]
        public void AirAttackKeepsItsAirborneMotion()
        {
            MoveDefinition move = MakeMove(0, "air-jab", "j.L",
                new MoveInputBinding(InputButtons.Light));
            CharacterDefinition character = MakeCharacter(new[] { move }, new[] { new MoveSlot("j.L", 0) });
            var sim = new Simulation(p1Character: character, p2Character: character);
            sim.Step(Pressed(InputButtons.Up, InputButtons.Up), InputFrame.Neutral);
            for (int i = 0; i < 12 && !sim.State.P1.IsAirborne; i++)
                sim.Step(Held(InputButtons.Up), InputFrame.Neutral);
            Assert.IsTrue(sim.State.P1.IsAirborne);

            sim.Step(Pressed(InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Attack, sim.State.P1.StateId);
            Assert.IsTrue(sim.State.P1.IsAirborne);
            Assert.Greater(sim.State.P1.PositionY.Raw, 0);

            sim.Step(Held(InputButtons.Light), InputFrame.Neutral);
            Assert.IsTrue(sim.State.P1.IsAirborne);
            Assert.Greater(sim.State.P1.PositionY.Raw, 0);
        }

        [Test]
        public void HitstopFreezesMoveFramesAndInputBufferClock()
        {
            var sim = Ready(hitstop: 2);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(2, sim.State.P1.HitstopRemaining);
            int frame = sim.State.P1.StateFrame;
            long bufferClock = sim.GetInputBufferClock(PlayerId.P1);

            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(frame, sim.State.P1.StateFrame);
            Assert.AreEqual(1, sim.State.P1.HitstopRemaining);
            Assert.AreEqual(bufferClock, sim.GetInputBufferClock(PlayerId.P1));
        }

        [Test]
        public void SpecialMoveRequiresItsMotionAndConsumesChordedButtons()
        {
            MoveDefinition move = MakeMove(0, "qcf-heavy", "236H",
                new MoveInputBinding(InputButtons.Heavy, MotionCommand.QuarterCircleForward),
                MoveType.Special);
            CharacterDefinition character = MakeCharacter(new[] { move }, new[] { new MoveSlot("236H", 0) });
            var sim = new Simulation(p1Character: character);
            sim.Step(DirectionFrame(NumpadDirection.Down, Facing.Right), InputFrame.Neutral);
            sim.Step(DirectionFrame(NumpadDirection.DownForward, Facing.Right), InputFrame.Neutral);
            sim.Step(DirectionFrame(NumpadDirection.Forward, Facing.Right), InputFrame.Neutral);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Heavy, InputButtons.Heavy), InputFrame.Neutral);

            Assert.AreEqual(FighterStateId.Attack, sim.State.P1.StateId);
            Assert.AreEqual(0, sim.State.P1.ActiveMoveId);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.MoveStarted));
        }

        [Test]
        public void SimultaneousNormalInputsKeepHeavyMediumLightPriority()
        {
            MoveDefinition light = MakeMove(0, "light", "5L",
                new MoveInputBinding(InputButtons.Light));
            MoveDefinition heavy = MakeMove(1, "heavy", "5H",
                new MoveInputBinding(InputButtons.Heavy));
            CharacterDefinition character = MakeCharacter(
                new[] { light, heavy },
                new[] { new MoveSlot("5L", 0), new MoveSlot("5H", 1) });
            var sim = new Simulation(p1Character: character);
            sim.Step(Pressed(InputButtons.Light | InputButtons.Heavy,
                InputButtons.Light | InputButtons.Heavy), InputFrame.Neutral);

            Assert.AreEqual(1, sim.State.P1.ActiveMoveId);
        }

        [Test]
        public void HitCancelStartsOnlyTheConfiguredTargetMove()
        {
            var cancel = new CancelRule(2, 2, CancelCondition.Hit, new[] { "5H" });
            MoveDefinition light = MakeMove(0, "light", "5L",
                new MoveInputBinding(InputButtons.Light), cancels: new[] { cancel });
            MoveDefinition heavy = MakeMove(1, "heavy", "5H",
                new MoveInputBinding(InputButtons.Heavy));
            CharacterDefinition character = MakeCharacter(
                new[] { light, heavy },
                new[] { new MoveSlot("5L", 0), new MoveSlot("5H", 1) });
            var sim = new Simulation(p1Character: character);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);

            sim.Step(Pressed(InputButtons.Heavy, InputButtons.Heavy), InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Attack, sim.State.P1.StateId);
            Assert.AreEqual(1, sim.State.P1.ActiveMoveId);
        }

        [Test]
        public void ThrowTechUsesTheConfiguredRecentChordWindow()
        {
            var throwMove = MakeMove(0, "throw", "throw",
                new MoveInputBinding(InputButtons.Light | InputButtons.Medium),
                MoveType.Throw);
            CharacterDefinition thrower = MakeCharacter(
                new[] { throwMove }, new[] { new MoveSlot("throw", 0) });
            var sim = new Simulation(p1Character: thrower);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light | InputButtons.Medium,
                InputButtons.Light | InputButtons.Medium), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right | InputButtons.Light | InputButtons.Medium),
                Pressed(InputButtons.Left | InputButtons.Light | InputButtons.Medium,
                    InputButtons.Light | InputButtons.Medium));

            Assert.AreEqual(ContactType.ThrowTech, sim.State.LastContact.Type);
            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(FighterStateId.Idle, sim.State.P1.StateId);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.ThrowTech));
        }

        [Test]
        public void SimultaneousStrikeInterruptsAThrow()
        {
            MoveDefinition throwMove = MakeMove(0, "throw", "throw",
                new MoveInputBinding(InputButtons.Light | InputButtons.Medium), MoveType.Throw);
            MoveDefinition jab = MakeMove(0, "jab", "5L",
                new MoveInputBinding(InputButtons.Light));
            var sim = new Simulation(
                p1Character: MakeCharacter(new[] { throwMove }, new[] { new MoveSlot("throw", 0) }),
                p2Character: MakeCharacter(new[] { jab }, new[] { new MoveSlot("5L", 0) }));
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), Held(InputButtons.Left));

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light | InputButtons.Medium,
                    InputButtons.Light | InputButtons.Medium),
                Pressed(InputButtons.Left | InputButtons.Light, InputButtons.Light));
            sim.Step(Held(InputButtons.Right | InputButtons.Light | InputButtons.Medium),
                Held(InputButtons.Left | InputButtons.Light));

            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(900, sim.State.P1.Health);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
            Assert.AreEqual(PlayerId.P2, sim.State.LastContact.Attacker);
        }

        [Test]
        public void InvulnerabilityWindowRejectsAStrike()
        {
            MoveDefinition jab = MakeMove(0, "jab", "5L",
                new MoveInputBinding(InputButtons.Light));
            CharacterDefinition attacker = MakeCharacter(new[] { jab }, new[] { new MoveSlot("5L", 0) });
            var invulnerable = new InvulnerabilityWindow(1, 3, InvulnerabilityMask.Full);
            MoveDefinition reversal = MakeMove(0, "reversal", "5H",
                new MoveInputBinding(InputButtons.Heavy), invulnerability: new[] { invulnerable },
                box: new CombatBox(50000, 50000, 100, 100));
            CharacterDefinition defender = MakeCharacter(new[] { reversal }, new[] { new MoveSlot("5H", 0) });
            var sim = new Simulation(p1Character: attacker, p2Character: defender);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light),
                Pressed(InputButtons.Heavy, InputButtons.Heavy));
            sim.Step(Held(InputButtons.Right), Held(InputButtons.Heavy));

            Assert.AreEqual(1000, sim.State.P2.Health);
            Assert.AreEqual(ContactType.None, sim.State.LastContact.Type);
        }

        [Test]
        public void ProjectileSpawnsHitsAndEmitsDeterministicEvents()
        {
            var projectile = new ProjectileDefinition(1, 0, 650, 100, 10);
            MoveDefinition fireball = MakeMove(0, "fireball", "236L",
                new MoveInputBinding(InputButtons.Light), MoveType.Projectile, projectile);
            CharacterDefinition character = MakeCharacter(
                new[] { fireball }, new[] { new MoveSlot("236L", 0) });
            var sim = new Simulation(p1Character: character);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            sim.Step(Pressed(InputButtons.Light, InputButtons.Light), InputFrame.Neutral);

            Assert.AreEqual(900, sim.State.P2.Health);
            Assert.AreEqual(ContactType.ProjectileHit, sim.State.LastContact.Type);
            Assert.AreEqual(0, sim.State.ProjectileCount);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.ProjectileSpawned));
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.ProjectileHit));

            var mirrored = new Simulation(p2Character: character);
            for (int i = 0; i < 100; i++)
                mirrored.Step(InputFrame.Neutral, Held(InputButtons.Left));
            mirrored.Step(InputFrame.Neutral,
                Pressed(InputButtons.Left | InputButtons.Light, InputButtons.Light));
            Assert.AreEqual(900, mirrored.State.P1.Health);
            Assert.AreEqual(PlayerId.P2, mirrored.State.LastContact.Attacker);
        }

        [Test]
        public void ProjectileWithOneTickLifetimeExpiresWithoutUnderflow()
        {
            var projectile = new ProjectileDefinition(1, -5000, 650, 100, 1);
            MoveDefinition fireball = MakeMove(0, "fireball", "236L",
                new MoveInputBinding(InputButtons.Light), MoveType.Projectile, projectile);
            CharacterDefinition character = MakeCharacter(
                new[] { fireball }, new[] { new MoveSlot("236L", 0) });
            var sim = new Simulation(p1Character: character);
            sim.Step(Pressed(InputButtons.Light, InputButtons.Light), InputFrame.Neutral);

            Assert.AreEqual(0, sim.State.ProjectileCount);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.ProjectileExpired));
        }

        private static MoveDefinition MakeMove(int id, string key, string slot, MoveInputBinding input,
            MoveType type = MoveType.Strike, ProjectileDefinition? projectile = null,
            InvulnerabilityWindow[] invulnerability = null, CancelRule[] cancels = null, int hitstop = 0,
            CombatBox? box = null, int hitPriority = 10)
        {
            var hitbox = new MoveHitbox(2, 3, box ?? new CombatBox(200, 650, 1000, 600),
                hitPriority, GuardType.Mid, 0);
            return new MoveDefinition(id, key, key, slot, 2, 2, 2, 100, 5, 5,
                hitstop, 0, 100, 100, new[] { hitbox }, type, input, 8, cancels, invulnerability, projectile);
        }

        private static CharacterDefinition MakeCharacter(MoveDefinition[] moves, MoveSlot[] slots) =>
            new CharacterDefinition("custom", "Custom", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500), moves, slots);

        private static InputFrame DirectionFrame(NumpadDirection direction, Facing facing)
        {
            int value = (int)direction;
            int relativeX = ((value - 1) % 3) - 1;
            int relativeY = ((value - 1) / 3) - 1;
            int worldX = relativeX * (int)facing;
            InputButtons held = InputButtons.None;
            if (worldX < 0) held |= InputButtons.Left;
            if (worldX > 0) held |= InputButtons.Right;
            if (relativeY < 0) held |= InputButtons.Down;
            if (relativeY > 0) held |= InputButtons.Up;
            return Held(held);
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
