using System;
using UnityEngine;
namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/原生网格烘焙配方")]
    public sealed class MapNativeMeshBakeRecipe : ScriptableObject
    {
        public MapNativeChunkCatalog catalog;
        [Tooltip("相对 StreamingAssets/WildernessChunks 的地块文件。只重建发生变化的条目。")]
        public string[] relativeFiles=Array.Empty<string>();
    }
}
