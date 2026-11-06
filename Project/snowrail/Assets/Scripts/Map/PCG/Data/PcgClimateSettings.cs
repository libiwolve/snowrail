using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>一处地热（让附近的湖/河留敞水）。位置与半径都是「归一化」的：0~1 相对地图左下角。</summary>
    [System.Serializable]
    public sealed class IceHotSpot
    {
        [Tooltip("归一化位置（0~1，相对地图左下角）。0.22/0.30 = 偏左偏下")]
        public Vector2 position = new Vector2(0.5f, 0.5f);

        [Tooltip("这里比周围暖多少度（℃）。大到 10 以上就能让湖心不冻")]
        public float warmDegrees = 12f;

        [Tooltip("影响半径（归一化）。0.20 ≈ 图宽的 1/5；写 4.0 会让全图都吃满加成")]
        public float radius = 0.20f;
    }

    /// <summary>
    /// 气候与冰的全部旋钮。以前这些数写死在 Python 脚本里（改一次要重跑生成链路），
    /// 现在搬到这里，在 Inspector 里改完点「清除地图 → 生成地图」就生效。
    ///
    /// 机制：先给每个格子算一个温度 T，再把 T 换成「冷度」0~1，
    /// 最后由冷度决定冰的档位（敞水 / 冰边 / 冰盖 / 雪盖）。
    /// 湖是「整湖先定温」——所以有的湖整片冻实、有的湖只冻一圈冰边、湖心还是水。
    /// </summary>
    [CreateAssetMenu(fileName = "PcgClimate", menuName = "Snowrail/地图 PCG 气候与冰")]
    public sealed class PcgClimateSettings : ScriptableObject
    {
        [Header("总开关")]
        [Tooltip("勾上 = 生成地图时用这份设置重算冰；关掉 = 直接用 JSON 里 Python 算好的冰")]
        public bool applyOnLoad = true;

        [Header("温度场（℃）")]
        [Tooltip("谷底基准温度。想整体更冷就往负数调（例如 -2）")]
        public float valleyTemp = 4f;

        [Tooltip("每升高一整段高度（从最低到最高）降温多少度。30 ⇒ 山顶比谷底冷 30℃")]
        public float lapseRate = 30f;

        [Tooltip("气候噪声幅度：不同区域的冷暖斑块有多大差别（℃）")]
        public float climateAmp = 6f;

        [Tooltip("气候噪声的波长（归一化，0.16 ≈ 图宽的 1/6）。越大斑块越大、湖之间的差别越少")]
        public float climateScale = 0.16f;

        [Tooltip("内陆性降温幅度：离地图边界越远越冷（℃）。0 = 关闭")]
        public float inlandAmp = 5f;

        [Header("冷度换算")]
        [Tooltip("这个温度及以下 = 完全不冷（冷度 0）")]
        public float coldZero = 2f;

        [Tooltip("从这个温度再往下降多少度 ⇒ 冷度到 1。16 ⇒ 降到 -14℃ 就是「最冷」")]
        public float coldSpan = 16f;

        [Header("河（急流不冻）")]
        [Tooltip("一格「正常落差」= 全图高差 × 这个比例，用来把坡度归一化")]
        public float steepSlopeRatio = 0.10f;

        [Tooltip("归一化坡度超过它 ⇒ 急流，直接不冻")]
        public float steepThreshold = 0.55f;

        [Tooltip("流速对冻结的抑制强度。越大 ⇒ 越难冻（1.55 是我实测的默认值）")]
        public float speedDamping = 1.55f;

        [Tooltip("三级支流的额外冻结加成（水浅、流慢，更容易冻）")]
        public float level3Bonus = 0.10f;

        [Header("冰档阈值（冷度）")]
        [Tooltip("超过它 ⇒ 冰边（半冻）")]
        public float edgeAt = 0.30f;

        [Tooltip("超过它 ⇒ 冰盖")]
        public float solidAt = 0.52f;

        [Tooltip("超过它 ⇒ 雪盖（看不出是水，最冷的一档）")]
        public float snowAt = 0.72f;

        [Header("湖")]
        [Tooltip("面积小于这个格数的湖当成水洼：不管圈数，直接冻实")]
        public int smallLakeArea = 12;

        [Tooltip("湖「冻到第几圈」的公式：round(冷度 × (最大圈数 + 这个值))。调大 ⇒ 冻得更深。★ 2026-11-03 从 1.35 降到 0.15：原来 1.35 会把冻圈推到最大圈数之外，整片湖冻实、一棵水洞都没有")]
        public float lakeRingExtra = 0.15f;

        [Tooltip("★ 面积 ≥ 这个格数的湖，湖心才留水洞；比它小的湖不保底、该冻就冻实（小水洼本来就是一坨冰）。和 smallLakeArea 一起构成三档：< smallLakeArea 水洼冻实 / 中间档按冻圈公式算 / ≥ 这个值 湖心留 lakeOpenRings 圈敞水")]
        public int lakeOpenArea = 60;

        [Tooltip("★ 大湖（面积 ≥ lakeOpenArea）的湖心至少留几圈敞水（0 = 不保底，可能整湖冻实）。现实里大湖岸边先冻、湖心最后冻")]
        public int lakeOpenRings = 2;

        [Tooltip("每个湖额外的温度抖动（±℃，同温的两个湖也会冻得不一样）")]
        public float lakeTempJitter = 1.5f;

        [Tooltip("冻区外沿铺几圈「冰边」。1 = 一圈半冻；2 = 两圈过渡")]
        public int iceEdgeRings = 1;

        [Header("平地积水")]
        [Tooltip("平地积水格的额外冻结加成（小水坑比河更容易冻）")]
        public float flatWetBonus = 0.12f;

        [Header("地热")]
        [Tooltip("在这里加几处地热，让个别湖/河留敞水。留空 = 没有地热")]
        public IceHotSpot[] hotSpots = new IceHotSpot[0];

        /// <summary>把温度换成冷度 0~1（越高越冷）。</summary>
        public float ColdOf(float temperature)
        {
            float span = Mathf.Max(0.001f, coldSpan);
            return Mathf.Clamp01((coldZero - temperature) / span);
        }

        /// <summary>冷度 ⇒ 冰档位：0 敞水 / 1 冰边 / 2 冰盖 / 3 雪盖。</summary>
        public int KindOf(float cold)
        {
            if (cold >= snowAt) return 3;
            if (cold >= solidAt) return 2;
            if (cold >= edgeAt) return 1;
            return 0;
        }

        /// <summary>新建一份带默认值的设置（编辑器里由菜单落成 .asset）。</summary>
        public static PcgClimateSettings CreateDefault()
        {
            var s = CreateInstance<PcgClimateSettings>();
            s.hotSpots = new[]
            {
                new IceHotSpot { position = new Vector2(0.22f, 0.30f), warmDegrees = 12f, radius = 0.20f },
                new IceHotSpot { position = new Vector2(0.72f, 0.62f), warmDegrees = 13f, radius = 0.17f },
                new IceHotSpot { position = new Vector2(0.45f, 0.85f), warmDegrees = 11f, radius = 0.15f },
            };
            return s;
        }
    }
}
