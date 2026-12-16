using System;
using System.Collections;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    public sealed class BoardView : MonoBehaviour {
        public event Action<int> CarArrived;
        public event Action TriplePopped;

        readonly Dictionary<Garage, TextMesh> _counts = new Dictionary<Garage, TextMesh>();
        GameState _state;
        Transform _root;
        Camera _camera;
        Vector2Int _screenSize;
        CarView[] _cars;
        Vector3[] _trayTargets;
        MeshRenderer _lastSlot;
        int _merging;
        readonly HashSet<int> _waiting = new HashSet<int>();
        int _roadCar = Board.NoCar;
        readonly List<Vector3> _road = new List<Vector3>();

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
                var root = new GameObject($"Car {id}");
                root.transform.SetParent(_root, false);
                CarView car = root.AddComponent<CarView>();
                car.Init(id, Art.ColourOf(state.ColourOf(id)), OnArrival);
                car.Place(Vector3.zero, false);
                _cars[id] = car;
            }

            _state.CarLeftGrid += OnCarLeftGrid;
            _state.CarTaken += OnCarTaken;
            _state.TripleCleared += OnTriple;
            Refresh(true);
        }

        void OnArrival(int id) => CarArrived?.Invoke(id);
        void OnDestroy() => ClearLevel();

        void ClearLevel() {
            StopAllCoroutines();
            _merging = 0;
            if (_state != null) {
                _state.CarLeftGrid -= OnCarLeftGrid;
                _state.CarTaken -= OnCarTaken;
                _state.TripleCleared -= OnTriple;
                _state = null;
            }
            if (_root != null) {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }
            _counts.Clear();
            _waiting.Clear();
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
                GameObject box = Box("Slot", point, new Vector3(0.96f, 0.96f, 0.12f), colour);
                last = box.GetComponent<MeshRenderer>();
            }
            return last;
        }

        // Runs before Core clears a triple, so the newcomer drives to its real slot next to its colour
        // and the cars on its right are pushed over to make room.
        void OnCarTaken(int car, int slot) {
            _cars[car].SetParkedFaceVisible(true);
            Tray tray = _state.Tray;
            for (int i = 0; i < tray.Cars.Count; i++) {
                int id = tray.Cars[i];
                _trayTargets[id] = Layout.Slot(tray.Size, i, Layout.TrayY);
                if (id == car && (id == _roadCar || _waiting.Contains(id))) {
                    _cars[id].DriveToSlot(_road, _trayTargets[id]);
                }
                else {
                    _cars[id].Drive(_trayTargets[id]);
                }
            }
            _road.Clear();
            _roadCar = Board.NoCar;
        }

        // Core found the road; the car follows it cell by cell, leaves below the bottom row, then heads for the tray.
        void OnCarLeftGrid(int car, IReadOnlyList<(int x, int y)> road) {
            Board board = _state.Board;
            _road.Clear();
            foreach ((int x, int y) in road) {
                _road.Add(Layout.Cell(board, x, y));
            }
            _roadCar = car;
        }

        void OnTriple(IReadOnlyList<int> ids) => StartCoroutine(Merge(new List<int>(ids)));

        // Newcomer lands, the three slide into the middle one and pop, and only then does the tray close the gap.
        IEnumerator Merge(List<int> ids) {
            _merging++;

            foreach (int id in ids) {
                _cars[id].SetFace(Face.Excited);
            }
            yield return new WaitUntil(() => ids.TrueForAll(id => _cars[id].DriveLeft == 0));

            Vector3 middle = _trayTargets[ids[ids.Count / 2]];
            foreach (int id in ids) {
                _cars[id].Drive(middle);
            }
            yield return new WaitUntil(() => ids.TrueForAll(id => _cars[id].DriveLeft == 0));

            TriplePopped?.Invoke();
            foreach (int id in ids) {
                _cars[id].Pop();
            }
            yield return new WaitForSeconds(CarView.PopTime);

            _merging--;
            if (_merging == 0) {
                PositionRow(_state.Tray.Cars, _state.Tray.Size, Layout.TrayY, false);
            }
        }

        public void Sync() => Refresh(false);

        // True while anything on the board still moves. Screens that end a level wait for this, so any new
        // animation must keep it true until it finishes (see 02_ARCHITECTURE.md).
        public bool IsBusy {
            get {
                if (_merging > 0) {
                    return true;
                }
                foreach (CarView car in _cars) {
                    if (car.IsBusy) {
                        return true;
                    }
                }
                return false;
            }
        }

        void Refresh(bool instant) {
            Board board = _state.Board;
            var free = new HashSet<(int, int)>(board.CarsWithRoadOut());
            for (int y = 0; y < board.Rows; y++) {
                for (int x = 0; x < board.Columns; x++) {
                    int id = board.CarAt(x, y);
                    if (id != Board.NoCar) {
                        Position(id, Layout.Cell(board, x, y), instant);
                        _cars[id].SetParkedFaceVisible(free.Contains((x, y)));
                    }
                }
            }
            if (_merging == 0) {
                PositionRow(_state.Tray.Cars, _state.Tray.Size, Layout.TrayY, instant);
            }
            _waiting.Clear();
            _waiting.UnionWith(_state.WaitingRow.Cars);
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
                _cars[ids[i]].SetParkedFaceVisible(true);
            }
        }

        void Position(int id, Vector3 point, bool instant) {
            if (instant) {
                _cars[id].Place(point, true);
            }
            else {
                _cars[id].Drive(point);
            }
        }

        public void Shake(int carId) => _cars[carId].Shake();

        public void ShowLoss() {
            foreach (CarView car in _cars) {
                // Include cars released by Core that the next Sync will make visible.
                car.SetFace(Face.Sad);
            }
        }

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
