
using UnityEngine;
using FG.Sim;
using System.Text;

using Stopwatch = System.Diagnostics.Stopwatch;

namespace FG.App
{
    [DisallowMultipleComponent]
    public sealed class SimulationRunner : MonoBehaviour
    {
        // =========================================
        // 1. INSPECTOR
        // =========================================

        [Header("Render FPS Test")]

        [SerializeField]
        private bool limitRenderFps = true;

        [SerializeField]
        [Min(1)]
        private int targetRenderFps = 60;

        [Header("Debug")]

        [SerializeField]
        private bool showDebugOverlay = true;

        [SerializeField]
        private bool logTenSecondReport = true;

        [Header("Input Debug")]

        [SerializeField]
        private bool showInputOverlay = true;

        [SerializeField]
        private bool logInputEdges = false;

        [Header("Input History Debug")]

        [Header("Determinism Debug")]
        [SerializeField]
        private bool showStateChecksum = true;

        [SerializeField]
        private bool showInputHistoryOverlay = true;

        [SerializeField]
        private bool showP2InputHistory = false;

        [SerializeField]
        [Range(1, InputHistory.DefaultCapacity)]
        private int historyDisplayFrames = 12;

        [Header("Temporary Facing - M1")]

        [SerializeField]
        private Facing debugP1Facing = Facing.Right;

        [SerializeField]
        private Facing debugP2Facing = Facing.Left;

        [Header("Debug Overlay Layout")]

        [SerializeField]
        [Min(10)]
        private int overlayFontSize = 14;

        [SerializeField]
        [Min(0)]
        private float overlayMargin = 12f;

        [SerializeField]
        [Min(0)]
        private float overlayPadding = 10f;

        [SerializeField]
        [Min(100)]
        private float overlayMinWidth = 300f;

        private Vector2 _overlayScrollPosition;

        private readonly StringBuilder _overlayBuilder =
    new StringBuilder(1024);

        // =========================================
        // 2. SIMULATION CLOCK
        // =========================================

        private TickAccumulator _clock;

        private long _previousTimestamp;
        private bool _hasTimestamp;

        
        private int _lastSteps;

        // =========================================
        // 3. INPUT
        // =========================================

        private KeyboardInputReader _p1Reader;

        private Simulation _simulation;

        private int _observedInputOverflows;
        

        

        // =========================================
        // 4. APPLICATION LIFECYCLE
        // =========================================

        private bool _focused;
        private bool _paused;

        // =========================================
        // 5. RENDER SETTINGS BACKUP
        // =========================================

        private bool _renderSettingsOverridden;

        private int _previousVSyncCount;
        private int _previousTargetFps;

        // =========================================
        // 6. DEBUG STATISTICS
        // =========================================

        private long _activeElapsed;
        private long _updateCount;
        private long _clampedFrames;

        private bool _reportPrinted;

        // =========================================
        // 7. PUBLIC PROPERTIES
        // =========================================

        

        public int LastSteps => _lastSteps;

        public long ClampedFrames => _clampedFrames;

        

        
        public long CurrentTick =>
            _simulation != null
                ? _simulation.CurrentTick
                : 0L;

        public InputFrame CurrentP1Input =>
            _simulation != null
                ? _simulation.State.P1Input
                : InputFrame.Neutral;

        public InputFrame CurrentP2Input =>
            _simulation != null
                ? _simulation.State.P2Input
                : InputFrame.Neutral;

        public ulong CurrentChecksum =>
            _simulation != null
                ? _simulation.GetChecksum()
                : 0UL;


        public float RenderAlpha
        {
            get
            {
                if (_clock == null)
                    return 0f;

                return (float)(
                    (double)_clock.Remainder /
                    _clock.Frequency
                );
            }
        }

        public bool TryGetP1History(
            int framesAgo,
            out InputHistoryEntry entry)
        {
            entry = default;

            return _simulation != null &&
                _simulation.TryGetHistory(
                    PlayerId.P1,
                    framesAgo,
                    out entry
                );
        }

        public bool TryGetP2History(
            int framesAgo,
            out InputHistoryEntry entry)
        {
            entry = default;

            return _simulation != null &&
                _simulation.TryGetHistory(
                    PlayerId.P2,
                    framesAgo,
                    out entry
                );
        }






        // =========================================
        // 8. INITIALIZATION
        // =========================================


        private void OnEnable()
        {
            // Clock.
            _clock = new TickAccumulator(
                Stopwatch.Frequency
            );

            _lastSteps = 0;

            // Debug statistics.
            _activeElapsed = 0;
            _updateCount = 0;
            _clampedFrames = 0;

            _reportPrinted = false;

            // Application state.
            _focused = Application.isFocused;
            _paused = false;
            _hasTimestamp = false;

            // Deterministic simulation.
            _simulation = new Simulation(
                debugP1Facing,
                debugP2Facing
            );

            // Input reader.
            _p1Reader = new KeyboardInputReader();

            _observedInputOverflows = 0;

            RefreshInputCapture();

            ApplyRenderSettings();

            Debug.Log(
                $"[SimulationRunner] " +
                $"Simulation: {SimInfo.TicksPerSecond} Hz | " +
                $"Stopwatch frequency: {Stopwatch.Frequency} | " +
                $"Max catch-up: {TickAccumulator.MaxCatchUpTicks}"
            );

            Debug.Log(
                $"[SimulationRunner] " +
                $"Initial checksum: " +
                $"{_simulation.GetChecksum():X16}"
            );
        }


        private void ApplyRenderSettings()
        {
            if (!limitRenderFps)
                return;

            _previousVSyncCount =
                QualitySettings.vSyncCount;

            _previousTargetFps =
                Application.targetFrameRate;

            _renderSettingsOverridden = true;

            QualitySettings.vSyncCount = 0;

            Application.targetFrameRate =
                Mathf.Max(1, targetRenderFps);
        }

        // =========================================
        // 9. MAIN LOOP
        // =========================================

        private void Update()
        {
            _lastSteps = 0;

            if (!_focused || _paused)
            {
                _hasTimestamp = false;
                return;
            }

            // Input callbacks đã được xử lý trước Update
            // khi Input System dùng Dynamic Update.
            _p1Reader.PollRearm();

            // Stopwatch quyết định số tick.
            long now = Stopwatch.GetTimestamp();

            // Timeline Unity dùng để đối chiếu
            // với timestamp của input event.
            double inputNow =
                Time.realtimeSinceStartupAsDouble;

            if (!_hasTimestamp)
            {
                _previousTimestamp = now;
                _hasTimestamp = true;
                return;
            }

            long elapsed =
                now - _previousTimestamp;

            _previousTimestamp = now;

            if (elapsed < 0)
                return;

            int steps = _clock.Advance(elapsed);

            _lastSteps = steps;

            if (_clock.WasClamped)
                _clampedFrames++;

            // Mỗi tick nhận một InputFrame riêng.
            for (int i = 0; i < steps; i++)
            {
                double cutoff =
                    InputTimeline.CutoffForStep(
                        inputNow,
                        steps,
                        i,
                        _clock.Remainder,
                        _clock.Frequency
                    );

                StepOneTick(cutoff);
            }

            _activeElapsed += elapsed;
            _updateCount++;

            TryPrintReport();
        }

        // =========================================
        // 10. SIMULATION STEP
        // =========================================


        
        private void StepOneTick(double inputCutoff)
        {
            // =====================================
            // 1. HANDLE INPUT OVERFLOW
            // =====================================

            int overflowCount =
                _p1Reader.OverflowCount;

            if (overflowCount != _observedInputOverflows)
            {
                _observedInputOverflows =
                    overflowCount;

                // Không nối motion command cũ
                // với input mới sau khi queue bị reset.
                _simulation.ClearInputHistory();
            }

            // =====================================
            // 2. SAMPLE BOTH PLAYERS
            // =====================================

            InputFrame p1Input =
                _p1Reader.Sample(inputCutoff);

            InputFrame p2Input =
                InputFrame.Neutral;

            // =====================================
            // 3. EXECUTE SIMULATION STEP
            // =====================================

            // M1: Facing tạm thời lấy từ Inspector.
            _simulation.StepWithFacing(
                p1Input,
                p2Input,
                debugP1Facing,
                debugP2Facing
            );

            // M2 sẽ chuyển sang:
            //
            // _simulation.Step(
            //     p1Input,
            //     p2Input
            // );

            // =====================================
            // 4. DEBUG INPUT EDGES
            // =====================================

            if (logInputEdges &&
                (p1Input.HasAnyPress ||
                p1Input.HasAnyRelease))
            {
                SimulationState state =
                    _simulation.State;

                NumpadDirection direction =
                    Numpad.FromFrame(
                        p1Input,
                        state.P1Facing
                    );

                Debug.Log(
                    $"[Input P1] Tick={state.Tick} | " +
                    $"Facing={state.P1Facing} | " +
                    $"Numpad={(int)direction} | " +
                    $"Held={p1Input.Held} | " +
                    $"Pressed={p1Input.Pressed} | " +
                    $"Released={p1Input.Released}"
                );
            }
        }



        // =========================================
        // 11. FOCUS AND PAUSE
        // =========================================

        
        
        private void RefreshInputCapture()
        {
            if (_p1Reader == null)
                return;

            if (_focused && !_paused)
            {
                _p1Reader.Resume();
            }
            else
            {
                _p1Reader.Suspend();

                _simulation?.ClearInputHistory();
            }
        }



        private void OnApplicationFocus(bool hasFocus)
        {
            _focused = hasFocus;

            _hasTimestamp = false;
            _lastSteps = 0;

            RefreshInputCapture();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            _paused = pauseStatus;

            _hasTimestamp = false;
            _lastSteps = 0;

            RefreshInputCapture();
        }

        // =========================================
        // 12. DEBUG MEASUREMENTS
        // =========================================

        private double GetActiveSeconds()
        {
            return
                (double)_activeElapsed /
                Stopwatch.Frequency;
        }

        private double GetAverageUpdateFps()
        {
            double seconds = GetActiveSeconds();

            if (seconds <= 0)
                return 0;

            return _updateCount / seconds;
        }

        private double GetAverageSimulationRate()
        {
            double seconds = GetActiveSeconds();

            if (seconds <= 0)
                return 0;

            return CurrentTick / seconds;
        }

        private void TryPrintReport()
        {
            if (!logTenSecondReport || _reportPrinted)
                return;

            double seconds = GetActiveSeconds();

            if (seconds < 10.0)
                return;

            _reportPrinted = true;

            double expectedTicks =
                seconds * SimInfo.TicksPerSecond;

            Debug.Log(
                $"[SimulationRunner] 10-second report\n" +
                $"Active time: {seconds:F3}s\n" +
                $"Average Update FPS: " +
                $"{GetAverageUpdateFps():F2}\n" +
                $"Simulation ticks: {CurrentTick}\n" +
                $"Ideal ticks: {expectedTicks:F2}\n" +
                $"Simulation rate: " +
                $"{GetAverageSimulationRate():F2} Hz\n" +
                $"Clamped frames: {_clampedFrames}"
            );
        }

        // =========================================
        // 13. DEBUG OVERLAY
        // =========================================


        // =========================================
        // 13. RESPONSIVE DEBUG OVERLAY
        // =========================================

        private void OnGUI()
        {
            if (!showDebugOverlay &&
                !showInputOverlay &&
                !showInputHistoryOverlay)
            {
                return;
            }

            // -------------------------------------
            // 1. BUILD OVERLAY CONTENT
            // -------------------------------------

            _overlayBuilder.Clear();

            if (showDebugOverlay)
            {
                BuildClockOverlay(_overlayBuilder);
            }

            if (showInputOverlay &&
                _p1Reader != null)
            {
                if (_overlayBuilder.Length > 0)
                {
                    _overlayBuilder.AppendLine();
                }

                BuildInputOverlay(_overlayBuilder);
            }
            
            
            if (showInputHistoryOverlay &&
                _simulation != null)
            {
                if (_overlayBuilder.Length > 0)
                {
                    _overlayBuilder.AppendLine();
                }

                BuildHistoryOverlay(
                    _overlayBuilder,
                    PlayerId.P1
                );

                if (showP2InputHistory)
                {
                    _overlayBuilder.AppendLine();

                    BuildHistoryOverlay(
                        _overlayBuilder,
                        PlayerId.P2
                    );
                }
            }


            

            string content =
                _overlayBuilder.ToString().TrimEnd();

            GUIContent guiContent =
                new GUIContent(content);

            // -------------------------------------
            // 2. TEXT STYLE
            // -------------------------------------

            GUIStyle textStyle =
                new GUIStyle(GUI.skin.label)
                {
                    fontSize = overlayFontSize,

                    alignment = TextAnchor.UpperLeft,

                    wordWrap = true,

                    richText = false
                };

            // -------------------------------------
            // 3. AVAILABLE SCREEN SPACE
            // -------------------------------------

            float margin =
                Mathf.Max(0f, overlayMargin);

            float padding =
                Mathf.Max(0f, overlayPadding);

            float maxWidth =
                Screen.width - margin * 2f;

            float maxHeight =
                Screen.height - margin * 2f;

            // Không vẽ nếu Game View quá nhỏ.
            if (maxWidth <= padding * 2f + 1f ||
                maxHeight <= padding * 2f + 1f)
            {
                return;
            }

            // -------------------------------------
            // 4. CALCULATE REQUIRED WIDTH
            // -------------------------------------

            float longestLineWidth = 0f;

            string[] lines = content.Split('\n');

            foreach (string line in lines)
            {
                GUIContent lineContent =
                    new GUIContent(line);

                float lineWidth =
                    textStyle.CalcSize(lineContent).x;

                longestLineWidth = Mathf.Max(
                    longestLineWidth,
                    lineWidth
                );
            }

            float desiredWidth = Mathf.Max(
                overlayMinWidth,
                longestLineWidth + padding * 2f + 4f
            );

            float panelWidth =
                Mathf.Min(desiredWidth, maxWidth);

            float contentWidth =
                panelWidth - padding * 2f;

            // -------------------------------------
            // 5. CALCULATE REQUIRED HEIGHT
            // -------------------------------------

            float contentHeight = Mathf.Ceil(
                textStyle.CalcHeight(
                    guiContent,
                    contentWidth
                )
            ) + 2f;

            float desiredHeight =
                contentHeight + padding * 2f;

            float panelHeight =
                Mathf.Min(desiredHeight, maxHeight);

            bool needsScroll =
                desiredHeight > maxHeight;

            // -------------------------------------
            // 6. RESERVE SCROLLBAR SPACE
            // -------------------------------------

            if (needsScroll)
            {
                GUIStyle scrollbar =
                    GUI.skin.verticalScrollbar;

                float scrollbarSpace =
                    Mathf.Max(16f, scrollbar.fixedWidth)
                    + scrollbar.margin.left
                    + 4f;

                // Cố gắng mở rộng bảng để có chỗ
                // cho thanh cuộn.
                panelWidth = Mathf.Min(
                    panelWidth + scrollbarSpace,
                    maxWidth
                );

                contentWidth = Mathf.Max(
                    1f,
                    panelWidth
                    - padding * 2f
                    - scrollbarSpace
                );

                // Tính lại chiều cao sau khi
                // chiều rộng nội dung thay đổi.
                contentHeight = Mathf.Ceil(
                    textStyle.CalcHeight(
                        guiContent,
                        contentWidth
                    )
                ) + 2f;
            }

            // -------------------------------------
            // 7. DRAW PANEL BACKGROUND
            // -------------------------------------

            Rect panelRect = new Rect(
                margin,
                margin,
                panelWidth,
                panelHeight
            );

            GUI.Box(
                panelRect,
                GUIContent.none
            );

            Rect viewport = new Rect(
                panelRect.x + padding,
                panelRect.y + padding,
                panelRect.width - padding * 2f,
                panelRect.height - padding * 2f
            );

            // -------------------------------------
            // 8. DRAW CONTENT WITH AUTO SCROLL
            // -------------------------------------

            if (needsScroll)
            {
                Rect viewRect = new Rect(
                    0f,
                    0f,
                    contentWidth,
                    contentHeight
                );

                _overlayScrollPosition =
                    GUI.BeginScrollView(
                        viewport,
                        _overlayScrollPosition,
                        viewRect,
                        false,
                        true
                    );

                GUI.Label(
                    viewRect,
                    guiContent,
                    textStyle
                );

                GUI.EndScrollView();
            }
            else
            {
                // Không cần cuộn khi nội dung vừa bảng.
                _overlayScrollPosition =
                    Vector2.zero;

                GUI.Label(
                    viewport,
                    guiContent,
                    textStyle
                );
            }
        }

        // =========================================
        // BUILD CLOCK OVERLAY
        // =========================================

        private void BuildClockOverlay(
            StringBuilder builder)
        {
            builder.AppendLine("FIGHTING TRAINING - M1");

            builder.AppendLine(
                "-------------------------"
            );

            builder.AppendLine(
                $"Simulation target: " +
                $"{SimInfo.TicksPerSecond} Hz"
            );

            builder.AppendLine(
                $"Target render FPS: " +
                $"{Application.targetFrameRate}"
            );

            builder.AppendLine(
                $"Average Update FPS: " +
                $"{GetAverageUpdateFps():F2}"
            );

            builder.AppendLine(
                $"Simulation rate: " +
                $"{GetAverageSimulationRate():F2} Hz"
            );

            builder.AppendLine(
                $"Simulation tick: {CurrentTick}"
            );

            if (showStateChecksum &&
                _simulation != null)
            {
                builder.AppendLine(
                    $"State checksum: {CurrentChecksum:X16}"
                );
            }

            builder.AppendLine(
                $"Steps last Update: {_lastSteps}"
            );

            builder.AppendLine(
                $"Accumulator alpha: {RenderAlpha:F3}"
            );

            builder.AppendLine(
                $"Active time: {GetActiveSeconds():F2}s"
            );

            builder.AppendLine(
                $"Clamped frames: {_clampedFrames}"
            );

            builder.AppendLine(
                $"Status: " +
                $"{(_focused && !_paused ? "Running" : "Paused")}"
            );
        }

        // =========================================
        // BUILD INPUT OVERLAY
        // =========================================

        private void BuildInputOverlay(
            StringBuilder builder)
        {
            builder.AppendLine("P1 INPUT DEBUG");

            builder.AppendLine(
                "-------------------------"
            );

            builder.AppendLine(
                $"Raw Held: {_p1Reader.RawHeld}"
            );

            builder.AppendLine(
                $"Clean Held: {CurrentP1Input.Held}"
            );

            builder.AppendLine(
                $"Pressed: {CurrentP1Input.Pressed}"
            );

            builder.AppendLine(
                $"Released: {CurrentP1Input.Released}"
            );

            builder.AppendLine(
                $"Axis: ({CurrentP1Input.AxisX}, " +
                $"{CurrentP1Input.AxisY})"
            );

            builder.AppendLine(
                $"Pending events: {_p1Reader.PendingCount}"
            );

            builder.AppendLine(
                $"Input overflows: {_p1Reader.OverflowCount}"
            );

            builder.AppendLine(
                _p1Reader.WaitingForNeutral
                    ? "Input: Release all gameplay keys"
                    : "Input: Ready"
            );

            builder.AppendLine(
                $"P2: {CurrentP2Input.Held}"
            );
        }


        // =============================================
        // BUILD INPUT HISTORY OVERLAY
        // =============================================

        
        private void BuildHistoryOverlay(
            StringBuilder builder,
            PlayerId player)
        {
            if (_simulation == null)
                return;

            int count =
                _simulation.GetHistoryCount(player);

            int capacity =
                _simulation.HistoryCapacity;

            builder.AppendLine(
                $"{player} INPUT HISTORY " +
                $"({count}/{capacity})"
            );

            builder.AppendLine(
                "--------------------------------"
            );

            if (count == 0)
            {
                builder.AppendLine("History is empty");
                return;
            }

            if (_simulation.TryGetHistory(
                player,
                count - 1,
                out InputHistoryEntry oldest))
            {
                builder.AppendLine(
                    $"Oldest: {oldest.Tick}"
                );
            }

            if (_simulation.TryGetHistory(
                player,
                0,
                out InputHistoryEntry newest))
            {
                builder.AppendLine(
                    $"Newest: {newest.Tick}"
                );
            }

            int visibleFrames = Mathf.Clamp(
                historyDisplayFrames,
                1,
                capacity
            );

            int rows = Mathf.Min(
                visibleFrames,
                count
            );

            builder.AppendLine(
                "Tick | Face | Input | Press | Release"
            );

            for (int ago = rows - 1;
                ago >= 0;
                ago--)
            {
                if (!_simulation.TryGetHistory(
                    player,
                    ago,
                    out InputHistoryEntry entry))
                {
                    continue;
                }

                string facingText =
                    entry.Facing == Facing.Right
                        ? "R"
                        : "L";

                string held =
                    FormatAttackButtons(entry.Held);

                string pressed =
                    FormatAttackButtons(entry.Pressed);

                string released =
                    FormatAttackButtons(entry.Released);

                builder.Append(entry.Tick);
                builder.Append(" | ");

                builder.Append(facingText);
                builder.Append(" | ");

                builder.Append((int)entry.Direction);
                builder.Append(held);
                builder.Append(" | ");

                builder.Append(
                    pressed.Length == 0
                        ? "-"
                        : pressed
                );

                builder.Append(" | ");

                builder.Append(
                    released.Length == 0
                        ? "-"
                        : released
                );

                if (ago == 0)
                {
                    builder.Append("  *");
                }

                builder.AppendLine();
            }
        }


        // =============================================
        // FORMAT L / M / H
        // =============================================

        private static string FormatAttackButtons(
            InputButtons buttons)
        {
            string result = "";

            if ((buttons & InputButtons.Light)
                != InputButtons.None)
            {
                result += "L";
            }

            if ((buttons & InputButtons.Medium)
                != InputButtons.None)
            {
                result += "M";
            }

            if ((buttons & InputButtons.Heavy)
                != InputButtons.None)
            {
                result += "H";
            }

            return result;
        }


        // =========================================
        // 14. CLEANUP
        // =========================================

        
        private void OnDisable()
        {
            // Dispose Unity Input System actions.
            _p1Reader?.Dispose();
            _p1Reader = null;

            // Release simulation state.
            _simulation = null;

            // Restore render settings.
            if (_renderSettingsOverridden)
            {
                QualitySettings.vSyncCount =
                    _previousVSyncCount;

                Application.targetFrameRate =
                    _previousTargetFps;

                _renderSettingsOverridden = false;
            }

            _clock = null;

            _hasTimestamp = false;

            _lastSteps = 0;
        }

    }
}
