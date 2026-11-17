using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PeachBasinViews
    {
        [MenuItem("Snowrail/查看桃花源粮运山口",false,4)]
        public static void Capture()
        {
            const string folder="Assets/LocalWinterFoodWorldV01/";
            string scene=EditorSceneManager.GetActiveScene().path;
            if(Application.isPlaying||!scene.StartsWith(folder,StringComparison.Ordinal))
                throw new InvalidOperationException("请先在编辑模式打开当前长途沙盘。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/peach-pass");Directory.CreateDirectory(output);
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
            if(!boot||boot.landscape!=recipe.landscape||boot.places!=recipe.places)throw new InvalidOperationException("打开的不是当前粮运世界。");
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            var swaps=new List<(MeshFilter filter,Mesh old,Mesh made)>();var candidateGround=new HashSet<MapStreamChunk>();
            var forest=new Dictionary<MapStreamChunk,MapForestFile>();
            var cameraObject=new GameObject("山口观察镜头"){hideFlags=HideFlags.HideAndDontSave};
            var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var map=recipe.world.LoadMapData();var rail=recipe.world.LoadFinalRail(map);var stations=recipe.world.LoadStations(map,rail);
                var landscape=recipe.landscape.Read(map,recipe.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var branch=recipe.branches.Single();var route=branch.Read(rail);
                var track=new TrainRailSpline(PcgBranchPresentation.Points(route.curve),route.step,1,0,0,0);
                var farm=branch.destination.position+recipe.world.mapSource.RootOffset;
                var surface=PeachBasinSurface.Prepare(recipe,map,landscape,output,out var tiles);
                void Shot(string name,float arc,float turn,MapStreamChunk[] visible){
                    var eye=track.PositionAt(arc)+Vector3.up*2.6f;
                    var forward=(track.PositionAt(Mathf.Max(0,arc-8))-track.PositionAt(arc)).normalized;
                    var look=Vector3.Slerp(forward,(farm+Vector3.up*2.4f-eye).normalized,turn);
                    WinterTeamViews.Close(camera,visible,name,eye,eye+look*20,62,forest);
                }
                Shot("approach-original",326,.33f,chunks);
                int size=recipe.chunkCells,cols=(map.Cols+size-1)/size;
                float floor=map.MinHeight-recipe.world.settings.terrain.skirtDepth;
                foreach(var c in chunks){
                    bool ground=c.relativeFile.Contains("/Terrain/");
                    if(!ground&&!c.forestInstances)continue;
                    if(!int.TryParse(c.name.Substring(ground?7:6),out int tile)||!tiles.Contains(tile))continue;
                    Mesh m;
                    if(ground){
                        int x=tile%cols*size,z=tile/cols*size;
                        var halo=PcgProtectedTerrainGeometry.Detail(surface,Mathf.Max(0,x-2),Mathf.Max(0,z-2),size+4,floor,"rim normals");
                        PcgTerrainNormalField normals;
                        try{normals=new PcgTerrainNormalField(new[]{halo});}finally{Object.DestroyImmediate(halo);}
                        m=PcgProtectedTerrainGeometry.Detail(surface,x,z,size,floor,c.name);
                        try{PcgTerrainMeshAppearance.Apply(m,map,recipe,normals);normals.Apply(m);}catch{Object.DestroyImmediate(m);throw;}
                        candidateGround.Add(c);
                    }else{
                        var data=MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile),48L<<20,c.forestInstances.revision);
                        data.trees=PcgForestScatter.Ground(map,data.trees,recipe.vegetation,surface).ToArray();
                        forest.Add(c,data);m=PcgForestAngleCards.Build(data.trees,c.name);
                    }
                    var filter=c.overview.GetComponent<MeshFilter>();swaps.Add((filter,filter.sharedMesh,m));filter.sharedMesh=m;
                }
                if(candidateGround.Count!=tiles.Count)throw new InvalidDataException("可见地形未覆盖全部山口分块。");
                var remaining=chunks.Where(c=>!candidateGround.Contains(c)).ToArray();
                Shot("01-approach",326,.33f,remaining);
                Shot("02-turn",225,.66f,remaining);
                Shot("03-arrival",24,.82f,remaining);
                WinterTeamViews.Close(camera,remaining,"04-basin",farm+new Vector3(165,180,-240),farm,58,forest);
                File.WriteAllText(Path.Combine(output,"capture.txt"),scene+"; protected V07, actual curve-10 rail + 2.6m, arcs 326/225/24m inbound. Actual agriculture prefab. Terrain tiles "+candidateGround.Count+", regrounded forest tiles "+forest.Count+". Editor shots; no saved gameplay state change.");
                Debug.Log("桃花源粮运山口实景："+output);
            }catch(Exception e){File.WriteAllText(Path.Combine(output,"capture-error.txt"),e.ToString());throw;}
            finally{
                foreach(var entry in swaps){entry.filter.sharedMesh=entry.old;Object.DestroyImmediate(entry.made);}
                Object.DestroyImmediate(cameraObject);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);
            }
        }
    }
}
