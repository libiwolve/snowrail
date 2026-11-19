using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    public static class ExpeditionTerrainPreviewMenu
    {
        [MenuItem("Snowrail/探险/地形预览/打开林材镇")]
        static void Timber()=>Show("TimberApproach");
        [MenuItem("Snowrail/探险/地形预览/冰川")]
        static void Glacier()=>Show("Glacier");
        [MenuItem("Snowrail/探险/地形预览/地热温泉")]
        static void Geothermal()=>Show("Geothermal");
        [MenuItem("Snowrail/探险/地形预览/冻土苔原")]
        static void Tundra()=>Show("Tundra");
        static void Show(string name)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请退出 Play 后切换地形预览。");
            var context=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/ExpeditionTerrainContexts/"+name+".json");
            if(!context)throw new InvalidOperationException("缺少真实沙盘样例："+name);
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string path="Assets/Scenes/ExpeditionTerrainPreview.unity";
            if(!File.Exists(path))throw new InvalidOperationException("请先生成沙盘地形验收场景。");
            var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
            // This editor-only preview explicitly selects its own snapshot.
            ExpeditionContextSlot.Clear();
            var gen=UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if(!gen)throw new InvalidOperationException("独立预览场景缺少探险生成器。");
            var so=new SerializedObject(gen);so.FindProperty("_previewContext").objectReferenceValue=context;so.ApplyModifiedPropertiesWithoutUndo();
            gen.EditorAutoBindArt();gen.GenerateAll();
            if(gen.Plan==null||gen.Report==null||!gen.Report.Passed)
                throw new InvalidOperationException("所选沙盘快照无法生成有效探险路线。");
            var fog=UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();if(fog)fog.SetDebugRevealAll(true);
            Debug.Log("[地形预览] "+name+"；切换只影响独立预览场景。Play 时重新按当前快照生成。");
        }
    }
}
