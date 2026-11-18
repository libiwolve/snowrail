using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 探针：打开探险场景、跑一次 GenerateAll，统计 3D/2D POI 数量。
    /// 只用于手动/批处理验证；**不保存场景**。
    /// </summary>
    public static class ExpeditionDioramaProbe
    {
        [MenuItem("Snowrail/探险/探针：生成并统计 3D 地标")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity");
            var gen = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null)
            {
                Debug.LogError("[探针] 场景里没有 ExpeditionPCGGenerator。");
                return;
            }

            // 编辑器里没走 Awake：先补一次美术绑定，再生成。
            gen.EditorAutoBindArt();
            gen.GenerateAll();

            int poi3d = 0, poi2d = 0, labels = 0;
            var transforms = gen.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                string n = transforms[i].name;
                if (n.StartsWith("Poi3D_")) poi3d++;
                else if (n.StartsWith("Poi_")) poi2d++;
                else if (n.StartsWith("PoiLabel_")) labels++;
            }

            Debug.Log($"[探针] 生成完成：3D 地标 {poi3d}，2D 插画 {poi2d}，名牌 {labels}；场景 {scene.name} 未保存。");
        }
    }
}
