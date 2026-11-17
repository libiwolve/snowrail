using System;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/地图输入/分块归档")]
    public sealed class PcgArchiveMapSource : PcgMapSource,IPcgFileInput
    {
        public string manifestFile;
        public string expectedRevision;
        public override string Revision => ReadManifest().mapRevision;
        public System.Collections.Generic.IEnumerable<string> InputFiles
        {
            get
            {
                string manifest=ManifestPath,folder=Path.GetDirectoryName(manifest);
                yield return manifest;
                foreach(var chunk in ReadManifest().chunks)
                {
                    string path=Path.GetFullPath(Path.Combine(folder,chunk.file));
                    if(!path.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("地图分块文件越出归档目录。");
                    yield return path;
                }
            }
        }

        public string ManifestPath
        {
            get
            {
                if (string.IsNullOrWhiteSpace(manifestFile)) throw new InvalidOperationException(name + ": 未指定地图归档。");
                string root = Path.GetFullPath(Application.streamingAssetsPath);
                string path = Path.GetFullPath(Path.Combine(root, manifestFile));
                if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(name + ": 地图归档必须位于 StreamingAssets 内。");
                return path;
            }
        }

        public PcgMapArchiveManifest ReadManifest()
        {
            var manifest = PcgMapArchive.ReadManifest(ManifestPath);
            if (string.IsNullOrWhiteSpace(expectedRevision) || manifest.mapRevision != expectedRevision)
                throw new InvalidDataException(name + ": 地形版本与配方不一致，请明确更新数据绑定。");
            return manifest;
        }

        public override Vector3 RootOffset
        {
            get { var p = ReadManifest().rootOffset; return new Vector3(p[0], p[1], p[2]); }
        }

        public override MapData Load()
        {
            ReadManifest();
            return PcgMapArchive.Load(ManifestPath);
        }
    }
}
