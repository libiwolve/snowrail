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
        Camera PrepareCamera()
        {
            view = Object.FindObjectOfType<RegionAtlasView>();

            if (view != null && disableSandboxView)
            {
                view.enabled = false;                 // 它每幀會擺 mapCamera / windowCamera
                Debug.Log("[橋接] 已停用 RegionAtlasView（沙盤自己的地圖／窗景相機控制）。");
            }

            Camera cam = null;
            if (view != null && useWindowCamera && view.windowCamera != null) cam = view.windowCamera;

            if (view != null && view.mapCamera != null && view.mapCamera != cam)
                view.mapCamera.enabled = false;       // 桌盤相機先關掉，避免兩台相機打架

            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("[玩家相机]");
                cam = go.AddComponent<Camera>();
                cam.nearClipPlane = 0.03f;
                cam.farClipPlane = 1000f;
                cam.tag = "MainCamera";
                Debug.Log("[橋接] 沙盤沒有可用的相機，已自建一台 [玩家相机]。");
            }
            else
            {
                cam.enabled = true;
            }

            return cam;
        }
    }
}
