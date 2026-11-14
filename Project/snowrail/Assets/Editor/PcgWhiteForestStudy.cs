using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgWhiteForestStudy
    {
        static bool Compact=>Environment.GetEnvironmentVariable("P1_GROVE_PRESET")=="stands";
        static string Folder=>"Assets/LocalSandboxCache/"+(Compact?"WhiteWoodland02":"WhiteWoodland01");
        [Serializable] sealed class Counts{public int trees,chunks,maxTrees,innerTrees;public int[] treesByWater=new int[6];public long allNearBytes,largestNearBytes;}
        [Serializable] sealed class Report{public Counts original=new Counts(),candidate=new Counts();public int[] eligibleLand=new int[6];public int selectedChunk,sourceChunk=201,siteOldTrees,siteNewTrees;public long sameDenseOldProxyBytes,sameDenseCardsBytes;public int sameDenseOriginalTriangles,sameDenseCardTriangles;public double oldScatterMs,newScatterMs;}
        public static void Run()
        {
            var output=Environment.GetEnvironmentVariable("P1_WHITE_FOREST");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("Fresh independent study required");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var old=p.vegetation;
                if(old.palette||old.woodland||p.useBiomeGroundColors)throw new Exception("Study requires original white presentation");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var woods=ScriptableObject.CreateInstance<PcgWoodlandDistribution>();AssetDatabase.CreateAsset(woods,Folder+"/SnowGroveDistribution.asset");
                var forest=Object.Instantiate(old);forest.woodland=woods;forest.density=2.45f;forest.minimumForest=.32f;
                if(Compact){
                    woods.forestWaterReachCells=52;woods.shoreFloor=.12f;woods.groveStart=.49f;woods.groveCore=.65f;
                    forest.density=2.15f;forest.minimumForest=.34f;EditorUtility.SetDirty(woods);
                }
                forest.overviewMaterial=AssetDatabase.LoadAssetAtPath<Material>(PcgForestViewAtlas.MaterialPath);
                AssetDatabase.CreateAsset(forest,Folder+"/SnowGroveForest.asset");
                var recipe=Object.Instantiate(p);recipe.vegetation=forest;recipe.groundForestOverviewMaterial=forest.overviewMaterial;
                recipe.sharedSurface=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(PcgNaturalWaterWorld.Folder+"/NaturalWaterSurface.asset");
                AssetDatabase.CreateAsset(recipe,Folder+"/SnowGrovePresentation.asset");AssetDatabase.SaveAssets();
                PcgForestMaterialContract.Validate(forest,forest.overviewMaterial,true);
                var ground=new MapProtectedSurface(map,recipe.sharedSurface);int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size),rows=Mathf.CeilToInt(map.Rows/(float)size);
                var report=new Report();var oldLists=new List<PcgForestTree>[cols*rows];var newLists=new List<PcgForestTree>[cols*rows];
                foreach(var cell in map.Cells)if(!cell.HasWater&&cell.WaterDist>old.bankClearCells)report.eligibleLand[Band(cell.WaterDist)]++;
                var perTree=old.variants.Select(m=>m.vertexCount*36L+m.GetIndexCount(0)*4L).ToArray();
                var timer=new System.Diagnostics.Stopwatch();
                void Scan(PcgForestProfile f,List<PcgForestTree>[] lists,Counts counts){
                    for(int r=0;r<rows;r++)for(int c=0;c<cols;c++){
                        int id=r*cols+c;var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,f,c*size,r*size,size,size),f);lists[id]=trees;
                        if(trees.Count==0)continue;long bytes=0;counts.chunks++;counts.trees+=trees.Count;counts.maxTrees=Math.Max(counts.maxTrees,trees.Count);
                        foreach(var t in trees){var cell=map.Cells[t.cellId];int band=Band(cell.WaterDist);counts.treesByWater[band]++;if(cell.WaterDist>=20)counts.innerTrees++;bytes+=perTree[t.variant];}
                        counts.allNearBytes+=bytes;counts.largestNearBytes=Math.Max(counts.largestNearBytes,bytes);
                    }
                }
                timer.Start();Scan(old,oldLists,report.original);timer.Stop();report.oldScatterMs=timer.Elapsed.TotalMilliseconds;
                timer.Restart();Scan(forest,newLists,report.candidate);timer.Stop();report.newScatterMs=timer.Elapsed.TotalMilliseconds;
                if(report.original.trees!=18380||report.candidate.innerTrees<=report.original.innerTrees||report.candidate.largestNearBytes>forest.budget.maxMeshMiB*1048576L)throw new Exception("Baseline or interior forest/budget invalid");
                int best=-1;float bestScore=-1;
                for(int r=2;r<rows-2;r++)for(int c=2;c<cols-2;c++){
                    int id=r*cols+c;if(oldLists[id].Count<12||oldLists[id].Count>180)continue;
                    int inland=newLists[id].Count(t=>map.Cells[t.cellId].WaterDist>=20);
                    float score=Math.Min(inland,120)*3+Math.Min(oldLists[id].Count,80)-Math.Abs(newLists[id].Count-230)*.25f;
                    if(inland>=30&&score>bestScore){bestScore=score;best=id;}
                }
                if(Compact)best=164; // Keep the exact region and camera of the broader candidate.
                report.selectedChunk=best;if(best<0)throw new Exception("No mixed inland comparison site");
                var light=new GameObject("Winter daylight").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(34,-46,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.39f,.42f);
                var cam=new GameObject("Same camera").AddComponent<Camera>();cam.orthographic=true;cam.aspect=16f/9;cam.nearClipPlane=.06f;cam.farClipPlane=950;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.56f,.66f,.73f);
                var sites=new List<GameObject>();
                foreach(int id in new[]{201,best}.Distinct()){
                    var site=new GameObject("Region "+id);sites.Add(site);var land=Group(site,"Snow ground (same mesh in all views)");
                    var before=Group(site,"Original near");var after=Group(site,"Grove near");var cards=Group(site,"Grove cards");
                    int rz=id/cols,rx=id%cols;
                    for(int r=rz-1;r<=rz+1;r++)for(int c=rx-1;c<=rx+1;c++){
                        int n=r*cols+c;var m=PcgProtectedTerrainGeometry.Detail(ground,c*size,r*size,size,map.MinHeight-2,"Snow"+id+"_"+n);
                        PcgTerrainMeshAppearance.Apply(m,map,p);PcgTerrainMeshAppearance.Compact(m);Place(land,m,p.terrainMaterial);
                        var a=PcgForestScatter.Ground(map,oldLists[n],old,ground);var b=PcgForestScatter.Ground(map,newLists[n],forest,ground);
                        if(id==best){report.siteOldTrees+=a.Count;report.siteNewTrees+=b.Count;}
                        if(a.Count>0)Place(before,PcgWorldForest.Detail(a,old,"Old"+id+"_"+n),old.nearMaterial);
                        if(b.Count==0)continue;
                        Place(after,PcgWorldForest.Detail(b,forest,"Grove"+id+"_"+n),forest.nearMaterial);
                        var card=PcgForestAngleCards.Build(b,"Cards"+id+"_"+n);Place(cards,card,forest.overviewMaterial);
                        if(n==best&&id==best){
                            var legacy=PcgWorldForest.Overview(b,"Legacy clipped proxy",ground);
                            report.sameDenseOldProxyBytes=PcgTerrainMeshAppearance.Payload(legacy);report.sameDenseCardsBytes=PcgTerrainMeshAppearance.Payload(card);
                            report.sameDenseOriginalTriangles=(int)legacy.GetIndexCount(0)/3;report.sameDenseCardTriangles=(int)card.GetIndexCount(0)/3;
                            var legacyGroup=Group(site,"Previous proxy (comparison only)");Place(legacyGroup,legacy,forest.overviewMaterial);legacyGroup.SetActive(false);
                        }
                    }
                    var target=ground.Centre((rz*size+size/2)*map.Cols+rx*size+size/2);
                    for(int pose=0;pose<2;pose++){
                        var dir=pose==0?new Vector3(.15f,2.8f,-.8f):new Vector3(.32f,.51f,-1);
                        cam.transform.SetPositionAndRotation(target+dir.normalized*190,Quaternion.LookRotation(-dir));cam.orthographicSize=pose==0?74:36;
                        foreach(string arm in new[]{"before","after","cards"}){
                            before.SetActive(arm=="before");after.SetActive(arm=="after");cards.SetActive(arm=="cards");
                            PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,id+"-"+pose+"-"+arm+".png"));
                        }
                    }
                    site.SetActive(false);
                }
                sites.Last().SetActive(true);AssetDatabase.SaveAssets();
                string path=Folder+"/SnowGrove.unity";if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Save failed");
                EditorSceneManager.OpenScene(path);
                if(Object.FindObjectsOfType<MeshRenderer>(true).Any(m=>!m.sharedMaterial||!m.GetComponent<MeshFilter>().sharedMesh))throw new IOException("Lost mesh/material on reopen");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"Actual full-map planting after clearance, fixed white terrain and original green trees; two saved 3x3 local sites rendered. No forest-density field recolour or world rebuild. Single-run scatter timings and geometry costs, not FPS or a drive.");
                EditorApplication.Exit(0);
                GameObject Group(GameObject parent,string n){var g=new GameObject(n);g.transform.SetParent(parent.transform,false);return g;}
                void Place(GameObject parent,Mesh mesh,Material mat){if(mesh.name=="Legacy clipped proxy")mesh.name="LegacyProxy"+best;AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");var g=Group(parent,mesh.name);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=mat;}
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static int Band(int d)=>d<=5?0:d<=10?1:d<20?2:d<40?3:d<80?4:5;
    }
}
