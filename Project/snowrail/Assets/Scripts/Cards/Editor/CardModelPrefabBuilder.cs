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
        private const string SourceRoot = "Assets/Cards/Models";
        private const string PrefabFolder = "Assets/Prefabs/Cards";
        private const string MaterialFolder = "Assets/Cards/Materials";
        private const string EdgeMaterialPath = MaterialFolder + "/CardEdge.mat";
        private const string CardDataFolder = "Assets/Data/Cards";
        private const string CatalogMenu = "Snowrail/重建卡牌索引";

        /// <summary>占位卡要放在 Resources 下，运行时才沿 `Resources.Load("Cards/Card_Placeholder")` 拿到。</summary>
        private const string PlaceholderFolder = "Assets/Resources/Cards";

        /// <summary>URP 的 Unlit；找不到就退 URP/Lit（会受光照影响，所以只当兜底）。</summary>
        private static Shader UnlitShader =>
            Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");

        [MenuItem("Tools/Snowrail/卡牌/重建 3D 卡资源（Prefab + CardData）", false, 60)]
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
            EnsureFolder(CardDataFolder);

            var edgeMat = EnsureEdgeMaterial(shader);
            EnsurePlaceholder(shader);

            var report = new List<string>();
            var made = 0;

            foreach (var file in Directory.GetFiles(SourceRoot, "*.fbx"))
            {
                var fbxPath = file.Replace('\\', '/');
                var cardId = Path.GetFileNameWithoutExtension(file);   // 文件名就是卡 id

                var prefabPath = BuildOne(fbxPath, cardId, shader, edgeMat);
                if (prefabPath == null)
                {
                    report.Add($"❌ {cardId}：Prefab 生成失败（看上面的报错）");
                    continue;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                LinkOrCreateCardData(cardId, prefab);
                made++;

                report.Add($"✅ {cardId} → {prefabPath}（{DescribePrefab(prefabPath)}），Kind={KindFromPrefix(cardId)}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (var line in report) Debug.Log("[CardModel] " + line);
            Debug.Log($"[CardModel] 完成：{made} 张卡（Prefab + CardData 都已就位）。");

            if (!EditorApplication.ExecuteMenuItem(CatalogMenu))
                Debug.LogWarning($"[CardModel] 自动执行「{CatalogMenu}」失败，请手动点一次。");
            else
                Debug.Log($"[CardModel] 已执行「{CatalogMenu}」，运行时可以按 id 找到这些卡了。");
        }

        /// <summary>id 前缀 → CardKind（规则写在 <see cref="CardKind"/> 的注释里）。</summary>
        public static CardKind KindFromPrefix(string id)
        {
            if (string.IsNullOrEmpty(id)) return CardKind.Item;
            if (id.StartsWith("EVT-")) return CardKind.Event;
            if (id.StartsWith("ITM-")) return CardKind.Item;
            if (id.StartsWith("ACT-")) return CardKind.Action;
            if (id.StartsWith("CMB-")) return CardKind.Combat;
            if (id.StartsWith("EQP-")) return CardKind.Equipment;
            if (id.StartsWith("CHR-")) return CardKind.Character;
            if (id.StartsWith("LOC-")) return CardKind.Location;
            if (id.StartsWith("EFX-")) return CardKind.Effect;
            return CardKind.Item;
        }

        /// <summary>已有同名 CardData 就复用（保留策划改过的文案），没有才新建。</summary>
        private static void LinkOrCreateCardData(string cardId, GameObject prefab)
        {
            var assetPath = $"{CardDataFolder}/{cardId}.asset";
            var data = AssetDatabase.LoadAssetAtPath<CardData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<CardData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            data.Id = cardId;
            if (string.IsNullOrEmpty(data.DisplayName)) data.DisplayName = cardId;   // 文案定了再改
            data.Kind = KindFromPrefix(cardId);
            data.ModelPrefab = prefab;

            EditorUtility.SetDirty(data);
        }

        // ------------------------------------------------------------------ Prefab

        private static string BuildOne(string fbxPath, string cardId, Shader shader, Material edgeMat)
        {
            // ★ 必须在读 FBX 之前：内嵌贴图要先导成真实 png，材质的 _MainTex 才会有值
            EnsureTexturesExtracted(fbxPath);

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null)
            {
                Debug.LogError($"[CardModel] 读不到 FBX：{fbxPath}");
                return null;
            }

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

                ReplaceMaterials(instance, shader, edgeMat);

                var prefabPath = $"{PrefabFolder}/Card_{cardId}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return prefabPath;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 把 FBX 内嵌的 face/back/edge 材质换成能用的 URP 材质。
        /// ★ 贴图**直接从原材质上拿**（`_MainTex` / `_BaseMap`），不看文件名、不靠命名约定 ——
        ///   FBX 里的内嵌贴图叫什么名字都能拿得到。
        /// </summary>
        private static void ReplaceMaterials(GameObject instance, Shader shader, Material edgeMat)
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
                    {
                        mats[i] = edgeMat;
                        continue;
                    }

                    if (!name.EndsWith("_face_mat") && !name.EndsWith("_back_mat")) continue;

                    var tex = src.GetTexture("_MainTex") ?? src.GetTexture("_BaseMap") ?? src.mainTexture;
                    if (tex == null)
                        Debug.LogWarning($"[CardModel] 材质「{name}」上没有贴图（内嵌贴图是不是没导进来？）。");

                    mats[i] = EnsureMaterial(Path.GetFileNameWithoutExtension(name) + ".mat", shader, tex);
                }
                renderer.sharedMaterials = mats;
            }
        }

        /// <summary>材质存在就复用（保留手调的颜色），不存在才建；贴图每次都同步。</summary>
        private static Material EnsureMaterial(string fileName, Shader shader, Texture tex)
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
                // ★ 只写 `_BaseMap`。别顺手写 `mainTexture` —— 那等价于往遗留槽 `_MainTex` 也塞一份，
                //   URP 根本不看它，只会让 .mat 多出一行无意义差异（每次材质重建都来一遍）。
                mat.SetTexture("_BaseMap", tex);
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

        // ------------------------------------------------------------------ 工具

        /// <summary>
        /// 这些 FBX 的卡面/卡背贴图是**内嵌**在文件里的（`Content: 2`），Unity 在 InPrefab 模式下
        /// 不会自动给出一张能直接用的 Texture 资源 —— 结果就是 URP 材质只剩白底。
        /// 这里用 <see cref="ModelImporter.ExtractTextures(string)"/> 把内嵌贴图导成真实 png
        /// （生成 <c>&lt;FbxName&gt;.fbm/</c> 目录），之后再读材质的 _MainTex 就有图了。
        /// </summary>
        private static void EnsureTexturesExtracted(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            var dir = Path.GetDirectoryName(fbxPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

            // ★ 判断必须是“**这个** fbx 的贴图导出来了没”，不能看目录里有没有 png ——
            //   8 个 fbx 共用 Assets/Cards/Models，用目录判断会导致只有第一个被提取、其余全跳过。
            var fbxName = Path.GetFileNameWithoutExtension(fbxPath);
            foreach (var png in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(png).StartsWith(fbxName, System.StringComparison.OrdinalIgnoreCase))
                    return;
            }

            importer.ExtractTextures(dir);
            AssetDatabase.Refresh();

            var count = 0;
            foreach (var png in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
                if (Path.GetFileName(png).StartsWith(fbxName, System.StringComparison.OrdinalIgnoreCase)) count++;

            Debug.Log($"[CardModel] 从 {Path.GetFileName(fbxPath)} 提取内嵌贴图：{count} 张");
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
                string faceTex = "无";
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (i > 0) bounds.Encapsulate(r.bounds);

                    var mat = r.sharedMaterial;
                    if (mat == null) continue;
                    if (mat.name.EndsWith("_face_mat"))
                    {
                        faceZ = r.bounds.center.z;
                        var t = mat.GetTexture("_BaseMap");
                        faceTex = t != null ? t.name : "★无贴图";
                    }
                    else if (mat.name.EndsWith("_back_mat")) backZ = r.bounds.center.z;
                }

                var size = bounds.size;
                var order = size.y > size.x && size.x > size.z
                    ? "a>b>c ✓"
                    : $"⚠ 尺寸顺序不对（x={size.x:0.####} y={size.y:0.####} z={size.z:0.####}，应 a(y)>b(x)>c(z)）";

                var facing = float.IsNaN(faceZ) || float.IsNaN(backZ)
                    ? "正面未识别"
                    : (faceZ < backZ ? "正面朝 -Z ✓" : "⚠ 正面朝 +Z，旋转反了");

                return $"{size.y:0.####} 高，{order}，{facing}，贴图={faceTex}";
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
