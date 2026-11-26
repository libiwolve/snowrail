using UnityEngine;

namespace Snowrail.Exploration
{
    // Shared presentation and walking settings; authored station stories stay in StationProfile.
    public abstract class ExpeditionAreaProfile : ScriptableObject
    {
        [Tooltip("读取事件真实收获，在调查结束后显示结算；不改变发奖规则。")]
        public Snowrail.UI.RewardSummaryStyle rewardPresentation;
        public ExpeditionContextCardSettings contextCards;
        [Tooltip("登车行动牌；仅在本地区登车点可用。留空沿用按钮入口。")]
        public string boardingActionCardId;
        [Tooltip("结束地点调查后仍可打开的登车事件；与登车行动牌配套配置。")]
        public string boardingStoryId;
        public bool unloadPortableCargoOnBoarding;
        [Tooltip("本地区专用地形配方；指定后规划、地形与同源数据范围使用其网格尺寸。留空沿用场景配方。")]
        public ExpeditionWorldArt worldArt;
        [Header("逐格探险")]
        public bool walkEveryCell;
        [Tooltip("可替换的棋子外观，原点在脚底；留空使用冬衣棋子。")]
        public GameObject travelerPrefab;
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
    }
}
