using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.CameraSystem;
using Snowrail.Gameplay;
using Snowrail.Map.Regions;
using Snowrail.Train;

namespace Snowrail.Player
{
    /// <summary>
    /// 把「我們的玩家 + 第一人稱相機」接到**新沙盤那列遠征列車**上。
    ///
    /// 為什麼需要它：新沙盤（main 的版本）整個世界是**執行期**用
    /// `Resources/SandboxLocalContent/World.prefab` 生成的，場景裡沒有 `[列车]`、
    /// 也沒有 `spawn player point` —— 我們原本的生成器找不到東西可以掛。
    /// 但沙盤列車用的**就是我們的 `TrainConvoy`**（`RegionAtlasJourney.Convoy`，有 `cars`），
    /// 所以只要在某一節車廂上補一個生成點，玩家就能站進去、跟著跑。
    ///
    /// 做的事：
    ///   1. 等沙盤世界長出來（找 `RegionAtlasJourney`）；
    ///   2. 在指定車廂底下補一個 `spawn player point`；
    ///   3. 把生成點交給 `PlayerSpawner` 並生成玩家（玩家會自動掛上 `PlayerPlatformRider`）；
    ///   4. 決定一台相機給 `CameraModeSwitcher`（預設接管沙盤的 `windowCamera`，並停掉 `RegionAtlasView`，
    ///      否則它每幀都會把相機搬回去）。
    ///
    /// 掛法：**不用掛**。載入沙盤場景時會自動建立（`RuntimeInitializeOnLoadMethod`）。
    /// 想關掉就把 `Enabled` 設 false，或把這個 GameObject 刪掉再 Play。
    /// </summary>
    public sealed class SandboxTrainBridge : MonoBehaviour
    {
        /// <summary>總開關（程式裡可關）。</summary>
        public static bool Enabled = true;

        [Header("要接哪一節車廂")]
        [Tooltip("沙盤列車的車廂索引（0 = 車頭）。")]
        public int carIndex = 1;

        [Tooltip("生成點在車廂區域座標的高度（公尺）。")]
        public float spawnHeight = 0.85f;

        [Tooltip("生成點名字（沿用我們的慣例）。")]
        public string spawnPointName = "spawn player point";

        [Header("相機")]
        [Tooltip("停掉沙盤的 RegionAtlasView（它每幀會擺 mapCamera 與 windowCamera，會跟我們搶相機）。")]
        public bool disableSandboxView = true;

        [Tooltip("接管沙盤的 windowCamera 當玩家相機（取消 = 自己建一台）。")]
        public bool useWindowCamera = true;

        [Tooltip("幾秒內等不到沙盤列車就放棄。")]
        public float waitSeconds = 20f;

        RegionAtlasJourney journey;
        RegionAtlasView view;
        Camera playerCamera;
        bool mapMode;

        [Header("地圖模式")]
        [Tooltip("按這個鍵切換「沙盤桌盤（含迷霧）」與「玩家第一人稱」。")]
        public KeyCode mapModeKey = KeyCode.M;

        void Update()
        {
            if (Input.GetKeyDown(mapModeKey)) ToggleMapMode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttach(scene);
        }

        static void TryAttach(Scene scene)
        {
            if (!Enabled || scene.name != SandboxRuntimeBootstrap.SandboxSceneName) return;
            if (Object.FindObjectOfType<SandboxTrainBridge>() != null) return;

            var go = new GameObject("[沙盤列車橋接]");
            go.AddComponent<SandboxTrainBridge>();
        }

        IEnumerator Start()
        {
            Debug.Log("[橋接] 等沙盤世界與列車生成…");

            float deadline = Time.time + waitSeconds;
            while (Time.time < deadline)
            {
                journey = Object.FindObjectOfType<RegionAtlasJourney>();
                if (journey != null && journey.Convoy != null
                    && journey.Convoy.cars != null && journey.Convoy.cars.Length > 0)
                    break;
                yield return null;
            }

            if (journey == null || journey.Convoy == null)
            {
                Debug.LogWarning("[橋接] 等不到沙盤列車（RegionAtlasJourney.Convoy）："
                    + "沙盤內容 prefab 有生出來嗎？玩家沒有生成。");
                yield break;
            }

            TrainConvoy convoy = journey.Convoy;
            int index = Mathf.Clamp(carIndex, 0, convoy.cars.Length - 1);
            Transform car = convoy.cars[index];
            if (car == null)
            {
                Debug.LogWarning("[橋接] 車廂 " + index + " 是空的：玩家沒有生成。");
                yield break;
            }

            Transform spawnPoint = EnsureSpawnPoint(car);
            Camera camera = PrepareCamera();

            CameraModeSwitcher switcher = CameraModeSwitcher.EnsureInScene();
            if (camera != null) switcher.targetCamera = camera;

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            spawner.SetSpawnPoint(spawnPoint);

            GameObject player = spawner.SpawnPlayer();
            if (player == null)
            {
                Debug.LogWarning("[橋接] 生成玩家失敗（看上面 [玩家] 的警告）。");
                yield break;
            }

            Debug.Log(string.Format("[橋接] 玩家已放進沙盤列車「{0}」第 {1} 節車廂（共 {2} 節）；相機 = {3}",
                convoy.name, index, convoy.cars.Length, camera != null ? camera.name : "（沒相機）"));
        }

        /// <summary>在車廂底下找（或建）生成點。</summary>
        Transform EnsureSpawnPoint(Transform car)
        {
            Transform[] all = car.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (string.Equals(all[i].name, spawnPointName, System.StringComparison.OrdinalIgnoreCase))
                    return all[i];

            var go = new GameObject(spawnPointName);
            go.transform.SetParent(car, false);
            go.transform.localPosition = new Vector3(0f, spawnHeight, 0f);
            go.transform.localRotation = Quaternion.identity;

            Debug.Log(string.Format("[橋接] 在車廂「{0}」底下建立生成點（區域座標 y={1:0.00}）；"
                + "位置不對就改這個物件的 localPosition，或調 bridge 的 spawnHeight。",
                car.name, spawnHeight));
            return go.transform;
        }

        /// <summary>挑一台相機給玩家用，並把會跟我們搶相機的沙盤腳本停掉。</summary>
        /// <summary>
        /// 準備「我們自己的」玩家相機。
        ///
        /// ★ 不能借用沙盤的 `windowCamera`：那台的 viewport 是 **右下角 26%×27% 的小窗**
        ///   （x .73 / y .02 / w .26 / h .27，depth 1），借來當第一人稱就會「只在小角落畫東西、其他全黑」。
        ///   沙盤的 `mapCamera` 是**正交俯視的桌盤相機**（depth 0、orthographic size 23），
        ///   而且**迷霧（AtlasDiscoveryOverlay）是掛在 mapCamera 上的全屏遮罩** —— 關掉它就沒有迷霧。
        ///
        /// 所以：我們自建一台全屏相機給玩家用；沙盤那兩台只在「地圖模式」（M 鍵）才打開。
        /// </summary>
        Camera PrepareCamera()
        {
            view = Object.FindObjectOfType<RegionAtlasView>();

            // 先把沙盤的兩台相機關掉、並停掉它的每幀擺位與 GUI（地圖模式下會再打開）
            if (view != null)
            {
                if (view.mapCamera != null) view.mapCamera.enabled = false;
                if (view.windowCamera != null) view.windowCamera.enabled = false;
                if (disableSandboxView && view.enabled) view.enabled = false;
            }

            // 自己的全屏相機
            var go = new GameObject("[玩家相机]");
            var cam = go.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 1000f;
            cam.depth = 5f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            if (view != null && view.windowCamera != null)
            {
                cam.fieldOfView = view.windowCamera.fieldOfView;   // 沿用沙盤窗景的 FOV（65）
                cam.cullingMask = view.windowCamera.cullingMask;   // 沿用它的 layer 設定（已排除桌面層 30）
            }

            playerCamera = cam;
            Debug.Log("[橋接] 已建立全屏玩家相機（沙盤的窗景相機只有 26%×27% 的小窗，不能直接拿來當第一人稱）。");
            return cam;
        }

        /// <summary>地圖模式：把沙盤的桌盤相機（含迷霧）打開，玩家相機與輸入先關掉。</summary>
        void ToggleMapMode()
        {
            if (view == null) return;

            mapMode = !mapMode;

            if (playerCamera != null) playerCamera.enabled = !mapMode;
            if (view.mapCamera != null) view.mapCamera.enabled = mapMode;
            if (view.windowCamera != null) view.windowCamera.enabled = false;   // 小窗不再需要
            view.enabled = mapMode;

            PlayerFirstPerson fp = PlayerSpawner.Instance != null && PlayerSpawner.Instance.HasPlayer
                ? Object.FindObjectOfType<PlayerFirstPerson>()
                : null;
            if (fp != null) fp.SetInputEnabled(!mapMode);

            Debug.Log("[橋接] " + (mapMode ? "地圖模式（沙盤桌盤＋迷霧）" : "玩家模式（第一人稱）"));
        }
    }
}
