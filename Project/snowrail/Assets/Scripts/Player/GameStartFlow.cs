using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Player;
using Snowrail.CameraSystem;

namespace Snowrail.Gameplay
{
    /// <summary>
    /// 「開始遊戲」流程：從標題／大廳場景載入 Sandbox，然後**在 Sandbox 裡**建立
    /// `[相机系统]` 與玩家。放在**開始場景**的那顆按鈕／流程物件上即可。
    ///
    /// 為什麼要這樣：跨場景的物件參考會失效，但 **prefab 是資產**，放在開始場景的序列化欄位上
    /// 完全沒問題。這樣你就不用把「玩家生成器」「相機系統」烘進那個很大的 Sandbox 場景，
    /// 也能保證 Sandbox 一載入就有玩家與相機。
    ///
    /// 正式用法（兩個都可以）：
    ///   1. 按鈕 OnClick 綁 <see cref="StartGame"/>（最省事）
    ///   2. 你自己的流程碼呼叫 <see cref="LoadSandboxAndSpawn"/>
    ///
    /// 本物件會 `DontDestroyOnLoad`，所以場景換掉之後還活著、才接得到 sceneLoaded。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameStartFlow : MonoBehaviour
    {
        [Header("場景")]
        [Tooltip("要載入的沙盤場景名稱（Build Settings 裡要加進去）。")]
        public string sandboxSceneName = "SandboxMap";

        [Header("玩家")]
        [Tooltip("玩家設定資產（建議填這個）。留空 = 用執行期自動載入的 Resources/PlayerConfig。")]
        public PlayerConfig playerConfig;

        [Tooltip("直接指定玩家 prefab（最高優先，測試用）。留空 = 用設定資產裡的。")]
        public GameObject playerPrefab;

        [Tooltip("Sandbox 載入後立刻生成玩家。")]
        public bool spawnPlayerOnLoad = true;

        [Tooltip("Sandbox 載入後確保 [相机系统] 存在（沒有就建）。")]
        public bool ensureCameraSystem = true;

        [Header("除錯")]
        [Tooltip("勾了就在 Start 直接跑一次（測試用；正式由按鈕呼叫）。")]
        public bool autoStartForTest = false;

        bool waiting;
        bool started;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void Start()
        {
            if (autoStartForTest && !started) StartGame();
        }

        /// <summary>按鈕用：載入 Sandbox（載入完會自動生成玩家）。</summary>
        public void StartGame()
        {
            LoadSandboxAndSpawn();
        }

        /// <summary>載入 Sandbox 並在載入後生成玩家。重複呼叫只會載入一次。</summary>
        public void LoadSandboxAndSpawn()
        {
            if (waiting || started)
            {
                Debug.LogWarning("[開始遊戲] 已經在載入／開始過了，忽略這次點擊。");
                return;
            }

            if (string.IsNullOrEmpty(sandboxSceneName))
            {
                Debug.LogError("[開始遊戲] sandboxSceneName 是空的。");
                return;
            }

            var manager = GameManager.Instance;
            if (manager != null && manager.State.ControlledCharacter?.IsAlive != true)
                manager.ResetRun();

            waiting = true;

            if (SceneManager.GetActiveScene().name == sandboxSceneName)
            {
                // 已經在沙盤場景（例如在編輯器裡直接 Play Sandbox）→ 不用再載入
                waiting = false;
                started = true;
                BeginSandbox();
                return;
            }

            Debug.Log("[開始遊戲] 載入 " + sandboxSceneName + " …");
            SceneManager.LoadScene(sandboxSceneName, LoadSceneMode.Single);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "intro-cabin")
            {
                waiting = false;
                started = false;
                return;
            }
            if (!waiting) return;
            if (scene.name != sandboxSceneName) return;

            waiting = false;
            started = true;
            BeginSandbox();
        }

        /// <summary>場景就緒之後：建立相機系統 → 生成玩家。玩家／相機都靠 public 接口，不靠場景參考。</summary>
        void BeginSandbox()
        {
            bool runtimeSandbox = SandboxTrainBridge.Enabled && Object.FindObjectOfType<Snowrail.Map.Regions.SandboxSceneEntry>() != null;
            if (ensureCameraSystem && !runtimeSandbox) CameraModeSwitcher.EnsureInScene();

            if (!spawnPlayerOnLoad) return;

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();

            // 設定資產優先（跨場景安全）；直接指定 prefab 則是測試用的最高優先
            if (playerConfig != null) spawner.SetConfig(playerConfig);
            if (playerPrefab != null) spawner.SetPlayerPrefab(playerPrefab);

            // Keep the configured spawner; the bridge spawns once the cars are placed.
            if (runtimeSandbox) return;
            GameObject player = spawner.SpawnPlayer();
            if (player == null)
                Debug.LogWarning("[開始遊戲] 玩家沒有生成（看上面 [玩家] 的警告：多半是 Sandbox 裡還沒有 [列车] 或生成點）。");
        }
    }
}
