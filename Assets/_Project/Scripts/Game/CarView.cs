using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game {
    public enum Face { Idle, Happy, Worried, Excited, Sad }

    public sealed class CarView : MonoBehaviour {
        internal const float DriveTime = 0.08f; // per cell: boosters and garage exits keep up with RoadSpeed
        // Per pad. Quick, so a triple clears and the gap closes without holding up the next tap.
        const float TraySlideTime = 0.06f;
        internal const float PopTime = 0.10f;
        const float BlinkTime = 0.12f;
        const float SettleTime = 0.1f;
        const float TurnSpeed = 180f / 0.08f;
        const float BobHeight = 0.03f;
        const float BobHz = 10f;
        const float Stretch = 0.08f;
        const float SquashTime = 0.16f;
        const float Squash = 0.18f;
        const float ShakeTime = 0.16f;
        internal const float RoadSpeed = 12f; // cells per second along a road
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
        Quaternion _turnHeading;
        bool _laneDrive;
        internal int GarageReleaseRank { get; set; }
        internal int ApproachPad { get; set; } = -1;
        internal int TapRank { get; set; }
        internal bool InTransit => _popLeft == 0 && (_laneDrive || _driveLeft > 0);
        internal bool Incoming => _laneDrive;
        internal bool Descending => _laneDrive && _driveLeft > 0 && _target.y == Layout.TrayY && _from.y == Layout.LaneY;
        internal Vector3 LegEnd => _driveLeft > 0 ? _target : transform.localPosition;
        internal Queue<Vector3> RemainingRoad => _route;
        internal float ExitX { get; private set; }
        internal bool ExitApproach => _laneDrive && _route.Count == 0 && _target.y == Layout.LaneY && _from.y != Layout.LaneY;
        internal Face Expression => _face;
        internal string DebugState => $"drive={_driveLeft:F2} incoming={Incoming} descending={Descending} to={_target:F2} dest={_destination:F2}";

        float _movingTime;
        float _settleLeft;
        Action<int> _arrived;
        int _id;
        internal int Id => _id;
        Vector3 _from;
        Vector3 _target;
        Vector3 _destination;
        Vector3? _afterLanding;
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
                Destroy(cube.GetComponent<BoxCollider>());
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
            _afterLanding = null;
            _target = _destination = target;
            transform.localPosition = target;
            _route.Clear();
            _laneDrive = false;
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

        internal bool LandedAt(Vector3 point) => !_laneDrive && _driveLeft == 0
            && transform.localPosition == point;

        internal void Drive(Vector3 target) {
            if (Descending) {
                // Undo or Add Slot may transfer ownership during the last fraction of a drop.
                _afterLanding = target;
                return;
            }
            if (!_laneDrive && gameObject.activeSelf && target == (_route.Count > 0 ? _destination : LegEnd)) {
                return;
            }
            _route.Clear();
            _laneDrive = false;
            _destination = target;
            if (transform.localPosition == target) {
                _driveLeft = 0;
                gameObject.SetActive(true);
                return;
            }
            BeginDrive();
            // Steady speed, a set time per slot: a fixed time made long slides overtake the cars beside them.
            Vector3 at = transform.localPosition;
            if (at.y == Layout.TrayY && target.y != at.y && target.x != at.x) {
                float turnY = target.y > at.y ? Layout.LaneY : target.y;
                _route.Enqueue(new Vector3(at.x, turnY, 0));
                if (turnY != target.y) {
                    _route.Enqueue(new Vector3(target.x, turnY, 0));
                }
            }
            _route.Enqueue(target);
            StartTransferLeg();
        }

        void StartTransferLeg() {
            Vector3 next = _route.Dequeue();
            Vector3 at = transform.localPosition;
            bool traySlide = at.y == Layout.TrayY && next.y == Layout.TrayY;
            StartLeg(next, (traySlide ? TraySlideTime : DriveTime) * Mathf.Max(1f, Vector3.Distance(at, next)));
        }

        internal void DriveToSlot(IReadOnlyList<Vector3> road, Vector3 slot) {
            _route.Clear();
            _afterLanding = null;
            _driveLeft = 0;
            Vector3 at = transform.localPosition;
            foreach (Vector3 point in road) {
                // A car may be tapped while a shuffle or Undo is still moving it to its cell.
                if (point.x != at.x && point.y != at.y) {
                    _route.Enqueue(new Vector3(point.x, at.y, 0));
                }
                _route.Enqueue(point);
                at = point;
            }
            ExitX = at.x;
            _route.Enqueue(new Vector3(at.x, Layout.LaneY, 0));
            _destination = slot;
            _laneDrive = true;
            BeginDrive();
        }

        // Only the lane leg follows a changing slot. A drop already in progress must finish in its column.
        internal void PrepareIncoming(Vector3 destination, bool canDrop) {
            _destination = destination;
            Vector3 at = transform.localPosition;
            if (_driveLeft > 0 && (_from.y != Layout.LaneY || _target.y != Layout.LaneY || _target.x == destination.x)) {
                return;
            }
            _driveLeft = 0;
            Vector3 next = at;
            while (_route.Count > 0 && next == at) {
                next = _route.Dequeue();
            }
            if (next == at && at.y == Layout.LaneY) {
                next = new Vector3(destination.x, Layout.LaneY, 0);
                if (next == at && canDrop) {
                    // A mid-leg reversal can finish within Unity's vector equality tolerance.
                    transform.localPosition = at = next;
                    next = destination;
                }
            }
            if (at != next) {
                StartLeg(next, Vector3.Distance(at, next) / RoadSpeed);
            }
        }

        void BeginDrive() {
            gameObject.SetActive(true);
            _shakeLeft = _settleLeft = _movingTime = 0;
            _turnHeading = _visual.localRotation;
            SetFace(Face.Happy);
        }

        void StartLeg(Vector3 to, float time) {
            _from = transform.localPosition;
            _target = to;
            _legTime = _driveLeft = time;
            Vector3 delta = to - _from;
            _heading = _from.y == Layout.TrayY && to.y == Layout.TrayY
                ? Quaternion.identity
                : Quaternion.AngleAxis(Mathf.Atan2(delta.x, -delta.y) * Mathf.Rad2Deg, Vector3.forward);
        }

        internal bool IsBusy => gameObject.activeSelf
            && (_laneDrive || _driveLeft > 0 || _settleLeft > 0 || _blinkLeft > 0 || _popLeft > 0 || _shakeLeft > 0);

        internal void Pop() {
            ResetVisual();
            _popLeft = PopTime;
        }

        internal void Shake() {
            _shakeLeft = ShakeTime;
        }

        internal float FrameTravel(float dt) => _driveLeft > 0
            ? Vector3.Distance(_from, _target) * Mathf.Min(dt, _driveLeft) / _legTime : 0;

        internal void Advance(float dt, float travel, float driveRate) {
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

            // A clearance decision covers one straight leg. A corner needs a fresh snapshot.
            // A blocked leg starts its turn only when released. Once admitted, finish the
            // turn at normal speed even when a later clearance sample stops translation.
            if (travel > 0) {
                _turnHeading = _heading;
            }
            if (InTransit) {
                if (Descending && transform.localPosition.y == Layout.LaneY && travel > 0) {
                    // Finish the turn on the lane boundary before starting the vertical drop.
                    _visual.localRotation = _turnHeading;
                }
                else {
                    _visual.localRotation = Quaternion.RotateTowards(_visual.localRotation, _turnHeading, TurnSpeed * dt);
                }
            }
            if (_driveLeft > 0 && travel > 0) {
                float driveDt = dt * driveRate;
                float allowed = FrameTravel(driveDt);
                float step = Mathf.Min(driveDt, _driveLeft) * Mathf.Min(1f, travel / allowed);
                dt -= step / driveRate;
                _driveLeft -= step;
                _movingTime += step;
                Vector3 next = Vector3.Lerp(_target, _from, _driveLeft / _legTime);
                if (next == _target) {
                    // Discard a sub-epsilon remainder instead of spending a stationary frame at the corner.
                    _driveLeft = 0;
                    next = _target;
                }
                transform.localPosition = next;
                _visual.localPosition = _restPosition + Vector3.back * (BobHeight * Mathf.Sin(2 * Mathf.PI * BobHz * _movingTime));
                _visual.localScale = new Vector3(1, 1 + Stretch * Mathf.Clamp01(1 - _movingTime / SettleTime), 1);
                if (_driveLeft == 0 && !_laneDrive && _route.Count > 0) {
                    StartTransferLeg();
                }
                else if (_driveLeft == 0 && _afterLanding.HasValue) {
                    Vector3 transfer = _afterLanding.Value;
                    _afterLanding = null;
                    _laneDrive = false;
                    Drive(transfer);
                }
                else if (_driveLeft == 0 && (!_laneDrive || (_target.y == Layout.TrayY && _from.y == Layout.LaneY))) {
                    _laneDrive = false;
                    _settleLeft = SquashTime;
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
                float squash = Squash * Mathf.Sin(Mathf.PI * _settleLeft / SquashTime);
                // Widening by half keeps the body inside its one-cell pad.
                _visual.localScale = new Vector3(1 + squash * 0.5f, 1 - squash, 1);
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
