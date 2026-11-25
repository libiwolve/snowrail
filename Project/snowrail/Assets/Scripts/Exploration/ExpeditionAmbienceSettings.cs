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
        [Tooltip("本地区专用轮播；留空使用共享音乐。")]
        public GameObject musicPlayer;
        [Tooltip("本地区风雪录音；留空使用共享来源。")]
        public AudioClip windClip;
        [Range(0, 1)] public float musicVolume = .10f;
        [Range(0, 1)] public float windVolume = .42f;
        [Range(0, 1), Tooltip("牌桌打开时背景音量倍率，给卡牌音效留位置。")]
        public float tableBackground = .7f;
        [Range(0,1), Tooltip("有人声播放时，音乐音量倍率。")]
        public float voiceBackground = .7f;
        [Min(.1f)] public float fadeSeconds = 2;
    }
}
