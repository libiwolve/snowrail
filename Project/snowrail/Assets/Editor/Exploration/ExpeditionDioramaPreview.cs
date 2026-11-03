// =============================================================================
//  ExpeditionDioramaPreview.cs —— 把 ExpeditionDiorama 场景从 MapViewCamera 渲成 PNG
//  菜单：Tools/Snowrail/探险/渲染 Diorama 预览图
//
//  ★ 为什么需要它：美术迭代时没法在批处理里"用眼睛看"，这个菜单会把当前场景
//    渲染到 工具/美术迭代/diorama_preview.png，改完参数再点一次即可对比。
//
//  ⚠ 2026-10-24 起节点/地形/道具都是运行时 PCG 生成的（Awake 里跑），
//    这个菜单不进 Play 就只渲染得到静态纸面 + 相机；要看 PCG 结果请直接 Play。
//
//  ★ Linear 色彩空间注意：RT 必须显式 `RenderTextureReadWrite.sRGB`，
//    否则读回的是线性值，转 PNG 会整体发灰发蓝（第一次就被这个坑误导过）。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionDioramaPreview
    {
        private const string ScenePath = "Assets/Scenes/ExpeditionDiorama.unity";
        private const string OutPath =
            "/Users/zhouhongrui/Desktop/comp4122/雪国列车/工具/美术迭代/diorama_preview.png";

        [MenuItem("Tools/Snowrail/探险/渲染 Diorama 预览图")]
        public static void Render()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[Diorama 预览] 场景里没有 MainCamera。");
                return;
            }

            // ★ 现在预览的是**游戏实际视角**：16:9 + 用场景相机自己的正交尺寸。
            //   （相机被调成"地图大于画面 + 可平移"之后，全幅纸面图不再代表玩家看到的东西；
            //     想审整张纸就临时把相机的 Orthographic Size 调大。）
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };

            var prevTarget = cam.targetTexture;
            float prevAspect = cam.aspect;
            float aspect = (float)w / h;

            cam.targetTexture = rt;
            cam.aspect = aspect;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            cam.targetTexture = prevTarget;
            cam.aspect = prevAspect;

            System.IO.File.WriteAllBytes(OutPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);

            Debug.Log($"[Diorama 预览] 已渲染 → {OutPath}");
        }
    }
}
