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

        MeshRenderer _lastSlot;
        Material _boardMaterial;
        Material _groundMaterial;
        Material _roadMaterial;
        Transform _ground;
        readonly List<Mesh> _levelMeshes = new List<Mesh>();
        MaterialPropertyBlock _tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        bool _warningLit;
        sealed class Trio {
            internal readonly List<int> Cars;
            internal bool Pinned;
            internal bool Converging;

            internal Trio(IReadOnlyList<int> cars) {
                Cars = new List<int>(cars);
            }
        }

        // Core insertion order with departing groups retained until their last visible frame.
        readonly List<int> _order = new List<int>();
        readonly List<int> _arrivals = new List<int>();
        readonly List<Trio> _trios = new List<Trio>();
        int _lastTapRank;
        int[] _slots;
        Trio[] _membership;
        const float Clearance = 0.8f;
        const float MaxDriveRate = 2f; // Sets how fast the game looks: queued cars mostly drive at this limit.
        const float MaxFrameTravel = 0.59999f; // Leave room for position rounding.
        const float ArrivalGap = 0.05f;
        const float QueuedTripTime = 0.32f;
        const int SparkCount = 8;
        const float SparkTime = 0.3f;
        const float SparkReach = 0.95f;
        const float SparkSize = 0.2f;
        int _liveBursts;

        internal IReadOnlyList<CarView> Cars => _cars;
        internal bool HasMerges => _trios.Count > 0;
        internal int BurstsShown { get; private set; }
        internal bool IsMerging(int id) => _membership[id] != null;
        internal bool ConvergingTogether(int a, int b) => _membership[a] != null
            && _membership[a].Converging && _membership[a] == _membership[b];
        internal bool AllPadsOwned() {
            for (int pad = 0; pad < _state.Tray.Size; pad++) {
                Vector3 point = Slot(pad);
                bool owned = false;
                foreach (int id in _order) {
                    CarView car = _cars[id];
                    if ((_membership[id]?.Pinned == true && _slots[id] == pad)
                        || (car.Descending && car.LegEnd == point)
                        || (!car.Incoming && car.transform.localPosition == point)) {
                        owned = true;
                        break;
                    }
                }
                if (!owned) {
                    return false;
                }
            }
            return true;
        }

        internal Vector3 TraySlotWorld(int index) => _root.TransformPoint(Layout.Slot(_state.Tray.Size, index, Layout.TrayY));
        internal Vector3 CellWorld(int x, int y) => _root.TransformPoint(Layout.Cell(_state.Board, x, y));

        readonly HashSet<int> _garageExits = new HashSet<int>();
        readonly List<Vector3> _road = new List<Vector3>();

        void Awake() {
            _boardMaterial = Resources.Load<Material>("Visuals/Board");
            _groundMaterial = PavingMaterial("ground");
            _roadMaterial = PavingMaterial("road");
            _roadMaterial.mainTextureScale = Vector2.one * 0.5f;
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
            _root.rotation = Layout.LevelRotation;
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "Paved ground";
            // CreatePrimitive fails in a build unless the exact collider type is named somewhere in code.
            Destroy(ground.GetComponent<MeshCollider>());
            ground.GetComponent<MeshRenderer>().sharedMaterial = _groundMaterial;
            _ground = ground.transform;
            _ground.SetParent(_root, false);
            _ground.localPosition = Vector3.forward * 0.55f;
            FitCamera();

            BuildBoard();
            _lastSlot = BuildSlots(state.Tray.Size);
            _warningLit = false;
            // The waiting row has no drawn slots: cars just park under the tray.
            _cars = new CarView[state.CarTotal];
            _slots = new int[state.CarTotal];
            Array.Fill(_slots, -1);
            _membership = new Trio[state.CarTotal];
            _yieldTurn = new bool[state.CarTotal];
            _laneGoal = new float[state.CarTotal];
            _travel = new float[state.CarTotal];
            _rate = new float[state.CarTotal];
            _eta = new float[state.CarTotal];
            _positions = new Vector3[state.CarTotal];
            for (int id = 0; id < _cars.Length; id++) {
                GameObject root = new GameObject($"Car {id}");
                root.transform.SetParent(_root, false);
                CarView car = root.AddComponent<CarView>();
                car.Init(id, Art.ColourOf(state.ColourOf(id)), OnArrival);
                car.Place(Vector3.zero, false);
                _cars[id] = car;
            }

            _state.CarLeftGarage += OnGarageExit;
            _state.CarLeftGrid += OnCarLeftGrid;
            _state.CarTaken += OnCarTaken;
            _state.TripleCleared += OnTriple;
            Refresh(true);
        }

        Material PavingMaterial(string tile) {
            Material material = new Material(_boardMaterial);
            material.mainTexture = Resources.Load<Texture2D>("Visuals/UI/" + tile);
            return material;
        }

        void OnDestroy() {
            ClearLevel();
            Destroy(_groundMaterial);
            Destroy(_roadMaterial);
        }
        void OnGarageExit(Garage garage, int id) {
            _garageExits.Add(id);
            _cars[id].GarageReleaseRank = _lastTapRank;
        }

        void OnArrival(int id) {
            _garageExits.Remove(id);
            if (_slots[id] >= 0) {
                PlanSlots();
            }
            CarArrived?.Invoke(id);
        }

        void ClearLevel() {
            StopAllCoroutines();
            _order.Clear();
            _arrivals.Clear();
            _lastTapRank = 0;
            _trios.Clear();
            _garageExits.Clear();
            _liveBursts = BurstsShown = 0;
            if (_state != null) {
                _state.CarLeftGarage -= OnGarageExit;
                _state.CarLeftGrid -= OnCarLeftGrid;
                _state.CarTaken -= OnCarTaken;
                _state.TripleCleared -= OnTriple;
                _state = null;
            }
            if (_root != null) {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }
            foreach (Mesh mesh in _levelMeshes) {
                Destroy(mesh);
            }
            _levelMeshes.Clear();
            _counts.Clear();
        }

        MeshRenderer Box(string label, Transform parent, Vector3 point, Vector3 size, Color colour) {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = point;
            box.transform.localScale = size;
            Destroy(box.GetComponent<BoxCollider>());
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _boardMaterial;
            Tint(renderer, colour);
            return renderer;
        }

        void Tint(MeshRenderer renderer, Color colour) {
            _tint.SetColor(BaseColor, colour);
            renderer.SetPropertyBlock(_tint);
        }

        MeshRenderer Surface(string label, PavementMesh pieces, float depth, Material material, Color colour) {
            GameObject surface = new GameObject(label);
            surface.transform.SetParent(_root, false);
            surface.transform.localPosition = Vector3.forward * depth;
            Mesh mesh = pieces.Bake(label);
            _levelMeshes.Add(mesh);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Tint(renderer, colour);
            return renderer;
        }

        static bool IsRoad(Board board, int x, int y) =>
            board.InBounds(x, y) && board.KindAt(x, y) == CellKind.Road;

        void BuildBoard() {
            PavementMesh plaza = new PavementMesh();
            PavementMesh curb = new PavementMesh();
            Board board = _state.Board;
            for (int y = 0; y < board.Rows; y++) {
                for (int x = 0; x < board.Columns; x++) {
                    CellKind kind = board.KindAt(x, y);
                    Vector3 cell = Layout.Cell(board, x, y);
                    if (kind == CellKind.Road) {
                        plaza.Plate(cell, 1, 1);
                        for (int side = -1; side <= 1; side += 2) {
                            if (!IsRoad(board, x + side, y)) {
                                curb.Plate(cell + Vector3.right * (0.47f * side), 0.08f, 1, 0.039f);
                            }
                            if (!IsRoad(board, x, y + side)) {
                                curb.Plate(cell - Vector3.up * (0.47f * side), 1, 0.08f, 0.039f);
                            }
                        }
                    }
                    else if (kind == CellKind.Wall) {
                        Box("Wall", _root, cell + Vector3.forward * 0.12f, new Vector3(0.92f, 0.92f, 0.34f), Art.Wall);
                        Box("Wall cap", _root, cell + Vector3.back * 0.08f, new Vector3(0.96f, 0.96f, 0.06f), Art.WallEdge);
                    }
                }
            }
            Surface("Paved plaza", plaza, 0.21f, _roadMaterial, Color.white);
            Surface("Kerbstones", curb, 0.19f, _boardMaterial, Art.Curb);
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
            Vector2 centre = new Vector2(0, Layout.TrayY);
            PavementMesh rim = new PavementMesh();
            rim.Plate(centre, size + 0.14f, 1.12f, 0.22f);
            Surface("Tray frame", rim, 0.32f, _boardMaterial, Art.TrayRim);
            PavementMesh well = new PavementMesh();
            well.Plate(centre, size - 0.04f, 0.92f, 0.15f);
            Surface("Tray well", well, 0.27f, _boardMaterial, Art.Tray);
            PavementMesh dividers = new PavementMesh();
            for (int i = 1; i < size; i++) {
                Vector2 divider = Layout.Slot(size, i, Layout.TrayY) - Vector3.right * 0.5f;
                dividers.Plate(divider, 0.035f, 0.85f, 0.016f);
            }
            Surface("Tray dividers", dividers, 0.25f, _boardMaterial, Art.TrayRim);
            PavementMesh warning = new PavementMesh();
            // A rim, not a filled pad: a solid red block read as a broken car parked in the last slot.
            Vector2 last = Layout.Slot(size, size - 1, Layout.TrayY);
            const float Rim = 0.07f;
            warning.Plate(last + Vector2.up * 0.395f, 0.92f, Rim);
            warning.Plate(last + Vector2.down * 0.395f, 0.92f, Rim);
            warning.Plate(last + Vector2.left * 0.425f, Rim, 0.86f);
            warning.Plate(last + Vector2.right * 0.425f, Rim, 0.86f);
            MeshRenderer lamp = Surface("Last slot warning", warning, 0.24f, _boardMaterial, Art.Warning);
            lamp.enabled = false;
            return lamp;
        }

        // Keep the insertion order before Core removes a completed triple.
        void OnCarTaken(int car, int slot) {
            _garageExits.Remove(car);
            _yieldTurn[car] = false;
            _cars[car].ApproachPad = -1;
            bool queued = _arrivals.Exists(id => _cars[id].Incoming);
            _eta[car] = queued ? QueuedTripTime : float.MaxValue;
            _cars[car].TapRank = ++_lastTapRank;
            _cars[car].SetParkedFaceVisible(true);
            IReadOnlyList<int> live = _state.Tray.Cars;
            int index = slot + 1 < live.Count ? _order.IndexOf(live[slot + 1]) : _order.Count;
            if (slot > 0 && _state.ColourOf(live[slot - 1]) == _state.ColourOf(car)) {
                index = _order.IndexOf(live[slot - 1]) + 1;
            }
            _order.Insert(index, car);
            _arrivals.Add(car);
            Vector3 at = _cars[car].transform.localPosition;
            if (_road.Count == 0 && at.y < Layout.TrayY) {
                // Cars returning from the waiting row go around the pads to reach the lane.
                float belowRow = Layout.WaitingY - 1;
                _road.Add(new Vector3(at.x, belowRow, 0));
                _road.Add(new Vector3(ShoulderX(at.x), belowRow, 0));
            }
            _cars[car].DriveToSlot(_road, Slot(slot));
            PlanSlots();
            _road.Clear();
        }

        // Core found the road; the car follows it cell by cell, leaves below the bottom row, then heads for the tray.
        void OnCarLeftGrid(int car, IReadOnlyList<(int x, int y)> road) {
            Board board = _state.Board;
            _road.Clear();
            foreach ((int x, int y) in road) {
                _road.Add(Layout.Cell(board, x, y));
            }
        }

        Vector3 Slot(int index) => Layout.Slot(_state.Tray.Size, index, Layout.TrayY);

        void OnTriple(IReadOnlyList<int> ids) {
            Trio trio = new Trio(ids);
            _trios.Add(trio);
            foreach (int id in ids) {
                _membership[id] = trio;
                _cars[id].SetFace(Face.Excited);
            }
            PinReadyTrios();
            StartCoroutine(Merge(trio));
        }

        void PinReadyTrios() {
            foreach (Trio trio in _trios) {
                if (trio.Pinned) {
                    continue;
                }
                int first = _slots[trio.Cars[0]];
                if (first < 0) {
                    continue;
                }
                bool adjacent = true;
                for (int i = 0; i < trio.Cars.Count; i++) {
                    int id = trio.Cars[i];
                    CarView car = _cars[id];
                    adjacent &= _slots[id] == first + i
                        && (!car.Descending || car.LegEnd == Slot(first + i));
                }
                if (adjacent) {
                    trio.Pinned = true;
                }
            }
        }

        IEnumerator Merge(Trio trio) {
            yield return new WaitUntil(() => trio.Pinned
                && trio.Cars.TrueForAll(id => _cars[id].LandedAt(Slot(_slots[id]))));
            trio.Converging = true;
            Vector3 middle = Slot(_slots[trio.Cars[trio.Cars.Count / 2]]);
            foreach (int id in trio.Cars) {
                _cars[id].Drive(middle);
            }
            yield return new WaitUntil(() => trio.Cars.TrueForAll(id => _cars[id].LandedAt(middle)));
            TriplePopped?.Invoke();
            StartCoroutine(Burst(middle, Art.ColourOf(_state.ColourOf(trio.Cars[0]))));
            foreach (int id in trio.Cars) {
                _cars[id].Pop();
            }
            yield return new WaitUntil(() => trio.Cars.TrueForAll(id => !_cars[id].gameObject.activeSelf));
            foreach (int id in trio.Cars) {
                _membership[id] = null;
                _slots[id] = -1;
                _order.Remove(id);
                _arrivals.Remove(id);
            }
            _trios.Remove(trio);
            PlanSlots();
        }

        // Sparks live under the level root, so Retry removes them with the rest of the level.
        IEnumerator Burst(Vector3 centre, Color colour) {
            _liveBursts++;
            BurstsShown++;
            Transform[] sparks = new Transform[SparkCount];
            for (int i = 0; i < SparkCount; i++) {
                sparks[i] = Box("Spark", _root, centre, Vector3.one * SparkSize, colour).transform;
            }
            for (float time = 0; time < SparkTime; time += Time.deltaTime) {
                float left = 1 - time / SparkTime;
                for (int i = 0; i < SparkCount; i++) {
                    float angle = (i + 0.5f) * 2 * Mathf.PI / SparkCount;
                    // Toward the camera, so the sparks stay in front of the cars parked beside the pop.
                    sparks[i].localPosition = centre + Vector3.back * 0.5f
                        + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (SparkReach * (1 - left * left));
                    sparks[i].localScale = Vector3.one * (SparkSize * left);
                }
                yield return null;
            }
            foreach (Transform spark in sparks) {
                Destroy(spark.gameObject);
            }
            _liveBursts--;
        }

        // First fit the committed bodies, then admit incoming cars in tap order. With seven pads we can
        // try each insertion directly. A rejected insertion cannot invalidate an incumbent's assignment.
        void PlanSlots() {
            int size = _state.Tray.Size;
            bool[] pinned = new bool[size];
            HashSet<int> admitted = new HashSet<int>();
            foreach (int id in _order) {
                if (_membership[id]?.Pinned == true) {
                    pinned[_slots[id]] = true;
                }
                else if (!_cars[id].Incoming || _cars[id].Descending) {
                    admitted.Add(id);
                }
            }
            int[] candidate = new int[_slots.Length];
            // Only the next arrival may open a gap between parked cars.
            foreach (int id in _arrivals) {
                CarView car = _cars[id];
                if (!car.Incoming || car.Descending) {
                    continue;
                }
                admitted.Add(id);
                if (TryLayout(admitted, pinned, candidate)) {
                    car.ApproachPad = candidate[id];
                }
                else {
                    car.ApproachPad = -1;
                }
                if (car.ApproachPad < 0 || (_slots[id] < 0 && !ReadyToInsert(id))) {
                    admitted.Remove(id);
                }
                break;
            }
            if (TryLayout(admitted, pinned, candidate)) {
                // Keep the final approach stable through touchdown, even if a group pops.
                foreach (int id in _arrivals) {
                    if (_cars[id].Incoming && _slots[id] >= 0 && candidate[id] != _slots[id]) {
                        return;
                    }
                }
                _slots = candidate;
            }
            PinReadyTrios();
        }

        bool TryLayout(HashSet<int> admitted, bool[] pinned, int[] result) {
            int next = 0;
            Array.Fill(result, -1);
            foreach (int id in _order) {
                if (_membership[id]?.Pinned == true) {
                    result[id] = _slots[id];
                    continue;
                }
                if (!admitted.Contains(id)) {
                    continue;
                }
                int limit = pinned.Length;
                CarView car = _cars[id];
                if (!car.Incoming || car.Descending) {
                    // A pad block can be on either side of a parked car. Its slide cannot cross that block.
                    for (int i = 0; i < pinned.Length; i++) {
                        if (pinned[i] && i < _slots[id]) {
                            next = Mathf.Max(next, i + 1);
                        }
                        else if (pinned[i] && i > _slots[id]) {
                            limit = i;
                            break;
                        }
                    }
                }
                while (next < limit && pinned[next]) {
                    next++;
                }
                if (next >= limit) {
                    return false;
                }
                result[id] = next++;
            }
            return true;
        }

        void PositionTray(bool instant) {
            // Undo and Add Slot transfer live cars without sending a triple event.
            for (int i = _order.Count - 1; i >= 0; i--) {
                int id = _order[i];
                if (_membership[id] == null && !_state.Tray.Contains(id)) {
                    _order.RemoveAt(i);
                    _arrivals.Remove(id);
                    _slots[id] = -1;
                }
            }
            if (instant) {
                foreach (int id in _state.Tray.Cars) {
                    int index = _order.Count;
                    _order.Add(id);
                    _arrivals.Add(id);
                    _cars[id].TapRank = ++_lastTapRank;
                    _slots[id] = index;
                    _cars[id].Place(Slot(index), true);
                }
            }
            PlanSlots();
        }

        public void Sync() => Refresh(false);

        // True while anything on the board still moves. Screens that end a level wait for this, so any new
        // animation must keep it true until it finishes (see 02_ARCHITECTURE.md).
        public bool IsBusy {
            get {
                if (HasMerges || _liveBursts > 0) {
                    return true;
                }
                foreach (int id in _order) {
                    if (_slots[id] < 0 || !_cars[id].LandedAt(Slot(_slots[id]))) {
                        return true;
                    }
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
            HashSet<(int, int)> free = new HashSet<(int, int)>(board.CarsWithRoadOut());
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
            PositionRow(_state.WaitingRow.Cars, _state.WaitingRow.Size, Layout.WaitingY, instant);
            foreach (Garage garage in _state.Garages) {
                _counts[garage].text = garage.Count.ToString();
                // Core exposes no queue enumerator. Read IDs from a private copy to locate hidden cars.
                Garage snapshot = garage.Clone();
                Vector3 point = Layout.Cell(board, garage.X, garage.Y);
                while (!snapshot.IsEmpty) {
                    int hidden = snapshot.TakeNext();
                    _garageExits.Remove(hidden);
                    _cars[hidden].Place(point, false);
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
            float height = _camera.orthographicSize * 2;
            Vector2 span = new Vector2(height * _camera.aspect + 2,
                height / Mathf.Cos(Layout.TiltDegrees * Mathf.Deg2Rad) + 2);
            _ground.localScale = new Vector3(span.x, span.y, 1);
            _groundMaterial.mainTextureScale = span * 0.5f;
            _screenSize = new Vector2Int(Screen.width, Screen.height);
        }

        void EnsureCameraFit() {
            if (_screenSize.x != Screen.width || _screenSize.y != Screen.height) {
                FitCamera();
            }
        }

        float[] _travel;
        float[] _rate;
        float[] _eta;
        float[] _laneGoal;
        bool[] _yieldTurn;
        Vector3[] _positions;

        void LateUpdate() {
            if (_state == null) {
                return;
            }
            EnsureCameraFit();
            UpdateWarning();
            foreach (int id in _arrivals) {
                if (_cars[id].Incoming && !_cars[id].Descending) {
                    if (_slots[id] < 0 && ReadyToInsert(id)) {
                        PlanSlots();
                    }
                    break;
                }
            }
            SetDriveRates();
            PrepareTrayMoves();
            UpdateTraffic(Time.deltaTime);
        }

        // A short following route brings the preceding car's deadline forward.
        void SetDriveRates() {
            float following = float.MaxValue;
            for (int i = _arrivals.Count - 1; i >= 0; i--) {
                int id = _arrivals[i];
                CarView car = _cars[id];
                if (!car.Incoming) {
                    continue;
                }
                Vector3 end = car.LegEnd;
                float road = Vector3.Distance(car.transform.localPosition, end);
                foreach (Vector3 point in car.RemainingRoad) {
                    road += Vector3.Distance(end, point);
                    end = point;
                }
                float goal = _slots[id] >= 0 ? Slot(_slots[id]).x : ApproachTarget(id).x;
                float distance = car.Descending ? road : road + Mathf.Abs(end.x - goal) + Layout.LaneY - Layout.TrayY;
                float usual = distance / CarView.RoadSpeed;
                _eta[id] = Mathf.Min(_eta[id], usual);
                float deadline = Mathf.Min(_eta[id], following - ArrivalGap);
                following = Mathf.Max(usual / MaxDriveRate, deadline);
                _rate[id] = following > 0 ? Mathf.Clamp(usual / following, 1f, MaxDriveRate) : 1f;
                _eta[id] = Mathf.Max(0, deadline - Time.deltaTime);
            }
        }

        bool ReadyToInsert(int id) {
            Vector3 at = _cars[id].transform.localPosition;
            return _cars[id].ApproachPad >= 0 && at.y == Layout.LaneY
                && Mathf.Abs(at.x - Slot(_cars[id].ApproachPad).x) <= Clearance;
        }

        // Cars only yield to earlier taps, so the oldest one is never blocked and the queue always drains.
        bool Older(int other, int id) => _cars[other].TapRank > 0 && _cars[other].TapRank < _cars[id].TapRank;

        bool ClearTrayPath(int id, float from, float to) {
            float left = Mathf.Min(from, to) - Clearance;
            float right = Mathf.Max(from, to) + Clearance;
            foreach (CarView other in _cars) {
                if (other.Id == id || !other.gameObject.activeSelf
                    || (other.Incoming && !other.Descending)) {
                    continue;
                }
                Vector3 at = other.transform.localPosition;
                Vector3 end = other.LegEnd;
                if (Mathf.Min(at.y, end.y) > Layout.TrayY + Clearance
                    || Mathf.Max(at.y, end.y) < Layout.TrayY - Clearance) {
                    continue;
                }
                // Neighbours sliding one pad in the same direction keep their spacing.
                if (from != to && at.y == Layout.TrayY && end.y == Layout.TrayY
                    && (end.x - at.x) * (to - from) > 0
                    && (end.x - to) * Mathf.Sign(to - from) >= Clearance) {
                    continue;
                }
                if (Mathf.Max(at.x, end.x) > left && Mathf.Min(at.x, end.x) < right) {
                    return false;
                }
            }
            return true;
        }

        void PrepareTrayMoves() {
            PrepareSlides();
            bool firstIncoming = true;
            foreach (int id in _arrivals) {
                CarView car = _cars[id];
                if (!car.Incoming) {
                    continue;
                }
                bool assigned = _slots[id] >= 0;
                Vector3 target = assigned ? Slot(_slots[id]) : ApproachTarget(id);
                Vector3 at = car.transform.localPosition;
                // Keep the real destination while yielding. Continuing to the old one could
                // send a newly matched trio member back to a staging shoulder.
                _yieldTurn[id] = at.y == Layout.LaneY && at.x != target.x
                    && (target.x != _laneGoal[id] || _yieldTurn[id]) && !ClearLaneTurn(id, at.x, target.x);
                _laneGoal[id] = target.x;
                bool canDrop = firstIncoming && assigned && target.y == Layout.TrayY && at == new Vector3(target.x, Layout.LaneY, 0)
                    && ClearTrayPath(id, target.x, target.x) && !CutsAcrossSlide(id, target.x);
                car.PrepareIncoming(target, canDrop);
                firstIncoming = false;
            }
            PinReadyTrios();
        }

        void PrepareSlides() {
            foreach (int id in _order) {
                CarView car = _cars[id];
                if (car.Incoming || _slots[id] < 0 || _membership[id]?.Converging == true) {
                    continue;
                }
                Vector3 at = car.transform.localPosition;
                Vector3 target = Slot(_slots[id]);
                if (at != car.LegEnd || at == target) {
                    continue;
                }
                // One pad at a time lets the vacancy propagate even when the full slide is obstructed.
                float next = Mathf.MoveTowards(at.x, target.x, 1f);
                if (ClearTrayPath(id, at.x, next)) {
                    car.Drive(new Vector3(next, Layout.TrayY, 0));
                }
            }
        }

        bool CutsAcrossSlide(int id, float column) {
            foreach (int other in _order) {
                CarView car = _cars[other];
                if (!Older(other, id) || _slots[other] < 0 || (car.Incoming && !car.Descending)
                    || _membership[other]?.Converging == true) {
                    continue;
                }
                float goal = Slot(_slots[other]).x;
                float at = car.transform.localPosition.x;
                if (column >= Mathf.Min(at, goal) && column <= Mathf.Max(at, goal)) {
                    return true;
                }
            }
            return false;
        }

        Vector3 ApproachTarget(int id) {
            if (_cars[id].ApproachPad >= 0) {
                return Slot(_cars[id].ApproachPad);
            }
            int pad = 0;
            foreach (int other in _order) {
                if (other == id) {
                    break;
                }
                if (_membership[other]?.Converging != true && (!_cars[other].Incoming || Older(other, id))) {
                    pad++;
                }
            }
            return Slot(Mathf.Min(pad, _state.Tray.Size - 1));
        }

        float ShoulderX(float fromX) {
            float edge = Mathf.Max(Slot(_state.Tray.Size - 1).x, (_state.Board.Columns - 1) * 0.5f) + Clearance;
            return fromX < 0 ? -edge : edge;
        }

        bool NearLaneEntrance(CarView car) => car.ExitApproach
            && Mathf.Abs(car.transform.localPosition.y - Layout.LaneY) < Clearance - 0.001f;

        bool ClearLaneTurn(int id, float from, float to) {
            foreach (int j in _order) {
                CarView other = _cars[j];
                Vector3 at = other.transform.localPosition;
                if (!Older(j, id) || !other.Incoming || (!NearLaneEntrance(other)
                    && (at.y > Layout.LaneY || at.y <= Layout.LaneY - Clearance))) {
                    continue;
                }
                float end = other.Descending ? at.x : _laneGoal[j];
                if (Mathf.Min(from, to) < Mathf.Max(at.x, end) + Clearance - 0.0001f
                    && Mathf.Max(from, to) > Mathf.Min(at.x, end) - Clearance + 0.0001f) {
                    return false;
                }
            }
            return true;
        }

        bool CanEnterLane(CarView car) {
            foreach (int id in _arrivals) {
                if (id == car.Id) {
                    break;
                }
                CarView other = _cars[id];
                if (!other.Incoming || other.Descending) {
                    continue;
                }
                // A pop can redirect an uncommitted car across this entrance.
                if (_slots[id] >= 0 || _trios.Count == 0) {
                    Vector3 at = _positions[id];
                    float end = _laneGoal[id];
                    float start = at.y == Layout.LaneY ? at.x : other.ExitX;
                    float left = Mathf.Min(start, end) - Clearance;
                    float right = Mathf.Max(start, end) + Clearance;
                    if (Mathf.Max(car.ExitX, _laneGoal[car.Id]) <= left
                        || Mathf.Min(car.ExitX, _laneGoal[car.Id]) >= right) {
                        continue;
                    }
                    if (at.y == Layout.LaneY && _slots[id] >= 0 && (car.ExitX <= left || car.ExitX >= right)) {
                        continue;
                    }
                }
                return false;
            }
            return true;
        }

        float DriveRate(CarView car) => car.Incoming ? _rate[car.Id] : 1;

        // Distance a centre can advance before its swept body meets this occupied rectangle.
        static float LimitTravel(Vector3 at, Vector3 direction, float travel, Vector3 a, Vector3 b) {
            float enter = 0;
            float leave = travel;
            for (int axis = 0; axis < 2; axis++) {
                float low = Mathf.Min(a[axis], b[axis]) - Clearance - at[axis];
                float high = Mathf.Max(a[axis], b[axis]) + Clearance - at[axis];
                float d = direction[axis];
                if (Mathf.Abs(d) < 0.0001f) {
                    if (low >= -0.0001f || high <= 0.0001f) {
                        return travel;
                    }
                    continue;
                }
                float t1 = low / d;
                float t2 = high / d;
                enter = Mathf.Max(enter, Mathf.Min(t1, t2));
                leave = Mathf.Min(leave, Mathf.Max(t1, t2));
            }
            return leave > enter + 0.00001f ? enter : travel;
        }

        float LimitAlongRoad(CarView leader, Vector3 at, Vector3 dir, float travel) {
            Vector3 start = _positions[leader.Id];
            Vector3 end = leader.LegEnd;
            travel = LimitTravel(at, dir, travel, start, end);
            foreach (Vector3 point in leader.RemainingRoad) {
                if (travel <= 0) {
                    break;
                }
                start = end;
                end = point;
                travel = LimitTravel(at, dir, travel, start, end);
            }
            return travel;
        }

        void UpdateTraffic(float dt) {
            foreach (CarView car in _cars) {
                _positions[car.Id] = car.transform.localPosition;
                float travel = car.FrameTravel(dt * DriveRate(car));
                _travel[car.Id] = car.Incoming ? Mathf.Min(travel, MaxFrameTravel) : travel;
            }
            // Read every body from the same frame. Include the approved sweep of an earlier entrant
            // so perpendicular arrivals cannot both spend the same clearance on this frame.
            foreach (int id in _arrivals) {
                CarView car = _cars[id];
                if (!car.Incoming) {
                    continue;
                }
                Vector3 at = _positions[id];
                Vector3 dir = (car.LegEnd - at).normalized;
                float travel = _yieldTurn[id] ? 0 : _travel[id];
                if (car.ExitApproach && !NearLaneEntrance(car)) {
                    float margin = Mathf.Max(0, Mathf.Abs(at.y - Layout.LaneY) - Clearance);
                    if (travel > margin && !CanEnterLane(car)) {
                        travel = margin;
                    }
                }
                // A younger car can otherwise stop on a junction before the car that needs it
                // reaches it. Protect only the part of the older route its tail still has to traverse.
                foreach (int older in _arrivals) {
                    if (older == id || travel == 0) {
                        break;
                    }
                    CarView leader = _cars[older];
                    if (!leader.Incoming || at.y <= Layout.LaneY + Clearance + 0.001f || leader.Descending) {
                        continue;
                    }
                    travel = LimitAlongRoad(leader, at, dir, travel);
                }
                for (int j = 0; j < _cars.Length && travel > 0; j++) {
                    CarView other = _cars[j];
                    if (j == id || !other.gameObject.activeSelf) {
                        continue;
                    }
                    Vector3 obstacle = _positions[j];
                    bool parkedOnTray = !other.InTransit && obstacle.y == Layout.TrayY;
                    bool earlierRefill = _garageExits.Contains(j) && other.GarageReleaseRank < car.TapRank;
                    if (!parkedOnTray && !earlierRefill && !(other.InTransit && Older(j, id))) {
                        continue;
                    }
                    Vector3 sweep = obstacle + (_cars[j].LegEnd - obstacle).normalized * _travel[j];
                    travel = LimitTravel(at, dir, travel, obstacle, sweep);
                }
                _travel[id] = travel;
            }
            // Core refills the garage front immediately. The visual must clear that cell
            // before the next car leaves the garage and becomes tappable.
            foreach (int id in _garageExits) {
                Vector3 at = _positions[id];
                Vector3 route = _cars[id].LegEnd - at;
                foreach (int incoming in _arrivals) {
                    if (_cars[incoming].Incoming && _cars[incoming].TapRank <= _cars[id].GarageReleaseRank
                        && LimitAlongRoad(_cars[incoming], at, route.normalized, route.magnitude) < route.magnitude) {
                        _travel[id] = 0;
                        break;
                    }
                }
            }
            foreach (CarView car in _cars) {
                if (car.gameObject.activeSelf) {
                    car.Advance(dt, _travel[car.Id], DriveRate(car));
                }
            }
        }

        void UpdateWarning() {
            bool warn = _state.Tray.Cars.Count == _state.Tray.Size - 1 && Mathf.Repeat(Time.time, 0.72f) < 0.36f;
            if (warn != _warningLit) {
                _lastSlot.enabled = warn;
                _warningLit = warn;
            }
        }

        Vector2 LocalPoint(Vector2 screenPos) {
            EnsureCameraFit();
            // The camera is tilted, so a tap must be traced down to the level's plane, not taken at a fixed depth.
            Ray ray = _camera.ScreenPointToRay(screenPos);
            Plane plane = new Plane(_root.forward, _root.position);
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
