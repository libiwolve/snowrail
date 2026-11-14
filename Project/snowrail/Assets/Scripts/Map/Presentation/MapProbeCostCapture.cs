using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Snowrail.Map.Presentation
{
    // Opt-in, short diagnostic. The full acceptance probe remains a separate run.
    sealed class MapProbeCostCapture
    {
        struct Sample
        {
            public int frame,bin,renders;
            public bool full;
            public float arc;
            public long start;
            public double audit,scan,render,upload,interval;
        }
        const float StartS=70,Width=36;
        readonly bool reverse;
        readonly Sample[] data=new Sample[12000];
        int count;
        public MapProbeCostCapture(bool reverse){this.reverse=reverse;}
        public static long Now()=>Stopwatch.GetTimestamp();
        public static double Milliseconds(long ticks)=>ticks*1000.0/Stopwatch.Frequency;
        public bool Begin(int frame,float arc,long start)
        {
            if(count>0)data[count-1].interval=Milliseconds(start-data[count-1].start);
            int bin=(int)Math.Floor((arc-StartS)/Width);
            if(bin>=8)return false;
            if(count>=data.Length)throw new InvalidOperationException("Unexpected frame count.");
            bool on=bin<0||(((bin%4==0||bin%4==3))!=reverse);
            data[count++]=new Sample{start=start,frame=frame,arc=arc,bin=bin,full=on};
            return true;
        }
        public bool Full=>data[count-1].full;
        public void End(double audit,double scan,double render,double upload,int renders)
        {
            ref var s=ref data[count-1];
            s.audit=audit;s.scan=scan;s.render=render;s.upload=upload;s.renders=renders;
        }
        public void Save(string folder)
        {
            foreach(var layer in UnityEngine.Object.FindObjectsOfType<MapStreamController>())
                if(layer.Errors>0||layer.AccountedCount>layer.profile.maxResidentChunks||layer.AccountedBytes>layer.profile.maxMeshMiB*1048576L)
                    throw new Exception("Final stream ownership budget exceeded.");
            bool[] bins=new bool[8];
            using(var file=new StreamWriter(Path.Combine(folder,"probe-cost.csv")))
            {
                file.WriteLine("frame,arc,bin,full,intervalMs,auditMs,scanMs,renderMs,uploadMs,cumulativeRenders");
                for(int i=0;i<count;i++)
                {
                    var s=data[i];
                    if(i>0&&(s.frame!=data[i-1].frame+1||s.renders<=data[i-1].renders||s.arc+.001f<data[i-1].arc))
                        throw new Exception("Missing frame/render or reversed progress.");
                    if(s.interval<=0)throw new Exception("Missing next-frame sample.");
                    if(s.bin>=0)bins[s.bin]=true;
                    file.WriteLine(FormattableString.Invariant($"{s.frame},{s.arc:F4},{s.bin},{(s.full?1:0)},{s.interval:F5},{s.audit:F5},{s.scan:F5},{s.render:F5},{s.upload:F5},{s.renders}"));
                }
            }
            if(Array.IndexOf(bins,false)>=0)throw new Exception("Missing route bin.");
            File.WriteAllText(Path.Combine(folder,"short-verified.txt"),"PASS: eight actual route windows, every sampled frame and render accounted for. No arrival or historical stall claim. reverse="+reverse+" frames="+count);
        }
    }
}
