using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgBiomePaletteReview
    {
        const string Folder="Assets/LocalSandboxCache/BiomePaletteReview";
        [Serializable]sealed class Report{public int chunks,trees,colouredTrees,centreChunk;public float maxPositionChange;public int[] biomeCells;public long rgbBytes,depthBytes;}
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_BIOME_PALETTE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("Fresh independent review required");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var original=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var normal=original.vegetation;
                var world=original.world;var map=world.LoadMapData();world.LoadFinalRail(map);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var p=Object.Instantiate(original);p.name="BiomePresentation";p.useBiomeGroundColors=true;
                var forest=Object.Instantiate(normal);forest.name="BiomeForest";p.vegetation=forest;
                var palette=PcgForestPaletteBake.Build(p,Folder);forest.palette=palette;
                AssetDatabase.CreateAsset(forest,Folder+"/BiomeForest.asset");AssetDatabase.CreateAsset(p,Folder+"/BiomePresentation.asset");
                var sun=new GameObject("Winter light").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.35f;sun.transform.rotation=Quaternion.Euler(34,-46,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.39f,.42f);
                var material=PcgForestViewAtlas.Bake(forest,Folder);p.groundForestOverviewMaterial=material;
                forest.overviewMaterial=material;EditorUtility.SetDirty(p);EditorUtility.SetDirty(forest);
                var surfaceProfile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(PcgNaturalWaterWorld.Folder+"/NaturalWaterSurface.asset");
                p.sharedSurface=surfaceProfile;EditorUtility.SetDirty(p);
                var surface=new MapProtectedSurface(map,surfaceProfile);
                int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size),rows=Mathf.CeilToInt(map.Rows/(float)size);
                var warm=new int[cols*rows];var green=new int[warm.Length];var counts=new int[palette.source.rules.Length];
                foreach(var cell in map.Cells){
                    if(cell.Biome>=0)counts[cell.Biome]++;
                    if(cell.HasWater||cell.Forest<.4f)continue;int chunk=cell.Index/map.Cols/size*cols+cell.Index%map.Cols/size;
                    var rule=palette.source.RuleOf(cell.Biome);
                    if(rule==null||rule.treeDensity<=0||rule.steamPerCell>0)continue;
                    if(rule.useTreeColor)warm[chunk]++;else green[chunk]++;
                }
                int best=-1;float score=-1;
                for(int r=2;r<rows-2;r++)for(int c=2;c<cols-2;c++){
                    int w=0,g=0;for(int dr=-1;dr<=1;dr++)for(int dc=-1;dc<=1;dc++){w+=warm[(r+dr)*cols+c+dc];g+=green[(r+dr)*cols+c+dc];}
                    float value=Mathf.Min(w,g)*2+Mathf.Min(300,warm[r*cols+c]);
                    if(w>150&&g>150&&value>score){score=value;best=r*cols+c;}
                }
                if(best<0)throw new Exception("No mixed woodland from actual data");
                var report=new Report{centreChunk=best,biomeCells=counts};
                PcgForestMaterialContract.Validate(forest,material,true);
                report.rgbBytes=PcgForestMaterialContract.TextureBytes((Texture2DArray)material.GetTexture("_Views"),4);
                report.depthBytes=PcgForestMaterialContract.TextureBytes((Texture2DArray)material.GetTexture("_Depths"),1);
                var oldLand=new GameObject("Original ground");var land=new GameObject("Biome ground");var oldTrees=new GameObject("Original near trees");
                var newTrees=new GameObject("Biome near trees");var distant=new GameObject("Biome distant trees");
                var allTrees=new List<PcgForestTree>();int rz=best/cols,rx=best%cols;
                for(int r=rz-1;r<=rz+1;r++)for(int c=rx-1;c<=rx+1;c++){
                    int id=r*cols+c,x=c*size,z=r*size;report.chunks++;
                    var mesh=PcgProtectedTerrainGeometry.Detail(surface,x,z,size,map.MinHeight-2,"BiomeGround"+id);
                    var prior=Object.Instantiate(mesh);prior.name="OriginalGround"+id;
                    PcgTerrainMeshAppearance.Apply(prior,map,original);PcgTerrainMeshAppearance.Apply(mesh,map,p);
                    PcgTerrainMeshAppearance.Compact(prior);PcgTerrainMeshAppearance.Compact(mesh);
                    Place(oldLand,prior,p.terrainMaterial);Place(land,mesh,p.terrainMaterial);
                    var before=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,world.settings.biome,normal,x,z,size,size),normal);
                    var after=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,world.settings.biome,forest,x,z,size,size),forest);
                    if(before.Count!=after.Count)throw new Exception("Palette changed ecological count");
                    for(int i=0;i<after.Count;i++){
                        if(before[i].cellId!=after[i].cellId||before[i].variant!=after[i].variant||before[i].height!=after[i].height||before[i].position!=after[i].position)throw new Exception("Palette changed tree geometry");
                        if(after[i].palette>0)report.colouredTrees++;
                    }
                    before=PcgForestScatter.Ground(map,before,normal,surface);after=PcgForestScatter.Ground(map,after,forest,surface);
                    for(int i=0;i<after.Count;i++)report.maxPositionChange=Mathf.Max(report.maxPositionChange,Vector3.Distance(before[i].position,after[i].position));
                    if(after.Count==0)continue;
                    report.trees+=after.Count;allTrees.AddRange(after);
                    Place(oldTrees,PcgWorldForest.Detail(before,normal,"OldTrees"+id),normal.nearMaterial);
                    Place(newTrees,PcgWorldForest.Detail(after,forest,"BiomeTrees"+id),forest.nearMaterial);
                    var proxy=PcgWorldForest.Overview(after,"BiomeFar"+id,surface);
                    var encoded=proxy.colors32.Select(v=>255-v.b).Distinct().OrderBy(v=>v).ToArray();
                    var selected=after.Select(v=>v.palette).Distinct().OrderBy(v=>v).ToArray();
                    if(!encoded.SequenceEqual(selected))throw new Exception("Near/far palette index mismatch");
                    Place(distant,proxy,material);
                }
                if(report.colouredTrees<20||report.maxPositionChange>0)throw new Exception("No visible unchanged coloured forest");
                var camera=new GameObject("Palette comparison camera").AddComponent<Camera>();camera.orthographic=true;camera.aspect=16f/9;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.56f,.66f,.73f);camera.nearClipPlane=.1f;camera.farClipPlane=950;
                var centre=surface.Centre((rz*size+size/2)*map.Cols+rx*size+size/2);
                var coloredCentre=allTrees.Where(t=>t.palette>0).OrderBy(t=>Vector3.Distance(t.position,centre)).First().position;
                var arms=new[]{"old","near","far","terrain"};
                var groups=new[]{oldLand,land,oldTrees,newTrees,distant};
                for(int pose=0;pose<3;pose++){
                    var focus=pose==0?centre:coloredCentre;
                    var eye=new Vector3(.25f,pose==2?1f:2.4f,-1).normalized;
                    camera.transform.SetPositionAndRotation(focus+eye*180,Quaternion.LookRotation(-eye));camera.orthographicSize=pose==0?71:pose==1?24:16;
                    foreach(var arm in arms){
                        oldLand.SetActive(arm=="old");land.SetActive(arm!="old");
                        oldTrees.SetActive(arm=="old");newTrees.SetActive(arm=="near");distant.SetActive(arm=="far");
                        PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,arm+"-"+pose+".png"));
                    }
                }
                oldLand.SetActive(false);oldTrees.SetActive(false);land.SetActive(true);newTrees.SetActive(false);distant.SetActive(true);
                if(ShaderUtil.ShaderHasError(material.shader))throw new Exception("Forest shader failed");
                AssetDatabase.SaveAssets();string scenePath=Folder+"/BiomeWoodland.unity";
                if(!EditorSceneManager.SaveScene(scene,scenePath))throw new IOException("Cannot save");
                EditorSceneManager.OpenScene(scenePath);
                var sources=Object.FindObjectsOfType<MeshRenderer>(true);
                if(sources.Any(m=>!m.sharedMaterial||!m.GetComponent<MeshFilter>().sharedMesh))throw new Exception("Missing saved component");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"Reopened {scenePath}. Actual mixed forest region {best}; {report.trees} identical trees, {report.colouredTrees} biome-coloured; palette indexes match near/far, roots/count/height unchanged. Ground reads original biome rule colors. Normal source assets unchanged. Static photos; no performance or journey claim.");EditorApplication.Exit(0);
                void Place(GameObject parent,Mesh mesh,Material mat){
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");var holder=new GameObject(mesh.name);holder.transform.SetParent(parent.transform,false);holder.AddComponent<MeshFilter>().sharedMesh=mesh;holder.AddComponent<MeshRenderer>().sharedMaterial=mat;
                }
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
