using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    internal static class Layout {
        public const float TrayY = -4.75f;
        public const float LaneY = TrayY + 1f;
        public const float WaitingY = -5.85f;
        public const float ReferenceWidth = 540f;
        public const float ReferenceHeight = 960f;
        const float GridCenterY = 1.75f;
        const float UnitsToPixels = 60f;
        // Camera drops toward the player and looks up the board, so car fronts (which face the tray) show.
        public const float TiltDegrees = 30f;
        const float CameraDistance = 20f;

        // The level lies flat in this frame; the camera, not the level, carries the tilt.
        public static readonly Quaternion LevelRotation = Quaternion.Euler(0, 180, 0);

        public static float Scale => Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);
        public static Vector2 Margin => (new Vector2(Screen.width, Screen.height)
            - new Vector2(ReferenceWidth, ReferenceHeight) * Scale) * 0.5f;

        public static void Fit(Camera camera) {
            camera.orthographic = true;
            camera.orthographicSize = Screen.height / (2f * Scale * UnitsToPixels);
            float tilt = TiltDegrees * Mathf.Deg2Rad;
            camera.transform.position = new Vector3(0, -Mathf.Sin(tilt), Mathf.Cos(tilt)) * CameraDistance;
            camera.transform.LookAt(Vector3.zero, Vector3.up);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(33, 39, 48, 255);
        }

        public static Vector3 Cell(Board board, int x, int y) =>
            new Vector3(x - (board.Columns - 1) * 0.5f, GridCenterY + (board.Rows - 1) * 0.5f - y, 0);

        public static Vector3 Slot(int size, int index, float y) => new Vector3(index - (size - 1) * 0.5f, y, 0);

        public static bool TryCell(Board board, Vector2 point, out int x, out int y) {
            Vector3 first = Cell(board, 0, 0);
            x = Mathf.FloorToInt(point.x - first.x + 0.5f);
            y = Mathf.FloorToInt(first.y - point.y + 0.5f);
            return board.InBounds(x, y);
        }
    }
}
