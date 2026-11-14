using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Two independent exterior modules. Both have a centred 5 x 4m footprint,
    /// ground pivot y=0, maximum height 3.5m and an entrance facing local -Z.</summary>
    public static class WinterTownSilhouetteModels
    {
        public const string Folder = "Assets/Art/WinterTownSilhouettes";
        static readonly Color Snow = new Color(.85f, .90f, .91f);
        static readonly Color Timber = new Color(.28f, .23f, .18f);
        static readonly Color CutWood = new Color(.56f, .43f, .28f);
        static readonly Color Iron = new Color(.21f, .27f, .28f);
        static readonly Color Cladding = new Color(.39f, .48f, .46f);
        static readonly Color Oxide = new Color(.45f, .25f, .20f);

        /// <returns>[0] 林材锯木棚, [1] 雪原修配棚. Existing saved assets are preserved.</returns>
        public static GameObject[] Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态建立城镇轮廓模块。");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "WinterTownSilhouettes");
            var result = new[] { EnsureOne("林材锯木棚", true), EnsureOne("雪原修配棚", false) };
            AssetDatabase.SaveAssets();
            return result;
        }

        static GameObject EnsureOne(string name, bool timber)
        {
            string stem = Folder + "/" + name;
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(stem + ".prefab");
            if (saved) return saved;
            var material = AssetDatabase.LoadAssetAtPath<Material>(stem + ".mat");
            if (!material)
            {
                var shader = Shader.Find("Snowrail/Journey Art");
                if (!shader) throw new InvalidOperationException("缺少 Snowrail/Journey Art 顶点色着色器。");
                material = new Material(shader) { name = name + "配色" };
                AssetDatabase.CreateAsset(material, stem + ".mat");
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(stem + ".asset");
            if (!mesh)
            {
                var geometry = new JourneyArtGeometry.Builder();
                if (timber) TimberShed(geometry); else RepairShed(geometry);
                mesh = geometry.Mesh(name + "轮廓");
                var bounds = mesh.bounds;
                if (bounds.min.y < -.001f || bounds.max.y > 3.501f || bounds.size.x > 5.001f || bounds.size.z > 4.001f)
                { Object.DestroyImmediate(mesh); throw new InvalidOperationException("城镇棚屋超出5x4x3.5m原型足印。"); }
                AssetDatabase.CreateAsset(mesh, stem + ".asset");
            }
            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = material;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, stem + ".prefab");
                if (!prefab) throw new IOException("无法保存城镇轮廓预制体：" + name);
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void TimberShed(JourneyArtGeometry.Builder b)
        {
            Box(b, new Vector3(0, .08f, 0), new Vector3(4.7f, .16f, 3.65f), Iron);
            // Two broad roof ridges and a deep open frontage read at sand-table distance.
            foreach (float x in new[] { -2.3f, 0, 2.3f })
                foreach (float z in new[] { -1.68f, 1.68f })
                    Box(b, new Vector3(x, 1.32f, z), new Vector3(.19f, 2.64f, .19f), Timber);
            foreach (float z in new[] { -1.68f, 1.68f })
                Box(b, new Vector3(0, 2.52f, z), new Vector3(4.76f, .20f, .22f), Timber);
            foreach (float centre in new[] { -1.25f, 1.25f })
            {
                RoofStrip(b, new Vector2(centre - 1.25f, 2.64f), new Vector2(centre, 3.5f), -2, 2, Snow);
                RoofStrip(b, new Vector2(centre, 3.5f), new Vector2(centre + 1.25f, 2.64f), -2, 2, Snow * .93f);
            }
            // One large stock wall instead of scattered props: log end circles identify the timber economy.
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 6; column++)
                {
                    float x = -1.77f + column * .69f + (row == 2 ? .08f : 0);
                    Log(b, new Vector3(x, .47f + row * .57f, .40f), new Vector3(x, .47f + row * .57f, 1.65f), .33f);
                }
            // The broad horizontal stack cap is visible from the rear as well.
            Box(b, new Vector3(0, 2.03f, 1.22f), new Vector3(4.3f, .16f, .78f), Timber);
        }

        static void RepairShed(JourneyArtGeometry.Builder b)
        {
            Box(b, new Vector3(0, .07f, .30f), new Vector3(4.70f, .14f, 3.35f), Iron);
            foreach (float x in new[] { -2.26f, 2.26f })
                Box(b, new Vector3(x, .84f, .30f), new Vector3(.22f, 1.68f, 3.3f), Cladding);
            Box(b, new Vector3(0, .84f, 1.82f), new Vector3(4.5f, 1.68f, .18f), Cladding);
            // Six wide arch facets form a silhouette completely different from the timber shed's twin peaks.
            var arch = new Vector2[7];
            for (int i = 0; i < arch.Length; i++)
            {
                float angle = Mathf.PI - i * Mathf.PI / 6;
                arch[i] = new Vector2(Mathf.Cos(angle) * 2.5f, 1.6f + Mathf.Sin(angle) * 1.9f);
            }
            for (int i = 0; i + 1 < arch.Length; i++)
                RoofStrip(b, arch[i], arch[i + 1], -1.27f, 2, i == 0 || i == 5 ? Iron : Snow);
            // Close the back; the front remains a genuine wide opening beneath its arched lintel.
            for (int i = 0; i + 1 < arch.Length; i++)
                b.Triangle(new Vector3(0, 1.6f, 1.83f), new Vector3(arch[i + 1].x, arch[i + 1].y - .12f, 1.83f),
                    new Vector3(arch[i].x, arch[i].y - .12f, 1.83f), Cladding);
            foreach (float x in new[] { -1.99f, 1.99f })
                Box(b, new Vector3(x, 1.14f, -1.12f), new Vector3(.64f, 2.28f, .22f), Cladding);
            Box(b, new Vector3(0, 2.27f, -1.16f), new Vector3(3.5f, .23f, .26f), Oxide);
            // A polygonal upper facade follows the arch while leaving a 3.35m-wide repair opening.
            var top = new[] { new Vector2(-2.15f, 2.38f), new Vector2(-1.25f, 3.12f), new Vector2(0, 3.37f),
                new Vector2(1.25f, 3.12f), new Vector2(2.15f, 2.38f) };
            for (int i = 0; i + 1 < top.Length; i++)
                b.Triangle(new Vector3(0, 2.38f, -1.18f), new Vector3(top[i].x, top[i].y, -1.18f),
                    new Vector3(top[i + 1].x, top[i + 1].y, -1.18f), Cladding);
            // Windbreak cheeks and a wide low porch remain inside the same 5 x 4m footprint.
            foreach (float x in new[] { -1.94f, 1.94f })
                Box(b, new Vector3(x, 1.05f, -1.61f), new Vector3(.16f, 2.10f, .74f), Oxide);
            RoofStrip(b, new Vector2(-2.09f, 2.29f), new Vector2(2.09f, 2.29f), -2, -1.10f, Snow);
        }

        static void RoofStrip(JourneyArtGeometry.Builder b, Vector2 a, Vector2 c, float front, float back, Color color)
        {
            var p = new Vector3(a.x, a.y, front); var q = new Vector3(c.x, c.y, front);
            var r = new Vector3(c.x, c.y, back); var s = new Vector3(a.x, a.y, back); var down = Vector3.down * .12f;
            Quad(b, p, s, r, q, color); Quad(b, p + down, q + down, r + down, s + down, Iron);
            Quad(b, p, q, q + down, p + down, Iron); Quad(b, s, s + down, r + down, r, Iron);
            Quad(b, p, p + down, s + down, s, Iron); Quad(b, q, r, r + down, q + down, Iron);
        }

        static void Log(JourneyArtGeometry.Builder b, Vector3 front, Vector3 back, float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, c = (i + 1) * Mathf.PI / 4;
                var u = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius;
                var v = new Vector3(Mathf.Cos(c), Mathf.Sin(c), 0) * radius;
                Quad(b, front + u, front + v, back + v, back + u, Timber);
                b.Triangle(front, front + v, front + u, CutWood);
                b.Triangle(back, back + u, back + v, CutWood * .8f);
            }
        }

        static void Box(JourneyArtGeometry.Builder b, Vector3 at, Vector3 size, Color color)
        {
            var lo = at - size * .5f; var hi = at + size * .5f;
            var a = new Vector3(lo.x, lo.y, lo.z); var c = new Vector3(hi.x, lo.y, lo.z);
            var d = new Vector3(hi.x, lo.y, hi.z); var e = new Vector3(lo.x, lo.y, hi.z); var up = Vector3.up * size.y;
            Quad(b, a, c, d, e, color * .75f); Quad(b, a + up, e + up, d + up, c + up, color);
            Quad(b, a, a + up, c + up, c, color); Quad(b, d, d + up, e + up, e, color);
            Quad(b, e, e + up, a + up, a, color); Quad(b, c, c + up, d + up, d, color);
        }
        static void Quad(JourneyArtGeometry.Builder b, Vector3 a, Vector3 c, Vector3 d, Vector3 e, Color color)
        { b.Triangle(a, c, d, color); b.Triangle(a, d, e, color); }
    }
}
