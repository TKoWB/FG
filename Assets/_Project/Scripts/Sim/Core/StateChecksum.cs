
using System;

namespace FG.Sim
{
    internal static class StateChecksum
    {
        private const ulong OffsetBasis =
            14695981039346656037UL;

        private const ulong Prime =
            1099511628211UL;

        private const ulong ChecksumVersion = 10UL;

        // =========================================
        // 1. COMPUTE
        // =========================================

        
        public static ulong Compute(
            SimulationState state,
            InputHistory p1History,
            InputHistory p2History,
            InputBuffer p1Buffer,
            InputBuffer p2Buffer,
            FighterMovementSettings p1Movement,
            FighterMovementSettings p2Movement, MobilitySettings p1Air, MobilitySettings p2Air,
            DashTap p1Tap, DashTap p2Tap, CharacterDefinition p1Character, CharacterDefinition p2Character,
            bool p1InfiniteHealth, bool p2InfiniteHealth,
            bool p1FullInvulnerability, bool p2FullInvulnerability)
        {
            ulong hash = OffsetBasis;

            Add(ref hash, ChecksumVersion);

            Add(ref hash, (ulong)state.Tick);
            AddCombatContact(ref hash, state.LastContact);
            Add(ref hash, (ulong)state.ProjectileCount);
            for (int i = 0; i < state.ProjectileCount; i++)
                AddProjectile(ref hash, state.GetProjectile(i));
            Add(ref hash, (ulong)state.EventCount);
            for (int i = 0; i < state.EventCount; i++)
                AddEvent(ref hash, state.GetEvent(i));

            // =====================================
            // PLAYER 1
            // =====================================

            Add(ref hash, (ulong)PlayerId.P1);

            AddFighter(
                ref hash,
                state.P1
            );

            AddMovementSettings(
                ref hash,
                p1Movement
            );

            AddFrame(
                ref hash,
                state.P1Input
            );

            AddHistory(
                ref hash,
                p1History
            );

            AddBuffer(
                ref hash,
                p1Buffer
            );

            // =====================================
            // PLAYER 2
            // =====================================

            Add(ref hash, (ulong)PlayerId.P2);

            AddFighter(
                ref hash,
                state.P2
            );

            AddMovementSettings(
                ref hash,
                p2Movement
            );

            AddFrame(
                ref hash,
                state.P2Input
            );

            AddHistory(
                ref hash,
                p2History
            );

            AddBuffer(
                ref hash,
                p2Buffer
            );

            AddMobility(ref hash, p1Air, p1Tap);
            AddMobility(ref hash, p2Air, p2Tap);
            Add(ref hash, p1Character.DefinitionHash);
            Add(ref hash, p2Character.DefinitionHash);
            Add(ref hash, p1InfiniteHealth ? 1UL : 0UL);
            Add(ref hash, p2InfiniteHealth ? 1UL : 0UL);
            Add(ref hash, p1FullInvulnerability ? 1UL : 0UL);
            Add(ref hash, p2FullInvulnerability ? 1UL : 0UL);
            return hash;
        }


        // =========================================
        // 2. ADD INTEGER
        // =========================================

        private static void Add(
            ref ulong hash,
            ulong value)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    hash ^= value & 0xFFUL;

                    hash *= Prime;

                    value >>= 8;
                }
            }
        }

        // =========================================
        // 3. ADD FIXED-POINT
        // =========================================

        private static void AddMobility(ref ulong hash, MobilitySettings air, DashTap tap)
        {
            Add(ref hash, (ulong)air.PreJumpTicks);
            Add(ref hash, (ulong)air.LandingTicks);
            Add(ref hash, (ulong)air.TapWindow);
            Add(ref hash, (ulong)air.DashTicks);
            Add(ref hash, (ulong)air.BackDashTicks);
            Add(ref hash, (ulong)air.AirDashTicks);
            Add(ref hash, (ulong)air.MaxAirDashes);
            AddFix(ref hash, air.JumpSpeed);
            AddFix(ref hash, air.AirSpeed);
            AddFix(ref hash, air.Gravity);
            AddFix(ref hash, air.DashSpeed);
            AddFix(ref hash, air.BackDashSpeed);
            AddFix(ref hash, air.AirDashSpeed);
            Add(ref hash, (ulong)tap.Tick);
            Add(ref hash, (ulong)(tap.Axis + 1));
            AddFacing(ref hash, tap.Facing);
        }

        private static void AddFix(
            ref ulong hash,
            Fix value)
        {
            // Giữ nguyên biểu diễn 32-bit,
            // kể cả khi Raw là số âm.
            Add(
                ref hash,
                unchecked((uint)value.Raw)
            );
        }

        // =========================================
        // 4. ADD FACING
        // =========================================

        private static void AddFacing(
            ref ulong hash,
            Facing facing)
        {
            Add(
                ref hash,
                (ulong)((int)facing + 1)
            );
        }

        // =========================================
        // 5. ADD FIGHTER STATE
        // =========================================

        private static void AddFighter(
            ref ulong hash,
            FighterState fighter)
        {
            AddFix(
                ref hash,
                fighter.PositionX
            );

            AddFix(
                ref hash,
                fighter.PositionY
            );

            AddFix(
                ref hash,
                fighter.VelocityX
            );

            AddFix(
                ref hash,
                fighter.VelocityY
            );

            AddFacing(
                ref hash,
                fighter.Facing
            );

            Add(
                ref hash,
                (ulong)fighter.StateId
            );

            Add(
                ref hash,
                (ulong)fighter.StateFrame
            );
            Add(ref hash, (ulong)(fighter.JumpAxis + 1));
            Add(ref hash, (ulong)fighter.AirDashesUsed);
            Add(ref hash, (ulong)fighter.Health);
            Add(ref hash, (ulong)fighter.StunRemaining);
            Add(ref hash, (ulong)(fighter.ActiveMoveId + 1));
            Add(ref hash, fighter.HitboxMask);
            Add(ref hash, fighter.IsAirborne ? 1UL : 0UL);
            Add(ref hash, fighter.ProjectileSpawned ? 1UL : 0UL);
            Add(ref hash, (ulong)fighter.HitstopRemaining);
            Add(ref hash, (ulong)fighter.ActiveMoveStartTick);
            Add(ref hash, (ulong)fighter.MoveOutcome);
            FighterCombatData combat = fighter.CombatData;
            Add(ref hash, combat.ComboActive ? 1UL : 0UL);
            Add(ref hash, (ulong)combat.ComboOwner);
            Add(ref hash, (ulong)combat.ComboHitCount);
            Add(ref hash, (ulong)combat.ComboDamage);
            Add(ref hash, (ulong)combat.JuggleBudgetRemaining);
            Add(ref hash, (ulong)combat.GravityScalePermille);
            Add(ref hash, (ulong)combat.Knockdown);
            Add(ref hash, (ulong)combat.PendingKnockdown);
            Add(ref hash, (ulong)combat.PendingKnockdownTicks);
            Add(ref hash, combat.QuickRiseAvailable ? 1UL : 0UL);
            Add(ref hash, (ulong)combat.OtgHitsTaken);
        }

        private static void AddProjectile(ref ulong hash, ProjectileState projectile)
        {
            Add(ref hash, (ulong)projectile.Owner);
            Add(ref hash, (ulong)projectile.MoveId);
            Add(ref hash, (ulong)projectile.HitIndex);
            AddFix(ref hash, projectile.PositionX);
            AddFix(ref hash, projectile.PositionY);
            AddFix(ref hash, projectile.VelocityX);
            Add(ref hash, (ulong)projectile.RemainingTicks);
        }

        private static void AddEvent(ref ulong hash, SimEvent simEvent)
        {
            Add(ref hash, (ulong)simEvent.Tick);
            Add(ref hash, (ulong)simEvent.Type);
            Add(ref hash, (ulong)simEvent.Source);
            Add(ref hash, (ulong)simEvent.Target);
            Add(ref hash, (ulong)simEvent.MoveId);
            Add(ref hash, (ulong)simEvent.Damage);
            Add(ref hash, unchecked((uint)simEvent.HitIndex));
            Add(ref hash, (ulong)simEvent.ComboHitCount);
            Add(ref hash, (ulong)simEvent.ComboDamage);
            Add(ref hash, (ulong)simEvent.DamageScalePermille);
        }

        private static void AddCombatContact(ref ulong hash, CombatContact contact)
        {
            Add(ref hash, (ulong)contact.Tick);
            Add(ref hash, (ulong)contact.Attacker);
            Add(ref hash, (ulong)(contact.MoveId + 1));
            Add(ref hash, (ulong)contact.Type);
            Add(ref hash, (ulong)contact.Damage);
            Add(ref hash, unchecked((uint)contact.FrameAdvantage));
            Add(ref hash, (ulong)contact.ComboHitCount);
            Add(ref hash, (ulong)contact.ComboDamage);
            Add(ref hash, (ulong)contact.DamageScalePermille);
        }

                private static void AddMovementSettings(
            ref ulong hash,
            FighterMovementSettings settings)
        {
            AddFix(
                ref hash,
                settings.ForwardWalkSpeed
            );

            AddFix(
                ref hash,
                settings.BackwardWalkSpeed
            );

            AddFix(
                ref hash,
                settings.GroundAcceleration
            );

            AddFix(
                ref hash,
                settings.GroundDeceleration
            );
        }

        // =========================================
        // 6. ADD INPUT FRAME
        // =========================================

        private static void AddFrame(
            ref ulong hash,
            InputFrame frame)
        {
            Add(ref hash, (ulong)frame.Held);

            Add(ref hash, (ulong)frame.Pressed);

            Add(ref hash, (ulong)frame.Released);
        }

        // =========================================
        // 7. ADD INPUT HISTORY
        // =========================================

        private static void AddHistory(
            ref ulong hash,
            InputHistory history)
        {
            Add(ref hash, (ulong)history.Capacity);

            Add(ref hash, (ulong)history.Count);

            for (int ago = history.Count - 1;
                 ago >= 0;
                 ago--)
            {
                if (!history.TryGetFramesAgo(
                    ago,
                    out InputHistoryEntry entry))
                {
                    throw new InvalidOperationException(
                        "Invalid input history state."
                    );
                }

                Add(ref hash, (ulong)entry.Tick);

                AddFacing(
                    ref hash,
                    entry.Facing
                );

                Add(
                    ref hash,
                    (ulong)entry.Direction
                );

                AddFrame(
                    ref hash,
                    entry.Frame
                );
            }
        }

        // =========================================
        // 8. ADD INPUT BUFFER
        // =========================================

        private static void AddBuffer(
            ref ulong hash,
            InputBuffer buffer)
        {
            Add(
                ref hash,
                (ulong)buffer.Settings.NormalTicks
            );

            Add(
                ref hash,
                (ulong)buffer.Settings.JumpTicks
            );

            Add(
                ref hash,
                (ulong)buffer.Settings.DashTicks
            );

            Add(
                ref hash,
                (ulong)buffer.Clock
            );

            Add(
                ref hash,
                buffer.IsFrozen ? 1UL : 0UL
            );

            Add(
                ref hash,
                (ulong)buffer.Count
            );

            for (int i = 0;
                 i < InputBuffer.CommandCount;
                 i++)
            {
                BufferCommand command =
                    (BufferCommand)i;

                Add(ref hash, (ulong)command);

                bool exists = buffer.TryPeek(
                    command,
                    out BufferedInput input
                );

                Add(
                    ref hash,
                    exists ? 1UL : 0UL
                );

                if (!exists)
                    continue;

                Add(
                    ref hash,
                    (ulong)input.SourceTick
                );

                Add(
                    ref hash,
                    (ulong)input.BufferedAt
                );

                Add(
                    ref hash,
                    (ulong)input.WindowTicks
                );
            }
        }
    }
}
