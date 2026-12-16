using System;
using UnityEngine;

namespace CarMatch.Game {
    public sealed class CarView : MonoBehaviour {
        internal const float DriveTime = 0.2f;
        internal const float PopTime = 0.12f;
        const float ShakeTime = 0.16f;
        static readonly Vector3 Size = new Vector3(0.78f, 0.8f, 0.26f);
        // Rests the car on the cell surface (local z 0.21), then lowers it so the tilted silhouette
        // (top plus front face) is centred on the cell instead of riding high.
        static readonly Vector3 Seat = new Vector3(0, -Size.z * 0.5f * Mathf.Tan(Layout.TiltDegrees * Mathf.Deg2Rad), 0.21f - Size.z * 0.5f);

        Action<int> _arrived;
        int _id;
        Vector3 _from;
        Vector3 _target;
        float _driveLeft;
        float _shakeLeft;
        float _popLeft;

        internal void Init(int id, Action<int> arrived) {
            _id = id;
            _arrived = arrived;
            transform.localScale = Size;
        }

        internal void Place(Vector3 target, bool visible) {
            target += Seat;
            _target = target;
            transform.localPosition = target;
            _driveLeft = _shakeLeft = _popLeft = 0;
            gameObject.SetActive(visible);
        }

        internal float DriveLeft => _driveLeft;

        internal void Drive(Vector3 target) {
            target += Seat;
            if (gameObject.activeSelf && target == _target) {
                return;
            }
            gameObject.SetActive(true);
            _from = transform.localPosition;
            _target = target;
            _driveLeft = DriveTime;
            _shakeLeft = 0;
        }

        internal void Pop() => _popLeft = PopTime;
        internal void Shake() => _shakeLeft = ShakeTime;

        void Update() {
            float dt = Time.deltaTime;
            if (_driveLeft > 0) {
                _driveLeft = Mathf.Max(0, _driveLeft - dt);
                transform.localPosition = Vector3.Lerp(_target, _from, _driveLeft / DriveTime);
                if (_driveLeft == 0) {
                    _arrived(_id);
                }
            }
            else if (_popLeft > 0) {
                _popLeft = Mathf.Max(0, _popLeft - dt);
                transform.localScale = Size * (_popLeft / PopTime);
                if (_popLeft == 0) {
                    gameObject.SetActive(false);
                }
            }
            else if (_shakeLeft > 0) {
                _shakeLeft = Mathf.Max(0, _shakeLeft - dt);
                float fraction = _shakeLeft / ShakeTime;
                transform.localPosition = _target + Vector3.right * (0.12f * fraction * Mathf.Sin(4 * Mathf.PI * fraction));
            }
        }
    }
}
