using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/山地冰川露面")]
    public sealed class AtlasGlacierProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("只显露原自然数据中积雪覆盖较高且提供融水的山地。")] [Range(.1f,1)] public float minimumCover=.65f;
        [Tooltip("每个来源粗格内的露冰半径，占粗格半径比例。")] [Range(.2f,.9f)] public float patchRadius=.72f;
        [Tooltip("已有山阶侧面显示的冰层深度，不改变地面高度。")] [Range(.1f,2)] public float iceBandDepth=.75f;
        [Range(0,1)] public float crackChance=.3f;
        public Material surface,edge,crack;
        public void Validate(){if(enabledLayer&&(!surface||!edge||!crack||minimumCover<.1f||minimumCover>1||patchRadius<.2f||patchRadius>.9f||iceBandDepth<.1f||iceBandDepth>2||crackChance<0||crackChance>1))
            throw new InvalidOperationException("山地冰川露面配置或材质无效。");}
    }
}
