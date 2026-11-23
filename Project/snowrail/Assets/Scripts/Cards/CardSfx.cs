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
        private static bool _warnedMissingClip;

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
            if (clip == null)
            {
                if (!_warnedMissingClip && Application.isPlaying)
                {
                    _warnedMissingClip = true;
                    Debug.LogWarning("[CardSfx] 没有可播放的卡牌音效：CardData 未配置，且 Resources/Audio/Cards 默认音效也没有导入。");
                }
                return;
            }
            if (!Application.isPlaying) return;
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

            // 沙盘场景会由 SandboxTrainBridge 保证监听器；探险场景没有相机监听器时补一个。
            if (!HasActiveAudioListener())
            {
                if (Camera.main != null)
                {
                    var listener = Camera.main.GetComponent<AudioListener>();
                    if (listener == null) listener = Camera.main.gameObject.AddComponent<AudioListener>();
                    else listener.enabled = true;
                }
                else
                {
                    go.AddComponent<AudioListener>();
                }
            }
        }

        private static bool HasActiveAudioListener()
        {
            var listeners = Object.FindObjectsOfType<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
                if (listeners[i] != null && listeners[i].isActiveAndEnabled) return true;
            return false;
        }
    }
}
