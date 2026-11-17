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
    /// 為什麼需要它：新沙盤整個世界是**執行期**用 `Resources/SandboxLocalContent/World.prefab` 生成的，
    /// 場景裡沒有 `[列车]`、也沒有 `spawn player point` —— 原本的生成器找不到東西可以掛。
    /// 但沙盤列車用的**就是我們的 `TrainConvoy`**（`RegionAtlasJourney.Convoy`，有 `cars`），
    /// 所以只要在某一節車廂上補一個生成點，玩家就能站進去、跟著跑。
    ///
    /// 相機接法（2026-11-17 與沙盤作者對齊）：
    ///   沙盤 `SandboxSceneEntry` 有一個「组员车窗视角」欄位 + `SetWindowCamera(Camera)`。
    ///   把我們的玩家相機交給它，它只會把這台相機**放進右下角 26%×27% 的車窗槽**
    ///   （改 `rect` / `depth` / cullingMask，補 AudioListener），
    ///   **不動**位置、朝向、鏡頭、近遠裁面 —— 也就是相機的「駕駛」還是我們的
    ///   `CameraModeSwitcher`（第一人稱／車外追車），沙盤只提供那個顯示槽。
    ///
    ///   ⚠ 不要讓 `CameraModeSwitcher` 去吃 `Camera.main`：沙盤的主相機是正交的桌盤相機，
    ///     吃錯就會出現「鏡頭看不到東西」。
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

        [Header("物理")]
        [Tooltip("沙盤沒有碰撞體時關掉玩家重力（否則會掉到地底）。等車廂有 collider 再取消。")]
        public bool disableGravityWhenNoFloor = true;

        [Header("相機")]
        [Tooltip("把玩家相機交給沙盤的車窗槽（SandboxSceneEntry.SetWindowCamera）；取消 = 自己全屏用。")]
        public bool bindToSandboxWindow = true;

        [Tooltip("幾秒內等不到沙盤列車就放棄。")]
        public float waitSeconds = 20f;

        RegionAtlasJourney journey;
        RegionAtlasView view;
        SandboxSceneEntry entry;
        Camera playerCamera;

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
            switcher.targetCamera = camera;          // ★ 指定，不讓它自己去抓 Camera.main

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            spawner.SetSpawnPoint(spawnPoint);

            GameObject player = spawner.SpawnPlayer();
            if (player == null)
            {
                Debug.LogWarning("[橋接] 生成玩家失敗（看上面 [玩家] 的警告）。");
                yield break;
            }

            // ★ 沙盤世界是「桌面模型」，內容 prefab 裡**一個碰撞體都沒有**
            //   （BoxCollider / MeshCollider / TerrainCollider 全是 0），所以開重力只會一路掉到無底洞。
            //   這裡把玩家的重力關掉：玩家會停在生成點高度、可以水平走動（等於浮在車廂裡），
            //   等沙盤（或我們）給車廂加地板碰撞體，再把 disableGravityWhenNoFloor 取消勾選。
            if (disableGravityWhenNoFloor)
            {
                PlayerFirstPerson fp = player.GetComponent<PlayerFirstPerson>();
                if (fp != null)
                {
                    fp.useGravity = false;
                    Debug.Log("[橋接] 沙盤沒有碰撞體：已關掉玩家重力（不然會直接掉到地底）。"
                        + "要踩地板請先給車廂加 collider，再把 disableGravityWhenNoFloor 取消。");
                }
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

        /// <summary>
        /// 建玩家相機（一台、獨立、不掛在玩家底下 —— 由 `CameraModeSwitcher` 每幀擺位），
        /// 再交給沙盤的車窗槽去顯示。
        /// </summary>
        Camera PrepareCamera()
        {
            entry = Object.FindObjectOfType<SandboxSceneEntry>();
            view = Object.FindObjectOfType<RegionAtlasView>();

            var go = new GameObject("[玩家相机]");
            var cam = go.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 1000f;
            cam.depth = 2f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.rect = new Rect(0f, 0f, 1f, 1f);

            if (view != null && view.windowCamera != null)
            {
                cam.fieldOfView = view.windowCamera.fieldOfView;   // 沿用沙盤窗景的 FOV（65）
                cam.cullingMask = view.windowCamera.cullingMask;   // 沿用它的 layer 設定（已排除桌面層 30）
            }

            playerCamera = cam;

            if (bindToSandboxWindow && entry != null)
            {
                // ★ 沙盤只負責「顯示槽」：改 rect / depth / mask，加 AudioListener；
                //   相機的位置、朝向、鏡頭與近遠裁面仍然由我們的切換器決定。
                entry.SetWindowCamera(cam);
                Debug.Log("[橋接] 玩家相機已交給沙盤車窗槽（右下角 26%×27%）；"
                    + "位置與朝向仍由 CameraModeSwitcher 控制（Tab 切第一人稱／車外）。");
            }
            else if (entry == null)
            {
                Debug.LogWarning("[橋接] 場景裡沒有 SandboxSceneEntry：玩家相機改用全屏。");
            }

            return cam;
        }
    }
}
