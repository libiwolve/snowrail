using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [Serializable]
    public sealed class ExpeditionStationNode
    {
        public string id, label, anchorId;
        [Tooltip("正式事件入口；留空是纯交通地点，不抽随机事件。")]
        public string entryModuleId;
        [Tooltip("本次探险的登车前调查都发布后，才发布此地点事件。")]
        public bool requiresBoardingVisits;
        [Tooltip("离开后回来可再次调查；奖励需另外设置跨事件防重。")]
        public bool repeatOnReturn;
        public string[] neighbours = Array.Empty<string>();
        [Tooltip("启用街道布局时的轴向六边格坐标；不改变沙盘来源身份。")]
        public Vector2Int streetCell;
        public Vector2 buildingOffset;
        public float buildingYaw;
        [Min(.1f)] public float buildingScale = 1;
        [Tooltip("仅用于没有同源房屋的室外地点（如站台）；外观不改变来源坐标、故事或可拾取物。")]
        public GameObject exteriorPrefab;
        [Min(0), Tooltip("室外模型缩放后的占地半径，用于净空与揭雾。")]
        public float exteriorRadius;
        [Min(0), Tooltip("地点周围的景观揭开半径；0沿用通用半径，不改变相邻节点规则。")]
        public float landscapeRevealRadius;
        [Tooltip("展开棋盘单位的地基宽深；零关闭。地基须位于既有建筑净空内。")]
        public Vector2 foundationSize;
        [Tooltip("建筑周围叠加积雪裙边；室外站台或湖岸可关闭并使用原地形。门前连接独立保留。")]
        public bool snowApron = true;
    }

    [Serializable]
    public sealed class ExpeditionStationStreet
    {
        public string from, to;
        public Vector2Int[] cells = Array.Empty<Vector2Int>();
    }

    [CreateAssetMenu(menuName = "Snowrail/探险/固定开局地区")]
    public sealed class ExpeditionStationProfile : ScriptableObject
    {
        [Tooltip("读取事件真实收获，在调查结束后显示结算；不改变发奖规则。")]
        public Snowrail.UI.RewardSummaryStyle rewardPresentation;
        public ExpeditionContextCardSettings contextCards;
        public string spawnNodeId, boardingNodeId;
        [Tooltip("登车行动牌；仅在本地区登车点可用。留空沿用按钮入口。")]
        public string boardingActionCardId;
        [Tooltip("结束地点调查后仍可打开的登车事件；与登车行动牌配套配置。")]
        public string boardingStoryId;
        public bool eventAtSpawn = true;
        public bool unloadPortableCargoOnBoarding;
        public StreetLampGuideSettings lampGuide;
        [Tooltip("登车前须实际发布过事件的地点；只读取本次探险记录。空数组不限制。")]
        public string[] requiredVisitsBeforeBoarding = Array.Empty<string>();
        [Tooltip("可关闭的开局操作提示与主角念白；只读剧情状态，不结算奖励。")]
        public ExpeditionGuidanceSettings guidance;
        [Tooltip("本地区专用地形配方；指定后规划、地形与同源数据范围使用其网格尺寸。留空沿用场景配方。")]
        public ExpeditionWorldArt worldArt;
        [Min(0), Tooltip("固定地区的地形投影比例下限（棋盘单位/沙盘单位）；0 沿用自动取景。提高时显示更近的同源地形，不改变站台、铁路或地点坐标。")]
        public float minimumTerrainProjectionScale;
        [Min(0), Tooltip("建筑模型的独立展示比例；0 随来源范围自动计算。固定布局可指定，避免某一建筑移动导致其他房屋缩放；不改变地形投影或来源坐标。")]
        public float modelProjectionScale;
        public ExpeditionStationNode[] nodes = Array.Empty<ExpeditionStationNode>();
        [Header("展开后的六边街道（不修改沙盘坐标）")]
        public bool useHexStreets;
        [Header("逐格探险")]
        public bool walkEveryCell;
        [Tooltip("可替换的棋子外观，原点在脚底；留空使用冬衣棋子。")]
        public GameObject travelerPrefab;
        [Tooltip("路边植被与纸板小演出；不结算资源或替代正式事件链。")]
        public ExpeditionWaysideSettings wayside;
        [Tooltip("逐格落脚声音；留空关闭，声源随本次地图销毁。")]
        public ExpeditionFootstepSettings footsteps;
        [Tooltip("独立棋盘降雪；复用沙盘天气与雪色，留空关闭。")]
        public ExpeditionWeatherSettings weather;
        [Tooltip("探险环境声音；共享 Intro 轮播与风雪，留空关闭。")]
        public ExpeditionAmbienceSettings ambience;
        public ExpeditionLightingSettings lighting;
        [Min(1)] public int minutesPerCell = 1;
        [Range(1, 4)] public int sightCells = 2;
        [Min(.1f)] public float maximumStepHeight = .7f;
        [Min(2)] public float followViewHalfHeight = 4.6f;
        [Min(.2f)] public float streetRadius = 1;
        public Vector2 streetOrigin;
        public Color streetColor = new Color(.52f, .66f, .72f);
        public Color streetRimColor = new Color(.24f, .34f, .39f);
        public Color courtyardColor = new Color(.84f, .87f, .86f);
        [Range(0, .15f), Tooltip("路格边缘倒角宽度，相对路格半径；0保留直边。")]
        public float streetBevel = .055f;
        [Min(0), Tooltip("高差路格之间的阶梯最大单级高度；0关闭，仅改变外观。")]
        public float streetStairRise;
        public ExpeditionStationStreet[] streets = Array.Empty<ExpeditionStationStreet>();
        [Tooltip("可自由走动的铺装院落格，与街道共用高度、净空和行走数据；不增加事件点。")]
        public Vector2Int[] courtyardCells = Array.Empty<Vector2Int>();
        [Tooltip("展开后的厂院陈设；占地同时用于树木净空和行走阻挡。")]
        public ExpeditionStationProp[] props = Array.Empty<ExpeditionStationProp>();
        [Min(0), Tooltip("房屋与陈设外围的植被退让距离，不阻止玩家走进空地。")]
        public float vegetationMargin;
        [Tooltip("适应高差的厂院地基材质，只用于启用了地基的地点或陈设。")]
        public Material foundationMaterial;

        public Vector2 StreetPoint(Vector2Int cell) => streetOrigin + streetRadius *
            new Vector2(1.7320508f * (cell.x + .5f * cell.y), 1.5f * cell.y);
    }

    [Serializable]
    public sealed class ExpeditionStationProp
    {
        public string label;
        [Tooltip("现有路灯关联的地点 ID；留空是普通环境陈设。位置仍由本条陈设配置决定。") ]
        public string lampLocationId;
        public GameObject prefab;
        public Vector2 position;
        public float yaw;
        [Min(.1f)] public float scale = 1;
        [Tooltip("模型本地XZ占地，含少量行走余量。随朝向与缩放变换。")]
        public Vector2 footprint = Vector2.one;
        [Tooltip("按整个占地的最高地面放置并补实心基础，防止跨格穿入雪地。")]
        public bool foundation;

        public Bounds Clearance
        {
            get
            {
                float a = yaw * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                return new Bounds(new Vector3(position.x, 0, position.y),
                    new Vector3((c * footprint.x + s * footprint.y) * scale, 100,
                        (s * footprint.x + c * footprint.y) * scale));
            }
        }
    }
}
