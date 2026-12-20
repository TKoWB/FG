
using System;

namespace FG.Sim
{
    public enum FighterStateId : byte
    {
        Idle = 0,

        WalkF = 1,
        WalkB = 2,
        Crouch = 3,

        PreJump = 4,
        Air = 5,
        Landing = 6,

        Dash = 7,
        Backdash = 8,
        AirDash = 9,

        Attack = 10,

        Hitstun = 11,
        Blockstun = 12,

        Knockdown = 13,
        Wakeup = 14,

        ThrowOut = 15,
        Thrown = 16
    }

    public readonly struct FighterCombatData
    {
        public static readonly FighterCombatData Empty =
            new FighterCombatData(false, default, 0, 0, 0, 1000, KnockdownType.None,
                KnockdownType.None, 0, false, 0);

        public readonly bool ComboActive;
        public readonly PlayerId ComboOwner;
        public readonly int ComboHitCount;
        public readonly int ComboDamage;
        public readonly int JuggleBudgetRemaining;
        public readonly int GravityScalePermille;
        public readonly KnockdownType Knockdown;
        public readonly KnockdownType PendingKnockdown;
        public readonly int PendingKnockdownTicks;
        public readonly bool QuickRiseAvailable;
        public readonly int OtgHitsTaken;

        internal FighterCombatData(
            bool comboActive,
            PlayerId comboOwner,
            int comboHitCount,
            int comboDamage,
            int juggleBudgetRemaining,
            int gravityScalePermille,
            KnockdownType knockdown,
            KnockdownType pendingKnockdown,
            int pendingKnockdownTicks,
            bool quickRiseAvailable,
            int otgHitsTaken)
        {
            if (comboHitCount < 0 || comboHitCount > ComboRules.MaxComboHits ||
                comboDamage < 0 || juggleBudgetRemaining < 0 || juggleBudgetRemaining > 10 ||
                gravityScalePermille < 1000 || gravityScalePermille > 3000)
                throw new ArgumentOutOfRangeException(nameof(comboHitCount));
            if (comboActive && (comboHitCount < 1 ||
                (comboOwner != PlayerId.P1 && comboOwner != PlayerId.P2)))
                throw new ArgumentException("Active combo data must identify its owner and contain a hit.");
            if (knockdown < KnockdownType.None || knockdown > KnockdownType.Hard ||
                pendingKnockdown < KnockdownType.None || pendingKnockdown > KnockdownType.Hard)
                throw new ArgumentOutOfRangeException(nameof(knockdown));
            if ((pendingKnockdown == KnockdownType.None) != (pendingKnockdownTicks == 0))
                throw new ArgumentException("Pending knockdown and its recovery duration must be specified together.");
            if (pendingKnockdownTicks < 0 || pendingKnockdownTicks > 600)
                throw new ArgumentOutOfRangeException(nameof(pendingKnockdownTicks));
            if (quickRiseAvailable && knockdown != KnockdownType.Soft)
                throw new ArgumentException("Quick-rise is only available during soft knockdown.");
            if (otgHitsTaken < 0 || otgHitsTaken > 10)
                throw new ArgumentOutOfRangeException(nameof(otgHitsTaken));

            ComboActive = comboActive;
            ComboOwner = comboOwner;
            ComboHitCount = comboHitCount;
            ComboDamage = comboDamage;
            JuggleBudgetRemaining = juggleBudgetRemaining;
            GravityScalePermille = gravityScalePermille;
            Knockdown = knockdown;
            PendingKnockdown = pendingKnockdown;
            PendingKnockdownTicks = pendingKnockdownTicks;
            QuickRiseAvailable = quickRiseAvailable;
            OtgHitsTaken = otgHitsTaken;
        }

        internal FighterCombatData WithCombo(
            bool active, PlayerId owner, int hitCount, int damage,
            int juggleBudgetRemaining, int gravityScalePermille, int otgHitsTaken) =>
            new FighterCombatData(active, owner, hitCount, damage, juggleBudgetRemaining,
                gravityScalePermille, Knockdown, PendingKnockdown, PendingKnockdownTicks,
                QuickRiseAvailable, otgHitsTaken);

        internal FighterCombatData EndCombo() =>
            new FighterCombatData(false, ComboOwner, ComboHitCount, ComboDamage, 0, 1000,
                Knockdown, PendingKnockdown, PendingKnockdownTicks, QuickRiseAvailable, 0);

        internal FighterCombatData WithGravityScale(int gravityScalePermille) =>
            new FighterCombatData(ComboActive, ComboOwner, ComboHitCount, ComboDamage,
                JuggleBudgetRemaining, gravityScalePermille, Knockdown, PendingKnockdown,
                PendingKnockdownTicks, QuickRiseAvailable, OtgHitsTaken);

        internal FighterCombatData WithPendingKnockdown(KnockdownType type, int recoveryTicks) =>
            new FighterCombatData(ComboActive, ComboOwner, ComboHitCount, ComboDamage,
                JuggleBudgetRemaining, GravityScalePermille, KnockdownType.None, type,
                recoveryTicks, false, OtgHitsTaken);

        internal FighterCombatData EnterKnockdown(KnockdownType type, bool quickRiseAvailable) =>
            new FighterCombatData(ComboActive, ComboOwner, ComboHitCount, ComboDamage, 0, 1000,
                type, KnockdownType.None, 0, quickRiseAvailable, OtgHitsTaken);

        internal FighterCombatData ConsumeQuickRise() =>
            new FighterCombatData(ComboActive, ComboOwner, ComboHitCount, ComboDamage,
                JuggleBudgetRemaining, GravityScalePermille, Knockdown, PendingKnockdown,
                PendingKnockdownTicks, false, OtgHitsTaken);

        internal FighterCombatData StartWakeup() =>
            new FighterCombatData(false, ComboOwner, ComboHitCount, ComboDamage, 0, 1000,
                KnockdownType.None, KnockdownType.None, 0, false, 0);
    }

    public readonly struct FighterState
    {
        // World position.
        public readonly Fix PositionX;
        public readonly Fix PositionY;

        // Movement per simulation tick.
        public readonly Fix VelocityX;
        public readonly Fix VelocityY;

        // Horizontal orientation.
        public readonly Facing Facing;

        // Finite State Machine.
        public readonly FighterStateId StateId;
        public readonly int StateFrame;
        public readonly int JumpAxis, AirDashesUsed;
        public readonly int Health;
        public readonly int StunRemaining;
        public readonly int ActiveMoveId;
        public readonly uint HitboxMask;
        public readonly bool IsAirborne;
        public readonly bool ProjectileSpawned;
        public readonly int HitstopRemaining;
        public readonly long ActiveMoveStartTick;
        public readonly CancelCondition MoveOutcome;
        public readonly FighterCombatData CombatData;

        internal FighterState(
            Fix positionX,
            Fix positionY,
            Fix velocityX,
            Fix velocityY,
            Facing facing,
            FighterStateId stateId,
            int stateFrame,
            int jumpAxis = 0, int airDashesUsed = 0,
            int health = 1000, int stunRemaining = 0,
            int activeMoveId = -1, uint hitboxMask = 0,
            bool isAirborne = false, int hitstopRemaining = 0,
            long activeMoveStartTick = 0, CancelCondition moveOutcome = CancelCondition.None,
            bool projectileSpawned = false, FighterCombatData? combatData = null)
        {
            PositionX = positionX;
            PositionY = positionY;

            VelocityX = velocityX;
            VelocityY = velocityY;

            Facing = facing;

            StateId = stateId;
            StateFrame = stateFrame;
            JumpAxis = jumpAxis;
            AirDashesUsed = airDashesUsed;
            Health = health;
            StunRemaining = stunRemaining;
            ActiveMoveId = activeMoveId;
            HitboxMask = hitboxMask;
            IsAirborne = isAirborne;
            ProjectileSpawned = projectileSpawned;
            HitstopRemaining = hitstopRemaining;
            ActiveMoveStartTick = activeMoveStartTick;
            MoveOutcome = moveOutcome;
            CombatData = combatData ?? FighterCombatData.Empty;
        }

        // =========================================
        // SPAWN
        // =========================================

        public static FighterState Spawn(
            Fix positionX,
            Facing facing,
            int health = 1000)
        {
            Numpad.ValidateFacing(facing);
            if (health < 1)
                throw new ArgumentOutOfRangeException(nameof(health));

            return new FighterState(
                positionX,
                Fix.Zero,
                Fix.Zero,
                Fix.Zero,
                facing,
                FighterStateId.Idle,
                0,
                health: health
            );
        }

        // =========================================
        // UPDATE FACING
        // =========================================

        internal FighterState StartAirDash(int axis, Fix speed) =>
            new FighterState(PositionX, PositionY, speed * axis, VelocityY, Facing,
                FighterStateId.AirDash, 0, JumpAxis, AirDashesUsed + 1,
                Health, StunRemaining, ActiveMoveId, HitboxMask, true,
                HitstopRemaining, ActiveMoveStartTick, MoveOutcome, ProjectileSpawned, CombatData);

        internal FighterState StartMove(int moveId) => StartMove(moveId, 0);

        internal FighterState StartMove(int moveId, long startTick) =>
            new FighterState(PositionX, IsAirborne ? PositionY : Fix.Zero,
                IsAirborne ? VelocityX : Fix.Zero, IsAirborne ? VelocityY : Fix.Zero, Facing,
                FighterStateId.Attack, 0, JumpAxis, AirDashesUsed,
                Health, 0, moveId, 0, IsAirborne, HitstopRemaining, startTick,
                CancelCondition.Whiff, false, CombatData);

        internal FighterState WithHitboxRegistered(int hitIndex)
        {
            if (hitIndex < 0 || hitIndex > 31)
                throw new ArgumentOutOfRangeException(nameof(hitIndex));
            uint mask = HitboxMask | (1u << hitIndex);
            return new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, mask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData);
        }

        internal FighterState ApplyContact(int damage, int stun, FighterStateId stunState, Fix pushback,
            int hitstop = 0)
        {
            if (damage < 0 || stun < 0 ||
                (stunState != FighterStateId.Hitstun && stunState != FighterStateId.Blockstun &&
                 stunState != FighterStateId.Thrown && stunState != FighterStateId.Knockdown) ||
                hitstop < 0 || hitstop > 60)
                throw new ArgumentOutOfRangeException(nameof(stun));

            int nextHealth = Math.Max(0, Health - damage);
            Fix nextX = PositionX + (pushback * -(int)Facing);
            return new FighterState(nextX, IsAirborne ? PositionY : Fix.Zero,
                IsAirborne ? VelocityX : Fix.Zero, IsAirborne ? VelocityY : Fix.Zero, Facing,
                stunState, 0, JumpAxis, AirDashesUsed, nextHealth, stun,
                -1, 0, IsAirborne, Math.Max(HitstopRemaining, hitstop),
                combatData: CombatData);
        }

        internal FighterState WithCombatData(FighterCombatData combatData) =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, combatData);

        internal FighterState WithKnockdown(KnockdownType type, int recoveryTicks, bool quickRiseAvailable)
        {
            if ((type != KnockdownType.Soft && type != KnockdownType.Hard) ||
                recoveryTicks < 1 || (quickRiseAvailable && type != KnockdownType.Soft))
                throw new ArgumentOutOfRangeException(nameof(type));
            FighterCombatData data = CombatData.EnterKnockdown(type, quickRiseAvailable);
            return new FighterState(PositionX, Fix.Zero, Fix.Zero, Fix.Zero, Facing,
                FighterStateId.Knockdown, 0, JumpAxis, AirDashesUsed, Health, recoveryTicks,
                -1, 0, false, HitstopRemaining, 0, CancelCondition.None, false, data);
        }

        internal FighterState WithPendingKnockdown(KnockdownType type, int recoveryTicks) =>
            WithCombatData(CombatData.WithPendingKnockdown(type, recoveryTicks));

        internal FighterState WithLaunch(Fix velocityX, Fix velocityY) =>
            new FighterState(PositionX, PositionY, velocityX, velocityY, Facing,
                FighterStateId.Hitstun, 0, JumpAxis, AirDashesUsed, Health, StunRemaining,
                -1, 0, true, HitstopRemaining, 0, CancelCondition.None, false, CombatData);

        internal FighterState StartWakeup(int wakeupTicks) =>
            new FighterState(PositionX, Fix.Zero, Fix.Zero, Fix.Zero, Facing,
                FighterStateId.Wakeup, 0, JumpAxis, AirDashesUsed, Health, wakeupTicks,
                -1, 0, false, HitstopRemaining, 0, CancelCondition.None, false,
                CombatData.StartWakeup());

        internal FighterState EnterPendingKnockdown()
        {
            if (CombatData.PendingKnockdown == KnockdownType.None)
                throw new InvalidOperationException("No pending knockdown is available.");
            KnockdownType type = CombatData.PendingKnockdown;
            int recovery = CombatData.PendingKnockdownTicks;
            return WithKnockdown(type, recovery, type == KnockdownType.Soft);
        }

        internal FighterState WithFacing(
            Facing facing)
        {
            Numpad.ValidateFacing(facing);

            return new FighterState(
                PositionX,
                PositionY,
                VelocityX,
                VelocityY,
                facing,
                StateId,
                StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData
            );
        }

        // =========================================
        // UPDATE FSM STATE
        // =========================================

        internal FighterState AdvanceState(
            FighterStateId nextState, int? jumpAxis = null, int? airDashesUsed = null)
        {
            int nextFrame =
                nextState == StateId
                    ? checked(StateFrame + 1)
                    : 0;

            return new FighterState(
                PositionX,
                PositionY,
                VelocityX,
                VelocityY,
                Facing,
                nextState,
                nextFrame, jumpAxis ?? JumpAxis, airDashesUsed ?? AirDashesUsed,
                Health, StunRemaining, ActiveMoveId,
                nextState == StateId ? HitboxMask : 0,
                IsAirborne, HitstopRemaining, ActiveMoveStartTick, MoveOutcome, ProjectileSpawned,
                CombatData
            );
        }

        internal FighterState WithStunRemaining(int remaining) =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, remaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData);

        internal FighterState WithHealth(int health)
        {
            if (health < 0 || health > 100000)
                throw new ArgumentOutOfRangeException(nameof(health));
            return new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData);
        }

        internal FighterState WithHitstopRemaining(int remaining)
        {
            if (remaining < 0 || remaining > 60)
                throw new ArgumentOutOfRangeException(nameof(remaining));
            return new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, remaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData);
        }

        internal FighterState WithAirborne(bool airborne) =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, airborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData);

        internal FighterState WithMoveOutcome(CancelCondition outcome) =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                outcome, ProjectileSpawned, CombatData);

        internal FighterState WithProjectileSpawned() =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                StateId, StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, true, CombatData);

        internal FighterState FinishMove(FighterStateId nextState) =>
            new FighterState(PositionX, PositionY, VelocityX, VelocityY, Facing,
                nextState, nextState == StateId ? checked(StateFrame + 1) : 0,
                JumpAxis, AirDashesUsed, Health, StunRemaining,
                -1, 0, IsAirborne, HitstopRemaining, 0, CancelCondition.None, false, CombatData);

        // =========================================
        // UPDATE KINEMATICS
        // =========================================

        internal FighterState WithKinematics(
            Fix positionX,
            Fix positionY,
            Fix velocityX,
            Fix velocityY)
        {
            return new FighterState(
                positionX,
                positionY,
                velocityX,
                velocityY,
                Facing,
                StateId,
                StateFrame, JumpAxis, AirDashesUsed, Health, StunRemaining,
                ActiveMoveId, HitboxMask, IsAirborne, HitstopRemaining, ActiveMoveStartTick,
                MoveOutcome, ProjectileSpawned, CombatData
            );
        }
    }
}
