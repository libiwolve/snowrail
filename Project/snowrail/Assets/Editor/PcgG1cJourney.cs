using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Builds a persistent playable copy using prepared G1c data. The old saved scene remains intact.
    public static class PcgG1cJourney
    {
        public const string Folder="Assets/LocalSandboxCache/G1cSnowJourney";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        public const string ProfilePath=Folder+"/Presentation.asset";
        const string Relative="P1G1cSnow";
        static string Output=>Environment.GetEnvironmentVariable("P1_G1C_JOURNEY");
        [Serializable]public sealed class Receipt {
            public string revision,curveHash,stationHash,sourceSceneHash;
            public int[] changedChunks;public int terrain,forest,trees;
            public PcgLandmarkPlacement[] landmarks;
        }
        public static void Build(){
            try{
                Guard();if(File.Exists(ScenePath))throw new Exception("Saved G1c journey exists; open it instead");
                Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/StreamingAssets/WildernessChunks/"+Relative);AssetDatabase.Refresh();
                var scene=EditorSceneManager.OpenScene(PcgSnowGroveWorld.ScenePath);
                var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/WhiteWoodland02/SnowGrovePresentation.asset");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(ProfilePath);
                if(!p){p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/EastTundraSnow/EasternTundra.asset"));p.name="G1c snow journey";AssetDatabase.CreateAsset(p,ProfilePath);}
                var report=new Receipt{revision=p.world.mapSource.Revision,sourceSceneHash=PcgGenerationFingerprint.HashFile(PcgSnowGroveWorld.ScenePath)};
                var prior=old.world.LoadMapData();var priorRail=old.world.LoadFinalRail(prior);
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                if(!priorRail.Curves.Single().p.SequenceEqual(rail.Curves.Single().p))throw new Exception("Track geometry changed; inherited visible rail cannot be reused");
                report.curveHash=rail.File.pHash;report.stationHash=stations.SourceHash;
                var oldBridge=PcgBridgeInput.Read(old.world,priorRail,out _);var bridge=PcgBridgeInput.Read(p.world,rail,out _);
                if(oldBridge.crossings.Length!=bridge.crossings.Length || oldBridge.crossings.Where((c,i)=>JsonUtility.ToJson(c)!=JsonUtility.ToJson(bridge.crossings[i])).Any())
                    throw new Exception("Crossings changed");
                // Different publication roots must resolve to different actual paths; traversal is rejected.
                bool rejected=false;try{PcgBridgeInput.ResolveWithin(Path.Combine(Application.streamingAssetsPath,"P1G1c"),"../long_rail_curve_p1.json");}catch(InvalidDataException){rejected=true;}
                if(!rejected)throw new Exception("Publication path escaped its folder");
                foreach(var root in scene.GetRootGameObjects())if(PrefabUtility.IsPartOfPrefabInstance(root))
                    PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var baseline=new MapProtectedSurface(prior,old.sharedSurface);var surface=new MapProtectedSurface(map,p.sharedSurface);
                var selected=new HashSet<int>();int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size),rows=Mathf.CeilToInt(map.Rows/(float)size);
                foreach(var c in map.Cells){
                    var a=prior.Cells[c.Index];
                    if(map.Layout.IsSettlementCell(c.Index)&&(a.Height!=c.Height||a.HasWater!=c.HasWater))throw new Exception("Station footprint changed");
                    bool changed=c.Height!=a.Height||c.Biome!=a.Biome||c.Ice!=a.Ice||c.LakeSurface!=a.LakeSurface||
                        surface.Centre(c.Index)!=baseline.Centre(c.Index);
                    for(int k=0;k<6&&!changed;k++)changed=surface.Corner(c.Index,k)!=baseline.Corner(c.Index,k);
                    // Also replace the local art field even on cells whose height did not change.
                    var field=p.terrainMaterial.GetVector("_FieldRect");
                    changed|=c.X>=field.x&&c.X<=field.x+field.z&&c.Z>=field.y&&c.Z<=field.y+field.w;
                    if(!changed)continue;
                    int row=c.Index/map.Cols/size,col=c.Index%map.Cols/size;
                    for(int r=Mathf.Max(0,row-1);r<=Mathf.Min(rows-1,row+1);r++)
                    for(int x=Mathf.Max(0,col-1);x<=Mathf.Min(cols-1,col+1);x++)selected.Add(r*cols+x);
                }
                report.changedChunks=selected.OrderBy(i=>i).ToArray();
                File.WriteAllText(Path.Combine(Output,"selection.json"),JsonUtility.ToJson(report,true));
                var streams=Object.FindObjectsOfType<MapStreamController>(true);
                var terrain=streams.Single(s=>s.chunks.Any(c=>Path.GetFileName(c.relativeFile).StartsWith("Terrain")));
                var forest=streams.Single(s=>s.chunks.Any(c=>Path.GetFileName(c.relativeFile).StartsWith("Forest")));
                var lands=terrain.chunks.ToDictionary(c=>Id(c));var woods=forest.chunks.ToDictionary(c=>Id(c));
                foreach(int id in report.changedChunks){
                    int col=id%cols*size,row=id/cols*size;string n=id.ToString("D4");
                    float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
                    var near=PcgProtectedTerrainGeometry.Detail(surface,col,row,size,floor,"Terrain"+n);
                    var far=PcgProtectedTerrainOverview.Build(surface,p.sharedSurface,col,row,size,floor,"Terrain"+n+"Overview",out _);
                    int hx=Mathf.Max(0,col-2),hz=Mathf.Max(0,row-2);
                    var halo=PcgProtectedTerrainGeometry.Detail(surface,hx,hz,size+4,floor,"normal halo");
                    var normals=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                    foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,p);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                    Save(lands[id],near,far,p.terrainMaterial,p.terrainMaterial);report.terrain++;
                    var f=p.vegetation;
                    var trees=PcgForestScatter.Ground(map,PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,f,col,row,size,size),f),f,surface);
                    if(woods.TryGetValue(id,out var oldWood)){Object.DestroyImmediate(oldWood.gameObject);woods.Remove(id);}
                    if(trees.Count>0){
                        var go=new GameObject("Forest"+n);go.transform.SetParent(forest.transform,false);go.AddComponent<MeshFilter>();
                        var chunk=go.AddComponent<MapStreamChunk>();chunk.overview=go.AddComponent<MeshRenderer>();
                        var patch=go.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=chunk.overview;
                        Save(chunk,PcgWorldForest.Detail(trees,f,"Forest"+n),PcgForestAngleCards.Build(trees,"Forest"+n+"Overview"),f.nearMaterial,p.groundForestOverviewMaterial);
                        woods.Add(id,chunk);report.forest++;report.trees+=trees.Count;
                    }
                    if(report.terrain%10==0){AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(Output,"progress.txt"),"Terrain/forest blocks "+report.terrain+"/"+selected.Count);}
                }
                forest.chunks=woods.OrderBy(k=>k.Key).Select(k=>k.Value).ToArray();
                forest.detail.patches=forest.chunks.Select(c=>c.GetComponent<MapDetailPatch>()).ToArray();
                var engineering=Object.FindObjectOfType<PcgRailEngineeringLayer>(true);
                var oldStream=engineering.GetComponent<MapStreamController>();var observers=oldStream.detail.observers;var foci=oldStream.detail.detailFoci;
                var parent=engineering.transform.parent;var position=engineering.transform.localPosition;
                var prefab=PcgWorldRailEngineering.BuildPublished(p,map,rail,Folder+"/Engineering",Relative+"/Engineering");
                var replacement=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);replacement.transform.localPosition=position;
                var newStream=replacement.GetComponent<MapStreamController>();newStream.detail.observers=observers;newStream.detail.detailFoci=foci;
                Object.DestroyImmediate(engineering.gameObject);
                foreach(var cascade in Object.FindObjectsOfType<PcgFrozenCascadeLayer>(true)){
                    PcgFrozenCascadeAssets.VerifyPrefab(p.world,map);cascade.terrainRevision=p.world.mapSource.Revision;
                }
                var landmark=Object.FindObjectOfType<PcgLandmarkLayer>(true);
                if(landmark){
                    report.landmarks=PcgLandmarkPlacement.Plan(map,p,landmark.profile,rail).ToArray();
                    foreach(Transform t in landmark.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(t.gameObject);
                    foreach(var place in report.landmarks){
                        var request=landmark.profile.landmarks.Single(l=>l.id==place.id);
                        var instance=(GameObject)PrefabUtility.InstantiatePrefab(request.prefab,landmark.transform);
                        instance.name=place.id;instance.transform.localPosition=place.position;instance.transform.localRotation=Quaternion.Euler(0,place.yaw,0);
                    }
                    landmark.terrainRevision=report.revision;landmark.curveHash=report.curveHash;
                }
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>(true);boot.world=p.world;boot.mapSystem.mapSource=p.world.mapSource;
                boot.expectedTerrainRevision=report.revision;boot.expectedCurveHash=report.curveHash;boot.expectedStationHash=report.stationHash;
                boot.enabled=true;boot.consumers.SetActive(false);
                AssetDatabase.SaveAssets();
                if(PcgGenerationFingerprint.HashFile(PcgSnowGroveWorld.ScenePath)!=report.sourceSceneHash)throw new Exception("Source scene changed during generation");
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Could not save G1c journey");
                File.WriteAllText(Folder+"/generation.json",JsonUtility.ToJson(report,true));File.WriteAllText(Path.Combine(Output,"saved.txt"),ScenePath);
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static int Id(MapStreamChunk c)=>int.Parse(Path.GetFileNameWithoutExtension(c.relativeFile).Substring(Path.GetFileNameWithoutExtension(c.relativeFile).Length-4));
        static void Save(MapStreamChunk c,Mesh near,Mesh far,Material nearMat,Material farMat){
            string rel=Relative+"/"+near.name+".bytes";long bytes=MapMeshWriter.Write(near,"Assets/StreamingAssets/WildernessChunks/"+rel);
            var bounds=near.bounds;bounds.Encapsulate(far.bounds);
            string path=Folder+"/"+far.name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(far,old);Object.DestroyImmediate(far);far=old;}else AssetDatabase.CreateAsset(far,path);
            c.relativeFile=rel;c.meshBytes=bytes;c.localBounds=bounds;c.material=nearMat;c.overview.sharedMaterial=farMat;c.overview.GetComponent<MeshFilter>().sharedMesh=far;
            Object.DestroyImmediate(near);
        }
        public static void OpenDrive(){
            Guard();EditorSceneManager.OpenScene(ScenePath);EditorApplication.EnterPlaymode();
        }
        static void Guard(){
            if(!Application.isBatchMode||string.IsNullOrEmpty(Output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                throw new Exception("Independent G1c journey output required");
        }
    }
}
