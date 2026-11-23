using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only audit of unsigned crossing candidates against the prepared, published world.</summary>
    public static class PcgCrossingCandidateValidation
    {
        static string Output="Library/P1CrossingCandidate";
        const float Step=.125f;
        [Serializable] public sealed class Candidate {public Entry[] crossings;}
        [Serializable] public sealed class Entry {public string kind;public float sStart,sEnd,deckHalfWidth;}
        [Serializable] public sealed class WetRun {public float start,end;public int samples;}
        [Serializable] public sealed class Bank
        {
            public int crossing;public string end;public float s,nearestDryS=-1,minGap=float.PositiveInfinity,maxGap=float.NegativeInfinity;
            public int wetSamples,wetFootprintSamples;public int[] cells,footprintCells,wetFootprintCells;
        }
        [Serializable] public sealed class Report
        {
            public string candidateSha256,pHash,terrainRevision,status;
            public float step,deckHalfWidth,minDeckClearance=float.PositiveInfinity,maxDryRailGap;
            public int samples,wetSamples,uncoveredWetSamples,deckIntersections;
            public WetRun[] uncovered;public Bank[] banks;
        }
        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();int destination=Array.IndexOf(args,"-crossingOutput");
            Output=destination>=0?args[destination+1]:"Library/P1CrossingCandidate";
            Directory.CreateDirectory(Output);
            try
            {
                if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new InvalidOperationException("Use the independent validation project.");
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var engineering=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);engineering.Validate();
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                int source=Array.IndexOf(args,"-crossingCandidate");
                string path=source>=0?Path.GetFullPath(args[source+1]):Path.Combine(Application.streamingAssetsPath,"long_rail_p1_crossings_v2.json");
                var bytes=File.ReadAllBytes(path);var candidate=JsonUtility.FromJson<Candidate>(System.Text.Encoding.UTF8.GetString(bytes));
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                var report=new Report{pHash=rail.File.pHash,terrainRevision=world.world.mapSource.Revision,step=Step,deckHalfWidth=engineering.deckHalfWidth};
                using(var sha=SHA256.Create())report.candidateSha256=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                foreach(var entry in candidate.crossings)
                    if(entry.sStart<0 || entry.sEnd<=entry.sStart || entry.sEnd>spline.Length || Mathf.Abs(entry.deckHalfWidth-engineering.deckHalfWidth)>.0001f)
                        throw new Exception("Candidate interval/width is invalid.");
                var gaps=new List<WetRun>();WetRun run=null;
                using(var rows=new StreamWriter(Output+"/samples.csv"))
                {
                    rows.WriteLine("s,lateral,cell,water,rawHeight,preparedSurface,railTop,deckTop,crossing");
                    for(int i=0;i<=Mathf.CeilToInt(spline.Length/Step);i++)
                    {
                        float s=Mathf.Min(i*Step,spline.Length);var center=spline.PositionAt(s);var side=PcgBridgeGeometry.Side(spline,s);
                        float railTop=center.y+rail.RailTopOffset;
                        float deckTop=railTop-engineering.railSurface.railHeight-engineering.railSurface.sleeperHeight;
                        int crossing=Array.FindIndex(candidate.crossings,e=>s>=e.sStart&&s<=e.sEnd);bool uncovered=false;
                        for(int j=-4;j<=4;j++)
                        {
                            float lateral=engineering.deckHalfWidth*j/4f;var point=center+side*lateral;
                            var cell=PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z);float surface=PcgWorldTerrainGeometry.Surface(cell);
                            report.samples++;
                            if(cell.HasWater){report.wetSamples++;if(crossing<0){report.uncoveredWetSamples++;uncovered=true;}}
                            else report.maxDryRailGap=Mathf.Max(report.maxDryRailGap,deckTop-surface);
                            if(crossing>=0)
                            {
                                report.minDeckClearance=Mathf.Min(report.minDeckClearance,deckTop-surface);
                                if(deckTop<surface-.01f)report.deckIntersections++;
                            }
                            rows.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0:F4},{1:F4},{2},{3},{4:F5},{5:F5},{6:F5},{7:F5},{8}",s,lateral,cell.Index,cell.HasWater,cell.Height,surface,railTop,deckTop,crossing));
                        }
                        if(uncovered){if(run==null){run=new WetRun{start=s};gaps.Add(run);}run.end=s;run.samples++;}else run=null;
                    }
                }
                var banks=new List<Bank>();
                for(int i=0;i<candidate.crossings.Length;i++)foreach(bool start in new[]{true,false})
                {
                    var entry=candidate.crossings[i];float s=start?entry.sStart:entry.sEnd;var bank=new Bank{crossing=i,end=start?"start":"end",s=s};
                    var cells=new HashSet<int>();
                    for(int j=-4;j<=4;j++)
                    {
                        var point=spline.PositionAt(s)+PcgBridgeGeometry.Side(spline,s)*(engineering.deckHalfWidth*j/4f);
                        var cell=PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z);cells.Add(cell.Index);if(cell.HasWater)bank.wetSamples++;
                        float gap=point.y+rail.RailTopOffset-engineering.railSurface.railHeight-engineering.railSurface.sleeperHeight-PcgWorldTerrainGeometry.Surface(cell);
                        bank.minGap=Mathf.Min(bank.minGap,gap);bank.maxGap=Mathf.Max(bank.maxGap,gap);
                    }
                    bank.cells=cells.OrderBy(id=>id).ToArray();
                    // Search outward for a whole dry bank footprint, including the longitudinal pier depth.
                    for(int k=0;k<=160;k++)
                    {
                        float trial=s+(start?-1:1)*k*Step;if(trial<engineering.pierDepth*.5f || trial>spline.Length-engineering.pierDepth*.5f)break;
                        int wetFootprintSamples=0;
                        var center=spline.PositionAt(trial);var side=PcgBridgeGeometry.Side(spline,trial);var forward=Vector3.Cross(side,Vector3.up);
                        foreach(float along in new[]{-engineering.pierDepth*.5f,0,engineering.pierDepth*.5f})
                        for(int j=-4;j<=4;j++)
                        {
                            // Match the actual rigid abutment rectangle built by PcgBridgeGeometry.
                            var point=center+forward*along+side*(engineering.deckHalfWidth*j/4f);
                            if(PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z).HasWater)wetFootprintSamples++;
                        }
                        var footprint=PcgRailFootprint.Cells(map,center,side,engineering.deckHalfWidth,engineering.pierDepth*.5f);
                        var wetCells=footprint.Where(id=>map.Cells[id].HasWater).ToArray();
                        if(k==0){bank.wetFootprintSamples=wetFootprintSamples;bank.footprintCells=footprint;bank.wetFootprintCells=wetCells;}
                        if(wetCells.Length==0){bank.nearestDryS=trial;break;}
                    }
                    banks.Add(bank);
                }
                report.uncovered=gaps.ToArray();report.banks=banks.ToArray();
                report.status=report.uncoveredWetSamples==0&&report.deckIntersections==0&&banks.All(b=>b.wetSamples==0&&b.wetFootprintSamples==0&&b.wetFootprintCells!=null&&b.wetFootprintCells.Length==0&&b.nearestDryS>=0)?"SAMPLED ROUTE AND EXACT BANK FOOTPRINT PASS; publication and actual engineering geometry still required":"CANDIDATE INCOMPLETE; see uncovered runs and bank gaps";
                File.WriteAllText(Output+"/report.json",JsonUtility.ToJson(report,true));
                File.WriteAllText(Output+"/verified.txt","AUDIT COMPLETE: actual prepared Unity map and frozen spline; full route sampled at 0.125 arc length, 9 lateral samples across configured deck width; exact horizontal rectangle/hex overlap for bank footprints. Route coverage is not a proof between samples or a signed publication.\n"+report.status);
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
