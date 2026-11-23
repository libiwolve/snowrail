// =============================================================================
//  CardModelPrefabBuilder.cs —— 生成 3D 卡 Prefab（Editor only）
//  归属：Cards/Editor
//  设计文档：Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md §三·五
//
//  ★ 当前入口（2026-11 起）：BuildCommonModelCards()
//    Tools/Snowrail/卡牌/重建 3D 卡（通用模型 + 各自卡面）
//    一个 Assets/Cards/Models/CardModel.fbx + 每卡 Assets/Cards/Textures/Faces/<id>_face.png
//    → 每卡 Prefab Card_<id>.prefab + 正面材质 CardFront_<id>.mat；CardBack/CardEdge 共享。
//    常规内容一律走这个入口，不要再为每张卡出 FBX。
//
//  ★ BuildAll() 是旧的“一卡一 FBX”路径
//    从 Assets/卡牌原型/ 读每个 FBX，给单卡特例用；常规内容不要用。
//
//  ★ 生成什么（当前通用模型路径）
//    Assets/Cards/Materials/CardFront_<id>.mat  ← URP/Lit + 正面贴图 + 纸感法线
//    Assets/Cards/Materials/CardBack.mat       ← 所有卡共用
//    Assets/Cards/Materials/CardEdge.mat       ← 所有卡共用
//    Assets/Prefabs/Cards/Card_<id>.prefab     ← 同一卡模，只换正面材质
//
//    Card_<id>                根（单位变换，代码只动这一层的位置/缩放/Z）
//    └── Model                ★ localEulerAngles = (90, 0, 0)（当前 CardModel.fbx）
//        └── CardModel        共用卡模实例；builder 量 bounds 后归一化到高 0.09
//
//  ★ 为什么当前是 (90, 0, 0)
//    当前 CardModel.fbx 高度在 Z、厚度在 Y；绕 X +90° 把高度转到 Y、正面朝 -Z。
//    旧 RockPile.fbx 的 (-90, 0, 180) 只适用于旧“一卡一 FBX”路径，不要混用。
//    生成后 DescribePrefab() 会断言 a>b>c 与“正面在 -Z 侧”，不对就在 Console 里报警。
//
//  ★ 幂等
//    已存在的 .mat / .prefab 会被**覆盖重建**（源头是通用卡模 + face 贴图，手改 Prefab 会被冲掉）。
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

        [MenuItem("Tools/Snowrail/卡牌/旧：按 FBX 文件名生成（兼容）", false, 60)]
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

        // ------------------------------------------------------------------ 通用模型 + 各自卡面

        private const string CommonModelPath = "Assets/Cards/Models/CardModel.fbx";
        private const string CardTextureFolder = "Assets/Cards/Textures";
        private const string CardFaceFolder = CardTextureFolder + "/Faces";

        /// <summary>所有卡统一这个高度（世界单位），和旧卡一致 —— 渲染层不用改。</summary>
        private const float TargetCardHeight = 0.09f;

        /// <summary>
        /// ★ 换模型前跑「诊断：打印卡模几何」，用实测值定这个角。
        ///   2026-11 这版 CardModel.fbx 实测：包围盒 (0.06, 0.00, 0.09)，
        ///   高度在 **Z**、厚度在 **Y** ⇒ 绕 X 转 +90° 才能把高度转到 Y、正面朝 -Z。
        /// </summary>
        private static readonly Vector3 ModelEuler = new Vector3(90f, 0f, 0f);

        /// <summary>
        /// ★ 2026-11 美术改版：一个通用卡模 + 每张卡一张正面贴图。
        /// 生成 Materials/Card{Front_&lt;id&gt;,Back,Edge}.mat 与 Prefabs/Cards/Card_&lt;id&gt;.prefab，
        /// 并把 CardData.ModelPrefab 指过去 —— 运行时渲染链路一行都不用改。
        /// </summary>
        [MenuItem("Tools/Snowrail/卡牌/重建 3D 卡（通用模型 + 各自卡面）", false, 58)]
        public static void BuildCommonModelCards()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                Debug.LogError("[CardModel] 找不到 URP/Lit shader。");
                return;
            }

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CommonModelPath);
            if (fbx == null)
            {
                Debug.LogError($"[CardModel] 读不到 {CommonModelPath}。先把美术的 CardModel.fbx 放进 Assets/Cards/Models。");
                return;
            }

            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);
            EnsureNormalMap($"{CardTextureFolder}/PaperNormal.png");

            var paperNormal = LoadTexture($"{CardTextureFolder}/PaperNormal.png");
            var paperSmoothness = LoadTexture($"{CardTextureFolder}/PaperSmoothness.png");

            var backMat = EnsureCardMaterial($"{MaterialFolder}/CardBack.mat", lit,
                LoadTexture($"{CardTextureFolder}/CardBack.png"), null, null);
            var edgeMat = EnsureCardMaterial($"{MaterialFolder}/CardEdge.mat", lit,
                LoadTexture($"{CardTextureFolder}/CardEdge.png"), null, null);

            if (!Directory.Exists(CardFaceFolder))
            {
                Debug.LogError($"[CardModel] 没有 {CardFaceFolder}。");
                return;
            }

            int made = 0;
            foreach (var file in Directory.GetFiles(CardFaceFolder, "*_face.png"))
            {
                var facePath = file.Replace('\\', '/');
                var fileName = Path.GetFileNameWithoutExtension(facePath);

                // ★ 约定：<卡 id>_face.png，卡 id 自带三字码（EVT- / ITM- / ACT- …）
                //   例：EVT-discover-bush_face.png → CardData/EVT-discover-bush.asset
                var cardId = fileName.EndsWith("_face", System.StringComparison.OrdinalIgnoreCase)
                    ? fileName.Substring(0, fileName.Length - "_face".Length)
                    : fileName;

                if (AssetDatabase.LoadAssetAtPath<CardData>($"{CardDataFolder}/{cardId}.asset") == null)
                {
                    // 兜底：老命名（DiscoverBush）走模糊匹配；再找不到就跳过
                    var fuzzy = FindCardId(cardId);
                    if (fuzzy == null)
                    {
                        Debug.LogWarning($"[CardModel] 卡面 {Path.GetFileName(facePath)} 找不到对应 CardData " +
                                         $"（期望 {CardDataFolder}/{cardId}.asset，或名字能后缀匹配到某个卡）。跳过。");
                        continue;
                    }
                    cardId = fuzzy;
                }

                var frontMat = EnsureCardMaterial($"{MaterialFolder}/CardFront_{cardId}.mat", lit,
                    AssetDatabase.LoadAssetAtPath<Texture2D>(facePath), paperNormal, paperSmoothness);

                var prefabPath = $"{PrefabFolder}/Card_{cardId}.prefab";
                if (BuildOneFromCommon(fbx, cardId, prefabPath, frontMat, backMat, edgeMat) == null) continue;

                LinkCardData(cardId, AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
                made++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[CardModel] 已用通用模型重建 {made} 张卡（每张只差正面材质）。渲染链路没动。");
        }

        private static string BuildOneFromCommon(GameObject fbx, string cardId, string prefabPath,
                                                 Material front, Material back, Material edge)
        {
            var root = new GameObject("Card_" + cardId);
            try
            {
                var model = new GameObject("Model");
                model.transform.SetParent(root.transform, false);
                model.transform.localEulerAngles = ModelEuler;      // ★ 把高度从 Z 转到 Y

                // Unpack 成普通副本：嵌套 prefab 实例上的材质覆盖在保存时会被丢掉
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                instance.name = "CardModel";
                instance.transform.SetParent(model.transform, false);

                // ★ 必须删掉美术 blend 里带的相机和灯。
                //   CardModel_paper.blend 是带灯光和相机做渲染预览的，FBX 会一起导出来；
                //   每 spawn 一张卡就多复制一个相机 + 三盏灯 ——
                //   那个相机 depth=0 且没有 targetTexture，会直接渲染到屏幕，和主相机抢画面，
                //   表现为「画面抖一下、然后满屏一张巨卡、地图不见了」。
                StripCamerasAndLights(instance);

                // 归一化到统一高度（乘上去，保留 FBX 自带的 scale 100）
                var bounds = MeasureRendererBounds(instance);
                float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                instance.transform.localPosition = -bounds.center;
                if (longest > 0.0001f)
                    instance.transform.localScale *= TargetCardHeight / longest;

                // ★ 按材质名对槽位，不能按索引：实测顺序是 [CardEdge, CardFront, CardBack]
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = renderer.sharedMaterials;
                    int replaced = 0;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string name = mats[i] != null ? mats[i].name : "";
                        if (name.EndsWith("CardFront", System.StringComparison.OrdinalIgnoreCase))
                        {
                            mats[i] = front; replaced++;
                        }
                        else if (name.EndsWith("CardBack", System.StringComparison.OrdinalIgnoreCase))
                        {
                            mats[i] = back; replaced++;
                        }
                        else if (name.EndsWith("CardEdge", System.StringComparison.OrdinalIgnoreCase))
                        {
                            mats[i] = edge; replaced++;
                        }
                    }
                    if (replaced == 0)
                        Debug.LogWarning($"[CardModel] {renderer.name} 的材质槽 [CardFront/CardBack/CardEdge] 一个都没匹配上，" +
                                         "确认 FBX 内嵌材质名。", renderer);
                    renderer.sharedMaterials = mats;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return prefabPath;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 删掉模型里夹带的相机和灯（美术 blend 里做渲染预览用的）。
        /// 不删的话每张卡都会带一个会渲染到屏幕的相机 —— 那是"画面抖 + 满屏巨卡"的源头。
        /// </summary>
        private static void StripCamerasAndLights(GameObject instance)
        {
            int removed = 0;

            foreach (var cam in instance.GetComponentsInChildren<Camera>(true))
            {
                Object.DestroyImmediate(cam.gameObject);
                removed++;
            }

            foreach (var light in instance.GetComponentsInChildren<Light>(true))
            {
                Object.DestroyImmediate(light.gameObject);
                removed++;
            }

            if (removed > 0)
                Debug.Log($"[CardModel] 从模型里删掉了 {removed} 个相机/灯光节点（美术做预览用的，不该进卡牌）。");
        }

        /// <summary>按「去掉非字母数字 + 小写 + 后缀匹配」把 `DiscoverBush` 对到 `EVT-discover-bush`。</summary>
        private static string FindCardId(string faceKey)
        {
            var key = NormalizeId(faceKey);
            if (string.IsNullOrEmpty(key)) return null;

            foreach (var guid in AssetDatabase.FindAssets("t:CardData", new[] { CardDataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var id = Path.GetFileNameWithoutExtension(path);
                if (NormalizeId(id).EndsWith(key)) return id;
            }
            return null;
        }

        private static string NormalizeId(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";

            var chars = new List<char>(value.Length);
            foreach (var c in value)
                if (char.IsLetterOrDigit(c)) chars.Add(char.ToLowerInvariant(c));
            return new string(chars.ToArray());
        }

        private static void LinkCardData(string cardId, GameObject prefab)
        {
            var path = $"{CardDataFolder}/{cardId}.asset";
            var data = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (data == null)
            {
                Debug.LogWarning($"[CardModel] 找不到 CardData：{path}");
                return;
            }

            data.ModelPrefab = prefab;
            EditorUtility.SetDirty(data);
        }

        private static Bounds MeasureRendererBounds(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one * TargetCardHeight);

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        /// <summary>正面带纸感（法线 + 哑光），卡背/侧边只是纯贴图。</summary>
        private static Material EnsureCardMaterial(string path, Shader shader, Texture2D baseMap,
                                                   Texture2D normalMap, Texture2D smoothnessMap)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            // ★ 只写 _BaseMap：别顺手写 mainTexture，那会往遗留槽 _MainTex 再塞一份。
            if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);

            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (smoothnessMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", smoothnessMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_SmoothnessTextureChannel", 0f);   // Metallic Alpha
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>法线贴图必须改成 NormalMap 类型，否则纸纤维凹凸不生效。</summary>
        private static void EnsureNormalMap(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.textureType == TextureImporterType.NormalMap) return;

            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        private static Texture2D LoadTexture(string path)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) Debug.LogWarning($"[CardModel] 找不到贴图 {path}（先让 Unity 导入一次）。");
            return tex;
        }

        // ------------------------------------------------------------------ 诊断（只读，不改任何资产）

        /// <summary>
        /// ★ 只读诊断：把 CardModel.fbx 导入后的真实尺寸和每层旋转打出来。
        /// 换模型前先跑一次，用数据定旋转，不要靠试。
        /// </summary>
        [MenuItem("Tools/Snowrail/卡牌/诊断：打印卡模几何（只读）", false, 57)]
        public static void DumpCardModelGeometry()
        {
            const string path = "Assets/Cards/Models/CardModel.fbx";
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fbx == null)
            {
                Debug.LogError($"[诊断] 读不到 {path}。先把美术的 CardModel.fbx 放进 Assets/Cards/Models。");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            try
            {
                var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogError("[诊断] 模型里没有任何 MeshRenderer。");
                    return;
                }

                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

                Debug.Log($"[诊断] 根节点  localScale={instance.transform.localScale}  " +
                          $"localEuler={instance.transform.localEulerAngles}");
                Debug.Log($"[诊断] 包围盒  center={bounds.center}  size={bounds.size}" +
                          $"   ← X 宽 / Y 高 / Z 厚，长边应在 Y");

                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                {
                    var rend = t.GetComponent<MeshRenderer>();
                    if (rend == null && t == instance.transform) continue;
                    if (rend == null) continue;

                    var mats = new List<string>();
                    foreach (var m in rend.sharedMaterials) mats.Add(m != null ? m.name : "null");

                    Debug.Log($"[诊断] 节点 {t.name}  localEuler={t.localEulerAngles}  " +
                              $"localScale={t.localScale}  材质=[{string.Join(", ", mats)}]");
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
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

        /// <summary>所有卡共用的卡边色。没有 edge 贴图，所以就是一个纯色。</summary>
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
        /// 占位卡：还没出 face 贴图的卡都显示它 —— 不能什么都不画，否则牌会“消失”。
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
