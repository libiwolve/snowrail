using System;
using System.IO;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>从实际 FBX 引用生成云团 prefab 和配置，不手写资源 GUID。</summary>
    public static class ExpeditionCloudArtBuilder
    {
        public const string FbxPath = "Assets/Art/ExpeditionClouds/Models/WarClouds.fbx";
        public const string ArtPath = "Assets/Resources/Expedition/WarClouds.asset";
        private const string PrefabFolder = "Assets/Art/ExpeditionClouds/Prefabs";
        private const string PreviewMaterialPath = "Assets/Art/ExpeditionClouds/CloudPreview.mat";
        private const string ShaderPath = "Assets/Art/ExpeditionClouds/ExpeditionWarCloud.shader";
        private const string SurfaceTexPath = "Assets/Textures/Exploration/Clouds/Cloud_Surface.png";
        private const string ErosionTexPath = "Assets/Textures/Exploration/Clouds/Cloud_Erosion.png";

        [MenuItem("Snowrail/探险/重建 3D 战争云层素材")]
        public static void Build()
        {
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory("Assets/Resources/Expedition");
            AssetDatabase.Refresh();
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("找不到 Blender 云团 FBX：" + FbxPath);
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.isReadable = true;
            importer.globalScale = 1f;
            importer.SaveAndReimport();

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (source == null) throw new InvalidOperationException("云团 FBX 导入失败：" + FbxPath);
            var preview = CreatePreviewMaterial();
            var names = new[] { "CloudCluster_A", "CloudCluster_B", "CloudCluster_C" };
            var prefabs = new GameObject[names.Length];
            var transforms = source.GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < names.Length; i++)
            {
                Transform sourceRoot = null;
                for (int j = 0; j < transforms.Length; j++)
                    if (transforms[j].name == names[i]) { sourceRoot = transforms[j]; break; }
                if (sourceRoot == null) throw new InvalidOperationException("FBX 缺少云团对象：" + names[i]);

                var instance = new GameObject(names[i]);
                // 保留完整导入旋转，去掉 Blender 预览排版用的平移。
                instance.transform.localRotation = sourceRoot.localToWorldMatrix.rotation;
                instance.transform.localScale = sourceRoot.localToWorldMatrix.lossyScale;
                var filters = sourceRoot.GetComponentsInChildren<MeshFilter>(true);
                for (int j = 0; j < filters.Length; j++)
                {
                    var child = new GameObject(filters[j].name);
                    child.transform.SetParent(instance.transform, false);
                    Matrix4x4 local = sourceRoot.worldToLocalMatrix * filters[j].transform.localToWorldMatrix;
                    child.transform.localPosition = local.GetColumn(3);
                    child.transform.localRotation = local.rotation;
                    child.transform.localScale = local.lossyScale;
                    child.AddComponent<MeshFilter>().sharedMesh = filters[j].sharedMesh;
                    child.AddComponent<MeshRenderer>().sharedMaterial = preview;
                }

                // Blender 源网格底部为 0；消除 FBX 轴转换带来的微小数值误差。
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException(names[i] + " 没有网格渲染器。");
                Bounds bounds = renderers[0].bounds;
                for (int j = 1; j < renderers.Length; j++) bounds.Encapsulate(renderers[j].bounds);
                if (bounds.size.y < 0.2f || Mathf.Max(bounds.size.x, bounds.size.z) < 1f)
                    throw new InvalidOperationException(names[i] + " 的导入轴向或体积异常：" + bounds.size);
                for (int j = 0; j < instance.transform.childCount; j++)
                    instance.transform.GetChild(j).localPosition -= new Vector3(0f, bounds.min.y, 0f);

                string path = PrefabFolder + "/" + names[i] + ".prefab";
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(instance, path);
                UnityEngine.Object.DestroyImmediate(instance);
                Debug.Log("[云层素材] " + names[i] + " 尺寸=" + bounds.size + "，云底=" + bounds.min.y);
            }

            var art = AssetDatabase.LoadAssetAtPath<ExpeditionCloudArt>(ArtPath);
            bool createdArt = art == null;
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<ExpeditionCloudArt>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            art.prefabs = prefabs;
            art.cloudShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            // 豆包生成的云面/消散纹理：找不到就留空，云层退回纯色（不影响出图）。
            SetRepeat(AssetDatabase.LoadAssetAtPath<TextureImporter>(SurfaceTexPath), true);
            SetRepeat(AssetDatabase.LoadAssetAtPath<TextureImporter>(ErosionTexPath), false);
            art.surfaceTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SurfaceTexPath);
            art.erosionTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ErosionTexPath);
            if (createdArt)
            {
                art.cellWidth = 1.25f;
                art.cellDepth = 0.90f;
                art.positionJitter = 0.92f;
                art.baseClearance = 0.45f;
                art.shallowViewLift = 0.85f;
                art.fallbackBaseY = 2.2f;
                art.surfaceTiling = 0.35f;
                art.driftSpeed = 0.015f;
                art.erosionTiling = 0.55f;
                art.edgeSoftness = 0.22f;
                art.horizontalScaleMin = 1.25f;
                art.horizontalScaleMax = 1.85f;
            }
            EditorUtility.SetDirty(art);
            art.Validate();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[云层素材] 3/3 Blender 云团、材质和配置已接线：" + ArtPath);
        }

        private static void SetRepeat(TextureImporter importer, bool srgb)
        {
            if (importer == null) return;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        private static Material CreatePreviewMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(PreviewMaterialPath);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("项目缺少 URP/Lit。");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, PreviewMaterialPath);
            }
            material.SetColor("_BaseColor", new Color(0.88f, 0.94f, 1f, 1f));
            material.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
