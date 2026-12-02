using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>世界空间路径上的金色方向箭头。</summary>
    public sealed class GuidePathArrowMesh : MonoBehaviour
    {
        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private Material _material;

        public void Show(IReadOnlyList<Vector3> points, Color color)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Guide path arrows" };
                _filter = gameObject.AddComponent<MeshFilter>();
                _filter.sharedMesh = _mesh;
                _renderer = gameObject.AddComponent<MeshRenderer>();
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                _material = new Material(shader) { color = color };
                _renderer.sharedMaterial = _material;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            if (points != null)
            {
                for (int i = 1; i < points.Count; i++)
                {
                    Vector3 a = points[i - 1];
                    Vector3 b = points[i];
                    Vector3 delta = b - a;
                    if (delta.sqrMagnitude < .0001f) continue;
                    Vector3 direction = delta.normalized;
                    int count = Mathf.Clamp(Mathf.RoundToInt(delta.magnitude / .55f), 1, 4);
                    for (int k = 0; k < count; k++)
                    {
                        float t = (k + 1f) / (count + 1f);
                        AddChevron(vertices, triangles, Vector3.Lerp(a, b, t), direction);
                    }
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(vertices);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
            gameObject.SetActive(points != null && points.Count > 1);
        }

        private static void AddChevron(List<Vector3> vertices, List<int> triangles,
            Vector3 center, Vector3 direction)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 tip = center + direction * .30f;
            Vector3 left = center - direction * .02f + side * .30f;
            Vector3 right = center - direction * .02f - side * .30f;
            AddArm(vertices, triangles, tip, left);
            AddArm(vertices, triangles, tip, right);
        }

        private static void AddArm(List<Vector3> vertices, List<int> triangles,
            Vector3 start, Vector3 end)
        {
            Vector3 arm = end - start;
            if (arm.sqrMagnitude < .0001f) return;
            Vector3 side = Vector3.Cross(Vector3.up, arm).normalized * .055f;
            int n = vertices.Count;
            vertices.Add(start + side);
            vertices.Add(start - side);
            vertices.Add(end + side);
            vertices.Add(end - side);
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            triangles.Add(n + 2); triangles.Add(n + 1); triangles.Add(n + 3);
            triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 1);
            triangles.Add(n + 2); triangles.Add(n + 3); triangles.Add(n + 1);
        }

        public void Clear()
        {
            if (_mesh != null) _mesh.Clear();
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
