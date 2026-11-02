// =============================================================================
//  ExpeditionPCGArtMenu.cs —— 美术换目录后，一键把场景里的生成器重新绑上
//  菜单：Tools/Snowrail/探险/重新绑定地形美术资产
//
//  背景：美术资产经常整目录换名，场景里按 GUID 的引用会断。
//  当前在用套图：Assets/Textures/Exploration/Terrain_D/（其余旧套图已归档到 Assets/_UnusedArt/，
//  自动绑定会跳过归档目录，不再误绑旧画风）。
//  生成器在 Play 时会自己兜一次（编辑器专用），但正式出包前要跑这个菜单并保存场景。
// =============================================================================
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionPCGArtMenu
    {
        [MenuItem("Tools/Snowrail/探险/重新绑定地形美术资产")]
        public static void Rebind()
        {
            var generators = Object.FindObjectsOfType<ExpeditionPCGGenerator>(true);
            if (generators == null || generators.Length == 0)
            {
                EditorUtility.DisplayDialog("重新绑定地形资产",
                    "当前打开的场景里没有 ExpeditionPCGGenerator。\n请先打开 ExpeditionDiorama。", "好");
                return;
            }

            int bound = 0;
            for (int i = 0; i < generators.Length; i++)
            {
                var gen = generators[i];
                if (gen == null) continue;
                if (!gen.EditorAutoBindArt()) continue;
                EditorUtility.SetDirty(gen);
                EditorSceneManager.MarkSceneDirty(gen.gameObject.scene);
                bound++;
            }

            AssetDatabase.SaveAssets();
            if (bound > 0)
            {
                Debug.Log("[PCG] 已重新绑定 " + bound + " 个生成器的地形资产 —— 记得 Ctrl+S 保存场景。");
                EditorUtility.DisplayDialog("重新绑定地形资产",
                    "已绑定 " + bound + " 个生成器。\n请按 Ctrl+S 保存场景，否则出包时引用还是空的。", "好");
            }
            else
            {
                Debug.LogWarning("[PCG] 没找到可绑定的 Terrain 资产（需要 Ground_Snow.png / Ground_Forest.png）。");
            }
        }

        /// <summary>
        /// 地图整片变白的第一嫌疑：Paper.mat 的 _BaseMap 为空。
        /// 旧版生成器把运行时烘焙贴图写进共享材质，退出 Play 后贴图被 Destroy，
        /// Unity 把材质存成了 fileID: 0 —— 白纸一张。这个菜单把它恢复到羊皮纸。
        /// </summary>
        [MenuItem("Tools/Snowrail/探险/修复纸面材质（地图变白）")]
        public static void FixPaperMaterial()
        {
            const string matPath = "Assets/Materials/ExplorationDiorama/Paper.mat";
            const string texPath = "Assets/Textures/Exploration/ParchmentBase.png";

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (mat == null || tex == null)
            {
                Debug.LogError("[PCG] 修复纸面失败：找不到 " + matPath + " 或 " + texPath);
                return;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("纸面材质",
                "已把 Paper.mat 的 _BaseMap / _MainTex 恢复为 ParchmentBase.png。\n"
                + "如果 Scene 视图还是白的，点一下 Paper.mat 让它重新导入。", "好");
            Debug.Log("[PCG] 纸面材质已恢复为 ParchmentBase.png。");
        }
    }
}
