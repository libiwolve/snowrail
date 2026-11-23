using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/逐格落脚声音")]
    public sealed class ExpeditionFootstepSettings : ScriptableObject
    {
        [Tooltip("未铺装雪地的落脚声，两站共用；空数组静音。")]
        public AudioClip[] ground = Array.Empty<AudioClip>();
        [Tooltip("街道及院落上的棋子落脚反馈，使用行走网格的铺装标记。当前为短促硬质落脚声，不区分木板、石头或金属；空数组静音。")]
        public AudioClip[] paving = Array.Empty<AudioClip>();
        [Range(0, 1)] public float volume = .65f;
        [Range(0, .1f)] public float pitchVariation = .025f;
    }
}
