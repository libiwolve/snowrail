using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

public static class PcgAsyncUploadTrace
{
    public static void Run()
    {
        try{
            string path=Environment.GetEnvironmentVariable("P1_ASYNC_TRACE");
            string completion=File.Exists(Path.Combine(path,"verified.txt"))?"verified.txt":"short-verified.txt";
            if(!File.ReadAllText(Path.Combine(path,completion)).StartsWith("PASS:"))throw new Exception("No completed rendered trace");
            typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{4000});
            if(!ProfilerDriver.LoadProfile(Path.Combine(path,"journey.raw"),false)||ProfilerDriver.firstFrameIndex!=0)throw new Exception("No full trace");
            var counts=new Dictionary<string,int>();int matches=0;
            var roots=new List<string>{"frame,mainMs"};
            using(var output=new StreamWriter(Path.Combine(path,"async-markers.csv"))){
                output.WriteLine("frame,thread,sample,ms");
                for(int f=0;f<=ProfilerDriver.lastFrameIndex;f++)for(int t=0;t<512;t++)using(var v=ProfilerDriver.GetRawFrameDataView(f,t)){
                    if(!v.valid)break;
                    if(t==0&&v.sampleCount>0)roots.Add(FormattableString.Invariant($"{f},{v.GetSampleTimeMs(0):F6}"));
                    for(int i=0;i<v.sampleCount;i++){
                        string n=v.GetSampleName(i)??"";
                        bool wanted=n.IndexOf("AsyncUpload",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("AsyncRead",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("UploadMesh",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("AssetBundle",StringComparison.OrdinalIgnoreCase)>=0||n.StartsWith("MapStream.Upload.")
                            ||((t==0||v.threadName.Contains("Render"))&&v.GetSampleTimeMs(i)>=100);
                        if(!wanted)continue;
                        string key=v.threadName+" / "+n;counts.TryGetValue(key,out int cnt);counts[key]=cnt+1;matches++;
                        output.WriteLine(FormattableString.Invariant($"{f},{Q(v.threadName)},{Q(n)},{v.GetSampleTimeMs(i):F6}"));
                    }
                }
            }
            File.WriteAllLines(Path.Combine(path,"trace-roots.csv"),roots);
            var lines=new List<string>{"Frames="+(ProfilerDriver.lastFrameIndex+1)+"; matching samples="+matches+"; all recorded threads scanned. This raw trace may cover only a prefix of the completed journey; see started.txt ProfileSeconds. Native mesh and other engine startup work coexist; marker presence alone is not per-asset attribution. Main/render samples >=100ms are also retained without summing parent/children."};
            foreach(var p in counts)lines.Add(p.Value+" "+p.Key);
            File.WriteAllLines(Path.Combine(path,"async-summary.txt"),lines);EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static string Q(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
}
