using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/六边冰口边缘")]
    public sealed class PcgFrozenLakeProfile : ScriptableObject
    {
        public bool enabled=true;
        [Tooltip("只修饰现有湖格中 Ice>0 与 Ice=0 的交界；不挖洞、不改变冻结和通行数据。")]
        public Material material;
        [Min(.01f)] public float lipWidth=.24f;
        [Min(.01f)] public float lipHeight=.12f;
        [Min(.001f)] public float surfaceLift=.012f;
        public Color topColor=new Color(.78f,.87f,.89f);
        public Color edgeColor=new Color(.46f,.65f,.71f);
        public void Validate()
        {
            if(!material||!float.IsFinite(lipWidth)||lipWidth<.01f||lipWidth>.6f||
               !float.IsFinite(lipHeight)||lipHeight<.01f||lipHeight>.5f||
               !float.IsFinite(surfaceLift)||surfaceLift<.001f||surfaceLift>.05f)
                throw new InvalidOperationException("六边冰缘需要材质及有效的宽度、高度和表面偏移。");
        }
    }
}
