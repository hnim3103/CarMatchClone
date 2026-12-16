using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game {
    // Batch flat pieces of the same finish so a long curb costs one renderer.
    internal sealed class PavementMesh {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _indices = new List<int>();

        public void Plate(Vector2 centre, float width, float height, float radius = 0f) {
            int first = _vertices.Count;
            Add(centre);
            Vector2 half = new Vector2(width, height) * 0.5f;
            for (int corner = 0; corner < 4; corner++) {
                Vector2 sign = new Vector2(corner < 2 ? 1 : -1, corner == 0 || corner == 3 ? 1 : -1);
                Vector2 arc = centre + Vector2.Scale(sign, half - Vector2.one * radius);
                int steps = radius > 0 ? 4 : 0;
                for (int i = 0; i <= steps; i++) {
                    float angle = (90 - corner * 90 - i * 22.5f) * Mathf.Deg2Rad;
                    Add(arc + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
            }
            int end = _vertices.Count;
            for (int i = first + 1; i < end; i++) {
                _indices.Add(first);
                _indices.Add(i);
                _indices.Add(i + 1 == end ? first + 1 : i + 1);
            }
        }

        void Add(Vector2 point) {
            _vertices.Add(point);
            // Board-space UVs keep the masonry courses aligned across adjacent cells.
            _uv.Add(point);
        }

        public Mesh Bake(string name) {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
