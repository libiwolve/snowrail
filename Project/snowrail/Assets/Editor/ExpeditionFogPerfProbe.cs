using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 迷雾缓动性能探针：生成一次地图后，测量一次揭雾实际扫描的像素量。
    /// 不保存场景。菜单：Snowrail/探险/探针：迷雾缓动开销。
    /// </summary>
    public static class ExpeditionFogPerfProbe
    {
        [MenuItem("Snowrail/探险/探针：迷雾缓动开销")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity");
            var gen = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null) { Debug.LogError("[雾性能] 没有生成器。"); return; }
            gen.EditorAutoBindArt();
            gen.GenerateAll();

            var fog = UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();
            if (fog == null) { Debug.LogError("[雾性能] 没有迷雾组件。"); return; }

            var type = typeof(ExpeditionFogOfWar);
            var refresh = type.GetMethod("RefreshNow", BindingFlags.NonPublic | BindingFlags.Instance);
            var reveal = type.GetMethod("RevealCircle", BindingFlags.NonPublic | BindingFlags.Instance);
            if (refresh == null || reveal == null) { Debug.LogError("[雾性能] 反射不到内部方法。"); return; }

            refresh.Invoke(fog, new object[] { false });
            reveal.Invoke(fog, new object[] { 2f, 0f });   // 在起点附近再揭一块

            int full = fog.CoverageWidth * fog.CoverageHeight;
            int firstChanged = fog.StepCoverage(0.1f, false);
            int bound = fog.DirtyScanPixels;
            int firstScanned = fog.LastFramePixelCount;
            int scanned = firstScanned, changed = firstChanged, frames = 1;
            while (frames < 240)
            {
                int n = fog.StepCoverage(0.1f, false);
                if (n == 0) break;
                scanned += fog.LastFramePixelCount;
                changed += n;
                frames++;
            }

            Debug.Log($"[雾性能] 整图 {full}px；脏 tile 上限 {bound}px（{bound * 100f / full:F1}%）；" +
                      $"首帧扫描 {firstScanned}px；{frames} 帧收敛；累计扫描 {scanned}px、实际变化 {changed}px。");
        }
    }
}
