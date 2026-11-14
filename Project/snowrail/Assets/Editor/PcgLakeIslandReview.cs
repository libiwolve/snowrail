using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgLakeIslandReview
    {
        [Serializable] sealed class Island
        {
            public int[] cells;
            public int centerCell;
            public Vector3 position;
            public float low,high,waterLow,waterHigh,exposedHeight;
            public bool lakeBoundaryOnly,nearMeshMatches;
        }
        [Serializable] sealed class Report
        {
            public string terrainRevision,pHash;
            public Island[] islands;
        }
        public static void Run()
        {
            const string output="Library/P1LakeIslandReview";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                PcgWorldEnvironment.VerifyExisting();
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var map=profile.world.LoadMapData();var rail=profile.world.LoadFinalRail(map);
                var seen=new bool[map.Cells.Length];var queue=new Queue<int>();var islands=new List<Island>();
                for(int i=0;i<seen.Length;i++)
                {
                    if(seen[i] || map.Cells[i].HasWater)continue;
                    var ids=new List<int>();var shores=new HashSet<int>();bool edge=false;
                    queue.Enqueue(i);seen[i]=true;
                    while(queue.Count>0)
                    {
                        int id=queue.Dequeue();ids.Add(id);var cell=map.Cells[id];
                        if(cell.Neighbours.Length<6)edge=true;
                        foreach(int next in cell.Neighbours)
                        {
                            if(map.Cells[next].HasWater){shores.Add(next);continue;}
                            if(seen[next])continue;seen[next]=true;queue.Enqueue(next);
                        }
                    }
                    if(edge || ids.Count>64 || shores.Count==0)continue;
                    var center=map.Cells[ids.OrderByDescending(id=>map.Cells[id].Height).First()];
                    float waterLow=shores.Min(id=>PcgWorldTerrainGeometry.Surface(map.Cells[id]));
                    float waterHigh=shores.Max(id=>PcgWorldTerrainGeometry.Surface(map.Cells[id]));
                    int columns=Mathf.CeilToInt(map.Cols/(float)profile.chunkCells);
                    int chunk=(center.Index/map.Cols/profile.chunkCells)*columns+center.Index%map.Cols/profile.chunkCells;
                    var payload=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks/P1TerrainLocal/Terrain"+chunk.ToString("D4")+".bytes"));
                    var position=new Vector3(center.X,center.Height,center.Z);
                    islands.Add(new Island{cells=ids.OrderBy(id=>id).ToArray(),centerCell=center.Index,position=position,
                        low=ids.Min(id=>map.Cells[id].Height),high=center.Height,waterLow=waterLow,waterHigh=waterHigh,
                        exposedHeight=center.Height-waterLow,lakeBoundaryOnly=shores.All(id=>map.Cells[id].IsLake),
                        nearMeshMatches=payload.vertices.Any(v=>Vector3.Distance(v,position)<.001f)});
                }
                var report=new Report{terrainRevision=profile.world.mapSource.Revision,pHash=rail.File.pHash,islands=islands.OrderByDescending(i=>i.exposedHeight).ToArray()};
                File.WriteAllText(output+"/islands.json",JsonUtility.ToJson(report,true));
                EditorSceneManager.OpenScene(File.Exists(PcgLandmarkScene.ScenePath)?PcgLandmarkScene.ScenePath:PcgTrainJourneyScene.ScenePath);
                foreach(var island in report.islands.Take(3))PcgLandmarkScene.Capture(island.position+rail.RootOffset,"island-"+island.centerCell,output);
                File.WriteAllText(output+"/verified.txt",$"Inspected prepared map and actual persisted near meshes. Small water-surrounded dry components <=64 cells: {islands.Count}; one-cell: {islands.Count(i=>i.cells.Length==1)}; meshes matching source centers: {islands.Count(i=>i.nearMeshMatches)}.\nNo map, lake, rail or scene sources modified; these are diagnostics, not corrected terrain acceptance.");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
