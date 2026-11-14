using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only bridge declarations, bound to the same published curve and terrain.</summary>
    public static class PcgBridgeInput
    {
        [Serializable] public sealed class FileData {public Publication publish;public Entry[] crossings;}
        [Serializable] public sealed class Publication {public string pHash,mapRevision,curveFile;public int crossings;}
        [Serializable] public sealed class Entry {public string kind;public float sStart,sEnd,railTopStart,railTopEnd;}
        public static FileData Read(PcgWorldRecipe world,RailCurveSource rail,out string fileHash)
        {
            if(!(world.settings.layoutSource is PcgJsonLayoutSource layout) || rail.Curves.Length!=1)
                throw new InvalidOperationException("桥梁预览需要明确的JSON布局和单条正式曲线。");
            string root=Path.GetFullPath(Application.streamingAssetsPath);
            string path=ResolveWithin(root,layout.railwayFile);
            byte[] bytes=System.IO.File.ReadAllBytes(path);
            using(var sha=SHA256.Create())fileHash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
            var file=JsonUtility.FromJson<FileData>(System.Text.Encoding.UTF8.GetString(bytes));
            if(file?.publish==null || file.crossings==null || file.publish.pHash!=rail.File.pHash ||
                file.publish.mapRevision!=world.mapSource.Revision || file.publish.crossings!=file.crossings.Length)
                throw new InvalidOperationException("桥梁声明与已验证的线路/地形版本不匹配。");
            // A publication names its sibling curve. The world names it from StreamingAssets.
            string declared=ResolveWithin(Path.GetDirectoryName(path),file.publish.curveFile);
            string loaded=ResolveWithin(root,world.curveFile);
            if(!string.Equals(declared,loaded,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("桥梁声明指向的曲线并非世界实际加载的文件。");
            foreach(var crossing in file.crossings)
                if(crossing==null || !Finite(crossing.sStart) || !Finite(crossing.sEnd) || crossing.sStart<0 || crossing.sEnd<=crossing.sStart || crossing.sEnd>rail.Curves[0].length+.01f)
                    throw new InvalidOperationException("桥梁声明包含无效的连续弧长区间。");
            return file;
        }
        internal static string ResolveWithin(string folder,string relative){
            if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative))
                throw new InvalidDataException("发布文件必须使用目录内的相对路径。");
            string root=Path.GetFullPath(folder),path=Path.GetFullPath(Path.Combine(root,relative));
            if(!path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("发布文件越出其所属目录。");
            return path;
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
