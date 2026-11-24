// =============================================================================
//  IntroClickHintInstaller.cs —— 把「left click to start」提示加进 intro-cabin
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/装开场点击提示（intro-cabin 右下角）
//
//  做两件事，幂等：
//    ① 修 UI_Intro_ClickHint.png 导入设置：Sprite / Single / PPU 200 / 关 Mip /
//       Uncompressed / Clamp / Alpha Is Transparency 开
//    ② 场景里建（或复用）[IntroClickHint] 根节点，挂 IntroClickHintView 并接上贴图
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Intro;

namespace Snowrail.UI.EditorTools
{
    public static class IntroClickHintInstaller
    {
        private const string ScenePath = "Assets/Scenes/intro-cabin.unity";
        private const string TexturePath = "Assets/Textures/UI/Intro/UI_Intro_ClickHint.png";
        private const string RootName = "[IntroClickHint]";

        [MenuItem("Tools/Snowrail/UI/装开场点击提示（intro-cabin 右下角）")]
        public static void Run()
        {
            if (!FixTextureImporter()) return;
            int wired = ApplyToScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[开场提示] 完成：场景内接线 {wired} 处。");
        }

        private static bool FixTextureImporter()
        {
            var importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[开场提示] 找不到贴图：" + TexturePath);
                return false;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 200f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return true;
        }

        private static int ApplyToScene()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TexturePath);
            if (sprite == null)
            {
                Debug.LogError("[开场提示] 贴图还没导入成功：" + TexturePath);
                return 0;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            int wired = 0;
            try
            {
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[开场提示] 打不开 " + ScenePath);
                    return 0;
                }

                Transform root = null;
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (go.name == RootName) { root = go.transform; break; }
                }

                if (root == null)
                {
                    var go = new GameObject(RootName);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    root = go.transform;
                }

                var view = root.GetComponent<IntroClickHintView>();
                if (view == null) view = root.gameObject.AddComponent<IntroClickHintView>();

                var so = new SerializedObject(view);
                var spriteProp = so.FindProperty("_sprite");
                if (spriteProp != null) spriteProp.objectReferenceValue = sprite;

                // 布局：底部居中、贴屏幕下沿（换图后也按这个来，避免残留旧值）
                var heightProp = so.FindProperty("_height");
                if (heightProp != null) heightProp.floatValue = 78f;
                var marginProp = so.FindProperty("_margin");
                if (marginProp != null) marginProp.vector2Value = new Vector2(0f, 32f);

                so.ApplyModifiedPropertiesWithoutUndo();

                wired = 1;

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[开场提示] {RootName} 已接上 {sprite.name}。");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            return wired;
        }
    }
}
