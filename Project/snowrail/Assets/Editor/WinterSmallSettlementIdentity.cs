using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Site-local identity; shared small-settlement modules and scene data are never edited.</summary>
    public static class WinterSmallSettlementIdentity
    {
        const string Folder = "Assets/Art/WinterSmallSettlementIdentity/";
        const string Sites = "Assets/Art/WinterSettlementVariedCityV04/";
        const string Detail = "[Small settlement identity]";
        static string BackupFolder => Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-identity/small");

        [MenuItem("Snowrail/聚落/补齐林村与猎人散居外观")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请在编辑模式更新聚落外观。");
            Directory.CreateDirectory(BackupFolder);
            Backup(Sites + "Village.prefab");
            Backup(Sites + "Dwelling.prefab");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var art = new SmallSettlementModelBuilder(Folder);
            var models = new Dictionary<string, GameObject>
            {
                { "store", art.Save("林村开敞木料仓", art.LumberStore) },
                { "rack", art.Save("林村板材架", art.LumberRack) },
                { "bench", art.Save("林村锯木台", art.SawYard) },
                { "sled", art.Save("林村运木雪橇", art.LogSled) },
                { "hunter", art.Save("猎人生活棚", art.HunterShelter) }
            };
            var village = PrefabUtility.LoadPrefabContents(Sites + "Village.prefab");
            GameObject dwelling = null;
            var notes = new List<string>();
            try
            {
                dwelling = PrefabUtility.LoadPrefabContents(Sites + "Dwelling.prefab");
                Replace(village, "store/0", models["store"], notes);
                Replace(village, "west/0 detail wood", models["rack"], notes);
                Replace(village, "east/0 detail wood", models["bench"], notes);
                Replace(village, "back/0 detail wood", models["sled"], notes);
                Replace(dwelling, "home/0 detail wood", models["hunter"], notes);
                if (!PrefabUtility.SaveAsPrefabAsset(village, Sites + "Village.prefab")) throw new IOException("林村源 prefab 保存失败。");
                if (!PrefabUtility.SaveAsPrefabAsset(dwelling, Sites + "Dwelling.prefab")) throw new IOException("散居源 prefab 保存失败。");
                AssetDatabase.SaveAssets();
                notes.Add("Only Village/Dwelling renderers and nested identity prefabs changed. Houses, stone footings, snow paths, root transforms and footprint assets retained. No scene/world generation.");
                File.WriteAllLines(Path.Combine(BackupFolder, "applied.txt"), notes);
                Debug.Log("林村木材作业与猎人散居外观已保存：" + Folder);
            }
            finally
            {
                if (dwelling) PrefabUtility.UnloadPrefabContents(dwelling);
                PrefabUtility.UnloadPrefabContents(village);
            }
        }

        internal static void Backup(string path)
        {
            if (!File.Exists(path)) return;
            string name = path.Replace('/', '_').Replace('\\', '_');
            string target = Path.Combine(BackupFolder, name);
            if (!File.Exists(target)) File.Copy(path, target);
            if (File.Exists(path + ".meta") && !File.Exists(target + ".meta")) File.Copy(path + ".meta", target + ".meta");
        }

        static void Replace(GameObject site, string hostName, GameObject source, List<string> notes)
        {
            var matches = site.GetComponentsInChildren<Transform>(true).Where(t => t.name == hostName).ToArray();
            if (matches.Length != 1) throw new InvalidDataException(site.name + " 缺少唯一外观节点：" + hostName);
            var host = matches[0];
            // Original renderers stay attached (including their source links) and provide a stable envelope on rerun.
            var original = host.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => !InsideDetail(r.transform, host)).ToArray();
            if (original.Length == 0) throw new InvalidDataException(hostName + " 缺少原模型包围。");
            Bounds envelope = LocalBounds(host, original);
            var previous = host.Find(Detail);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            var fresh = (GameObject)PrefabUtility.InstantiatePrefab(source, host);
            fresh.name = Detail;
            Bounds model = LocalBounds(fresh.transform, fresh.GetComponentsInChildren<MeshRenderer>(true));
            // Uniform fitting preserves recognizable objects and stays inside the existing exact module envelope.
            float scale = Mathf.Min(envelope.size.x / model.size.x, envelope.size.y / model.size.y, envelope.size.z / model.size.z) * .985f;
            fresh.transform.localScale = Vector3.one * scale;
            fresh.transform.localRotation = Quaternion.identity;
            fresh.transform.localPosition = new Vector3(envelope.center.x - model.center.x * scale,
                envelope.min.y - model.min.y * scale, envelope.center.z - model.center.z * scale);
            Bounds result = LocalBounds(host, fresh.GetComponentsInChildren<MeshRenderer>(true));
            const float epsilon = .002f;
            if (result.min.x < envelope.min.x - epsilon || result.min.y < envelope.min.y - epsilon || result.min.z < envelope.min.z - epsilon ||
                result.max.x > envelope.max.x + epsilon || result.max.y > envelope.max.y + epsilon || result.max.z > envelope.max.z + epsilon)
                throw new InvalidDataException(hostName + " 的新外观超出旧模块包围。");
            foreach (var renderer in original)
            {
                renderer.enabled = false;
                if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            notes.Add(site.name + "/" + hostName + " -> " + AssetDatabase.GetAssetPath(source) + "; original " + envelope + "; new " + result);
        }

        static bool InsideDetail(Transform child, Transform host)
        {
            for (var t = child; t && t != host; t = t.parent) if (t.name == Detail) return true;
            return false;
        }

        static Bounds LocalBounds(Transform root, IEnumerable<MeshRenderer> renderers)
        {
            bool hasPoint = false;
            var result = new Bounds();
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) throw new InvalidDataException(renderer.name + " 缺少可保存网格。");
                var b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = root.InverseTransformPoint(renderer.transform.TransformPoint(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
                    if (hasPoint) result.Encapsulate(p); else { result = new Bounds(p, Vector3.zero); hasPoint = true; }
                }
            }
            if (!hasPoint || result.size.x <= 0 || result.size.y <= 0 || result.size.z <= 0) throw new InvalidDataException("无有效模型包围。");
            return result;
        }
    }

    /// <summary>Editable low-poly source models with no dependence on world generation.</summary>
    internal sealed class SmallSettlementModelBuilder
    {
        readonly string folder;
        readonly Material timber, cut, snow, iron, hide, canvas;
        readonly Mesh log, pelt;
        Transform root;
        int serial;
        public SmallSettlementModelBuilder(string folder)
        {
            this.folder = folder;
            timber = Material("风化杉木", "旧木板", new Color(.27f, .21f, .15f));
            cut = Material("新锯木切面", "旧木板", new Color(.65f, .47f, .28f));
            snow = Material("薄覆雪", "覆雪", new Color(.85f, .9f, .91f));
            iron = Material("旧铁工具", "炉铁", new Color(.18f, .22f, .23f));
            hide = Material("棕色皮革", "旧木板", new Color(.47f, .28f, .15f));
            canvas = Material("灰麻防雪布", "旧木板", new Color(.44f, .48f, .45f));
            log = MeshAsset("八角原木", MakeLog);
            pelt = MeshAsset("展开皮革", MakePelt);
        }
        Material Material(string name, string template, Color color)
        {
            string path = folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterSmallSettlements/Modules/" + template + ".mat");
            if (!source) throw new FileNotFoundException("缺少小聚落材质：" + template);
            material = new Material(source) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        Mesh MeshAsset(string name, Func<Mesh> create)
        {
            string path = folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            mesh = create(); mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        public GameObject Save(string name, Action build)
        {
            string path = folder + name + ".prefab";
            WinterSmallSettlementIdentity.Backup(path);
            var go = new GameObject(name); root = go.transform; serial = 0;
            try
            {
                build();
                var asset = PrefabUtility.SaveAsPrefabAsset(go, path);
                if (!asset) throw new IOException("外观源模型保存失败：" + path);
                return asset;
            }
            finally { Object.DestroyImmediate(go); }
        }
        GameObject Box(string name, Vector3 at, Vector3 size, Material material, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name + " " + (++serial).ToString("D3"); Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false); go.transform.localPosition = at; go.transform.localScale = size;
            go.transform.localRotation = rotation ?? Quaternion.identity; go.GetComponent<Renderer>().sharedMaterial = material; return go;
        }
        void Beam(string name, Vector3 a, Vector3 b, float width, Material material)
        { Box(name, (a + b) * .5f, new Vector3(width, (b - a).magnitude, width), material, Quaternion.FromToRotation(Vector3.up, b - a)); }
        void Log(Vector3 at, float diameter, float length, Quaternion? rotation = null)
        {
            var go = new GameObject("原木与明亮切面 " + (++serial).ToString("D3")); go.transform.SetParent(root, false);
            go.transform.localPosition = at; go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = new Vector3(diameter, diameter, length);
            go.AddComponent<MeshFilter>().sharedMesh = log; go.AddComponent<MeshRenderer>().sharedMaterials = new[] { timber, cut };
        }
        void Roof(Vector3 center, float width, float depth)
        {
            var rotation = Quaternion.Euler(-6, 0, 0);
            Box("单坡木顶", center, new Vector3(width, .09f, depth), timber, rotation);
            Box("不齐薄雪", center + new Vector3(-.03f, .065f, .01f), new Vector3(width * .96f, .055f, depth * .96f), snow, rotation);
        }
        void SawBench(Vector3 at, float scale)
        {
            Vector3 P(float x, float y, float z) => at + new Vector3(x, y, z) * scale;
            for (int side = -1; side <= 1; side += 2)
            {
                Beam("锯马交叉脚", P(side * .53f, .04f, -.32f), P(side * .53f, .73f, .23f), .09f * scale, timber);
                Beam("锯马交叉脚", P(side * .53f, .04f, .32f), P(side * .53f, .73f, -.23f), .09f * scale, timber);
            }
            Box("锯木台横梁", P(0, .51f, 0), new Vector3(1.4f, .12f, .15f) * scale, timber);
            Log(P(0, .78f, 0), .29f * scale, 1.7f * scale, Quaternion.Euler(0, 90, 0));
            Box("横截长锯", P(.12f, .82f, -.18f), new Vector3(.07f, .13f, .91f) * scale, iron, Quaternion.Euler(0, -12, -5));
            foreach (int side in new[] { -1, 1 }) Box("锯柄", P(.12f, .82f, side * .48f - .18f), new Vector3(.28f, .07f, .07f) * scale, cut);
        }
        void Sled(Vector3 at, float scale, bool logs)
        {
            Vector3 P(float x, float y, float z) => at + new Vector3(x, y, z) * scale;
            foreach (int s in new[] { -1, 1 })
            {
                Box("木雪橇滑条", P(s * .31f, .09f, .04f), new Vector3(.085f, .10f, 1.29f) * scale, timber);
                Beam("上翘雪橇头", P(s * .31f, .09f, -.60f), P(s * .31f, .27f, -.77f), .08f * scale, timber);
                Box("滑条铁底", P(s * .31f, .03f, .06f), new Vector3(.09f, .025f, 1.23f) * scale, iron);
            }
            for (int i = 0; i < 5; i++) Box("雪橇横板", P(0, .23f, -.43f + i * .22f), new Vector3(.76f, .09f, .17f) * scale, cut);
            if (logs)
            {
                for (int i = 0; i < 3; i++) Log(P(-.24f + i * .24f, .41f, .02f), .23f * scale, 1.08f * scale);
                Log(P(-.11f, .61f, .05f), .23f * scale, 1.07f * scale);
                foreach (float z in new[] { -.32f, .36f }) Box("捆木麻绳", P(0, .72f, z), new Vector3(.50f, .025f, .045f) * scale, canvas);
            }
            else
            {
                Box("猎具布包", P(0, .42f, .18f), new Vector3(.53f, .31f, .56f) * scale, canvas);
                Box("布包束带", P(0, .58f, .18f), new Vector3(.065f, .025f, .57f) * scale, hide);
            }
        }
        public void LumberStore()
        {
            Box("仓底木台", new Vector3(0, .09f, 0), new Vector3(4.5f, .18f, 3.5f), timber);
            // Two thirds of the front remain open; the enclosed left bay keeps household storage.
            for (int i = 0; i < 14; i++) Box("仓后竖板", new Vector3(-2.08f + i * .32f, 1.3f, 1.59f), new Vector3(.28f, 2.35f, .10f), timber);
            foreach (float x in new[] { -2.12f, -.72f, 2.12f }) foreach (float z in new[] { -1.5f, 1.5f })
                Box("开敞仓立柱", new Vector3(x, 1.43f, z), new Vector3(.17f, 2.6f, .17f), timber);
            Box("左储物隔间", new Vector3(-1.42f, 1.16f, .42f), new Vector3(1.25f, 2.10f, 2.1f), canvas);
            for (int i = 0; i < 6; i++) Box("储物门板", new Vector3(-1.95f + i * .21f, 1.16f, -.66f), new Vector3(.18f, 2.02f, .06f), timber);
            Beam("仓门斜撑", new Vector3(-1.96f, .24f, -.72f), new Vector3(-.91f, 1.99f, -.72f), .10f, cut);
            Roof(new Vector3(0, 2.77f, 0), 4.75f, 3.76f);
            Box("开口前梁", new Vector3(.70f, 2.48f, -1.5f), new Vector3(2.85f, .19f, .18f), cut);
            for (int row = 0; row < 3; row++) for (int i = 0; i < 4 - row; i++)
                Log(new Vector3(.1f + i * .40f + row * .18f, .41f + row * .34f, .72f), .37f, 1.65f);
            SawBench(new Vector3(.6f, .18f, -1.02f), 1.08f);
            for (int i = 0; i < 5; i++) Box("待运长板", new Vector3(1.82f, .31f + i * .13f, .06f), new Vector3(.43f, .095f, 2.45f), cut);
            // A crossed log-and-saw silhouette reads at the overview scale without sign text.
            Box("木工招牌", new Vector3(.65f, 2.13f, -1.58f), new Vector3(.87f, .35f, .08f), timber);
            Beam("招牌锯形", new Vector3(.31f, 2.01f, -1.64f), new Vector3(.98f, 2.23f, -1.64f), .085f, cut);
        }
        public void LumberRack()
        {
            foreach (float x in new[] { -.96f, .96f }) foreach (float z in new[] { -.59f, .59f })
                Box("木料架立柱", new Vector3(x, .84f, z), new Vector3(.10f, 1.68f, .10f), timber);
            foreach (float y in new[] { .2f, .83f, 1.43f })
            {
                foreach (float x in new[] { -.94f, .94f }) Box("托臂", new Vector3(x, y, 0), new Vector3(.13f, .11f, 1.36f), timber);
                for (int i = 0; i < 4; i++) Box("成束锯板", new Vector3(0, y + .11f + i * .075f, .08f), new Vector3(2.14f - i * .07f, .055f, .78f), cut);
            }
            Roof(new Vector3(0, 1.88f, 0), 2.32f, 1.63f);
        }
        public void SawYard()
        {
            SawBench(new Vector3(0, 0, -.17f), 1.16f);
            for (int i = 0; i < 3; i++) Log(new Vector3(-.65f + i * .48f, .23f, .57f), .39f, .39f);
            Log(new Vector3(.83f, .23f, -.56f), .42f, .40f, Quaternion.Euler(90, 0, 0));
            Beam("立放斧柄", new Vector3(.79f, .43f, -.56f), new Vector3(.59f, 1.20f, -.53f), .055f, timber);
            Box("斧刃", new Vector3(.66f, .49f, -.56f), new Vector3(.28f, .15f, .045f), iron);
        }
        public void LogSled()
        {
            Sled(new Vector3(-.30f, 0, 0), 1.05f, true);
            for (int i = 0; i < 3; i++) Box("竖靠木板", new Vector3(.61f + i * .15f, .91f, .44f), new Vector3(.13f, 1.65f, .09f), cut, Quaternion.Euler(13, 0, -7));
            Beam("木料架横撑", new Vector3(.48f, .71f, .62f), new Vector3(1.02f, .71f, .62f), .10f, timber);
            Box("木料架后脚", new Vector3(.76f, .38f, .64f), new Vector3(.10f, .76f, .10f), timber);
        }
        public void HunterShelter()
        {
            foreach (float x in new[] { -1.02f, -.10f }) foreach (float z in new[] { -.55f, .59f })
                Box("生活棚柱", new Vector3(x, .91f, z), new Vector3(.09f, 1.82f, .09f), timber);
            Roof(new Vector3(-.56f, 1.87f, .02f), 1.18f, 1.54f);
            for (int i = 0; i < 5; i++) Box("挡风背板", new Vector3(-.98f + i * .21f, .91f, .62f), new Vector3(.18f, 1.63f, .065f), timber);
            Box("猎具矮柜", new Vector3(-.58f, .32f, .37f), new Vector3(.77f, .55f, .36f), timber);
            Sled(new Vector3(-.61f, .01f, -.17f), .66f, false);
            foreach (float x in new[] { .18f, 1.02f }) Box("绷皮架柱", new Vector3(x, .94f, .26f), new Vector3(.07f, 1.88f, .07f), timber);
            Box("绷皮架横梁", new Vector3(.60f, 1.79f, .26f), new Vector3(1.0f, .07f, .07f), cut);
            Box("绷皮架底梁", new Vector3(.60f, .49f, .26f), new Vector3(1.0f, .06f, .07f), timber);
            var skin = new GameObject("展开的猎物皮革"); skin.transform.SetParent(root, false);
            skin.transform.localPosition = new Vector3(.60f, 1.16f, .21f); skin.transform.localScale = new Vector3(.65f, 1.05f, 1);
            skin.AddComponent<MeshFilter>().sharedMesh = pelt; skin.AddComponent<MeshRenderer>().sharedMaterial = hide;
            foreach (float x in new[] { .38f, .82f }) Beam("晾皮系绳", new Vector3(x, 1.79f, .26f), new Vector3(x, 1.57f, .21f), .018f, canvas);
            Beam("长柄猎具", new Vector3(.12f, .04f, -.45f), new Vector3(.30f, 1.40f, -.31f), .045f, timber);
            Box("猎具铁头", new Vector3(.29f, 1.32f, -.32f), new Vector3(.18f, .17f, .035f), iron);
            Log(new Vector3(.77f, .18f, -.49f), .32f, .30f, Quaternion.Euler(90, 0, 0));
            Box("小块残雪", new Vector3(.72f, .025f, .67f), new Vector3(.63f, .05f, .20f), snow);
        }
        static Mesh MakeLog()
        {
            var vertices = new List<Vector3>(); var bark = new List<int>(); var ends = new List<int>();
            void Tri(List<int> list, Vector3 a, Vector3 b, Vector3 c)
            { int n = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); list.Add(n); list.Add(n + 1); list.Add(n + 2); }
            var front = new Vector3(0, 0, -.5f); var back = -front;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, b = (i + 1) * Mathf.PI / 4;
                var p = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0);
                var q = new Vector3(Mathf.Cos(b) * .5f, Mathf.Sin(b) * .5f, 0);
                Tri(bark, p + front, q + back, p + back); Tri(bark, p + front, q + front, q + back);
                Tri(ends, front, q + front, p + front); Tri(ends, back, p + back, q + back);
            }
            var mesh = new Mesh { subMeshCount = 2 }; mesh.SetVertices(vertices);
            mesh.SetTriangles(bark, 0); mesh.SetTriangles(ends, 1); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        static Mesh MakePelt()
        {
            var outline = new[] { new Vector2(-.18f,.5f), new Vector2(.18f,.5f), new Vector2(.30f,.35f), new Vector2(.48f,.43f),
                new Vector2(.50f,.20f), new Vector2(.32f,.11f), new Vector2(.33f,-.23f), new Vector2(.46f,-.43f),
                new Vector2(.28f,-.5f), new Vector2(.11f,-.35f), new Vector2(-.11f,-.35f), new Vector2(-.28f,-.5f),
                new Vector2(-.46f,-.43f), new Vector2(-.33f,-.23f), new Vector2(-.32f,.11f), new Vector2(-.50f,.20f),
                new Vector2(-.48f,.43f), new Vector2(-.30f,.35f) };
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            // Both sides are actual faces; works with the existing one-sided opaque project material.
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 a = new Vector3(outline[i].x, outline[i].y, .008f * Mathf.Sin(i * 2));
                Vector3 b = new Vector3(outline[(i + 1) % outline.Length].x, outline[(i + 1) % outline.Length].y, .008f * Mathf.Sin((i + 1) * 2));
                int n = vertices.Count; vertices.Add(Vector3.zero); vertices.Add(a); vertices.Add(b); vertices.Add(Vector3.zero); vertices.Add(b); vertices.Add(a);
                for (int j = 0; j < 6; j++) triangles.Add(n + j);
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
