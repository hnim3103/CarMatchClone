using System;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarMatch.Game {
    public sealed class Hud : MonoBehaviour {
        public event Action<Booster> BoosterPressed;
        public event Action RetryPressed;
        public event Action NextPressed;
        public event Action StartOverPressed;
        public event Action MutePressed;
        // Any panel or menu button, so the controller can play one click sound for all of them.
        public event Action ButtonClicked;

        static readonly Rect RetryButton = new Rect(8, 12, 74, 84);
        static readonly Rect StartButton = new Rect(380, 12, 74, 84);
        static readonly Rect MuteButton = new Rect(458, 12, 74, 84);
        static readonly Rect Panel = new Rect(64, 365, 412, 200);
        static readonly Rect LeftButton = new Rect(92, 492, 168, 52);
        static readonly Rect RightButton = new Rect(280, 492, 168, 52);
        static readonly Rect RetryAlone = new Rect(186, 492, 168, 52);
        static readonly Rect LevelPill = new Rect(184, 20, 172, 57);
        static readonly Rect Ribbon = new Rect(76, 379, 388, 54);
        static readonly Rect RewardLine = new Rect(80, 438, 380, 44);
        static readonly Color Ink = new Color32(55, 54, 50, 255);
        static readonly Color Dim = new Color32(165, 181, 189, 220);
        static readonly string[] IconFiles = { "undo", "shuffle", "slot", "magnet" };
        static readonly GUIContent[] Names = {
            new GUIContent("Undo"), new GUIContent("Shuffle"), new GUIContent("+ Slot"), new GUIContent("Magnet")
        };
        static readonly GUIContent StartOver = new GUIContent("Start over");
        static readonly GUIContent SoundOn = new GUIContent("Sound on");
        static readonly GUIContent SoundOff = new GUIContent("Sound off");
        static readonly GUIContent Cancel = new GUIContent("Cancel");
        static readonly GUIContent ResetTitle = new GUIContent("Reset all progress?");
        static readonly GUIContent RetryTitle = new GUIContent("Restart this level?");
        static readonly GUIContent Retry = new GUIContent("Retry");
        static readonly GUIContent Next = new GUIContent("Next");
        static readonly GUIContent Win = new GUIContent("You win!");
        static readonly GUIContent Loss = new GUIContent("Tray full");
        readonly GUIContent[] _counts = new GUIContent[Names.Length];
        readonly Rect[] _boosters = new Rect[Names.Length];
        readonly Texture2D[] _icons = new Texture2D[Names.Length];
        readonly bool[] _available = new bool[Names.Length];

        GUIContent _level;
        bool _result;
        bool _won;
        bool _confirm;
        bool _confirmRetry; // which question the confirm panel asks: retry this level, or reset all progress
        bool _muted;
        GUIContent _reward;
        int _heldBooster = -1;
        Booster _shaking;
        float _shakeUntil;
        GUIStyle _button;
        GUIStyle _buttonDown;
        GUIStyle _panel;
        Texture2D _ribbon;
        GUIStyle _heading;
        GUIStyle _ribbonText;
        GUIStyle _label;
        GUIStyle _caption;
        GUIStyle _digits;
        Texture2D _pill;
        Texture2D _round;
        Texture2D _restart;
        Texture2D _speakerOn;
        Texture2D _speakerOff;
        Texture2D _badge;

        static Texture2D Load(string file) => Resources.Load<Texture2D>("Visuals/UI/" + file);

        static GUIStyle Skin(string file, int edge) {
            GUIStyle style = new GUIStyle { border = new RectOffset(edge, edge, edge, edge) };
            style.normal.background = Load(file);
            return style;
        }

        static GUIStyle Type(int size, Color colour) {
            GUIStyle style = new GUIStyle {
                alignment = TextAnchor.MiddleCenter,
                fontSize = size,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = colour;
            return style;
        }

        void Awake() {
            useGUILayout = false;
            _button = Skin("button", 26);
            _buttonDown = Skin("button_down", 26);
            _panel = Skin("panel", 26);
            _ribbon = Load("ribbon");
            _pill = Load("pill");
            _round = Load("round_button");
            _restart = Load("restart");
            _speakerOn = Load("speaker_on");
            _speakerOff = Load("speaker_off");
            _badge = Load("badge");
            _heading = Type(29, Color.white);
            _ribbonText = Type(29, Ink);
            _label = Type(21, Color.white);
            _caption = Type(14, Color.white);
            // "Start over" is wider than its 74 px button, so captions wrap instead of running into the next one.
            _caption.wordWrap = true;
            _caption.alignment = TextAnchor.UpperCenter;
            _digits = Type(18, Ink);
            for (int i = 0; i < Names.Length; i++) {
                _counts[i] = new GUIContent();
                _icons[i] = Load(IconFiles[i]);
                _boosters[i] = new Rect(18 + 129 * i, 827, 117, 125);
            }
        }

        public void SetMuted(bool muted) => _muted = muted;

        public void ShowLevel(int levelId, int levelCount) {
            _level = new GUIContent($"Level {levelId}");
            _heldBooster = -1;
            _result = false;
            _confirm = false;
            _shakeUntil = 0;
        }

        public void SetBoosters(Func<Booster, int> usesLeft, Func<Booster, bool> canUse) {
            for (int i = 0; i < Names.Length; i++) {
                Booster booster = (Booster)i;
                int count = usesLeft(booster);
                _counts[i].text = count.ToString();
                _available[i] = count > 0 && canUse(booster);
            }
        }

        public void Shake(Booster booster) {
            _shaking = booster;
            _shakeUntil = Time.unscaledTime + 0.18f;
        }

        public void ShowResult(bool won, Booster? reward) {
            _result = true;
            _won = won;
            _reward = reward.HasValue ? new GUIContent("+1 " + Names[(int)reward.Value].text) : null;
        }

        static Vector2 ToGui(Vector2 screenPos) {
            return (new Vector2(screenPos.x, Screen.height - screenPos.y) - Layout.Margin) / Layout.Scale;
        }

        bool BoosterEnabled(int i) => _available[i] && !_result && !_confirm;

        public bool Contains(Vector2 screenPos) {
            Vector2 gui = ToGui(screenPos);
            if (_confirm || (_result && Panel.Contains(gui)) || RetryButton.Contains(gui)
                || StartButton.Contains(gui) || MuteButton.Contains(gui)) {
                return true;
            }
            for (int i = 0; i < Names.Length; i++) {
                if (_boosters[i].Contains(gui)) {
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
            _heldBooster = -1;
            if (_confirm) {
                if (LeftButton.Contains(gui)) {
                    _confirm = false;
                    ButtonClicked?.Invoke();
                    return true;
                }
                if (RightButton.Contains(gui)) {
                    ButtonClicked?.Invoke();
                    (_confirmRetry ? RetryPressed : StartOverPressed)?.Invoke();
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
            if (RetryButton.Contains(gui)) {
                _confirm = true;
                _confirmRetry = true;
                ButtonClicked?.Invoke();
                return true;
            }
            if (StartButton.Contains(gui)) {
                _confirm = true;
                _confirmRetry = false;
                ButtonClicked?.Invoke();
                return true;
            }
            if (MuteButton.Contains(gui)) {
                MutePressed?.Invoke();
                ButtonClicked?.Invoke();
                return true;
            }
            for (int i = 0; i < Names.Length; i++) {
                if (BoosterEnabled(i) && _boosters[i].Contains(gui)) {
                    _heldBooster = i;
                    BoosterPressed?.Invoke((Booster)i);
                    return true;
                }
            }
            return false;
        }

        static void Plate(Rect rect, GUIStyle skin) {
            skin.Draw(rect, GUIContent.none, false, false, false, false);
        }

        void OnGUI() {
            if (_level == null || Event.current.type != EventType.Repaint) {
                return;
            }
            Matrix4x4 original = GUI.matrix;
            Color originalColour = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Layout.Margin, Quaternion.identity, new Vector3(Layout.Scale, Layout.Scale, 1));
            GUI.color = Color.white;
            GUI.DrawTexture(LevelPill, _pill);
            GUI.Label(LevelPill, _level, _heading);
            RoundButton(RetryButton, _restart, Retry);
            RoundButton(StartButton, _restart, StartOver);
            RoundButton(MuteButton, _muted ? _speakerOff : _speakerOn, _muted ? SoundOff : SoundOn);
            Pointer pointer = Pointer.current;
            bool held = pointer != null && pointer.press.isPressed;
            for (int i = 0; i < Names.Length; i++) {
                bool down = held && _heldBooster == i && _boosters[i].Contains(ToGui(pointer.position.ReadValue()));
                DrawBooster(_boosters[i], i, down);
            }
            if (_confirm || _result) {
                DrawPanel();
            }
            GUI.color = originalColour;
            GUI.matrix = original;
        }

        void RoundButton(Rect rect, Texture2D glyph, GUIContent caption) {
            float x = rect.center.x;
            GUI.DrawTexture(new Rect(x - 26, rect.y, 52, 52), _round);
            GUI.DrawTexture(new Rect(x - 20, rect.y + 5, 40, 40), glyph);
            GUI.Label(new Rect(rect.x, rect.y + 54, rect.width, 34), caption, _caption);
        }

        void DrawBooster(Rect rect, int i, bool down) {
            float remaining = Mathf.Max(0, _shakeUntil - Time.unscaledTime);
            float shake = i == (int)_shaking ? 30f * remaining * Mathf.Sin(remaining * 85f) : 0;
            float x = rect.center.x;
            bool enabled = BoosterEnabled(i);
            GUI.color = enabled ? Color.white : Dim;
            Plate(new Rect(x - 46, rect.y + 1, 92, 92), down ? _buttonDown : _button);
            GUI.DrawTexture(new Rect(x - 34 + shake, rect.y + (down ? 13 : 10), 68, 68), _icons[i]);
            Rect badge = new Rect(x + 22, rect.y + 64, 32, 32);
            GUI.DrawTexture(badge, _badge);
            GUI.Label(badge, _counts[i], _digits);
            GUI.Label(new Rect(rect.x, rect.y + 95, rect.width, 29), Names[i], _label);
            GUI.color = Color.white;
        }

        void ActionButton(Rect rect, GUIContent caption) {
            Plate(rect, _button);
            GUI.Label(rect, caption, _label);
        }

        void DrawPanel() {
            Plate(Panel, _panel);
            GUI.DrawTexture(Ribbon, _ribbon);
            GUIContent title = _confirm ? (_confirmRetry ? RetryTitle : ResetTitle) : _won ? Win : Loss;
            GUI.Label(new Rect(Ribbon.x, Ribbon.y - 3, Ribbon.width, Ribbon.height), title, _ribbonText);
            if (_confirm) {
                ActionButton(LeftButton, Cancel);
                ActionButton(RightButton, _confirmRetry ? Retry : StartOver);
                return;
            }
            if (_reward != null) {
                GUI.Label(RewardLine, _reward, _label);
            }
            ActionButton(_won ? LeftButton : RetryAlone, Retry);
            if (_won) {
                ActionButton(RightButton, Next);
            }
        }
    }
}
