using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Debug=UnityEngine.Debug;

public static class PcgArchiveBufferReview
{
    sealed class Measure {public string text;public long allocated;public double milliseconds;}
    public static void Run()
    {
        string output=Environment.GetEnvironmentVariable("P1_ARCHIVE_BUFFER_REVIEW");
        try
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent review output required.");
            Directory.CreateDirectory(output);
            var method=typeof(PcgMapArchive).GetMethod("ReadChunk",BindingFlags.Static|BindingFlags.NonPublic);
            var read=(Func<string,PcgMapArchiveChunk,byte[],string>)Delegate.CreateDelegate(typeof(Func<string,PcgMapArchiveChunk,byte[],string>),method);
            long begin=GC.GetAllocatedBytesForCurrentThread();var control=new byte[1048576];long controlBytes=GC.GetAllocatedBytesForCurrentThread()-begin;
            GC.KeepAlive(control);
            bool allocationCounterValid=controlBytes>=1048576&&controlBytes<=1052672;
            string manifestPath=Path.Combine(Application.streamingAssetsPath,"MapArchives/P1/manifest.json");
            var manifest=PcgMapArchive.ReadManifest(manifestPath);string folder=Path.GetDirectoryName(manifestPath);
            int capacity=manifest.chunks.Max(c=>c.decodedBytes);var buffer=new byte[capacity];
            var first=manifest.chunks[0];string firstPath=Path.Combine(folder,first.file);
            // Prime JIT, hashing and gzip before counting either implementation.
            PcgArchiveLegacyRead.ReadChunk(firstPath,first);read(firstPath,first,buffer);
            long legacyAlloc=0,candidateAlloc=buffer.LongLength+32,totalBytes=0,legacyExplicit=0;double legacyMs=0,candidateMs=0;
            var lines=new List<string>{"chunk,decodedBytes,legacyExplicitByteArrayCapacity,legacyMs,candidateMs"};
            for(int i=0;i<manifest.chunks.Length;i++)
            {
                var chunk=manifest.chunks[i];string path=Path.Combine(folder,chunk.file);Measure a,b;
                if(i%2==0){a=Read(()=>PcgArchiveLegacyRead.ReadChunk(path,chunk));b=Read(()=>read(path,chunk,buffer));}
                else{b=Read(()=>read(path,chunk,buffer));a=Read(()=>PcgArchiveLegacyRead.ReadChunk(path,chunk));}
                if(!string.Equals(a.text,b.text,StringComparison.Ordinal))throw new Exception("Decoded content differs: "+chunk.file);
                legacyAlloc+=a.allocated;candidateAlloc+=b.allocated;legacyMs+=a.milliseconds;candidateMs+=b.milliseconds;totalBytes+=chunk.decodedBytes;
                legacyExplicit+=PcgArchiveLegacyRead.ExplicitByteArrayBytes;
                lines.Add(FormattableString.Invariant($"{chunk.file},{chunk.decodedBytes},{PcgArchiveLegacyRead.ExplicitByteArrayBytes},{a.milliseconds:F5},{b.milliseconds:F5}"));
            }
            File.WriteAllLines(Path.Combine(output,"chunks.csv"),lines);
            var fixtures=Fixtures(output);
            if(legacyExplicit<=capacity)throw new Exception("Explicit buffer allocation accounting is inconsistent.");
            string allocation=allocationCounterValid?$"Validated counter: legacy={legacyAlloc}, candidate={candidateAlloc}.":$"UNAVAILABLE: thread allocation positive control returned {controlBytes} for a 1MiB array; zero counter values are not evidence of zero allocation.";
            File.WriteAllText(Path.Combine(output,"verified.txt"),FormattableString.Invariant($"PASS: {manifest.cols}x{manifest.rows}, {manifest.chunks.Length} real chunks, {totalBytes} decoded bytes, every decoded string ordinal-identical.\n{allocation}\nExplicit byte-array capacity accounting only: legacy cumulative={legacyExplicit}, reusable scratch={capacity}. Counts buffer allocation + observed MemoryStream capacity growth + ToArray lengths; excludes object headers, returned strings, gzip/hash/file allocations and native memory. Not peak RSS, not a whole-process savings measurement.\nCumulative read/hash/decode time legacy={legacyMs:F3}ms candidate={candidateMs:F3}ms, interleaved order; not a startup or resident-memory measurement.\n{fixtures} malformed/valid fixture checks passed. No map generation, full world preparation, scene load, train run or production input writes.\n"));
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
    }
    static Measure Read(Func<string> read)
    {
        long start=Stopwatch.GetTimestamp(),before=GC.GetAllocatedBytesForCurrentThread();string text=read();
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        return new Measure{text=text,allocated=allocated,milliseconds=(Stopwatch.GetTimestamp()-start)*1000d/Stopwatch.Frequency};
    }
    static int Fixtures(string output)
    {
        string folder=Path.Combine(output,"fixtures");Directory.CreateDirectory(folder);
        var cells=Enumerable.Range(0,4).Select(i=>new MapCellDto{i=i,x=i%2,z=i/2,h=i*1.5f,nb=new[]{(i+1)%4},dn=-1,moi=.3f,frst=.5f,geo=.2f,wd=2,wn=.4f,lv=i%2,ice=i%3,terr=i%4,flat=i==2}).ToArray();
        var dto=new MapDataDto{cols=2,rows=2,cellW=1.7320508f,relief=4.5f,cells=cells};
        var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(dto));string gzipPath=Path.Combine(folder,"cells.gz");
        using(var file=File.Create(gzipPath))using(var gzip=new GZipStream(file,System.IO.Compression.CompressionLevel.Optimal))gzip.Write(bytes,0,bytes.Length);
        string sha;using(var hash=SHA256.Create())using(var file=File.OpenRead(gzipPath))sha=BitConverter.ToString(hash.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        var manifest=new PcgMapArchiveManifest{schemaVersion=1,cols=2,rows=2,cellW=dto.cellW,relief=dto.relief,mapRevision="buffer-fixture",rootOffset=new float[3],
            chunks=new[]{new PcgMapArchiveChunk{file="cells.gz",sha256=sha,col=0,row=0,columns=2,rows=2,decodedBytes=bytes.Length}}};
        string path=Path.Combine(folder,"manifest.json");Action save=()=>File.WriteAllText(path,JsonUtility.ToJson(manifest));save();
        var old=PcgArchiveLegacyRead.Load(path);var current=PcgMapArchive.Load(path);
        if(old.Cells.Length!=4||current.Cells.Length!=4||old.MinHeight!=current.MinHeight||old.MaxHeight!=current.MaxHeight)throw new Exception("Valid fixture map differs");
        for(int i=0;i<4;i++)
        {
            foreach(var field in typeof(MapCell).GetFields(BindingFlags.Instance|BindingFlags.Public)){
                object a=field.GetValue(old.Cells[i]),b=field.GetValue(current.Cells[i]);
                if(a is int[] array){if(!array.SequenceEqual((int[])b))throw new Exception("Neighbour field differs");}
                else if(!Equals(a,b))throw new Exception("Map field differs: "+field.Name);
            }
            foreach(var property in typeof(MapCell).GetProperties(BindingFlags.Instance|BindingFlags.Public))
                if(!Equals(property.GetValue(old.Cells[i]),property.GetValue(current.Cells[i])))throw new Exception("Map property differs: "+property.Name);
        }
        int checks=1;var entry=manifest.chunks[0];
        void RejectBoth(string label){save();bool a=false,b=false;try{PcgArchiveLegacyRead.Load(path);}catch{a=true;}try{PcgMapArchive.Load(path);}catch{b=true;}if(!a||!b)throw new Exception("Malformed archive accepted: "+label);checks++;}
        entry.decodedBytes=bytes.Length-1;RejectBoth("oversized expansion");
        entry.decodedBytes=bytes.Length+1;RejectBoth("truncated expansion");
        entry.decodedBytes=16*1024*1024+1;RejectBoth("declared limit");entry.decodedBytes=bytes.Length;
        entry.sha256=new string('0',64);RejectBoth("bad digest");entry.sha256=sha;
        entry.file="../cells.gz";RejectBoth("path escape");entry.file="cells.gz";
        entry.col=1;RejectBoth("chunk outside map");entry.col=0;
        manifest.chunks=new[]{entry,entry};RejectBoth("duplicate cell coverage");manifest.chunks=new[]{entry};save();
        File.WriteAllText(Path.Combine(output,"fixtures-verified.txt"),"PASS: full valid MapCell field/property/neighbor equality; both decoders reject declared over/under expansion, size cap, digest mismatch, path escape, chunk bounds, duplicate coverage.\n");
        return checks;
    }
}
