using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    public sealed class BoardView : MonoBehaviour {
        public event Action<int> CarArrived;

        readonly Dictionary<Garage, TextMesh> _counts = new Dictionary<Garage, TextMesh>();
        GameState _state;
        Transform _root;
        Camera _camera;
        Vector2Int _screenSize;
        CarView[] _cars;
        Vector3[] _trayTargets;
        MeshRenderer _lastSlot;
        float _holdUntil;

        public void Show(GameState state) {
            ClearLevel();
            _state = state;
            _camera = Camera.main;
            _root = new GameObject("Level").transform;
            _root.SetParent(transform, true);
            FitCamera();
            _root.rotation = Layout.LevelRotation;

            BuildBoard();
            _lastSlot = BuildSlots(state.Tray.Size, Layout.TrayY, Art.Tray);
            // The waiting row has no drawn slots: cars just park under the tray.
            _cars = new CarView[state.CarTotal];
            _trayTargets = new Vector3[state.CarTotal];
            for (int id = 0; id < _cars.Length; id++) {
                GameObject box = Box($"Car {id}", Vector3.zero, Vector3.one, Art.ColourOf(state.ColourOf(id)));
                CarView car = box.AddComponent<CarView>();
                car.Init(id, OnArrival);
                car.Place(Vector3.zero, false);
                _cars[id] = car;
            }

            _state.CarTaken += RememberTray;
            _state.TripleCleared += OnTriple;
            Refresh(true);
        }

        void OnArrival(int id) => CarArrived?.Invoke(id);
        void OnDestroy() => ClearLevel();

        void ClearLevel() {
            if (_state != null) {
                _state.CarTaken -= RememberTray;
                _state.TripleCleared -= OnTriple;
                _state = null;
            }
            if (_root != null) {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }
            _counts.Clear();
        }

        GameObject Box(string label, Vector3 point, Vector3 size, Color colour) {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(_root, false);
            box.transform.localPosition = point;
            box.transform.localScale = size;
            Destroy(box.GetComponent<Collider>());
            box.GetComponent<MeshRenderer>().sharedMaterial = Art.Make(colour);
            return box;
        }

        void BuildBoard() {
            Board board = _state.Board;
            for (int y = 0; y < board.Rows; y++) {
                for (int x = 0; x < board.Columns; x++) {
                    CellKind kind = board.KindAt(x, y);
                    Color colour = kind switch {
                        CellKind.Wall => Art.Wall,
                        CellKind.Garage => Art.Garage,
                        _ => Art.Road,
                    };
                    Box(kind.ToString(), Layout.Cell(board, x, y) + Vector3.forward * 0.3f,
                        new Vector3(0.96f, 0.96f, 0.18f), colour);
                }
            }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (Garage garage in _state.Garages) {
                var label = new GameObject("Garage count");
                label.transform.SetParent(_root, false);
                label.transform.localPosition = Layout.Cell(board, garage.X, garage.Y);
                TextMesh count = label.AddComponent<TextMesh>();
                count.font = font;
                count.fontSize = 64;
                count.characterSize = 0.08f;
                count.anchor = TextAnchor.MiddleCenter;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                _counts.Add(garage, count);
            }
        }

        MeshRenderer BuildSlots(int size, float y, Color colour) {
            MeshRenderer last = null;
            for (int i = 0; i < size; i++) {
                Vector3 point = Layout.Slot(size, i, y) + Vector3.forward * 0.3f;
                GameObject box = Box("Slot", point, new Vector3(0.94f, 0.94f, 0.12f), colour);
                last = box.GetComponent<MeshRenderer>();
            }
            return last;
        }

        // A triple leaves the tray before Sync. Capture its actual slots while Core still exposes them.
        void RememberTray(int car, int slot) {
            Tray tray = _state.Tray;
            for (int i = 0; i < tray.Cars.Count; i++) {
                _trayTargets[tray.Cars[i]] = Layout.Slot(tray.Size, i, Layout.TrayY);
            }
        }

        void OnTriple(IReadOnlyList<int> ids) {
            // The partners already in the tray wait for the newcomer, so all three pop together where it lands;
            // the rest of the tray closes the gap only after that.
            float landing = 0;
            foreach (int id in ids) {
                _cars[id].Drive(_trayTargets[id]);
                landing = Mathf.Max(landing, _cars[id].DriveLeft);
            }
            foreach (int id in ids) {
                _cars[id].Pop(landing - _cars[id].DriveLeft);
            }
            _holdUntil = Time.time + landing;
        }

        public void Sync() => Refresh(false);

        void Refresh(bool instant) {
            Board board = _state.Board;
            for (int y = 0; y < board.Rows; y++) {
                for (int x = 0; x < board.Columns; x++) {
                    int id = board.CarAt(x, y);
                    if (id != Board.NoCar) {
                        Position(id, Layout.Cell(board, x, y), instant);
                    }
                }
            }
            PositionRow(_state.Tray.Cars, _state.Tray.Size, Layout.TrayY, instant);
            PositionRow(_state.WaitingRow.Cars, _state.WaitingRow.Size, Layout.WaitingY, instant);
            foreach (Garage garage in _state.Garages) {
                _counts[garage].text = garage.Count.ToString();
                // Core exposes no queue enumerator. Read IDs from a private copy to locate hidden cars.
                Garage snapshot = garage.Clone();
                Vector3 point = Layout.Cell(board, garage.X, garage.Y);
                while (!snapshot.IsEmpty) {
                    _cars[snapshot.TakeNext()].Place(point, false);
                }
            }
            UpdateWarning();
        }

        void PositionRow(IReadOnlyList<int> ids, int size, float y, bool instant) {
            for (int i = 0; i < ids.Count; i++) {
                Position(ids[i], Layout.Slot(size, i, y), instant);
            }
        }

        void Position(int id, Vector3 point, bool instant) {
            if (instant) {
                _cars[id].Place(point, true);
            }
            else {
                _cars[id].Drive(point, Mathf.Max(0, _holdUntil - Time.time));
            }
        }

        public void Shake(int carId) => _cars[carId].Shake();

        void FitCamera() {
            Layout.Fit(_camera);
            _screenSize = new Vector2Int(Screen.width, Screen.height);
        }

        void EnsureCameraFit() {
            if (_screenSize.x != Screen.width || _screenSize.y != Screen.height) {
                FitCamera();
            }
        }

        void Update() {
            if (_state != null) {
                EnsureCameraFit();
                UpdateWarning();
            }
        }

        void UpdateWarning() {
            bool warn = _state.Tray.Cars.Count == _state.Tray.Size - 1 && Mathf.Repeat(Time.time, 0.72f) < 0.36f;
            Material material = Art.Make(warn ? Color.red : Art.Tray);
            if (_lastSlot.sharedMaterial != material) {
                _lastSlot.sharedMaterial = material;
            }
        }

        Vector2 LocalPoint(Vector2 screenPos) {
            EnsureCameraFit();
            // The camera is tilted, so a tap must be traced down to the level's plane, not taken at a fixed depth.
            Ray ray = _camera.ScreenPointToRay(screenPos);
            var plane = new Plane(_root.forward, _root.position);
            return plane.Raycast(ray, out float distance)
                ? (Vector2)_root.InverseTransformPoint(ray.GetPoint(distance))
                : new Vector2(float.NaN, float.NaN);
        }

        public bool TryGetCell(Vector2 screenPos, out int x, out int y) =>
            Layout.TryCell(_state.Board, LocalPoint(screenPos), out x, out y);

        public bool TryGetWaitingIndex(Vector2 screenPos, out int index) {
            Vector2 point = LocalPoint(screenPos);
            float first = Layout.Slot(_state.WaitingRow.Size, 0, Layout.WaitingY).x;
            index = Mathf.FloorToInt(point.x - first + 0.5f);
            return index >= 0 && index < _state.WaitingRow.Cars.Count
                && Mathf.Abs(point.y - Layout.WaitingY) <= 0.47f && Mathf.Abs(point.x - first - index) <= 0.47f;
        }
    }
}
