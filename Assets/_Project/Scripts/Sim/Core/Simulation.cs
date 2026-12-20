
using System;

namespace FG.Sim
{
    // =============================================
    // 1. PLAYER IDENTIFIER
    // =============================================

    public enum PlayerId : byte
    {
        P1 = 1,
        P2 = 2
    }

    // =============================================
    // 2. SIMULATION STATE
    // =============================================

    /// <summary>
    /// Snapshot chỉ đọc của trạng thái hiện tại.
    /// Sẽ bổ sung FighterState ở M2.
    /// </summary>
    public readonly struct SimulationState
    {
        public readonly long Tick;

        public readonly InputFrame P1Input;
        public readonly InputFrame P2Input;

        public readonly Facing P1Facing;
        public readonly Facing P2Facing;

        internal SimulationState(
            long tick,
            InputFrame p1Input,
            InputFrame p2Input,
            Facing p1Facing,
            Facing p2Facing)
        {
            Tick = tick;

            P1Input = p1Input;
            P2Input = p2Input;

            P1Facing = p1Facing;
            P2Facing = p2Facing;
        }
    }

    // =============================================
    // 3. DETERMINISTIC SIMULATION
    // =============================================

    public sealed class Simulation
    {
        private SimulationState _state;

        private readonly InputHistory _p1History;
        private readonly InputHistory _p2History;

        // =========================================
        // 4. READ-ONLY PROPERTIES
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
                InputHistory.DefaultCapacity)
        {
            Numpad.ValidateFacing(p1Facing);
            Numpad.ValidateFacing(p2Facing);

            _p1History =
                new InputHistory(historyCapacity);

            _p2History =
                new InputHistory(historyCapacity);

            _state = new SimulationState(
                0,
                InputFrame.Neutral,
                InputFrame.Neutral,
                p1Facing,
                p2Facing
            );
        }

        // =========================================
        // 6. MAIN SIMULATION STEP
        // =========================================

        /// <summary>
        /// Thực hiện đúng một simulation tick.
        /// </summary>
        public void Step(
            InputFrame inputP1,
            InputFrame inputP2)
        {
            StepInternal(
                inputP1,
                inputP2,
                _state.P1Facing,
                _state.P2Facing
            );
        }

        /// <summary>
        /// API tạm thời dành cho kiểm thử Facing ở M1.
        ///
        /// M2 sẽ xác định Facing từ FighterState.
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
        // 7. INTERNAL STEP
        // =========================================

        private void StepInternal(
            InputFrame inputP1,
            InputFrame inputP2,
            Facing p1Facing,
            Facing p2Facing)
        {
            // Kiểm tra cả hai trước khi sửa state.
            Numpad.ValidateFacing(p1Facing);
            Numpad.ValidateFacing(p2Facing);

            long nextTick =
                checked(_state.Tick + 1);

            // -------------------------------------
            // PHASE 1: RECORD BOTH INPUTS
            // -------------------------------------

            _p1History.Record(
                nextTick,
                inputP1,
                p1Facing
            );

            _p2History.Record(
                nextTick,
                inputP2,
                p2Facing
            );

            // -------------------------------------
            // PHASE 2: HITSTOP
            // M4
            // -------------------------------------

            // -------------------------------------
            // PHASE 3: FSM
            // M2
            // -------------------------------------

            // -------------------------------------
            // PHASE 4: MOVEMENT
            // M2
            // -------------------------------------

            // -------------------------------------
            // PHASE 5: PUSHBOX AND STAGE BOUNDS
            // M2
            // -------------------------------------

            // -------------------------------------
            // PHASE 6: COLLECT COLLISION PAIRS
            // M3 - M4
            // -------------------------------------

            // -------------------------------------
            // PHASE 7: RESOLVE PRIORITY
            // M4
            // -------------------------------------

            // -------------------------------------
            // PHASE 8: APPLY COMBAT RESULTS
            // M4 - M5
            // -------------------------------------

            // -------------------------------------
            // PHASE 8B: RULE ENGINE
            // M7
            // -------------------------------------

            // -------------------------------------
            // PHASE 9: CAMERA CONSTRAINTS
            // M2
            // -------------------------------------

            // -------------------------------------
            // PHASE 10: GAME EVENTS
            // Các milestone tiếp theo
            // -------------------------------------

            // COMMIT FINAL STATE
            _state = new SimulationState(
                nextTick,
                inputP1,
                inputP2,
                p1Facing,
                p2Facing
            );
        }

        // =========================================
        // 8. INPUT HISTORY QUERIES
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
        // 9. CLEAR INPUT HISTORY
        // =========================================

        /// <summary>
        /// Xóa input đang giữ và lịch sử input.
        /// Không reset Global Simulation Tick.
        /// </summary>
        public void ClearInputHistory()
        {
            _p1History.Clear();
            _p2History.Clear();

            _state = new SimulationState(
                _state.Tick,
                InputFrame.Neutral,
                InputFrame.Neutral,
                _state.P1Facing,
                _state.P2Facing
            );
        }

        // =========================================
        // 10. STATE CHECKSUM
        // =========================================

        public ulong GetChecksum()
        {
            return StateChecksum.Compute(
                _state,
                _p1History,
                _p2History
            );
        }
    }
}
