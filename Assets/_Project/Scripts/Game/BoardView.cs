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
        Material _boardMaterial;
        MaterialPropertyBlock _tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        bool _warningLit;
        int _merging;
        readonly HashSet<int> _mergingIds = new HashSet<int>();
        // Tray slot shown for each car, and the slots still held by cars that are merging.
        // Core removes a triple at once, but on screen it stays until the pop, so later taps must not park on it.
        readonly Dictionary<int, int> _traySlot = new Dictionary<int, int>();
        readonly Dictionary<int, int> _heldSlot = new Dictionary<int, int>();
        // When the tray has no room beside a merge, a newcomer waits in the lane until the merges running when it
        // was taken have popped; that is the only case where a car stops.
        int _mergeToken;
        readonly HashSet<int> _activeMerges = new HashSet<int>();
        readonly Dictionary<int, HashSet<int>> _heldBy = new Dictionary<int, HashSet<int>>();
        bool _trayCrowded;
        // A moving car keeps this distance behind a moving car ahead of it going the same way.
        const float FollowGap = 0.9f;
        const float FollowWidth = 0.5f;

        internal IReadOnlyList<CarView> Cars => _cars;
        internal IReadOnlyCollection<int> MergingIds => _mergingIds;
        internal Vector3 TraySlotWorld(int index) => _root.TransformPoint(Layout.Slot(_state.Tray.Size, index, Layout.TrayY));
        internal Vector3 CellWorld(int x, int y) => _root.TransformPoint(Layout.Cell(_state.Board, x, y));

        readonly HashSet<int> _waiting = new HashSet<int>();
        int _roadCar = Board.NoCar;
        readonly List<Vector3> _road = new List<Vector3>();

        void Awake() {
            _boardMaterial = Resources.Load<Material>("Visuals/Board");
            _tint = new MaterialPropertyBlock();
            Light key = RenderSettings.sun;
            if (key == null) {
                key = FindAnyObjectByType<Light>();
            }
            if (key == null) {
                key = new GameObject("Board key light").AddComponent<Light>();
                key.transform.SetParent(transform, false);
                key.type = LightType.Directional;
            }
            key.transform.rotation = Quaternion.LookRotation(new Vector3(-0.4f, 0.5f, -1f));
            key.color = Art.KeyLight;
            key.intensity = 1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Art.AmbientFill;
        }

        public void Show(GameState state) {
            ClearLevel();
            _state = state;
            _camera = Camera.main;
            _root = new GameObject("Level").transform;
            _root.SetParent(transform, true);
            FitCamera();
            _root.rotation = Layout.LevelRotation;

            BuildBoard();
            _lastSlot = BuildSlots(state.Tray.Size);
            _warningLit = false;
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
            _mergingIds.Clear();
            _traySlot.Clear();
            _heldSlot.Clear();
            _activeMerges.Clear();
            _heldBy.Clear();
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

        MeshRenderer Box(string label, Transform parent, Vector3 point, Vector3 size, Color colour) {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = point;
            box.transform.localScale = size;
            Destroy(box.GetComponent<Collider>());
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _boardMaterial;
            Tint(renderer, colour);
            return renderer;
        }

        void Tint(MeshRenderer renderer, Color colour) {
            _tint.SetColor(BaseColor, colour);
            renderer.SetPropertyBlock(_tint);
        }

        void BuildBoard() {
            Board board = _state.Board;
            for (int y = 0; y < board.Rows; y++) {
                for (int x = 0; x < board.Columns; x++) {
                    CellKind kind = board.KindAt(x, y);
                    Vector3 cell = Layout.Cell(board, x, y);
                    if (kind == CellKind.Road) {
                        Box("Road", _root, cell + Vector3.forward * 0.25f, new Vector3(0.96f, 0.96f, 0.08f), Art.Road);
                    }
                    else if (kind == CellKind.Wall) {
                        Box("Wall", _root, cell + Vector3.forward * 0.12f, new Vector3(0.92f, 0.92f, 0.34f), Art.Wall);
                        Box("Wall cap", _root, cell + Vector3.back * 0.08f, new Vector3(0.96f, 0.96f, 0.06f), Art.WallEdge);
                    }
                }
            }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (Garage garage in _state.Garages) {
                BuildGarage(board, garage, font);
            }
        }

        void BuildGarage(Board board, Garage garage, Font font) {
            Transform shell = new GameObject("Garage").transform;
            shell.SetParent(_root, false);
            shell.localPosition = Layout.Cell(board, garage.X, garage.Y);
            Vector3 exit = Layout.Cell(board, garage.FrontX, garage.FrontY) - shell.localPosition;
            shell.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.down, exit, Vector3.forward), Vector3.forward);
            // Set back the roof so the dark threshold marks the exit even when the door faces away.
            Box("Threshold", shell, new Vector3(0, 0, 0.25f), new Vector3(0.94f, 0.96f, 0.08f), Art.Opening);
            Box("Back", shell, new Vector3(0, 0.42f, 0.01f), new Vector3(0.94f, 0.12f, 0.40f), Art.Garage);
            for (int side = -1; side <= 1; side += 2) {
                Box("Jamb", shell, new Vector3(side * 0.42f, -0.06f, 0.01f), new Vector3(0.10f, 0.84f, 0.40f), Art.Garage);
            }
            Box("Roof and lintel", shell, new Vector3(0, 0.21f, -0.24f), new Vector3(0.94f, 0.54f, 0.10f), Art.Garage);

            Transform label = new GameObject("Garage count").transform;
            label.SetParent(shell, false);
            label.localPosition = new Vector3(0, 0.18f, -0.39f);
            label.rotation = _camera.transform.rotation;
            TextMesh count = label.gameObject.AddComponent<TextMesh>();
            count.font = font;
            count.fontSize = 64;
            count.characterSize = 0.075f;
            count.anchor = TextAnchor.MiddleCenter;
            count.color = Art.Count;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _counts.Add(garage, count);
        }

        MeshRenderer BuildSlots(int size) {
            MeshRenderer last = null;
            for (int i = 0; i < size; i++) {
                Vector3 point = Layout.Slot(size, i, Layout.TrayY);
                Box("Pad rim", _root, point + Vector3.forward * 0.32f, new Vector3(0.96f, 0.96f, 0.14f), Art.TrayRim);
                last = Box("Pad inset", _root, point + Vector3.forward * 0.24f, new Vector3(0.84f, 0.84f, 0.02f), Art.Tray);
            }
            return last;
        }

        // Runs before Core clears a triple, so the newcomer drives to its real slot next to its colour
        // and the cars on its right are pushed over to make room.
        void OnCarTaken(int car, int slot) {
            _cars[car].SetParkedFaceVisible(true);
            Tray tray = _state.Tray;
            AssignTraySlots(car);
            for (int i = 0; i < tray.Cars.Count; i++) {
                int id = tray.Cars[i];
                if (id == car && (id == _roadCar || _waiting.Contains(id))) {
                    if (_trayCrowded) {
                        _heldBy[id] = new HashSet<int>(_activeMerges);
                        _cars[id].HoldAtLane(true);
                    }
                    _cars[id].DriveToSlot(_road, _trayTargets[id]);
                }
                else if (!_trayCrowded || id == car) {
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
            _mergingIds.UnionWith(ids);
            int token = ++_mergeToken;
            _activeMerges.Add(token);
            foreach (int id in ids) {
                if (_traySlot.TryGetValue(id, out int slot)) {
                    _heldSlot[id] = slot;
                }
            }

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

            _mergingIds.ExceptWith(ids);
            foreach (int id in ids) {
                _heldSlot.Remove(id);
                _traySlot.Remove(id);
            }
            _merging--;
            _activeMerges.Remove(token);
            PositionTray(false);
            ReleaseHeld(token);
        }

        void ReleaseHeld(int token) {
            var released = new List<int>();
            foreach (KeyValuePair<int, HashSet<int>> held in _heldBy) {
                held.Value.Remove(token);
                if (held.Value.Count == 0) {
                    released.Add(held.Key);
                }
            }
            foreach (int id in released) {
                _heldBy.Remove(id);
                _cars[id].Drive(_trayTargets[id]);
                _cars[id].HoldAtLane(false);
            }
        }

        // Tray cars keep Core's order but skip slots held by a merge still on screen. If they do not fit beside
        // those slots the tray is crowded: every car gets its slot after the pop, and parked cars wait for it.
        // While crowded only the newcomer gets a slot: parked cars keep the one they are really in, because a merge
        // that starts now holds the slots its cars occupy, not where they would go after the pop.
        void AssignTraySlots(int newcomer) {
            IReadOnlyList<int> cars = _state.Tray.Cars;
            int size = _state.Tray.Size;
            _trayCrowded = _heldSlot.Count > 0 && cars.Count + _heldSlot.Count > size;
            int next = 0;
            for (int i = 0; i < cars.Count; i++) {
                int id = cars[i];
                if (_heldSlot.TryGetValue(id, out int kept)) {
                    _traySlot[id] = kept;
                    continue;
                }
                if (_trayCrowded) {
                    if (id != newcomer) {
                        continue;
                    }
                    next = i;
                }
                else {
                    while (_heldSlot.ContainsValue(next)) {
                        next++;
                    }
                }
                _traySlot[id] = next;
                _trayTargets[id] = Layout.Slot(size, next, Layout.TrayY);
                next++;
            }
        }

        void PositionTray(bool instant) {
            AssignTraySlots(Board.NoCar);
            if (_trayCrowded) {
                return;
            }
            foreach (int id in _state.Tray.Cars) {
                Position(id, _trayTargets[id], instant);
                _cars[id].SetParkedFaceVisible(true);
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
            PositionTray(instant);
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
                UpdateTraffic();
            }
        }

        // Cars leaving one after another share the same column and lane; each queues behind the one ahead
        // instead of driving through it. Legs are straight lines, so only a car on the same heading counts and two cars never wait on each other.
        void UpdateTraffic() {
            foreach (CarView car in _cars) {
                Vector3 direction = car.MoveDirection;
                bool yielding = false;
                if (car.OnRoad && !_mergingIds.Contains(car.Id)) {
                    Vector3 at = car.transform.localPosition;
                    foreach (CarView other in _cars) {
                        // Never queue behind a car that is itself queuing, so the front car always moves and nothing deadlocks.
                        if (other == car || !other.OnRoad || other.Yielding || _mergingIds.Contains(other.Id)) {
                            continue;
                        }
                        Vector3 offset = other.transform.localPosition - at;
                        float ahead = Vector3.Dot(offset, direction);
                        if (ahead <= 0 || ahead > FollowGap || (offset - direction * ahead).magnitude > FollowWidth) {
                            continue;
                        }
                        if (Vector3.Dot(other.MoveDirection, direction) > 0.9f) {
                            yielding = true;
                            break;
                        }
                    }
                }
                car.Yielding = yielding;
            }
        }

        void UpdateWarning() {
            bool warn = _state.Tray.Cars.Count == _state.Tray.Size - 1 && Mathf.Repeat(Time.time, 0.72f) < 0.36f;
            if (warn != _warningLit) {
                Tint(_lastSlot, warn ? Art.Warning : Art.Tray);
                _warningLit = warn;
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
