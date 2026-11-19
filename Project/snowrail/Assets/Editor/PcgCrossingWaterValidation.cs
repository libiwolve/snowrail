using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Checks published engineering intervals against actual prepared water and rendered terrain sampling.</summary>
    public static class PcgCrossingWaterValidation
    {
        [Serializable] sealed class FileData { public Publication publish;public Entry[] crossings; }
        [Serializable] sealed class Publication {public string pHash,mapRevision,curveFile;public int crossings;}
        [Serializable] sealed class Entry {public string kind;public float sStart,sEnd;public float waterSurfaceY=float.NaN;public int[] lakeCells;}
        public static void Run()
        {
            const string output="Library/P1CrossingWater";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new Exception("Use the independent validation project.");
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var world=profile.world;var map=world.LoadMapData();var rail=world.LoadFinalRail(map);
                var layout=world.settings.layoutSource as PcgJsonLayoutSource;
                if(!layout)throw new Exception("Explicit JSON layout input required.");
                string input=Path.Combine(Application.streamingAssetsPath,layout.railwayFile);
                var file=JsonUtility.FromJson<FileData>(File.ReadAllText(input));
                if(file?.publish==null || file.crossings==null || file.publish.pHash!=rail.File.pHash ||
                    file.publish.mapRevision!=world.mapSource.Revision || file.publish.curveFile!=world.curveFile || file.publish.crossings!=file.crossings.Length)
                    throw new Exception("Engineering package does not match actual final rail and terrain.");
                File.Copy(input,output+"/input-rail.json",true);
                var report=new StringBuilder();int badCells=0,badHeights=0;
                for(int i=0;i<file.crossings.Length;i++)
                {
                    var entry=file.crossings[i];if(entry.sStart<0 || entry.sEnd<=entry.sStart || entry.sEnd>rail.Curves[0].length+.01f)throw new Exception("Invalid engineering interval "+i);
                    var ids=(entry.lakeCells??new int[0]).Distinct().ToArray();
                    foreach(int id in ids)
                    {
                        if(id<0 || id>=map.Cells.Length || !map.Cells[id].IsLake){badCells++;continue;}
                        float actual=map.Cells[id].LakeSurface+rail.RootOffset.y;
                        if(float.IsNaN(entry.waterSurfaceY) || Mathf.Abs(actual-entry.waterSurfaceY)>.01f)badHeights++;
                        report.AppendLine($"crossing={i}; lakeCell={id}; declaredWater={entry.waterSurfaceY:F4}; preparedWater={actual:F4}; ground={map.Cells[id].Height:F4}");
                    }
                }
                // Same nearest-cell helper used by the rendered terrain overview; no new water generator.
                var query=typeof(PcgWorldTerrainGeometry).GetMethod("CellAt",BindingFlags.Static|BindingFlags.NonPublic);
                if(query==null)throw new Exception("Terrain sampling API changed.");
                var curve=rail.Curves[0];var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2]);
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                int water=0,uncovered=0,samples=0;float gapStart=-1;var gaps=new StringBuilder();
                using(var writer=new StreamWriter(output+"/samples.csv"))
                {
                    writer.WriteLine("s,side,cell,isLake,hasWater,groundY,surfaceY,railTopY,crossing");
                    for(float s=0;s<=spline.Length;s+=.25f)
                    {
                        var center=spline.PositionAt(s);var forward=spline.PositionAt(spline.Clamp(s+.1f))-spline.PositionAt(spline.Clamp(s-.1f));forward.y=0;
                        var side=Vector3.Cross(Vector3.up,forward.normalized)*profile.railSurface.HalfWidth;
                        bool missed=false;
                        foreach(int sign in new[]{-1,0,1})
                        {
                            var position=center+sign*side-rail.RootOffset;
                            var cell=(MapCell)query.Invoke(null,new object[]{map,position.x,position.z});
                            int crossing=Array.FindIndex(file.crossings,c=>s>=c.sStart-.05f && s<=c.sEnd+.05f);
                            if(cell.HasWater){water++;if(crossing<0){uncovered++;missed=true;}}
                            float surface=PcgWorldTerrainGeometry.Surface(cell)+rail.RootOffset.y;
                            writer.WriteLine(string.Join(",",new[]{(double)s,sign,cell.Index,cell.IsLake?1:0,cell.HasWater?1:0,cell.Height+rail.RootOffset.y,surface,center.y+rail.RailTopOffset,crossing}.Select(v=>v.ToString("F5",CultureInfo.InvariantCulture))));samples++;
                        }
                        if(missed && gapStart<0)gapStart=s;
                        if(!missed && gapStart>=0){gaps.AppendLine($"Uncovered water s={gapStart:F2}..{s-.25f:F2}");gapStart=-1;}
                    }
                    if(gapStart>=0)gaps.AppendLine($"Uncovered water s={gapStart:F2}..{spline.Length:F2}");
                }
                File.WriteAllText(output+"/water-heights.txt",report.ToString());File.WriteAllText(output+"/uncovered-intervals.txt",gaps.ToString());
                File.WriteAllText(output+"/verified.txt",$"Published crossings={file.crossings.Length}\nSamples={samples}\nActualWaterSamples={water}\nWaterOutsideDeclaredIntervals={uncovered}\nDeclaredLakeCellsNotLake={badCells}\nPreparedWaterHeightMismatches={badHeights}\n"+
                    (uncovered==0 && badCells==0 && badHeights==0?"PASS: sampled rendered footprint and prepared water match declarations.":"NOT ACCEPTED: publication identity passed, but actual prepared water/coverage differs; see evidence before building supports."));
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
