
using System;

namespace FG.Sim
{
    // =============================================
    // 1. PLAYER ID
    // =============================================

    public enum PlayerId : byte
    {
        P1 = 1,
        P2 = 2
    }

    // =============================================
    // 2. SIMULATION STATE
    // =============================================

    // Read-only view over a bounded timeline slot. Retain durable history with SaveState.
    public readonly struct SimulationState
    {
        private readonly ProjectileState[] _projectiles;
        private readonly SimEvent[] _events;

        public readonly long Tick;
        public readonly InputFrame P1Input;
        public readonly InputFrame P2Input;
        public readonly FighterState P1;
        public readonly FighterState P2;
        public readonly CombatContact LastContact;
        public int ProjectileCount { get; }
        public int EventCount { get; }
        public bool HasContact => LastContact.Type != ContactType.None;

        public Facing P1Facing => P1.Facing;
        public Facing P2Facing => P2.Facing;

        internal SimulationState(
            long tick,
            InputFrame p1Input,
            InputFrame p2Input,
            FighterState p1,
            FighterState p2,
            CombatContact lastContact,
            ProjectileState[] projectiles,
            int projectileCount,
            SimEvent[] events,
            int eventCount)
        {
            if (projectiles == null || projectileCount < 0 || projectileCount > projectiles.Length ||
                events == null || eventCount < 0 || eventCount > events.Length)
                throw new ArgumentOutOfRangeException(nameof(projectileCount));

            Tick = tick;
            P1Input = p1Input;
            P2Input = p2Input;
            P1 = p1;
            P2 = p2;
            LastContact = lastContact;
            _projectiles = projectiles;
            ProjectileCount = projectileCount;
            _events = events;
            EventCount = eventCount;
        }

        internal SimulationState WithInputs(InputFrame p1Input, InputFrame p2Input) =>
            new SimulationState(Tick, p1Input, p2Input, P1, P2, LastContact,
                _projectiles, ProjectileCount, _events, EventCount);

        internal SimulationState WithFighters(FighterState p1, FighterState p2) =>
            new SimulationState(Tick, P1Input, P2Input, p1, p2, LastContact,
                _projectiles, ProjectileCount, _events, EventCount);

        internal void CopyProjectilesTo(ProjectileState[] destination)
        {
            if (destination == null || destination.Length < ProjectileCount)
                throw new ArgumentException("Projectile destination is too small.", nameof(destination));
            Array.Copy(_projectiles, destination, ProjectileCount);
        }

        internal void CopyEventsTo(SimEvent[] destination)
        {
            if (destination == null || destination.Length < EventCount)
                throw new ArgumentException("Event destination is too small.", nameof(destination));
            Array.Copy(_events, destination, EventCount);
        }

        public ProjectileState GetProjectile(int index)
        {
            if (index < 0 || index >= ProjectileCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _projectiles[index];
        }

        public SimEvent GetEvent(int index)
        {
            if (index < 0 || index >= EventCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _events[index];
        }
    }

    public sealed class SimulationSnapshot
    {
        internal const int CurrentFormatVersion = 2;
        internal bool IsValid;
        internal int FormatVersion;
        internal ulong ConfigurationHash;
        internal InputFrame P1Input;
        internal InputFrame P2Input;
        internal FighterState P1;
        internal FighterState P2;
        internal CombatContact LastContact;
        internal int ProjectileCount;
        internal int EventCount;
        internal int P1HistoryNextWrite;
        internal int P1HistoryCount;
        internal int P2HistoryNextWrite;
        internal int P2HistoryCount;
        internal long P1BufferClock;
        internal long P2BufferClock;
        internal bool P1BufferFrozen;
        internal bool P2BufferFrozen;
        internal bool P1InfiniteHealth;
        internal bool P2InfiniteHealth;
        internal bool P1FullInvulnerability;
        internal bool P2FullInvulnerability;
        internal DashTap P1Tap;
        internal DashTap P2Tap;
        internal readonly ProjectileState[] Projectiles;
        internal readonly SimEvent[] Events;
        internal readonly InputHistoryEntry[] P1History;
        internal readonly InputHistoryEntry[] P2History;
        internal readonly BufferedInput[] P1BufferSlots;
        internal readonly BufferedInput[] P2BufferSlots;
        internal readonly bool[] P1BufferOccupied;
        internal readonly bool[] P2BufferOccupied;

        public long Tick { get; internal set; }

        internal SimulationSnapshot(int historyCapacity)
        {
            Projectiles = new ProjectileState[CharacterPackLimits.MaxProjectiles];
            Events = new SimEvent[CharacterPackLimits.MaxSimEventsPerTick];
            P1History = new InputHistoryEntry[historyCapacity];
            P2History = new InputHistoryEntry[historyCapacity];
            P1BufferSlots = new BufferedInput[InputBuffer.CommandCount];
            P2BufferSlots = new BufferedInput[InputBuffer.CommandCount];
            P1BufferOccupied = new bool[InputBuffer.CommandCount];
            P2BufferOccupied = new bool[InputBuffer.CommandCount];
        }

        internal void Capture(SimulationState state, InputHistory p1History, InputHistory p2History,
            InputBuffer p1Buffer, InputBuffer p2Buffer, DashTap p1Tap, DashTap p2Tap,
            bool p1InfiniteHealth, bool p2InfiniteHealth,
            bool p1FullInvulnerability, bool p2FullInvulnerability,
            ulong configurationHash)
        {
            Tick = state.Tick;
            P1Input = state.P1Input;
            P2Input = state.P2Input;
            P1 = state.P1;
            P2 = state.P2;
            LastContact = state.LastContact;
            ProjectileCount = state.ProjectileCount;
            EventCount = state.EventCount;
            state.CopyProjectilesTo(Projectiles);
            state.CopyEventsTo(Events);
            p1History.CopyStateTo(P1History, out P1HistoryNextWrite, out P1HistoryCount);
            p2History.CopyStateTo(P2History, out P2HistoryNextWrite, out P2HistoryCount);
            p1Buffer.CopyStateTo(P1BufferSlots, P1BufferOccupied,
                out P1BufferClock, out P1BufferFrozen);
            p2Buffer.CopyStateTo(P2BufferSlots, P2BufferOccupied,
                out P2BufferClock, out P2BufferFrozen);
            P1Tap = p1Tap;
            P2Tap = p2Tap;
            P1InfiniteHealth = p1InfiniteHealth;
            P2InfiniteHealth = p2InfiniteHealth;
            P1FullInvulnerability = p1FullInvulnerability;
            P2FullInvulnerability = p2FullInvulnerability;
            ConfigurationHash = configurationHash;
            FormatVersion = CurrentFormatVersion;
            IsValid = true;
        }

        internal void CopyFrom(SimulationSnapshot source)
        {
            Tick = source.Tick;
            P1Input = source.P1Input;
            P2Input = source.P2Input;
            P1 = source.P1;
            P2 = source.P2;
            LastContact = source.LastContact;
            ProjectileCount = source.ProjectileCount;
            EventCount = source.EventCount;
            P1HistoryNextWrite = source.P1HistoryNextWrite;
            P1HistoryCount = source.P1HistoryCount;
            P2HistoryNextWrite = source.P2HistoryNextWrite;
            P2HistoryCount = source.P2HistoryCount;
            P1BufferClock = source.P1BufferClock;
            P2BufferClock = source.P2BufferClock;
            P1BufferFrozen = source.P1BufferFrozen;
            P2BufferFrozen = source.P2BufferFrozen;
            P1Tap = source.P1Tap;
            P2Tap = source.P2Tap;
            P1InfiniteHealth = source.P1InfiniteHealth;
            P2InfiniteHealth = source.P2InfiniteHealth;
            P1FullInvulnerability = source.P1FullInvulnerability;
            P2FullInvulnerability = source.P2FullInvulnerability;
            ConfigurationHash = source.ConfigurationHash;
            FormatVersion = source.FormatVersion;
            Array.Copy(source.Projectiles, Projectiles, Projectiles.Length);
            Array.Copy(source.Events, Events, Events.Length);
            Array.Copy(source.P1History, P1History, P1History.Length);
            Array.Copy(source.P2History, P2History, P2History.Length);
            Array.Copy(source.P1BufferSlots, P1BufferSlots, P1BufferSlots.Length);
            Array.Copy(source.P2BufferSlots, P2BufferSlots, P2BufferSlots.Length);
            Array.Copy(source.P1BufferOccupied, P1BufferOccupied, P1BufferOccupied.Length);
            Array.Copy(source.P2BufferOccupied, P2BufferOccupied, P2BufferOccupied.Length);
            IsValid = source.IsValid;
        }

        internal SimulationState ToState() =>
            new SimulationState(Tick, P1Input, P2Input, P1, P2, LastContact,
                Projectiles, ProjectileCount, Events, EventCount);

        internal void Restore(InputHistory p1History, InputHistory p2History,
            InputBuffer p1Buffer, InputBuffer p2Buffer,
            out DashTap p1Tap, out DashTap p2Tap)
        {
            p1History.RestoreStateFrom(P1History, P1HistoryNextWrite, P1HistoryCount);
            p2History.RestoreStateFrom(P2History, P2HistoryNextWrite, P2HistoryCount);
            p1Buffer.RestoreStateFrom(P1BufferSlots, P1BufferOccupied,
                P1BufferClock, P1BufferFrozen);
            p2Buffer.RestoreStateFrom(P2BufferSlots, P2BufferOccupied,
                P2BufferClock, P2BufferFrozen);
            p1Tap = P1Tap;
            p2Tap = P2Tap;
        }
    }

    // =============================================
    // 3. SIMULATION
    // =============================================

    public sealed class Simulation
    {
        public const int RollbackWindowTicks = 16;
        private const int RollbackSlotCount = RollbackWindowTicks + 1;

        private SimulationState _state;
        private DashTap _p1Tap, _p2Tap;
        private readonly MobilitySettings _p1Air, _p2Air;
        private readonly CharacterDefinition _p1Character, _p2Character;
        private readonly SimulationSnapshot[] _rollbackFrames;
        private readonly ulong _configurationHash;
        private int _currentRollbackIndex;
        private bool _p1InfiniteHealth;
        private bool _p2InfiniteHealth;
        private bool _p1FullInvulnerability;
        private bool _p2FullInvulnerability;

        public MobilitySettings GetMobilitySettings(PlayerId player) => player switch
        {
            PlayerId.P1 => _p1Air,
            PlayerId.P2 => _p2Air,
            _ => throw new ArgumentOutOfRangeException(nameof(player))
        };

        private readonly InputHistory _p1History;
        private readonly InputHistory _p2History;

        private readonly InputBuffer _p1Buffer;
        private readonly InputBuffer _p2Buffer;

        private readonly FighterMovementSettings _p1Movement;
        private readonly FighterMovementSettings _p2Movement;

        // =========================================
        // 4. PUBLIC PROPERTIES
        // =========================================

        public SimulationState State => _state;

        public long CurrentTick => _state.Tick;

        public int HistoryCapacity =>
            _p1History.Capacity;

        // =========================================
        // 5. CONSTRUCTOR
        // =========================================

        
        public Simulation(
            Facing p1Facing = Facing.Right,
            Facing p2Facing = Facing.Left,
            int historyCapacity =
                InputHistory.DefaultCapacity,
            InputBufferSettings? p1BufferSettings = null,
            InputBufferSettings? p2BufferSettings = null,
            FighterMovementSettings? p1MovementSettings = null,
            FighterMovementSettings? p2MovementSettings = null,
            MobilitySettings? p1Mobility = null, MobilitySettings? p2Mobility = null,
            CharacterDefinition p1Character = null, CharacterDefinition p2Character = null)
        {
            // Validate facing.
            Numpad.ValidateFacing(p1Facing);
            Numpad.ValidateFacing(p2Facing);

            // =====================================
            // MOVEMENT SETTINGS
            // =====================================

            _p1Character = p1Character ?? CharacterDefinition.Default;
            _p2Character = p2Character ?? CharacterDefinition.Default;

            _p1Movement =
                p1MovementSettings ??
                _p1Character.Movement;

            _p2Movement =
                p2MovementSettings ??
                _p2Character.Movement;

            _p1Air = p1Mobility ?? _p1Character.Mobility;
            _p2Air = p2Mobility ?? _p2Character.Mobility;
            if (_p1Air.PreJumpTicks == 0) throw new ArgumentOutOfRangeException(nameof(p1Mobility));
            if (_p2Air.PreJumpTicks == 0) throw new ArgumentOutOfRangeException(nameof(p2Mobility));
            _p1Movement.Validate();
            _p2Movement.Validate();

            // =====================================
            // INPUT HISTORY
            // =====================================

            _p1History =
                new InputHistory(historyCapacity);

            _p2History =
                new InputHistory(historyCapacity);

            // =====================================
            // INPUT BUFFER
            // =====================================

            _p1Buffer = new InputBuffer(
                p1BufferSettings ??
                InputBufferSettings.Default
            );

            _p2Buffer = new InputBuffer(
                p2BufferSettings ??
                InputBufferSettings.Default
            );

            _configurationHash = ComputeConfigurationHash();
            _rollbackFrames = new SimulationSnapshot[RollbackSlotCount];
            for (int i = 0; i < _rollbackFrames.Length; i++)
                _rollbackFrames[i] = new SimulationSnapshot(historyCapacity);

            // =====================================
            // FIGHTER SPAWN
            // =====================================

            FighterState p1 = FighterState.Spawn(
                Fix.FromInt(-2),
                p1Facing,
                _p1Character.MaxHealth
            );

            FighterState p2 = FighterState.Spawn(
                Fix.FromInt(2),
                p2Facing,
                _p2Character.MaxHealth
            );

            // =====================================
            // INITIAL SNAPSHOT
            // =====================================

            _state = new SimulationState(
                0,
                InputFrame.Neutral,
                InputFrame.Neutral,
                p1,
                p2,
                default,
                _rollbackFrames[0].Projectiles,
                0,
                _rollbackFrames[0].Events,
                0
            );
            _rollbackFrames[0].Capture(_state, _p1History, _p2History,
                _p1Buffer, _p2Buffer, _p1Tap, _p2Tap,
                _p1InfiniteHealth, _p2InfiniteHealth,
                _p1FullInvulnerability, _p2FullInvulnerability, _configurationHash);
            _state = _rollbackFrames[0].ToState();
        }

        public SimulationSnapshot CreateSnapshot() =>
            new SimulationSnapshot(HistoryCapacity);

        public bool IsInfiniteHealthEnabled(PlayerId player) =>
            player == PlayerId.P1 ? _p1InfiniteHealth
                : player == PlayerId.P2 ? _p2InfiniteHealth
                : throw new ArgumentOutOfRangeException(nameof(player));

        public bool IsFullInvulnerabilityEnabled(PlayerId player) =>
            player == PlayerId.P1 ? _p1FullInvulnerability
                : player == PlayerId.P2 ? _p2FullInvulnerability
                : throw new ArgumentOutOfRangeException(nameof(player));

        public void SetInfiniteHealth(PlayerId player, bool enabled)
        {
            bool current = IsInfiniteHealthEnabled(player);
            if (current == enabled)
                return;

            if (player == PlayerId.P1)
                _p1InfiniteHealth = enabled;
            else
                _p2InfiniteHealth = enabled;

            if (enabled)
            {
                FighterState p1 = _state.P1;
                FighterState p2 = _state.P2;
                if (player == PlayerId.P1)
                    p1 = p1.WithHealth(_p1Character.MaxHealth);
                else
                    p2 = p2.WithHealth(_p2Character.MaxHealth);
                _state = _state.WithFighters(p1, p2);
            }
            CaptureCurrentFrame();
        }

        public void SetFullInvulnerability(PlayerId player, bool enabled)
        {
            bool current = IsFullInvulnerabilityEnabled(player);
            if (current == enabled)
                return;
            if (player == PlayerId.P1)
                _p1FullInvulnerability = enabled;
            else
                _p2FullInvulnerability = enabled;
            CaptureCurrentFrame();
        }

        public void SaveState(SimulationSnapshot destination)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            destination.Capture(_state, _p1History, _p2History,
                _p1Buffer, _p2Buffer, _p1Tap, _p2Tap,
                _p1InfiniteHealth, _p2InfiniteHealth,
                _p1FullInvulnerability, _p2FullInvulnerability, _configurationHash);
        }

        public void LoadState(SimulationSnapshot snapshot)
        {
            ValidateSnapshot(snapshot);
            int index = (int)(snapshot.Tick % RollbackSlotCount);
            for (int i = 0; i < _rollbackFrames.Length; i++)
                _rollbackFrames[i].IsValid = false;

            SimulationSnapshot destination = _rollbackFrames[index];
            destination.CopyFrom(snapshot);
            destination.Restore(_p1History, _p2History, _p1Buffer, _p2Buffer,
                out _p1Tap, out _p2Tap);
            _p1InfiniteHealth = destination.P1InfiniteHealth;
            _p2InfiniteHealth = destination.P2InfiniteHealth;
            _p1FullInvulnerability = destination.P1FullInvulnerability;
            _p2FullInvulnerability = destination.P2FullInvulnerability;
            _currentRollbackIndex = index;
            _state = destination.ToState();
        }

        public bool TryRestore(long tick)
        {
            if (tick < 0 || tick > CurrentTick || CurrentTick - tick > RollbackWindowTicks)
                return false;

            int index = (int)(tick % RollbackSlotCount);
            SimulationSnapshot snapshot = _rollbackFrames[index];
            if (!snapshot.IsValid || snapshot.Tick != tick ||
                snapshot.ConfigurationHash != _configurationHash)
                return false;

            snapshot.Restore(_p1History, _p2History, _p1Buffer, _p2Buffer,
                out _p1Tap, out _p2Tap);
            _p1InfiniteHealth = snapshot.P1InfiniteHealth;
            _p2InfiniteHealth = snapshot.P2InfiniteHealth;
            _p1FullInvulnerability = snapshot.P1FullInvulnerability;
            _p2FullInvulnerability = snapshot.P2FullInvulnerability;
            _currentRollbackIndex = index;
            _state = snapshot.ToState();
            for (int i = 0; i < _rollbackFrames.Length; i++)
                if (_rollbackFrames[i].Tick > tick)
                    _rollbackFrames[i].IsValid = false;
            return true;
        }

        public void Reset(Fix p1PositionX, Fix p2PositionX)
        {
            ValidateResetPositions(p1PositionX, p2PositionX);
            _p1History.Clear();
            _p2History.Clear();
            _p1Buffer.Reset();
            _p2Buffer.Reset();
            _p1Tap = _p2Tap = default;
            for (int i = 0; i < _rollbackFrames.Length; i++)
                _rollbackFrames[i].IsValid = false;

            Facing p1Facing = p1PositionX < p2PositionX ? Facing.Right : Facing.Left;
            Facing p2Facing = p1Facing == Facing.Right ? Facing.Left : Facing.Right;
            SimulationSnapshot initial = _rollbackFrames[0];
            _currentRollbackIndex = 0;
            _state = new SimulationState(0, InputFrame.Neutral, InputFrame.Neutral,
                FighterState.Spawn(p1PositionX, p1Facing, _p1Character.MaxHealth),
                FighterState.Spawn(p2PositionX, p2Facing, _p2Character.MaxHealth),
                default, initial.Projectiles, 0, initial.Events, 0);
            CaptureCurrentFrame();
            _state = initial.ToState();
        }

        private void ValidateResetPositions(Fix p1PositionX, Fix p2PositionX)
        {
            int p1Edge = TrainingStage.HalfWidth - (_p1Character.Pushbox.Width + 1) / 2;
            int p2Edge = TrainingStage.HalfWidth - (_p2Character.Pushbox.Width + 1) / 2;
            if (Math.Abs((long)p1PositionX.Raw) > p1Edge ||
                Math.Abs((long)p2PositionX.Raw) > p2Edge)
                throw new ArgumentOutOfRangeException(nameof(p1PositionX),
                    "Reset positions must keep both pushboxes inside the stage walls.");

            long separation = Math.Abs((long)p1PositionX.Raw - p2PositionX.Raw);
            int minimumSeparation = (_p1Character.Pushbox.Width + _p2Character.Pushbox.Width + 1) / 2;
            if (separation < minimumSeparation || separation > TrainingStage.MaxDistance)
                throw new ArgumentOutOfRangeException(nameof(p2PositionX),
                    "Reset positions must be separated without overlap and within MaxDistance.");
        }

        private void CaptureCurrentFrame()
        {
            _rollbackFrames[_currentRollbackIndex].Capture(_state,
                _p1History, _p2History, _p1Buffer, _p2Buffer, _p1Tap, _p2Tap,
                _p1InfiniteHealth, _p2InfiniteHealth,
                _p1FullInvulnerability, _p2FullInvulnerability, _configurationHash);
        }

        private void ValidateSnapshot(SimulationSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            if (!snapshot.IsValid || snapshot.FormatVersion != SimulationSnapshot.CurrentFormatVersion)
                throw new ArgumentException("Simulation snapshot is uninitialized or uses an unsupported format.", nameof(snapshot));
            if (snapshot.ConfigurationHash != _configurationHash ||
                snapshot.P1History.Length != HistoryCapacity ||
                snapshot.P2History.Length != HistoryCapacity)
                throw new ArgumentException("Simulation snapshot belongs to a different configuration.", nameof(snapshot));
            if (snapshot.Tick < 0 ||
                snapshot.ProjectileCount < 0 || snapshot.ProjectileCount > snapshot.Projectiles.Length ||
                snapshot.EventCount < 0 || snapshot.EventCount > snapshot.Events.Length)
                throw new ArgumentException("Simulation snapshot contains invalid bounded counts.", nameof(snapshot));
        }

        private ulong ComputeConfigurationHash()
        {
            ulong hash = 14695981039346656037UL;
            AddConfigurationValue(ref hash, _p1Character.DefinitionHash);
            AddConfigurationValue(ref hash, _p2Character.DefinitionHash);
            AddConfigurationValue(ref hash, (ulong)HistoryCapacity);
            AddMovementConfiguration(ref hash, _p1Movement);
            AddMovementConfiguration(ref hash, _p2Movement);
            AddMobilityConfiguration(ref hash, _p1Air);
            AddMobilityConfiguration(ref hash, _p2Air);
            AddBufferConfiguration(ref hash, _p1Buffer.Settings);
            AddBufferConfiguration(ref hash, _p2Buffer.Settings);
            return hash;
        }

        private static void AddMovementConfiguration(ref ulong hash, FighterMovementSettings settings)
        {
            AddConfigurationValue(ref hash, unchecked((uint)settings.ForwardWalkSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.BackwardWalkSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.GroundAcceleration.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.GroundDeceleration.Raw));
        }

        private static void AddMobilityConfiguration(ref ulong hash, MobilitySettings settings)
        {
            AddConfigurationValue(ref hash, (ulong)settings.PreJumpTicks);
            AddConfigurationValue(ref hash, (ulong)settings.LandingTicks);
            AddConfigurationValue(ref hash, (ulong)settings.TapWindow);
            AddConfigurationValue(ref hash, (ulong)settings.DashTicks);
            AddConfigurationValue(ref hash, (ulong)settings.BackDashTicks);
            AddConfigurationValue(ref hash, (ulong)settings.AirDashTicks);
            AddConfigurationValue(ref hash, (ulong)settings.MaxAirDashes);
            AddConfigurationValue(ref hash, unchecked((uint)settings.JumpSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.AirSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.Gravity.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.DashSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.BackDashSpeed.Raw));
            AddConfigurationValue(ref hash, unchecked((uint)settings.AirDashSpeed.Raw));
        }

        private static void AddBufferConfiguration(ref ulong hash, InputBufferSettings settings)
        {
            AddConfigurationValue(ref hash, (ulong)settings.NormalTicks);
            AddConfigurationValue(ref hash, (ulong)settings.JumpTicks);
            AddConfigurationValue(ref hash, (ulong)settings.DashTicks);
        }

        private static void AddConfigurationValue(ref ulong hash, ulong value)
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


        // =========================================
        // 6. OFFICIAL SIMULATION STEP
        // =========================================

        public void Step(
            InputFrame inputP1,
            InputFrame inputP2)
        {
            // Cả hai Facing đều được xác định
            // từ cùng một snapshot đầu tick.

            FighterState previousP1 = _state.P1;
            FighterState previousP2 = _state.P2;

            Facing p1Facing =
                FighterFsm.FacingToward(
                    previousP1.PositionX,
                    previousP2.PositionX,
                    previousP1.Facing
                );

            Facing p2Facing =
                FighterFsm.FacingToward(
                    previousP2.PositionX,
                    previousP1.PositionX,
                    previousP2.Facing
                );

            StepInternal(
                inputP1,
                inputP2,
                p1Facing,
                p2Facing
            );
        }

        // =========================================
        // 7. LEGACY DEBUG / TEST API
        // =========================================

        /// <summary>
        /// Chỉ dùng cho test Facing từ M1.
        /// Runner không còn sử dụng API này.
        /// </summary>
        public void StepWithFacing(
            InputFrame inputP1,
            InputFrame inputP2,
            Facing p1Facing,
            Facing p2Facing)
        {
            StepInternal(
                inputP1,
                inputP2,
                p1Facing,
                p2Facing
            );
        }

        // =========================================
        // 8. INTERNAL SIMULATION PIPELINE
        // =========================================

        private void StepInternal(
            InputFrame inputP1,
            InputFrame inputP2,
            Facing p1Facing,
            Facing p2Facing)
        {
            Numpad.ValidateFacing(p1Facing);
            Numpad.ValidateFacing(p2Facing);

            long nextTick =
                checked(_state.Tick + 1);

            FighterState p1 =
                _state.P1.WithFacing(p1Facing);

            FighterState p2 =
                _state.P2.WithFacing(p2Facing);

            // -------------------------------------
            // PHASE 1: INPUT HISTORY
            // -------------------------------------

            _p1History.Record(
                nextTick,
                inputP1,
                p1.Facing
            );

            _p2History.Record(
                nextTick,
                inputP2,
                p2.Facing
            );

            // -------------------------------------
            // PHASE 1B: INPUT BUFFER
            // -------------------------------------

            // Hitstop chưa được triển khai.
            bool p1Hitstop = p1.HitstopRemaining > 0;
            bool p2Hitstop = p2.HitstopRemaining > 0;
            _p1Buffer.Advance(frozen: p1Hitstop);
            _p2Buffer.Advance(frozen: p2Hitstop);

            int? p1AttackWindow = GetReversalBufferWindow(p1, _p1Character);
            int? p2AttackWindow = GetReversalBufferWindow(p2, _p2Character);
            _p1Buffer.CaptureFrame(inputP1, nextTick, p1AttackWindow);
            _p2Buffer.CaptureFrame(inputP2, nextTick, p2AttackWindow);

            // -------------------------------------
            // PHASE 2: HITSTOP
            // M4
            // -------------------------------------

            // -------------------------------------
            // PHASE 3: FIGHTER FSM
            // M2 - Bước 7
            // -------------------------------------

            _p1Tap.Capture(inputP1, _state.P1Input, p1Facing, nextTick, _p1Air.TapWindow, _p1Buffer);
            _p2Tap.Capture(inputP2, _state.P2Input, p2Facing, nextTick, _p2Air.TapWindow, _p2Buffer);

            FighterState nextP1 = p1Hitstop
                ? p1.WithHitstopRemaining(p1.HitstopRemaining - 1)
                : FighterFsm.Resolve(
                    p1, inputP1, _p1Buffer, _p1History, _p1Character, _p1Air, nextTick);

            FighterState nextP2 = p2Hitstop
                ? p2.WithHitstopRemaining(p2.HitstopRemaining - 1)
                : FighterFsm.Resolve(
                    p2, inputP2, _p2Buffer, _p2History, _p2Character, _p2Air, nextTick);

            
            // -------------------------------------
            // PHASE 4: MOVEMENT
            // M2 - Bước 8
            // -------------------------------------

            if (!p1Hitstop)
                nextP1 = FighterMovement.Integrate(nextP1, _p1Movement, _p1Air);
            if (!p2Hitstop)
                nextP2 = FighterMovement.Integrate(nextP2, _p2Movement, _p2Air);


            // -------------------------------------
            // PHASE 5: PUSHBOX / STAGE BOUNDS
            // M2 - Bước 11
            // -------------------------------------

            // -------------------------------------
            TrainingStage.Resolve(p1, p2, _p1Character.Pushbox, _p2Character.Pushbox, ref nextP1, ref nextP2);

            int frameIndex = (int)(nextTick % RollbackSlotCount);
            SimulationSnapshot frame = _rollbackFrames[frameIndex];
            ProjectileState[] projectiles = frame.Projectiles;
            int projectileCount = _state.ProjectileCount;
            _state.CopyProjectilesTo(projectiles);
            SimEvent[] events = frame.Events;
            int eventCount = 0;
            EmitMoveStartedEvents(_state.P1, nextP1, PlayerId.P1, _p1Character,
                nextTick, events, ref eventCount);
            EmitMoveStartedEvents(_state.P2, nextP2, PlayerId.P2, _p2Character,
                nextTick, events, ref eventCount);
            if (!p1Hitstop && !p2Hitstop)
            {
                TrySpawnProjectile(ref nextP1, PlayerId.P1, _p1Character, nextTick,
                    projectiles, ref projectileCount, events, ref eventCount);
                TrySpawnProjectile(ref nextP2, PlayerId.P2, _p2Character, nextTick,
                    projectiles, ref projectileCount, events, ref eventCount);
            }

            // Contact resolution reads the same post-movement snapshot for both players.
            CombatContact contactThisTick = ResolveCombat(nextTick, inputP1, inputP2,
                ref nextP1, ref nextP2, events, ref eventCount);
            EmitContactEvents(contactThisTick, events, ref eventCount);
            if (contactThisTick.Type == ContactType.None && !p1Hitstop && !p2Hitstop)
                contactThisTick = ResolveProjectiles(nextTick, inputP1, inputP2, ref nextP1, ref nextP2,
                    projectiles, ref projectileCount, events, ref eventCount);
            else if (!p1Hitstop && !p2Hitstop)
                AdvanceProjectiles(nextTick, projectiles, ref projectileCount, events, ref eventCount);

            EmitCombatStateEvents(_state.P1, nextP1, PlayerId.P1, inputP1, nextTick,
                _p1Character, events, ref eventCount);
            EmitCombatStateEvents(_state.P2, nextP2, PlayerId.P2, inputP2, nextTick,
                _p2Character, events, ref eventCount);

            CombatContact lastContact = contactThisTick.Type == ContactType.None
                ? _state.LastContact
                : contactThisTick;
            TrainingStage.Resolve(nextP1, nextP2, _p1Character.Pushbox, _p2Character.Pushbox, ref nextP1, ref nextP2);

            // -------------------------------------
            // PHASE 8B: RULE ENGINE
            // M7
            // -------------------------------------

            // -------------------------------------
            // PHASE 9: CAMERA CONSTRAINTS
            // M2 - Bước 13
            // -------------------------------------

            // -------------------------------------
            // PHASE 10: GAME EVENTS
            // -------------------------------------

            // Commit cả hai fighter cùng lúc.
            SimulationState nextState = new SimulationState(
                nextTick,
                inputP1,
                inputP2,
                nextP1,
                nextP2,
                lastContact,
                projectiles,
                projectileCount,
                events,
                eventCount
            );
            frame.Capture(nextState, _p1History, _p2History,
                _p1Buffer, _p2Buffer, _p1Tap, _p2Tap,
                _p1InfiniteHealth, _p2InfiniteHealth,
                _p1FullInvulnerability, _p2FullInvulnerability, _configurationHash);
            _currentRollbackIndex = frameIndex;
            _state = frame.ToState();
        }

        private static void TrySpawnProjectile(ref FighterState fighter, PlayerId owner,
            CharacterDefinition character, long tick, ProjectileState[] projectiles, ref int projectileCount,
            SimEvent[] events, ref int eventCount)
        {
            if (fighter.StateId != FighterStateId.Attack || fighter.ProjectileSpawned ||
                !character.TryGetMove(fighter.ActiveMoveId, out MoveDefinition move) ||
                !move.HasProjectile || fighter.StateFrame + 1 != move.Projectile.SpawnFrame)
                return;
            if (projectileCount >= projectiles.Length)
                throw new InvalidOperationException("The active projectile count exceeded the simulation limit.");

            ProjectileDefinition settings = move.Projectile;
            Fix x = fighter.PositionX + Fix.FromRaw(settings.SpawnXRaw * (int)fighter.Facing);
            Fix y = fighter.PositionY + Fix.FromRaw(settings.SpawnYRaw);
            Fix velocityX = Fix.FromRaw(settings.SpeedRaw * (int)fighter.Facing);
            int hitIndex = move.GetHitbox(0).HitIndex;
            projectiles[projectileCount++] = new ProjectileState(owner, move.Id, hitIndex,
                x, y, velocityX, settings.LifetimeTicks);
            fighter = fighter.WithProjectileSpawned();
            EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ProjectileSpawned,
                owner, Opponent(owner), move.Id, 0, hitIndex));
        }

        private static void EmitMoveStartedEvents(FighterState previous, FighterState current,
            PlayerId player, CharacterDefinition character, long tick, SimEvent[] events, ref int eventCount)
        {
            if (current.StateId != FighterStateId.Attack || current.ActiveMoveStartTick != tick ||
                previous.StateId == FighterStateId.Attack && previous.ActiveMoveId == current.ActiveMoveId ||
                !character.TryGetMove(current.ActiveMoveId, out MoveDefinition move))
                return;
            EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.MoveStarted,
                player, Opponent(player), move.Id));
            if (move.Type == MoveType.Throw)
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ThrowStarted,
                    player, Opponent(player), move.Id));
        }

        private CombatContact ResolveProjectiles(long tick, InputFrame inputP1, InputFrame inputP2,
            ref FighterState p1, ref FighterState p2, ProjectileState[] projectiles,
            ref int projectileCount, SimEvent[] events, ref int eventCount)
        {
            int write = 0;
            CombatContact contact = default;
            for (int i = 0; i < projectileCount; i++)
            {
                ProjectileState projectile = projectiles[i];
                CharacterDefinition ownerCharacter = projectile.Owner == PlayerId.P1 ? _p1Character : _p2Character;
                CharacterDefinition defenderCharacter = projectile.Owner == PlayerId.P1 ? _p2Character : _p1Character;
                FighterState defender = projectile.Owner == PlayerId.P1 ? p2 : p1;
                InputFrame defenderInput = projectile.Owner == PlayerId.P1 ? inputP2 : inputP1;
                if (!ownerCharacter.TryGetMove(projectile.MoveId, out MoveDefinition move))
                    throw new InvalidOperationException($"Projectile references unknown move ID {projectile.MoveId}.");
                MoveHitbox hitbox = FindProjectileHitbox(move, projectile.HitIndex);
                Facing projectileFacing = projectile.VelocityX >= Fix.Zero ? Facing.Right : Facing.Left;
                bool overlaps = false;
                if (contact.Type == ContactType.None &&
                    CanHitTarget(defender, move, defenderCharacter.ComboRules) &&
                    !IsInvulnerable(Opponent(projectile.Owner), defender,
                        defenderCharacter, move.Type, projectile: true))
                {
                    for (int hurt = 0; hurt < defenderCharacter.HurtboxCount; hurt++)
                    {
                        if (hitbox.Box.Overlaps(projectile.PositionX, projectile.PositionY, projectileFacing,
                                defenderCharacter.GetHurtbox(hurt), defender.PositionX, defender.PositionY, defender.Facing))
                        {
                            overlaps = true;
                            break;
                        }
                    }
                }

                if (overlaps)
                {
                    bool blocked = CanEnterGuard(defender.StateId) &&
                        IsGuarding(defenderInput, defender.Facing, hitbox.Guard);
                    if (projectile.Owner == PlayerId.P1)
                    {
                        p2 = ApplyIncomingContact(p2, move, blocked, ContactType.ProjectileHit,
                            PlayerId.P1, projectileFacing, _p2Character);
                        p1 = p1.WithHitstopRemaining(blocked ? move.Blockstop : move.Hitstop);
                    }
                    else
                    {
                        p1 = ApplyIncomingContact(p1, move, blocked, ContactType.ProjectileHit,
                            PlayerId.P2, projectileFacing, _p1Character);
                        p2 = p2.WithHitstopRemaining(blocked ? move.Blockstop : move.Hitstop);
                    }
                    FighterState hitTarget = projectile.Owner == PlayerId.P1 ? p2 : p1;
                    contact = BuildProjectileContact(tick, projectile.Owner, move, blocked,
                        hitTarget, defenderCharacter);
                    int damage = contact.Damage;
                    EmitEvent(events, ref eventCount, new SimEvent(tick,
                        blocked ? SimEventType.HitBlocked : SimEventType.ProjectileHit,
                        projectile.Owner, Opponent(projectile.Owner), move.Id, damage, projectile.HitIndex,
                        contact.ComboHitCount, contact.ComboDamage, contact.DamageScalePermille));
                    if (!blocked)
                        EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.DamageTaken,
                            projectile.Owner, Opponent(projectile.Owner), move.Id, damage, projectile.HitIndex,
                            contact.ComboHitCount, contact.ComboDamage, contact.DamageScalePermille));
                    continue;
                }

                if (!projectile.TryAdvance(out ProjectileState advanced))
                {
                    EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ProjectileExpired,
                        projectile.Owner, Opponent(projectile.Owner), projectile.MoveId, 0, projectile.HitIndex));
                    continue;
                }
                projectiles[write++] = advanced;
            }
            projectileCount = write;
            return contact;
        }

        private static void AdvanceProjectiles(long tick, ProjectileState[] projectiles,
            ref int projectileCount, SimEvent[] events, ref int eventCount)
        {
            int write = 0;
            for (int i = 0; i < projectileCount; i++)
            {
                ProjectileState projectile = projectiles[i];
                if (!projectile.TryAdvance(out ProjectileState advanced))
                {
                    EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ProjectileExpired,
                        projectile.Owner, Opponent(projectile.Owner), projectile.MoveId, 0, projectile.HitIndex));
                    continue;
                }
                projectiles[write++] = advanced;
            }
            projectileCount = write;
        }

        private static MoveHitbox FindProjectileHitbox(MoveDefinition move, int hitIndex)
        {
            for (int i = 0; i < move.HitboxCount; i++)
                if (move.GetHitbox(i).HitIndex == hitIndex)
                    return move.GetHitbox(i);
            throw new InvalidOperationException($"Projectile move '{move.Key}' has no hitbox {hitIndex}.");
        }

        private bool IsInvulnerable(PlayerId defenderPlayer, FighterState fighter,
            CharacterDefinition character, MoveType incomingType, bool projectile)
        {
            if (IsFullInvulnerabilityEnabled(defenderPlayer))
                return true;
            if (incomingType == MoveType.Throw &&
                fighter.StateId == FighterStateId.Wakeup &&
                fighter.StateFrame < character.ComboRules.WakeupThrowInvulnerabilityTicks)
                return true;

            if (fighter.StateId != FighterStateId.Attack ||
                !character.TryGetMove(fighter.ActiveMoveId, out MoveDefinition defensiveMove))
                return false;
            InvulnerabilityMask mask = incomingType == MoveType.Throw
                ? InvulnerabilityMask.Throw
                : projectile || incomingType == MoveType.Projectile
                    ? InvulnerabilityMask.Projectile
                    : InvulnerabilityMask.Strike;
            return defensiveMove.IsInvulnerable(fighter.StateFrame + 1, mask, fighter.IsAirborne);
        }

        private static void EmitContactEvents(CombatContact contact, SimEvent[] events, ref int eventCount)
        {
            if (contact.Type == ContactType.None)
                return;
            if (contact.Type == ContactType.Clash)
                return;
            PlayerId target = Opponent(contact.Attacker);
            SimEventType eventType = contact.Type == ContactType.Block
                ? SimEventType.HitBlocked
                : contact.Type == ContactType.ThrowTech ? SimEventType.ThrowTech
                : contact.Type == ContactType.Clash ? SimEventType.Clash
                : contact.Type == ContactType.Throw ? SimEventType.ThrowSuccess
                : SimEventType.HitLanded;
            EmitEvent(events, ref eventCount, new SimEvent(contact.Tick, eventType,
                contact.Attacker, target, contact.MoveId, contact.Damage, -1,
                contact.ComboHitCount, contact.ComboDamage, contact.DamageScalePermille));
            if (contact.Damage > 0)
                EmitEvent(events, ref eventCount, new SimEvent(contact.Tick, SimEventType.DamageTaken,
                    contact.Attacker, target, contact.MoveId, contact.Damage, -1,
                    contact.ComboHitCount, contact.ComboDamage, contact.DamageScalePermille));
        }

        private static void EmitEvent(SimEvent[] events, ref int count, SimEvent simEvent)
        {
            if (count >= events.Length)
                throw new InvalidOperationException("The simulation event count exceeded its per-tick limit.");
            events[count++] = simEvent;
        }

        private static int? GetReversalBufferWindow(FighterState fighter, CharacterDefinition character)
        {
            ComboRules rules = character.ComboRules;
            bool windowOpen = fighter.StateId == FighterStateId.Wakeup ||
                fighter.StateId == FighterStateId.Knockdown &&
                fighter.StunRemaining <= rules.ReversalBufferTicks + rules.WakeupTicks;
            return windowOpen ? rules.ReversalBufferTicks : (int?)null;
        }

        private static void EmitCombatStateEvents(FighterState previous, FighterState current,
            PlayerId player, InputFrame input, long tick, CharacterDefinition character,
            SimEvent[] events, ref int eventCount)
        {
            if (previous.CombatData.ComboActive &&
                (!current.CombatData.ComboActive || previous.CombatData.ComboOwner != current.CombatData.ComboOwner))
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ComboEnded,
                    previous.CombatData.ComboOwner, player, -1,
                    comboHitCount: previous.CombatData.ComboHitCount,
                    comboDamage: previous.CombatData.ComboDamage));

            if (previous.StateId != FighterStateId.Knockdown && current.StateId == FighterStateId.Knockdown)
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.KnockdownStarted,
                    player, Opponent(player), -1));

            if (previous.StateId == FighterStateId.Knockdown &&
                current.StateId == FighterStateId.Knockdown &&
                previous.CombatData.QuickRiseAvailable && !current.CombatData.QuickRiseAvailable &&
                input.WasPressed(InputButtons.Up))
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.QuickRise,
                    player, Opponent(player), -1));

            if (previous.StateId == FighterStateId.Knockdown && current.StateId == FighterStateId.Wakeup)
            {
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.WakeupStarted,
                    player, Opponent(player), -1));
            }

            if (previous.StateId == FighterStateId.Wakeup &&
                current.StateId == FighterStateId.Attack && current.ActiveMoveStartTick == tick &&
                character.TryGetMove(current.ActiveMoveId, out MoveDefinition reversal) && reversal.IsReversal)
                EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.ReversalStarted,
                    player, Opponent(player), reversal.Id));
        }

        private static PlayerId Opponent(PlayerId player) =>
            player == PlayerId.P1 ? PlayerId.P2 : PlayerId.P1;

        private CombatContact ResolveCombat(long tick, InputFrame inputP1, InputFrame inputP2,
            ref FighterState p1, ref FighterState p2, SimEvent[] events, ref int eventCount)
        {
            bool clash = ResolveClash(tick, ref p1, ref p2, events, ref eventCount,
                out CombatContact clashContact);
            if (clash && clashContact.Type == ContactType.Clash &&
                p1.StateId != FighterStateId.Attack && p2.StateId != FighterStateId.Attack)
                return clashContact;

            bool p1Contact = TryGetContact(tick, p1, p2, inputP2, _p1Character, _p2Character,
                _p2History, PlayerId.P2, out MoveDefinition p1Move, out MoveHitbox p1Hitbox,
                out ContactType p1Type, out bool p1Blocked);
            bool p2Contact = TryGetContact(tick, p2, p1, inputP1, _p2Character, _p1Character,
                _p1History, PlayerId.P1, out MoveDefinition p2Move, out MoveHitbox p2Hitbox,
                out ContactType p2Type, out bool p2Blocked);

            if (!p1Contact && !p2Contact)
                return clash ? clashContact : default;

            FighterState originalP1 = p1;
            FighterState originalP2 = p2;
            if (p1Contact && p2Contact && IsThrowContact(p1Type) && !IsThrowContact(p2Type))
            {
                p1 = ApplyIncomingContact(originalP1, p2Move, p2Blocked, p2Type,
                    PlayerId.P2, originalP2.Facing, _p1Character);
                p2 = originalP2.WithHitboxRegistered(p2Hitbox.HitIndex)
                    .WithMoveOutcome(GetOutcome(p2Type, p2Blocked))
                    .WithHitstopRemaining(p2Blocked ? p2Move.Blockstop : p2Move.Hitstop);
                return BuildCombatContact(tick, PlayerId.P2, originalP2, p2Move, p2Type,
                    p2Blocked, p1, _p1Character);
            }
            if (p1Contact && p2Contact && IsThrowContact(p2Type) && !IsThrowContact(p1Type))
            {
                p2 = ApplyIncomingContact(originalP2, p1Move, p1Blocked, p1Type,
                    PlayerId.P1, originalP1.Facing, _p2Character);
                p1 = originalP1.WithHitboxRegistered(p1Hitbox.HitIndex)
                    .WithMoveOutcome(GetOutcome(p1Type, p1Blocked))
                    .WithHitstopRemaining(p1Blocked ? p1Move.Blockstop : p1Move.Hitstop);
                return BuildCombatContact(tick, PlayerId.P1, originalP1, p1Move, p1Type,
                    p1Blocked, p2, _p2Character);
            }
            if (p1Contact && p1Type == ContactType.ThrowTech)
            {
                int separation = originalP1.PositionX <= originalP2.PositionX ? 1 : -1;
                Fix push = Fix.FromRaw(p1Move.PushbackHit);
                p1 = originalP1.FinishMove(originalP1.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithKinematics(originalP1.PositionX - push * separation, originalP1.PositionY,
                        originalP1.VelocityX, originalP1.VelocityY);
                p2 = originalP2.FinishMove(originalP2.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithKinematics(originalP2.PositionX + push * separation, originalP2.PositionY,
                        originalP2.VelocityX, originalP2.VelocityY);
                return BuildCombatContact(tick, PlayerId.P1, originalP1, p1Move, p1Type,
                    false, p2, _p2Character);
            }
            if (p2Contact && p2Type == ContactType.ThrowTech)
            {
                int separation = originalP1.PositionX <= originalP2.PositionX ? 1 : -1;
                Fix push = Fix.FromRaw(p2Move.PushbackHit);
                p1 = originalP1.FinishMove(originalP1.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithKinematics(originalP1.PositionX - push * separation, originalP1.PositionY,
                        originalP1.VelocityX, originalP1.VelocityY);
                p2 = originalP2.FinishMove(originalP2.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithKinematics(originalP2.PositionX + push * separation, originalP2.PositionY,
                        originalP2.VelocityX, originalP2.VelocityY);
                return BuildCombatContact(tick, PlayerId.P2, originalP2, p2Move, p2Type,
                    false, p1, _p1Character);
            }
            if (p1Contact && p2Contact)
            {
                p1 = ApplyIncomingContact(originalP1, p2Move, p2Blocked, p2Type,
                    PlayerId.P2, originalP2.Facing, _p1Character);
                p2 = ApplyIncomingContact(originalP2, p1Move, p1Blocked, p1Type,
                    PlayerId.P1, originalP1.Facing, _p2Character);
            }
            else if (p1Contact)
            {
                p1 = originalP1.WithHitboxRegistered(p1Hitbox.HitIndex)
                    .WithMoveOutcome(GetOutcome(p1Type, p1Blocked))
                    .WithHitstopRemaining(p1Blocked ? p1Move.Blockstop : p1Move.Hitstop);
                p2 = ApplyIncomingContact(originalP2, p1Move, p1Blocked, p1Type,
                    PlayerId.P1, originalP1.Facing, _p2Character);
            }
            else
            {
                p2 = originalP2.WithHitboxRegistered(p2Hitbox.HitIndex)
                    .WithMoveOutcome(GetOutcome(p2Type, p2Blocked))
                    .WithHitstopRemaining(p2Blocked ? p2Move.Blockstop : p2Move.Hitstop);
                p1 = ApplyIncomingContact(originalP1, p2Move, p2Blocked, p2Type,
                    PlayerId.P2, originalP2.Facing, _p1Character);
            }

            if (p1Contact)
                return BuildCombatContact(tick, PlayerId.P1, originalP1, p1Move, p1Type,
                    p1Blocked, p2, _p2Character);
            return BuildCombatContact(tick, PlayerId.P2, originalP2, p2Move, p2Type,
                p2Blocked, p1, _p1Character);
        }

        private FighterState ApplyIncomingContact(FighterState defender, MoveDefinition move, bool blocked,
            ContactType contactType, PlayerId attacker, Facing attackerFacing, CharacterDefinition defenderCharacter)
        {
            if (blocked)
                return defender.ApplyContact(0, move.Blockstun, FighterStateId.Blockstun,
                    Fix.FromRaw(move.PushbackBlock), move.Blockstop);

            ComboRules rules = defenderCharacter.ComboRules;
            FighterCombatData previous = defender.CombatData;
            bool hitKnockdown = defender.StateId == FighterStateId.Knockdown;
            bool continuesCombo = previous.ComboActive && previous.ComboOwner == attacker;
            int hitIndex = continuesCombo ? previous.ComboHitCount : 0;
            if (hitIndex >= ComboRules.MaxComboHits)
                return defender;

            int damageScale = rules.GetDamageScalePermille(hitIndex, move.ComboScalingPermille);
            int stunScale = rules.GetHitstunScalePermille(hitIndex);
            int damage = Math.Max(1, (int)((long)move.Damage * damageScale / 1000));
            int stun = Math.Max(1, (int)((long)move.Hitstun * stunScale / 1000));
            int comboHitCount = hitIndex + 1;
            int comboDamage = checked((continuesCombo ? previous.ComboDamage : 0) + damage);

            int juggleRemaining = continuesCombo
                ? previous.JuggleBudgetRemaining
                : rules.JuggleBudget;
            int otgHitsTaken = previous.OtgHitsTaken;
            if (hitKnockdown)
                otgHitsTaken++;
            else if (!continuesCombo)
                otgHitsTaken = 0;
            bool forcedKnockdown = false;
            if (defender.IsAirborne)
            {
                if (move.JuggleCost > juggleRemaining)
                {
                    juggleRemaining = 0;
                    forcedKnockdown = true;
                }
                else
                {
                    juggleRemaining -= move.JuggleCost;
                    forcedKnockdown = move.JuggleCost > 0 && juggleRemaining == 0;
                }
            }
            else if (move.HasLaunch)
            {
                juggleRemaining = rules.JuggleBudget;
            }

            int gravityScale = rules.GetJuggleGravityScalePermille(
                rules.JuggleBudget - juggleRemaining);
            FighterCombatData nextCombat = previous.WithCombo(true, attacker, comboHitCount,
                comboDamage, juggleRemaining, gravityScale, otgHitsTaken);
            int pushbackRaw = move.PushbackHit;
            FighterState next = defender.ApplyContact(damage, stun,
                contactType == ContactType.Throw ? FighterStateId.Thrown : FighterStateId.Hitstun,
                Fix.FromRaw(pushbackRaw), move.Hitstop);
            if (IsInfiniteHealthEnabled(Opponent(attacker)))
                next = next.WithHealth(defenderCharacter.MaxHealth);
            next = next.WithCombatData(nextCombat);

            if (move.HasLaunch)
            {
                next = next.WithLaunch(
                    Fix.FromRaw(move.LaunchVelocityXRaw * (int)attackerFacing),
                    Fix.FromRaw(move.LaunchVelocityYRaw));
                if (move.Knockdown != KnockdownType.None)
                    next = next.WithPendingKnockdown(move.Knockdown,
                        rules.GetKnockdownTicks(move.Knockdown));
            }
            else if (move.Knockdown != KnockdownType.None)
            {
                int recovery = rules.GetKnockdownTicks(move.Knockdown);
                next = defender.IsAirborne
                    ? next.WithPendingKnockdown(move.Knockdown, recovery)
                    : next.WithKnockdown(move.Knockdown, recovery,
                        move.Knockdown == KnockdownType.Soft);
            }

            if (forcedKnockdown || comboHitCount >= ComboRules.MaxComboHits)
            {
                KnockdownType type = move.Knockdown == KnockdownType.None
                    ? KnockdownType.Soft
                    : move.Knockdown;
                int recovery = rules.GetKnockdownTicks(type);
                next = defender.IsAirborne
                    ? next.WithPendingKnockdown(type, recovery)
                    : next.WithKnockdown(type, recovery, type == KnockdownType.Soft);
            }
            return next;
        }

        private static CombatContact BuildCombatContact(long tick, PlayerId attacker, FighterState fighter,
            MoveDefinition move, ContactType contactType, bool blocked, FighterState defender,
            CharacterDefinition defenderCharacter)
        {
            if (contactType == ContactType.ThrowTech)
                return new CombatContact(tick, attacker, move.Id, contactType, 0, 0);
            int remainingAttackFrames = Math.Max(0, move.TotalFrames - fighter.StateFrame - 1);
            int comboHitCount = defender.CombatData.ComboHitCount;
            int comboHitIndex = Math.Max(0, comboHitCount - 1);
            int damageScale = blocked || comboHitCount == 0
                ? 1000
                : defenderCharacter.ComboRules.GetDamageScalePermille(comboHitIndex, move.ComboScalingPermille);
            int defenderStun = blocked ? move.Blockstun :
                Math.Max(1, (int)((long)move.Hitstun *
                    defenderCharacter.ComboRules.GetHitstunScalePermille(comboHitIndex) / 1000));
            return new CombatContact(tick, attacker, move.Id,
                blocked ? ContactType.Block : contactType,
                blocked ? 0 : Math.Max(1, (int)((long)move.Damage * damageScale / 1000)),
                defenderStun - remainingAttackFrames,
                comboHitCount,
                damageScale,
                defender.CombatData.ComboDamage);
        }

        private static CombatContact BuildProjectileContact(long tick, PlayerId attacker, MoveDefinition move,
            bool blocked, FighterState defender, CharacterDefinition defenderCharacter)
        {
            int comboHitCount = defender.CombatData.ComboHitCount;
            int hitIndex = Math.Max(0, comboHitCount - 1);
            int scale = blocked || comboHitCount == 0 ? 1000 :
                defenderCharacter.ComboRules.GetDamageScalePermille(hitIndex, move.ComboScalingPermille);
            int damage = blocked ? 0 : Math.Max(1, (int)((long)move.Damage * scale / 1000));
            int stun = blocked ? move.Blockstun :
                Math.Max(1, (int)((long)move.Hitstun *
                    defenderCharacter.ComboRules.GetHitstunScalePermille(hitIndex) / 1000));
            return new CombatContact(tick, attacker, move.Id,
                blocked ? ContactType.Block : ContactType.ProjectileHit,
                damage, stun, comboHitCount, scale, defender.CombatData.ComboDamage);
        }

        private bool TryGetContact(long tick, FighterState attacker, FighterState defender, InputFrame defenderInput,
            CharacterDefinition attackerCharacter, CharacterDefinition defenderCharacter,
            InputHistory defenderHistory, PlayerId defenderPlayer, out MoveDefinition move, out MoveHitbox hitbox,
            out ContactType contactType, out bool blocked)
        {
            move = null;
            hitbox = default;
            contactType = ContactType.Hit;
            blocked = false;
            if (attacker.HitstopRemaining > 0 || attacker.StateId != FighterStateId.Attack ||
                !attackerCharacter.TryGetMove(attacker.ActiveMoveId, out MoveDefinition activeMove) ||
                activeMove.Type == MoveType.Projectile)
                return false;
            if (!CanHitTarget(defender, activeMove, defenderCharacter.ComboRules))
                return false;

            int authoredFrame = attacker.StateFrame + 1;
            if (authoredFrame < activeMove.Startup ||
                authoredFrame >= activeMove.Startup + activeMove.Active)
                return false;

            for (int i = 0; i < activeMove.HitboxCount; i++)
            {
                MoveHitbox candidate = activeMove.GetHitbox(i);
                bool isThrow = activeMove.Type == MoveType.Throw || candidate.Guard == GuardType.Throw;
                uint bit = 1u << candidate.HitIndex;
                if (authoredFrame < candidate.FrameStart || authoredFrame > candidate.FrameEnd ||
                    (attacker.HitboxMask & bit) != 0)
                    continue;

                for (int hurt = 0; hurt < defenderCharacter.HurtboxCount; hurt++)
                {
                    bool overlaps = isThrow && attackerCharacter.ThrowboxCount > 0
                        ? ThrowboxOverlaps(attacker, attackerCharacter, defender, defenderCharacter.GetHurtbox(hurt))
                        : candidate.Box.Overlaps(attacker.PositionX, attacker.PositionY, attacker.Facing,
                            defenderCharacter.GetHurtbox(hurt), defender.PositionX, defender.PositionY, defender.Facing);
                    if (!overlaps)
                        continue;

                    if (IsInvulnerable(defenderPlayer, defender, defenderCharacter,
                            isThrow ? MoveType.Throw : activeMove.Type, projectile: false))
                        continue;
                    if (isThrow && HasThrowTechInput(defenderHistory, tick, activeMove.ThrowTechWindowTicks))
                    {
                        move = activeMove;
                        hitbox = candidate;
                        contactType = ContactType.ThrowTech;
                        return true;
                    }

                    bool canGuard = !isThrow && CanEnterGuard(defender.StateId) &&
                        IsGuarding(defenderInput, defender.Facing, candidate.Guard) &&
                        IsInsideProximity(attacker, attackerCharacter, defender, defenderCharacter);
                    move = activeMove;
                    hitbox = candidate;
                    contactType = isThrow ? ContactType.Throw : ContactType.Hit;
                    blocked = canGuard;
                    return true;
                }
            }
            return false;
        }

        private bool ResolveClash(long tick, ref FighterState p1, ref FighterState p2,
            SimEvent[] events, ref int eventCount, out CombatContact clashContact)
        {
            clashContact = default;
            if (!TryGetActiveHitbox(p1, _p1Character, out MoveDefinition p1Move, out MoveHitbox p1Hitbox) ||
                !TryGetActiveHitbox(p2, _p2Character, out MoveDefinition p2Move, out MoveHitbox p2Hitbox) ||
                p1Move.Type == MoveType.Throw || p2Move.Type == MoveType.Throw ||
                p1Hitbox.Guard == GuardType.Throw || p2Hitbox.Guard == GuardType.Throw ||
                !p1Hitbox.Box.Overlaps(p1.PositionX, p1.PositionY, p1.Facing,
                    p2Hitbox.Box, p2.PositionX, p2.PositionY, p2.Facing))
                return false;

            EmitEvent(events, ref eventCount, new SimEvent(tick, SimEventType.Clash,
                PlayerId.P1, PlayerId.P2, p1Move.Id));
            int comparison = p1Hitbox.Priority.CompareTo(p2Hitbox.Priority);
            if (comparison == 0)
            {
                p1 = p1.FinishMove(p1.IsAirborne ? FighterStateId.Air : FighterStateId.Idle);
                p2 = p2.FinishMove(p2.IsAirborne ? FighterStateId.Air : FighterStateId.Idle);
                int clashStop = Math.Max(p1Move.Hitstop, p2Move.Hitstop);
                p1 = p1.WithHitstopRemaining(clashStop);
                p2 = p2.WithHitstopRemaining(clashStop);
                clashContact = new CombatContact(tick, PlayerId.P1, p1Move.Id, ContactType.Clash, 0, 0);
                return true;
            }

            if (comparison < 0)
                p1 = p1.FinishMove(p1.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithHitstopRemaining(p2Move.Hitstop);
            else
                p2 = p2.FinishMove(p2.IsAirborne ? FighterStateId.Air : FighterStateId.Idle)
                    .WithHitstopRemaining(p1Move.Hitstop);
            clashContact = new CombatContact(tick, PlayerId.P1, p1Move.Id, ContactType.Clash, 0, 0);
            return true;
        }

        private bool TryGetActiveHitbox(FighterState fighter, CharacterDefinition character,
            out MoveDefinition move, out MoveHitbox hitbox)
        {
            move = null;
            hitbox = default;
            if (fighter.HitstopRemaining > 0 || fighter.StateId != FighterStateId.Attack ||
                !character.TryGetMove(fighter.ActiveMoveId, out move))
                return false;
            int authoredFrame = fighter.StateFrame + 1;
            if (authoredFrame < move.Startup || authoredFrame >= move.Startup + move.Active)
                return false;
            return move.HasHitboxAt(authoredFrame, fighter.HitboxMask, out hitbox);
        }

        private static bool HasThrowTechInput(InputHistory history, long tick, int windowTicks)
        {
            long firstTick = Math.Max(1, tick - windowTicks + 1);
            InputButtons techButtons = InputButtons.Light | InputButtons.Medium;
            for (long inputTick = firstTick; inputTick <= tick; inputTick++)
            {
                if (history.TryGetTick(inputTick, out InputHistoryEntry entry) &&
                    (entry.Pressed & techButtons) == techButtons)
                    return true;
            }
            return false;
        }

        private static bool IsThrowContact(ContactType type) =>
            type == ContactType.Throw || type == ContactType.ThrowTech;

        private static bool ThrowboxOverlaps(FighterState attacker, CharacterDefinition character,
            FighterState defender, CombatBox defenderHurtbox)
        {
            for (int i = 0; i < character.ThrowboxCount; i++)
                if (character.GetThrowbox(i).Overlaps(attacker.PositionX, attacker.PositionY, attacker.Facing,
                        defenderHurtbox, defender.PositionX, defender.PositionY, defender.Facing))
                    return true;
            return false;
        }

        private static CancelCondition GetOutcome(ContactType contactType, bool blocked) =>
            blocked ? CancelCondition.Block
                : contactType == ContactType.ThrowTech ? CancelCondition.None
                : CancelCondition.Hit;

        private static bool IsInsideProximity(FighterState attacker, CharacterDefinition attackerCharacter,
            FighterState defender, CharacterDefinition defenderCharacter)
        {
            for (int i = 0; i < attackerCharacter.HurtboxCount; i++)
                if (defenderCharacter.ProximityGuardbox.Overlaps(defender.PositionX, defender.PositionY, defender.Facing,
                        attackerCharacter.GetHurtbox(i), attacker.PositionX, attacker.PositionY, attacker.Facing))
                    return true;
            return false;
        }

        private static bool IsGuarding(InputFrame input, Facing facing, GuardType guard)
        {
            NumpadDirection direction = Numpad.FromFrame(input, facing);
            bool back = Numpad.IsBack(direction);
            bool down = Numpad.IsDown(direction);
            switch (guard)
            {
                case GuardType.Mid: return back;
                case GuardType.High: return back && !down;
                case GuardType.Low: return back && down;
                default: return false;
            }
        }

        private static bool CanEnterGuard(FighterStateId state)
        {
            return state == FighterStateId.Idle ||
                   state == FighterStateId.WalkF ||
                   state == FighterStateId.WalkB ||
                   state == FighterStateId.Crouch;
        }

        private static bool CanHitTarget(FighterState defender, MoveDefinition move, ComboRules rules)
        {
            if (defender.StateId == FighterStateId.Knockdown)
            {
                if (!move.CanHitKnockdown ||
                    defender.CombatData.OtgHitsTaken >= rules.MaxOtgHitsPerCombo)
                    return false;
            }
            return !defender.CombatData.ComboActive ||
                defender.CombatData.ComboHitCount < ComboRules.MaxComboHits;
        }

        // =========================================
        // 9. FIGHTER STATE QUERIES
        // =========================================

        public FighterState GetFighter(
            PlayerId player)
        {
            switch (player)
            {
                case PlayerId.P1:
                    return _state.P1;

                case PlayerId.P2:
                    return _state.P2;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(player)
                    );
            }
        }

        public FighterMovementSettings GetMovementSettings(
            PlayerId player)
        {
            switch (player)
            {
                case PlayerId.P1:
                    return _p1Movement;

                case PlayerId.P2:
                    return _p2Movement;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(player)
                    );
            }
        }

        public CharacterDefinition GetCharacter(PlayerId player)
        {
            switch (player)
            {
                case PlayerId.P1: return _p1Character;
                case PlayerId.P2: return _p2Character;
                default: throw new ArgumentOutOfRangeException(nameof(player));
            }
        }

        // =========================================
        // 10. INPUT HISTORY
        // =========================================

        private InputHistory GetHistory(
            PlayerId player)
        {
            switch (player)
            {
                case PlayerId.P1:
                    return _p1History;

                case PlayerId.P2:
                    return _p2History;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(player)
                    );
            }
        }

        public int GetHistoryCount(
            PlayerId player)
        {
            return GetHistory(player).Count;
        }

        public bool TryGetHistory(
            PlayerId player,
            int framesAgo,
            out InputHistoryEntry entry)
        {
            return GetHistory(player)
                .TryGetFramesAgo(
                    framesAgo,
                    out entry
                );
        }

        public bool TryGetHistoryTick(
            PlayerId player,
            long tick,
            out InputHistoryEntry entry)
        {
            return GetHistory(player)
                .TryGetTick(
                    tick,
                    out entry
                );
        }

        // =========================================
        // 11. INPUT BUFFER
        // =========================================

        private InputBuffer GetBuffer(
            PlayerId player)
        {
            switch (player)
            {
                case PlayerId.P1:
                    return _p1Buffer;

                case PlayerId.P2:
                    return _p2Buffer;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(player)
                    );
            }
        }

        public int GetInputBufferCount(
            PlayerId player)
        {
            return GetBuffer(player).Count;
        }

        public long GetInputBufferClock(
            PlayerId player)
        {
            return GetBuffer(player).Clock;
        }

        public bool IsInputBufferFrozen(
            PlayerId player)
        {
            return GetBuffer(player).IsFrozen;
        }

        public InputBufferSettings GetInputBufferSettings(
            PlayerId player)
        {
            return GetBuffer(player).Settings;
        }

        public bool TryGetBufferedInput(
            PlayerId player,
            BufferCommand command,
            out BufferedInput input)
        {
            return GetBuffer(player)
                .TryPeek(
                    command,
                    out input
                );
        }

        public int GetInputBufferRemaining(
            PlayerId player,
            BufferCommand command)
        {
            return GetBuffer(player)
                .GetRemainingTicks(command);
        }

        // =========================================
        // 12. CLEAR INPUT
        // =========================================

        public void ClearInputHistory()
        {
            _p1Tap = _p2Tap = default;
            _p1History.Clear();
            _p2History.Clear();

            _p1Buffer.Clear();
            _p2Buffer.Clear();

            // Không reset FighterState,
            // Position, Velocity hoặc Global Tick.

            _state = _state.WithInputs(InputFrame.Neutral, InputFrame.Neutral);
            for (int i = 0; i < _rollbackFrames.Length; i++)
                _rollbackFrames[i].IsValid = false;
            CaptureCurrentFrame();
        }

        // =========================================
        // 13. STATE CHECKSUM
        // =========================================

        public ulong GetChecksum()
        {
            return StateChecksum.Compute(
                _state,
                _p1History,
                _p2History,
                _p1Buffer,
                _p2Buffer,
                _p1Movement,
                _p2Movement, _p1Air, _p2Air, _p1Tap, _p2Tap,
                _p1Character, _p2Character,
                _p1InfiniteHealth, _p2InfiniteHealth,
                _p1FullInvulnerability, _p2FullInvulnerability
            );
        }
    }
}
