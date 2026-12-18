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
        Material _groundMaterial;
        Material _roadMaterial;
        Transform _ground;
        readonly List<Mesh> _levelMeshes = new List<Mesh>();
        MaterialPropertyBlock _tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        bool _warningLit;
        int _merging;
        readonly HashSet<int> _mergingIds = new HashSet<int>();

        internal IReadOnlyList<CarView> Cars => _cars;
        internal IReadOnlyCollection<int> MergingIds => _mergingIds;
        internal Vector3 TraySlotWorld(int index) => _root.TransformPoint(Layout.Slot(_state.Tray.Size, index, Layout.TrayY));
        internal Vector3 CellWorld(int x, int y) => _root.TransformPoint(Layout.Cell(_state.Board, x, y));

        readonly HashSet<int> _waiting = new HashSet<int>();
        int _roadCar = Board.NoCar;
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
            Destroy(ground.GetComponent<Collider>());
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
            _trayTargets = new Vector3[state.CarTotal];
            for (int id = 0; id < _cars.Length; id++) {
                GameObject root = new GameObject($"Car {id}");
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

        void ClearLevel() {
            StopAllCoroutines();
            _merging = 0;
            _mergingIds.Clear();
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
            foreach (Mesh mesh in _levelMeshes) {
                Destroy(mesh);
            }
            _levelMeshes.Clear();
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
            _mergingIds.UnionWith(ids);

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

        void Update() {
            if (_state != null) {
                EnsureCameraFit();
                UpdateWarning();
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
