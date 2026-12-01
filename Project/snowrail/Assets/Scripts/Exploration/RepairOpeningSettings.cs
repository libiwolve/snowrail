using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/开场/修车棚开场配置")]
    public sealed class RepairOpeningSettings : ScriptableObject
    {
        [Header("剧情与初始手牌")]
        public string storyId = "EVS-repair-opening";
        public CardData wrench;
        public CardData water;
        public CardData cannedFood;
        public CardData map;
        public string repairDemand = "DMD-opening-repair";
        public string repairedNode = "NOD-opening-repaired";
        [Range(0, 1439)] public int dawnMinutes = 330;
        public bool dawnLighting = true;
        public Color dawnLightColor = new Color(.65f, .73f, .9f);
        [Range(0, 2)] public float dawnLightIntensity = .65f;
        [Header("室内表现（仅这段开场）")]
        public Texture2D roomBackground;
        public Texture2D platformBackground;
        public GameObject roomPlaceCard;
        public string roomTitle = "当前地点 · 修车棚";
        public Color tabletop = new Color(.23f, .17f, .12f, 1);
        public Texture2D tabletopTexture;
        [Header("加载时的修理声与入场")]
        [TextArea(3,5)] public string loadingBackground;
        [Min(0)] public float loadingReadingSeconds=8f;
        [Tooltip("加载转场按顺序显示的五格漫画，文字按 loadingComicCaptions 对应。")]
        public Texture2D[] loadingComic = Array.Empty<Texture2D>();
        [TextArea]
        public string[] loadingComicCaptions = Array.Empty<string>();
        [Min(.1f)] public float loadingPanelInterval = 2.8f;
        [Min(0)] public float loadingComicRevealSeconds = .25f;
        public AudioClip repairLeadSound;
        [Range(0,1)] public float repairLeadVolume=.35f;
        [Min(0)] public float arrivalFadeSeconds=1.2f;
        [Min(1)] public float maximumSilentCaptionSeconds=6f;
        [Range(0, 1)] public float voiceVolume = .85f;
        [Header("棚内广播（以步行棋子到房屋的距离衰减，不受镜头缩放影响）")]
        public string radioNodeId = "A3";
        [Min(0), Tooltip("距修车棚中心的满音量范围；默认到棚前出生格，离棚即开始渐弱。")]
        public float radioNearDistance = 3.5f;
        [Min(.01f), Tooltip("距修车棚中心超过此距离时听不见；往回走会恢复，跳跃高度和镜头缩放不影响音量。")]
        public float radioFarDistance = 14f;
        [Header("修好后在普通操作中喝水")]
        [Range(0, 100)] public float startingHydration = 10f;
        [TextArea] public string drinkCaption = "在这之前先补点水吧。";
        public AudioClip drinkVoice;
        [Min(0)] public float drinkGuideDelaySeconds = 3f;
        [Min(0)] public float guideSequenceGapSeconds = 1f;
        [Min(0), Tooltip("补水台词播完后的广播等待秒数；不等待玩家喝水或关闭牌桌。")]
        public float radioDelayAfterDrinkCaption = 5f;
        [TextArea] public string radioCaption;
        public AudioClip radioVoice;
        [Header("无卡独白的阅读停留")]
        [Min(1)] public float captionCharactersPerSecond = 5f;
        [Min(1)] public float minimumCaptionSeconds = 3f;
        [Header("收拾出门转场")]
        [Min(0)] public float departureFadeOutSeconds = .45f;
        [Min(0)] public float departureBlackSeconds = .15f;
        [Min(0)] public float departureFadeInSeconds = .65f;
        [Tooltip("按剧情节点绑定字幕和录好的配音。音频留空时只显示字幕。")]
        public Beat[] beats = Array.Empty<Beat>();
        [Serializable] public sealed class Beat
        {
            public string moduleId;
            [TextArea(2, 5)] public string caption;
            public AudioClip voice;
            [Tooltip("显示在字幕下的操作提示，不属于配音文本。")]
            public string continueHint;
            [Min(0), Tooltip("本张卡自动继续前的最短可见时间；0 使用全局阅读时间，仍允许手动继续。")]
            public float minimumVisibleSeconds;
            [Tooltip("等字幕阅读时间与录音结束后才允许继续；不自动推进。适合故障展示和广播。")]
            public bool waitForReading;
            public bool platform;
            [Tooltip("叙事 node 在字幕/配音播完后自动继续，玩家也可点击提前继续。不会自动提交动作或领取奖励。")]
            public bool automaticContinue;
        }
    }
}
