using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterCraterPerimeter
    {
        const string Prefab="Assets/Art/WinterImpactRuins/ImpactRuins.prefab";
        const string Child="废弃警戒围栏与断轨";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/crater-perimeter");

        [MenuItem("Snowrail/聚落与沿线/接入弹坑破损围栏与断轨")]
        public static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!=Main)
                throw new InvalidOperationException("请在已保存主沙盘的编辑状态接入。");
            AttachToSource();
            Debug.Log("破损围栏与废弃断轨已保存到现役遗址源预制体，沿用原占地。未修改运营线路。");
        }

        // Called after the base crater and Appearance exist, including its original creation entry.
        public static void AttachToSource()
        {
            var model=WinterCraterPerimeterModels.Ensure();
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var old=root.transform.Find(Child);
                if(old)
                {
                    if(PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject)!=model||old.localPosition!=Vector3.zero||
                        old.localRotation!=Quaternion.identity||old.localScale!=Vector3.one)
                        throw new InvalidOperationException("现有围栏有手工调整，保留并停止覆盖。");
                    return;
                }
                string backup=Output+"/backup/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                Directory.CreateDirectory(backup);File.Copy(Prefab,backup+"/ImpactRuins.prefab");
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);
                instance.name=Child;instance.transform.localPosition=Vector3.zero;
                instance.transform.localRotation=Quaternion.identity;instance.transform.localScale=Vector3.one;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                if(!PrefabUtility.SaveAsPrefabAsset(root,Prefab))throw new IOException("遗址源保存失败。");
                File.WriteAllText(backup+"/applied.txt","Attached weathered perimeter and broken scenic rails to existing ImpactRuins prefab. Shared XZ footprint and operational rail data unchanged.\n");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [MenuItem("Snowrail/聚落与沿线/查看弹坑破损围栏与断轨")]
        public static void Capture()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!=Main)
                throw new InvalidOperationException("请在已保存主沙盘编辑状态取景。");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var at=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==source);
            if(!at.Find(Child))throw new InvalidOperationException("现役遗址尚未显示围栏。");
            string directory=Output+"/views";Directory.CreateDirectory(directory);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时弹坑取景"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",directory);
                var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                WinterTeamViews.Close(cam,chunks,"whole",at.position+new Vector3(50,45,-58),at.position+new Vector3(5,2,0),56);
                WinterTeamViews.Close(cam,chunks,"broken-track",at.position+new Vector3(56,16,-1),at.position+new Vector3(32,1,-6.8f),54);
                File.WriteAllText(directory+"/capture.txt",scene.path+"; actual existing ImpactRuins instance with new nested perimeter prefab. No scene/camera/route mutation.");
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
        }
    }
}
