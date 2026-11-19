using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Coal-village exterior only: no underground geometry, terrain excavation or resource generation.</summary>
    public static class WinterCoalMineModels
    {
        public const string Folder = "Assets/Art/WinterCoalMineExterior";

        /// <returns>Fixed order: shaft headframe, then open coal shed.</returns>
        public static GameObject[] Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑状态建立煤矿地表外观。");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var builder = new Builder();
            return new[] { builder.Ensure(true), builder.Ensure(false) };
        }

        sealed class Builder
        {
            readonly Material snow, iron, timber, stone, coal, coalFace, voidMaterial, rope;
            readonly Mesh collar, wheel, pile, lump;
            Transform root;

            internal Builder()
            {
                snow = Existing("覆雪"); iron = Existing("炉铁"); timber = Existing("旧木板");
                stone = Material("井圈灰石", new Color(.38f, .43f, .43f));
                coal = Material("煤块炭黑", new Color(.055f, .068f, .075f));
                coalFace = Material("煤块灰蓝断面", new Color(.105f, .125f, .14f));
                voidMaterial = Material("封闭井口暗面", new Color(.016f, .021f, .023f));
                rope = Material("旧钢缆", new Color(.24f, .28f, .28f));
                collar = MeshAsset("六边井圈", () => Ring(6, 1.08f, .70f, .30f, false));
                wheel = MeshAsset("十二边提升轮", () => Ring(12, .67f, .52f, .13f, true));
                pile = MeshAsset("不规则低面煤堆", () => CoalPile(false));
                lump = MeshAsset("棱面散煤块", () => CoalPile(true));
            }

            internal GameObject Ensure(bool shaft)
            {
                string name = shaft ? "煤矿竖井与提升架" : "露天煤棚与矿车";
                string path = Folder + "/" + name + ".prefab";
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (saved) { Check(saved, shaft); return saved; }
                root = new GameObject(name).transform;
                try
                {
                    if (shaft) Shaft(); else Shed();
                    Check(root.gameObject, shaft);
                    saved = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                    if (!saved) throw new IOException("煤矿外观保存失败：" + path);
                    return saved;
                }
                finally { Object.DestroyImmediate(root.gameObject); }
            }

            void Shaft()
            {
                // Closed dark surface suggests depth without cutting or exposing the underlying map.
                Box("井口封闭暗面", new Vector3(0, .055f, 0), new Vector3(1.5f, .05f, 1.5f), voidMaterial);
                MeshObject("六边井圈", collar, new Vector3(0, .03f, 0), Vector3.one, stone);
                foreach (float z in new[] { -.82f, .82f })
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box("提升架石基", new Vector3(side * 1.68f, .13f, z), new Vector3(.60f, .26f, .58f), stone);
                        Beam("A字提升架主腿", new Vector3(side * 1.68f, .26f, z), new Vector3(side * .36f, 6.40f, z), .24f, .26f, timber);
                        Box("主腿底部铁箍", new Vector3(side * 1.64f, .49f, z), new Vector3(.31f, .22f, .31f), iron);
                    }
                    Beam("A字架中横撑", new Vector3(-1.08f, 3.02f, z), new Vector3(1.08f, 3.02f, z), .16f, .18f, timber);
                    Beam("A字架斜拉撑", new Vector3(-1.55f, .85f, z), new Vector3(.99f, 3.20f, z), .11f, .11f, iron);
                    Beam("A字架交叉拉撑", new Vector3(1.55f, .85f, z), new Vector3(-.99f, 3.20f, z), .11f, .11f, iron);
                }
                foreach (float x in new[] { -.43f, .43f })
                    Beam("架顶纵向连梁", new Vector3(x, 6.42f, -1.06f), new Vector3(x, 6.42f, 1.06f), .22f, .22f, timber);
                Box("提升架顶横梁", new Vector3(0, 6.52f, 0), new Vector3(1.55f, .24f, 2.15f), timber);
                Box("架顶残雪", new Vector3(-.15f, 6.69f, .12f), new Vector3(1.10f, .10f, 1.75f), snow);
                MeshObject("提升绞车大轮", wheel, new Vector3(0, 5.80f, -.07f), Vector3.one, iron);
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3;
                    Beam("提升轮辐条", new Vector3(0, 5.80f, 0), new Vector3(Mathf.Cos(angle) * .57f, 5.80f + Mathf.Sin(angle) * .57f, 0), .065f, .075f, iron);
                }
                Cylinder("提升轮轴", new Vector3(0, 5.80f, 0), .13f, 1.95f, iron, Quaternion.Euler(90, 0, 0));
                foreach (float z in new[] { -.82f, .82f })
                    Box("轮轴轴承座", new Vector3(0, 5.8f, z), new Vector3(.43f, .38f, .30f), iron);
                Beam("垂入井口的提升缆", new Vector3(-.60f, 5.98f, 0), new Vector3(-.60f, .24f, 0), .028f, .028f, rope);
                Beam("牵向绞车的钢缆", new Vector3(.60f, 5.98f, 0), new Vector3(1.40f, .78f, 1.42f), .028f, .028f, rope);
                Box("绞车机座", new Vector3(1.40f, .17f, 1.43f), new Vector3(1.10f, .34f, .91f), stone);
                Cylinder("地面绞车卷筒", new Vector3(1.40f, .74f, 1.43f), .31f, .68f, rope, Quaternion.Euler(0, 0, 90));
                foreach (float x in new[] { 1.02f, 1.78f })
                {
                    Cylinder("卷筒端盘", new Vector3(x, .74f, 1.43f), .41f, .10f, iron, Quaternion.Euler(0, 0, 90));
                    Box("绞车轴承脚", new Vector3(x, .46f, 1.43f), new Vector3(.16f, .32f, .46f), iron);
                }
                Box("绞车防雪挡板", new Vector3(1.4f, 1.22f, 1.64f), new Vector3(1.12f, .12f, .40f), snow);
                // Two narrow planked edges preserve an unobstructed view of the dark mouth.
                foreach (float x in new[] { -1.12f, 1.12f })
                {
                    Box("井沿检修木踏板", new Vector3(x, .28f, 0), new Vector3(.32f, .10f, 1.35f), timber);
                    foreach (float z in new[] { -.55f, .55f })
                        Box("井边防护短柱", new Vector3(x, .70f, z), new Vector3(.085f, .82f, .085f), iron);
                    Beam("井边护栏扶手", new Vector3(x, 1.1f, -.55f), new Vector3(x, 1.1f, .55f), .065f, .065f, iron);
                }
                for (int i = 0; i < 3; i++)
                    Box("井圈碎雪", new Vector3(-.70f + i * .60f, .35f, -.80f), new Vector3(.38f, .065f, .25f), snow);
            }

            void Shed()
            {
                // Open front, partial rear slats; the irregular coal silhouette stays visible at tabletop angles.
                foreach (float x in new[] { -1.63f, 1.63f }) foreach (float z in new[] { -.40f, 1.35f })
                {
                    Box("煤棚脚石", new Vector3(x, .09f, z), new Vector3(.27f, .18f, .27f), stone);
                    float top = z > 0 ? 2.73f : 2.36f;
                    Box("煤棚木立柱", new Vector3(x, top / 2, z), new Vector3(.15f, top, .15f), timber);
                }
                foreach (float x in new[] { -1.63f, 1.63f })
                    Beam("棚侧屋梁", new Vector3(x, 2.36f, -.55f), new Vector3(x, 2.73f, 1.5f), .14f, .14f, timber);
                var roof = Box("单坡煤棚屋面", new Vector3(0, 2.62f, .49f), new Vector3(3.62f, .12f, 2.22f), iron);
                roof.localRotation = Quaternion.Euler(-10.25f, 0, 0);
                foreach (float x in new[] { -1.35f, -.40f, .70f })
                {
                    var cap = Box("棚顶条状残雪", new Vector3(x, 2.73f, .69f), new Vector3(.48f, .06f, 1.53f), snow);
                    cap.localRotation = roof.localRotation;
                }
                for (int i = 0; i < 4; i++)
                    Box("后挡煤木板", new Vector3(0, .27f + i * .24f, 1.4f), new Vector3(3.1f, .18f, .09f), timber);
                Beam("煤棚侧面斜撑", new Vector3(-1.63f, 1.4f, 1.35f), new Vector3(-1.63f, 2.34f, -.40f), .095f, .095f, timber);
                MeshObject("可见棱面煤堆", pile, new Vector3(-.55f, 0, .48f), new Vector3(1.05f, 1.18f, .88f), coal, coalFace);
                MeshObject("棚外小煤堆", pile, new Vector3(-.85f, 0, -.98f), new Vector3(.62f, .43f, .46f), coal, coalFace);
                foreach (var at in new[] { new Vector3(-1.42f, 0, -1.40f), new Vector3(-.14f, 0, -1.25f), new Vector3(-1.57f, 0, -.71f) })
                    MeshObject("散落棱煤", lump, at, new Vector3(.17f, .15f, .15f), coal, coalFace);
                // Small loaded mine cart: four wheels, a visible open-topped hopper, and a coal load.
                var cart = new Vector3(.92f, 0, -1.03f);
                foreach (float x in new[] { -.47f, .47f }) foreach (float z in new[] { -.29f, .29f })
                    Cylinder("矿车铁轮", cart + new Vector3(x, .19f, z), .19f, .09f, iron, Quaternion.Euler(0, 0, 90));
                Box("矿车底架", cart + new Vector3(0, .39f, 0), new Vector3(1.05f, .14f, .83f), iron);
                foreach (float x in new[] { -.48f, .48f })
                    Box("矿斗侧板", cart + new Vector3(x, .66f, 0), new Vector3(.08f, .50f, .85f), iron);
                foreach (float z in new[] { -.405f, .405f })
                    Box("矿斗端板", cart + new Vector3(0, .66f, z), new Vector3(.91f, .50f, .075f), iron);
                MeshObject("矿车装煤", pile, cart + new Vector3(0, .56f, 0), new Vector3(.46f, .49f, .36f), coal, coalFace);
                Beam("矿车牵引环杆", cart + new Vector3(0, .36f, -.44f), cart + new Vector3(0, .36f, -.61f), .07f, .07f, iron);
                // Short loading chute aimed at the cart; all supports end on the ground.
                foreach (float x in new[] { .54f, 1.30f })
                {
                    Box("装煤架脚垫", new Vector3(x, .045f, .65f), new Vector3(.20f, .09f, .20f), stone);
                    Beam("小装煤架腿", new Vector3(x, .08f, .65f), new Vector3(x, 1.44f, .35f), .10f, .10f, timber);
                }
                var chute = Box("装煤短滑槽", new Vector3(.92f, 1.18f, -.06f), new Vector3(.76f, .09f, 1.28f), iron);
                chute.localRotation = Quaternion.Euler(-25, 0, 0);
                foreach (float x in new[] { .53f, 1.31f })
                {
                    var edge = Box("滑槽挡煤边", new Vector3(x, 1.29f, -.06f), new Vector3(.07f, .22f, 1.28f), iron);
                    edge.localRotation = chute.localRotation;
                }
                MeshObject("滑槽待装煤", lump, new Vector3(.92f, 1.37f, .30f), new Vector3(.26f, .18f, .23f), coal, coalFace);
            }

            void MeshObject(string name, Mesh mesh, Vector3 at, Vector3 scale, params Material[] materials)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false); go.transform.localPosition = at; go.transform.localScale = scale;
                go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }
            Transform Box(string name, Vector3 at, Vector3 scale, Material material) => Primitive(name, PrimitiveType.Cube, at, scale, material);
            void Cylinder(string name, Vector3 at, float radius, float length, Material material, Quaternion rotation)
            {
                var t = Primitive(name, PrimitiveType.Cylinder, at, new Vector3(radius * 2, length / 2, radius * 2), material); t.localRotation = rotation;
            }
            void Beam(string name, Vector3 a, Vector3 b, float width, float depth, Material material)
            {
                var t = Box(name, (a + b) / 2, new Vector3(width, Vector3.Distance(a, b), depth), material);
                t.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            }
            Transform Primitive(string name, PrimitiveType type, Vector3 at, Vector3 size, Material material)
            {
                var go = GameObject.CreatePrimitive(type); go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root, false); go.transform.localPosition = at; go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = material; return go.transform;
            }
        }

        static void Check(GameObject prefab, bool shaft)
        {
            Bounds bounds = default; bool found = false;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) throw new InvalidDataException("煤矿外观缺失网格。");
                var b = filter.sharedMesh.bounds; var matrix = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (float x in new[] { b.min.x, b.max.x }) foreach (float y in new[] { b.min.y, b.max.y }) foreach (float z in new[] { b.min.z, b.max.z })
                {
                    var p = matrix.MultiplyPoint3x4(new Vector3(x, y, z));
                    if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; } else bounds.Encapsulate(p);
                }
            }
            if (!found || bounds.size.x > (shaft ? 4.6f : 3.8f) || bounds.size.z > (shaft ? 4.6f : 3.6f) ||
                bounds.min.y < -.002f || bounds.min.y > .002f || bounds.max.y > (shaft ? 7f : 3f) || bounds.max.y < (shaft ? 6.5f : 2.5f))
                throw new InvalidDataException("煤矿模块包围不符：" + prefab.name + " " + bounds);
            if (prefab.GetComponentsInChildren<Collider>(true).Length != 0) throw new InvalidDataException("煤矿外观不应带碰撞体。");
        }

        static Mesh Ring(int segments, float outer, float inner, float thickness, bool vertical)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 Point(float r, float a, float h) => vertical ? new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, h) : new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int n = v.Count; v.AddRange(new[] { a, b, c, d }); t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); }
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments;
                var p = Point(outer, a, 0); var q = Point(outer, b, 0); var u = Point(inner, a, 0); var w = Point(inner, b, 0);
                var up = vertical ? Vector3.forward * thickness : Vector3.up * thickness;
                Quad(p, q, q + up, p + up); Quad(w, u, u + up, w + up);
                Quad(p + up, q + up, w + up, u + up); Quad(q, p, u, w);
            }
            // In XZ the angle winds clockwise viewed from above; vertical XY reverses that orientation.
            if (!vertical) for (int i = 0; i < t.Count; i += 3) { int swap = t[i]; t[i] = t[i + 1]; t[i + 1] = swap; }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        static Mesh CoalPile(bool small)
        {
            var vertices = new List<Vector3>(); var dark = new List<int>(); var light = new List<int>();
            int count = small ? 5 : 9;
            Vector3 Edge(int i, bool upper)
            {
                i %= count;
                float a = i * Mathf.PI * 2 / count;
                float r = upper ? .48f + .07f * (i % 3) : .88f + .06f * (i % 3);
                return new Vector3(Mathf.Cos(a) * r, upper ? .43f + .12f * (i % 3) : 0, Mathf.Sin(a) * r);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c, bool bright)
            {
                int n = vertices.Count; vertices.AddRange(new[] { a, b, c }); (bright ? light : dark).AddRange(new[] { n, n + 1, n + 2 });
            }
            var peak = new Vector3(-.12f, 1, .11f);
            for (int i = 0; i < count; i++)
            {
                var a = Edge(i, false); var b = Edge(i + 1, false); var c = Edge(i, true); var d = Edge(i + 1, true);
                Tri(a, c, d, i % 4 == 0); Tri(a, d, b, false); Tri(c, peak, d, i % 3 == 0); Tri(Vector3.zero, a, b, false);
            }
            var mesh = new Mesh { subMeshCount = 2 }; mesh.SetVertices(vertices); mesh.SetTriangles(dark, 0); mesh.SetTriangles(light, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        static Material Existing(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterSmallSettlements/Modules/" + name + ".mat");
            if (!material) throw new FileNotFoundException("煤矿外观需要既有材质：" + name); return material;
        }
        static Material Material(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (!shader) throw new InvalidOperationException("缺少URP Lit着色器。");
            material = new Material(shader) { name = name }; material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .08f);
            AssetDatabase.CreateAsset(material, path); return material;
        }
        static Mesh MeshAsset(string name, Func<Mesh> create)
        {
            string path = Folder + "/" + name + ".asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh) return mesh;
            mesh = create(); mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
    }
}
