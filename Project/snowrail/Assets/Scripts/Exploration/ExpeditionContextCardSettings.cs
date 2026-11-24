using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/地点与天气牌签")]
    public sealed class ExpeditionContextCardSettings : ScriptableObject
    {
        [Serializable] public sealed class Place
        {
            public string nodeId, cardId;
            [Tooltip("地点氛围插画；优先于整张事件卡模型，不包含可打出的卡牌。")]
            public Texture2D artwork;
            [Tooltip("已看见的地点在路线预览中的简短意图，不承诺尚未获得的奖励。")]
            public string routeHint;
            public bool interior;
            [TextArea] public string description;
        }
        [Serializable] public sealed class Weather
        {
            public WeatherType type;
            public string title;
            [Tooltip("可选正式天气插画；未指定时使用墨色天气图标。")]
            public Sprite artwork;
            [TextArea] public string description;
        }
        [Min(1)] public float expandSeconds=5;
        public Color paper=new Color(.83f,.81f,.70f,.97f);
        public Color ink=new Color(.16f,.22f,.24f);
        public Place[] places=Array.Empty<Place>();
        public Weather[] weather=Array.Empty<Weather>();
    }
}
