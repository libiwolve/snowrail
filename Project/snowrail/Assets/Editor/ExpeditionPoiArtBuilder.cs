using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 从 Art/EventLandmarks/Prefabs 生成 Resources/Expedition/EventLandmarks.asset。
    /// 用 AssetDatabase 真引用代替手写 YAML，避免 prefab fileID 猜错。
    /// 菜单：Snowrail/探险/重建事件地标 3D 素材表。
    /// </summary>
    public static class ExpeditionPoiArtBuilder
    {
        private static readonly string[] Names =
            { "Camp", "Tower", "Ruins", "Chapel", "Depot", "Beacon", "HotSpringCamp", "AbandonedRailcar",
              "AvalancheDeposit", "IceCave", "BunkerEntrance" };
        private const string PrefabDir = "Assets/Art/EventLandmarks/Prefabs";
        private const string HotSpringModelPath = "Assets/Art/EventLandmarks/Models/HotSpringCamp_HY3D/HotSpringCamp.obj";
        private const string HotSpringTexturePath = "Assets/Art/EventLandmarks/Models/HotSpringCamp_HY3D/texture_20250901.png";
        private const string HotSpringMaterialPath = "Assets/Art/EventLandmarks/Materials/HotSpringCamp-HY3D.mat";
        private const string HotSpringPrefabPath = PrefabDir + "/HotSpringCamp.prefab";
        private const string AbandonedRailcarModelPath = "Assets/Art/EventLandmarks/Models/AbandonedRailcar_HY3D/5589122ba593863f990966f68cbc757a.obj";
        private const string AbandonedRailcarTexturePath = "Assets/Art/EventLandmarks/Models/AbandonedRailcar_HY3D/texture_20250901.png";
        private const string AbandonedRailcarMaterialPath = "Assets/Art/EventLandmarks/Materials/AbandonedRailcar-HY3D.mat";
        private const string AbandonedRailcarPrefabPath = PrefabDir + "/AbandonedRailcar.prefab";
        private const string AssetDir = "Assets/Resources/Expedition";
        private const string AssetPath = AssetDir + "/EventLandmarks.asset";

        [MenuItem("Snowrail/探险/重建事件地标 3D 素材表")]
        public static void Build()
        {
            Directory.CreateDirectory(AssetDir);
            if (!EnsureHotSpringCampPrefab() || !EnsureAbandonedRailcarPrefab()) return;

            var prefabs = new GameObject[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string path = PrefabDir + "/" + Names[i] + ".prefab";
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefabs[i] == null)
                    Debug.LogError("[地标素材] 找不到 prefab：" + path);
            }

            var asset = AssetDatabase.LoadAssetAtPath<ExpeditionPoiArt>(AssetPath);
            bool created = asset == null;
            if (created) asset = ScriptableObject.CreateInstance<ExpeditionPoiArt>();
            asset.prefabs = prefabs;
            var scales = new float[Names.Length];
            for (int i = 0; i < scales.Length; i++) scales[i] = 1f;
            scales[ExpeditionPoiKinds.HotSpringCamp] = 1.2f;
            scales[ExpeditionPoiKinds.AbandonedRailcar] = 1f;
            scales[ExpeditionPoiKinds.AvalancheDeposit] = 0.8f;
            scales[ExpeditionPoiKinds.IceCave] = 0.55f;
            scales[ExpeditionPoiKinds.BunkerEntrance] = 0.7f;
            asset.scales = scales;
            if (created) AssetDatabase.CreateAsset(asset, AssetPath);
            else EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int missing = 0;
            for (int i = 0; i < prefabs.Length; i++) if (prefabs[i] == null) missing++;
            Debug.Log("[地标素材] " + (created ? "已创建 " : "已更新 ") + AssetPath +
                      "：" + (prefabs.Length - missing) + "/" + prefabs.Length + " 个 prefab，缺失 " + missing + "。");
        }

        private static bool EnsureHotSpringCampPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(HotSpringPrefabPath);
            if (existing != null)
            {
                Texture2D existingTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(HotSpringTexturePath);
                Renderer[] existingRenderers = existing.GetComponentsInChildren<Renderer>(true);
                bool alreadyBound = existingTexture != null && existingRenderers.Length > 0;
                for (int i = 0; alreadyBound && i < existingRenderers.Length; i++)
                {
                    Material[] slots = existingRenderers[i].sharedMaterials;
                    alreadyBound = slots != null && slots.Length > 0;
                    for (int j = 0; alreadyBound && j < slots.Length; j++)
                        alreadyBound &= slots[j] != null &&
                                       (slots[j].GetTexture("_BaseMap") == existingTexture ||
                                        slots[j].GetTexture("_MainTex") == existingTexture);
                }
                if (alreadyBound) return true;
            }

            AssetDatabase.ImportAsset(HotSpringModelPath, ImportAssetOptions.ForceUpdate);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(HotSpringModelPath);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(HotSpringTexturePath);
            if (model == null || texture == null)
            {
                Debug.LogError("[地标素材] 温泉营地 OBJ 或贴图无法导入：" + HotSpringModelPath);
                return false;
            }

            TextureImporter textureImporter = AssetImporter.GetAtPath(HotSpringTexturePath) as TextureImporter;
            if (textureImporter != null && textureImporter.maxTextureSize > 2048)
            {
                textureImporter.maxTextureSize = 2048;
                textureImporter.textureCompression = TextureImporterCompression.Compressed;
                textureImporter.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(HotSpringTexturePath);
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("[地标素材] 找不到可用的地标材质 Shader。");
                return false;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(HotSpringMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, HotSpringMaterialPath);
            }
            material.shader = shader;
            material.color = Color.white;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material);

            Directory.CreateDirectory(PrefabDir);
            GameObject instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
            if (instance == null)
            {
                Debug.LogError("[地标素材] 无法实例化温泉营地 OBJ。");
                return false;
            }

            try
            {
                instance.name = "HotSpringCamp";
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogError("[地标素材] 温泉营地 OBJ 没有 Renderer。");
                    return false;
                }
                for (int i = 0; i < renderers.Length; i++)
                {
                    int slotCount = Mathf.Max(1, renderers[i].sharedMaterials.Length);
                    var materials = new Material[slotCount];
                    for (int slot = 0; slot < slotCount; slot++) materials[slot] = material;
                    renderers[i].sharedMaterials = materials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderers[i]);
                    renderers[i].shadowCastingMode = ShadowCastingMode.On;
                    renderers[i].receiveShadows = true;
                }

                if (PrefabUtility.SaveAsPrefabAsset(instance, HotSpringPrefabPath) == null)
                {
                    Debug.LogError("[地标素材] 温泉营地 prefab 保存失败：" + HotSpringPrefabPath);
                    return false;
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[地标素材] 已从混元 OBJ 创建温泉营地 prefab：" + HotSpringPrefabPath);
            return true;
        }

        private static bool EnsureAbandonedRailcarPrefab()
        {
            AssetDatabase.ImportAsset(AbandonedRailcarModelPath, ImportAssetOptions.ForceUpdate);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(AbandonedRailcarModelPath);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AbandonedRailcarTexturePath);
            if (model == null || texture == null)
            {
                Debug.LogError("[地标素材] 废弃车厢 OBJ 或贴图无法导入：" + AbandonedRailcarModelPath);
                return false;
            }

            TextureImporter textureImporter = AssetImporter.GetAtPath(AbandonedRailcarTexturePath) as TextureImporter;
            if (textureImporter != null && textureImporter.maxTextureSize > 2048)
            {
                textureImporter.maxTextureSize = 2048;
                textureImporter.textureCompression = TextureImporterCompression.Compressed;
                textureImporter.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AbandonedRailcarTexturePath);
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("[地标素材] 找不到可用的地标材质 Shader。");
                return false;
            }

            Directory.CreateDirectory("Assets/Art/EventLandmarks/Materials");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AbandonedRailcarMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, AbandonedRailcarMaterialPath);
            }
            material.shader = shader;
            material.color = Color.white;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material);

            Directory.CreateDirectory(PrefabDir);
            GameObject instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
            if (instance == null)
            {
                Debug.LogError("[地标素材] 无法实例化废弃车厢 OBJ。");
                return false;
            }

            try
            {
                instance.name = "AbandonedRailcar";
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogError("[地标素材] 废弃车厢 OBJ 没有 Renderer。");
                    return false;
                }
                for (int i = 0; i < renderers.Length; i++)
                {
                    int slotCount = Mathf.Max(1, renderers[i].sharedMaterials.Length);
                    var materials = new Material[slotCount];
                    for (int slot = 0; slot < slotCount; slot++) materials[slot] = material;
                    renderers[i].sharedMaterials = materials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderers[i]);
                    renderers[i].shadowCastingMode = ShadowCastingMode.On;
                    renderers[i].receiveShadows = true;
                }

                if (PrefabUtility.SaveAsPrefabAsset(instance, AbandonedRailcarPrefabPath) == null)
                {
                    Debug.LogError("[地标素材] 废弃车厢 prefab 保存失败：" + AbandonedRailcarPrefabPath);
                    return false;
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[地标素材] 已从混元 OBJ 创建废弃车厢 prefab：" + AbandonedRailcarPrefabPath);
            return true;
        }
    }
}
