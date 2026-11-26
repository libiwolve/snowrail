using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>新旧棋子并排渲染，检查 Unity 导入后的材质与朝向。</summary>
    public static class ExplorerPawnPreviewProbe
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        static GameObject ExplorianPawnCheck()
        {
            var art = Snowrail.Exploration.ExplorerPawnArt.Create();
            int renderers = art.GetComponentsInChildren<Renderer>(true).Length;
            Debug.Log("[棋子预览] Resources 棋子 renderers=" + renderers + " name=" + art.name);
            Object.DestroyImmediate(art);
            return null;
        }

        [MenuItem("Snowrail/探险/预览棋子新旧（hy3d）")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Expedition/ExplorerToken.prefab");
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/HY3D/ExplorerPawnBustV2/ExplorerPawnBustV2.fbx");
            if (oldPrefab == null || fbx == null) { Debug.LogError("[棋子预览] 缺少 prefab/fbx"); return; }

            var art = ExplorianPawnCheck();
            var a = (GameObject)PrefabUtility.InstantiatePrefab(oldPrefab);
            a.transform.position = new Vector3(-0.65f, 0f, 0f);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            b.transform.position = new Vector3(0.65f, 0f, 0f);
            b.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(0f, -0.01f, 0f);
            ground.transform.localScale = Vector3.one * 0.02f;
            ground.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            { color = new Color(0.82f, 0.84f, 0.88f) };

            var lightGo = new GameObject("Key");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(38f, -28f, 0f);

            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 1.1f;
            fill.color = new Color(0.85f, 0.9f, 1f);
            fill.transform.rotation = Quaternion.Euler(10f, 160f, 0f);

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            cam.fieldOfView = 34f;
            camGo.transform.position = new Vector3(0f, 0.52f, -2.1f);
            camGo.transform.rotation = Quaternion.Euler(6f, 0f, 0f);

            var rt = new RenderTexture(1200, 800, 24);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(1200, 800, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0);
            tex.Apply();
            string path = Path.Combine(Root, "Docs/探险图-棋子Unity对比.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[棋子预览] 已保存：" + path);
        }
    }
}
