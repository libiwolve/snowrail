using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>
    /// 卡牌 UI 音效播放器。统一一个常驻 2D AudioSource，避免每张牌各挂一个源。
    /// 音效槽位在 CardData：ClickSfx / DragSfx。
    /// </summary>
    public static class CardSfx
    {
        private static AudioSource _source;

        /// <summary>点击卡牌。</summary>
        public static void PlayClick(CardData data)
        {
            if (data == null) return;
            Play(data.ClickSfx);
        }

        /// <summary>开始拖拽卡牌。</summary>
        public static void PlayDrag(CardData data)
        {
            if (data == null) return;
            Play(data.DragSfx);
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
