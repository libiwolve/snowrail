using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // An art candidate over a signed input. Export the exact resulting cells for ecological review.
    internal static class PeachBasinSurface
    {
        const string Folder="Assets/Editor/PeachBasinV07/";
        [Serializable] sealed class Manifest { public BaseData @base; public int cells; public string deltaCsvSha256; }
        [Serializable] sealed class BaseData { public string file,sha256; }
        public static MapProtectedSurface Prepare(PcgWorldPresentation p,MapData map,PcgLandscapeData source,string output,out HashSet<int> tiles)
        {
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"manifest.json"));
            var csv=Folder+"delta-extra.csv";
            if(AssetDatabase.GetAssetPath(p.landscape.deltaCsv)!=manifest.@base.file ||
                PcgGenerationFingerprint.HashFile(manifest.@base.file)!=manifest.@base.sha256 ||
                PcgGenerationFingerprint.HashFile(csv)!=manifest.deltaCsvSha256)
                throw new InvalidDataException("山形与现役铁路施工地表版本不一致。");
            var baseline=new MapProtectedSurface(map,p.sharedSurface,source.Delta);
            var reserve=new HashSet<int>(p.places.bindings.SelectMany(b=>b.appearance.reservedCells));
            reserve.UnionWith(p.branches.SelectMany(b=>b.railClearance.reservedCells));
            var extra=new Dictionary<int,float>();int wet=0,occupied=0;
            foreach(var line in File.ReadLines(csv).Skip(1)){
                var pair=line.Split(',');int id=int.Parse(pair[0]);float rise=float.Parse(pair[1],CultureInfo.InvariantCulture);
                if(id<0||id>=map.Cells.Length||!(rise>0)||float.IsInfinity(rise))throw new InvalidDataException(line);
                extra.Add(id,rise);
                if(map.Cells[id].HasWater)wet++;
                if(reserve.Contains(id))occupied++;
            }
            if(extra.Count!=manifest.cells)throw new InvalidDataException("山形增量格数不符。");
            // Inward feather from every boundary, including the original rail cut-out and wet banks.
            // The first dry ring stays unchanged so protected corners keep their actual surface height.
            var depth=new Dictionary<int,int>();var queue=new Queue<int>();
            bool Editable(int id)=>extra.ContainsKey(id)&&!reserve.Contains(id)&&!map.Cells[id].HasWater&&!baseline.IsProtected(id);
            foreach(int id in extra.Keys)if(Editable(id)&&map.Cells[id].Neighbours.Any(n=>!Editable(n))){depth.Add(id,0);queue.Enqueue(id);}
            const int feather=12;
            while(queue.Count>0){
                int id=queue.Dequeue(),d=depth[id]+1;if(d>=feather)continue;
                foreach(int n in map.Cells[id].Neighbours)if(Editable(n)&&!depth.ContainsKey(n)){depth.Add(n,d);queue.Enqueue(n);}
            }
            var combined=source.Delta.ToDictionary(e=>e.Key,e=>e.Value);
            var changed=new HashSet<int>();
            foreach(var entry in extra){
                int id=entry.Key;if(!Editable(id))continue;
                float t=depth.TryGetValue(id,out var d)?d/(float)feather:1;
                float lift=entry.Value*t*t*(3-2*t);if(lift<.001f)continue;
                combined.TryGetValue(id,out float start);combined[id]=start+lift;changed.Add(id);
            }
            if(changed.Count==0)throw new InvalidDataException("保护范围之外没有可用山形。");
            var surface=new MapProtectedSurface(map,p.sharedSurface,combined);
            foreach(var id in reserve){
                if(surface.Centre(id)!=baseline.Centre(id)||Enumerable.Range(0,6).Any(k=>surface.Corner(id,k)!=baseline.Corner(id,k)))
                    throw new InvalidDataException("正式占地的格心或角点发生变化："+id);
            }
            var halo=new HashSet<int>(changed);
            for(int pass=0;pass<2;pass++)foreach(int id in halo.ToArray())halo.UnionWith(map.Cells[id].Neighbours);
            int size=p.chunkCells,cols=(map.Cols+size-1)/size;
            tiles=new HashSet<int>(halo.Select(i=>i/map.Cols/size*cols+i%map.Cols/size));
            File.WriteAllLines(Path.Combine(output,"combined-candidate.csv"),new[]{"cell,delta"}.Concat(combined.OrderBy(e=>e.Key).Select(e=>e.Key+","+e.Value.ToString("R",CultureInfo.InvariantCulture))));
            File.WriteAllText(Path.Combine(output,"surface.txt"),$"V07 original {extra.Count}; intersects water {wet}, place/branch reserves {occupied}; applied {changed.Count} after protection and 12-ring shoulders. All {reserve.Count} reserved centres and corners unchanged. Combined candidate only; no ecology or geothermal publication.");
            return surface;
        }
    }
}
