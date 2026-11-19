using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/已烘焙网格清单")]
    public sealed class MapNativeChunkCatalog : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string relativeFile,bundleFile,meshName;
            public uint crc;
            public long meshBytes;
            public int vertices,indices;
            public Bounds nearBounds;
            public string sourceSha256,bundleSha256;
        }
        public Entry[] entries=Array.Empty<Entry>();
        public Entry Find(string relativeFile){foreach(var e in entries)if(e!=null&&e.relativeFile==relativeFile)return e;return null;}
    }
}
