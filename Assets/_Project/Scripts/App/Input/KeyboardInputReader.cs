
using System;
using UnityEngine.InputSystem;
using FG.Sim;

namespace FG.App
{
    /// <summary>
    /// Thu nhận input từ bàn phím P1.
    ///
    /// Không phải MonoBehaviour.
    /// SimulationRunner sở hữu và quản lý vòng đời.
    /// </summary>
    public sealed class KeyboardInputReader : IDisposable
    {
        // =========================================
        // 1. INTERNAL STATE
        // =========================================

        private readonly InputActionMap _map;

        private readonly InputTimeline _timeline =
            new InputTimeline();

        private bool _capturing;
        private bool _waitingForNeutral;
        private bool _disposed;

        public int OverflowCount { get; private set; }

        public int PendingCount =>
            _timeline.PendingCount;

        public InputButtons RawHeld =>
            _timeline.RawHeld;

        public bool WaitingForNeutral =>
            _waitingForNeutral;

        // =========================================
        // 2. CONSTRUCTOR
        // =========================================

        public KeyboardInputReader()
        {
            _map = new InputActionMap("P1");

            AddButton(
                "Left",
                "<Keyboard>/a",
                InputButtons.Left
            );

            AddButton(
                "Right",
                "<Keyboard>/d",
                InputButtons.Right
            );

            AddButton(
                "Down",
                "<Keyboard>/s",
                InputButtons.Down
            );

            AddButton(
                "Up",
                "<Keyboard>/w",
                InputButtons.Up
            );

            AddButton(
                "Light",
                "<Keyboard>/u",
                InputButtons.Light
            );

            AddButton(
                "Medium",
                "<Keyboard>/i",
                InputButtons.Medium
            );

            AddButton(
                "Heavy",
                "<Keyboard>/o",
                InputButtons.Heavy
            );
        }

        // =========================================
        // 3. CREATE INPUT ACTIONS
        // =========================================

        private void AddButton(
            string name,
            string binding,
            InputButtons button)
        {
            InputAction action = _map.AddAction(
                name,
                InputActionType.Button,
                binding
            );

            action.performed += context =>
            {
                Capture(
                    button,
                    true,
                    context.time
                );
            };

            action.canceled += context =>
            {
                Capture(
                    button,
                    false,
                    context.time
                );
            };
        }

        // =========================================
        // 4. CAPTURE CALLBACK
        // =========================================

        private void Capture(
            InputButtons button,
            bool isDown,
            double timestamp)
        {
            if (!_capturing || _waitingForNeutral)
                return;

            bool success = _timeline.TryEnqueue(
                button,
                isDown,
                timestamp
            );

            if (!success)
            {
                // Queue overflow: fail safely.
                OverflowCount++;

                _timeline.Clear();

                _waitingForNeutral = true;
            }
        }

        // =========================================
        // 5. RESUME INPUT
        // =========================================

        public void Resume()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(KeyboardInputReader)
                );
            }

            if (_capturing)
                return;

            _timeline.Clear();

            _capturing = true;

            // Chờ tất cả phím gameplay được thả.
            _waitingForNeutral = true;

            _map.Enable();
        }

        // =========================================
        // 6. SUSPEND INPUT
        // =========================================

        public void Suspend()
        {
            // Đặt false trước Disable vì Disable
            // có thể kích hoạt callback canceled.
            _capturing = false;

            _map.Disable();

            _timeline.Clear();

            _waitingForNeutral = true;
        }

        // =========================================
        // 7. RE-ARM INPUT AFTER FOCUS CHANGE
        // =========================================

        public void PollRearm()
        {
            if (!_capturing || !_waitingForNeutral)
                return;

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            bool anyGameplayKeyHeld =
                keyboard.wKey.isPressed ||
                keyboard.aKey.isPressed ||
                keyboard.sKey.isPressed ||
                keyboard.dKey.isPressed ||
                keyboard.uKey.isPressed ||
                keyboard.iKey.isPressed ||
                keyboard.oKey.isPressed;

            if (anyGameplayKeyHeld)
                return;

            _timeline.Clear();

            _waitingForNeutral = false;
        }

        // =========================================
        // 8. SAMPLE ONE SIMULATION TICK
        // =========================================

        public InputFrame Sample(double cutoff)
        {
            if (!_capturing || _waitingForNeutral)
                return InputFrame.Neutral;

            return _timeline.ReadThrough(cutoff);
        }

        // =========================================
        // 9. CLEANUP
        // =========================================

        public void Dispose()
        {
            if (_disposed)
                return;

            Suspend();

            _map.Dispose();

            _disposed = true;
        }
    }
}
