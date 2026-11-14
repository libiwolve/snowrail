using System;using System.IO;using UnityEngine;using UnityEditor;using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools{
 public static class WinterPassBaseline{
    [Serializable]sealed class Info{ public string revision,curveHash,stationHash,curveFile,stationFile,flagsHash,heightHash;public int cols,rows;public Vector3 origin;public float railCentreThreshold;public int[] counts; }
    public static void Run(){string dir=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");try{
        var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset");if(!p)throw new Exception("缺少V05源");
        using(var hold=new PcgGenerationAssetLease(p)){
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var s=new MapProtectedSurface(map,p.sharedSurface);var clear=p.world.settings.clearance;
            var info=new Info{revision=p.world.mapSource.Revision,curveHash=rail.File.pHash,stationHash=stations.SourceHash,curveFile=p.world.curveFile,stationFile=p.world.stationFile,cols=map.Cols,rows=map.Rows,origin=rail.RootOffset,counts=new int[6]};
            info.railCentreThreshold=clear.trackHalfWidth+clear.lowPlantMargin+map.CellW/Mathf.Sqrt(3)+p.sharedSurface.extraProtectionMargin;
            var fp=Path.Combine(dir,"cell-flags.u8");var hp=Path.Combine(dir,"surface-centres.f32le");
            using(var flags=new BinaryWriter(new FileStream(fp,FileMode.CreateNew)))using(var heights=new BinaryWriter(new FileStream(hp,FileMode.CreateNew))){
                for(int i=0;i<map.Cells.Length;i++){var c=map.Cells[i];if(c.Index!=i)throw new Exception("不稳定格序");
                    bool railBand=map.Placement.RailDistance(c.X,c.Z,info.railCentreThreshold)<info.railCentreThreshold;
                    int value=(s.IsProtected(i)?1:0)|(c.HasWater?2:0)|(c.IsLake?4:0)|(map.Layout.IsSettlementCell(i)?8:0)|(railBand?16:0);
                    for(int b=0;b<5;b++)if((value&(1<<b))!=0)info.counts[b]++;if(value!=0)info.counts[5]++;
                    float y=s.Centre(i).y;if(float.IsInfinity(y)||float.IsNaN(y))throw new Exception("地表高度异常");
                    flags.Write((byte)value);heights.Write(y);
                }
            }
            info.flagsHash=PcgGenerationFingerprint.HashFile(fp);info.heightHash=PcgGenerationFingerprint.HashFile(hp);
            File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonUtility.ToJson(info,true));
        }EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
 }
}
