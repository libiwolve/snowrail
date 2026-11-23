using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools {
    public static class WinterFringeJourney {
        const string Kit="Assets/Art/WinterFringe", Saved="Assets/LocalWinterFringe", Profile=Kit+"/Presentation.asset";
        public const string ScenePath=Saved+"/G1cSnowJourney.unity";
        const string Demo=Saved+"/G1cClassroomDemo.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [MenuItem("Snowrail/冬季群落旅程/打开林缘版")]
        public static void Open(){
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath)){
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile);
                if(!p)throw new InvalidOperationException("需先建立林缘源素材。");
                PcgSourceWorldBuilder.Build(p,Saved,"WinterFringe",Debug.Log);
            }
            EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
        }
        static PcgWorldPresentation MakeRecipe(){
            if(Directory.Exists(Kit))throw new IOException("已有素材，拒绝覆盖。");
            var old=PcgWinterWorldGeneration.Load();
            using(var hold=new PcgGenerationAssetLease(old)){
                Directory.CreateDirectory(Kit);AssetDatabase.Refresh();
                var p=Object.Instantiate(old);var f=Object.Instantiate(p.vegetation);f.fringeHeight=.56f;p.vegetation=f;
                var palette=Object.Instantiate(f.palette);palette.templates=(PcgBiomeTreeTemplate[])f.palette.templates.Clone();f.palette=palette;
                AssetDatabase.CreateAsset(f,Kit+"/Forest.asset");AssetDatabase.CreateAsset(p,Profile);
                AssetDatabase.CreateAsset(palette,Kit+"/TemplateInputs.asset");
                var cedars=new GameObject[3];for(int v=0;v<3;v++){
                    var mesh=WinterCedarBoughs.Build(v,f.templateSnow);AssetDatabase.CreateAsset(mesh,Kit+"/Cedar"+v+".asset");
                    var go=new GameObject("WindCedar"+v);go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial=f.nearMaterial;cedars[v]=PrefabUtility.SaveAsPrefabAsset(go,Kit+"/Cedar"+v+".prefab");Object.DestroyImmediate(go);
                }
                for(int i=0;i<palette.templates.Length;i++){
                    var original=palette.templates[i];if(!original.prefabs.Any(a=>a.name.StartsWith("SnowCedar",StringComparison.Ordinal)))continue;
                    var t=Object.Instantiate(original);t.prefabs=(GameObject[])original.prefabs.Clone();
                    for(int v=0;v<t.prefabs.Length;v++)if(t.prefabs[v].name.StartsWith("SnowCedar",StringComparison.Ordinal))t.prefabs[v]=cedars[v];
                    t.Validate();AssetDatabase.CreateAsset(t,Kit+"/Biome"+t.biome+".asset");palette.templates[i]=t;
                }
                EditorUtility.SetDirty(palette);AssetDatabase.SaveAssets();
                using(var lease=new PcgGenerationAssetLease(p))PcgBiomeTemplateBaker.Rebuild(p,Kit+"/Baked");
                return p;
            }
        }
        public static void Build(){
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(Output)||Directory.Exists(Saved))throw new IOException("需要新的林缘场景输出。");
                var p=File.Exists(Profile)?AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile):MakeRecipe();
                using(var lease=new PcgGenerationAssetLease(p)){
                    var scene=EditorSceneManager.OpenScene(PcgWinterWorldGeneration.ScenePath);PcgSavedWorldScene.Verify(scene);
                    Directory.CreateDirectory(Saved);AssetDatabase.Refresh();
                    var boot=Object.FindObjectOfType<PcgWorldBootstrap>(true);if(boot.world!=p.world)throw new Exception("World mismatch");
                    var map=p.world.LoadMapData();var surface=new MapProtectedSurface(map,p.sharedSurface);var rail=p.world.LoadFinalRail(map);
                    var original=Object.FindObjectsOfType<MapStreamController>(true).Single(s=>s.chunks.Any(c=>c.forestInstances));
                    var gen=PcgWorldForest.BuildInto(null,map,p,Saved+"/Forest","WinterFringe/Forest",surface,p.groundForestOverviewMaterial);
                    foreach(var c in original.chunks)Object.DestroyImmediate(c.gameObject);foreach(var c in gen.chunks)c.transform.SetParent(original.transform,false);
                    original.chunks=gen.chunks;original.detail.patches=gen.detail.patches;Object.DestroyImmediate(gen.gameObject);
                    var lm=Object.FindObjectOfType<PcgLandmarkLayer>();var places=PcgLandmarkPlacement.Plan(map,p,lm.profile,rail);
                    foreach(var place in places){var go=lm.transform.Find(place.id);if(!go)throw new Exception("Missing landmark "+place.id);go.localPosition=place.position;go.localRotation=Quaternion.Euler(0,place.yaw,0);PrefabUtility.RecordPrefabInstancePropertyModifications(go);}
                    var eng=Object.FindObjectOfType<PcgRailEngineeringLayer>();if(!eng)throw new Exception("Missing engineering");
                    var crossings=eng.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.StartsWith("Crossing",StringComparison.Ordinal)).Select(m=>m.sharedMesh).ToArray();
                    if(crossings.Length!=10)throw new Exception("Expected ten crossing meshes");PcgBridgePreview.VerifyForestClearance(map,p,crossings);
                    if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Normal save failed");
                    var j=Object.FindObjectOfType<PcgTrainJourney>(true);
                    j.profile=Object.Instantiate(j.profile);j.profile.useDemoTiming=true;j.profile.targetJourneySeconds=90;AssetDatabase.CreateAsset(j.profile,Saved+"/ClassroomTiming.asset");
                    if(!EditorSceneManager.SaveScene(scene,Demo))throw new IOException("Demo save failed");
                    int trees=original.chunks.Sum(c=>c.overview.GetComponent<MeshFilter>().sharedMesh.vertexCount/4);
                    string proof=PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
                    File.WriteAllText(Path.Combine(Output,"fringe-saved.txt"),proof+"\nTrees="+trees+"; landmarks="+places.Count+"; 10 crossings verified. Three new cedar source Prefabs, shared near/far bake. Existing snow towns, rails, poles and terrain retained.");
                }
                EditorApplication.Exit(0);
            }catch(Exception e){File.WriteAllText(Path.Combine(Output,"fringe-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
