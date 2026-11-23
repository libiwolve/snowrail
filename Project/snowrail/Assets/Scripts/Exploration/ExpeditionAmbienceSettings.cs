using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/环境声音")]
    public sealed class ExpeditionAmbienceSettings : ScriptableObject
    {
        [Tooltip("共享沙盘的 Intro 三首轮播和风雪素材；不修改来源配置。")]
        public SandboxAudioProfile source;
        public bool music = true;
        [Range(0, 1)] public float musicVolume = .10f;
        [Range(0, 1)] public float windVolume = .23f;
        [Range(0, 1), Tooltip("牌桌打开时背景音量倍率，给卡牌音效留位置。")]
        public float tableBackground = .45f;
        [Min(.1f)] public float fadeSeconds = 2;
    }
}
