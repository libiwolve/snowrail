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
