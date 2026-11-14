using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;

namespace Snowrail.ArtTools
{
    // Copy only cached source dependencies into a new source-art folder; never move baseline assets.
    public static class PcgPresentationSourceCopy
    {
        public static string[] DetachLocalSources(string rootAsset,string destination)
        {
            if(!destination.StartsWith("Assets/Art/",StringComparison.Ordinal)||Directory.Exists(destination))
                throw new InvalidOperationException("源素材副本需要新的 Assets/Art 子目录。");
            string owner=Path.GetDirectoryName(rootAsset).Replace('\\','/');
            var dependencies=AssetDatabase.GetDependencies(rootAsset,true);
            var paths=dependencies.Where(p=>p.StartsWith("Assets/Local",StringComparison.Ordinal)).ToArray();
            var copies=paths.ToDictionary(p=>p,p=>destination+"/"+p.Substring("Assets/".Length));
            foreach(var path in copies.Values)Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.Refresh();
            var guids=new Dictionary<string,string>();
            foreach(var pair in copies){
                if(!AssetDatabase.CopyAsset(pair.Key,pair.Value))throw new IOException("Cannot copy source asset: "+pair.Key);
                guids.Add(AssetDatabase.AssetPathToGUID(pair.Key),AssetDatabase.AssetPathToGUID(pair.Value));
            }
            var rewrite=dependencies.Where(p=>p.StartsWith(owner+"/",StringComparison.Ordinal)).Concat(copies.Values).Distinct();
            foreach(var path in rewrite){
                if(!File.Exists(path))continue;
                string first;using(var reader=new StreamReader(path))first=reader.ReadLine();
                if(first==null||!first.StartsWith("%YAML",StringComparison.Ordinal))continue;
                string text=File.ReadAllText(path);
                foreach(var pair in guids)text=text.Replace("guid: "+pair.Key,"guid: "+pair.Value);
                foreach(var pair in copies)text=text.Replace(pair.Key,pair.Value);
                File.WriteAllText(path,text,new UTF8Encoding(false));
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var remaining=AssetDatabase.GetDependencies(rootAsset,true).Where(p=>p.StartsWith("Assets/Local",StringComparison.Ordinal)).ToArray();
            if(remaining.Length>0)throw new InvalidOperationException("源素材仍引用本机缓存："+string.Join(", ",remaining));
            return copies.Select(p=>p.Key+" -> "+p.Value).ToArray();
        }
    }
}
