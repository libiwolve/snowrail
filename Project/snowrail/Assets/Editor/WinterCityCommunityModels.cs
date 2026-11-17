using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Frontage-only models for the existing 6.2 x 5.6 two-storey city shell.</summary>
    internal sealed class WinterCityCommunityModels
    {
        readonly string folder;
        readonly Material snow, teal, pale, iron, wood, ochre, window;
        Transform root;

        internal WinterCityCommunityModels(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            snow = Mat("公共门面雪帽", new Color(.89f, .92f, .93f));
            teal = Mat("诊疗灰绿搪瓷", new Color(.30f, .48f, .47f));
            pale = Mat("浅象牙标记", new Color(.85f, .87f, .76f));
            iron = Mat("门面暗铁", new Color(.19f, .24f, .25f));
            wood = Mat("厨房旧棕木", new Color(.43f, .32f, .24f));
            ochre = Mat("配给旧赭黄", new Color(.65f, .47f, .27f));
            window = Mat("公共暖窗", new Color(.83f, .65f, .37f));
        }

        internal GameObject Ensure(bool clinic)
        {
            string name = clinic ? "南街诊疗门面" : "南街配给厨房门面";
            string path = folder + "/" + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab) return prefab;
            root = new GameObject(name).transform;
            try
            {
                if (clinic) Clinic(); else Kitchen();
                prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                if (!prefab) throw new IOException("公共门面保存失败：" + name);
                return prefab;
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        void Clinic()
        {
            // The existing central door remains visible inside its original vestibule.
            Box("诊疗门斗左保温面", new Vector3(-.84f, 1.08f, -3.31f), new Vector3(.13f, 2.12f, .76f), teal);
            Box("诊疗门斗右保温面", new Vector3(.84f, 1.08f, -3.31f), new Vector3(.13f, 2.12f, .76f), teal);
            Box("诊疗防风门框", new Vector3(0, 2.05f, -3.72f), new Vector3(1.82f, .20f, .16f), teal);
            Box("门斗顶部灰绿檐", new Vector3(0, 2.38f, -3.34f), new Vector3(2.04f, .16f, 1.30f), teal);
            Box("门斗雪帽", new Vector3(0, 2.50f, -3.34f), new Vector3(2.10f, .12f, 1.33f), snow);
            // A larger, shaded warm bay reads as a public room from the street.
            Window(new Vector3(-1.88f, 1.53f, -3.02f), 1.92f, 1.39f, teal);
            Box("诊疗窗遮檐", new Vector3(-1.88f, 2.29f, -3.20f), new Vector3(2.08f, .10f, .63f), teal);
            Box("诊疗窗檐薄雪", new Vector3(-1.88f, 2.36f, -3.20f), new Vector3(2.12f, .06f, .65f), snow);
            Box("诊疗门牌背板", new Vector3(1.95f, 2.66f, -3.02f), new Vector3(1.42f, 1.1f, .14f), teal);
            Box("淡色医疗十字横", new Vector3(1.95f, 2.66f, -3.11f), new Vector3(.88f, .28f, .05f), pale);
            Box("淡色医疗十字竖", new Vector3(1.95f, 2.66f, -3.12f), new Vector3(.28f, .88f, .05f), pale);
            Box("等候长凳坐面", new Vector3(-1.98f, .51f, -3.40f), new Vector3(1.62f, .12f, .37f), wood);
            Box("等候长凳靠背", new Vector3(-1.98f, .79f, -3.22f), new Vector3(1.62f, .36f, .08f), wood);
            foreach (float x in new[] { -2.57f, -1.39f })
                Box("等候长凳支脚", new Vector3(x, .28f, -3.40f), new Vector3(.10f, .46f, .28f), iron);
            Box("门边看诊告示板", new Vector3(1.7f, 1.36f, -3.04f), new Vector3(.65f, .79f, .10f), wood);
            Box("告示浅色底", new Vector3(1.7f, 1.36f, -3.10f), new Vector3(.51f, .65f, .03f), pale);
            for (int i = 0; i < 3; i++) Box("告示简洁横线", new Vector3(1.7f, 1.52f - i * .16f, -3.125f), new Vector3(.33f, .035f, .02f), teal);
        }

        void Kitchen()
        {
            // Two serving windows and a broad timber fascia distinguish the kitchen from the clinic.
            foreach (float x in new[] { -1.9f, 1.9f })
            {
                Box("配给窗口木框", new Vector3(x, 1.45f, -3.02f), new Vector3(2f, 1.53f, .23f), wood);
                Box("配给暖窗上半", new Vector3(x, 1.81f, -3.16f), new Vector3(1.55f, .57f, .04f), window);
                Box("配给开口暗面", new Vector3(x, 1.24f, -3.16f), new Vector3(1.55f, .49f, .05f), iron);
                Box("配给台木柜面", new Vector3(x, .72f, -3.19f), new Vector3(1.72f, .45f, .30f), ochre);
                Box("配给取餐台", new Vector3(x, .99f, -3.31f), new Vector3(1.89f, .12f, .61f), wood);
                foreach (float dx in new[] { -.52f, .52f })
                    Box("柜面竖筋", new Vector3(x + dx, .72f, -3.355f), new Vector3(.055f, .39f, .035f), wood);
                Box("配给窗提拉横框", new Vector3(x, 1.52f, -3.20f), new Vector3(1.59f, .07f, .07f), pale);
            }
            Box("厨房连檐木梁", new Vector3(0, 2.45f, -3.35f), new Vector3(5.62f, .20f, .83f), wood);
            Box("厨房连檐厚雪", new Vector3(0, 2.59f, -3.35f), new Vector3(5.67f, .13f, .87f), snow);
            foreach (float x in new[] { -2.5f, 2.5f })
            {
                var brace = Box("木檐斜撑", new Vector3(x, 2.13f, -3.28f), new Vector3(.10f, .61f, .10f), wood);
                brace.localRotation = Quaternion.Euler(-34, 0, 0);
            }
            Box("公共厨房图形招牌", new Vector3(0, 2.96f, -3.04f), new Vector3(2.02f, .64f, .15f), ochre);
            BowlSymbol(new Vector3(-.25f, 2.92f, -3.14f));
            Box("勺柄图形", new Vector3(.63f, 2.89f, -3.15f), new Vector3(.065f, .35f, .035f), pale);
            Disc("勺头图形", new Vector3(.63f, 3.10f, -3.15f), .12f, .04f, pale);
            // Wall-mounted kitchen extract remains below the existing roof and inside its overhang.
            Box("厨房烟罩", new Vector3(2.76f, 2.98f, -3.03f), new Vector3(.44f, .42f, .34f), iron);
            Pipe("厨房外排竖管", new Vector3(2.76f, 3.20f, -3.03f), new Vector3(2.76f, 4.70f, -3.03f), .13f, iron);
            Box("排烟防雪帽", new Vector3(2.76f, 4.80f, -3.03f), new Vector3(.49f, .12f, .43f), snow);
            // Simple tableware is built into the existing counter, not scattered into the street.
            foreach (float x in new[] { -2.24f, -1.78f })
            {
                Cylinder("配给台搪瓷碗", new Vector3(x, 1.12f, -3.36f), new Vector3(.25f, .08f, .25f), pale);
                Cylinder("碗口暗面", new Vector3(x, 1.205f, -3.36f), new Vector3(.19f, .012f, .19f), iron);
            }
        }

        void BowlSymbol(Vector3 at)
        {
            Box("餐碗图形口沿", at + new Vector3(0, .10f, 0), new Vector3(.75f, .07f, .04f), pale);
            Box("餐碗图形底", at + new Vector3(0, -.13f, 0), new Vector3(.35f, .07f, .04f), pale);
            foreach (int side in new[] { -1, 1 })
            {
                var flank = Box("餐碗图形侧边", at + new Vector3(side * .27f, -.02f, 0), new Vector3(.07f, .30f, .04f), pale);
                flank.localRotation = Quaternion.Euler(0, 0, side * -35);
            }
            foreach (float x in new[] { -.16f, .16f })
                Box("餐碗热气图形", at + new Vector3(x, .25f, 0), new Vector3(.045f, .17f, .04f), pale);
        }

        void Window(Vector3 at, float width, float height, Material frame)
        {
            Box("诊疗宽窗保温框", at, new Vector3(width, height, .18f), frame);
            Box("诊疗宽窗暖玻璃", at + new Vector3(0, 0, -.12f), new Vector3(width - .20f, height - .20f, .04f), window);
            Box("诊疗窗中梃", at + new Vector3(0, 0, -.16f), new Vector3(.08f, height - .1f, .05f), pale);
        }

        void Disc(string name, Vector3 at, float radius, float depth, Material material)
        {
            var t = Cylinder(name, at, new Vector3(radius * 2, depth / 2, radius * 2), material);
            t.localRotation = Quaternion.Euler(90, 0, 0);
        }

        void Pipe(string name, Vector3 start, Vector3 end, float radius, Material material)
        {
            var t = Cylinder(name, (start + end) * .5f, new Vector3(radius * 2, Vector3.Distance(start, end) * .5f, radius * 2), material);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
        }

        Transform Cylinder(string name, Vector3 at, Vector3 size, Material material) => Primitive(name, PrimitiveType.Cylinder, at, size, material);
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

        Material Mat(string name, Color color)
        {
            string path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("缺少URP Lit着色器。");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
