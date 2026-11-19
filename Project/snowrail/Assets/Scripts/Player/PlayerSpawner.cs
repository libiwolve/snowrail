using UnityEngine;
using Snowrail.CameraSystem;
using Snowrail.Train;

namespace Snowrail.Player
{
    /// <summary>
    /// 在車廂裡生成玩家（prefab），並把相機接到玩家身上。
    ///
    /// 【對外接口 —— 「開始遊戲」流程要用的就是這幾支】
    ///   PlayerSpawner.Instance                 場景裡那一顆（找不到時為 null）
    ///   PlayerSpawner.EnsureInScene()          找；沒有就建一顆（回傳一定有值）
    ///   .SpawnPlayer()                         生成，回傳實例（失敗回 null，Console 會講原因）
    ///   .DespawnPlayer()                       移除
    ///   .CurrentPlayer / .HasPlayer / .SpawnPoint
    ///   .SetPlayerPrefab(GameObject)           執行時換 prefab
    ///   event .PlayerSpawned / .PlayerDespawned
    ///
    /// 故意的行為：
    ///   - 生成點 = 列車裡那個叫 `spawn player point` 的空物件（名字比對忽略大小寫、空白、底線）。
    ///   - 生成後預設**掛在生成點底下**，所以玩家會跟著列車跑（不需要另外寫「跟著車」的邏輯）。
    ///   - 生成後預設**把相機切到人物**（`CameraModeSwitcher.SetCharacterTarget` + `Switch(Character)`）。
    ///
    /// 為什麼不直接放在「開始遊戲」那支腳本裡：場景跳轉後才存在列車，生成時機要等列車出現；
    /// 這支自己會重試，呼叫端只要 `SpawnPlayer()` 就好。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSpawner : MonoBehaviour
    {
        static PlayerSpawner instance;

        /// <summary>場景裡那一顆（沒有就是 null）。</summary>
        public static PlayerSpawner Instance { get { return instance; } }

        // ── 設定資產（正式流程用；場景欄位只是覆寫／測試用）────────────
        /// <summary>Resources 底下的設定資產名（`Assets/Resources/PlayerConfig.asset` → "PlayerConfig"）。</summary>
        public const string DefaultConfigResource = "PlayerConfig";

        [Tooltip("玩家設定資產。留空 = 執行期自動從 Resources/PlayerConfig 載入 —— 正式流程靠這個，"
                 + "不必也不能靠場景物件拖參考（生成器是執行期才生的）。")]
        public PlayerConfig config;

        [Header("玩家（沒設定資產時的後備欄位）")]
        [Tooltip("玩家的 prefab。留空 = 用設定資產裡的；再沒有才生膠囊占位。")]
        public GameObject playerPrefab;

        [Tooltip("列車裡「生成玩家的點」的空物件名字（大小寫／空白／底線不拘）。")]
        public string spawnPointName = "spawn player point";

        [Tooltip("玩家 prefab 底下「眼睛位置」的空物件名字。找得到就把它當相機的注視點（不是根節點）。"
                 + "留空或找不到 = 直接用根節點，那時相機的 characterLookHeight 要設成眼睛高度。")]
        public string cameraTargetChildName = "CameraTarget";

        [Tooltip("生成後把玩家掛在生成點底下 → 玩家會跟著列車跑。關掉 = 留在世界座標。")]
        public bool parentToSpawnPoint = true;

        [Tooltip("生成後自動把相機切到「人物」模式。")]
        public bool switchCameraToCharacter = true;

        [Header("時機")]
        [Tooltip("進 Play 就自動生成（測試用；正式流程由「開始遊戲」呼叫 SpawnPlayer）。")]
        public bool spawnOnStart = false;

        [Tooltip("spawnOnStart 時，等列車出現最多等幾秒（列車是 ⑤ 生成／可能晚一點才出現）。")]
        public float retrySeconds = 5f;

        [Header("測試熱鍵")]
        [Tooltip("勾 = 允許用熱鍵生成／移除玩家。")]
        public bool allowHotkey = true;

        [Tooltip("生成／重生玩家的熱鍵。")]
        public KeyCode spawnKey = KeyCode.F5;

        [Tooltip("移除玩家的熱鍵。")]
        public KeyCode despawnKey = KeyCode.F6;

        /// <summary>目前這隻玩家（沒有 = null）。</summary>
        public GameObject CurrentPlayer { get; private set; }

        public bool HasPlayer { get { return CurrentPlayer != null; } }

        /// <summary>這次用的生成點（沒找到 = null）。</summary>
        public Transform SpawnPoint { get; private set; }

        /// <summary>
        /// 直接指定生成點，跳過「找 [列车] 底下的 spawn player point」。
        /// 給執行期才長出列車的場景用（沙盤的列車是沙盤內容 prefab 生成的，沒有 [列车] 可以找）。
        /// </summary>
        public void SetSpawnPoint(Transform spawnPoint)
        {
            SpawnPoint = spawnPoint;
        }

        /// <summary>生成成功後觸發（參數 = 實例）。</summary>
        public event System.Action<GameObject> PlayerSpawned;

        /// <summary>移除後觸發。</summary>
        public event System.Action PlayerDespawned;

        float retryUntil;
        bool retryPending;
        bool configResolved;

        // ── 生命週期 ─────────────────────────────────────────────

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogWarning("[玩家] 場景裡有第二個 PlayerSpawner（" + name + "），忽略它。");
                enabled = false;
                return;
            }
            instance = this;
        }

        void Start()
        {
            if (!spawnOnStart) return;
            retryUntil = Time.time + Mathf.Max(0f, retrySeconds);
            retryPending = true;
            TrySpawnWithRetry();
        }

        void Update()
        {
            if (retryPending) TrySpawnWithRetry();

            if (!allowHotkey) return;
            if (Input.GetKeyDown(spawnKey)) SpawnPlayer();
            if (Input.GetKeyDown(despawnKey)) DespawnPlayer();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void TrySpawnWithRetry()
        {
            if (HasPlayer) { retryPending = false; return; }
            if (SpawnPlayer() != null) { retryPending = false; return; }

            if (Time.time >= retryUntil)
            {
                retryPending = false;
                Debug.LogWarning("[玩家] 等了 " + retrySeconds.ToString("0.#") + " 秒還是找不到生成點：列車（[列车]）是不是還沒生成？");
            }
        }

        // ── 對外接口 ─────────────────────────────────────────────

        /// <summary>找場景裡的生成器；沒有就建一個（「開始遊戲」流程可以直接用它）。</summary>
        public static PlayerSpawner EnsureInScene()
        {
            if (instance != null) return instance;

            PlayerSpawner found = Object.FindObjectOfType<PlayerSpawner>();
            if (found != null) return found;

            var go = new GameObject("[玩家生成器]");
            var spawner = go.AddComponent<PlayerSpawner>();
            Debug.Log("[玩家] 場景裡沒有生成器，已自動建立 [玩家生成器]。");
            return spawner;
        }

        /// <summary>執行時換玩家的 prefab（下次生成才生效；優先於設定資產）。</summary>
        public void SetPlayerPrefab(GameObject prefab)
        {
            playerPrefab = prefab;
        }

        /// <summary>指定設定資產（下次生成才生效）。「開始遊戲」流程可以把自己的資產傳進來。</summary>
        public void SetConfig(PlayerConfig cfg)
        {
            config = cfg;
            configResolved = true;
        }

        /// <summary>
        /// 取得設定資產：優先用場景欄位，沒有就從 `Resources/PlayerConfig` 載入（沿用 Unity 的資源快取，只查一次）。
        /// </summary>
        public PlayerConfig ResolveConfig()
        {
            if (config != null) return config;
            if (configResolved) return config;

            configResolved = true;
            config = Resources.Load<PlayerConfig>(DefaultConfigResource);
            if (config == null)
                Debug.LogWarning("[玩家] 找不到 Resources/" + DefaultConfigResource
                    + ".asset（PlayerConfig）。會退回元件上的後備欄位。");
            else if (config.playerPrefab == null)
                Debug.LogWarning("[玩家] 設定資產 Resources/" + DefaultConfigResource + " 的 playerPrefab 是空的。");

            return config;
        }

        /// <summary>實際會用的生成點名字（設定資產優先，元件欄位是後備）。</summary>
        public string EffectiveSpawnPointName
        {
            get
            {
                PlayerConfig cfg = ResolveConfig();
                if (cfg != null && !string.IsNullOrEmpty(cfg.spawnPointName)) return cfg.spawnPointName;
                return spawnPointName;
            }
        }

        /// <summary>實際會用的「眼睛點」名字。</summary>
        public string EffectiveCameraTargetName
        {
            get
            {
                PlayerConfig cfg = ResolveConfig();
                if (cfg != null && !string.IsNullOrEmpty(cfg.cameraTargetChildName)) return cfg.cameraTargetChildName;
                return cameraTargetChildName;
            }
        }

        /// <summary>
        /// 在列車的生成點生成玩家。已有一隻會先移除。
        /// 回傳生成的實例；失敗（找不到生成點）回 null 並在 Console 講原因。
        /// </summary>
        public GameObject SpawnPlayer()
        {
            DespawnPlayer();

            PlayerConfig cfg = ResolveConfig();

            Transform sp = FindSpawnPoint();
            SpawnPoint = sp;

            if (sp == null)
            {
                Debug.LogWarning("[玩家] 找不到生成點「" + EffectiveSpawnPointName + "」：場景裡要有 [列车]，"
                    + "而且它底下要有一個同名空物件。");
                return null;
            }

            // ★ 生成點必須在「會動的車廂」底下。如果它掛在 [列车] 根節點下面（根是不動的），
            //   玩家跟相機都會留在原地看列車開走 —— 這是最常見的「不跟車」原因。
            TrainConvoy convoy = sp.GetComponentInParent<TrainConvoy>();
            Transform platform = sp;
            if (convoy == null)
            {
                Debug.LogWarning("[玩家] 生成點「" + sp.name + "」不在 TrainConvoy 的 car 底下（父="
                    + (sp.parent != null ? sp.parent.name : "無") + "）——它不會跟著列車移動。"
                    + "請把 spawn player point 移到某個 Car_N 底下。");

                TrainConvoy anyConvoy = Object.FindObjectOfType<TrainConvoy>();
                if (anyConvoy != null && anyConvoy.cars != null && anyConvoy.cars.Length > 0)
                {
                    platform = anyConvoy.cars[Mathf.Clamp(anyConvoy.cars.Length / 2, 0, anyConvoy.cars.Length - 1)];
                    Debug.Log("[玩家] 改用車廂「" + platform.name + "」當跟隨平台。");
                }
            }
            else
            {
                Debug.Log("[玩家] 生成點「" + sp.name + "」在列車底下（會跟車）；父="
                    + (sp.parent != null ? sp.parent.name : "無"));
            }

            // 優先序：元件上的 playerPrefab（測試覆寫） > 設定資產 > 膠囊占位
            GameObject prefab = playerPrefab != null ? playerPrefab : (cfg != null ? cfg.playerPrefab : null);

            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, sp.position, sp.rotation);
                go.name = prefab.name + "（實例）";
            }
            else
            {
                go = CreatePlaceholder(sp);
                Debug.LogWarning("[玩家] 沒有玩家 prefab："
                    + (cfg == null
                        ? "找不到 Resources/" + DefaultConfigResource + " 設定資產。"
                        : "設定資產 Resources/" + DefaultConfigResource + " 的 playerPrefab 是空的。")
                    + "先給一個膠囊占位，正式測試前記得填。");
            }

            bool parentIt = cfg != null ? cfg.parentToSpawnPoint : parentToSpawnPoint;
            bool switchCam = cfg != null ? cfg.switchCameraToCharacter : switchCameraToCharacter;

            // ★ 有物理（CharacterController / Rigidbody）就**不能**再掛在車廂底下：
            //   子物件會被父物件硬拖，碰撞體跟車廂互相推擠 → 站不穩、不跟車、被牆彈開。
            //   改成「留在世界座標 + PlayerPlatformRider 每幀補平台位移」。
            bool hasPhysics = go.GetComponent<CharacterController>() != null
                || go.GetComponent<Rigidbody>() != null
                || go.GetComponentInChildren<CharacterController>(true) != null
                || go.GetComponentInChildren<Rigidbody>(true) != null;

            if (hasPhysics && go.GetComponent<CharacterController>() == null && go.GetComponentInChildren<CharacterController>(true) != null)
            {
                Debug.LogWarning("[玩家] CharacterController 在子物件上（不在根節點）：這會讓尺寸被縮放乘上去、移動對不上。"
                    + "請把 CharacterController 移到玩家 prefab 的根節點。");
            }
            bool rideByScript = hasPhysics;

            if (rideByScript && parentIt)
            {
                Debug.Log("[玩家] 玩家身上有物理元件（CharacterController / Rigidbody）："
                    + "不掛在車廂底下，改用 PlayerPlatformRider 補平台位移（避免物理互推）。");
                parentIt = false;
            }

            if (parentIt)
            {
                go.transform.SetParent(sp, true);   // worldPositionStays：保持世界位置，但從此跟著車廂跑
            }
            else if (rideByScript)
            {
                PlayerPlatformRider rider = go.GetComponent<PlayerPlatformRider>();
                if (rider == null) rider = go.AddComponent<PlayerPlatformRider>();

                // ★ 讓 rider 自己挑「玩家現在所在的那一節車」當樞紐。
                //   只綁生成點的話，玩家走到越遠的車廂，轉彎時繞錯樞紐的誤差越大（會被甩來甩去）。
                rider.convoy = convoy != null ? convoy : Object.FindObjectOfType<TrainConvoy>();
                rider.Bind(rider.convoy != null ? null : platform);   // 有列車就交給自動選車
            }

            // 可動範圍的參考點：兩種模式都用生成點，這樣車跑了範圍也跟著跑
            PlayerFirstPerson fp = go.GetComponent<PlayerFirstPerson>();
            if (fp != null)
            {
                fp.clampAnchor = sp;
                fp.RebaseStart();
            }

            CurrentPlayer = go;

            if (switchCam) HookCamera(go.transform);

            System.Action<GameObject> h = PlayerSpawned;
            if (h != null) h(go);

            Debug.Log("[玩家] 已在「" + sp.name + "」生成：" + go.name
                + (parentIt ? "（已掛在生成點底下，跟著列車跑）"
                            : (rideByScript ? "（世界座標 + 平台跟隨，走物理）" : "")));

            return go;
        }

        /// <summary>移除目前的玩家（沒有就什麼都不做）。</summary>
        public void DespawnPlayer()
        {
            if (CurrentPlayer == null) return;

            // 解除「相機模式 → 玩家輸入」的綁定，避免留下指向已銷毀玩家的委派
            if (hookedSwitcher != null && modeHandler != null)
            {
                hookedSwitcher.modeChanged -= modeHandler;
                hookedSwitcher = null;
                modeHandler = null;
            }

            GameObject old = CurrentPlayer;
            CurrentPlayer = null;

            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);

            System.Action h = PlayerDespawned;
            if (h != null) h();

            Debug.Log("[玩家] 已移除：" + old.name);
        }

        // ── 內部 ─────────────────────────────────────────────────

        void HookCamera(Transform playerTransform)
        {
            CameraModeSwitcher switcher = Object.FindObjectOfType<CameraModeSwitcher>();
            if (switcher == null)
            {
                Debug.LogWarning("[玩家] 場景裡沒有 [相机系统]（CameraModeSwitcher）：玩家生成了，但相機還停在車外。"
                    + "點菜單 Snowrail/相机/① 建立。");
                return;
            }

            // 第三人稱用「玩家根節點」；第一人稱用 prefab 裡的眼睛點（沒有就維持第三人稱）
            Transform eye = FindCameraTarget(playerTransform);
            bool hasEye = eye != null && eye != playerTransform;

            switcher.SetCharacterTarget(playerTransform);
            switcher.SetFirstPersonAnchor(hasEye ? eye : null);
            switcher.Switch(CameraModeSwitcher.Mode.Character);

            BindCameraModeToInput(switcher, playerTransform);

            if (!hasEye)
                Debug.Log("[玩家] prefab 沒有 CameraTarget（眼睛點）：相機維持第三人稱。要做第一人稱請在 prefab 裡加一個 CameraTarget 空物件。");
        }

        CameraModeSwitcher hookedSwitcher;
        System.Action<CameraModeSwitcher.Mode> modeHandler;

        /// <summary>
        /// 把「相機模式」接到「玩家能不能動」：
        /// 車外（Exterior）→ 沒收輸入、放開游標；車內（Character）→ 交回輸入、鎖回游標。
        /// 用切換器既有的 `modeChanged` 事件，不需要讓相機系統認識玩家。
        /// </summary>
        void BindCameraModeToInput(CameraModeSwitcher switcher, Transform playerTransform)
        {
            if (hookedSwitcher != null && modeHandler != null)
                hookedSwitcher.modeChanged -= modeHandler;

            PlayerFirstPerson fp = playerTransform != null ? playerTransform.GetComponent<PlayerFirstPerson>() : null;
            if (fp == null)
            {
                Debug.Log("[玩家] 玩家身上沒有 PlayerFirstPerson：不做「車外鎖輸入」。");
                return;
            }

            hookedSwitcher = switcher;
            modeHandler = m => { if (fp != null) fp.SetInputEnabled(m == CameraModeSwitcher.Mode.Character); };
            switcher.modeChanged += modeHandler;

            // 立刻套用目前模式
            fp.SetInputEnabled(switcher.CurrentMode == CameraModeSwitcher.Mode.Character);

            Debug.Log("[玩家] 已綁定相機模式 ↔ 玩家輸入：車外鎖住、車內可動（目前 = " + switcher.CurrentMode + "）。");
        }

        /// <summary>列車裡那個「生成玩家的點」。名字比對忽略大小寫、空白、底線、連字號。</summary>
        public Transform FindSpawnPoint()
        {
            if (SpawnPoint != null) return SpawnPoint;

            Transform train = FindTrain();
            if (train == null) return null;

            string want = Normalize(EffectiveSpawnPointName);
            if (want.Length == 0) return null;

            Transform[] all = train.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (Normalize(all[i].name) == want)
                {
                    SpawnPoint = all[i];
                    return SpawnPoint;
                }
            }
            return null;
        }

        /// <summary>玩家 prefab 底下的眼睛點（找不到就退回根節點）。</summary>
        Transform FindCameraTarget(Transform playerRoot)
        {
            if (playerRoot == null) return null;
            string cfgName = EffectiveCameraTargetName;
            if (string.IsNullOrEmpty(cfgName)) return null;

            Transform[] all = playerRoot.GetComponentsInChildren<Transform>(true);
            string want = Normalize(cfgName);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == playerRoot) continue;
                if (Normalize(all[i].name) == want) return all[i];
            }

            // 常見別名，省得每個 prefab 都要改名
            string[] aliases = { "CameraTarget", "Head", "Eye", "LookAt", "CameraAnchor" };
            for (int a = 0; a < aliases.Length; a++)
            {
                string w = Normalize(aliases[a]);
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != playerRoot && Normalize(all[i].name) == w) return all[i];
            }

            return null;
        }

        static Transform FindTrain()
        {
            GameObject go = GameObject.Find("[列车]");
            return go != null ? go.transform : null;
        }

        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ' ' || c == '_' || c == '-') continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>沒有 prefab 時的占位：膠囊 + 一顆「鼻子」方塊，方便看朝向。</summary>
        GameObject CreatePlaceholder(Transform sp)
        {
            var go = new GameObject("[玩家占位]");
            go.transform.SetPositionAndRotation(sp.position, sp.rotation);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);

            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Nose";
            nose.transform.SetParent(go.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.2f, 0.35f);
            nose.transform.localScale = new Vector3(0.15f, 0.15f, 0.4f);

            return go;
        }
    }

#if UNITY_EDITOR
    /// <summary>測試用的菜單。正式流程請呼叫上面的 public 接口，不要依賴菜單。</summary>
    public static class PlayerSpawnerMenu
    {
        [UnityEditor.MenuItem("Snowrail/玩家/① 在场景建立玩家生成器", false, 95)]
        public static void CreateInScene()
        {
            PlayerSpawner existing = UnityEngine.Object.FindObjectOfType<PlayerSpawner>();
            if (existing != null)
            {
                UnityEditor.Selection.activeObject = existing.gameObject;
                UnityEditor.EditorGUIUtility.PingObject(existing.gameObject);
                Debug.Log("[玩家] 场景里已经有生成器：" + existing.name + "（没有重复建立）");
                return;
            }

            var go = new GameObject("[玩家生成器]");
            var spawner = go.AddComponent<PlayerSpawner>();

            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "建立玩家生成器");
            UnityEditor.Selection.activeObject = go;

            Debug.Log("[玩家] 已建立 [玩家生成器]。玩家 prefab 請填在 Resources/PlayerConfig.asset（菜单 ④），不要填在场景物件上。\n进 Play 按 F5 生成。");
        }

        const string ConfigAssetPath = "Assets/Resources/PlayerConfig.asset";

        [UnityEditor.MenuItem("Snowrail/玩家/④ 選取玩家設定資產（PlayerConfig）", false, 98)]
        public static void SelectConfig()
        {
            PlayerConfig cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerConfig>(ConfigAssetPath);

            if (cfg == null)
            {
                string dir = System.IO.Path.GetDirectoryName(ConfigAssetPath);
                if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);

                cfg = ScriptableObject.CreateInstance<PlayerConfig>();
                UnityEditor.AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                UnityEditor.AssetDatabase.SaveAssets();
                Debug.Log("[玩家] 找不到設定資產，已建立 " + ConfigAssetPath);
            }

            UnityEditor.Selection.activeObject = cfg;
            UnityEditor.EditorGUIUtility.PingObject(cfg);
            Debug.Log("[玩家] 玩家 prefab 填在 " + ConfigAssetPath + " 的 playerPrefab（不是場景物件上）。");
        }
        [UnityEditor.MenuItem("Snowrail/玩家/② 立刻生成玩家（测试）", false, 96)]
        public static void SpawnNow()
        {
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.DisplayDialog("玩家", "只在 Play 模式有效。\n（生成物件需要進 Play，不然會留在場景裡。）", "好");
                return;
            }

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            GameObject go = spawner.SpawnPlayer();
            if (go != null) UnityEditor.Selection.activeObject = go;
        }

        [UnityEditor.MenuItem("Snowrail/玩家/③ 移除玩家（测试）", false, 97)]
        public static void DespawnNow()
        {
            PlayerSpawner spawner = UnityEngine.Object.FindObjectOfType<PlayerSpawner>();
            if (spawner == null) return;
            spawner.DespawnPlayer();
        }
    }
#endif
}
