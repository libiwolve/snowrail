using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Intro;
using Snowrail.Map.Regions;

namespace Snowrail.Audio
{
    // One lifetime for music; scene ambience only supplies a smoothly changing mix level.
    [DefaultExecutionOrder(-70)]
    public sealed class JourneyMusic : MonoBehaviour
    {
        public static JourneyMusic Instance { get; private set; }
        public MusicLoop Player { get; private set; }
        float target = .18f;
        bool departing, awaitingArrival;
        float arrivedAt;
        public void BeginDeparture()
        {
            if (departing || !Player) return;
            departing = true;
            Player.FadeOutAndStop(2f);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Instance = null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();
        public static JourneyMusic Ensure()
        {
            if (Instance) return Instance;
            var config = Resources.Load<SandboxAudioProfile>(SandboxAudioProfile.ResourcePath);
            if (!config || !config.musicPlayer) { Debug.LogError("共享音乐缺少 JourneyAudio.musicPlayer。"); return null; }
            var go = Instantiate(config.musicPlayer);
            go.name = "旅程音乐 · 跨场景随机轮播";
            DontDestroyOnLoad(go);
            var music = go.AddComponent<JourneyMusic>();
            Instance = music;
            music.Player = go.GetComponent<MusicLoop>();
            music.Player.Rotation = MusicRotation.Shuffle;
            music.Player.RandomizeRotation();
            music.Player.Volume = music.target;
            SceneManager.sceneLoaded += music.SceneLoaded;
            music.RetireScenePlayers();
            return music;
        }
        public void SetLevel(float level) => target = Mathf.Clamp01(level);
        void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RetireScenePlayers();
            BeginDeparture();
            awaitingArrival = true;
            arrivedAt = Time.unscaledTime;
        }
        void RetireScenePlayers()
        {
            foreach (var loop in FindObjectsOfType<MusicLoop>())
                if (loop != Player) { loop.enabled = false; }
        }
        void Update()
        {
            if (awaitingArrival && Player && Player.IsStopped && Time.unscaledTime - arrivedAt >= 2.5f &&
                (Snowrail.Core.Services.Director == null || !Snowrail.Core.Services.Director.IsTransitioning))
            {
                awaitingArrival = departing = false;
                Player.Restart();
            }
            if (Player) Player.Volume = Mathf.Lerp(Player.Volume,target,1-Mathf.Exp(-Time.unscaledDeltaTime*1.5f));
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (Instance == this) Instance = null;
        }
    }
}
