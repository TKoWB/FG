using NUnit.Framework;

namespace FG.Sim.Tests
{
    public class ComboTests
    {
        private static InputFrame Held(InputButtons buttons) =>
            new InputFrame(buttons, InputButtons.None, InputButtons.None);

        private static InputFrame Pressed(InputButtons held, InputButtons pressed) =>
            new InputFrame(held, pressed, InputButtons.None);

        [Test]
        public void CancelComboUsesExactDamageScalingAndPublishesComboMetrics()
        {
            CharacterDefinition character = MakeCharacter(comboRoutes: true);
            Simulation sim = Ready(character);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(1, sim.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(100, sim.State.LastContact.Damage);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right | InputButtons.Medium), InputFrame.Neutral);
            Assert.AreEqual(2, sim.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(100, sim.State.LastContact.Damage);
            Assert.AreEqual(1000, sim.State.LastContact.DamageScalePermille);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Heavy, InputButtons.Heavy), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right | InputButtons.Heavy), InputFrame.Neutral);

            Assert.AreEqual(3, sim.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(290, sim.State.P2.CombatData.ComboDamage);
            Assert.AreEqual(710, sim.State.P2.Health);
            Assert.AreEqual(90, sim.State.LastContact.Damage);
            Assert.AreEqual(900, sim.State.LastContact.DamageScalePermille);
            Assert.IsTrue(ContainsComboHitEvent(sim.State, 3, 290, 900));
        }

        [Test]
        public void ProjectileContactUsesTheSameComboScalingAsDirectHits()
        {
            var box = new CombatBox(200, 0, 1200, 1450);
            var jab = new MoveDefinition(0, "jab", "Jab", "5L",
                2, 2, 8, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 3, box, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Light),
                cancelRules: new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "236L" }) });
            var projectileBox = new CombatBox(0, 0, 1200, 1450);
            var projectile = new MoveDefinition(1, "projectile", "Projectile", "236L",
                1, 1, 8, 100, 30, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(1, 1, projectileBox, 10, GuardType.Mid, 0) },
                MoveType.Projectile, new MoveInputBinding(InputButtons.Medium),
                projectile: new ProjectileDefinition(1, 200, 650, 100, 30));
            CharacterDefinition character = new CharacterDefinition("projectile-combo", "Projectile Combo", "Tests",
                1, 1000, FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500),
                new[] { jab, projectile },
                new[] { new MoveSlot("5L", 0), new MoveSlot("236L", 1) });
            Simulation sim = Ready(character);
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            Assert.AreEqual(0, sim.State.P1.ActiveMoveId);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium), InputFrame.Neutral);

            Assert.AreEqual(ContactType.ProjectileHit, sim.State.LastContact.Type);
            Assert.AreEqual(2, sim.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(200, sim.State.P2.CombatData.ComboDamage);
            Assert.AreEqual(100, sim.State.LastContact.Damage);
            Assert.AreEqual(1000, sim.State.LastContact.DamageScalePermille);
        }

        [Test]
        public void SoftKnockdownCanQuickRiseButHardKnockdownCannot()
        {
            Simulation soft = Ready(MakeCharacter(knockdown: KnockdownType.Soft));
            StartHit(soft);
            Assert.AreEqual(FighterStateId.Knockdown, soft.State.P2.StateId);
            Assert.AreEqual(30, soft.State.P2.StunRemaining);
            Assert.IsTrue(soft.State.P2.CombatData.QuickRiseAvailable);

            soft.Step(InputFrame.Neutral, Pressed(InputButtons.Up, InputButtons.Up));
            Assert.AreEqual(FighterStateId.Knockdown, soft.State.P2.StateId);
            Assert.AreEqual(12, soft.State.P2.StunRemaining);
            Assert.IsFalse(soft.State.P2.CombatData.QuickRiseAvailable);
            Assert.IsTrue(ContainsEvent(soft.State, SimEventType.QuickRise));

            Simulation hard = Ready(MakeCharacter(knockdown: KnockdownType.Hard));
            StartHit(hard);
            hard.Step(InputFrame.Neutral, Pressed(InputButtons.Up, InputButtons.Up));
            Assert.AreEqual(FighterStateId.Knockdown, hard.State.P2.StateId);
            Assert.AreEqual(44, hard.State.P2.StunRemaining);
            Assert.IsFalse(hard.State.P2.CombatData.QuickRiseAvailable);
            Assert.IsFalse(ContainsEvent(hard.State, SimEventType.QuickRise));
        }

        [Test]
        public void BufferedAttackStartsOnlyAsAuthoredReversalDuringWakeup()
        {
            CharacterDefinition character = MakeCharacter(knockdown: KnockdownType.Hard, reversal: true);
            Simulation sim = Ready(character);
            StartHit(sim);

            for (int i = 0; i < 41; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(4, sim.State.P2.StunRemaining);

            sim.Step(InputFrame.Neutral, Pressed(InputButtons.Heavy, InputButtons.Heavy));
            Assert.AreEqual(FighterStateId.Knockdown, sim.State.P2.StateId);
            Assert.AreEqual(3, sim.State.P2.StunRemaining);

            for (int i = 0; i < 3; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Wakeup, sim.State.P2.StateId);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.WakeupStarted));

            sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Attack, sim.State.P2.StateId);
            Assert.IsTrue(character.TryGetMove(sim.State.P2.ActiveMoveId, out MoveDefinition move));
            Assert.IsTrue(move.IsReversal);
            Assert.IsTrue(ContainsEvent(sim.State, SimEventType.ReversalStarted));
        }

        [Test]
        public void JuggleBudgetRaisesGravityAndForcesKnockdownOnLanding()
        {
            ComboRules rules = new ComboRules(
                new[] { 1000, 1000, 900, 800, 700, 600, 500, 400, 300, 200 },
                juggleBudget: 2);
            var launchBox = new CombatBox(200, 0, 1200, 3000);
            var launcher = new MoveDefinition(0, "launcher", "Launcher", "5L",
                2, 2, 8, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 3, launchBox, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Light),
                cancelRules: new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "5M" }) },
                launchVelocityYRaw: 240);
            var followup = new MoveDefinition(1, "followup", "Follow-up", "5M",
                2, 2, 8, 100, 60, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 3, launchBox, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Medium),
                cancelRules: new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "5M" }) },
                juggleCost: 1);
            CharacterDefinition character = new CharacterDefinition("juggle-test", "Juggle Test", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500),
                new[] { launcher, followup },
                new[] { new MoveSlot("5L", 0), new MoveSlot("5M", 1) },
                rules);
            Simulation sim = Ready(character);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.IsTrue(sim.State.P2.IsAirborne);
            Assert.AreEqual(2, sim.State.P2.CombatData.JuggleBudgetRemaining);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right | InputButtons.Medium), InputFrame.Neutral);
            Assert.AreEqual(1, sim.State.P2.CombatData.JuggleBudgetRemaining);
            Assert.AreEqual(1050, sim.State.P2.CombatData.GravityScalePermille);

            sim.Step(Pressed(InputButtons.Right | InputButtons.Medium, InputButtons.Medium), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right | InputButtons.Medium), InputFrame.Neutral);
            Assert.AreEqual(0, sim.State.P2.CombatData.JuggleBudgetRemaining);
            Assert.AreEqual(KnockdownType.Soft, sim.State.P2.CombatData.PendingKnockdown);
            Assert.AreEqual(1100, sim.State.P2.CombatData.GravityScalePermille);

            for (int i = 0; i < 100 && sim.State.P2.StateId != FighterStateId.Knockdown; i++)
                sim.Step(InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(FighterStateId.Knockdown, sim.State.P2.StateId);
            Assert.AreEqual(KnockdownType.None, sim.State.P2.CombatData.PendingKnockdown);
            Assert.IsTrue(sim.State.P2.CombatData.QuickRiseAvailable);
        }

        [Test]
        public void LongComboStopsAtTheDeterministicHitCap()
        {
            var box = new CombatBox(200, 0, 1200, 1300);
            var repeat = new MoveDefinition(0, "repeat", "Repeat", "5L",
                2, 2, 8, 10, 600, 8, 0, 0, 0, 0,
                new[] { new MoveHitbox(2, 3, box, 10, GuardType.Mid, 0) },
                input: new MoveInputBinding(InputButtons.Light),
                cancelRules: new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "5L" }) });
            CharacterDefinition character = new CharacterDefinition("cap-test", "Cap Test", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500),
                new[] { repeat }, new[] { new MoveSlot("5L", 0) });
            Simulation sim = Ready(character);
            StartHit(sim);

            for (int hit = 1; hit < ComboRules.MaxComboHits; hit++)
            {
                sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            }

            Assert.AreEqual(ComboRules.MaxComboHits, sim.State.P2.CombatData.ComboHitCount);
            Assert.AreEqual(FighterStateId.Knockdown, sim.State.P2.StateId);
            Assert.IsFalse(sim.State.P2.CombatData.ComboActive);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
        }

        [Test]
        public void ComboRuleChangesParticipateInSimulationChecksum()
        {
            CharacterDefinition standard = MakeCharacter();
            CharacterDefinition changed = MakeCharacter(rules: new ComboRules(
                new[] { 1000, 1000, 900, 800, 700, 600, 500, 400, 300, 300 },
                damageFloorPermille: 300));
            var first = new Simulation(p1Character: standard, p2Character: standard);
            var second = new Simulation(p1Character: changed, p2Character: standard);

            Assert.AreNotEqual(first.GetChecksum(), second.GetChecksum());
        }

        private static CharacterDefinition MakeCharacter(bool comboRoutes = false,
            KnockdownType knockdown = KnockdownType.None, bool reversal = false, ComboRules? rules = null)
        {
            var box = new CombatBox(200, 0, 1200, 1300);
            MoveDefinition[] moves;
            MoveSlot[] slots;
            if (comboRoutes)
            {
                var jabCancel = new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "5M" }) };
                var mediumCancel = new[] { new CancelRule(2, 3, CancelCondition.Hit, new[] { "5H" }) };
                moves = new[]
                {
                    MakeMove(0, "jab", "5L", InputButtons.Light, box, cancels: jabCancel),
                    MakeMove(1, "medium", "5M", InputButtons.Medium, box, cancels: mediumCancel),
                    MakeMove(2, "heavy", "5H", InputButtons.Heavy, box)
                };
                slots = new[] { new MoveSlot("5L", 0), new MoveSlot("5M", 1), new MoveSlot("5H", 2) };
            }
            else
            {
                var hit = new System.Collections.Generic.List<MoveDefinition>
                {
                    MakeMove(0, "jab", "5L", InputButtons.Light, box, knockdown: knockdown)
                };
                var moveSlots = new System.Collections.Generic.List<MoveSlot> { new MoveSlot("5L", 0) };
                if (reversal)
                {
                    hit.Add(MakeMove(1, "reversal", "623H", InputButtons.Heavy, box,
                        type: MoveType.Special, isReversal: true));
                    moveSlots.Add(new MoveSlot("623H", 1));
                }
                moves = hit.ToArray();
                slots = moveSlots.ToArray();
            }

            return new CharacterDefinition("combo-test", "Combo Test", "Tests", 1, 1000,
                FighterMovementSettings.Default, MobilitySettings.Default,
                new CombatBox(-350, 0, 700, 1500),
                new[] { new CombatBox(-220, 0, 440, 1450) },
                new[] { new CombatBox(200, 0, 700, 1200) },
                new CombatBox(-900, 0, 1800, 1500), moves, slots, rules);
        }

        private static MoveDefinition MakeMove(int id, string key, string slot, InputButtons button,
            CombatBox box, CancelRule[] cancels = null, KnockdownType knockdown = KnockdownType.None,
            MoveType type = MoveType.Strike, bool isReversal = false)
        {
            return new MoveDefinition(id, key, key, slot, 2, 2, 8, 100, 60, 8,
                0, 0, 0, 0, new[] { new MoveHitbox(2, 3, box, 10, GuardType.Mid, 0) },
                type, new MoveInputBinding(button), cancelRules: cancels,
                knockdown: knockdown, isReversal: isReversal);
        }

        private static Simulation Ready(CharacterDefinition character)
        {
            var sim = new Simulation(p1Character: character, p2Character: character);
            for (int i = 0; i < 100; i++)
                sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(700, sim.State.P2.PositionX.Raw - sim.State.P1.PositionX.Raw);
            return sim;
        }

        private static void StartHit(Simulation sim)
        {
            sim.Step(Pressed(InputButtons.Right | InputButtons.Light, InputButtons.Light), InputFrame.Neutral);
            sim.Step(Held(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(ContactType.Hit, sim.State.LastContact.Type);
        }

        private static bool ContainsEvent(SimulationState state, SimEventType type)
        {
            for (int i = 0; i < state.EventCount; i++)
                if (state.GetEvent(i).Type == type)
                    return true;
            return false;
        }

        private static bool ContainsComboHitEvent(SimulationState state, int hits, int damage, int scale)
        {
            for (int i = 0; i < state.EventCount; i++)
            {
                SimEvent simEvent = state.GetEvent(i);
                if (simEvent.Type == SimEventType.HitLanded &&
                    simEvent.ComboHitCount == hits && simEvent.ComboDamage == damage &&
                    simEvent.DamageScalePermille == scale)
                    return true;
            }
            return false;
        }
    }
}
