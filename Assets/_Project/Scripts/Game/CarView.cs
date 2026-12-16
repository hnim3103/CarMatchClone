using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game {
    public enum Face { Idle, Happy, Worried, Excited, Sad }

    public sealed class CarView : MonoBehaviour {
        internal const float DriveTime = 0.2f;
        internal const float PopTime = 0.12f;
        const float ShakeTime = 0.16f;
        const float RoadSpeed = 12f; // cells per second along a road
        const float CellSurface = 0.21f;
        static readonly Vector3 CubeSize = new Vector3(0.78f, 0.8f, 0.26f);
        static GameObject _model;
        static Sprite[] _frames;

        Transform _visual;
        SpriteRenderer _faceSprite;
        Face _face;
        Action<int> _arrived;
        int _id;
        Vector3 _from;
        Vector3 _target;
        Vector3 _destination;
        readonly Queue<Vector3> _route = new Queue<Vector3>();
        float _legTime;
        float _driveLeft;
        float _shakeLeft;
        float _popLeft;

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
            }
        }

        internal void Place(Vector3 target, bool visible) {
            _target = _destination = target;
            transform.localPosition = target;
            _route.Clear();
            _driveLeft = _shakeLeft = _popLeft = 0;
            _visual.localScale = Vector3.one;
            _face = Face.Idle;
            SetFace(Face.Idle);
            gameObject.SetActive(visible);
        }

        // Time until the car reaches its destination, including road legs still queued.
        internal float DriveLeft {
            get {
                float left = _driveLeft;
                Vector3 at = _target;
                foreach (Vector3 point in _route) {
                    left += LegTime(at, point);
                    at = point;
                }
                return left;
            }
        }

        internal void Drive(Vector3 target) {
            // Also true while still on its road: a later Sync must not cut the corner.
            if (gameObject.activeSelf && target == _destination) {
                return;
            }
            _route.Clear();
            _destination = target;
            StartLeg(target, DriveTime);
        }

        // Follows the points in order at road speed, e.g. along the grid's road and then into the tray.
        internal void DriveVia(IReadOnlyList<Vector3> points) {
            _route.Clear();
            foreach (Vector3 point in points) {
                _route.Enqueue(point);
            }
            _destination = points[points.Count - 1];
            Vector3 first = _route.Dequeue();
            StartLeg(first, LegTime(transform.localPosition, first));
        }

        static float LegTime(Vector3 from, Vector3 to) => Mathf.Max(0.02f, Vector3.Distance(from, to) / RoadSpeed);

        void StartLeg(Vector3 to, float time) {
            gameObject.SetActive(true);
            _from = transform.localPosition;
            _target = to;
            _legTime = _driveLeft = time;
            _shakeLeft = 0;
            if (_face == Face.Worried) {
                SetFace(Face.Idle);
            }
        }

        internal bool IsBusy => gameObject.activeSelf && (_driveLeft > 0 || _route.Count > 0 || _popLeft > 0 || _shakeLeft > 0);

        internal void Pop() => _popLeft = PopTime;
        internal void Shake() {
            _shakeLeft = ShakeTime;
            SetFace(Face.Worried);
        }

        void Update() {
            float dt = Time.deltaTime;
            if (_driveLeft > 0) {
                _driveLeft = Mathf.Max(0, _driveLeft - dt);
                transform.localPosition = Vector3.Lerp(_target, _from, _driveLeft / _legTime);
                if (_driveLeft == 0) {
                    if (_route.Count > 0) {
                        Vector3 next = _route.Dequeue();
                        StartLeg(next, LegTime(_target, next));
                    }
                    else {
                        if (_face == Face.Happy) {
                            SetFace(Face.Idle);
                        }
                        _arrived(_id);
                    }
                }
            }
            else if (_popLeft > 0) {
                _popLeft = Mathf.Max(0, _popLeft - dt);
                _visual.localScale = Vector3.one * (_popLeft / PopTime);
                if (_popLeft == 0) {
                    gameObject.SetActive(false);
                }
            }
            else if (_shakeLeft > 0) {
                _shakeLeft = Mathf.Max(0, _shakeLeft - dt);
                if (_shakeLeft == 0 && _face == Face.Worried) {
                    SetFace(Face.Idle);
                }
                float fraction = _shakeLeft / ShakeTime;
                transform.localPosition = _target + Vector3.right * (0.12f * fraction * Mathf.Sin(4 * Mathf.PI * fraction));
            }
        }
    }
}
