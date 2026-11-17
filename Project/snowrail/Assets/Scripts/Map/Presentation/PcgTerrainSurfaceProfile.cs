using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/受保护地形坡面")]
    public sealed class PcgTerrainSurfaceProfile : ScriptableObject
    {
        [Tooltip("已包含实际城镇外观/站台/货场占地的本地世界配方。")]
        public PcgWorldRecipe world;
        [Min(0),Tooltip("在既有铁路/聚落净空之外再保留的米数；不缩减权威占地。")]
        public float extraProtectionMargin=.25f;
        [Range(0,3),Tooltip("水域以外保留原表面的邻格环数。")]
        public int shoreRings=1;
        [Tooltip("自然河道使用相邻水格共同坡面，保留格中心高度、湖面和铁路/聚落占地。建议岸边保留环数为0；关闭时保留旧的逐格水面。")]
        public bool continuousRivers;
        [Tooltip("远景保留天然河道及紧邻河岸的原始面，避免岸线颜色被简化三角形横向拉伸。")]
        public bool preserveRiverOverview;
        [Range(0,8),Tooltip("在未占用的干岸上缓和湖边高差的宽度（米）。0保持原岸线；湖面、河格和铁路占地不变。")]
        public float lakeBankWidth;
        [Range(0,8),Tooltip("湖岸缓坡靠近锁定的陆地/工程时，在这段距离内渐退，避免在路基边缘挖出凹口。")]
        public float lakeBankClearance;
        [Tooltip("可选：局部改造外围使用的同源地表配方。留空时整张地图使用本配方。")]
        public PcgTerrainSurfaceProfile surroundings;
        public Vector2 regionCentre;
        [Min(0)] public float regionInnerRadius;
        [Min(0)] public float regionOuterRadius;
        [Range(2,16),Tooltip("远景尝试合并的最大格宽；不合格区域自动细分。")]
        public int overviewBlockCells=8;
        [Range(0,.1f),Tooltip("远景相对共同地表允许的最大垂直误差；低于俯视树卡0.12米抬高量。保护格仅允许数值误差。")]
        public float overviewMaxError=.08f;
        [Tooltip("近远景使用原始地表共同法线并共享顶点；只改变表现，不改变地形几何或高度查询。")]
        public bool sharedTopNormals;
        [Range(0,1),Tooltip("干地角点向本格中心高程靠拢的比例。0为连续坡面，1为逐格平台（仍受下项限幅）。")]
        public float hexFaceBias;
        [Min(0),Tooltip("每侧格角相对连续坡面的最大垂直偏移（米）。相邻两侧新生台阶不超过该值的两倍。")]
        public float maxHexCornerOffset=.14f;

        public void Validate()
        {
            if(!world||!Finite(hexFaceBias)||hexFaceBias<0||hexFaceBias>1||!Finite(maxHexCornerOffset)||maxHexCornerOffset<0||float.IsNaN(extraProtectionMargin)||float.IsInfinity(extraProtectionMargin)
                ||extraProtectionMargin<0||extraProtectionMargin>20||shoreRings<0||shoreRings>3
                ||float.IsNaN(lakeBankWidth)||float.IsInfinity(lakeBankWidth)||lakeBankWidth<0||lakeBankWidth>8
                ||float.IsNaN(lakeBankClearance)||float.IsInfinity(lakeBankClearance)||lakeBankClearance<0||lakeBankClearance>8
                ||overviewBlockCells<2||overviewBlockCells>16||float.IsNaN(overviewMaxError)||float.IsInfinity(overviewMaxError)||overviewMaxError<0||overviewMaxError>.1f)
                throw new InvalidOperationException("连续坡面需要有效世界配方、保护边距和岸线配置。");
            if(surroundings&&(surroundings==this||surroundings.surroundings||surroundings.world!=world||
                !(regionInnerRadius>=0&&regionOuterRadius>regionInnerRadius)||float.IsInfinity(regionOuterRadius)||
                !Finite(regionCentre.x)||!Finite(regionCentre.y)))throw new InvalidOperationException("局部地表必须有同源外围配方与有效过渡半径。");
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }
}

