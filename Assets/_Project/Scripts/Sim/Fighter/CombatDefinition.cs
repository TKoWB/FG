using System;

namespace FG.Sim
{
    public enum MoveType : byte
    {
        Strike = 0,
        Special = 1,
        Throw = 2,
        Projectile = 3
    }

    public enum MotionCommand : byte
    {
        None = 0,
        QuarterCircleForward = 1,
        QuarterCircleBack = 2,
        DragonPunch = 3,
        DoubleTapForward = 4,
        DoubleTapBack = 5
    }

    [Flags]
    public enum InvulnerabilityMask : byte
    {
        None = 0,
        Strike = 1,
        Throw = 2,
        Projectile = 4,
        Air = 8,
        Full = 16
    }

    [Flags]
    public enum CancelCondition : byte
    {
        None = 0,
        Hit = 1,
        Block = 2,
        Whiff = 4
    }

    public enum GuardType : byte
    {
        Mid = 0,
        High = 1,
        Low = 2,
        Throw = 3
    }

    public enum ContactType : byte
    {
        None = 0,
        Hit = 1,
        Block = 2,
        Throw = 3,
        ThrowTech = 4,
        Clash = 5,
        ProjectileHit = 6
    }

    public enum KnockdownType : byte
    {
        None = 0,
        Soft = 1,
        Hard = 2
    }

    public enum SimEventType : byte
    {
        MoveStarted = 1,
        HitLanded = 2,
        HitBlocked = 3,
        DamageTaken = 4,
        ThrowStarted = 5,
        ThrowSuccess = 6,
        ThrowTech = 7,
        Clash = 8,
        ProjectileSpawned = 9,
        ProjectileHit = 10,
        ProjectileExpired = 11,
        ComboEnded = 12,
        KnockdownStarted = 13,
        WakeupStarted = 14,
        QuickRise = 15,
        ReversalStarted = 16
    }

    public readonly struct SimEvent
    {
        public readonly long Tick;
        public readonly SimEventType Type;
        public readonly PlayerId Source;
        public readonly PlayerId Target;
        public readonly int MoveId;
        public readonly int Damage;
        public readonly int HitIndex;
        public readonly int ComboHitCount;
        public readonly int ComboDamage;
        public readonly int DamageScalePermille;

        public SimEvent(long tick, SimEventType type, PlayerId source, PlayerId target,
            int moveId, int damage = 0, int hitIndex = -1, int comboHitCount = 0,
            int comboDamage = 0, int damageScalePermille = 1000)
        {
            Tick = tick;
            Type = type;
            Source = source;
            Target = target;
            MoveId = moveId;
            Damage = damage;
            HitIndex = hitIndex;
            ComboHitCount = comboHitCount;
            ComboDamage = comboDamage;
            DamageScalePermille = damageScalePermille;
        }
    }

    public readonly struct ComboRules
    {
        public const int MaxComboHits = 64;

        private readonly int[] _damageScalingPermille;

        public static ComboRules Default { get; } = new ComboRules(
            new[] { 1000, 1000, 900, 800, 700, 600, 500, 400, 300, 200 });

        public int DamageFloorPermille { get; }
        public int HitstunDecayStepPermille { get; }
        public int MinimumHitstunPermille { get; }
        public int JuggleBudget { get; }
        public int JuggleGravityStepPermille { get; }
        public int MaximumJuggleGravityPermille { get; }
        public int SoftKnockdownTicks { get; }
        public int HardKnockdownTicks { get; }
        public int QuickRiseTicks { get; }
        public int WakeupTicks { get; }
        public int ReversalBufferTicks { get; }
        public int WakeupThrowInvulnerabilityTicks { get; }
        public int MaxOtgHitsPerCombo { get; }
        public int DamageScalingCount => _damageScalingPermille == null ? 0 : _damageScalingPermille.Length;

        public ComboRules(
            int[] damageScalingPermille,
            int damageFloorPermille = 200,
            int hitstunDecayStepPermille = 60,
            int minimumHitstunPermille = 400,
            int juggleBudget = 4,
            int juggleGravityStepPermille = 50,
            int maximumJuggleGravityPermille = 2000,
            int softKnockdownTicks = 30,
            int hardKnockdownTicks = 45,
            int quickRiseTicks = 12,
            int wakeupTicks = 3,
            int reversalBufferTicks = 6,
            int wakeupThrowInvulnerabilityTicks = 3,
            int maxOtgHitsPerCombo = 1)
        {
            if (damageScalingPermille == null || damageScalingPermille.Length < 2 ||
                damageScalingPermille.Length > 16)
                throw new ArgumentOutOfRangeException(nameof(damageScalingPermille));
            if (damageFloorPermille < 100 || damageFloorPermille > 500)
                throw new ArgumentOutOfRangeException(nameof(damageFloorPermille));
            if (damageScalingPermille[0] != 1000)
                throw new ArgumentException("Combo damage scaling must begin at 1000 permille.", nameof(damageScalingPermille));
            int previous = 1000;
            for (int i = 0; i < damageScalingPermille.Length; i++)
            {
                int scale = damageScalingPermille[i];
                if (scale < damageFloorPermille || scale > previous)
                    throw new ArgumentException("Combo damage scaling must be non-increasing and stay above its floor.", nameof(damageScalingPermille));
                previous = scale;
            }
            if (hitstunDecayStepPermille < 0 || hitstunDecayStepPermille > 250 ||
                minimumHitstunPermille < 100 || minimumHitstunPermille > 1000)
                throw new ArgumentOutOfRangeException(nameof(hitstunDecayStepPermille));
            if (juggleBudget < 1 || juggleBudget > 10 ||
                juggleGravityStepPermille < 0 || juggleGravityStepPermille > 200 ||
                maximumJuggleGravityPermille < 1000 || maximumJuggleGravityPermille > 3000)
                throw new ArgumentOutOfRangeException(nameof(juggleBudget));
            ValidateTicks(softKnockdownTicks, nameof(softKnockdownTicks), 600);
            ValidateTicks(hardKnockdownTicks, nameof(hardKnockdownTicks), 600);
            ValidateTicks(quickRiseTicks, nameof(quickRiseTicks), softKnockdownTicks);
            ValidateTicks(wakeupTicks, nameof(wakeupTicks), 30);
            ValidateTicks(reversalBufferTicks, nameof(reversalBufferTicks), 8);
            ValidateTicks(wakeupThrowInvulnerabilityTicks,
                nameof(wakeupThrowInvulnerabilityTicks), wakeupTicks, allowZero: true);
            if (maxOtgHitsPerCombo < 0 || maxOtgHitsPerCombo > 10)
                throw new ArgumentOutOfRangeException(nameof(maxOtgHitsPerCombo));

            _damageScalingPermille = (int[])damageScalingPermille.Clone();
            DamageFloorPermille = damageFloorPermille;
            HitstunDecayStepPermille = hitstunDecayStepPermille;
            MinimumHitstunPermille = minimumHitstunPermille;
            JuggleBudget = juggleBudget;
            JuggleGravityStepPermille = juggleGravityStepPermille;
            MaximumJuggleGravityPermille = maximumJuggleGravityPermille;
            SoftKnockdownTicks = softKnockdownTicks;
            HardKnockdownTicks = hardKnockdownTicks;
            QuickRiseTicks = quickRiseTicks;
            WakeupTicks = wakeupTicks;
            ReversalBufferTicks = reversalBufferTicks;
            WakeupThrowInvulnerabilityTicks = wakeupThrowInvulnerabilityTicks;
            MaxOtgHitsPerCombo = maxOtgHitsPerCombo;
        }

        public int GetDamageScalePermille(int comboHitIndex, int moveScalePermille)
        {
            if (comboHitIndex < 0 || comboHitIndex >= MaxComboHits)
                throw new ArgumentOutOfRangeException(nameof(comboHitIndex));
            if (moveScalePermille < 1 || moveScalePermille > 1000)
                throw new ArgumentOutOfRangeException(nameof(moveScalePermille));
            int tableScale = _damageScalingPermille[Math.Min(comboHitIndex, _damageScalingPermille.Length - 1)];
            int combined = (int)((long)tableScale * moveScalePermille / 1000);
            return Math.Max(DamageFloorPermille, combined);
        }

        public int GetHitstunScalePermille(int comboHitIndex)
        {
            if (comboHitIndex < 0 || comboHitIndex >= MaxComboHits)
                throw new ArgumentOutOfRangeException(nameof(comboHitIndex));
            int reduction = checked(comboHitIndex * HitstunDecayStepPermille);
            return Math.Max(MinimumHitstunPermille, 1000 - reduction);
        }

        public int GetJuggleGravityScalePermille(int jugglePointsUsed)
        {
            if (jugglePointsUsed < 0 || jugglePointsUsed > 10)
                throw new ArgumentOutOfRangeException(nameof(jugglePointsUsed));
            long scaled = 1000L + (long)jugglePointsUsed * JuggleGravityStepPermille;
            return (int)Math.Min(MaximumJuggleGravityPermille, scaled);
        }

        public int GetKnockdownTicks(KnockdownType type)
        {
            switch (type)
            {
                case KnockdownType.Soft: return SoftKnockdownTicks;
                case KnockdownType.Hard: return HardKnockdownTicks;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public int GetDamageScalingAt(int index)
        {
            if (index < 0 || index >= DamageScalingCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _damageScalingPermille[index];
        }

        private static void ValidateTicks(int value, string name, int maximum, bool allowZero = false)
        {
            if (value < (allowZero ? 0 : 1) || value > maximum)
                throw new ArgumentOutOfRangeException(name);
        }
    }

    public readonly struct MoveInputBinding
    {
        public readonly InputButtons Buttons;
        public readonly MotionCommand Motion;
        public readonly int MotionWindowTicks;
        public readonly int ButtonLeniencyTicks;
        public readonly int Priority;

        public MoveInputBinding(InputButtons buttons, MotionCommand motion = MotionCommand.None,
            int motionWindowTicks = 20, int buttonLeniencyTicks = 2, int priority = 0)
        {
            InputButtons attackButtons = buttons & InputButtons.Attacks;
            if (attackButtons == InputButtons.None || attackButtons != buttons)
                throw new ArgumentOutOfRangeException(nameof(buttons), "Move inputs must use one or more attack buttons only.");
            if (motion < MotionCommand.None || motion > MotionCommand.DoubleTapBack)
                throw new ArgumentOutOfRangeException(nameof(motion));
            if (motionWindowTicks < 1 || motionWindowTicks > 30)
                throw new ArgumentOutOfRangeException(nameof(motionWindowTicks));
            if (buttonLeniencyTicks < 0 || buttonLeniencyTicks > 4)
                throw new ArgumentOutOfRangeException(nameof(buttonLeniencyTicks));
            if (priority < -1000 || priority > 1000)
                throw new ArgumentOutOfRangeException(nameof(priority));
            Buttons = buttons;
            Motion = motion;
            MotionWindowTicks = motionWindowTicks;
            ButtonLeniencyTicks = buttonLeniencyTicks;
            Priority = priority;
        }
    }

    public readonly struct CancelRule
    {
        private readonly string[] _targetSlots;

        public readonly int FrameStart;
        public readonly int FrameEnd;
        public readonly CancelCondition Conditions;
        public int TargetCount => _targetSlots.Length;

        public CancelRule(int frameStart, int frameEnd, CancelCondition conditions, string[] targetSlots)
        {
            if (frameStart < 1 || frameEnd < frameStart || frameEnd > 600)
                throw new ArgumentOutOfRangeException(nameof(frameStart));
            if (conditions == CancelCondition.None || (conditions & ~(CancelCondition.Hit | CancelCondition.Block | CancelCondition.Whiff)) != 0)
                throw new ArgumentOutOfRangeException(nameof(conditions));
            if (targetSlots == null || targetSlots.Length < 1 || targetSlots.Length > 16)
                throw new ArgumentOutOfRangeException(nameof(targetSlots));
            _targetSlots = (string[])targetSlots.Clone();
            Array.Sort(_targetSlots, StringComparer.Ordinal);
            for (int i = 0; i < _targetSlots.Length; i++)
            {
                MoveDefinition.ValidateText(_targetSlots[i], nameof(targetSlots), 12);
                if (i > 0 && string.Equals(_targetSlots[i - 1], _targetSlots[i], StringComparison.Ordinal))
                    throw new ArgumentException("Cancel target slots must be unique.", nameof(targetSlots));
            }
            FrameStart = frameStart;
            FrameEnd = frameEnd;
            Conditions = conditions;
        }

        public string GetTargetSlot(int index) => _targetSlots[index];

        internal bool Allows(string slot, int authoredFrame, CancelCondition outcome)
        {
            if (authoredFrame < FrameStart || authoredFrame > FrameEnd || (Conditions & outcome) == 0)
                return false;
            for (int i = 0; i < _targetSlots.Length; i++)
                if (string.Equals(_targetSlots[i], slot, StringComparison.Ordinal))
                    return true;
            return false;
        }
    }

    public readonly struct InvulnerabilityWindow
    {
        public readonly int FrameStart;
        public readonly int FrameEnd;
        public readonly InvulnerabilityMask Mask;

        public InvulnerabilityWindow(int frameStart, int frameEnd, InvulnerabilityMask mask)
        {
            if (frameStart < 1 || frameEnd < frameStart || frameEnd > 600)
                throw new ArgumentOutOfRangeException(nameof(frameStart));
            if (mask == InvulnerabilityMask.None ||
                (mask & ~(InvulnerabilityMask.Strike | InvulnerabilityMask.Throw |
                    InvulnerabilityMask.Projectile | InvulnerabilityMask.Air | InvulnerabilityMask.Full)) != 0)
                throw new ArgumentOutOfRangeException(nameof(mask));
            FrameStart = frameStart;
            FrameEnd = frameEnd;
            Mask = mask;
        }
    }

    public readonly struct ProjectileDefinition
    {
        public readonly int SpawnFrame;
        public readonly int SpawnXRaw;
        public readonly int SpawnYRaw;
        public readonly int SpeedRaw;
        public readonly int LifetimeTicks;

        public ProjectileDefinition(int spawnFrame, int spawnXRaw, int spawnYRaw, int speedRaw, int lifetimeTicks)
        {
            if (spawnFrame < 1 || spawnFrame > 600)
                throw new ArgumentOutOfRangeException(nameof(spawnFrame));
            if (spawnXRaw < -100000 || spawnXRaw > 100000 ||
                spawnYRaw < -100000 || spawnYRaw > 100000)
                throw new ArgumentOutOfRangeException(nameof(spawnXRaw));
            if (speedRaw < 1 || speedRaw > 32767)
                throw new ArgumentOutOfRangeException(nameof(speedRaw));
            if (lifetimeTicks < 1 || lifetimeTicks > 600)
                throw new ArgumentOutOfRangeException(nameof(lifetimeTicks));
            SpawnFrame = spawnFrame;
            SpawnXRaw = spawnXRaw;
            SpawnYRaw = spawnYRaw;
            SpeedRaw = speedRaw;
            LifetimeTicks = lifetimeTicks;
        }
    }

    public readonly struct ProjectileState
    {
        public readonly PlayerId Owner;
        public readonly int MoveId;
        public readonly int HitIndex;
        public readonly Fix PositionX;
        public readonly Fix PositionY;
        public readonly Fix VelocityX;
        public readonly int RemainingTicks;

        public ProjectileState(PlayerId owner, int moveId, int hitIndex, Fix positionX,
            Fix positionY, Fix velocityX, int remainingTicks)
        {
            if (owner != PlayerId.P1 && owner != PlayerId.P2)
                throw new ArgumentOutOfRangeException(nameof(owner));
            if (moveId < 0 || moveId >= CharacterPackLimits.MaxMoves)
                throw new ArgumentOutOfRangeException(nameof(moveId));
            if (hitIndex < 0 || hitIndex > 31)
                throw new ArgumentOutOfRangeException(nameof(hitIndex));
            if (remainingTicks < 1 || remainingTicks > 600)
                throw new ArgumentOutOfRangeException(nameof(remainingTicks));
            Owner = owner;
            MoveId = moveId;
            HitIndex = hitIndex;
            PositionX = positionX;
            PositionY = positionY;
            VelocityX = velocityX;
            RemainingTicks = remainingTicks;
        }

        internal bool TryAdvance(out ProjectileState next)
        {
            if (RemainingTicks <= 1)
            {
                next = default;
                return false;
            }
            next = new ProjectileState(Owner, MoveId, HitIndex, PositionX + VelocityX,
                PositionY, VelocityX, RemainingTicks - 1);
            return true;
        }
    }

    public static class CharacterPackLimits
    {
        public const int MaxMoves = 64;
        public const int MaxProjectiles = 16;
        public const int MaxSimEventsPerTick = 64;
    }

    public readonly struct CombatBox
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public CombatBox(int x, int y, int width, int height)
        {
            if (x < -100000 || x > 100000 ||
                y < -100000 || y > 100000 ||
                width < 1 || width > 100000 ||
                height < 1 || height > 100000)
                throw new ArgumentOutOfRangeException(nameof(width), "Combat box dimensions are outside the supported raw-unit bounds.");

            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Overlaps(
            Fix ownerX,
            Fix ownerY,
            Facing facing,
            CombatBox other,
            Fix otherX,
            Fix otherY,
            Facing otherFacing)
        {
            Numpad.ValidateFacing(facing);
            Numpad.ValidateFacing(otherFacing);

            GetEdges(this, ownerX, ownerY, facing, out long left, out long bottom, out long right, out long top);
            GetEdges(other, otherX, otherY, otherFacing, out long otherLeft, out long otherBottom, out long otherRight, out long otherTop);
            return left < otherRight && right > otherLeft && bottom < otherTop && top > otherBottom;
        }

        internal static void GetEdges(
            CombatBox box,
            Fix ownerX,
            Fix ownerY,
            Facing facing,
            out long left,
            out long bottom,
            out long right,
            out long top)
        {
            long mirroredX = (int)facing > 0
                ? box.X
                : -(long)box.X - box.Width;
            left = (long)ownerX.Raw + mirroredX;
            bottom = (long)ownerY.Raw + box.Y;
            right = left + box.Width;
            top = bottom + box.Height;
        }
    }

    public readonly struct MoveHitbox
    {
        public readonly int FrameStart;
        public readonly int FrameEnd;
        public readonly CombatBox Box;
        public readonly int Priority;
        public readonly GuardType Guard;
        public readonly int HitIndex;

        public MoveHitbox(int frameStart, int frameEnd, CombatBox box, int priority, GuardType guard, int hitIndex)
        {
            if (frameStart < 1 || frameEnd < frameStart || frameEnd > 600)
                throw new ArgumentOutOfRangeException(nameof(frameStart));
            if (priority < 0 || priority > 1000)
                throw new ArgumentOutOfRangeException(nameof(priority));
            if (guard < GuardType.Mid || guard > GuardType.Throw)
                throw new ArgumentOutOfRangeException(nameof(guard));
            if (hitIndex < 0 || hitIndex > 31)
                throw new ArgumentOutOfRangeException(nameof(hitIndex));

            FrameStart = frameStart;
            FrameEnd = frameEnd;
            Box = box;
            Priority = priority;
            Guard = guard;
            HitIndex = hitIndex;
        }
    }

    public sealed class MoveDefinition
    {
        private readonly MoveHitbox[] _hitboxes;

        public int Id { get; }
        public string Key { get; }
        public string Name { get; }
        public string Slot { get; }
        public int Startup { get; }
        public int Active { get; }
        public int Recovery { get; }
        public int TotalFrames => Startup - 1 + Active + Recovery;
        public int Damage { get; }
        public int Hitstun { get; }
        public int Blockstun { get; }
        public int Hitstop { get; }
        public int Blockstop { get; }
        public int PushbackHit { get; }
        public int PushbackBlock { get; }
        public MoveType Type { get; }
        public MoveInputBinding Input { get; }
        public int ThrowTechWindowTicks { get; }
        public bool HasProjectile { get; }
        public ProjectileDefinition Projectile { get; }
        public int ComboScalingPermille { get; }
        public int JuggleCost { get; }
        public KnockdownType Knockdown { get; }
        public int LaunchVelocityXRaw { get; }
        public int LaunchVelocityYRaw { get; }
        public bool HasLaunch => LaunchVelocityYRaw > 0;
        public bool CanHitKnockdown { get; }
        public bool IsReversal { get; }
        public int HitboxCount => _hitboxes.Length;
        public int CancelRuleCount => _cancelRules.Length;
        public int InvulnerabilityWindowCount => _invulnerability.Length;
        private readonly CancelRule[] _cancelRules;
        private readonly InvulnerabilityWindow[] _invulnerability;

        public MoveDefinition(
            int id,
            string key,
            string name,
            string slot,
            int startup,
            int active,
            int recovery,
            int damage,
            int hitstun,
            int blockstun,
            int hitstop,
            int blockstop,
            int pushbackHit,
            int pushbackBlock,
            MoveHitbox[] hitboxes,
            MoveType type = MoveType.Strike,
            MoveInputBinding input = default,
            int throwTechWindowTicks = 8,
            CancelRule[] cancelRules = null,
            InvulnerabilityWindow[] invulnerability = null,
            ProjectileDefinition? projectile = null,
            int comboScalingPermille = 1000,
            int juggleCost = 1,
            KnockdownType knockdown = KnockdownType.None,
            int launchVelocityXRaw = 0,
            int launchVelocityYRaw = 0,
            bool canHitKnockdown = false,
            bool isReversal = false)
        {
            if (id < 0 || id >= 64)
                throw new ArgumentOutOfRangeException(nameof(id));
            ValidateText(key, nameof(key), 48);
            ValidateText(name, nameof(name), 96);
            ValidateText(slot, nameof(slot), 12);
            if (startup < 1 || startup > 120 || active < 1 || active > 60 || recovery < 0 || recovery > 240)
                throw new ArgumentOutOfRangeException(nameof(startup), "Move frames are outside the supported bounds.");
            if (startup - 1 + active + recovery > 600)
                throw new ArgumentOutOfRangeException(nameof(recovery), "Move duration cannot exceed 600 frames.");
            if (damage < 1 || damage > 10000 || hitstun < 1 || hitstun > 600 || blockstun < 1 || blockstun > 600)
                throw new ArgumentOutOfRangeException(nameof(damage), "Move damage and stun must be positive and bounded.");
            if (hitstop < 0 || hitstop > 60 || blockstop < 0 || blockstop > 60)
                throw new ArgumentOutOfRangeException(nameof(hitstop));
            if (pushbackHit < 0 || pushbackHit > 100000 || pushbackBlock < 0 || pushbackBlock > 100000)
                throw new ArgumentOutOfRangeException(nameof(pushbackHit));
            if (type < MoveType.Strike || type > MoveType.Projectile)
                throw new ArgumentOutOfRangeException(nameof(type));
            if (comboScalingPermille < 1 || comboScalingPermille > 1000)
                throw new ArgumentOutOfRangeException(nameof(comboScalingPermille));
            if (juggleCost < 0 || juggleCost > 10)
                throw new ArgumentOutOfRangeException(nameof(juggleCost));
            if (knockdown < KnockdownType.None || knockdown > KnockdownType.Hard)
                throw new ArgumentOutOfRangeException(nameof(knockdown));
            if (launchVelocityXRaw < -32767 || launchVelocityXRaw > 32767 ||
                launchVelocityYRaw < 0 || launchVelocityYRaw > 32767 ||
                (launchVelocityYRaw == 0 && launchVelocityXRaw != 0))
                throw new ArgumentOutOfRangeException(nameof(launchVelocityYRaw));
            if (throwTechWindowTicks < 1 || throwTechWindowTicks > 10)
                throw new ArgumentOutOfRangeException(nameof(throwTechWindowTicks));
            if (hitboxes == null || hitboxes.Length < 1 || hitboxes.Length > 16)
                throw new ArgumentOutOfRangeException(nameof(hitboxes));
            if ((type == MoveType.Projectile) != projectile.HasValue)
                throw new ArgumentException("Projectile moves must provide projectile settings, and other move types must not.", nameof(projectile));
            if (projectile.HasValue && projectile.Value.SpawnFrame > startup - 1 + active + recovery)
                throw new ArgumentOutOfRangeException(nameof(projectile), "Projectile spawn frame must be inside the move.");

            _hitboxes = (MoveHitbox[])hitboxes.Clone();
            Array.Sort(_hitboxes, CompareHitboxes);
            for (int i = 0; i < _hitboxes.Length; i++)
            {
                MoveHitbox hitbox = _hitboxes[i];
                if (hitbox.FrameStart < startup || hitbox.FrameEnd > startup + active - 1)
                    throw new ArgumentException("Hitbox active frames must be inside the move's active window.", nameof(hitboxes));
            }
            _cancelRules = cancelRules == null ? Array.Empty<CancelRule>() : (CancelRule[])cancelRules.Clone();
            _invulnerability = invulnerability == null
                ? Array.Empty<InvulnerabilityWindow>()
                : (InvulnerabilityWindow[])invulnerability.Clone();
            if (_cancelRules.Length > 16 || _invulnerability.Length > 8)
                throw new ArgumentOutOfRangeException(nameof(cancelRules), "Move cancel/invulnerability windows exceed their limits.");
            for (int i = 0; i < _cancelRules.Length; i++)
                if (_cancelRules[i].FrameEnd > startup - 1 + active + recovery)
                    throw new ArgumentException("Cancel windows must be inside the move.", nameof(cancelRules));
            for (int i = 0; i < _invulnerability.Length; i++)
                if (_invulnerability[i].FrameEnd > startup - 1 + active + recovery)
                    throw new ArgumentException("Invulnerability windows must be inside the move.", nameof(invulnerability));

            Id = id;
            Key = key;
            Name = name;
            Slot = slot;
            Startup = startup;
            Active = active;
            Recovery = recovery;
            Damage = damage;
            Hitstun = hitstun;
            Blockstun = blockstun;
            Hitstop = hitstop;
            Blockstop = blockstop;
            PushbackHit = pushbackHit;
            PushbackBlock = pushbackBlock;
            Type = type;
            Input = input;
            ThrowTechWindowTicks = throwTechWindowTicks;
            HasProjectile = projectile.HasValue;
            Projectile = projectile.GetValueOrDefault();
            ComboScalingPermille = comboScalingPermille;
            JuggleCost = juggleCost;
            Knockdown = knockdown;
            LaunchVelocityXRaw = launchVelocityXRaw;
            LaunchVelocityYRaw = launchVelocityYRaw;
            CanHitKnockdown = canHitKnockdown;
            IsReversal = isReversal;
        }

        public MoveHitbox GetHitbox(int index) => _hitboxes[index];
        public CancelRule GetCancelRule(int index) => _cancelRules[index];
        public InvulnerabilityWindow GetInvulnerabilityWindow(int index) => _invulnerability[index];

        public bool IsInvulnerable(int authoredFrame, InvulnerabilityMask incoming, bool isAirborne)
        {
            if (isAirborne)
                incoming |= InvulnerabilityMask.Air;
            for (int i = 0; i < _invulnerability.Length; i++)
            {
                InvulnerabilityWindow window = _invulnerability[i];
                if (authoredFrame >= window.FrameStart && authoredFrame <= window.FrameEnd &&
                    ((window.Mask & InvulnerabilityMask.Full) != 0 || (window.Mask & incoming) != 0))
                    return true;
            }
            return false;
        }

        public bool CanCancelInto(string slot, int authoredFrame, CancelCondition outcome)
        {
            for (int i = 0; i < _cancelRules.Length; i++)
                if (_cancelRules[i].Allows(slot, authoredFrame, outcome))
                    return true;
            return false;
        }

        internal bool HasHitboxAt(int authoredFrame, uint hitboxMask, out MoveHitbox result)
        {
            for (int i = 0; i < _hitboxes.Length; i++)
            {
                MoveHitbox hitbox = _hitboxes[i];
                uint bit = 1u << hitbox.HitIndex;
                if (authoredFrame >= hitbox.FrameStart &&
                    authoredFrame <= hitbox.FrameEnd &&
                    (hitboxMask & bit) == 0)
                {
                    result = hitbox;
                    return true;
                }
            }

            result = default;
            return false;
        }

        private static int CompareHitboxes(MoveHitbox left, MoveHitbox right)
        {
            int priority = right.Priority.CompareTo(left.Priority);
            return priority != 0 ? priority : left.HitIndex.CompareTo(right.HitIndex);
        }

        internal static void ValidateText(string value, string name, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
                throw new ArgumentException("Text value is empty or too long.", name);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsControl(c))
                    throw new ArgumentException("Text values cannot contain control characters.", name);
            }
        }
    }

    public readonly struct MoveSlot
    {
        public readonly string Name;
        public readonly int MoveId;

        public MoveSlot(string name, int moveId)
        {
            MoveDefinition.ValidateText(name, nameof(name), 12);
            if (moveId < 0 || moveId >= 64)
                throw new ArgumentOutOfRangeException(nameof(moveId));
            Name = name;
            MoveId = moveId;
        }
    }

    public sealed class CharacterDefinition
    {
        private readonly CombatBox[] _hurtboxes;
        private readonly CombatBox[] _throwboxes;
        private readonly MoveDefinition[] _moves;
        private readonly MoveSlot[] _slots;

        public static CharacterDefinition Default { get; } = new CharacterDefinition(
            "default", "Training Fighter", "Built-in", 1, 1000,
            FighterMovementSettings.Default, MobilitySettings.Default,
            new CombatBox(-350, 0, 700, 1500),
            new[] { new CombatBox(-220, 0, 440, 1450) },
            new[] { new CombatBox(250, 0, 300, 1200) },
            new CombatBox(-900, 0, 1800, 1500),
            Array.Empty<MoveDefinition>(), Array.Empty<MoveSlot>());

        public string Id { get; }
        public string Name { get; }
        public string Author { get; }
        public int FormatVersion { get; }
        public int MaxHealth { get; }
        public FighterMovementSettings Movement { get; }
        public MobilitySettings Mobility { get; }
        public CombatBox Pushbox { get; }
        public CombatBox ProximityGuardbox { get; }
        public int HurtboxCount => _hurtboxes.Length;
        public int ThrowboxCount => _throwboxes.Length;
        public int MoveCount => _moves.Length;
        public int SlotCount => _slots.Length;
        public ComboRules ComboRules { get; }
        public ulong DefinitionHash { get; }

        public CharacterDefinition(
            string id,
            string name,
            string author,
            int formatVersion,
            int maxHealth,
            FighterMovementSettings movement,
            MobilitySettings mobility,
            CombatBox pushbox,
            CombatBox[] hurtboxes,
            CombatBox[] throwboxes,
            CombatBox proximityGuardbox,
            MoveDefinition[] moves,
            MoveSlot[] slots,
            ComboRules? comboRules = null)
        {
            MoveDefinition.ValidateText(id, nameof(id), 48);
            MoveDefinition.ValidateText(name, nameof(name), 96);
            MoveDefinition.ValidateText(author, nameof(author), 96);
            if (formatVersion != 1)
                throw new ArgumentOutOfRangeException(nameof(formatVersion), "Only character pack format version 1 is supported.");
            if (maxHealth < 1 || maxHealth > 100000)
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            if (hurtboxes == null || hurtboxes.Length < 1 || hurtboxes.Length > 8)
                throw new ArgumentOutOfRangeException(nameof(hurtboxes));
            if (throwboxes == null || throwboxes.Length > 8)
                throw new ArgumentOutOfRangeException(nameof(throwboxes));
            if (moves == null || moves.Length > 64 || slots == null || slots.Length > 64)
                throw new ArgumentOutOfRangeException(nameof(moves));
            if (Math.Abs((long)pushbox.X * 2 + pushbox.Width) > 1)
                throw new ArgumentException("Pushbox must be centered on the fighter origin.", nameof(pushbox));
            if (pushbox.Width > TrainingStage.MaxDistance)
                throw new ArgumentException("Pushbox cannot exceed the stage maximum fighter distance.", nameof(pushbox));

            movement.Validate();
            if (mobility.PreJumpTicks < 1)
                throw new ArgumentException("Mobility settings are invalid.", nameof(mobility));

            _hurtboxes = (CombatBox[])hurtboxes.Clone();
            _throwboxes = (CombatBox[])throwboxes.Clone();
            _moves = (MoveDefinition[])moves.Clone();
            _slots = (MoveSlot[])slots.Clone();
            Array.Sort(_moves, (a, b) => string.CompareOrdinal(a.Key, b.Key));
            Array.Sort(_slots, (a, b) => string.CompareOrdinal(a.Name, b.Name));

            for (int i = 0; i < _moves.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (string.Equals(_moves[j].Key, _moves[i].Key, StringComparison.Ordinal))
                        throw new ArgumentException("Move keys must be unique.", nameof(moves));
                    if (_moves[j].Id == _moves[i].Id)
                        throw new ArgumentException("Move IDs must be unique.", nameof(moves));
                }
            }
            for (int i = 0; i < _slots.Length; i++)
            {
                if (i > 0 && string.Equals(_slots[i - 1].Name, _slots[i].Name, StringComparison.Ordinal))
                    throw new ArgumentException("Move slots must be unique.", nameof(slots));
                if (!TryGetMove(_slots[i].MoveId, out _))
                    throw new ArgumentException($"Slot '{_slots[i].Name}' refers to an unknown move.", nameof(slots));
            }
            for (int i = 0; i < _moves.Length; i++)
            {
                if (!TryGetSlot(_moves[i].Slot, out int moveId) || moveId != _moves[i].Id)
                    throw new ArgumentException($"Move '{_moves[i].Key}' is not referenced by its declared slot.", nameof(moves));
                for (int rule = 0; rule < _moves[i].CancelRuleCount; rule++)
                {
                    CancelRule cancel = _moves[i].GetCancelRule(rule);
                    for (int target = 0; target < cancel.TargetCount; target++)
                        if (!TryGetSlot(cancel.GetTargetSlot(target), out _))
                            throw new ArgumentException(
                                $"Move '{_moves[i].Key}' cancel rule refers to unknown slot '{cancel.GetTargetSlot(target)}'.",
                                nameof(moves));
                }
            }

            Id = id;
            Name = name;
            Author = author;
            FormatVersion = formatVersion;
            MaxHealth = maxHealth;
            Movement = movement;
            Mobility = mobility;
            Pushbox = pushbox;
            ProximityGuardbox = proximityGuardbox;
            ComboRules = comboRules ?? ComboRules.Default;
            if (ComboRules.DamageScalingCount < 2)
                throw new ArgumentException("Combo rules must be initialized.", nameof(comboRules));
            DefinitionHash = ComputeHash();
        }

        public CombatBox GetHurtbox(int index) => _hurtboxes[index];
        public CombatBox GetThrowbox(int index) => _throwboxes[index];

        public bool TryGetMove(int id, out MoveDefinition move)
        {
            for (int i = 0; i < _moves.Length; i++)
            {
                if (_moves[i].Id == id)
                {
                    move = _moves[i];
                    return true;
                }
            }
            move = null;
            return false;
        }

        public MoveDefinition GetMoveAt(int index) => _moves[index];

        public bool TryGetMoveForSlot(string slot, out MoveDefinition move)
        {
            if (TryGetSlot(slot, out int id))
                return TryGetMove(id, out move);
            move = null;
            return false;
        }

        private bool TryGetSlot(string name, out int moveId)
        {
            int low = 0;
            int high = _slots.Length - 1;
            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                int comparison = string.CompareOrdinal(_slots[middle].Name, name);
                if (comparison == 0)
                {
                    moveId = _slots[middle].MoveId;
                    return true;
                }
                if (comparison < 0) low = middle + 1;
                else high = middle - 1;
            }
            moveId = -1;
            return false;
        }

        private ulong ComputeHash()
        {
            ulong hash = 14695981039346656037UL;
            HashText(ref hash, Id);
            HashText(ref hash, Name);
            HashText(ref hash, Author);
            Hash(ref hash, (ulong)FormatVersion);
            Hash(ref hash, (ulong)MaxHealth);
            Hash(ref hash, unchecked((uint)Movement.ForwardWalkSpeed.Raw));
            Hash(ref hash, unchecked((uint)Movement.BackwardWalkSpeed.Raw));
            Hash(ref hash, unchecked((uint)Movement.GroundAcceleration.Raw));
            Hash(ref hash, unchecked((uint)Movement.GroundDeceleration.Raw));
            Hash(ref hash, (ulong)Mobility.PreJumpTicks);
            Hash(ref hash, (ulong)Mobility.LandingTicks);
            Hash(ref hash, (ulong)Mobility.TapWindow);
            Hash(ref hash, (ulong)Mobility.DashTicks);
            Hash(ref hash, (ulong)Mobility.BackDashTicks);
            Hash(ref hash, (ulong)Mobility.AirDashTicks);
            Hash(ref hash, (ulong)Mobility.MaxAirDashes);
            Hash(ref hash, unchecked((uint)Mobility.JumpSpeed.Raw));
            Hash(ref hash, unchecked((uint)Mobility.AirSpeed.Raw));
            Hash(ref hash, unchecked((uint)Mobility.Gravity.Raw));
            Hash(ref hash, unchecked((uint)Mobility.DashSpeed.Raw));
            Hash(ref hash, unchecked((uint)Mobility.BackDashSpeed.Raw));
            Hash(ref hash, unchecked((uint)Mobility.AirDashSpeed.Raw));
            Hash(ref hash, (ulong)ComboRules.DamageFloorPermille);
            Hash(ref hash, (ulong)ComboRules.HitstunDecayStepPermille);
            Hash(ref hash, (ulong)ComboRules.MinimumHitstunPermille);
            Hash(ref hash, (ulong)ComboRules.JuggleBudget);
            Hash(ref hash, (ulong)ComboRules.JuggleGravityStepPermille);
            Hash(ref hash, (ulong)ComboRules.MaximumJuggleGravityPermille);
            Hash(ref hash, (ulong)ComboRules.SoftKnockdownTicks);
            Hash(ref hash, (ulong)ComboRules.HardKnockdownTicks);
            Hash(ref hash, (ulong)ComboRules.QuickRiseTicks);
            Hash(ref hash, (ulong)ComboRules.WakeupTicks);
            Hash(ref hash, (ulong)ComboRules.ReversalBufferTicks);
            Hash(ref hash, (ulong)ComboRules.WakeupThrowInvulnerabilityTicks);
            Hash(ref hash, (ulong)ComboRules.MaxOtgHitsPerCombo);
            Hash(ref hash, (ulong)ComboRules.DamageScalingCount);
            for (int i = 0; i < ComboRules.DamageScalingCount; i++)
                Hash(ref hash, (ulong)ComboRules.GetDamageScalingAt(i));
            HashBox(ref hash, Pushbox);
            HashBox(ref hash, ProximityGuardbox);
            Hash(ref hash, (ulong)_hurtboxes.Length);
            for (int i = 0; i < _hurtboxes.Length; i++) HashBox(ref hash, _hurtboxes[i]);
            Hash(ref hash, (ulong)_throwboxes.Length);
            for (int i = 0; i < _throwboxes.Length; i++) HashBox(ref hash, _throwboxes[i]);
            Hash(ref hash, (ulong)_moves.Length);
            for (int i = 0; i < _moves.Length; i++)
            {
                MoveDefinition move = _moves[i];
                Hash(ref hash, (ulong)move.Id);
                HashText(ref hash, move.Key);
                HashText(ref hash, move.Name);
                HashText(ref hash, move.Slot);
                Hash(ref hash, (ulong)move.Startup);
                Hash(ref hash, (ulong)move.Active);
                Hash(ref hash, (ulong)move.Recovery);
                Hash(ref hash, (ulong)move.Damage);
                Hash(ref hash, (ulong)move.Hitstun);
                Hash(ref hash, (ulong)move.Blockstun);
                Hash(ref hash, (ulong)move.Hitstop);
                Hash(ref hash, (ulong)move.Blockstop);
                Hash(ref hash, (ulong)move.PushbackHit);
                Hash(ref hash, (ulong)move.PushbackBlock);
                Hash(ref hash, (ulong)move.Type);
                Hash(ref hash, (ulong)move.Input.Buttons);
                Hash(ref hash, (ulong)move.Input.Motion);
                Hash(ref hash, (ulong)move.Input.MotionWindowTicks);
                Hash(ref hash, (ulong)move.Input.ButtonLeniencyTicks);
                Hash(ref hash, unchecked((uint)move.Input.Priority));
                Hash(ref hash, (ulong)move.ThrowTechWindowTicks);
                Hash(ref hash, (ulong)move.ComboScalingPermille);
                Hash(ref hash, (ulong)move.JuggleCost);
                Hash(ref hash, (ulong)move.Knockdown);
                Hash(ref hash, unchecked((uint)move.LaunchVelocityXRaw));
                Hash(ref hash, (ulong)move.LaunchVelocityYRaw);
                Hash(ref hash, move.CanHitKnockdown ? 1UL : 0UL);
                Hash(ref hash, move.IsReversal ? 1UL : 0UL);
                Hash(ref hash, move.HasProjectile ? 1UL : 0UL);
                if (move.HasProjectile)
                {
                    Hash(ref hash, (ulong)move.Projectile.SpawnFrame);
                    Hash(ref hash, unchecked((uint)move.Projectile.SpawnXRaw));
                    Hash(ref hash, unchecked((uint)move.Projectile.SpawnYRaw));
                    Hash(ref hash, (ulong)move.Projectile.SpeedRaw);
                    Hash(ref hash, (ulong)move.Projectile.LifetimeTicks);
                }
                Hash(ref hash, (ulong)move.HitboxCount);
                for (int box = 0; box < move.HitboxCount; box++)
                {
                    MoveHitbox hitbox = move.GetHitbox(box);
                    HashBox(ref hash, hitbox.Box);
                    Hash(ref hash, (ulong)hitbox.FrameStart);
                    Hash(ref hash, (ulong)hitbox.FrameEnd);
                    Hash(ref hash, (ulong)hitbox.Priority);
                    Hash(ref hash, (ulong)hitbox.Guard);
                    Hash(ref hash, (ulong)hitbox.HitIndex);
                }
                Hash(ref hash, (ulong)move.CancelRuleCount);
                for (int rule = 0; rule < move.CancelRuleCount; rule++)
                {
                    CancelRule cancel = move.GetCancelRule(rule);
                    Hash(ref hash, (ulong)cancel.FrameStart);
                    Hash(ref hash, (ulong)cancel.FrameEnd);
                    Hash(ref hash, (ulong)cancel.Conditions);
                    Hash(ref hash, (ulong)cancel.TargetCount);
                    for (int target = 0; target < cancel.TargetCount; target++)
                        HashText(ref hash, cancel.GetTargetSlot(target));
                }
                Hash(ref hash, (ulong)move.InvulnerabilityWindowCount);
                for (int window = 0; window < move.InvulnerabilityWindowCount; window++)
                {
                    InvulnerabilityWindow invulnerability = move.GetInvulnerabilityWindow(window);
                    Hash(ref hash, (ulong)invulnerability.FrameStart);
                    Hash(ref hash, (ulong)invulnerability.FrameEnd);
                    Hash(ref hash, (ulong)invulnerability.Mask);
                }
            }
            Hash(ref hash, (ulong)_slots.Length);
            for (int i = 0; i < _slots.Length; i++)
            {
                HashText(ref hash, _slots[i].Name);
                Hash(ref hash, (ulong)_slots[i].MoveId);
            }
            return hash;
        }

        private static void HashBox(ref ulong hash, CombatBox box)
        {
            Hash(ref hash, unchecked((uint)box.X));
            Hash(ref hash, unchecked((uint)box.Y));
            Hash(ref hash, (ulong)box.Width);
            Hash(ref hash, (ulong)box.Height);
        }

        private static void HashText(ref ulong hash, string value)
        {
            for (int i = 0; i < value.Length; i++) Hash(ref hash, value[i]);
            Hash(ref hash, 0UL);
        }

        private static void Hash(ref ulong hash, ulong value)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    hash ^= value & 0xFFUL;
                    hash *= 1099511628211UL;
                    value >>= 8;
                }
            }
        }
    }

    public readonly struct CombatContact
    {
        public readonly long Tick;
        public readonly PlayerId Attacker;
        public readonly int MoveId;
        public readonly ContactType Type;
        public readonly int Damage;
        public readonly int FrameAdvantage;
        public readonly int ComboHitCount;
        public readonly int ComboDamage;
        public readonly int DamageScalePermille;

        public CombatContact(long tick, PlayerId attacker, int moveId, ContactType type, int damage,
            int frameAdvantage, int comboHitCount = 0, int damageScalePermille = 1000,
            int comboDamage = 0)
        {
            Tick = tick;
            Attacker = attacker;
            MoveId = moveId;
            Type = type;
            Damage = damage;
            FrameAdvantage = frameAdvantage;
            ComboHitCount = comboHitCount;
            DamageScalePermille = damageScalePermille;
            ComboDamage = comboDamage;
        }
    }
}
