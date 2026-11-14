using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Exercises the shared publisher on frozen cases with the actual prepared P1 world; never changes live inputs.</summary>
    public static class PcgRailPackageValidation
    {
        [Serializable] sealed class Cases { public TestCase[] cases; }
        [Serializable] sealed class TestCase { public string id,reason;public bool accepted;public int repeat=1; }
        [Serializable] sealed class Header { public Publication publish;public Crossing[] crossings; }
        [Serializable] sealed class Publication { public string pHash,mapRevision;public int crossings; }
        [Serializable] sealed class Crossing { public float sStart,sEnd; }
        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-publicationCases");
            if(!Application.isBatchMode || index<0 || index+1>=args.Length)throw new InvalidOperationException("Explicit frozen case folder required in independent project.");
            string folder=Path.GetFullPath(args[index+1]);var report=new StringBuilder();int failed=0;
            try
            {
                var cases=JsonUtility.FromJson<Cases>(File.ReadAllText(Path.Combine(folder,"cases.json")));
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldRecipe>(PcgP1WorldAssets.Folder+"/P1World.asset");
                var map=world.LoadMapData();world.LoadFinalRail(map);
                if(map.Cols!=1200 || map.Rows!=700 || map.Layout==null)throw new Exception("Wrong prepared world.");
                foreach(var test in cases.cases)
                {
                    try
                    {
                        string root=Path.Combine(folder,test.id);
                        var paths=new[]{Path.Combine(root,"long_rail_curve_p1.json"),Path.Combine(root,"long_stations_p1.json"),Path.Combine(root,"long_rail_p1.json")};
                        var before=paths.Select(p=>File.Exists(p)?File.ReadAllBytes(p):null).ToArray();
                        var initial=JsonUtility.FromJson<RailCurveFile>(Encoding.UTF8.GetString(before[0]));
                        for(int repeat=0;repeat<test.repeat;repeat++)
                        {
                            var input=new RailCurvePublishInput{inputPath=paths[0],outputPath=paths[0],stationsPath=paths[1],railPath=paths[2],
                                mapName="p1",terrainRevision=world.mapSource.Revision,rootOffset=world.mapSource.RootOffset};
                            bool accepted=RailCurvePublisher.Publish(map,input,out var published,out string message);
                            File.WriteAllText(Path.Combine(root,"message-"+repeat+".txt"),message);
                            if(accepted!=test.accepted)throw new Exception("Unexpected acceptance="+accepted+"; "+message);
                            if(!accepted)
                            {
                                if(!message.Contains(test.reason))throw new Exception("Rejected for wrong reason: "+message);
                                for(int i=0;i<paths.Length;i++)
                                    if(before[i]==null?File.Exists(paths[i]):!File.Exists(paths[i]) || !before[i].SequenceEqual(File.ReadAllBytes(paths[i])))
                                        throw new Exception("Rejected package partially changed: "+paths[i]);
                            }
                            else
                            {
                                var rail=RailCurveSource.Load(map,paths[0]);
                                if(!rail.IsValid)throw new Exception("Actual rail reader rejected publication: "+rail.Reject);
                                var stations=PcgStationTable.Load(paths[1],map,rail,world.mapSource.Revision);
                                var header=JsonUtility.FromJson<Header>(File.ReadAllText(paths[2]));
                                if(stations.Stations.Count!=2 || header.publish==null || header.publish.pHash!=published.pHash ||
                                    header.publish.mapRevision!=world.mapSource.Revision || header.publish.crossings!=8 || header.crossings.Length!=8 ||
                                    published.curves.Length!=initial.curves.Length || published.curves.Where((c,i)=>!c.p.SequenceEqual(initial.curves[i].p)).Any())
                                    throw new Exception("Published package lost identity or geometry.");
                                foreach(var path in paths)File.Copy(path,Path.Combine(root,"published-"+repeat+"-"+Path.GetFileName(path)),true);
                            }
                        }
                        report.AppendLine("PASS "+test.id+" ("+test.repeat+" actual publication calls; expected accepted="+test.accepted+")");
                    }
                    catch(Exception error){failed++;report.AppendLine("FAIL "+test.id+": "+error);}
                }
                report.AppendLine("Failures="+failed+"; real P1 MapData, actual shared publisher and consumers. Strict JSON field preservation is checked separately against saved files.");
                File.WriteAllText(Path.Combine(folder,"unity-results.txt"),report.ToString());EditorApplication.Exit(failed==0?0:1);
            }
            catch(Exception error){File.WriteAllText(Path.Combine(folder,"unity-results.txt"),"FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
