using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // A persistent, resumable surface upgrade. Only affected terrain/forest
    // payloads are produced; the original world and its train data stay intact.
    public static class PcgNaturalWaterWorld
    {
        public const string Folder="Assets/LocalSandboxCache/NaturalWaterWorldV2";
        public const string ScenePath=Folder+"/NaturalWaterWorld.unity";
        const string Relative="P1NaturalWaterV2/";
        [Serializable] sealed class Plan{public int changedCells,terrain,forest;public int[] chunks;public string sourceSceneSha;}
        [Serializable] sealed class Part{public string relative;public long bytes;public Bounds bounds;public string overview;}
        [Serializable] sealed class Block{public Part terrain,forest;public int trees;}
        public static void Build()
        {
            string output=Environment.GetEnvironmentVariable("P1_NATURAL_WATER");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project and evidence required");
                if(File.Exists(ScenePath))throw new Exception("Persistent result exists; reopen instead of regenerating.");
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var original=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                Directory.CreateDirectory(Folder);Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",Relative));AssetDatabase.Refresh();
                var surfaceProfile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(Folder+"/NaturalWaterSurface.asset");
                if(!surfaceProfile){
                    surfaceProfile=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalSandboxCache/LakeBankShoulderGuarded/LakeBankShoulder.asset"));
                    surfaceProfile.name="NaturalWaterSurface";surfaceProfile.surroundings=null;
                    AssetDatabase.CreateAsset(surfaceProfile,Folder+"/NaturalWaterSurface.asset");
                }
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Folder+"/NaturalWaterPresentation.asset");
                if(!presentation){presentation=Object.Instantiate(original);presentation.name="NaturalWaterPresentation";presentation.sharedSurface=surfaceProfile;AssetDatabase.CreateAsset(presentation,Folder+"/NaturalWaterPresentation.asset");}
                AssetDatabase.SaveAssets();
                if(surfaceProfile.world!=original.world||presentation.sharedSurface!=surfaceProfile)throw new Exception("Inputs use different worlds");
                var input=Fingerprint();
                string receipt=Folder+"/inputs.json";
                if(File.Exists(receipt))PcgGenerationFingerprint.RequireSame(PcgGenerationFingerprint.Read(receipt),input);
                else PcgGenerationFingerprint.SaveNew(receipt,input);
                var map=original.world.LoadMapData();original.world.LoadFinalRail(map);
                var baseline=new MapProtectedSurface(map,original.sharedSurface);var surface=new MapProtectedSurface(map,surfaceProfile);
                var chunks=Object.FindObjectsOfType<MapStreamChunk>(true).ToDictionary(c=>c.relativeFile);
                int size=original.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size),rows=Mathf.CeilToInt(map.Rows/(float)size);
                var planPath=Folder+"/plan.json";Plan plan;
                if(File.Exists(planPath))plan=JsonUtility.FromJson<Plan>(File.ReadAllText(planPath));
                else{
                    var selected=new HashSet<int>();int changed=0;
                    // Tree crown width and grounding samples extend past the cell
                    // containing the root. Include this halo, not only cell ownership.
                    var vegetation=original.vegetation;
                    float multiplier=map.Cells.Select(c=>c.Biome).Distinct().Select(b=>original.world.settings.biome.RuleOf(b)).Where(rule=>rule!=null).Select(rule=>Mathf.Max(.05f,rule.treeHeight)).DefaultIfEmpty(1).Max();
                    float maxTree=vegetation.treeHeight*(1+vegetation.heightVariation)*multiplier;
                    float footprint=vegetation.variants.Max(m=>Mathf.Max(Mathf.Abs(m.bounds.min.x),Mathf.Abs(m.bounds.max.x),Mathf.Abs(m.bounds.min.z),Mathf.Abs(m.bounds.max.z)))*maxTree/vegetation.referenceHeight;
                    int halo=Mathf.Max(2,Mathf.CeilToInt((Mathf.Max(footprint,maxTree*.36f)+map.CellW*.4f)/(map.CellW*.8f))+2);
                    foreach(var cell in map.Cells){
                        int id=cell.Index;bool different=surface.Centre(id)!=baseline.Centre(id);
                        for(int k=0;k<6&&!different;k++)different=surface.Corner(id,k)!=baseline.Corner(id,k);
                        if(!different&&!(surfaceProfile.preserveRiverOverview&&cell.HasWater&&!cell.IsLake))continue;
                        changed++;int row=id/map.Cols,col=id%map.Cols;
                        for(int r=Mathf.Max(0,row-halo)/size;r<=Mathf.Min(map.Rows-1,row+halo)/size;r++)
                        for(int c=Mathf.Max(0,col-halo)/size;c<=Mathf.Min(map.Cols-1,col+halo)/size;c++)selected.Add(r*cols+c);
                    }
                    plan=new Plan{changedCells=changed,chunks=selected.OrderBy(i=>i).ToArray(),sourceSceneSha=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)};
                    File.WriteAllText(planPath,JsonUtility.ToJson(plan,true));
                }
                File.WriteAllText(Path.Combine(output,"plan.json"),JsonUtility.ToJson(plan,true));
                Debug.Log("Natural water affected chunks: "+plan.chunks.Length+" / "+cols*rows);
                int totalTrees=0,done=0,reused=0;long nearBytes=0;
                foreach(int id in plan.chunks){
                    string num=id.ToString("D4"),checkpoint=Folder+"/Chunk"+num+".json",hashes=Folder+"/Chunk"+num+"-files.json";
                    Block block;
                    if(File.Exists(checkpoint)&&File.Exists(hashes)){
                        PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(hashes));block=JsonUtility.FromJson<Block>(File.ReadAllText(checkpoint));reused++;
                    }else{
                        int x=id%cols*size,z=id/cols*size;
                        float floor=map.MinHeight-original.world.settings.terrain.skirtDepth;
                        var near=PcgProtectedTerrainGeometry.Detail(surface,x,z,size,floor,"Terrain"+num);
                        var far=PcgProtectedTerrainOverview.Build(surface,surfaceProfile,x,z,size,floor,"Terrain"+num+"Overview",out _);
                        // Two complete neighbouring rows cover area-weighted vertex
                        // normals even when the block lies on the finite map edge.
                        int hx=Mathf.Max(0,x-2),hz=Mathf.Max(0,z-2);
                        var halo=PcgProtectedTerrainGeometry.Detail(surface,hx,hz,size+4,floor,"Normal field");
                        var normals=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                        foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,original);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                        PcgTerrainMeshAppearance.PrepareOverview(far,original.terrainMaterial);
                        block=new Block{terrain=Save(near,far)};
                        var forest=original.vegetation;
                        var planted=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,original.world.settings.biome,forest,x,z,size,size),forest);
                        bool present=chunks.ContainsKey("P1SharedSurface/Forest/Forest"+num+".bytes");
                        if(present!=(planted.Count>0))throw new Exception("Existing ecological distribution differs at "+num);
                        if(present){
                            var trees=PcgForestScatter.Ground(map,planted,forest,surface);block.trees=trees.Count;
                            block.forest=Save(PcgWorldForest.Detail(trees,forest,"Forest"+num),PcgWorldForest.Overview(trees,"Forest"+num+"Overview",surface));
                        }
                        AssetDatabase.SaveAssets();
                        File.WriteAllText(checkpoint,JsonUtility.ToJson(block,true));
                        var products=new List<string>{checkpoint};
                        foreach(var part in new[]{block.terrain,block.forest})if(part!=null){products.Add("Assets/StreamingAssets/WildernessChunks/"+part.relative);products.Add(part.overview);products.Add(part.overview+".meta");}
                        if(File.Exists(hashes))throw new Exception("Partial block receipt unexpected");
                        PcgGenerationFingerprint.SaveNew(hashes,PcgGenerationFingerprint.FromFiles(products));
                    }
                    Bind(chunks["P1SharedSurface/Terrain"+num+".bytes"],block.terrain);plan.terrain++;nearBytes+=block.terrain.bytes;
                    if(block.forest!=null){Bind(chunks["P1SharedSurface/Forest/Forest"+num+".bytes"],block.forest);plan.forest++;nearBytes+=block.forest.bytes;}
                    totalTrees+=block.trees;done++;
                    if(done%20==0||done==plan.chunks.Length){File.WriteAllText(Path.Combine(output,"progress.txt"),$"{done}/{plan.chunks.Length} blocks; resumed {reused}; trees {totalTrees}");Debug.Log("Natural water "+done+"/"+plan.chunks.Length);}
                }
                PcgGenerationFingerprint.RequireSame(input,Fingerprint());
                if(PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=plan.sourceSceneSha)throw new Exception("Daily scene changed");
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath))throw new Exception("Could not publish local scene");
                File.WriteAllText(Folder+"/complete.json",JsonUtility.ToJson(plan,true));
                File.WriteAllText(Path.Combine(output,"completed.txt"),$"Saved {ScenePath}; terrain {plan.terrain}, forest {plan.forest}, trees {totalTrees}, changed near bytes {nearBytes}, resumed {reused}. Original scene SHA {plan.sourceSceneSha}. Shared surface recipe {AssetDatabase.GetAssetPath(surfaceProfile)}. No runtime acceptance from bake alone.");
                EditorApplication.Exit(0);
                PcgGenerationFingerprint.Document Fingerprint(){
                    var doc=PcgGenerationFingerprint.Capture(original,surfaceProfile,original.groundForestOverviewMaterial,PcgLandmarkScene.ScenePath);
                    return PcgGenerationFingerprint.FromFiles(doc.files.Select(f=>f.path).Concat(new[]{"Assets/Editor/PcgNaturalWaterWorld.cs","Assets/Editor/PcgNaturalWaterWorld.cs.meta"}));
                }
                Part Save(Mesh near,Mesh far){
                    string rel=Relative+near.name+".bytes",asset=Folder+"/"+far.name+".asset";
                    var bounds=near.bounds;bounds.Encapsulate(far.bounds);
                    long bytes=MapMeshWriter.Write(near,Path.Combine(Application.streamingAssetsPath,"WildernessChunks",rel));
                    // A crash before the block checkpoint may leave an incomplete
                    // asset. Only this output folder is writable by this builder.
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(asset);
                    if(existing){EditorUtility.CopySerialized(far,existing);Object.DestroyImmediate(far);}else AssetDatabase.CreateAsset(far,asset);
                    Object.DestroyImmediate(near);return new Part{relative=rel,bytes=bytes,bounds=bounds,overview=asset};
                }
                void Bind(MapStreamChunk chunk,Part part){
                    var stream=chunk.GetComponentInParent<MapStreamController>();if(part.bytes>stream.profile.maxMeshMiB*1048576L)throw new Exception("Chunk exceeds original budget: "+part.relative);
                    chunk.relativeFile=part.relative;chunk.meshBytes=part.bytes;chunk.localBounds=part.bounds;chunk.overview.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(part.overview);
                }
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
