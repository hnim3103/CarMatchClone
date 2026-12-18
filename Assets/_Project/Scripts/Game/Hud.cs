using System;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    public sealed class Hud : MonoBehaviour {
        public event Action<Booster> BoosterPressed;
        public event Action RetryPressed;
        public event Action NextPressed;
        public event Action StartOverPressed;
        public event Action MutePressed;
        // Any panel or menu button, so the controller can play one click sound for all of them.
        public event Action ButtonClicked;

        static readonly Rect StartButton = new Rect(402, 10, 124, 46);
        static readonly Rect MuteButton = new Rect(402, 62, 124, 40);
        static readonly Rect Panel = new Rect(64, 365, 412, 200);
        static readonly Rect LeftButton = new Rect(92, 492, 168, 52);
        static readonly Rect RightButton = new Rect(280, 492, 168, 52);
        static readonly Rect RetryAlone = new Rect(186, 492, 168, 52);
        static readonly string[] Names = { "Undo", "Shuffle", "+ Slot", "Magnet" };
        readonly int[] _uses = new int[Names.Length];
        readonly bool[] _available = new bool[Names.Length];

        string _level;
        bool _result;
        bool _won;
        bool _confirm;
        bool _muted;
        Booster? _reward;
        Booster _shaking;
        float _shakeUntil;
        GUIStyle _button;
        GUIStyle _heading;
        GUIStyle _small;

        public void SetMuted(bool muted) => _muted = muted;

        public void ShowLevel(int levelId, int levelCount) {
            _level = $"Level {levelId}";
            _result = false;
            _confirm = false;
            _shakeUntil = 0;
        }

        public void SetBoosters(Func<Booster, int> usesLeft, Func<Booster, bool> canUse) {
            for (int i = 0; i < Names.Length; i++) {
                Booster booster = (Booster)i;
                _uses[i] = usesLeft(booster);
                _available[i] = _uses[i] > 0 && canUse(booster);
            }
        }

        public void Shake(Booster booster) {
            _shaking = booster;
            _shakeUntil = Time.unscaledTime + 0.18f;
        }

        public void ShowResult(bool won, Booster? reward) {
            _result = true;
            _won = won;
            _reward = reward;
        }

        Rect BoosterButton(int i) {
            float remaining = Mathf.Max(0, _shakeUntil - Time.unscaledTime);
            float shake = i == (int)_shaking ? 30f * remaining * Mathf.Sin(remaining * 85f) : 0;
            return new Rect(12 + 130 * i + shake, 870, 126, 72);
        }

        static Vector2 ToGui(Vector2 screenPos) {
            return (new Vector2(screenPos.x, Screen.height - screenPos.y) - Layout.Margin) / Layout.Scale;
        }

        bool BoosterEnabled(int i) => _available[i] && !_result && !_confirm;

        public bool Contains(Vector2 screenPos) {
            Vector2 gui = ToGui(screenPos);
            if (_confirm || (_result && Panel.Contains(gui)) || StartButton.Contains(gui) || MuteButton.Contains(gui)) {
                return true;
            }
            for (int i = 0; i < Names.Length; i++) {
                if (BoosterButton(i).Contains(gui)) {
                    return true;
                }
            }
            return false;
        }

        // The project reads input only through the Input System, and IMGUI clicks did not arrive in Play,
        // so the controller passes each press here; OnGUI only draws. Returns true if a button took it.
        public bool Press(Vector2 screenPos) {
            if (_level == null) {
                return false;
            }
            Vector2 gui = ToGui(screenPos);
            if (_confirm) {
                if (LeftButton.Contains(gui)) {
                    _confirm = false;
                    ButtonClicked?.Invoke();
                    return true;
                }
                if (RightButton.Contains(gui)) {
                    ButtonClicked?.Invoke();
                    StartOverPressed?.Invoke();
                    return true;
                }
            }
            else if (_result) {
                if ((_won ? LeftButton : RetryAlone).Contains(gui)) {
                    ButtonClicked?.Invoke();
                    RetryPressed?.Invoke();
                    return true;
                }
                if (_won && RightButton.Contains(gui)) {
                    ButtonClicked?.Invoke();
                    NextPressed?.Invoke();
                    return true;
                }
            }
            if (StartButton.Contains(gui)) {
                _confirm = true;
                ButtonClicked?.Invoke();
                return true;
            }
            if (MuteButton.Contains(gui)) {
                MutePressed?.Invoke();
                ButtonClicked?.Invoke();
                return true;
            }
            for (int i = 0; i < Names.Length; i++) {
                if (BoosterEnabled(i) && BoosterButton(i).Contains(gui)) {
                    BoosterPressed?.Invoke((Booster)i);
                    return true;
                }
            }
            return false;
        }

        // GUI.Button is kept for its look and hover state; its return value is ignored because Press acts.
        void OnGUI() {
            if (_level == null) {
                return;
            }
            if (_button == null) {
                _button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
                _heading = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                _small = new GUIStyle(_button) { fontSize = 18 };
            }

            Matrix4x4 original = GUI.matrix;
            bool enabled = GUI.enabled;
            GUI.matrix = Matrix4x4.TRS(Layout.Margin, Quaternion.identity, new Vector3(Layout.Scale, Layout.Scale, 1));
            GUI.Label(new Rect(12, 8, 160, 50), _level, _heading);
            GUI.Button(StartButton, "Start over", _small);
            GUI.Button(MuteButton, _muted ? "Sound off" : "Sound on", _small);
            for (int i = 0; i < Names.Length; i++) {
                GUI.enabled = enabled && BoosterEnabled(i);
                GUI.Button(BoosterButton(i), $"{Names[i]}\n{_uses[i]}", _button);
            }
            GUI.enabled = enabled;
            if (_confirm || _result) {
                DrawPanel();
            }
            GUI.matrix = original;
        }

        void DrawPanel() {
            GUI.Box(Panel, GUIContent.none);
            Rect title = new Rect(72, 378, 396, 60);
            if (_confirm) {
                GUI.Label(title, "Reset all progress?", _heading);
                GUI.Button(LeftButton, "Cancel", _button);
                GUI.Button(RightButton, "Start over", _button);
                return;
            }

            GUI.Label(title, _won ? "You win!" : "Tray full", _heading);
            if (_reward.HasValue) {
                GUI.Label(new Rect(72, 434, 396, 45), $"+1 {Names[(int)_reward.Value]}", _heading);
            }
            GUI.Button(_won ? LeftButton : RetryAlone, "Retry", _button);
            if (_won) {
                GUI.Button(RightButton, "Next", _button);
            }
        }
    }
}
