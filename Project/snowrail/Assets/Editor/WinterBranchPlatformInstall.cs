using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterBranchPlatformInstall
    {
        [MenuItem("Snowrail/开发诊断/接入装粮台地点侧沿")]
        static void Install()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||
               scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑模式接入。");
            var folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/branch-platform/"+DateTime.Now.ToString("HHmmss"));
            Directory.CreateDirectory(folder);
            foreach(string path in new[]{"Assets/Art/WinterGrainDepotV02/Modules/GrainLoadingApron.prefab","Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab"}){
                File.Copy(path,Path.Combine(folder,Path.GetFileName(path)));
                var root=PrefabUtility.LoadPrefabContents(path);
                try{
                    var edge=root.GetComponentsInChildren<MeshFilter>(true).Single(m=>m.name=="站台侧沿");
                    var owner=edge.transform.parent.gameObject;
                    var marker=owner.GetComponent<PcgPlatformRegion>();if(!marker)marker=owner.AddComponent<PcgPlatformRegion>();
                    marker.railSideEdge=edge;marker.maximumRailGap=4;
                    marker.GetEnds(root.transform,out var a,out var b);
                    if(Mathf.Abs(Vector3.Distance(a,b)-12)>.001f)throw new InvalidOperationException("实际装粮台侧沿不是12米，未修改。");
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                    File.AppendAllText(folder+"/installed.txt",$"{path}; edge={a.ToString("F4")}..{b.ToString("F4")}; actual edge length={Vector3.Distance(a,b):F4}\n");
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();
        }
    }
}
