using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>
    /// 卡牌 UI 音效播放器。统一一个常驻 2D AudioSource，避免每张牌各挂一个源。
    /// 音效槽位在 CardData：OnClick / OnDrop / OnCollect。
    /// </summary>
    public static class CardSfx
    {
        private const string DefaultClickPath = "Audio/Cards/chipLay1";
        private const string DefaultDropPath = "Audio/Cards/cardPlace1";
        private const string DefaultCollectPath = "Audio/Cards/cardSlide5";

        private static AudioSource _source;
        private static AudioClip _defaultClick;
        private static AudioClip _defaultDrop;
        private static AudioClip _defaultCollect;

        /// <summary>查看卡背用纸张滑动声，不触发物品使用音。</summary>
        public static void PlayFlip()
        {
            Play(Resolve(null, ref _defaultCollect, DefaultCollectPath));
        }

        /// <summary>点击卡牌。</summary>
        public static void PlayClick(CardData data)
        {
            Play(Resolve(data != null ? data.OnClick : null, ref _defaultClick, DefaultClickPath));
        }

        /// <summary>成功放到小牌桌或 drop 区。</summary>
        public static void PlayDrop(CardData data)
        {
            Play(Resolve(data != null ? data.OnDrop : null, ref _defaultDrop, DefaultDropPath));
        }

        /// <summary>插入手牌。</summary>
        public static void PlayCollect(CardData data)
        {
            Play(Resolve(data != null ? data.OnCollect : null, ref _defaultCollect, DefaultCollectPath));
        }

        private static AudioClip Resolve(AudioClip overrideClip, ref AudioClip cache, string resourcePath)
        {
            if (overrideClip != null) return overrideClip;
            if (cache == null) cache = Resources.Load<AudioClip>(resourcePath);
            return cache;
        }

        private static void Play(AudioClip clip)
        {
            if (clip == null || !Application.isPlaying) return;
            EnsureSource();
            _source.PlayOneShot(clip);
        }

        private static void EnsureSource()
        {
            if (_source != null) return;

            var go = new GameObject("[CardSfx]");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.volume = 1f;
        }
    }
}
