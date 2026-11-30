using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/地点与天气信息牌")]
    public sealed class ExpeditionContextCardSettings : ScriptableObject
    {
        [Serializable] public sealed class Place
        {
            public string nodeId, cardId;
            [Tooltip("与手牌共用卡模与纸张材质的信息牌，不加入手牌或事件牌库。")]
            public GameObject modelPrefab;
            [Tooltip("源插画参考；实际显示由 modelPrefab 的牌面材质决定。替换插画后同步对应预制体材质，保留现有引用；旧批量烘焙工具已停用。")]
            public Texture2D artwork;
            [Tooltip("已看见的地点在路线预览中的简短意图，不承诺尚未获得的奖励。")]
            public string routeHint;
            public bool interior;
            [TextArea] public string description;
        }
        [Serializable] public sealed class Weather
        {
            public WeatherType type;
            public GameObject modelPrefab;
            public string title;
            [Tooltip("源天气插画参考；实际显示由 modelPrefab 的牌面材质决定。替换时同步对应预制体材质。")]
            public Sprite artwork;
            [TextArea] public string description;
        }
        [Header("信息牌布局（1920×1080 参考画布）")]
        [Min(184)] public float cardWidth=230;
        [Min(0)] public float leftMargin=24, topMargin=210;
        [Min(32)] public float collapsedHeight=44;
        public bool startExpanded=true;
        [Header("倾斜堆叠与切牌")]
        [Range(0, 20)] public float stackAngle = 7;
        [Min(.05f)] public float switchDuration = .32f;
        [Min(1f)] public float switchSplitGap = 12f;
        public Place[] places=Array.Empty<Place>();
        public Weather[] weather=Array.Empty<Weather>();
    }
}
