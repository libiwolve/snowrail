using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Audio
{
    /// <summary>
    /// 事件音效 cue id → AudioClip。剧情 JSON 只引用 id，不直接引用 Unity 资源。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/Audio/AudioCueCatalog", fileName = "AudioCueCatalog")]
    public sealed class AudioCueCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string Id;
            public AudioClip Clip;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<string, AudioClip> _lookup;

        public IReadOnlyList<Entry> Entries => _entries;

        public AudioClip Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureLookup();
            return _lookup.TryGetValue(id, out AudioClip clip) ? clip : null;
        }

        private void OnEnable() => _lookup = null;

        private void EnsureLookup()
        {
            if (_lookup != null) return;

            _lookup = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            if (_entries == null) return;

            foreach (Entry entry in _entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id)) continue;
                if (_lookup.ContainsKey(entry.Id))
                {
                    Debug.LogWarning($"[EventSfx] AudioCueCatalog 里 cue id 重复：{entry.Id}");
                    continue;
                }
                _lookup.Add(entry.Id, entry.Clip);
            }
        }
    }
}
