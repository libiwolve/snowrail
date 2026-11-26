using UnityEngine;
using Snowrail.Core;
using Snowrail.Intro;

namespace Snowrail.Exploration
{
    // Scene-owned presentation. Reads world weather and never changes card audio or time.
    [DefaultExecutionOrder(-40), DisallowMultipleComponent]
    public sealed class ExpeditionAmbience : MonoBehaviour
    {
        ExpeditionAmbienceSettings settings;
        ExplorationSystem exploration;
        Snowrail.UI.EventTableWindowView table;
        ExpeditionRewardFeedback receipt;
        RepairOpeningView opening;
        AudioSource wind;
        float gain = 1;

        public void Bind(ExplorationSystem system, ExpeditionAmbienceSettings config)
        {
            Release(); exploration = system; settings = config;
            if (!settings || !settings.source || (!settings.windClip && !settings.source.wind))
            {
                Debug.LogWarning("[探险音景] 缺少共享风雪素材，环境声音未启用。", this);
                enabled = false; return;
            }
            var go = new GameObject("探险音景 · 户外风雪");
            go.transform.SetParent(transform, false);
            wind = go.AddComponent<AudioSource>();
            wind.playOnAwake = false; wind.loop = true; wind.spatialBlend = 0;
            wind.clip = settings.windClip ? settings.windClip : settings.source.wind;
            wind.volume = 0; wind.priority = 180;
        }

        void Update()
        {
            if (!wind || !settings) return;
            bool paused = !settings.source.enabledAudio || !exploration || !exploration.IsExploring ||
                Time.timeScale <= 0 || AudioListener.pause;
            if (paused) { wind.Pause(); return; }
            if (!table) table = FindObjectOfType<Snowrail.UI.EventTableWindowView>(true);
            if (!receipt && exploration) receipt = exploration.GetComponent<ExpeditionRewardFeedback>();
            bool atTable = (table && table.isActiveAndEnabled) ||
                (receipt && receipt.IsPresenting);
            float background = atTable ? settings.tableBackground : 1;
            float musicBackground = background;
            if (!opening && RepairOpeningSession.Active) opening = GetComponent<RepairOpeningView>();
            if ((opening && opening.VoicePlaying) || (ExpeditionDialogue.Current && ExpeditionDialogue.Current.VoicePlaying))
                musicBackground *= settings.voiceBackground;
            if (RepairOpeningSession.Active) background *= .18f;
            float blend = 1 - Mathf.Exp(-3 * Time.unscaledDeltaTime / Mathf.Max(.1f, settings.fadeSeconds));
            float target = settings.windVolume * settings.source.WindStrength(GameManager.Instance.State.World.Weather) * background;
            wind.volume = Mathf.Lerp(wind.volume, target, blend);
            gain = Mathf.Lerp(gain, musicBackground, blend);
            Snowrail.Audio.JourneyMusic.Ensure()?.SetLevel(settings.music ? settings.musicVolume * musicBackground : 0);
            if (wind.volume > .0001f && !wind.isPlaying)
            {
                wind.UnPause();
                if (!wind.isPlaying) wind.Play();
            }
        }

        void OnDisable() { if (wind) wind.Pause(); }
        void Release()
        {
            if (wind) { wind.Stop(); Destroy(wind.gameObject); }
            wind = null;
        }
        void OnDestroy() => Release();
    }
}
