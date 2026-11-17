using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Exports the existing prepared world for data-side mine siting; does not generate new deposits.
    public static class WinterResourceExport
    {
        [Serializable] sealed class Site
        {
            public string name;public int cell,resources,packedAmount;public float x,z;public int[] amounts;
        }
        [Serializable] sealed class Manifest
        {
            public int schema=1,cols,rows,cells;
            public string revision,curveHash,stationHash,resourcesSha256,amountsSha256,inputDigest;
            public string[] resourceIds;
            public string encoding="Signed int32 little-endian, one value per cell, index=row*cols+column. Resources bit i uses resourceIds[i]. packedAmount stores four bits per resource for indices 0..7; higher indices have no packed amount.";
            public string scope="Existing baseline prepared by PcgWorldRecipe.LoadMapData; no candidate height overlay and no ecology/resource recalculation on raised mountains. Data-side siting input, not mining access or excavation approval.";
            public Site[] requestedSites;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                Directory.CreateDirectory(output);
                if(File.Exists(Path.Combine(output,"manifest.json")))throw new IOException("已有资源导出保留，请使用新的输出目录。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterSettledStations/Presentation.asset");
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var fingerprint=PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null);
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    if(map.ResourceIds.Length==0)throw new InvalidOperationException("当前世界没有已准备的资源映射。");
                    string masks=Path.Combine(output,"resources.i32le"),amounts=Path.Combine(output,"resource-amounts.i32le");
                    using(var bits=new BinaryWriter(new FileStream(masks,FileMode.CreateNew)))
                    using(var abundance=new BinaryWriter(new FileStream(amounts,FileMode.CreateNew)))
                        foreach(var cell in map.Cells){bits.Write(cell.Resources);abundance.Write(cell.ResourceAmount);}
                    var sites=new[]{("M2",363386),("M4",96949),("M5",436627)}.Select(s=>
                    {
                        var cell=map.Cells[s.Item2];return new Site{name=s.Item1,cell=cell.Index,x=cell.X,z=cell.Z,resources=cell.Resources,
                            packedAmount=cell.ResourceAmount,amounts=Enumerable.Range(0,map.ResourceIds.Length).Select(i=>PcgResource.AmountOf(cell,i)).ToArray()};
                    }).ToArray();
                    // Read the entire export back against the actual prepared objects, not a duplicate generator.
                    using(var bits=new BinaryReader(File.OpenRead(masks)))using(var abundance=new BinaryReader(File.OpenRead(amounts)))
                        foreach(var cell in map.Cells)if(bits.ReadInt32()!=cell.Resources||abundance.ReadInt32()!=cell.ResourceAmount)
                            throw new IOException("资源导出与内存地图不一致。");
                    PcgGenerationFingerprint.RequireSame(fingerprint,PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null));
                    PcgGenerationFingerprint.SaveNew(Path.Combine(output,"inputs.json"),fingerprint);
                    var manifest=new Manifest{cols=map.Cols,rows=map.Rows,cells=map.Cells.Length,revision=p.world.mapSource.Revision,
                        curveHash=rail.File.pHash,stationHash=stations.SourceHash,resourceIds=map.ResourceIds,requestedSites=sites,
                        resourcesSha256=PcgGenerationFingerprint.HashFile(masks),amountsSha256=PcgGenerationFingerprint.HashFile(amounts),inputDigest=fingerprint.digest};
                    File.WriteAllText(Path.Combine(output,"manifest.json"),JsonUtility.ToJson(manifest,true));
                    File.WriteAllText(Path.Combine(output,"complete.txt"),"All resource masks and packed amounts read back against prepared MapCell values. No scene or data source edited. Baseline only, not re-evaluated mountain ecology.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
