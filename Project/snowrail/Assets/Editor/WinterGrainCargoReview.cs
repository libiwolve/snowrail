using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterGrainCargoReview
    {
        const string Folder="Assets/Art/WinterGrainDepotV02/Modules";
        const string Asset=Folder+"/GrainLoadingApron.prefab";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/grain-freight");
        static Transform Platform(){
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            return Object.FindObjectsOfType<Transform>().Where(t=>t.name=="装卸木台").Select(t=>t.parent)
                .Single(t=>PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject)==source);
        }
        static void Pictures(string phase){
            var tr=Platform();var go=new GameObject("临时装粮台取景"){hideFlags=HideFlags.HideAndDontSave};
            var previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);
                var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                void Shot(string name,Vector3 eye,Vector3 to,float fov)=>
                    WinterTeamViews.Close(cam,chunks,phase+"-"+name,tr.TransformPoint(eye),tr.TransformPoint(to),fov);
                Shot("approach",new Vector3(-3.2f,2.05f,-11),new Vector3(.18f,1.65f,-1.9f),51);
                Shot("weighing",new Vector3(-2.5f,2.55f,6.65f),new Vector3(.42f,1.05f,4.0f),52);
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
        }
        [MenuItem("Snowrail/聚落/接入装粮台外运木筐与麦穗牌")]
        static void Install(){
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态操作。");
            Directory.CreateDirectory(Output);
            if(!Platform().Find(WinterGrainCargo.Label)){
                Pictures("before");
                File.Copy(Asset,Output+"/platform-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".prefab");
                var root=PrefabUtility.LoadPrefabContents(Asset);
                try{
                    var old=SettlementCompositionBaker.BoundsOf(root);
                    WinterGrainCargo.Add(root,Folder);
                    var added=root.transform.Find(WinterGrainCargo.Label);var mesh=added.GetComponent<MeshFilter>().sharedMesh;
                    if(!old.Contains(mesh.bounds.min)||!old.Contains(mesh.bounds.max)||added.GetComponentsInChildren<Collider>().Length!=0)
                        throw new Exception("外观超出既有装卸区。");
                    if(!PrefabUtility.SaveAsPrefabAsset(root,Asset))throw new IOException("装粮台外观保存失败。");
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var addedInstance=Platform().Find(WinterGrainCargo.Label);
            if(!addedInstance||!addedInstance.GetComponent<Renderer>().enabled)throw new Exception("主场景未绑定新增外观。");
            Pictures("after");
            File.WriteAllText(Output+"/verified.txt","Actual main scene nested prefab; existing loading apron envelope contains the full freight mesh. No colliders, extension of footprint, route or runtime production. "+PcgSavedWorldScene.Verify(scene));
        }
    }
}
