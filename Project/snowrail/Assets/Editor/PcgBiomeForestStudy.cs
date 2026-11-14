using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgBiomeForestStudy
    {
        static bool Templates=>Environment.GetEnvironmentVariable("P1_TREE_TEMPLATES")=="1";
        public static string Folder=>"Assets/LocalSandboxCache/"+(Environment.GetEnvironmentVariable("P1_BIOME_STUDY_NAME")??(Templates?"WinterTreeTemplates":"SnowBiomeForest"));
        public static string ProfilePath=>Folder+"/Presentation.asset";
        static string Output=>Environment.GetEnvironmentVariable("P1_SNOW_BIOMES");
        public static void Run(){
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(Output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("New isolated biome forest study required");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/RainForestArt/RainLandscape.asset"));
                var f=Object.Instantiate(p.vegetation);p.vegetation=f;f.colorVariation=new Vector2(.12f,.035f);
                AssetDatabase.CreateAsset(f,Folder+"/Forest.asset");AssetDatabase.CreateAsset(p,ProfilePath);
                f.palette=Templates?PcgWinterTreeKit.Build(p,Folder):PcgBiomeForestShapes.Build(p,Folder);
                var sun=new GameObject("Winter sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(35,-35,0);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.72f,.78f);
                if(Templates)PcgWinterTreeKit.Showcase(p,Output);
                File.WriteAllText(Path.Combine(Output,"progress.txt"),"Baking existing biome shapes and matching distant trees");
                var material=PcgForestViewAtlas.Bake(f,Folder);f.overviewMaterial=material;p.groundForestOverviewMaterial=material;
                EditorUtility.SetDirty(p);EditorUtility.SetDirty(f);AssetDatabase.SaveAssets();PcgForestMaterialContract.Validate(f,material,true);
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var ground=new MapProtectedSurface(map,p.sharedSurface);
                var poles=PcgTracksideLineArt.Plan(map,ground,rail,p.tracksideLine);
                var all=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,f,0,0,map.Cols,map.Rows),f);
                int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size),rows=Mathf.CeilToInt(map.Rows/(float)size);
                int Chunk(PcgForestTree t)=>t.cellId/map.Cols/size*cols+t.cellId%map.Cols/size;
                var groups=all.GroupBy(Chunk).ToDictionary(g=>g.Key,g=>g.ToList());
                var camera=new GameObject("Biome camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=32;camera.aspect=16f/9;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);camera.nearClipPlane=.1f;camera.farClipPlane=1500;
                var summaries=new List<string>();GameObject previous=null;
                foreach(int biome in new[]{4,5,6,7,8,9}){
                    var available=all.Where(t=>map.Cells[t.cellId].Biome==biome).ToList();if(available.Count==0)continue;
                    int best=available.GroupBy(Chunk).OrderByDescending(g=>g.Count()).First().Key;
                    if(previous)previous.SetActive(false);
                    var root=new GameObject(p.world.settings.biome.RuleOf(biome).name);previous=root;
                    var nearRoot=new GameObject("近景树");nearRoot.transform.SetParent(root.transform,false);
                    var farRoot=new GameObject("远景树");farRoot.transform.SetParent(root.transform,false);
                    var selected=new List<PcgForestTree>();
                    for(int r=Mathf.Max(0,best/cols-1);r<=Mathf.Min(rows-1,best/cols+1);r++)for(int c=Mathf.Max(0,best%cols-1);c<=Mathf.Min(cols-1,best%cols+1);c++){
                        string key="B"+biome+"Chunk"+(r*cols+c);
                        var mesh=PcgProtectedTerrainGeometry.Detail(ground,c*size,r*size,size,map.MinHeight-2,key+"Land");
                        PcgTerrainMeshAppearance.Apply(mesh,map,p);PcgTerrainMeshAppearance.Compact(mesh);Place(root,mesh,p.terrainMaterial);
                        if(!groups.TryGetValue(r*cols+c,out var raw))continue;
                        var trees=PcgForestScatter.Ground(map,raw,f,ground).Where(t=>PcgTracksideLineArt.ClearsTree(t,poles)).ToList();
                        if(trees.Count==0)continue;selected.AddRange(trees);
                        Place(nearRoot,PcgWorldForest.Detail(trees,f,key+"Near"),f.nearMaterial);
                        Place(farRoot,PcgForestAngleCards.Build(trees,key+"Far"),material);
                    }
                    var central=selected.Where(t=>map.Cells[t.cellId].Biome==biome&&Chunk(t)==best).ToList();
                    var focus=central.Aggregate(Vector3.zero,(a,t)=>a+t.position)/central.Count;
                    var offset=new Vector3(12,37,-45);camera.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                    nearRoot.SetActive(true);farRoot.SetActive(false);PcgShoreSurfaceReview.Capture(camera,Path.Combine(Output,"biome-"+biome+"-near.png"));
                    nearRoot.SetActive(false);farRoot.SetActive(true);PcgShoreSurfaceReview.Capture(camera,Path.Combine(Output,"biome-"+biome+"-far.png"));
                    nearRoot.SetActive(true);farRoot.SetActive(false);
                    summaries.Add(biome+" "+root.name+": real chunk "+best+", "+selected.Count+" trees, "+selected.Count(t=>map.Cells[t.cellId].Biome==biome)+" target biome; unique fixed tint "+selected.Select(t=>t.colorJitter).Distinct().Count());
                    File.WriteAllLines(Path.Combine(Output,"progress.txt"),summaries);
                }
                if(!EditorSceneManager.SaveScene(scene,Folder+"/SnowBiomes.unity"))throw new IOException("Cannot save biome study");
                File.WriteAllLines(Path.Combine(Output,"saved.txt"),summaries.Concat(new[]{"Actual map biome patches; static near/far pictures, no driving or performance claim. White ground, original biome density/height/crown/shape/mixing, deterministic per-tree tint. Palette geometry depth captured per entry."}));
                AssetDatabase.SaveAssets();EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Place(GameObject parent,Mesh mesh,Material material){
            AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");var go=new GameObject(mesh.name);go.transform.SetParent(parent.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
    }
}
