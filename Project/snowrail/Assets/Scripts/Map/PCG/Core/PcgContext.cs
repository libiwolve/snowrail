using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 一层要用到的全部上下文（数据 + 参数 + 材质 + 挂载点）。
    /// Layer 只读它，不再向外面要参数——这就是"每个零件自带说明书"。
    /// </summary>
    public sealed class PcgContext
    {
        public readonly MapData Data;
        public readonly PcgSettings Settings;
        public readonly Transform Root;
        public readonly Material[] TerrainMats;
        public readonly Material[] WaterKinds;

        public PcgContext(MapData data, PcgSettings settings, Transform root,
                          Material[] terrainMats, Material[] waterKinds)
        {
            Data = data;
            Settings = settings;
            Root = root;
            TerrainMats = terrainMats;
            WaterKinds = waterKinds;
        }

        /// <summary>在这一层自己的根下面挂一个子物体</summary>
        public GameObject CreateChild(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            return go;
        }
    }
}
