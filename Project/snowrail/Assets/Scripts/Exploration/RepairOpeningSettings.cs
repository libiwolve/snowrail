using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/开场/修理室开场配置")]
    public sealed class RepairOpeningSettings : ScriptableObject
    {
        [Header("剧情与初始手牌")]
        public string storyId = "EVS-repair-opening";
        public CardData wrench;
        public CardData water;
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
        public string roomTitle = "当前地点 · 修理室";
        public Color tabletop = new Color(.23f, .17f, .12f, 1);
        public Texture2D tabletopTexture;
        [Header("加载时的修理声与入场")]
        public AudioClip repairLeadSound;
        [Range(0,1)] public float repairLeadVolume=.35f;
        [Min(0)] public float arrivalFadeSeconds=1.2f;
        [Min(1)] public float maximumSilentCaptionSeconds=6f;
        [Range(0, 1)] public float voiceVolume = .85f;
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
            [Tooltip("等字幕阅读时间与录音结束后才允许继续；不自动推进。适合故障展示和广播。")]
            public bool waitForReading;
            public bool platform;
            [Tooltip("叙事 node 在字幕/配音播完后自动继续，玩家也可点击提前继续。不会自动提交动作或领取奖励。")]
            public bool automaticContinue;
        }
    }
}
