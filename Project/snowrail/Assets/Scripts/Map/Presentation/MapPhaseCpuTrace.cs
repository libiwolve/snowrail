using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // Temporary Windows standalone diagnostic. Buffer records in RAM while the train moves.
    static class MapPhaseCpuTrace
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr handle,out long created,out long exit,out long kernel,out long user);
        [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr handle,out ulong cycles);
        internal struct Stamp {public long wall,cpu;public ulong cycles;}
        struct Row {public int frame,id;public string stage;public long wall,cpu;public ulong cycles;}
        static readonly IntPtr Thread=GetCurrentThread();
        static readonly List<Row> rows=new List<Row>(96000);
        static readonly Dictionary<int,string> names=new Dictionary<int,string>();
        internal static Stamp Begin()
        {
            if(!GetThreadTimes(Thread,out _,out _,out long kernel,out long user)||!QueryThreadCycleTime(Thread,out ulong cycles))throw new Exception("Native thread counters unavailable.");
            return new Stamp{wall=Stopwatch.GetTimestamp(),cpu=kernel+user,cycles=cycles};
        }
        internal static void End(Stamp start,MapStreamController layer,string stage)
        {
            var end=Begin();int id=layer.GetInstanceID();
            if(!names.ContainsKey(id))names.Add(id,layer.chunks[0].relativeFile.Split('/')[0]);
            rows.Add(new Row{frame=Time.frameCount,id=id,stage=stage,wall=end.wall-start.wall,cpu=end.cpu-start.cpu,cycles=end.cycles-start.cycles});
        }
        static double Ms(long ticks)=>ticks*1000.0/Stopwatch.Frequency;
        static long spinSink;
        internal static void Save(string folder)
        {
            using(var file=new StreamWriter(Path.Combine(folder,"phase-cpu.csv"))){
                file.WriteLine("frame,layer,stage,wallMs,threadMs,cycles");
                foreach(var r in rows)file.WriteLine(FormattableString.Invariant($"{r.frame},{names[r.id]},{r.stage},{Ms(r.wall):F5},{r.cpu*.0001:F5},{r.cycles}"));
            }
            using(var file=new StreamWriter(Path.Combine(folder,"clock-controls.csv"))){
                file.WriteLine("mode,wallMs,threadMs,cycles");
                for(int i=0;i<8;i++){
                    var s=Begin();bool busy=i%2==0;
                    if(busy){while(Ms(Stopwatch.GetTimestamp()-s.wall)<45){for(int j=0;j<128;j++)spinSink=unchecked(spinSink*33+j);}}
                    else System.Threading.Thread.Sleep(45);
                    var e=Begin();file.WriteLine(FormattableString.Invariant($"{(busy?"busy":"sleep")},{Ms(e.wall-s.wall):F5},{(e.cpu-s.cpu)*.0001:F5},{e.cycles-s.cycles}"));
                }
            }
        }
    }
}
