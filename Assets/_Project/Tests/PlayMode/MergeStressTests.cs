using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarMatch.Core;
using CarMatch.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarMatch.Tests {
    public sealed class MergeStressTests : InputTestFixture {
        const int FrameLimit = 1500;
        const int PictureLimit = 300;
        // Spread routine merge captures over all 15 runs instead of spending them on the first levels.
        const int RunPictureLimit = 20;
        int _runPictures;
        const string ProgressKey = "carmatch.progress.v1";
        const string MuteKey = "carmatch.sound.v1";
        readonly WaitForEndOfFrame _rendered = new WaitForEndOfFrame();
        readonly HashSet<string> _seen = new HashSet<string>();
        readonly List<string> _captures = new List<string>();
        readonly Stack<string> _routinePictures = new Stack<string>();
        readonly List<string> _firstLines = new List<string>();
        readonly List<string> _runs = new List<string>();
        readonly List<int> _visibleCars = new List<int>();
        Vector3[] _previous;
        bool[] _wasVisible;
        float?[] _descentColumn;
        StreamWriter _report;
        string _folder;
        GameController _game;
        Camera _camera;
        Mouse _mouse;
        int _interval;
        int _frame;
        int _pictures;
        int _violations;
        int _priorityPasses;
        int _fullTrayWaits;
        int[] _stillFrames;
        int[] _fullWaitFrames;
        bool[] _wasInTransit;
        bool _hadProgress;
        string _progress;
        bool _hadMute;
        int _mute;
        float _volume;
        float _captureDelta;

        public override void Setup() {
            base.Setup();
            _hadProgress = PlayerPrefs.HasKey(ProgressKey);
            _progress = PlayerPrefs.GetString(ProgressKey);
            _hadMute = PlayerPrefs.HasKey(MuteKey);
            _mute = PlayerPrefs.GetInt(MuteKey);
            _volume = AudioListener.volume;
            _captureDelta = Time.captureDeltaTime;
            PlayerPrefs.DeleteKey(ProgressKey);
            PlayerPrefs.SetInt(MuteKey, 1);
            // PNG encoding can take longer than an animation leg. Sample at a stable game-time cadence.
            Time.captureDeltaTime = 1f / 60f;
        }

        public override void TearDown() {
            try {
                if (_hadProgress) {
                    PlayerPrefs.SetString(ProgressKey, _progress);
                }
                else {
                    PlayerPrefs.DeleteKey(ProgressKey);
                }
                if (_hadMute) {
                    PlayerPrefs.SetInt(MuteKey, _mute);
                }
                else {
                    PlayerPrefs.DeleteKey(MuteKey);
                }
                PlayerPrefs.Save();
                AudioListener.volume = _volume;
                Time.captureDeltaTime = _captureDelta;
                _report?.Dispose();
                _report = null;
            }
            finally {
                base.TearDown();
            }
        }

        [UnityTest, Timeout(30 * 60 * 1000)]
        public IEnumerator RapidTapsAcrossAllLevels() {
            _folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/MergeSim"));
            Directory.CreateDirectory(_folder);
            foreach (string picture in Directory.GetFiles(_folder, "*.png")) {
                File.Delete(picture);
            }
            _report = new StreamWriter(Path.Combine(_folder, "report.txt"), false);
            _firstLines.Clear();
            _runs.Clear();
            _routinePictures.Clear();
            _pictures = 0;
            _violations = 0;
            _priorityPasses = 0;
            _fullTrayWaits = 0;
            _mouse = InputSystem.AddDevice<Mouse>();
            // Track both edges even when a one-frame tap is pressed and released in the same input update.
            _ = _mouse.press.wasPressedThisFrame;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            for (int wait = 0; wait < 120; wait++) {
                _game = Object.FindAnyObjectByType<GameController>();
                if (_game != null && _game.State != null) {
                    break;
                }
                yield return null;
            }
            Assert.That(_game != null && _game.State != null, Is.True, $"Game did not initialize. {_folder}");
            _camera = Camera.main;
            Assert.That(_camera, Is.Not.Null);
            for (int level = 0; level < _game.LevelCount; level++) {
                _seen.Clear();
                foreach (int interval in new[] { 1, 3, 6 }) {
                    _interval = interval;
                    _game.StartLevel(level);
                    _previous = _game.View.Cars.Select(car => car.transform.localPosition).ToArray();
                    _wasVisible = _game.View.Cars.Select(car => car.gameObject.activeInHierarchy).ToArray();
                    _stillFrames = new int[_previous.Length];
                    _fullWaitFrames = new int[_previous.Length];
                    _wasInTransit = new bool[_previous.Length];
                    _descentColumn = new float?[_previous.Length];
                    _runPictures = 0;
                    GameState state = _game.State;
                    int taken = 0;
                    int merges = 0;
                    state.CarTaken += (id, slot) => taken++;
                    state.TripleCleared += ids => merges++;
                    int quiet = 0;
                    for (_frame = 0; _frame < FrameLimit; _frame++) {
                        // Resume after Update and all animation coroutines, with these exact pixels available.
                        yield return null;
                        yield return _rendered;
                        _captures.Clear();
                        CheckMotion();
                        bool merging = _game.View.HasMerges;
                        quiet = merging || _game.View.IsBusy ? 0 : quiet + 1;
                        if (quiet >= 3) {
                            CheckSettled();
                            if (_game.View.BurstsShown != merges || GameObject.Find("Spark") != null) {
                                Violation("burst", $"shown={_game.View.BurstsShown} merges={merges}");
                            }
                        }
                        bool done = state.IsWon || state.IsLost;
                        if (_frame == FrameLimit - 1 && !(done && quiet >= 3)) {
                            Violation("timeout", $"accepted={taken} merges={merges} settledFrames={quiet}");
                        }
                        SavePictures(merging && _frame % 2 == 0);
                        if (done && quiet >= 3) {
                            break;
                        }
                        // Observe the initial settled board before the first tap. No input carries into a new run.
                        if (!done && _frame >= 2 && _frame < FrameLimit - 1 && (_frame - 2) % interval == 0
                            && ChooseTap(out Vector2 point)) {
                            MouseState down = new MouseState { position = point }.WithButton(MouseButton.Left);
                            InputSystem.QueueStateEvent(_mouse, down);
                            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
                        }
                    }
                    string outcome = state.IsWon ? "won" : state.IsLost ? "lost" : "unfinished";
                    _runs.Add($"L{_game.LevelId} interval={interval} {outcome} frames={Mathf.Min(_frame + 1, FrameLimit)} accepted={taken} merges={merges}");
                    _report.Flush();
                }
            }
            _report.WriteLine($"Summary: {_runs.Count} runs, {_violations} violations, {_fullTrayWaits} full-tray waits, {_priorityPasses} priority pass pair-frames, {_pictures} PNGs");
            foreach (string run in _runs) {
                _report.WriteLine(run);
            }
            _report.Flush();
            Assert.That(_violations, Is.Zero, string.Join("\n", _firstLines) + "\n" + _folder);
        }

        bool ChooseTap(out Vector2 point) {
            GameState state = _game.State;
            point = default;
            int best = -1;
            foreach ((int x, int y) in state.Board.CarsWithRoadOut()) {
                int id = state.Board.CarAt(x, y);
                int score = state.Tray.CountOf(state.ColourOf(id));
                CarView car = _game.View.Cars[id];
                if (score <= best || _game.IsParking(id) || !car.gameObject.activeInHierarchy) {
                    continue;
                }
                Vector2 screen = _camera.WorldToScreenPoint(car.transform.position);
                if (_game.View.TryGetCell(screen, out int hitX, out int hitY) && hitX == x && hitY == y) {
                    best = score;
                    point = screen;
                }
            }
            if (best < 0 || (best == 0 && state.Tray.Cars.Count >= state.Tray.Size - 2 && (_frame / _interval) % 2 == 0)) {
                for (int i = 0; i < state.WaitingRow.Cars.Count; i++) {
                    CarView car = _game.View.Cars[state.WaitingRow.Cars[i]];
                    Vector2 screen = _camera.WorldToScreenPoint(car.transform.position);
                    if (car.gameObject.activeInHierarchy && _game.View.TryGetWaitingIndex(screen, out int hit) && i == hit) {
                        point = screen;
                        return true;
                    }
                }
            }
            return best >= 0;
        }

        static bool Finite(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);

        void CheckMotion() {
            BoardView view = _game.View;
            bool full = view.AllPadsOwned();
            _visibleCars.Clear();
            for (int id = 0; id < view.Cars.Count; id++) {
                CarView car = view.Cars[id];
                if (!car.gameObject.activeInHierarchy) {
                    _stillFrames[id] = 0;
                    _fullWaitFrames[id] = 0;
                    continue;
                }
                Vector3 position = car.VisualPosition;
                Vector3 vp = Finite(position) ? _camera.WorldToViewportPoint(position) : position;
                if (!Finite(position) || !Finite(vp) || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f || vp.z <= 0) {
                    Violation("offscreen", $"{Where(id)} viewport={vp:F3}");
                }
                Vector3 at = car.transform.localPosition;
                Vector3 before = _previous[id];
                bool stationary = car.InTransit && _wasVisible[id] && before == at;
                _stillFrames[id] = stationary && !full ? _stillFrames[id] + 1 : 0;
                _fullWaitFrames[id] = stationary && full ? _fullWaitFrames[id] + 1 : 0;
                if (_fullWaitFrames[id] == 90) {
                    _fullTrayWaits++;
                }
                if (_stillFrames[id] == 90) {
                    Violation("stalled", $"{Where(id)} stationary for 90 frames");
                }
                if (before.y >= Layout.LaneY && at.y < Layout.LaneY && at.y >= Layout.TrayY) {
                    _descentColumn[id] = before.x;
                }
                if (_descentColumn[id].HasValue && Mathf.Abs(at.x - _descentColumn[id].Value) > 0.001f) {
                    Violation("descent", $"{Where(id)} column={_descentColumn[id]:F3} root={at:F3}");
                }
                if (at.y <= Layout.TrayY || at.y >= Layout.LaneY) {
                    _descentColumn[id] = null;
                }
                if (_game.State.IsLost && (car.Expression != Face.Sad || !car.FaceVisible)) {
                    Violation("loss-face", $"{Where(id)} expression={car.Expression} visible={car.FaceVisible}");
                }
                foreach (int other in _visibleCars) {
                    if (view.ConvergingTogether(id, other)) {
                        continue;
                    }
                    Vector3 relative = at - view.Cars[other].transform.localPosition;
                    Vector3 start = _wasVisible[id] && _wasVisible[other] ? before - _previous[other] : relative;
                    Vector3 delta = relative - start;
                    // The closest approach can fall between samples when two cars exchange places.
                    float fraction = delta.sqrMagnitude > 0 ? Mathf.Clamp01(-Vector3.Dot(start, delta) / delta.sqrMagnitude) : 0;
                    if ((start + delta * fraction).magnitude < 0.55f || Vector3.Distance(position, view.Cars[other].VisualPosition) < 0.55f) {
                        if (PriorityPass(car, view.Cars[other]) || PriorityPass(view.Cars[other], car)) {
                            _priorityPasses++;
                        }
                        else {
                            Violation("overlap", $"{Where(id)} {Where(other)}");
                        }
                    }
                    // Bodies are 0.78 x 0.8: centres 0.55-0.72 apart still overlap on screen.
                    else if (Mathf.Abs(relative.x) < 0.72f && Mathf.Abs(relative.y) < 0.72f
                        && !PriorityPass(car, view.Cars[other]) && !PriorityPass(view.Cars[other], car)) {
                        Violation("body", $"{Where(id)} {Where(other)}");
                    }
                }
                _visibleCars.Add(id);
            }
            for (int id = 0; id < view.Cars.Count; id++) {
                _previous[id] = view.Cars[id].transform.localPosition;
                _wasVisible[id] = view.Cars[id].gameObject.activeInHierarchy;
                _wasInTransit[id] = view.Cars[id].InTransit;
            }
        }

        bool PriorityPass(CarView older, CarView younger) {
            if (older.TapRank == 0 || older.TapRank >= younger.TapRank || !_wasVisible[older.Id] || !_wasVisible[younger.Id]
                || !(older.InTransit || _wasInTransit[older.Id]) || !(younger.InTransit || _wasInTransit[younger.Id])) {
                return false;
            }
            Vector3 from = _previous[older.Id];
            Vector3 youngFrom = _previous[younger.Id];
            Vector3 youngStep = younger.transform.localPosition - youngFrom;
            // A stationary older car or a younger car driving into it is a violation.
            return older.transform.localPosition != from && Vector3.Dot(youngStep, from - youngFrom) <= 0;
        }

        void CheckSettled() {
            GameState state = _game.State;
            BoardView view = _game.View;
            HashSet<int> present = new HashSet<int>(state.WaitingRow.Cars);
            foreach ((int x, int y) in state.Board.CarCells()) {
                int id = state.Board.CarAt(x, y);
                present.Add(id);
                CheckPosition(id, view.CellWorld(x, y), "grid");
                CheckEyes(id, state.Board.CanLeave(x, y));
            }
            for (int slot = 0; slot < state.Tray.Cars.Count; slot++) {
                int id = state.Tray.Cars[slot];
                present.Add(id);
                CheckPosition(id, view.TraySlotWorld(slot), "slot");
                Vector3 scale = view.Cars[id].VisualScale;
                // ResetVisual restores unit scale on the animated child.
                if (!Finite(scale) || Vector3.Distance(scale, Vector3.one) > 0.02f) {
                    Violation("scale", $"{Where(id)} scale={scale:F3}");
                }
                if (slot > 0) {
                    int left = state.Tray.Cars[slot - 1];
                    if (_camera.WorldToScreenPoint(view.Cars[left].VisualPosition).x >= _camera.WorldToScreenPoint(view.Cars[id].VisualPosition).x) {
                        Violation("order", $"{Where(left)} must precede {Where(id)}");
                    }
                }
                // PositionRow enables parked faces on both the tray and waiting row.
                CheckEyes(id, true);
            }
            foreach (int id in state.WaitingRow.Cars) {
                CheckEyes(id, true);
            }
            for (int id = 0; id < view.Cars.Count; id++) {
                if (view.Cars[id].gameObject.activeInHierarchy && !present.Contains(id)) {
                    Violation("ghost", Where(id));
                }
            }
        }

        void CheckEyes(int id, bool expected) {
            CarView car = _game.View.Cars[id];
            if (_game.State.IsLost) {
                expected = true;
            }
            if (car.FaceVisible != expected) {
                Violation("eyes", $"{Where(id)} expectedVisible={expected}");
            }
        }

        void CheckPosition(int id, Vector3 expected, string check) {
            CarView car = _game.View.Cars[id];
            Vector3 position = car.transform.position;
            if (!car.gameObject.activeInHierarchy || !Finite(position) || Vector3.Distance(position, expected) > 0.03f) {
                Violation(check, $"{Where(id)} root={position:F3} expected={expected:F3} active={car.gameObject.activeInHierarchy}");
            }
        }

        string Where(int id) => $"car={id} visual={_game.View.Cars[id].VisualPosition:F3} [{_game.View.Cars[id].DebugState} merging={_game.View.IsMerging(id)} tray={_game.State.Tray.Cars.Count}]";

        void Violation(string check, string detail) {
            string line = $"L{_game.LevelId} interval={_interval} frame={_frame} {check} {detail}";
            _violations++;
            _report.WriteLine(line);
            if (_firstLines.Count < 20) {
                _firstLines.Add(line);
            }
            if (_seen.Add(check)) {
                _captures.Add("_" + check);
            }
        }

        void SavePictures(bool routine) {
            if (routine && _runPictures < RunPictureLimit && _pictures + _captures.Count < PictureLimit) {
                _captures.Add("");
                _runPictures++;
            }
            if (_captures.Count == 0) {
                return;
            }
            Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
            try {
                byte[] png = texture.EncodeToPNG();
                foreach (string suffix in _captures) {
                    // First violations take priority even when earlier merges exhausted the budget.
                    if (_pictures == PictureLimit) {
                        File.Delete(_routinePictures.Pop());
                        _pictures--;
                    }
                    string name = $"L{_game.LevelId}_i{_interval}_f{_frame}{suffix}.png";
                    string path = Path.Combine(_folder, name);
                    File.WriteAllBytes(path, png);
                    _pictures++;
                    if (suffix.Length == 0) {
                        _routinePictures.Push(path);
                    }
                }
            }
            finally {
                Object.Destroy(texture);
            }
        }
    }
}
