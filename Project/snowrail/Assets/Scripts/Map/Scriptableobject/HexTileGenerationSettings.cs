using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[CreateAssetMenu(menuName ="TileGen/GenerationSettings")]
public class HexTileGenerationSettings : ScriptableObject
{
    public enum TileType
    {
        Standerd,
        Grass,
        Snow,
    }

    public GameObject Stardard;
    public GameObject Grass;
    public GameObject Snow;

    [Header("连片地形（菜单 Tools ▸ Snowrail ▸ 生成连片地形 用这几个数）")]
    [Tooltip("随机种子。同一个种子加同一张地图 = 逐格一模一样的结果；换个数字就换一张地图。")]
    public int terrainSeed = 20261012;

    [Tooltip("噪声密度。数越大，地块越碎越小；数越小，地块越大越整。0.12 是在现网上实测出来的值。")]
    [Range(0.02f, 0.60f)]
    public float terrainNoiseScale = 0.12f;

    [Tooltip("噪声层数。1 层只有大块；层数越多越大块套小块，越像自然地形。")]
    [Range(1, 5)]
    public int terrainOctaves = 3;

    [Tooltip("平滑轮数。每轮让每格跟邻居投票、少数服从多数，把锯齿边抹圆；轮数越多越圆，也越糊。")]
    [Range(0, 6)]
    public int terrainSmoothRounds = 2;

    [Tooltip("雪原（干燥区）占比。想让雪跑到山顶就把这个值和草地占比一起调。")]
    [Range(0f, 1f)]
    public float terrainSnowShare = 0.425f;

    [Tooltip("草地（湿润区）占比。剩下的是 Standard 裸地，所以这两个数加起来不能超过 1。")]
    [Range(0f, 1f)]
    public float terrainGrassShare = 0.222f;

    [Header("高度起伏（整格抬升；幅度填 0 = 完全退回原来的纯平）")]
    [Tooltip("最高处比最低处高多少米。格心间距实测 1.732 米 ⇒ 0.87 ≈ 半格宽；0 = 一格都不抬。")]
    [Range(0f, 2f)]
    public float heightAmplitude = 1.2f;

    [Tooltip("高度噪声密度（只在取消勾选 heightFollowsTerrain 时才用得上）。数越小，山坡越大块越缓；数越大，起伏越碎越像疙瘩。")]
    [Range(0.005f, 0.30f)]
    public float heightNoiseScale = 0.035f;

    [Tooltip("高度平滑轮数。每轮让每格跟邻居取平均，把尖峰抹圆；轮数越多越平缓（也更平）。")]
    [Range(0, 8)]
    public int heightSmoothRounds = 3;

    [Tooltip("勾上 = 高度与地形共用同一张噪声场（雪原落在低处、裸地与草地在高处，看着像有设计的地图）；取消 = 高度另用 heightNoiseScale 那一套噪声，与地形互不相干。")]
    public bool heightFollowsTerrain = true;

    public GameObject GetTile(TileType tileType)
    {
        switch (tileType)
        {
            case TileType.Standerd:
                return Stardard;
            case TileType.Grass:
                return Grass;
            case TileType.Snow:
                return Snow;
        }
        return null;
    }

}
