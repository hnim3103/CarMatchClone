using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game {
    public enum Face { Idle, Happy, Worried, Excited, Sad }

    public sealed class CarView : MonoBehaviour {
        internal const float DriveTime = 0.2f;
        internal const float PopTime = 0.12f;
        const float BlinkTime = 0.12f;
        const float SettleTime = 0.1f;
        const float TurnSpeed = 180f / 0.08f;
        const float BobHeight = 0.03f;
        const float BobHz = 10f;
        const float Stretch = 0.08f;
        const float ShakeTime = 0.16f;
        const float RoadSpeed = 12f; // cells per second along a road
        const float CellSurface = 0.21f;
        static readonly Vector3 CubeSize = new Vector3(0.78f, 0.8f, 0.26f);
        static GameObject _model;
        static Sprite[] _frames;

        Transform _visual;
        SpriteRenderer _faceSprite;
        Face _face;
        bool _parkedFaceVisible = true;
        Vector3 _faceSize;
        float _blinkLeft;
        Vector3 _restPosition;
        Quaternion _heading;
        bool _laneDrive;
        // Asked to wait in the lane above its slot (a merge is still on screen), and whether it is waiting now.
        bool _holdAtLane;
        bool _holding;
        // Set each frame by BoardView: a moving car just ahead goes the same way, so this one keeps its distance.
        internal bool Yielding { get; set; }
        // For the PlayMode stress test report: why a car is or is not moving.
        internal string DebugState => $"drive={_driveLeft:F2} lane={_laneDrive} hold={_holdAtLane}/{_holding} yield={Yielding} to={_target:F2} dest={_destination:F2}";

        internal bool Moving => gameObject.activeSelf && (_driveLeft > 0 || _holding);
        internal Vector3 MoveDirection => _driveLeft > 0 ? (_target - _from).normalized : Vector3.zero;
        // On the grid road, the exit column or the lane; legs down into the tray and inside it never queue.
        internal bool OnRoad => _driveLeft > 0 && _target.y >= Layout.LaneY - 0.01f;
        float _movingTime;
        float _settleLeft;
        Action<int> _arrived;
        int _id;
        internal int Id => _id;
        Vector3 _from;
        Vector3 _target;
        Vector3 _destination;
        readonly Queue<Vector3> _route = new Queue<Vector3>();
        float _legTime;
        float _driveLeft;
        float _shakeLeft;
        float _popLeft;

        internal Vector3 VisualPosition => _visual.position;
        internal Vector3 VisualScale => _visual.localScale;
        internal bool FaceVisible => _faceSprite != null && _faceSprite.enabled && _faceSprite.gameObject.activeInHierarchy && _faceSprite.sprite != null
            && _faceSprite.transform.localScale.x != 0 && _faceSprite.transform.localScale.y != 0;

        internal void Init(int id, Color colour, Action<int> arrived) {
            _id = id;
            _arrived = arrived;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            if (_model == null) {
                _model = Resources.Load<GameObject>("Visuals/Car");
            }
            float slope = Mathf.Tan(Layout.TiltDegrees * Mathf.Deg2Rad);
            if (_model == null) {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(_visual, false);
                cube.transform.localScale = CubeSize;
                Destroy(cube.GetComponent<Collider>());
                cube.GetComponent<MeshRenderer>().sharedMaterial = Art.Make(colour);
                _visual.localPosition = new Vector3(0, -CubeSize.z * 0.5f * slope, CellSurface - CubeSize.z * 0.5f);
                _restPosition = _visual.localPosition;
                return;
            }

            GameObject model = Instantiate(_model, _visual, false);
            MeshRenderer[] meshes = model.GetComponentsInChildren<MeshRenderer>();
            MeshRenderer panel = Array.Find(meshes, mesh => mesh.name == "Face");
            // Preserve the FBX import rotation. The panel identifies which end of Unity's Z axis is the nose.
            float noseZ = _visual.InverseTransformPoint(panel.bounds.center).z;
            Quaternion rotation = Quaternion.LookRotation(noseZ > 0 ? Vector3.down : Vector3.up, Vector3.back);
            model.transform.localRotation = rotation * model.transform.localRotation;
            model.transform.localPosition = rotation * model.transform.localPosition;

            // The projected extremes are the front bumper and the upper rear body edge (length + height * slope).
            float projectedCentre = (-0.400f + 0.074f * slope + 0.375f + 0.294f * slope) * 0.5f;
            _visual.localPosition = new Vector3(0, -projectedCentre, CellSurface);
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", colour);
            foreach (MeshRenderer mesh in meshes) {
                if (mesh == panel) {
                    continue;
                }
                Material[] slots = mesh.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) {
                    if (slots[i].name == "Body") {
                        slots[i] = Art.Make(Color.white);
                        mesh.SetPropertyBlock(tint, i);
                    }
                    else if (slots[i].name == "Trim") {
                        slots[i] = Art.Make(new Color32(53, 69, 81, 255));
                    }
                }
                mesh.sharedMaterials = slots;
            }
            _restPosition = _visual.localPosition;
            MountFace(panel);
        }

        void MountFace(MeshRenderer panel) {
            if (_frames == null) {
                Texture2D atlas = Resources.Load<Texture2D>("Visuals/CarFaces");
                int side = atlas.height;
                _frames = new Sprite[5];
                for (int i = 0; i < _frames.Length; i++) {
                    _frames[i] = Sprite.Create(atlas, new Rect(i * side, 0, side, side),
                        new Vector2(0.5f, 0.5f), side, 0, SpriteMeshType.FullRect);
                }
            }
            // The level's 180-degree yaw preserves AABB sizes. Span the imported panel edge to edge.
            Vector3 size = panel.bounds.size;
            var face = new GameObject("Expression");
            face.transform.SetParent(_visual, false);
            face.transform.position = panel.bounds.center;
            face.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(size.z, size.y) * Mathf.Rad2Deg, 0, 0);
            face.transform.localScale = new Vector3(size.x, new Vector2(size.y, size.z).magnitude, 1);
            _faceSize = face.transform.localScale;
            _faceSprite = face.AddComponent<SpriteRenderer>();
            _faceSprite.sprite = _frames[(int)Face.Idle];
            panel.enabled = false;
        }

        public void SetFace(Face face) {
            if (_face == Face.Sad || (_face == Face.Excited && face != Face.Sad)) {
                return;
            }
            _face = face;
            if (_faceSprite != null) {
                _faceSprite.sprite = _frames[(int)face];
                UpdateFaceVisibility();
            }
        }

        internal void SetParkedFaceVisible(bool visible) {
            _parkedFaceVisible = visible;
            UpdateFaceVisibility();
        }

        void UpdateFaceVisibility() {
            if (_faceSprite == null) {
                return;
            }
            bool visible = _parkedFaceVisible || _face == Face.Happy || _face == Face.Sad || _face == Face.Excited;
            if (visible && !_faceSprite.enabled && _face == Face.Idle) {
                _blinkLeft = BlinkTime;
                _faceSprite.transform.localScale = Vector3.zero;
            }
            if (!visible || _face != Face.Idle) {
                _blinkLeft = 0;
                _faceSprite.transform.localScale = _faceSize;
            }
            _faceSprite.enabled = visible;
        }

        void ResetVisual() {
            _visual.localPosition = _restPosition;
            _visual.localRotation = Quaternion.identity;
            _visual.localScale = Vector3.one;
        }

        internal void Place(Vector3 target, bool visible) {
            _target = _destination = target;
            transform.localPosition = target;
            _route.Clear();
            _laneDrive = _holdAtLane = _holding = false;
            Yielding = false;
            _driveLeft = _shakeLeft = _popLeft = _settleLeft = _blinkLeft = 0;
            ResetVisual();
            _parkedFaceVisible = true;
            _face = Face.Idle;
            SetFace(Face.Idle);
            if (_faceSprite != null) {
                _faceSprite.transform.localScale = _faceSize;
                _blinkLeft = 0;
            }
            gameObject.SetActive(visible);
        }

        // During a lane drive the queue ends at the lane entrance. The last two legs follow
        // the current slot, which another tap can change before this car has arrived.
        internal float DriveLeft {
            get {
                if (!_laneDrive) {
                    return _driveLeft + (_driveLeft > 0 ? SettleTime : _settleLeft);
                }
                float distance = 0;
                Vector3 at = _target;
                foreach (Vector3 point in _route) {
                    distance += Vector3.Distance(at, point);
                    at = point;
                }
                distance += Mathf.Abs(at.x - _destination.x) + Mathf.Abs(at.y - _destination.y);
                return _driveLeft + distance / RoadSpeed + SettleTime;
            }
        }

        internal void Drive(Vector3 target) {
            if (gameObject.activeSelf && target == _destination) {
                return;
            }
            if (_laneDrive && target.y == Layout.TrayY) {
                _destination = target;
                if (_route.Count == 0 && (_from.y == Layout.LaneY || _target.y == Layout.TrayY)) {
                    QueueLaneEntrance(transform.localPosition);
                    NextRoadLeg();
                }
                return;
            }
            _route.Clear();
            _laneDrive = false;
            _destination = target;
            BeginDrive();
            // Steady speed, one slot per DriveTime: a fixed time made long slides overtake the cars beside them.
            StartLeg(target, DriveTime * Mathf.Max(1f, Vector3.Distance(transform.localPosition, target)));
        }

        internal void DriveToSlot(IReadOnlyList<Vector3> road, Vector3 slot) {
            _route.Clear();
            Vector3 at = transform.localPosition;
            foreach (Vector3 point in road) {
                // A car may be tapped while a shuffle or Undo is still moving it to its cell.
                if (point.x != at.x && point.y != at.y) {
                    _route.Enqueue(new Vector3(point.x, at.y, 0));
                }
                _route.Enqueue(point);
                at = point;
            }
            QueueLaneEntrance(at);
            _destination = slot;
            _laneDrive = true;
            BeginDrive();
            NextRoadLeg();
        }

        // The car turns only in the lane: released, it drives over to its current slot and then straight down.
        internal void HoldAtLane(bool hold) {
            _holdAtLane = hold;
            if (!hold && _holding) {
                _holding = false;
                NextRoadLeg();
            }
        }

        void QueueLaneEntrance(Vector3 point) {
            _route.Enqueue(new Vector3(point.x, Layout.LaneY, 0));
        }

        bool NextRoadLeg() {
            Vector3 at = transform.localPosition;
            Vector3 next;
            do {
                if (_route.Count > 0) {
                    next = _route.Dequeue();
                }
                else if (at.x != _destination.x) {
                    next = new Vector3(_destination.x, Layout.LaneY, 0);
                }
                else {
                    if (_holdAtLane) {
                        _holding = true;
                        return false;
                    }
                    next = _destination;
                    if (at == next) {
                        return false;
                    }
                }
            } while (at == next);
            StartLeg(next, Vector3.Distance(at, next) / RoadSpeed);
            return true;
        }

        void BeginDrive() {
            gameObject.SetActive(true);
            _shakeLeft = _settleLeft = _movingTime = 0;
            SetFace(Face.Happy);
        }

        void StartLeg(Vector3 to, float time) {
            _holding = false;
            _from = transform.localPosition;
            _target = to;
            _legTime = _driveLeft = time;
            Vector3 delta = to - _from;
            _heading = Quaternion.AngleAxis(Mathf.Atan2(delta.x, -delta.y) * Mathf.Rad2Deg, Vector3.forward);
        }

        internal bool IsBusy => gameObject.activeSelf
            && (_holding || _driveLeft > 0 || _settleLeft > 0 || _blinkLeft > 0 || _popLeft > 0 || _shakeLeft > 0);

        internal void Pop() {
            ResetVisual();
            _popLeft = PopTime;
        }

        internal void Shake() {
            _shakeLeft = ShakeTime;
        }

        void Update() {
            float dt = Time.deltaTime;
            if (_blinkLeft > 0) {
                _blinkLeft = Mathf.Max(0, _blinkLeft - dt);
                _faceSprite.transform.localScale = _faceSize * (1f - _blinkLeft / BlinkTime);
            }
            if (_popLeft > 0) {
                _popLeft = Mathf.Max(0, _popLeft - dt);
                _visual.localScale = Vector3.one * (_popLeft / PopTime);
                if (_popLeft == 0) {
                    ResetVisual();
                    gameObject.SetActive(false);
                }
                return;
            }

            // Spend the whole frame's travel time, including any remainder after a corner.
            while (_driveLeft > 0 && dt > 0 && !Yielding) {
                float step = Mathf.Min(dt, _driveLeft);
                dt -= step;
                _driveLeft -= step;
                _movingTime += step;
                transform.localPosition = Vector3.Lerp(_target, _from, _driveLeft / _legTime);
                _visual.localRotation = Quaternion.RotateTowards(_visual.localRotation, _heading, TurnSpeed * step);
                _visual.localPosition = _restPosition + Vector3.back * (BobHeight * Mathf.Sin(2 * Mathf.PI * BobHz * _movingTime));
                _visual.localScale = new Vector3(1, 1 + Stretch * Mathf.Clamp01(1 - _movingTime / SettleTime), 1);
                if (_driveLeft == 0 && !(_laneDrive && (NextRoadLeg() || _holding))) {
                    _laneDrive = false;
                    _settleLeft = SettleTime;
                    if (_face == Face.Happy) {
                        SetFace(Face.Idle);
                    }
                    _arrived(_id);
                }
            }
            if (_settleLeft > 0) {
                _settleLeft = Mathf.Max(0, _settleLeft - dt);
                _visual.localRotation = Quaternion.RotateTowards(_visual.localRotation, Quaternion.identity, TurnSpeed * dt);
                _visual.localPosition = _restPosition;
                _visual.localScale = new Vector3(1, 1 - Stretch * Mathf.Sin(Mathf.PI * _settleLeft / SettleTime), 1);
                if (_settleLeft == 0) {
                    ResetVisual();
                }
            }
            if (_shakeLeft > 0) {
                _shakeLeft = Mathf.Max(0, _shakeLeft - dt);
                float fraction = _shakeLeft / ShakeTime;
                _visual.localPosition = _restPosition + Vector3.right * (0.12f * fraction * Mathf.Sin(4 * Mathf.PI * fraction));
            }
        }
    }
}
