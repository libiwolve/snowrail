using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

public static class PcgShortTraceReview
{
    public static void Run()
    {
        try
        {
            string path=Environment.GetEnvironmentVariable("P1_TRACE_FOLDER");
            if(!Application.isBatchMode || !File.ReadAllText(Path.Combine(path,"short-verified.txt")).StartsWith("PASS:"))
                throw new Exception("Expected completed rendered replay.");
            typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,new object[]{6000});
            if(!ProfilerDriver.LoadProfile(Path.Combine(path,"journey.raw"),false))throw new Exception("Trace could not be loaded.");
            var roots=new List<KeyValuePair<int,double>>();
            for(int f=ProfilerDriver.firstFrameIndex;f<=ProfilerDriver.lastFrameIndex;f++)
                using(var v=ProfilerDriver.GetRawFrameDataView(f,0)){
                    if(v.valid&&v.sampleCount>0)roots.Add(new KeyValuePair<int,double>(f,v.GetSampleTimeMs(0)));
                }
            if(roots.Count<30||ProfilerDriver.firstFrameIndex!=0)throw new Exception("Unexpected raw coverage.");
            var frames=roots.Where(x=>x.Value>=100).Concat(roots.OrderByDescending(x=>x.Value).Take(10)).Select(x=>x.Key).Distinct().OrderBy(x=>x).ToArray();
            using(var file=new StreamWriter(Path.Combine(path,"trace-markers.csv"))){
                file.WriteLine("frame,thread,index,name,startMs,ms,children");
                foreach(var f in frames)
                for(int t=0;t<512;t++)using(var v=ProfilerDriver.GetRawFrameDataView(f,t)){
                    if(!v.valid)break;
                    if(t!=0&&!v.threadName.Contains("Render"))continue;
                    for(int s=0;s<v.sampleCount;s++){
                        var name=v.GetSampleName(s)??"";double ms=v.GetSampleTimeMs(s);
                        if(ms<1 && !name.StartsWith("MapStream.Upload."))continue;
                        file.WriteLine(FormattableString.Invariant($"{f},{Q(v.threadName)},{s},{Q(name)},{v.GetSampleStartTimeMs(s):F5},{ms:F5},{v.GetSampleChildrenCount(s)}"));
                    }
                }
            }
            File.WriteAllLines(Path.Combine(path,"roots.csv"),new[]{"frame,ms"}.Concat(roots.Select(x=>FormattableString.Invariant($"{x.Key},{x.Value:F5}"))));
            File.WriteAllText(Path.Combine(path,"trace-verified.txt"),$"Main thread roots {roots.Count}; inspected {frames.Length} frames (all roots >=100ms + top ten); retained main/render markers >=1ms and measured upload steps. Profiler enabled only for first 18 seconds.");
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static string Q(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
}
