using UnityEngine;
namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/分块加载预算")]
    public sealed class MapStreamingProfile : ScriptableObject
    {
        public MapNativeChunkCatalog nativeMeshes;
        [Min(1)] public int maxResidentChunks = 4;
        [Tooltip("Resident mesh payload budget; excludes overview assets, in-flight data and engine overhead.")]
        [Min(1)] public int maxMeshMiB = 16;
        [Min(0)] public float releaseDelay = 2;
        [Min(0)] public float prefetchRadius = 22;
        [Tooltip("加载候选优先级的最长刷新间隔。0为每帧；近远需求或预算变化立即刷新。可见性、双镜头绘制、上传和释放仍每帧执行。")]
        [Range(0,.25f)] public float selectionRefreshSeconds;
        [Range(.1f,1)] public float cameraPrefetchRatio = .75f;
    }
}
