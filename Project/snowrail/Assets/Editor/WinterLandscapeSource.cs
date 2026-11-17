using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterLandscapeSource
    {
        public const string Folder="Assets/Art/WinterUnifiedSource";
        public const string Presentation=Folder+"/Presentation.asset";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Report
        {public int coveredCells,oldInside,newInside,outside,changedCells,deterministicChunks;public bool sourceIntegrity,wrongVersionRejected,terrainProtectionValidated;public string scope="Source recipe and ecological candidate verification only; full cold generation and driving remain pending.";}
        public static void InstallAndCheck()
        {
            try
            {
                if(Directory.Exists(Folder))throw new IOException("保留已有统一源配置，请勿覆盖。");
                Directory.CreateDirectory(Folder+"/Inputs");
                File.Copy("Assets/LocalWinterRangeForestV04bSnow/delta.csv",Folder+"/Inputs/delta.csv");
                string ecology="Assets/StreamingAssets/forest-suitability-v01/";
                File.Copy(ecology+"manifest.json",Folder+"/Inputs/ecology.json");
                File.Copy(ecology+"suitability.f32le",Folder+"/Inputs/suitability.bytes");
                File.Copy(ecology+"coverage.u8",Folder+"/Inputs/coverage.bytes");
                AssetDatabase.Refresh();
                var landscape=ScriptableObject.CreateInstance<PcgLandscapeProfile>();
                landscape.deltaCsv=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/delta.csv");landscape.ecologyManifest=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/ecology.json");
                landscape.suitabilityBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/suitability.bytes");landscape.coverageBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/coverage.bytes");
                AssetDatabase.CreateAsset(landscape,Folder+"/Landscape.asset");
                var p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterMountainSnow/Presentation.asset"));p.landscape=landscape;
                AssetDatabase.CreateAsset(p,Presentation);AssetDatabase.SaveAssets();
                if(AssetDatabase.GetDependencies(Presentation,true).Any(path=>path.StartsWith("Assets/Local",StringComparison.Ordinal)))throw new Exception("统一源配方仍依赖本地生成缓存。");
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    var data=landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var report=new Report{coveredCells=data.Delta.Count,sourceIntegrity=true};
                    try{landscape.Read(map,p.world.mapSource.Revision+"-wrong",rail.File.pHash,stations.SourceHash);}catch(InvalidDataException){report.wrongVersionRejected=true;}
                    if(!report.wrongVersionRejected)throw new Exception("错误世界版本未拒绝。");
                    // Constructor rejects any overlay entry that alters water/rail/settlement protection.
                    var surface=new MapProtectedSurface(map,p.sharedSurface,data.Delta);report.terrainProtectionValidated=true;
                    int size=p.chunkCells;
                    for(int row=0;row<map.Rows;row+=size)for(int col=0;col<map.Cols;col+=size)
                    {
                        var before=PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,col,row,size,size);
                        var after=PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,col,row,size,size,data);
                        var outsideBefore=before.Where(t=>!data.Covers(t.cellId)).ToArray();var outsideAfter=after.Where(t=>!data.Covers(t.cellId)).ToArray();
                        if(!outsideBefore.SequenceEqual(outsideAfter))throw new Exception("山系外既有森林发生变化。");
                        report.outside+=outsideAfter.Length;report.oldInside+=before.Count(t=>data.Covers(t.cellId));report.newInside+=after.Count(t=>data.Covers(t.cellId));
                        bool covers=false;for(int r=row;r<Math.Min(map.Rows,row+size)&&!covers;r++)for(int c=col;c<Math.Min(map.Cols,col+size);c++)if(data.Covers(r*map.Cols+c)){covers=true;break;}
                        if(covers)
                        {
                            if(!after.SequenceEqual(PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,col,row,size,size,data)))throw new Exception("适生森林不确定。");
                            report.deterministicChunks++;
                            var a=before.GroupBy(t=>t.cellId).ToDictionary(g=>g.Key,g=>g.Count());var b=after.GroupBy(t=>t.cellId).ToDictionary(g=>g.Key,g=>g.Count());
                            foreach(int id in a.Keys.Union(b.Keys))if((a.TryGetValue(id,out int x)?x:0)!=(b.TryGetValue(id,out int y)?y:0))report.changedCells++;
                        }
                    }
                    if(report.changedCells==0)throw new Exception("山系适生未改变任何森林候选。");
                    File.WriteAllText(Path.Combine(Output,"source-check.json"),JsonUtility.ToJson(report,true));
                    File.WriteAllText(Path.Combine(Output,"ready.txt"),Presentation+" references portable immutable delta/ecology inputs; PcgSourceWorldBuilder consumes landscape for terrain, forest and landmark clearance. Existing scene recipes unchanged. Additional settlement/mine occupancy and runtime world publication remain pending.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
