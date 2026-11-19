using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // Analyze a finished journey once. No rendering, scene writes or PCG generation.
    public static class PcgLongFrameReview
    {
        public static void Run()
        {
            string output=null;
            try
            {
                var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-journeyEvidence");
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||i<0)throw new Exception("Independent project and journey evidence required.");
                string folder=args[i+1];output=Path.Combine(folder,"long-frames");Directory.CreateDirectory(output);
                int rows=File.ReadLines(Path.Combine(folder,"frames.csv")).Count()-1;
                var history=typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                history.Invoke(null,new object[]{rows+32});
                if(!ProfilerDriver.LoadProfile(Path.Combine(folder,"journey.raw"),false))throw new Exception("Profiler load failed");
                int last=ProfilerDriver.lastFrameIndex;
                if(ProfilerDriver.firstFrameIndex!=0||Math.Abs(last+1-rows)>2)throw new Exception("Recorded frame coverage differs: "+last+" vs CSV "+rows);
                var ranked=new List<KeyValuePair<int,double>>();
                for(int f=0;f<=last;f++)using(var view=ProfilerDriver.GetRawFrameDataView(f,0))
                    if(view.valid&&view.sampleCount>0)ranked.Add(new KeyValuePair<int,double>(f,view.GetSampleTimeMs(0)));
                var selected=ranked.OrderByDescending(pair=>pair.Value).Take(12).ToArray();
                using(var writer=new StreamWriter(output+"/raw-samples.csv"))
                {
                    writer.WriteLine("frame,thread,index,name,startMs,ms,children");
                    foreach(var pair in selected)for(int t=0;t<512;t++)using(var view=ProfilerDriver.GetRawFrameDataView(pair.Key,t))
                    {
                        if(!view.valid)break;if(t==511)throw new Exception("Thread scan truncated");
                        if(t!=0&&!view.threadName.Contains("Render"))continue;
                        for(int j=0;j<view.sampleCount;j++)
                        {
                            string name=view.GetSampleName(j)??"";double ms=view.GetSampleTimeMs(j);
                            if(ms<1&&!name.StartsWith("MapStream.Upload."))continue;
                            writer.WriteLine(pair.Key+","+Quote(view.threadName)+","+j+","+Quote(name)+","+F(view.GetSampleStartTimeMs(j))+","+F(ms)+","+view.GetSampleChildrenCount(j));
                        }
                    }
                }
                File.WriteAllLines(output+"/ranked.csv",new[]{"frame,mainMs"}.Concat(selected.Select(p=>p.Key+","+F(p.Value))));
                File.WriteAllText(output+"/verified.txt",$"READ: {ranked.Count} frame roots, 0..{last}; 12 longest roots; recorded main/render markers >=1ms plus every upload marker in those frames. No inference about unmarked driver or OS work.\n");EditorApplication.Exit(0);
            }
            catch(Exception e){if(output!=null)File.WriteAllText(output+"/verified.txt","FAIL\n"+e);Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static string F(double value)=>value.ToString("F5",CultureInfo.InvariantCulture);
        static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    }
}
