using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Editable roof additions, authored in each existing service building's local coordinates.</summary>
    internal sealed class WinterCityIdentityModels
    {
        readonly string folder;
        readonly Material snow, steel, insulation, oxide, glass, warm;
        Transform root;

        internal WinterCityIdentityModels(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            snow = Material("粉白积雪", new Color(.88f, .91f, .92f));
            steel = Material("深灰检修钢", new Color(.21f, .27f, .29f));
            insulation = Material("灰青保温外壳", new Color(.43f, .57f, .57f));
            oxide = Material("旧红维修标记", new Color(.49f, .25f, .20f));
            glass = Material("灰蓝采光玻璃", new Color(.39f, .53f, .58f));
            warm = Material("旧乳黄设备铭牌", new Color(.73f, .62f, .40f));
        }

        internal GameObject Ensure(int kind)
        {
            string name = new[] { "集中供热双筒换热平台", "维修库天窗与设备检修台", "发电房双风机冷却组", "水塔融雪与检修设备" }[kind];
            string path = folder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing; // Keep subsequent hand-authored edits.
            root = new GameObject(name).transform;
            try
            {
                switch (kind) { case 0: Heat(); break; case 1: Workshop(); break; case 2: Power(); break; case 3: Water(); break; }
                var result = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                if (!result) throw new IOException("无法保存城市细节预制体：" + name);
                return result;
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        void Heat()
        {
            // Front half of the existing 10 x 8 roof; original twin stacks remain clear at z=1.6.
            Platform(new Vector3(0, 5.83f, -1.8f), 8.1f, 2.8f);
            foreach (float x in new[] { -2.1f, 2.1f })
            {
                Cylinder("卧式保温换热筒", new Vector3(x, 6.72f, -1.7f), .64f, 2.5f, insulation, Quaternion.Euler(0, 0, 90));
                foreach (float dx in new[] { -.88f, .88f })
                {
                    Box("换热筒鞍座", new Vector3(x + dx, 6.13f, -1.7f), new Vector3(.22f, .55f, 1.16f), steel);
                    Cylinder("换热筒抱箍", new Vector3(x + dx, 6.72f, -1.7f), .67f, .13f, steel, Quaternion.Euler(0, 0, 90));
                }
                Box("筒顶挂雪", new Vector3(x, 7.27f, -1.7f), new Vector3(2.32f, .13f, .65f), snow);
                Pipe("下行保温供热管", new Vector3(x, 6.74f, -1.7f), new Vector3(x, 6.74f, -.4f), .18f, insulation);
                Pipe("供热管竖节", new Vector3(x, 6.74f, -.4f), new Vector3(x, 5.75f, -.4f), .18f, insulation);
                Valve(new Vector3(x, 6.74f, -.42f));
            }
            Pipe("屋顶并联汇管", new Vector3(-2.1f, 6.1f, -.4f), new Vector3(2.1f, 6.1f, -.4f), .18f, insulation);
            Ladder(new Vector3(5.07f, 2.9f, -1.3f), 5.65f);
            Box("供热厂外部设备铭牌", new Vector3(2.8f, 2.55f, -4.09f), new Vector3(2.1f, .68f, .12f), insulation);
            foreach (float x in new[] { 2.22f, 2.8f, 3.38f })
                Box("供热铭牌三道暖纹", new Vector3(x, 2.55f, -4.16f), new Vector3(.17f, .44f, .05f), warm);
        }

        void Workshop()
        {
            // Retain the existing equipment housing at (1, 4.7, 1); use the empty left roof.
            Box("北向采光天窗基座", new Vector3(-2.25f, 4.43f, .15f), new Vector3(2.35f, .38f, 3.5f), steel);
            var roof = Box("斜面采光窗", new Vector3(-2.25f, 4.87f, .15f), new Vector3(2.18f, .13f, 3.42f), glass);
            roof.localRotation = Quaternion.Euler(0, 0, 16);
            foreach (float z in new[] { -1.36f, -.62f, .12f, .86f, 1.6f })
            {
                var rib = Box("天窗钢压条", new Vector3(-2.25f, 4.96f, z), new Vector3(2.24f, .08f, .09f), steel);
                rib.localRotation = roof.localRotation;
            }
            Box("高沿积雪", new Vector3(-1.17f, 5.26f, .15f), new Vector3(.18f, .13f, 3.48f), snow);
            Platform(new Vector3(.65f, 4.34f, -2.3f), 4.5f, 1.25f);
            Cylinder("检修台管材卷轴", new Vector3(1.9f, 4.86f, -2.26f), .43f, .85f, insulation, Quaternion.Euler(0, 0, 90));
            foreach (float x in new[] { 1.42f, 2.38f })
                Cylinder("卷轴端盘", new Vector3(x, 4.86f, -2.26f), .53f, .12f, oxide, Quaternion.Euler(0, 0, 90));
            Box("检修台工具柜", new Vector3(-.5f, 4.75f, -2.3f), new Vector3(.75f, .7f, .65f), insulation);
            Box("工具柜雪帽", new Vector3(-.5f, 5.14f, -2.3f), new Vector3(.82f, .10f, .73f), snow);
            Box("维修库门楣", new Vector3(0, 3.37f, -3.66f), new Vector3(4.5f, .35f, .14f), oxide);
            foreach (float x in new[] { -1.7f, -1.05f, 1.05f, 1.7f })
                Box("门楣设备编号条", new Vector3(x, 3.37f, -3.75f), new Vector3(.24f, .22f, .04f), warm);
        }

        void Power()
        {
            // Existing exhausts at (+/-2, 1) remain unobstructed.
            Box("冷却机保温壳", new Vector3(0, 4.74f, -1.0f), new Vector3(4.75f, .92f, 2.1f), insulation);
            foreach (float x in new[] { -1.12f, 1.12f })
            {
                Cylinder("轴流风机深井", new Vector3(x, 5.23f, -1f), .78f, .12f, steel);
                Cylinder("风机中心轴", new Vector3(x, 5.39f, -1f), .18f, .22f, insulation);
                for (int i = 0; i < 3; i++)
                {
                    var blade = Box("三叶风机", new Vector3(x, 5.33f, -1f), new Vector3(1.3f, .07f, .17f), oxide);
                    blade.localRotation = Quaternion.Euler(0, i * 60, 0);
                }
                for (int i = -2; i <= 2; i++)
                    Box("风机保护格栅", new Vector3(x + i * .23f, 5.48f, -1f), new Vector3(.045f, .045f, 1.25f), steel);
            }
            foreach (float z in new[] { -2f, 0f })
                Box("冷却机雪边", new Vector3(0, 5.26f, z), new Vector3(4.8f, .13f, .16f), snow);
            for (int i = 0; i < 5; i++)
                Box("冷却机前百叶", new Vector3(0, 4.43f + i * .15f, -2.08f), new Vector3(4.4f, .06f, .07f), steel);
            Pipe("冷却回流保温管", new Vector3(0, 4.59f, .12f), new Vector3(0, 4.59f, 1.75f), .18f, insulation);
            Pipe("冷却管入屋节", new Vector3(0, 4.59f, 1.75f), new Vector3(0, 4.2f, 1.75f), .18f, insulation);
        }

        void Water()
        {
            // All new components sit inside the original 5.6 x 5.6 snow cap.
            Cylinder("融雪过滤检修罐", new Vector3(-.85f, 8.28f, .4f), .8f, 1.08f, insulation);
            Cylinder("过滤罐积雪盖", new Vector3(-.85f, 8.86f, .4f), .85f, .14f, snow);
            foreach (float y in new[] { 7.96f, 8.56f })
                Cylinder("检修罐加强箍", new Vector3(-.85f, y, .4f), .83f, .10f, steel);
            Box("水塔检修踏板", new Vector3(1.25f, 7.81f, .1f), new Vector3(1.3f, .15f, 3.4f), steel);
            Rail(new Vector3(2.02f, 7.91f, -1.6f), new Vector3(2.02f, 7.91f, 1.8f), .72f);
            Pipe("融雪过滤横管", new Vector3(-.85f, 8.18f, -.4f), new Vector3(-.85f, 8.18f, -1.6f), .14f, insulation);
            Pipe("融雪过滤回流管", new Vector3(-.85f, 8.18f, -1.6f), new Vector3(.7f, 8.18f, -1.6f), .14f, insulation);
            Pipe("融雪过滤下行管", new Vector3(.7f, 8.18f, -1.6f), new Vector3(.7f, 7.7f, -1.6f), .14f, insulation);
            Valve(new Vector3(.3f, 8.18f, -1.6f));
            Ladder(new Vector3(2.69f, 3.9f, -.6f), 7.5f);
            foreach (float y in new[] { 1f, 2.8f, 4.3f })
                foreach (float z in new[] { -.95f, -.25f })
                    Box("水塔检修梯墙托", new Vector3(2.49f, y, z), new Vector3(.52f, .08f, .08f), steel);
        }

        void Platform(Vector3 at, float width, float depth)
        {
            Box("防滑检修平台", at, new Vector3(width, .16f, depth), steel);
            // The snow is broken by clear walking strips, rather than hiding the machinery.
            Box("平台边积雪", at + new Vector3(0, .12f, -depth / 2 + .16f), new Vector3(width, .1f, .25f), snow);
            Rail(at + new Vector3(-width / 2, .08f, -depth / 2), at + new Vector3(width / 2, .08f, -depth / 2), .76f);
            Rail(at + new Vector3(-width / 2, .08f, -depth / 2), at + new Vector3(-width / 2, .08f, depth / 2), .76f);
            Rail(at + new Vector3(width / 2, .08f, -depth / 2), at + new Vector3(width / 2, .08f, depth / 2), .76f);
        }

        void Rail(Vector3 start, Vector3 end, float height)
        {
            int intervals = Mathf.CeilToInt(Vector3.Distance(start, end) / 1.25f);
            for (int i = 0; i <= intervals; i++)
                Pipe("检修护栏立柱", Vector3.Lerp(start, end, (float)i / intervals), Vector3.Lerp(start, end, (float)i / intervals) + Vector3.up * height, .045f, oxide);
            Pipe("检修护栏扶手", start + Vector3.up * height, end + Vector3.up * height, .045f, oxide);
        }

        void Ladder(Vector3 at, float height)
        {
            // Recessed against the existing wall, beneath the original eave/overhang.
            foreach (float z in new[] { -.35f, .35f })
                Box("墙面检修梯侧梁", at + new Vector3(0, 0, z), new Vector3(.10f, height, .08f), steel);
            int steps = Mathf.FloorToInt(height / .36f);
            for (int i = 0; i < steps; i++)
                Box("检修梯横档", at + new Vector3(.04f, -height / 2 + .23f + i * .36f, 0), new Vector3(.12f, .065f, .74f), steel);
        }

        void Valve(Vector3 at)
        {
            Pipe("阀门短轴", at, at + Vector3.up * .32f, .055f, steel);
            Cylinder("红色阀门轮", at + Vector3.up * .34f, .26f, .075f, oxide);
            Box("阀门轮中心", at + Vector3.up * .39f, new Vector3(.13f, .04f, .13f), steel);
        }

        void Pipe(string name, Vector3 start, Vector3 end, float radius, Material material)
        {
            Cylinder(name, (start + end) / 2, radius, Vector3.Distance(start, end), material,
                Quaternion.FromToRotation(Vector3.up, end - start));
        }

        void Cylinder(string name, Vector3 at, float radius, float length, Material material, Quaternion? rotation = null)
        {
            var t = Primitive(name, PrimitiveType.Cylinder, at, new Vector3(radius * 2, length / 2, radius * 2), material);
            t.localRotation = rotation ?? Quaternion.identity;
        }

        Transform Box(string name, Vector3 at, Vector3 size, Material material) => Primitive(name, PrimitiveType.Cube, at, size, material);

        Transform Primitive(string name, PrimitiveType type, Vector3 at, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        Material Material(string name, Color color)
        {
            string path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("缺少 URP Lit 材质着色器。");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
