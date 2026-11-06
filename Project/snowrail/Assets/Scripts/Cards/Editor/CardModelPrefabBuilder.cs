// =============================================================================
//  CardModelPrefabBuilder.cs —— 从 Assets/卡牌原型/ 一键生成 3D 卡 Prefab（Editor only）
//  归属：Cards/Editor
//  设计文档：Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md（阶段 1 + 2）
//
//  ★ 为什么需要这个工具
//    FBX 的内嵌材质 ShadingModel = Phong ⇒ Unity 会给它套 Standard ⇒ 在 URP 项目里**必粉紫**。
//    手动一张张重建材质 + 摆正 + 存 Prefab 要重复 8 次，所以写成一次跑完。
//
//  ★ 生成什么
//    Assets/Cards/Materials/CardEdge.mat      ← 8 张卡共用的卡边材质（美术只定一个色）
//    Assets/Cards/Materials/<Name>_face.mat   ← URP/Unlit + face 贴图
//    Assets/Cards/Materials/<Name>_back.mat   ← URP/Unlit + back 贴图
//    Assets/Prefabs/Cards/Card_<id>.prefab    ← 结构见下
//
//    Card_<id>                根（单位变换，代码只动这一层的位置/缩放/Z）
//    └── Model                ★ localEulerAngles = (-90, 0, 180)
//        └── <FbxName>        FBX 实例（自带 scale = 100 ⇒ 实际卡高 ≈ 0.09）
//
//  ★ 为什么要转 (-90, 0, 180)
//    模型正面朝 -Y、上方朝 +Z（美术给定）。三条边记作 a > b > c（长 > 宽 > 厚）。
//    摆正后必须满足：a 沿 +Y、ab 面（正面）朝 -Z、c（厚）沿 +Z。这个欧拉角正好满足：
//      正面 (0,-1,0) → (0,0,-1)   上方/a 边 (0,0,1) → (0,1,0)   厚度 c: Y → Z
//    旋转加在 Model 这一层，FBX 自己的 scale=100 不受影响。
//    生成后 DescribePrefab() 会断言 a>b>c 与“正面在 -Z 侧”，不对就在 Console 里报警。
//
//  ★ 幂等
//    已存在的 .mat / .prefab 会被**覆盖重建**（因为源头是 FBX，手改 Prefab 会被冲掉）。
//    想在 Prefab 上微调 pivot 的话，改完就别再跑这个菜单。
// =============================================================================
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Snowrail.Core;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Cards.EditorTools
{
    public static class CardModelPrefabBuilder
    {
        private const string SourceRoot = "Assets/卡牌原型";
        private const string PrefabFolder = "Assets/Prefabs/Cards";
        private const string MaterialFolder = "Assets/Cards/Materials";
        private const string EdgeMaterialPath = MaterialFolder + "/CardEdge.mat";
        private const string CardDataFolder = "Assets/Data/Cards";

        /// <summary>占位卡要放在 Resources 下，运行时才沿 `Resources.Load("Cards/Card_Placeholder")` 拿到。</summary>
        private const string PlaceholderFolder = "Assets/Resources/Cards";

        /// <summary>URP 的 Unlit；找不到就退 URP/Lit（会受光照影响，所以只当兜底）。</summary>
        private static Shader UnlitShader =>
            Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");

        [MenuItem("Tools/Snowrail/卡牌 3D：① 生成 8 张原型的 Prefab", false, 60)]
        public static void BuildAll()
        {
            var shader = UnlitShader;
            if (shader == null)
            {
                Debug.LogError("[CardModel] 找不到 URP shader（Universal Render Pipeline/Unlit）。" +
                               "确认项目装了 URP 包。");
                return;
            }

            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);

            var edgeMat = EnsureEdgeMaterial(shader);
            EnsurePlaceholder(shader);
            var report = new List<string>();

            foreach (var dir in Directory.GetDirectories(SourceRoot))
            {
                var dirName = Path.GetFileName(dir);
                var fbxPath = SingleFile(dir, "*.fbx");
                if (fbxPath == null)
                {
                    report.Add($"跳过 {dirName}：没有 .fbx");
                    continue;
                }

                var cardId = ReadCardId(dir) ?? dirName;
                var prefab = BuildOne(fbxPath, cardId, shader, edgeMat);
                report.Add(prefab != null
                    ? $"✅ {cardId} → {prefab}（{DescribePrefab(prefab)}）"
                    : $"❌ {cardId}：生成失败（看上面的报错）");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (var line in report) Debug.Log("[CardModel] " + line);
            LinkCardData();
            Debug.Log("[CardModel] 完成。下一步：把结果里 ❌ 的补上；再跑「② 报告 CardData 缺失的模型」。");
        }

        [MenuItem("Tools/Snowrail/卡牌 3D：② 报告 CardData 缺失的模型", false, 61)]
        public static void ReportMissing()
        {
            LinkCardData();
        }

        // ------------------------------------------------------------------ Prefab

        private static string BuildOne(string fbxPath, string cardId, Shader shader, Material edgeMat)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null)
            {
                Debug.LogError($"[CardModel] 读不到 FBX：{fbxPath}");
                return null;
            }

            var dir = Path.GetDirectoryName(fbxPath)?.Replace('\\', '/');
            var faceTex = LoadTexture(dir, "*_face_mat.png");
            var backTex = LoadTexture(dir, "*_back_mat.png");

            var root = new GameObject("Card_" + cardId);
            try
            {
                var model = new GameObject("Model");
                model.transform.SetParent(root.transform, false);
                model.transform.localEulerAngles = new Vector3(-90f, 0f, 180f);

                // false = 保留 FBX 自带的 localScale(≈100)，只换父节点
                var instance = Object.Instantiate(fbx);
                instance.name = Path.GetFileNameWithoutExtension(fbxPath);
                instance.transform.SetParent(model.transform, false);

                ReplaceMaterials(instance, dir, shader, edgeMat, faceTex, backTex);

                var prefabPath = $"{PrefabFolder}/Card_{cardId}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return prefabPath;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>把 FBX 内嵌的 face/back/edge 材质换成能用的 URP 材质。</summary>
        private static void ReplaceMaterials(GameObject instance, string dir, Shader shader,
                                             Material edgeMat, Texture2D faceTex, Texture2D backTex)
        {
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;

                    var name = src.name;
                    if (name.EndsWith("_edge_mat"))
                        mats[i] = edgeMat;
                    else if (name.EndsWith("_face_mat"))
                        mats[i] = EnsureMaterial(Path.GetFileNameWithoutExtension(name) + ".mat", shader, faceTex);
                    else if (name.EndsWith("_back_mat"))
                        mats[i] = EnsureMaterial(Path.GetFileNameWithoutExtension(name) + ".mat", shader, backTex);
                }
                renderer.sharedMaterials = mats;
            }
        }

        /// <summary>材质存在就复用（保留手调的颜色），不存在才建。</summary>
        private static Material EnsureMaterial(string fileName, Shader shader, Texture2D tex)
        {
            var path = $"{MaterialFolder}/{fileName}";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (tex != null && existing.GetTexture("_BaseMap") != tex)
                {
                    existing.SetTexture("_BaseMap", tex);
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            var mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(fileName) };
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;          // 兼容非 URP shader 的兜底
            }
            mat.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>8 张卡共用的卡边色。没有 edge 贴图，所以就是一个纯色。</summary>
        private static Material EnsureEdgeMaterial(Shader shader)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(EdgeMaterialPath);
            if (existing != null) return existing;

            var mat = new Material(shader) { name = "CardEdge" };
            // 冷灰蓝：和雪原世界的整体色调一致；美术要换就改这里。
            mat.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.22f, 1f));
            AssetDatabase.CreateAsset(mat, EdgeMaterialPath);
            return mat;
        }

        /// <summary>
        /// 占位卡：还没出模型的卡（现有 18 张里绝大多数）都显示它 —— 不能什么都不画，否则牌会“消失”。
        /// </summary>
        /// <remarks>
        /// 用 Quad 而不是 FBX：Quad 默认正面朝 -Z、上朝 +Y，正好等于我们想要的摆正结果，不需要再转。
        /// 尺寸取和真卡一样的 0.0643 × 0.09，这样按 bounds 算出来的缩放与真卡一致。
        /// </remarks>
        private static void EnsurePlaceholder(Shader shader)
        {
            EnsureFolder(PlaceholderFolder);

            var prefabPath = PlaceholderFolder + "/Card_Placeholder.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;

            const string matPath = MaterialFolder + "/CardPlaceholder.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "CardPlaceholder" };
                mat.SetColor("_BaseColor", new Color(0.32f, 0.35f, 0.4f, 1f));
                mat.SetFloat("_Cull", 0f);          // 双面：转过来也看得见
                AssetDatabase.CreateAsset(mat, matPath);
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Card_Placeholder";
            Object.DestroyImmediate(go.GetComponent<Collider>());   // 命中判定在 UI 代理层
            go.transform.localScale = new Vector3(0.0643f, 0.09f, 1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            Debug.Log($"[CardModel] 已生成占位卡：{prefabPath}");
        }

        // ------------------------------------------------------------------ CardData

        /// <summary>把 Id 完全匹配的 CardData 自动指向新生成的 Prefab，并报告对不上的。</summary>
        private static void LinkCardData()
        {
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith("Card_"))
                    prefabs[name.Substring(5)] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            var missing = new List<string>();
            var linked = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:CardData", new[] { CardDataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (data == null) continue;

                if (prefabs.TryGetValue(data.Id, out var prefab))
                {
                    if (data.ModelPrefab != prefab)
                    {
                        data.ModelPrefab = prefab;
                        EditorUtility.SetDirty(data);
                    }
                    linked++;
                }
                else
                {
                    missing.Add($"{data.Id}（{Path.GetFileNameWithoutExtension(path)}）");
                }
            }

            AssetDatabase.SaveAssets();

            Debug.Log($"[CardModel] CardData 已挂上模型：{linked} 张。");
            if (missing.Count > 0)
            {
                Debug.Log($"[CardModel] 仍然没有模型的 CardData（{missing.Count} 张）——" +
                          "这些卡会走占位卡：\n  " + string.Join("\n  ", missing));
            }
        }

        // ------------------------------------------------------------------ 工具

        private static string SingleFile(string dir, string pattern)
        {
            var files = Directory.GetFiles(dir, pattern);
            return files.Length > 0 ? files[0].Replace('\\', '/') : null;
        }

        private static Texture2D LoadTexture(string dir, string pattern)
        {
            var path = SingleFile(dir, pattern);
            return path == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>卡 id 在 card.&lt;kind&gt;-&lt;id&gt;.json 里。用正则而不是 JsonUtility：</summary>
        /// <remarks>这些 json 是外部工具生成、含中文和 BOM，JsonUtility 不认。</remarks>
        private static string ReadCardId(string dir)
        {
            var jsonPath = Directory.GetFiles(dir, "card.*.json");
            if (jsonPath.Length == 0) return null;

            var text = File.ReadAllText(jsonPath[0]);
            var m = Regex.Match(text, "\"id\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>
        /// 量一下生成结果，并断言“a 沿 +Y、ab 面朝 -Z”（文档三·八的成品姿态约定）。
        /// </summary>
        private static string DescribePrefab(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return "读不到";

            var instance = Object.Instantiate(prefab);
            try
            {
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return "没有 Renderer";

                var bounds = renderers[0].bounds;
                var faceZ = float.NaN;
                var backZ = float.NaN;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (i > 0) bounds.Encapsulate(r.bounds);

                    var mat = r.sharedMaterial;
                    if (mat == null) continue;
                    if (mat.name.EndsWith("_face_mat")) faceZ = r.bounds.center.z;
                    else if (mat.name.EndsWith("_back_mat")) backZ = r.bounds.center.z;
                }

                var size = bounds.size;
                var order = size.y > size.x && size.x > size.z
                    ? "a>b>c ✓"
                    : $"⚠ 尺寸顺序不对（x={size.x:0.####} y={size.y:0.####} z={size.z:0.####}，应 a(y)>b(x)>c(z)）";

                var facing = float.IsNaN(faceZ) || float.IsNaN(backZ)
                    ? "正面未识别"
                    : (faceZ < backZ ? "正面朝 -Z ✓" : "⚠ 正面朝 +Z，旋转反了");

                return $"{size.y:0.####} 高，{order}，{facing}";
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
