using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 程序化地图的一层（乐高块）。每层自己建自己的 GameObject、自己攒 mesh，
    /// 加新东西 = 新增一个实现类并在 PcgMapGenerator 里注册，不用改别人的代码。
    /// </summary>
    public interface IPcgLayer
    {
        /// <summary>显示名（Hierarchy 里那个物体的名字 / 日志用）</summary>
        string Name { get; }

        /// <summary>是否启用（关掉就不生成这一层）</summary>
        bool Enabled { get; }

        /// <summary>生成这一层，返回自己的根物体（由 Generator 决定挂在哪）</summary>
        GameObject Build(PcgContext context);
    }
}
