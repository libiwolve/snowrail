using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;

namespace Snowrail.ArtTools
{
    /// <summary>Extracts actual recorded Unity samples around uploads and long main-thread frames.</summary>
    public static class MapStartupProfileAnalysis
    {
        public static void InspectApi()
        {
            const string output="Library/MapStartupProfileAnalysis";
            Directory.CreateDirectory(output);
            var lines=new List<string>();
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;try{types=assembly.GetTypes();}catch{continue;}
                foreach(var type in types.Where(t=>t.Name=="ProfilerUserSettings" || t.Name=="ProfilerDriver"))
                {
                    lines.Add(type.FullName);
                    foreach(var member in type.GetMembers(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static))
                        if(member.Name.IndexOf("frame",StringComparison.OrdinalIgnoreCase)>=0 || member.Name.IndexOf("history",StringComparison.OrdinalIgnoreCase)>=0 || member.Name.Contains("LoadProfile"))
                            lines.Add(member.ToString());
                }
            }
            File.WriteAllLines(output+"/api.txt",lines);EditorApplication.Exit(0);
        }

        public static void Run()
        {
            const string output="Library/MapStartupProfileAnalysis";
            Directory.CreateDirectory(output);
            try
            {
                var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-profileCapture");
                if(arg<0 || arg+1>=args.Length || !File.Exists(args[arg+1]))throw new Exception("Explicit existing -profileCapture path required.");
                var history=typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                if(history==null)throw new Exception("Cannot preserve the full startup capture on this Unity version.");
                // Process-local native history capacity; does not change saved user preferences.
                history.Invoke(null,new object[]{2000});
                if(!ProfilerDriver.LoadProfile(args[arg+1],false))throw new Exception("Unity rejected the binary profile.");
                int first=ProfilerDriver.firstFrameIndex,last=ProfilerDriver.lastFrameIndex;
                var ranked=new List<KeyValuePair<int,double>>();var selected=new HashSet<int>();
                int uploads=0;double peakUpload=0;
                using(var frames=new StreamWriter(output+"/frames.csv"))
                {
                    frames.WriteLine("frame,mainMs,uploadMs,uploadSamples");
                    for(int frame=first;frame<=last;frame++)
                    using(var view=ProfilerDriver.GetRawFrameDataView(frame,0))
                    {
                        if(!view.valid || view.sampleCount==0)continue;
                        double total=view.GetSampleTimeMs(0),upload=0;int count=0;
                        for(int i=0;i<view.sampleCount;i++)
                            if(view.GetSampleName(i).StartsWith("MapStream.Upload.",StringComparison.Ordinal))
                            {upload=Math.Max(upload,view.GetSampleTimeMs(i));count++;}
                        uploads+=count;peakUpload=Math.Max(peakUpload,upload);
                        if(upload>20)selected.Add(frame);
                        ranked.Add(new KeyValuePair<int,double>(frame,total));
                        frames.WriteLine(frame+","+F(total)+","+F(upload)+","+count);
                    }
                }
                foreach(var frame in ranked.OrderByDescending(x=>x.Value).Take(5))selected.Add(frame.Key);
                foreach(int frame in selected.ToArray())
                {if(frame>first)selected.Add(frame-1);if(frame<last)selected.Add(frame+1);}
                using(var samples=new StreamWriter(output+"/samples.csv"))
                {
                    samples.WriteLine("frame,thread,index,name,milliseconds,startMilliseconds,children");
                    foreach(int frame in selected.OrderBy(x=>x))
                    for(int thread=0;thread<64;thread++)
                    using(var view=ProfilerDriver.GetRawFrameDataView(frame,thread))
                    {
                        if(!view.valid)break;
                        if(thread!=0 && !view.threadName.Contains("Render"))continue;
                        for(int i=0;i<view.sampleCount;i++)
                        {
                            double ms=view.GetSampleTimeMs(i);string name=view.GetSampleName(i);
                            if(ms<.1 && !name.StartsWith("MapStream.Upload.",StringComparison.Ordinal))continue;
                            samples.WriteLine(frame+","+Q(view.threadName)+","+i+","+Q(name)+","+F(ms)+","+
                                F(view.GetSampleStartTimeMs(i))+","+view.GetSampleChildrenCount(i));
                        }
                    }
                }
                File.WriteAllText(output+"/verified.txt",$"READ: frames {first}..{last}; upload samples={uploads}; peak recorded upload ms={peakUpload:F4}; selected frames={selected.Count}.\n"+
                    "Actual raw Unity samples; index 0 is the recorded main thread. Profiling overhead is included. This does not establish root cause or performance acceptance by itself.");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static string F(double value)=>value.ToString("F5",CultureInfo.InvariantCulture);
        static string Q(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    }
}
