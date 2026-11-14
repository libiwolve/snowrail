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
    internal static class WinterFrozenLakeInstall
    {
        const string Art="Assets/Art/WinterLakeEdgesV01";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const string Recipe="Assets/Art/WinterFoodWorldSourceV01/Presentation.asset";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/lake-ice-edges");
        static void RequireMain(){var s=EditorSceneManager.GetActiveScene();if(EditorApplication.isPlayingOrWillChangePlaymode||s.isDirty||EditorSceneManager.sceneCount!=1||s.path!=Main)throw new InvalidOperationException("需要单个已保存的主沙盘编辑场景。");}

        [MenuItem("Snowrail/水岸/试看六边冰口边缘")]
        static void Preview()
        {
            RequireMain();if(Directory.Exists(Art))throw new IOException("冰缘源资产已存在，保留已完成结果。");
            Directory.CreateDirectory(Output);Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Recipe);
            var style=ScriptableObject.CreateInstance<PcgFrozenLakeProfile>();style.material=p.terrainMaterial;
            AssetDatabase.CreateAsset(style,Art+"/IceEdges.asset");AssetDatabase.SaveAssets();
            var prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            using(var lease=new PcgGenerationAssetLease(p))using(var keep=new PcgGenerationAssetLease(style))
            try{
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
                PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();var parent=chunks.First(c=>c.relativeFile.Contains("/Terrain/")).transform.root;
                var layer=PcgFrozenLakeBuilder.BuildInto(parent,style,surface,Art+"/Geometry");
                if(!layer)throw new InvalidOperationException("当前世界没有符合条件的湖泊开水边缘。");
                PrefabUtility.SaveAsPrefabAsset(layer,Art+"/FrozenLakeEdges.prefab");AssetDatabase.SaveAssets();
                var edges=PcgFrozenLakeBuilder.Plan(surface,style);var sample=map.Cells[79306];
                var chosen=edges.OrderBy(e=>{var c=map.Cells[e.waterCell];return (c.X-sample.X)*(c.X-sample.X)+(c.Z-sample.Z)*(c.Z-sample.Z);}).First();
                var local=(chosen.a+chosen.b)*.5f;var at=parent.TransformPoint(local);
                var direction=(surface.Centre(chosen.waterCell)-surface.Centre(chosen.frozenCell));direction.y=0;direction.Normalize();
                var go=new GameObject("临时冰口观察",typeof(Camera)){hideFlags=HideFlags.HideAndDontSave};var camera=go.GetComponent<Camera>();camera.CopyFrom(Camera.main);
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);
                try{
                    foreach(bool after in new[]{false,true}){
                        layer.SetActive(after);string suffix=after?"after":"before";
                        WinterTeamViews.Close(camera,chunks,"ice-close-"+suffix,at-direction*9+Vector3.up*4.5f,at+direction*3,58);
                        foreach(float size in new[]{24f,65f}){
                            camera.orthographic=true;camera.orthographicSize=size;camera.farClipPlane=6000;
                            camera.transform.SetPositionAndRotation(at+new Vector3(0,1.2f,-1)*size*2,Quaternion.LookRotation(new Vector3(0,-1.2f,1)));
                            WinterTeamViews.Save(camera,"ice-"+size+"-"+suffix,1600,900);
                        }
                    }
                }finally{Object.DestroyImmediate(go);}
                var mesh=layer.GetComponent<MeshFilter>().sharedMesh;
                File.WriteAllText(Output+"/preview.txt",$"Main saved scene preview; no scene save or movement changes.\nEdges={edges.Length}; vertices={mesh.vertexCount}; frozenCell={chosen.frozenCell} Ice={map.Cells[chosen.frozenCell].Ice}; waterCell={chosen.waterCell} Ice={map.Cells[chosen.waterCell].Ice}; focus={at.ToString("F4")}.\nShared prepared map, branch/rail clearance and protected surface. Every edge joins existing frozen lake and existing open lake cells. Source recipe is not connected until Apply.\n");
            }catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());throw;}
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);EditorSceneManager.OpenScene(Main);}
        }

        [MenuItem("Snowrail/水岸/接入已预览的六边冰缘")]
        static void Apply()
        {
            RequireMain();var style=AssetDatabase.LoadAssetAtPath<PcgFrozenLakeProfile>(Art+"/IceEdges.asset");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/FrozenLakeEdges.prefab");
            if(!style||!prefab||!File.Exists(Output+"/preview.txt"))throw new InvalidOperationException("请先生成并查看实际冰缘。");
            style.Validate();var backup=Output+"/scene-backup-"+DateTime.Now.ToString("HHmmss");Directory.CreateDirectory(backup);
            using(var keep=new PcgGenerationAssetLease(prefab))using(var keepStyle=new PcgGenerationAssetLease(style))
            try{
                foreach(string folder in new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"})
                foreach(string name in new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}){
                    string path=folder+"/"+name+".unity";if(!File.Exists(path))throw new FileNotFoundException(path);
                    File.Copy(path,backup+"/"+Path.GetFileName(folder)+"-"+name+".unity");
                    var scene=EditorSceneManager.OpenScene(path);var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
                    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Recipe);
                    if(!boot||boot.world!=p.world||boot.landscape!=p.landscape)throw new InvalidOperationException("该场景不是同源冰湖世界："+path);
                    var root=Object.FindObjectsOfType<MapStreamChunk>().First(c=>c.relativeFile.Contains("/Terrain/")).transform.root;
                    if(root.Find(PcgFrozenLakeBuilder.RootName))throw new InvalidOperationException("场景已有冰缘，拒绝重复添加。");
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);instance.name=PcgFrozenLakeBuilder.RootName;
                    instance.transform.localPosition=Vector3.zero;instance.transform.localRotation=Quaternion.identity;
                    EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException(path);
                    File.AppendAllText(Output+"/installed.txt",path+"\n");
                }
                var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Recipe);recipe.frozenLakes=style;
                EditorUtility.SetDirty(recipe);AssetDatabase.SaveAssets();
            }finally{EditorSceneManager.OpenScene(Main);}
        }
    }
}
