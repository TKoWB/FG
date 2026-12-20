
using System;
using UnityEngine;
using FG.Sim;
using FG.Data;
using System.IO;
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

        [Header("Input Buffer Debug")]

        [SerializeField]
        private bool showInputBufferOverlay = true;

        [SerializeField]
        private bool showP2InputBuffer = false;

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

        [Header("Fighter Debug")]

        [SerializeField]
        private bool showFighterOverlay = true;

        [SerializeField]
        private bool showP2Fighter = true;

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
        [SerializeField] private Camera stageCamera;
        [SerializeField] private Material stageMaterial;
        private FG.Presentation.TrainingStageView _stageView;
        private bool _overlayHidden;

        private void LateUpdate()
        {
            if (_stageView != null && _simulation != null)
                _stageView.Draw(_simulation.State, _simulation.GetCharacter(PlayerId.P1), _simulation.GetCharacter(PlayerId.P2));
        }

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

        
        public bool TryGetFighterState(
            PlayerId player,
            out FighterState fighter)
        {
            fighter = default;

            if (_simulation == null)
                return false;

            fighter = _simulation.GetFighter(player);

            return true;
        }
        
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

            // Built-in and user packs use the same validated loader.
            string builtInRoot = Path.Combine(Application.streamingAssetsPath, "Characters");
            string userRoot = Path.Combine(Application.persistentDataPath, "Characters");
            try
            {
                Directory.CreateDirectory(userRoot);
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[CharacterPack] Cannot create the user pack folder '{userRoot}': {exception.Message}");
                userRoot = null;
            }
            catch (UnauthorizedAccessException exception)
            {
                Debug.LogWarning($"[CharacterPack] Cannot create the user pack folder '{userRoot}': {exception.Message}");
                userRoot = null;
            }
            PackScanResult packScan = userRoot == null
                ? CharacterPackLoader.Scan(builtInRoot)
                : CharacterPackLoader.Scan(builtInRoot, userRoot);
            for (int i = 0; i < packScan.Diagnostics.Count; i++)
                Debug.LogWarning($"[CharacterPack] {packScan.Diagnostics[i]}");

            CharacterDefinition selectedCharacter = null;
            for (int i = 0; i < packScan.Packs.Count; i++)
            {
                if (string.Equals(packScan.Packs[i].Id, "training", System.StringComparison.Ordinal))
                {
                    selectedCharacter = packScan.Packs[i];
                    break;
                }
            }
            if (selectedCharacter == null && packScan.Packs.Count > 0)
                selectedCharacter = packScan.Packs[0];
            if (selectedCharacter == null)
            {
                Debug.LogError("[SimulationRunner] No valid character pack was found; simulation startup was stopped.");
                enabled = false;
                return;
            }

            _simulation = new Simulation(
                p1Character: selectedCharacter,
                p2Character: selectedCharacter);
            if (stageCamera != null && _stageView == null)
            {
                var stage = new GameObject("Training Stage");
                stage.transform.SetParent(transform, false);
                _stageView = stage.AddComponent<FG.Presentation.TrainingStageView>();
                _stageView.Initialize(stageCamera, stageMaterial);
            }

            if (_stageView != null) _stageView.gameObject.SetActive(true);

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
            if (UnityEngine.InputSystem.Keyboard.current?.tabKey.wasPressedThisFrame == true)
                _overlayHidden = !_overlayHidden;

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

                _simulation.ClearInputHistory();
            }

            // =====================================
            // 2. SAMPLE BOTH PLAYERS
            // =====================================

            InputFrame p1Input =
                _p1Reader.Sample(inputCutoff);

            // P2 hiện tại vẫn là Dummy Neutral.
            InputFrame p2Input =
                InputFrame.Neutral;

            // =====================================
            // 3. SIMULATION
            // =====================================

            _simulation.Step(
                p1Input,
                p2Input
            );

            // =====================================
            // 4. DEBUG INPUT EDGES
            // =====================================

            if (logInputEdges &&
                (p1Input.HasAnyPress ||
                p1Input.HasAnyRelease))
            {
                SimulationState state =
                    _simulation.State;

                FighterState fighter =
                    state.P1;

                NumpadDirection direction =
                    Numpad.FromFrame(
                        p1Input,
                        fighter.Facing
                    );

                Debug.Log(
                    $"[Input P1] Tick={state.Tick} | " +
                    $"State={fighter.StateId} | " +
                    $"StateFrame={fighter.StateFrame} | " +
                    $"Facing={fighter.Facing} | " +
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
            if (_overlayHidden) return;
            if (!showDebugOverlay &&
                !showInputOverlay &&
                !showInputHistoryOverlay &&
                !showInputBufferOverlay &&
                !showFighterOverlay)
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


            if (showFighterOverlay &&
                _simulation != null)
            {
                if (_overlayBuilder.Length > 0)
                {
                    _overlayBuilder.AppendLine();
                }

                BuildFighterOverlay(
                    _overlayBuilder,
                    PlayerId.P1
                );

                if (showP2Fighter)
                {
                    _overlayBuilder.AppendLine();

                    BuildFighterOverlay(
                        _overlayBuilder,
                        PlayerId.P2
                    );
                }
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


            



            
            if (showInputBufferOverlay &&
                _simulation != null)
            {
                if (_overlayBuilder.Length > 0)
                {
                    _overlayBuilder.AppendLine();
                }

                BuildInputBufferOverlay(
                    _overlayBuilder,
                    PlayerId.P1
                );

                if (showP2InputBuffer)
                {
                    _overlayBuilder.AppendLine();

                    BuildInputBufferOverlay(
                        _overlayBuilder,
                        PlayerId.P2
                    );
                }
            }


            string content = _overlayBuilder.ToString().TrimEnd();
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
            builder.AppendLine("FIGHTING TRAINING - M3   [Tab: overlay]");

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
        // BUILD INPUT BUFFER OVERLAY
        // =============================================

        private void BuildInputBufferOverlay(
            StringBuilder builder,
            PlayerId player)
        {
            if (_simulation == null)
                return;

            int count =
                _simulation.GetInputBufferCount(player);

            long clock =
                _simulation.GetInputBufferClock(player);

            bool frozen =
                _simulation.IsInputBufferFrozen(player);

            InputBufferSettings settings =
                _simulation.GetInputBufferSettings(player);

            builder.AppendLine(
                $"{player} INPUT BUFFER ({count})"
            );

            builder.AppendLine(
                "--------------------------------"
            );

            builder.AppendLine(
                $"Buffer clock: {clock}"
            );

            builder.AppendLine(
                $"Frozen: {frozen}"
            );

            builder.AppendLine(
                $"Windows: Normal={settings.NormalTicks}f | " +
                $"Jump={settings.JumpTicks}f | " +
                $"Dash={settings.DashTicks}f"
            );

            if (count == 0)
            {
                builder.AppendLine("No pending commands");
                return;
            }

            builder.AppendLine(
                "Command | Source Tick | Remaining"
            );

            for (int i = 0;
                i < InputBuffer.CommandCount;
                i++)
            {
                BufferCommand command =
                    (BufferCommand)i;

                if (!_simulation.TryGetBufferedInput(
                    player,
                    command,
                    out BufferedInput input))
                {
                    continue;
                }

                int remaining =
                    input.RemainingAt(clock);

                builder.Append(command);
                builder.Append(" | ");

                builder.Append(input.SourceTick);
                builder.Append(" | ");

                builder.Append(remaining);
                builder.Append("f / ");

                builder.Append(input.WindowTicks);
                builder.Append("f");

                builder.AppendLine();
            }
        }


        
        private void BuildFighterOverlay(
            StringBuilder builder,
            PlayerId player)
        {
            if (_simulation == null)
                return;

            FighterState fighter =
                _simulation.GetFighter(player);

            FighterMovementSettings movement =
                _simulation.GetMovementSettings(player);

            builder.AppendLine(
                $"{player} FIGHTER STATE"
            );

            builder.AppendLine(
                "--------------------------------"
            );

            // FSM.
            builder.AppendLine(
                $"State: {fighter.StateId}"
            );

            builder.AppendLine(
                $"StateFrame: {fighter.StateFrame}"
            );

            CharacterDefinition character = _simulation.GetCharacter(player);
            builder.AppendLine($"HP: {fighter.Health}/{character.MaxHealth}");
            FighterCombatData combat = fighter.CombatData;
            builder.AppendLine($"Combo taken: {(combat.ComboActive ? "active" : "ended")} | " +
                $"{combat.ComboHitCount} hits | {combat.ComboDamage} damage");
            builder.AppendLine($"Juggle: {combat.JuggleBudgetRemaining}/{character.ComboRules.JuggleBudget} | " +
                $"gravity {combat.GravityScalePermille / 10f:F0}%");
            if (fighter.StateId == FighterStateId.Knockdown || fighter.StateId == FighterStateId.Wakeup)
                builder.AppendLine($"Recovery: {fighter.StateId} {fighter.StunRemaining}f | " +
                    $"quick-rise {(combat.QuickRiseAvailable ? "available" : "used/unavailable")}");
            if (fighter.StateId == FighterStateId.Attack &&
                character.TryGetMove(fighter.ActiveMoveId, out MoveDefinition activeMove))
            {
                builder.AppendLine(
                    $"Move: {activeMove.Name} | frame {fighter.StateFrame + 1} | " +
                    $"{activeMove.Startup}/{activeMove.Active}/{activeMove.Recovery}f (total {activeMove.TotalFrames})"
                );
            }
            else
            {
                builder.AppendLine("Move: -");
            }
            if (_simulation.State.HasContact && _simulation.State.LastContact.Tick == _simulation.CurrentTick)
            {
                CombatContact contact = _simulation.State.LastContact;
                builder.AppendLine($"Last contact: {contact.Type} | damage {contact.Damage} | " +
                    $"combo {contact.ComboHitCount} ({contact.ComboDamage}) | scale {contact.DamageScalePermille / 10f:F0}% | " +
                    $"advantage {contact.FrameAdvantage:+#;-#;0}f");
            }
            builder.AppendLine("Boxes: hit red | hurt teal | push yellow | throw violet | proximity purple");

            builder.AppendLine(
                $"Facing: {fighter.Facing}"
            );

            // Position.
            builder.AppendLine(
                $"Position: ({fighter.PositionX}, " +
                $"{fighter.PositionY})"
            );

            builder.AppendLine(
                $"Position Raw: ({fighter.PositionX.Raw}, " +
                $"{fighter.PositionY.Raw})"
            );

            // Velocity.
            builder.AppendLine(
                $"Velocity/tick: ({fighter.VelocityX}, " +
                $"{fighter.VelocityY})"
            );

            builder.AppendLine(
                $"Velocity Raw: ({fighter.VelocityX.Raw}, " +
                $"{fighter.VelocityY.Raw})"
            );

            // Display conversion only.
            double speedXPerSecond =
                (double)fighter.VelocityX.Raw
                * SimInfo.TicksPerSecond
                / Fix.Scale;

            double speedYPerSecond =
                (double)fighter.VelocityY.Raw
                * SimInfo.TicksPerSecond
                / Fix.Scale;

            builder.AppendLine(
                $"Velocity/sec: " +
                $"({speedXPerSecond:F3}, " +
                $"{speedYPerSecond:F3})"
            );

            var air = _simulation.GetMobilitySettings(player);
            builder.AppendLine($"Jump prep/landing: {air.PreJumpTicks}/{air.LandingTicks} ticks");
            builder.AppendLine($"Launch Y / gravity: {air.JumpSpeed} / {air.Gravity}");
            builder.AppendLine($"Air dashes: {fighter.AirDashesUsed}/{air.MaxAirDashes}");
            // Movement Settings.
            builder.AppendLine(
                $"Walk F/B: " +
                $"{movement.ForwardWalkSpeed} / " +
                $"{movement.BackwardWalkSpeed}"
            );

            builder.AppendLine(
                $"Accel/Decel: " +
                $"{movement.GroundAcceleration} / " +
                $"{movement.GroundDeceleration}"
            );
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
            if (_stageView != null) _stageView.gameObject.SetActive(false);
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
