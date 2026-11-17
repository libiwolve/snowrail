using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Actual Unity/Mono IO experiment: identical decoder, with or without a decompression buffer.</summary>
    public static class MapMeshReadValidation
    {
        public static void Run()
        {
            const string output="Library/MapMeshReadValidation";
            Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new Exception("Use the independent validation project.");
                var counter=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",BindingFlags.Public|BindingFlags.Static);
                var allocated=counter==null?null:(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),counter);
                // Some Unity/Mono versions expose this API but always return zero.
                if(allocated!=null)
                {
                    long before=allocated();var control=new byte[1024*1024];
                    long delta=allocated()-before;GC.KeepAlive(control);
                    if(delta<1024*1024)allocated=null;
                }
                var decode=typeof(MapMeshFile).GetMethod("ReadPayload",BindingFlags.NonPublic|BindingFlags.Static);
                if(decode==null)throw new Exception("Decoder API changed.");
                string root=Path.Combine(Application.streamingAssetsPath,"WildernessChunks");
                using(var csv=new StreamWriter(output+"/reads.csv"))
                {
                    csv.WriteLine("file,pass,buffered,milliseconds,allocatedBytes,payloadBytes,gc0");
                    foreach(string folder in new[]{"P1TerrainLocal","P1ForestLocal","P1RailSurfaceLocal"})
                    {
                        string path=Directory.GetFiles(Path.Combine(root,folder),"*.bytes",SearchOption.AllDirectories)
                            .OrderByDescending(p=>new FileInfo(p).Length).First();
                        var reference=MapMeshFile.Read(path);
                        for(int pass=0;pass<6;pass++)
                        {
                            bool buffered=pass%2==1;
                            long before=allocated==null?-1:allocated();int gc=GC.CollectionCount(0);
                            var timer=Stopwatch.StartNew();
                            var payload=buffered?MapMeshFile.Read(path):Direct(path,decode);
                            timer.Stop();long bytes=allocated==null?-1:allocated()-before;
                            csv.WriteLine(string.Join(",",new[]{folder+"/"+Path.GetFileName(path),pass.ToString(),buffered.ToString(),
                                timer.Elapsed.TotalMilliseconds.ToString("F4",CultureInfo.InvariantCulture),bytes.ToString(),payload.Bytes.ToString(),(GC.CollectionCount(0)-gc).ToString()}));
                            if(!reference.vertices.SequenceEqual(payload.vertices)||!reference.normals.SequenceEqual(payload.normals)||
                                !reference.colors.SequenceEqual(payload.colors)||!reference.uv.SequenceEqual(payload.uv)||!reference.triangles.SequenceEqual(payload.triangles))
                                throw new Exception("Decoded mesh differs: "+path);
                        }
                    }
                }
                VerifyRejections(output);
                File.WriteAllText(output+"/verified.txt","PASS: same actual decoder and payload values; alternating legacy direct and production buffered decompression. Malformed input rejection passed.\n"+
                    "GZipStream.ReadByte declared by: "+typeof(GZipStream).GetMethod("ReadByte").DeclaringType+"\n"+
                    "Allocation counter available: "+(allocated!=null)+"\nThis IO experiment is not full-world performance acceptance.");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }

        static MapMeshFile Direct(string path,MethodInfo decode)
        {
            using(var file=File.OpenRead(path))
            {
                int a=file.ReadByte(),b=file.ReadByte();file.Position=0;
                if(a!=0x1f || b!=0x8b)throw new Exception("Expected actual compressed cache: "+path);
                using(var gzip=new GZipStream(file,CompressionMode.Decompress))
                using(var reader=new BinaryReader(gzip))
                    return (MapMeshFile)decode.Invoke(null,new object[]{reader,128L*1024*1024});
            }
        }

        static void VerifyRejections(string output)
        {
            using(var report=new StreamWriter(output+"/rejections.txt"))
            foreach(string test in new[]{"valid","trailing","truncated","bad-index","over-budget"})
            {
                byte[] raw;
                using(var memory=new MemoryStream())
                {
                    using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))
                    {
                        writer.Write(MapMeshFile.Magic);writer.Write(3);writer.Write(3);
                        for(int i=0;i<3;i++)
                        {
                            for(int j=0;j<6;j++)writer.Write(0f);
                            writer.Write(0);writer.Write(0f);writer.Write(0f);
                        }
                        writer.Write(0);writer.Write(1);writer.Write(test=="bad-index"?3:2);
                        if(test=="trailing")writer.Write((byte)1);
                    }
                    raw=memory.ToArray();
                }
                string path=Path.Combine(output,test+".bytes");
                using(var file=File.Create(path))using(var gzip=new GZipStream(file,CompressionMode.Compress))
                    gzip.Write(raw,0,test=="truncated"?raw.Length-1:raw.Length);
                bool rejected=false;
                try{MapMeshFile.Read(path,test=="over-budget"?1:128L*1024*1024);}
                catch(InvalidDataException){rejected=true;}
                catch(EndOfStreamException){rejected=true;}
                if(rejected!=(test!="valid"))throw new Exception("Unexpected buffered input acceptance: "+test);
                report.WriteLine(test+": "+(rejected?"rejected":"accepted"));
            }
        }
    }
}
