using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // Read a finished Player capture offline. Never start the Player or change an asset.
    public static class PcgReadPlayerTimeline
    {
        public static void Run()
        {
            string folder=Environment.GetEnvironmentVariable("P1_PLAYER_TIMELINE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(folder))throw new Exception("Capture path required");
                if(!ProfilerDriver.LoadProfile(Path.Combine(folder,"first.raw"),false))throw new Exception("Player profile not loaded");
                int first=ProfilerDriver.firstFrameIndex,last=ProfilerDriver.lastFrameIndex,rows=0;
                using(var stream=new StreamWriter(Path.Combine(folder,"markers.csv"))){
                    stream.WriteLine("frame,thread,frameMs,index,children,startMs,durationMs,marker");
                    for(int frame=first;frame<=last;frame++)
                    for(int thread=0;thread<256;thread++){
                        using(var view=ProfilerDriver.GetRawFrameDataView(frame,thread)){
                            if(!view.valid)break;
                            if(thread!=0 && !view.threadName.Contains("Render")&&!view.threadName.Contains("Gfx"))continue;
                            for(int i=0;i<view.sampleCount;i++){
                                float ms=view.GetSampleTimeMs(i);string name=view.GetSampleName(i);
                                if(ms<.2f && i!=0 && !name.Contains("ReadPixels") && !name.Contains("UploadMesh") && !name.Contains("CreateGPUProgram"))continue;
                                string safe=name.Replace('"','\'');
                                stream.WriteLine(FormattableString.Invariant($"{frame},\"{view.threadName}\",{view.frameTimeMs:F4},{i},{view.GetSampleChildrenCountRecursive(i)},{view.GetSampleStartTimeMs(i):F4},{ms:F4},\"{safe}\""));rows++;
                            }
                        }
                    }
                }
                if(rows==0||last-first<30)throw new Exception("Insufficient Player frames");
                File.WriteAllText(Path.Combine(folder,"decoded.txt"),$"Profiler frames {first}..{last}; {rows} main/render marker rows, inclusive durations; >=0.2 ms plus explicit readback/upload markers.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(folder))File.WriteAllText(Path.Combine(folder,"decode-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
