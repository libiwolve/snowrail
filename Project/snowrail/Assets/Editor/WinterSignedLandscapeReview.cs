using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Contract fixtures only. Does not publish ecology, edit scenes or generate a world.</summary>
    public static class WinterSignedLandscapeReview
    {
        [Serializable] sealed class Manifest
        {
            public int schema=2;public string deltaMode="signed-final-overlay";
            public Grid grid;public Candidate candidate;
            public string suitabilitySha256,coverageSha256;
        }
        [Serializable] sealed class Grid{public int cols,rows;}
        [Serializable] sealed class Candidate{public string revision,curveHash,stationHash,deltaCsvSha256;}
        [Serializable] sealed class Receipt
        {
            public string scope="Reader and real-surface contract tests using deliberately synthetic ecology fixtures; not a published ecological resampling or whole-world generation.";
            public bool oldSchemaUnchanged,signedCutRetained,sharedSurfaceMatches;
            public int signedCells,negativeCells,comparedCorners;
            public string[] rejectedCases;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var disposable=new List<Object>();
            string fixture="Assets/LocalSignedLandscapeContract";
            try
            {
                if(Directory.Exists(fixture))throw new IOException("保留已有测试资产，请使用新的测试目录。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    var legacy=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var report=new Receipt{oldSchemaUnchanged=legacy.Delta.Count>0&&legacy.Delta.All(d=>d.Value>0)};
                    string csv=File.ReadAllText("Assets/Art/WinterGrainRailV01/graded-delta.csv");
                    var expected=csv.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Trim().Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    var coverage=new byte[map.Cells.Length];var weights=new byte[map.Cells.Length*4];
                    for(int i=0;i<map.Cells.Length;i++)Buffer.BlockCopy(BitConverter.GetBytes(1f),0,weights,i*4,4);
                    foreach(var pair in expected)if(pair.Value!=0)coverage[pair.Key]=1;
                    Directory.CreateDirectory(fixture);File.WriteAllBytes(fixture+"/coverage.bytes",coverage);File.WriteAllBytes(fixture+"/weights.bytes",weights);AssetDatabase.Refresh();
                    var profile=ScriptableObject.CreateInstance<PcgLandscapeProfile>();disposable.Add(profile);
                    profile.coverageBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(fixture+"/coverage.bytes");profile.suitabilityBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(fixture+"/weights.bytes");
                    var manifest=new Manifest{grid=new Grid{cols=map.Cols,rows=map.Rows},candidate=new Candidate
                        {revision=p.world.mapSource.Revision,curveHash=rail.File.pHash,stationHash=stations.SourceHash},
                        coverageSha256=PcgPlaceSource.Hash(coverage),suitabilitySha256=PcgPlaceSource.Hash(weights)};
                    void Inputs(string text)
                    {
                        profile.deltaCsv=new TextAsset(text);disposable.Add(profile.deltaCsv);
                        manifest.candidate.deltaCsvSha256=PcgPlaceSource.Hash(profile.deltaCsv.bytes);
                        profile.ecologyManifest=new TextAsset(JsonUtility.ToJson(manifest));disposable.Add(profile.ecologyManifest);
                    }
                    PcgLandscapeData Read()=>profile.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    Inputs(csv);var signed=Read();report.signedCells=signed.Delta.Count;report.negativeCells=signed.Delta.Count(d=>d.Value<0);
                    report.signedCutRetained=report.negativeCells>0&&signed.Delta.Count==expected.Count(pv=>pv.Value!=0)&&expected.All(d=>d.Value==0||signed.Delta[d.Key]==d.Value);
                    var fromReader=new MapProtectedSurface(map,p.sharedSurface,signed.Delta);
                    var fromGeometry=new MapProtectedSurface(map,p.sharedSurface,expected);
                    report.sharedSurfaceMatches=true;
                    foreach(int id in expected.Keys)
                    {
                        if(fromReader.Centre(id)!=fromGeometry.Centre(id))throw new Exception("读取器改变实际切填高度。");
                        for(int corner=0;corner<6;corner++)
                        {
                            if(fromReader.Corner(id,corner)!=fromGeometry.Corner(id,corner))throw new Exception("共同角点与已建地表不同。");report.comparedCorners++;
                        }
                    }
                    var rejected=new List<string>();
                    void Reject(string name,Action mutation,string text)
                    {
                        manifest.schema=2;manifest.deltaMode="signed-final-overlay";mutation();Inputs(text);
                        try{Read();}catch(InvalidDataException){rejected.Add(name);return;}
                        throw new Exception("未拒绝错误输入："+name);
                    }
                    Reject("schema1 cannot silently accept negative cuts",()=>{manifest.schema=1;manifest.deltaMode=null;},csv);
                    Reject("unknown signed mode",()=>manifest.deltaMode="incremental",csv);
                    Reject("unknown schema",()=>manifest.schema=3,csv);
                    int negative=expected.First(d=>d.Value<0).Key;
                    string noCut=string.Join("\n",csv.Split('\n').Where(s=>!s.StartsWith(negative+",",StringComparison.Ordinal)));
                    Reject("coverage includes absent cut",()=>{},noCut);
                    Reject("duplicate cell",()=>{},csv.TrimEnd()+"\n"+negative+",-0.5\n");
                    Reject("nonfinite cut",()=>{},csv.Replace(negative+","+expected[negative].ToString("R",CultureInfo.InvariantCulture),negative+",NaN"));
                    manifest.schema=2;manifest.deltaMode="signed-final-overlay";Inputs(csv);
                    profile.deltaCsv=new TextAsset(csv+"\n0,0\n");disposable.Add(profile.deltaCsv);
                    try{Read();throw new Exception("未拒绝失配内容哈希。");}catch(InvalidDataException){rejected.Add("content hash mismatch");}
                    var legacyAgain=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    report.oldSchemaUnchanged&=legacy.Delta.Count==legacyAgain.Delta.Count&&legacy.Delta.All(d=>legacyAgain.Delta[d.Key]==d.Value);
                    report.rejectedCases=rejected.ToArray();
                    if(!report.oldSchemaUnchanged||!report.signedCutRetained||!report.sharedSurfaceMatches)throw new Exception("地表兼容契约未通过。");
                    File.WriteAllText(Path.Combine(output,"receipt.json"),JsonUtility.ToJson(report,true));
                    File.WriteAllText(fixture+"/FIXTURE-NOT-PUBLISHED.txt","Synthetic all-one ecology for reader contract tests only. Never use this as world ecology.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
            finally{foreach(var item in disposable)if(item)Object.DestroyImmediate(item);}
        }
    }
}
