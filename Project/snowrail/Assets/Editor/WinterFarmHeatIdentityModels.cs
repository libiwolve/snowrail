using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal sealed class WinterFarmHeatIdentityModels
    {
        readonly string folder;
        readonly Material snow, shell, iron, pale, returnPipe, supplyPipe, glass, stone;
        readonly Mesh hex;
        Transform root;

        internal WinterFarmHeatIdentityModels(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            snow = Mat("供暖站粉白雪", new Color(.89f, .93f, .94f));
            shell = Mat("灰绿保温夹板", new Color(.44f, .60f, .56f));
            iron = Mat("供暖站暗钢", new Color(.21f, .28f, .29f));
            pale = Mat("奶白保温护套", new Color(.78f, .82f, .75f));
            returnPipe = Mat("回水蓝灰标记", new Color(.33f, .49f, .58f));
            supplyPipe = Mat("供水旧红标记", new Color(.57f, .34f, .25f));
            glass = Mat("维护房暖窗", new Color(.76f, .65f, .42f));
            stone = Mat("浅灰检修基台", new Color(.53f, .60f, .59f));
            hex = HexMesh();
        }

        internal GameObject Ensure()
        {
            string path = folder + "/地热换热供暖站.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            root = new GameObject("地热换热供暖站").transform;
            try
            {
                Box("原足印内检修基台", new Vector3(0, .12f, 0), new Vector3(9.65f, .24f, 7.4f), stone);
                House();
                foreach (float z in new[] { -1.65f, 1.65f }) Tank(new Vector3(2.75f, .28f, z));
                Exchanger();
                Manifold();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                if (!prefab) throw new IOException("无法保存换热供暖站模型。");
                return prefab;
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        void House()
        {
            Box("低矮保温维护房", new Vector3(-2.95f, 1.73f, .05f), new Vector3(3.45f, 3f, 5.9f), shell);
            Box("维护房暗色基脚", new Vector3(-2.95f, .48f, .05f), new Vector3(3.5f, .43f, 5.95f), iron);
            foreach (int side in new[] { -1, 1 })
            {
                var roof = Box("浅坡厚雪屋面", new Vector3(-2.95f, 3.49f, .05f + side * 1.49f), new Vector3(3.78f, .21f, 3.17f), snow);
                roof.localRotation = Quaternion.Euler(side * 10, 0, 0);
            }
            Box("维护房外门", new Vector3(-2.95f, 1.29f, -2.95f), new Vector3(1.02f, 2.12f, .15f), iron);
            Box("维护房门窗", new Vector3(-2.95f, 1.76f, -3.04f), new Vector3(.61f, .65f, .04f), glass);
            Box("维护房雪檐", new Vector3(-2.95f, 2.47f, -3.23f), new Vector3(1.55f, .15f, .72f), snow);
            Box("门阶", new Vector3(-2.95f, .30f, -3.24f), new Vector3(1.42f, .18f, .78f), stone);
            foreach (float z in new[] { -1.65f, .0f, 1.65f })
            {
                Box("维护房侧窗框", new Vector3(-4.72f, 1.88f, z), new Vector3(.12f, .92f, .92f), iron);
                Box("维护房暖侧窗", new Vector3(-4.79f, 1.88f, z), new Vector3(.035f, .70f, .70f), glass);
            }
            // Modest roof vent for the retained auxiliary equipment, not a new heat source.
            Pipe("备用设备短排气", new Vector3(-3.9f, 3.62f, 1.8f), new Vector3(-3.9f, 4.18f, 1.8f), .14f, iron);
            Box("短排气雪帽", new Vector3(-3.9f, 4.23f, 1.8f), new Vector3(.45f, .12f, .45f), snow);
            Box("维护房管路示意牌", new Vector3(-1.77f, 2.22f, -3.0f), new Vector3(.70f, .55f, .1f), pale);
            foreach (float x in new[] { -1.94f, -1.61f })
                Box("示意牌双水路", new Vector3(x, 2.22f, -3.06f), new Vector3(.085f, .38f, .035f), x < -1.7f ? supplyPipe : returnPipe);
        }

        void Tank(Vector3 at)
        {
            Hex("六角保温罐脚", at + Vector3.up * .12f, new Vector3(1.21f, .24f, 1.21f), iron);
            Hex("六角保温储热罐", at + Vector3.up * 1.62f, new Vector3(1.16f, 2.85f, 1.16f), shell);
            foreach (float y in new[] { .5f, 1.6f, 2.7f })
                Hex("六角保温板加强箍", at + Vector3.up * y, new Vector3(1.20f, .10f, 1.20f), pale);
            Hex("六角储热罐雪盖", at + Vector3.up * 3.12f, new Vector3(1.24f, .19f, 1.24f), snow);
            Hex("储热罐顶检修盖", at + Vector3.up * 3.3f, new Vector3(.36f, .19f, .36f), iron);
            Hex("检修盖薄雪", at + Vector3.up * 3.42f, new Vector3(.39f, .06f, .39f), snow);
            Box("罐体水位观察条", at + new Vector3(1.17f, 1.62f, 0), new Vector3(.075f, 1.65f, .18f), iron);
            Box("水位浅色刻度", at + new Vector3(1.22f, 1.62f, 0), new Vector3(.03f, 1.3f, .07f), pale);
            foreach (float y in new[] { .75f, 2.25f })
                Pipe("储热罐侧接管", at + new Vector3(-1.08f, y, 0), at + new Vector3(-1.95f, y, 0), .17f, pale);
        }

        void Exchanger()
        {
            Box("换热器底座", new Vector3(.1f, .40f, 0), new Vector3(1.5f, .22f, 3.95f), iron);
            foreach (float z in new[] { -1.55f, 1.55f })
                Box("板式换热器端板", new Vector3(.1f, 1.64f, z), new Vector3(1.20f, 2.25f, .19f), supplyPipe);
            for (int i = 0; i < 12; i++)
                Box("外露换热板边", new Vector3(.1f, 1.64f, -1.35f + i * .245f), new Vector3(1.05f, 1.98f, .12f), i % 3 == 0 ? iron : pale);
            foreach (float x in new[] { -.51f, .71f })
                foreach (float y in new[] { .8f, 2.5f })
                    Pipe("换热器拉紧杆", new Vector3(x, y, -1.75f), new Vector3(x, y, 1.75f), .055f, iron);
            Box("换热器雪挡", new Vector3(.1f, 2.93f, 0), new Vector3(1.56f, .13f, 3.88f), snow);
            foreach (float y in new[] { 1.03f, 2.22f })
                Pipe("维护房闭式换热接管", new Vector3(-1.3f, y, .8f), new Vector3(-.4f, y, .8f), .16f, pale);
        }

        void Manifold()
        {
            foreach (int row in new[] { 0, 1 })
            {
                float y = .95f + row * .76f;
                var colour = row == 0 ? returnPipe : supplyPipe;
                Pipe("供回水保温横管", new Vector3(-.65f, y, -3.25f), new Vector3(4.2f, y, -3.25f), .18f, pale);
                foreach (float x in new[] { .45f, 2.2f, 3.55f })
                {
                    Pipe("水路彩色接口", new Vector3(x - .11f, y, -3.25f), new Vector3(x + .11f, y, -3.25f), .21f, colour);
                    Pipe("手动阀门轴", new Vector3(x, y, -3.25f), new Vector3(x, y, -3.62f), .06f, iron);
                    var valve = Cylinder("供回水检修手轮", new Vector3(x, y, -3.65f), new Vector3(.41f, .045f, .41f), colour);
                    valve.localRotation = Quaternion.Euler(90, 0, 0);
                }
                Pipe("换热器前接弯竖节", new Vector3(-.45f, y, -3.25f), new Vector3(-.45f, y, -1.6f), .16f, pale);
                Pipe("储热罐前接弯竖节", new Vector3(2.75f, y, -3.25f), new Vector3(2.75f, y, -2.6f), .16f, pale);
            }
            foreach (float x in new[] { -.6f, 1.45f, 4.15f })
                Box("管组落地支架", new Vector3(x, .85f, -3.25f), new Vector3(.11f, 1.4f, .5f), iron);
            Box("管组防雪檐", new Vector3(1.8f, 2.09f, -3.25f), new Vector3(5.1f, .12f, .73f), snow);
        }

        void Hex(string name, Vector3 at, Vector3 size, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false); go.transform.localPosition = at; go.transform.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = hex; go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        void Pipe(string name, Vector3 start, Vector3 end, float radius, Material material)
        {
            var t = Cylinder(name, (start + end) / 2, new Vector3(radius * 2, Vector3.Distance(start, end) / 2, radius * 2), material);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
        }
        Transform Cylinder(string name, Vector3 at, Vector3 size, Material material) => Primitive(name, PrimitiveType.Cylinder, at, size, material);
        Transform Box(string name, Vector3 at, Vector3 size, Material material) => Primitive(name, PrimitiveType.Cube, at, size, material);
        Transform Primitive(string name, PrimitiveType type, Vector3 at, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false); go.transform.localPosition = at; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material; return go.transform;
        }
        Material Mat(string name, Color color)
        {
            string path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (!shader) throw new InvalidOperationException("缺少URP Lit着色器。");
            var material = new Material(shader) { name = name }; material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(material, path); return material;
        }
        Mesh HexMesh()
        {
            string path = folder + "/六边保温构件.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing) return existing;
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int index = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); triangles.AddRange(new[] { index, index + 1, index + 2 }); }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3, b = (i + 1) * Mathf.PI / 3;
                var p = new Vector3(Mathf.Cos(a), .5f, Mathf.Sin(a)); var q = new Vector3(Mathf.Cos(b), .5f, Mathf.Sin(b));
                var lowP = p - Vector3.up; var lowQ = q - Vector3.up;
                Tri(Vector3.up * .5f, q, p); Tri(Vector3.down * .5f, lowP, lowQ);
                Tri(p, q, lowQ); Tri(p, lowQ, lowP);
            }
            var mesh = new Mesh { name = "六边保温构件" }; mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
    }
}
