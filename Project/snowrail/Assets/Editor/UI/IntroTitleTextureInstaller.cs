// =============================================================================
//  IntroTitleTextureInstaller.cs —— 把开场两块贴图装到 intro-cabin 的 Title / Info
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/装开场封面贴图（Title + Info）
//
//  每块板做三件事，幂等：
//    ① 修贴图导入：Default(非 Sprite) / Mip 开 / Trilinear / Clamp / Uncompressed / 2048
//    ② 生成/更新材质 Assets/Materials/Intro/Mat_Intro{Title,Credits}.mat
//       Shader = Universal Render Pipeline/Unlit，Opaque + Alpha Clipping（写深度，
//       景深能正确虚化，贴图超出桌面也不会有接缝）
//    ③ 场景里把对应节点的 MeshRenderer 换成该材质；
//       若 Quad 的横纵比例与贴图偏差 > 2%，把横向缩放对齐贴图（避免拉伸变形）
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.UI.EditorTools
{
    public static class IntroTitleTextureInstaller
    {
        private const string ScenePath = "Assets/Scenes/intro-cabin.unity";
        private const string TextureDir = "Assets/Textures/UI/Intro/";
        private const string MaterialDir = "Assets/Materials/Intro";
        private const string UnlitShader = "Universal Render Pipeline/Unlit";

        /// <summary>一块板 = 一张贴图 + 一个场景节点 + 一个材质。</summary>
        private sealed class Board
        {
            public string TexturePath;
            public string TargetName;
            public string MaterialPath;
            public string MaterialName;
        }

        private static readonly Board[] Boards =
        {
            new Board
            {
                TexturePath = TextureDir + "UI_Intro_Title.png",
                TargetName = "Title",
                MaterialPath = MaterialDir + "/Mat_IntroTitle.mat",
                MaterialName = "Mat_IntroTitle",
            },
            new Board
            {
                TexturePath = TextureDir + "UI_Intro_Credits.png",
                TargetName = "Info",
                MaterialPath = MaterialDir + "/Mat_IntroCredits.mat",
                MaterialName = "Mat_IntroCredits",
            },
        };

        [MenuItem("Tools/Snowrail/UI/装开场封面贴图（Title + Info）")]
        public static void Run()
        {
            EnsureMaterialFolder();

            foreach (var board in Boards)
            {
                if (!FixTextureImporter(board.TexturePath)) continue;

                var material = BuildMaterial(board);
                if (material == null) continue;

                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(board.TexturePath);
                float aspect = texture != null && texture.height > 0
                    ? (float)texture.width / texture.height
                    : 1f;

                ApplyToScene(board, material, aspect);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[开场封面] 完成。");
        }

        // ------------------------------------------------------------------ ① 贴图

        private static bool FixTextureImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[开场封面] 找不到贴图：" + path);
                return false;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;      // 3D 材质不需要 UI 的那套处理
            importer.mipmapEnabled = true;             // 3D 会被拉远看
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return true;
        }

        // ------------------------------------------------------------------ ② 材质

        private static void EnsureMaterialFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialDir))
                AssetDatabase.CreateFolder("Assets/Materials", "Intro");
        }

        private static Material BuildMaterial(Board board)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(board.TexturePath);
            if (texture == null)
            {
                Debug.LogError("[开场封面] 贴图还没导入成功：" + board.TexturePath);
                return null;
            }

            var shader = Shader.Find(UnlitShader);
            if (shader == null)
            {
                Debug.LogError("[开场封面] 找不到 Shader：" + UnlitShader + "（URP 是否已安装？）");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(board.MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = board.MaterialName };
                AssetDatabase.CreateAsset(material, board.MaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 0f);            // Opaque
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_AlphaClip", 1f);          // Alpha Clipping
            material.SetFloat("_AlphaClipThreshold", 0.3f);
            material.SetFloat("_Cull", 0f);               // 双面
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------ ③ 场景

        private static void ApplyToScene(Board board, Material material, float textureAspect)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            int applied = 0;
            try
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != board.TargetName) continue;
                        var renderer = t.GetComponent<MeshRenderer>();
                        if (renderer == null) continue;

                        var materials = renderer.sharedMaterials;
                        if (materials.Length == 0) materials = new[] { material };
                        for (int i = 0; i < materials.Length; i++) materials[i] = material;
                        renderer.sharedMaterials = materials;

                        // Quad 本地 X = 宽、Y = 高（1×1 米）。比例偏差超过 2% 才改，
                        // 避免以后手动微调尺寸被工具重置。
                        Vector3 scale = t.localScale;
                        float currentAspect = Mathf.Abs(scale.y) > 0.0001f
                            ? Mathf.Abs(scale.x / scale.y)
                            : textureAspect;
                        if (Mathf.Abs(currentAspect - textureAspect) > 0.02f)
                        {
                            float newX = Mathf.Sign(scale.x == 0f ? 1f : scale.x) * scale.y * textureAspect;
                            t.localScale = new Vector3(newX, scale.y, scale.z);
                            Debug.Log($"[开场封面] {board.TargetName} 缩放 {scale.x:0.###}×{scale.y:0.###} " +
                                      $"→ {newX:0.###}×{scale.y:0.###}（对齐贴图 {textureAspect:0.###}:1）");
                        }

                        applied++;
                    }
                }

                if (applied > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[开场封面] {board.TargetName} ← {board.MaterialName}（{applied} 处）");
                }
                else
                {
                    Debug.LogWarning($"[开场封面] 场景里没找到名为 {board.TargetName} 且带 MeshRenderer 的节点。");
                }
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
