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
    public static class PcgJourneyProfileAnalysis
    {
        [MenuItem("Snowrail/开发诊断/分析最近运行版慢段")]
        static void ReadPlayerSavedSection()
        {
            string build = SessionState.GetString(MainSandboxPlayerBuild.LastFolderKey, "");
            if (string.IsNullOrEmpty(build)) throw new InvalidOperationException("本次会话尚无运行版构建。");
            ReadSavedSection(Path.Combine(build, "thread-trace"));
        }

        [MenuItem("Snowrail/开发诊断/分析已保存的主沙盘慢段")]
        public static void ReadMainSavedSection() => ReadSavedSection(SessionState.GetString(MainSandboxThreadTrace.LastFolderKey,""));

        static void ReadSavedSection(string requested)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||UnityEngine.Profiling.Profiler.enabled)
                throw new InvalidOperationException("请在停止运行和录制后读取旧记录。");
            if(string.IsNullOrWhiteSpace(requested))throw new InvalidOperationException("请先完成本次站间末段记录，避免误读旧路线样本。");
            string folder=Path.GetFullPath(requested);
            int RecordedFrame(string file)
            {
                var match=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(folder,file)),@"Game frame (\d+)");
                if(!match.Success)throw new InvalidDataException("缺少实际采样边界："+file);
                return int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
            }
            int startGame=RecordedFrame("trace-start.txt"),endGame=RecordedFrame("trace-end.txt");
            if(endGame<=startGame||endGame-startGame>100000)throw new InvalidDataException("实际采样帧范围无效。");
            string capture=Path.Combine(folder,"slow-section.raw");
            if(!File.Exists(capture)||!File.Exists(Path.Combine(folder,"released.txt")))throw new FileNotFoundException("缺少已完成运行的慢段记录。");
            string output=Path.Combine(folder,"raw-analysis-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(output);
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
            var history=typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",flags);
            var settings=typeof(ProfilerDriver).Assembly.GetTypes().FirstOrDefault(t=>t.Name=="ProfilerUserSettings");
            var property=settings?.GetProperty("frameCount",flags);
            if(history==null||property==null)throw new InvalidOperationException("无法读取并恢复当前Profiler历史容量。");
            int priorCount=(int)property.GetValue(null);string prior=Path.Combine(output,"prior-profiler.raw");bool saved=false;
            try
            {
                if(ProfilerDriver.firstFrameIndex>=0&&ProfilerDriver.lastFrameIndex>=ProfilerDriver.firstFrameIndex)
                {ProfilerDriver.SaveProfile(prior);saved=File.Exists(prior);if(!saved)throw new IOException("未能保留当前Profiler显示数据。");}
                history.Invoke(null,new object[]{Math.Max(priorCount,endGame-startGame+8)});
                if(!ProfilerDriver.LoadProfile(capture,false))throw new IOException("Unity无法读取慢段记录。");
                int first=ProfilerDriver.firstFrameIndex,last=ProfilerDriver.lastFrameIndex;
                if(first!=0||last<1||last>=endGame-startGame+8)throw new InvalidOperationException("慢段记录覆盖不符："+first+".."+last);
                var rows=new List<(int frame,int game,double ms)>();
                using(var file=new StreamWriter(output+"/frames.csv"))
                {
                    file.WriteLine("rawFrame,gameFrame,mainMs,startMs,samples");
                    for(int f=first;f<=last;f++)using(var v=ProfilerDriver.GetRawFrameDataView(f,0))
                    {
                        if(!v.valid||v.sampleCount==0)continue;
                        var meta=v.GetFrameMetaData<int>(MainSandboxThreadTrace.MetadataId,1);int game=meta.Length==1?meta[0]:-1;
                        double ms=v.GetSampleTimeMs(0);rows.Add((f,game,ms));
                        file.WriteLine(f+","+game+","+F(ms)+","+F(v.GetSampleStartTimeMs(0))+","+v.sampleCount);
                    }
                }
                var games=rows.Where(r=>r.game>=0).Select(r=>r.game).ToArray();
                if(games.Length<2||games.Distinct().Count()!=games.Length||games.Min()>startGame+1||games.Max()<endGame-1||games.Max()-games.Min()+1!=games.Length)
                    throw new InvalidDataException("实际游戏帧元数据未完整覆盖采样区间。");
                var selected=new HashSet<int>(rows.Where(r=>r.ms>=100).Select(r=>r.frame));
                foreach(var row in rows.OrderByDescending(r=>r.ms).Take(12))selected.Add(row.frame);
                foreach(int f in selected.ToArray()){if(f>first)selected.Add(f-1);if(f<last)selected.Add(f+1);}
                using(var file=new StreamWriter(output+"/samples.csv"))
                using(var threads=new StreamWriter(output+"/threads.csv"))
                {
                    file.WriteLine("rawFrame,threadIndex,thread,index,name,startMs,ms,children");
                    threads.WriteLine("rawFrame,threadIndex,thread,samples,rootMs");
                    foreach(int f in selected.OrderBy(x=>x))
                        for(int t=0;t<512;t++)using(var v=ProfilerDriver.GetRawFrameDataView(f,t))
                        {
                            if(!v.valid)break;if(t==511)throw new InvalidOperationException("线程列表被截断。");
                            threads.WriteLine(f+","+t+","+Q(v.threadName)+","+v.sampleCount+","+(v.sampleCount>0?F(v.GetSampleTimeMs(0)):"0"));
                            if(t!=0&&!(v.threadName??"").Contains("Render"))continue;
                            for(int s=0;s<v.sampleCount;s++)file.WriteLine(f+","+t+","+Q(v.threadName)+","+s+","+
                                Q(v.GetSampleName(s))+","+F(v.GetSampleStartTimeMs(s))+","+F(v.GetSampleTimeMs(s))+","+v.GetSampleChildrenCount(s));
                        }
                }
                File.WriteAllText(output+"/read.txt",$"Read existing raw frames {first}..{last}; main roots={rows.Count}; exact Time.frameCount metadata={rows.Count(r=>r.game>=0)}; selected main/render frames={selected.Count}, all samples included.\n"+
                    "No scene playback, regeneration or new recording. Marker durations are inclusive wall intervals and may nest; do not sum them as independent CPU costs.\n");
                UnityEngine.Debug.Log("已提取保存的主沙盘慢段："+output);
            }
            catch(Exception e){File.WriteAllText(output+"/failure.txt",e.ToString());throw;}
            finally
            {
                if(saved)ProfilerDriver.LoadProfile(prior,false);else ProfilerDriver.ClearAllFrames();
                history.Invoke(null,new object[]{priorCount});
            }
        }

        public static void InspectApi()
        {
            const string output="Library/PcgJourneyProfileAnalysis";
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
            const string output="Library/PcgJourneyProfileAnalysis";
            Directory.CreateDirectory(output);
            try
            {
                if(!UnityEngine.Application.isBatchMode || !UnityEngine.Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent analysis project.");
                var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-profileCapture");
                if(arg<0 || arg+1>=args.Length || !File.Exists(args[arg+1]))throw new Exception("Explicit existing -profileCapture path required.");
                var history=typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                if(history==null)throw new Exception("Cannot preserve the full journey capture on this Unity version.");
                // Up to 600 seconds at 60 fps. Process-local native history capacity; does not change saved user preferences.
                history.Invoke(null,new object[]{40000});
                if(!ProfilerDriver.LoadProfile(args[arg+1],false))throw new Exception("Unity rejected the binary profile.");
                int first=ProfilerDriver.firstFrameIndex,last=ProfilerDriver.lastFrameIndex;
                if(first!=0 || last<1000)throw new Exception("Incomplete long capture: "+first+".."+last);
                int focused=Array.IndexOf(args,"-profileFrame");
                if(focused>=0)
                {
                    if(focused+1>=args.Length||!int.TryParse(args[focused+1],out int frame)||frame<first||frame>last)
                        throw new Exception("Explicit recorded frame index required.");
                    InspectFrame(frame,first,last,output);
                    EditorApplication.Exit(0);return;
                }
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
                            if((view.GetSampleName(i)??"").StartsWith("MapStream.Upload.",StringComparison.Ordinal))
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
                        if(thread!=0 && !(view.threadName??"").Contains("Render"))continue;
                        for(int i=0;i<view.sampleCount;i++)
                        {
                            double ms=view.GetSampleTimeMs(i);string name=view.GetSampleName(i)??"<unavailable>";
                            if(ms<.1 && !name.StartsWith("MapStream.Upload.",StringComparison.Ordinal))continue;
                            samples.WriteLine(frame+","+Q(view.threadName)+","+i+","+Q(name)+","+F(ms)+","+
                                F(view.GetSampleStartTimeMs(i))+","+view.GetSampleChildrenCount(i));
                        }
                    }
                }
                NativeMeshSamples(first,last,output);
                File.WriteAllText(output+"/verified.txt",$"READ: frames {first}..{last}; upload samples={uploads}; peak recorded upload ms={peakUpload:F4}; selected frames={selected.Count}.\n"+
                    "Actual raw Unity samples; index 0 is the recorded main thread. Profiling overhead is included. This does not establish root cause or performance acceptance by itself.");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static void InspectFrame(int frame,int first,int last,string output)
        {
            int sampleCount=0,threadCount=0;
            using(var samples=new StreamWriter(output+"/focused-samples.csv"))
            using(var threads=new StreamWriter(output+"/focused-threads.csv"))
            {
                samples.WriteLine("frame,threadIndex,thread,index,name,milliseconds,startMilliseconds,children");
                threads.WriteLine("frame,threadIndex,thread,samples,rootMs,startMilliseconds");
                for(int f=Math.Max(first,frame-1);f<=Math.Min(last,frame+1);f++)
                for(int t=0;t<512;t++)
                using(var view=ProfilerDriver.GetRawFrameDataView(f,t))
                {
                    if(!view.valid)break;
                    if(t==511)throw new Exception("Focused thread scan limit reached.");
                    threadCount++;
                    threads.WriteLine(f+","+t+","+Q(view.threadName)+","+view.sampleCount+","+
                        (view.sampleCount>0?F(view.GetSampleTimeMs(0))+","+F(view.GetSampleStartTimeMs(0)):"0,0"));
                    for(int i=0;i<view.sampleCount;i++)
                    {
                        samples.WriteLine(f+","+t+","+Q(view.threadName)+","+i+","+Q(view.GetSampleName(i))+","+
                            F(view.GetSampleTimeMs(i))+","+F(view.GetSampleStartTimeMs(i))+","+view.GetSampleChildrenCount(i));
                        sampleCount++;
                    }
                }
            }
            File.WriteAllText(output+"/focused-verified.txt",$"READ: requested frame={frame}; neighbours included; {threadCount} thread-frame views, {sampleCount} samples. No duration/name filter. Captured timestamps are Unity profiler data, not OS scheduling evidence.\n");
        }

        static void NativeMeshSamples(int first,int last,string output)
        {
            var threads=new HashSet<string>();int count=0;double peak=0;
            using(var samples=new StreamWriter(output+"/native-mesh.csv"))
            using(var frames=new StreamWriter(output+"/thread-frames.csv"))
            {
                samples.WriteLine("frame,thread,index,name,milliseconds,startMilliseconds,children");
                frames.WriteLine("frame,thread,rootMs,meshCreateMs,meshSamples,presentWaitMs,renderWaitMs");
                for(int frame=first;frame<=last;frame++)
                for(int thread=0;thread<512;thread++)
                using(var view=ProfilerDriver.GetRawFrameDataView(frame,thread))
                {
                    if(!view.valid)break;
                    if(thread==511)throw new Exception("Thread scan limit reached; capture coverage is incomplete.");
                    string threadName=view.threadName??"<unnamed>";threads.Add(threadName);
                    double mesh=0,presentWait=0,renderWait=0;int meshCount=0;
                    for(int i=0;i<view.sampleCount;i++)
                    {
                        string name=view.GetSampleName(i)??"";double ms=view.GetSampleTimeMs(i);
                        if(name=="Gfx.WaitForPresentOnGfxThread")presentWait=Math.Max(presentWait,ms);
                        if(name=="Gfx.WaitForRenderThread")renderWait=Math.Max(renderWait,ms);
                        if(name!="Mesh.CreateMesh"&&!(name.StartsWith("Gfx.",StringComparison.Ordinal)&&name.Contains("Create")&&name.Contains("Buffer")))continue;
                        mesh=Math.Max(mesh,ms);peak=Math.Max(peak,ms);meshCount++;count++;
                        samples.WriteLine(frame+","+Q(threadName)+","+i+","+Q(name)+","+F(ms)+","+F(view.GetSampleStartTimeMs(i))+","+view.GetSampleChildrenCount(i));
                    }
                    if(view.sampleCount>0&&(thread==0||threadName.Contains("Render")||meshCount>0))
                        frames.WriteLine(frame+","+Q(threadName)+","+F(view.GetSampleTimeMs(0))+","+F(mesh)+","+meshCount+","+F(presentWait)+","+F(renderWait));
                }
            }
            File.WriteAllText(output+"/native-summary.txt",$"All recorded threads scanned for frames {first}..{last}; native mesh/buffer samples={count}; peakMs={peak:F5}.\n"+
                "Observed thread names: "+string.Join(", ",threads.OrderBy(x=>x))+"\nNo matching marker does not prove absence of driver work; root thread duration can include waits.\n");
        }
        static string F(double value)=>value.ToString("F5",CultureInfo.InvariantCulture);
        static string Q(string value)=>"\""+(value??"<unavailable>").Replace("\"","\"\"")+"\"";
    }
}
