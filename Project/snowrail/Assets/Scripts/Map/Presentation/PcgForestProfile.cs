using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/权威生态植被")]
    public sealed class PcgForestProfile : ScriptableObject
    {
        [Tooltip("烘焙远景基础颜色与法线，运行时使用与三维树相同的场景光照；修改后须重烘远景图集。")]
        public bool relightOverview;
        public int seed = 12941;
        [Range(0, .99f)] public float minimumForest = .35f;
        [Range(0, 8)] public float density = 2;
        [Tooltip("可选的林群分布试验。保留原群落、水域、坡度和净空限制；留空完全使用归档森林权重。")]
        public PcgWoodlandDistribution woodland;
        [Range(.25f, 3)] public float densityExponent = 1.5f;
        [Min(0)] public float maximumSlope = .75f;
        [Min(0)] public int bankClearCells = 1;
        [Min(.1f)] public float treeHeight = 2.8f;
        [Range(0, .8f)] public float heightVariation = .25f;
        [Tooltip("林缘幼树的相对高度。1 保持原高度；越接近林分密度门槛，矮树越明显。")]
        [Range(.4f,1)] public float fringeHeight = 1;
        [Tooltip("三种树形：针叶、层叠针叶、枯木。权重按总和归一化。")]
        public Vector3 variantWeights = new Vector3(.48f, .38f, .14f);
        [Tooltip("与远景图集三个列一一对应的模型。模型基准高度由referenceHeight指定。")]
        public Mesh[] variants = new Mesh[3];
        [Min(.01f)] public float referenceHeight = 4;
        [Tooltip("可选：共用群落规则、近树模型和远景图集的配色。留空保留原色。")]
        public PcgForestPalette palette;
        [Tooltip("每棵树固定的明暗/冷暖微差幅度；零保持旧版。近远表现共用同一采样值。")]
        public Vector2 colorVariation;
        public Material nearMaterial;
        [Tooltip("近景复用树模型，分块保存实例记录；关闭时保留旧的合并网格方式。需主动重生成。")]
        public bool shareTreeModels;
        [Tooltip("生成新的程序树模板库时使用；已编辑的Prefab及已有世界不会被自动重建。")]
        public PcgTreeSnowStyle templateSnow;
        public Material overviewMaterial;
        public MapDetailProfile detail;
        public MapStreamingProfile budget;
        public Mesh Model(PcgForestTree tree)=>palette?palette.Model(tree.palette,tree.variant,variants):variants[tree.variant];
    }
}

