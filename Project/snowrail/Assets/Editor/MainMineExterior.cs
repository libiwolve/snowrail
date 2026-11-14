using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class MainMineExterior
    {
        const string Facade="Assets/Art/WinterMineEntranceK1Surface/Facade/Entrance.prefab";
        const string Appearance="Assets/Art/WinterMineEntranceK1Surface/MineEntrance.asset";
        [MenuItem("Snowrail/地标/更新矿口风雪外观")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||scene.isDirty||!scene.path.StartsWith("Assets/LocalWinterFoodWorldV01/"))
                throw new InvalidOperationException("请在已保存的主长途地图编辑模式使用。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/mine-exterior");Directory.CreateDirectory(output);
            string original=scene.path;var notes=new List<string>();GameObject root=null;
            try
            {
                if(!File.Exists(output+"/mine-before.png"))Photos(output,"before");
                if(!File.Exists(output+"/Entrance-before.prefab"))File.Copy(Facade,output+"/Entrance-before.prefab");
                root=PrefabUtility.LoadPrefabContents(Facade);var before=SettlementCompositionBaker.BoundsOf(root);
                WinterMineExteriorDetail.Apply(root);var after=SettlementCompositionBaker.BoundsOf(root);
                if(after.min.x<before.min.x-.002f||after.min.y<before.min.y-.002f||after.min.z<before.min.z-.002f||
                   after.max.x>before.max.x+.002f||after.max.y>before.max.y+.002f||after.max.z>before.max.z+.002f)
                    throw new InvalidDataException("矿口外饰超出原包围范围："+before+" -> "+after);
                if(!PrefabUtility.SaveAsPrefabAsset(root,Facade))throw new IOException("矿口模型保存失败。");
                PrefabUtility.UnloadPrefabContents(root);root=null;AssetDatabase.SaveAssets();
                notes.Add("Source facade updated in place; original GUID, fitted base, closed backing and footprint retained. Bounds: "+before+" -> "+after);
                foreach(var file in new[]{"G1cSnowJourney.unity","G1cClassroomDemo.unity","G1cExplorationJourney.unity","GrainDelivery.unity"})
                    notes.Add(file+": "+PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene("Assets/LocalWinterFoodWorldV01/"+file)));
                EditorSceneManager.OpenScene(original);Photos(output,"after");File.WriteAllLines(output+"/applied.txt",notes);
                Debug.Log("主地图矿口风雪外观已更新："+output);
            }
            catch(Exception e){File.WriteAllText(output+"/error.txt",e.ToString());throw;}
            finally{if(root)PrefabUtility.UnloadPrefabContents(root);if(SceneManager.GetActiveScene().path!=original)EditorSceneManager.OpenScene(original);}
        }
        internal static void Photos(string output,string phase)
        {
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Appearance);
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var root=new GameObject("矿口观察镜头"){hideFlags=HideFlags.HideAndDontSave};
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                WinterTeamViews.Close(cam,chunks,"mine-"+phase,site.TransformPoint(new Vector3(3,14,-23)),site.TransformPoint(new Vector3(3,1,-1)),57);
                WinterTeamViews.Close(cam,chunks,"portal-"+phase,site.TransformPoint(new Vector3(-5,5.6f,-12)),site.TransformPoint(new Vector3(0,2.3f,0)),53);
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }
    }
}
