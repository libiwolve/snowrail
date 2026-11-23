using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Events;

namespace Snowrail.Audio
{
    /// <summary>事件动作音效播放器。与 CardSfx 分开，走独立 2D AudioSource。</summary>
    public static class EventSfx
    {
        private const string CatalogResourcePath = "EventData/AudioCueCatalog";

        private static AudioSource _source;
        private static AudioCueCatalog _catalog;
        private static bool _catalogLoaded;
        private static readonly HashSet<string> _warnedMissing = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>由 EventContentLoader 注入；之后不再自己 Resources.Load。</summary>
        public static void SetCatalog(AudioCueCatalog catalog)
        {
            _catalog = catalog;
            _catalogLoaded = true;
        }

        /// <summary>播放本剧情音效表里的第 index 项；越界/空 cue/缺 clip 直接返回。</summary>
        public static void Play(EventStory story, int sfxIndex)
        {
            if (!Application.isPlaying || story == null) return;
            if (!story.TryGetSfx(sfxIndex, out string cueId)) return;

            AudioCueCatalog catalog = LoadCatalog();
            if (catalog == null) return;

            AudioClip clip = catalog.Find(cueId);
            if (clip == null)
            {
                if (_warnedMissing.Add(cueId))
                    Debug.LogWarning($"[EventSfx] 缺少 cue：{cueId}（story={story.StoryId}, index={sfxIndex}）");
                return;
            }

            EnsureSource();
            _source.PlayOneShot(clip);
        }

        private static AudioCueCatalog LoadCatalog()
        {
            if (_catalogLoaded) return _catalog;
            _catalogLoaded = true;
            _catalog = Resources.Load<AudioCueCatalog>(CatalogResourcePath);
            if (_catalog == null)
                Debug.LogWarning($"[EventSfx] 找不到 Resources/{CatalogResourcePath}.asset，事件音效将静音。");
            return _catalog;
        }

        private static void EnsureSource()
        {
            if (_source != null) return;

            var go = new GameObject("[EventSfx]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.volume = 1f;
        }
    }
}
