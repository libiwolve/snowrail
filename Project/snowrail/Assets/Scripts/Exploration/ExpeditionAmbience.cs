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
        AudioSource wind, music;
        MusicLoop rotation;
        GameObject player;
        float nextScan, envelope, gain = 1;
        bool externalMusic, held, resumeMusic, lastPlaying;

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
            nextScan = 0;
        }

        void ScanMusic()
        {
            externalMusic = false;
            foreach (var other in FindObjectsOfType<MusicLoop>())
                if (other != rotation && other.isActiveAndEnabled && !other.IsStopped && other.TrackCount > 0 &&
                    other.Source && other.Source.isActiveAndEnabled) externalMusic = true;
            foreach (var source in FindObjectsOfType<AudioSource>())
                if (source != music && source.isPlaying && source.volume > .001f && source.clip &&
                    source.clip == settings.source.music) externalMusic = true;
            // Remove our controller when another owner appears, including during its silent gaps.
            // Keeping two paused controllers would make each wait indefinitely for the other.
            if (externalMusic) ReleaseMusic();
            nextScan = Time.unscaledTime + .5f;
        }

        void EnsureMusic()
        {
            var prefab = settings.musicPlayer ? settings.musicPlayer : settings.source.musicPlayer;
            if (rotation || externalMusic || !settings.music || !prefab) return;
            player = Instantiate(prefab, transform);
            player.name = "探险音景 · 音乐轮播";
            rotation = player.GetComponent<MusicLoop>();
            music = rotation ? rotation.Source : null;
            if (!rotation || !music)
            {
                Debug.LogWarning("[探险音景] 共享音乐预制体缺少 MusicLoop 或音源。", this);
                ReleaseMusic(); enabled = false; return;
            }
            rotation.Volume = settings.musicVolume;
            envelope = 0; music.volume = 0; held = false; resumeMusic = false;
        }

        void Update()
        {
            if (!wind || !settings) return;
            if (music) music.volume = envelope; // Restore before the Intro controller updates its fade.
            if (Time.unscaledTime >= nextScan) ScanMusic();
            bool paused = !settings.source.enabledAudio || !exploration || !exploration.IsExploring ||
                Time.timeScale <= 0 || AudioListener.pause;
            if (!paused) EnsureMusic();
            if (!settings.music) ReleaseMusic();
            HoldMusic(paused);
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
            if (rotation) rotation.Volume = settings.musicVolume;
            if (wind.volume > .0001f && !wind.isPlaying)
            {
                wind.UnPause();
                if (!wind.isPlaying) wind.Play();
            }
        }

        void HoldMusic(bool value)
        {
            if (!rotation || held == value) return;
            held = value;
            if (value) { resumeMusic = music.isPlaying || lastPlaying; music.Pause(); rotation.IsPlaying = false; }
            else { if (resumeMusic) music.UnPause(); resumeMusic = false; rotation.IsPlaying = true; }
        }
        void LateUpdate()
        {
            if (!music) return;
            envelope = music.volume;
            music.volume = held ? 0 : envelope * gain;
            if (!held && !AudioListener.pause) lastPlaying = music.isPlaying;
        }
        void OnDisable() { if (wind) wind.Pause(); HoldMusic(true); }
        void OnEnable() { nextScan = 0; }
        void ReleaseMusic()
        {
            if (music) music.Stop();
            if (player) { player.SetActive(false); Destroy(player); }
            player = null; rotation = null; music = null; held = false; resumeMusic = false; lastPlaying = false;
        }
        void Release()
        {
            ReleaseMusic();
            if (wind) { wind.Stop(); Destroy(wind.gameObject); }
            wind = null;
        }
        void OnDestroy() => Release();
    }
}
