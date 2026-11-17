using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Two ground-origin city silhouettes; the caller owns placement and footprint-preserving scale.</summary>
    public static class WinterCitySilhouetteModels
    {
        public const string Folder = "Assets/Art/WinterCitySilhouettes";
        static readonly Color Snow = new Color32(218, 228, 228, 255), Iron = new Color32(57, 71, 73, 255),
            Wall = new Color32(111, 125, 123, 255), Rust = new Color32(126, 83, 61, 255),
            Stone = new Color32(108, 117, 114, 255), Dark = new Color32(35, 43, 44, 255);

        /// <returns>运输联跨货栈 (8 x 6 x 5), 矿业装卸塔 (6 x 5 x 8); dimensions are X/Z/Y.</returns>
        public static GameObject[] Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态建立城市轮廓模型。");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var result = new[] { EnsureOne("运输联跨货栈", true), EnsureOne("矿业装卸塔", false) };
            AssetDatabase.SaveAssets(); return result;
        }

        static GameObject EnsureOne(string name, bool freight)
        {
            string path = Folder + "/" + name;
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            if (saved) return saved;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!material)
            {
                var shader = Shader.Find("Snowrail/Journey Art");
                if (!shader) throw new InvalidOperationException("缺少现役沙盘顶点色着色器。");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path + ".mat");
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            if (!mesh)
            {
                var b = new JourneyArtGeometry.Builder();
                if (freight) Freight(b); else Loader(b);
                mesh = b.Mesh(name);
                var limits = freight ? new Vector3(8, 5, 6) : new Vector3(6, 8, 5);
                if (mesh.bounds.min.y < -.001f || Mathf.Abs(mesh.bounds.min.y) > .001f ||
                    mesh.bounds.size.x > limits.x + .002f || mesh.bounds.size.z > limits.z + .002f ||
                    Mathf.Abs(mesh.bounds.max.y - limits.y) > .002f)
                {
                    Object.DestroyImmediate(mesh);
                    throw new InvalidDataException("城市轮廓超出固定底面或高度：" + name);
                }
                AssetDatabase.CreateAsset(mesh, path + ".asset");
            }
            var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            try
            {
                root.GetComponent<MeshFilter>().sharedMesh = mesh;
                root.GetComponent<MeshRenderer>().sharedMaterial = material;
                saved = PrefabUtility.SaveAsPrefabAsset(root, path + ".prefab");
                if (!saved) throw new IOException("城市轮廓保存失败：" + path);
                return saved;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Freight(JourneyArtGeometry.Builder b)
        {
            Box(b, new Vector3(0, .12f, 0), new Vector3(8, .24f, 6), Stone);
            // Two full-size open loading bays, with deliberately different roof heights.
            foreach (float x in new[] { -3.72f, -.28f, .28f, 3.72f })
            {
                float height = x < 0 ? 4.15f : 3.4f;
                foreach (float z in new[] { -2.66f, 2.66f })
                    Box(b, new Vector3(x, height / 2, z), new Vector3(.34f, height, .34f), Iron);
            }
            Box(b, new Vector3(-3.73f, 1.91f, 0), new Vector3(.22f, 3.34f, 5.4f), Wall);
            Box(b, new Vector3(3.73f, 1.62f, 0), new Vector3(.22f, 2.76f, 5.4f), Wall);
            Box(b, new Vector3(-2, 1.91f, 2.64f), new Vector3(3.55f, 3.34f, .22f), Dark);
            Box(b, new Vector3(2, 1.62f, 2.64f), new Vector3(3.55f, 2.76f, .22f), Dark);
            Box(b, new Vector3(-2, 3.92f, -2.66f), new Vector3(3.72f, .46f, .34f), Rust);
            Box(b, new Vector3(2, 3.17f, -2.66f), new Vector3(3.72f, .46f, .34f), Rust);
            Box(b, new Vector3(-.12f, 3.775f, 0), new Vector3(.24f, .75f, 5.4f), Wall);
            Roof(b, -4, 0, -3, 3, 4.15f, 5);
            Roof(b, 0, 4, -3, 3, 3.4f, 4.25f);
        }

        static void Loader(JourneyArtGeometry.Builder b)
        {
            Box(b, new Vector3(0, .10f, 0), new Vector3(6, .20f, 5), Stone);
            foreach (float x in new[] { -1.1f, 2.2f }) foreach (float z in new[] { -1.3f, 1.9f })
            {
                Box(b, new Vector3(x, .25f, z), new Vector3(.65f, .50f, .65f), Stone);
                Box(b, new Vector3(x, 3.28f, z), new Vector3(.24f, 6.56f, .24f), Iron);
            }
            foreach (float z in new[] { -1.3f, 1.9f })
            {
                Beam(b, new Vector3(-1.1f, .65f, z), new Vector3(2.2f, 3.25f, z), .18f, .18f, Iron);
                Beam(b, new Vector3(2.2f, .65f, z), new Vector3(-1.1f, 3.25f, z), .18f, .18f, Iron);
                Box(b, new Vector3(.55f, 3.3f, z), new Vector3(3.55f, .24f, .24f), Rust);
            }
            // A broad hexagonal hopper narrowing into a visible elevated discharge throat.
            HexSection(b, .55f, .3f, 3.5f, .48f, 5.85f, 1.65f, Rust);
            HexSection(b, .55f, .3f, 5.85f, 1.65f, 6.55f, 1.65f, Wall);
            HexSection(b, .55f, .3f, 2.8f, .48f, 3.5f, .48f, Iron);
            for (int i = 0; i < 6; i++)
            {
                var a = Hex(.55f, .3f, 1.65f, 6.55f, i); var c = Hex(.55f, .3f, 1.65f, 6.55f, i + 1);
                b.Triangle(new Vector3(.55f, 6.39f, .3f), c, a, Dark);
            }
            foreach (float x in new[] { -1.1f, 2.2f }) foreach (float z in new[] { -1.3f, 1.9f })
                Box(b, new Vector3(x, 7.03f, z), new Vector3(.18f, 1.46f, .18f), Iron);
            Roof(b, -1.35f, 2.45f, -1.55f, 2.15f, 7.65f, 8);
            // Large enclosed inclined gallery: one readable industrial diagonal, no small dressing.
            var start = new Vector3(-2.45f, .73f, -1.94f); var end = new Vector3(.35f, 7.03f, .3f);
            Beam(b, start, end, .84f, .50f, Wall);
            Beam(b, start + Vector3.up * .24f, end + Vector3.up * .24f, .88f, .10f, Snow);
            Beam(b, new Vector3(-1.65f, .25f, -1.3f), new Vector3(-1.65f, 2.5f, -1.3f), .20f, .20f, Iron);
        }

        static Vector3 Hex(float x, float z, float radius, float y, int i)
        { float a = i * Mathf.PI / 3; return new Vector3(x + Mathf.Cos(a) * radius, y, z + Mathf.Sin(a) * radius); }
        static void HexSection(JourneyArtGeometry.Builder b, float x, float z, float low, float r0, float high, float r1, Color color)
        {
            for (int i = 0; i < 6; i++)
            {
                var a = Hex(x, z, r0, low, i); var c = Hex(x, z, r1, high, i + 1);
                Face(b, a, Hex(x, z, r0, low, i + 1), c, Hex(x, z, r1, high, i),
                    new Vector3((a.x + c.x) / 2 - x, 0, (a.z + c.z) / 2 - z), color);
            }
        }
        static void Roof(JourneyArtGeometry.Builder b, float left, float right, float front, float back, float eave, float ridge)
        {
            float mid = (left + right) / 2;
            var a = new Vector3(left, eave, front); var c = new Vector3(right, eave, front); var peak = new Vector3(mid, ridge, front);
            var dz = Vector3.forward * (back - front);
            Face(b, a, peak, peak + dz, a + dz, new Vector3(-1, 1, 0), Snow);
            Face(b, peak, c, c + dz, peak + dz, new Vector3(1, 1, 0), Snow);
            b.Triangle(a, peak, c, Iron); b.Triangle(a + dz, c + dz, peak + dz, Iron);
            Face(b, a, a + dz, c + dz, c, Vector3.down, Iron);
        }
        static void Beam(JourneyArtGeometry.Builder b, Vector3 a, Vector3 c, float width, float depth, Color color) =>
            Box(b, (a + c) / 2, new Vector3(width, depth, Vector3.Distance(a, c)), color, Quaternion.LookRotation(c - a));
        static void Box(JourneyArtGeometry.Builder b, Vector3 center, Vector3 size, Color color, Quaternion? rotation = null)
        {
            var q = rotation ?? Quaternion.identity; var h = size / 2;
            Vector3 P(float x, float y, float z) => center + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Face(b, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), q * Vector3.back, color);
            Face(b, P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), q * Vector3.forward, color);
            Face(b, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), q * Vector3.left, color);
            Face(b, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), q * Vector3.right, color);
            Face(b, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), q * Vector3.up, color);
            Face(b, P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), q * Vector3.down, color);
        }
        static void Face(JourneyArtGeometry.Builder b, Vector3 a, Vector3 c, Vector3 d, Vector3 e, Vector3 outward, Color color)
        {
            if (Vector3.Dot(Vector3.Cross(c - a, d - a), outward) < 0) { var swap = c; c = e; e = swap; }
            b.Triangle(a, c, d, color); b.Triangle(a, d, e, color);
        }
    }
}
