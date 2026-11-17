using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.CameraSystem;
using Snowrail.Gameplay;
using Snowrail.Map.Regions;
using Snowrail.Train;

namespace Snowrail.Player
{
    /// <summary>
    /// 把「我們的玩家 + 第一人稱相機」接到**沙盤那列遠征列車**上，
    /// 並且可以把沙盤的**灰色佔位車廂換成我們的真實車廂**（按沙盤比例縮小）。
    ///
    /// 兩個背景知識：
    ///   1. 沙盤世界是執行期用 `Resources/SandboxLocalContent/World.prefab` 生成的，
    ///      場景裡沒有 `[列车]`、也沒有 `spawn player point`。
    ///   2. 沙盤列車用的就是我們的 `TrainConvoy`（`RegionAtlasJourney.Convoy`）。
    ///
    /// 車廂換法（對齊沙盤作者 `SandboxTrainSetup` 的設計：只換外觀、不動車根與運動）：
    ///   - 從 `Resources/Trains/Train.prefab`（= 我們 `[列车].prefab` 的副本）取 `Car_0`；
    ///   - 每節沙盤車廂底下實例化一份、依 `realCarScale` 縮小；
    ///   - 關掉佔位的 `Body` / `覆雪车顶`；
    ///   - 依模型實際包圍盒鋪「地板 + 四面牆」碰撞體（沙盤原本 **一個碰撞體都沒有**）。
    ///
    /// 相機接法：沙盤 `SandboxSceneEntry.SetWindowCamera(cam)` 只把相機塞進右下角車窗槽，
    /// 位置／朝向／鏡頭仍由 `CameraModeSwitcher` 決定。
    /// </summary>
    public sealed class SandboxTrainBridge : MonoBehaviour
    {
        /// <summary>總開關（程式裡可關）。</summary>
        public static bool Enabled = true;

        /// <summary>真實車廂 prefab 在 Resources 底下的路徑（不含副檔名）。</summary>
        public const string RealTrainResource = "Trains/Train";

        [Header("要接哪一節車廂")]
        [Tooltip("沙盤列車的車廂索引（0 = 車頭）。")]
        public int carIndex = 1;

        [Tooltip("生成點名字（沿用我們的慣例）。")]
        public string spawnPointName = "spawn player point";

        [Header("真實車廂（沙盤比例）")]
        [Tooltip("把沙盤的佔位車廂換成我們的真實車廂。")]
        public bool useRealCars = true;

        [Tooltip("車廂縮放。沙盤車距 1.8 公尺、我們車廂 3.19 公尺 → 0.56 剛好塞得下。")]
        public float realCarScale = 0.56f;

        [Tooltip("依車廂模型鋪地板與四面牆（沙盤本來沒有碰撞體）。")]
        public bool addCarColliders = true;

        [Tooltip("加上四面隱形牆（預設關：隱形牆很容易變成「莫名其妙撞牆」）。")]
        public bool addWalls = false;

        [Tooltip("把量到的車廂包圍盒印到 Console（調比例時很有用）。")]
        public bool logBounds = true;

        [Tooltip("玩家跟車廂同比例縮小（不縮會比車廂大、站不進去）。")]
        public bool scalePlayerWithCar = true;

        [Header("物理")]
        [Tooltip("有鋪地板時要不要開重力（沒地板時開重力會直接掉到地底）。")]
        public bool gravityWhenFloorExists = true;

        [Header("兩個視角（不要小地圖）")]
        [Tooltip("切換「車內第一人稱」與「沙盤外地圖鏡頭」的按鍵。")]
        public KeyCode toggleViewKey = KeyCode.Tab;

        [Tooltip("一進沙盤就從車內第一人稱開始（取消 = 先看地圖）。")]
        public bool startInFirstPerson = true;

        [Tooltip("隱藏沙盤右下角的小地圖／車窗視角（只留地圖鏡頭與第一人稱兩個）。")]
        public bool hideMinimap = true;

        [Tooltip("幾秒內等不到沙盤列車就放棄。")]
        public float waitSeconds = 20f;

        RegionAtlasJourney journey;
        RegionAtlasView view;
        SandboxSceneEntry entry;
        Camera playerCamera;
        CameraModeSwitcher switcher;
        PlayerFirstPerson playerController;
        float floorY;
        float focusLength;
        bool floorReady;
        bool firstPerson = true;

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

            // 先把車廂換成真實的（連同地板碰撞體），才知道玩家要站在哪個高度
            if (useRealCars) ReplaceCarsWithRealOnes(convoy, index);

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
            switcher.allowHotkey = false;            // Tab 由橋接自己管：它要同時處理滑鼠鎖定／釋放

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            spawner.SetSpawnPoint(spawnPoint);

            GameObject player = spawner.SpawnPlayer();
            if (player == null)
            {
                Debug.LogWarning("[橋接] 生成玩家失敗（看上面 [玩家] 的警告）。");
                yield break;
            }

            ApplyPlayerScaleAndPhysics(player);

            this.switcher = CameraModeSwitcher.EnsureInScene();
            playerController = player.GetComponent<PlayerFirstPerson>();
            SetFirstPerson(startInFirstPerson);

            Debug.Log(string.Format("[橋接] 玩家已放進沙盤列車「{0}」第 {1} 節車廂（共 {2} 節）；"
                + "車廂={3}、玩家縮放={4}、地板={5}；相機 = {6}",
                convoy.name, index, convoy.cars.Length,
                useRealCars ? "真實車廂" : "佔位車廂",
                scalePlayerWithCar ? realCarScale.ToString("0.00") : "1.00",
                floorReady ? "有" : "無",
                camera != null ? camera.name : "（沒相機）"));
        }

        // ────────────────────────────────────────────────────────────
        //  真實車廂
        // ────────────────────────────────────────────────────────────

        /// <summary>把每一節沙盤車廂換成我們的 `Car_0`，並鋪地板／牆。</summary>
        void ReplaceCarsWithRealOnes(TrainConvoy convoy, int focusIndex)
        {
            GameObject trainPrefab = Resources.Load<GameObject>(RealTrainResource);
            if (trainPrefab == null)
            {
                Debug.LogWarning("[橋接] 找不到 Resources/" + RealTrainResource
                    + "：沿用沙盤的佔位車廂（要換真車廂請確認這個 prefab 存在）。");
                return;
            }

            Transform template = FindNamed(trainPrefab.transform, "Car_0");
            if (template == null) template = FindStartsWith(trainPrefab.transform, "Car_");
            if (template == null)
            {
                Debug.LogWarning("[橋接] Resources/" + RealTrainResource + " 裡找不到 Car_N：沿用佔位車廂。");
                return;
            }

            floorReady = false;
            for (int i = 0; i < convoy.cars.Length; i++)
            {
                Transform car = convoy.cars[i];
                if (car == null) continue;

                HidePlaceholder(car);

                GameObject clone = Object.Instantiate(template.gameObject, car, false);
                clone.name = "Visual · 真實車廂";
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one * realCarScale;

                if (addCarColliders)
                {
                    float floorLocalY, carLength;
                    AddCarColliders(car, clone, convoy.carSpacing, out floorLocalY, out carLength);
                    if (i == focusIndex) { floorY = floorLocalY; focusLength = carLength; floorReady = true; }
                }
            }

            Debug.Log(string.Format("[橋接] 已把 {0} 節車廂換成真實車廂（縮放 {1:0.00}）{2}",
                convoy.cars.Length, realCarScale,
                floorReady ? "，並鋪好地板與四面牆" : ""));
        }

        /// <summary>關掉沙盤的佔位外觀（`Body` 與 `覆雪车顶`）。</summary>
        static void HidePlaceholder(Transform car)
        {
            string[] names = { "Body", "覆雪车顶", "Body_Placeholder" };
            for (int n = 0; n < names.Length; n++)
            {
                Transform t = FindNamed(car, names[n]);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        /// <summary>依模型包圍盒鋪地板（可選四面牆），回傳地板的區域 Y。</summary>
        void AddCarColliders(Transform car, GameObject model, float fallbackLength, out float floorLocalY, out float length)
        {
            Bounds local = LocalBounds(car, model, fallbackLength);
            floorLocalY = local.min.y;
            length = local.size.z;

            float thickness = 0.08f;
            float height = Mathf.Max(0.5f, local.size.y * 0.8f);

            // 地板
            var floor = new GameObject("Floor（橋接自動加）");
            floor.transform.SetParent(car, false);
            floor.transform.localPosition = new Vector3(local.center.x, local.min.y + thickness * 0.5f, local.center.z);
            floor.transform.localRotation = Quaternion.identity;
            var fc = floor.AddComponent<BoxCollider>();
            fc.size = new Vector3(local.size.x * 0.98f, thickness, local.size.z * 0.98f);

            if (logBounds)
                Debug.Log(string.Format("[橋接] 車廂「{0}」包圍盒：中心 ({1:0.00}, {2:0.00}, {3:0.00})、"
                    + "尺寸 {4:0.00} × {5:0.00} × {6:0.00}（寬×高×長），地板 y={7:0.00}",
                    car.name, local.center.x, local.center.y, local.center.z,
                    local.size.x, local.size.y, local.size.z, floorLocalY));

            // 四面牆預設不加：牆是隱形的，加了很容易變成「莫名其妙撞牆」。
            if (!addWalls) return;

            AddWall(car, "Wall +X", new Vector3(local.max.x, local.min.y + height * 0.5f, local.center.z),
                new Vector3(thickness, height, local.size.z));
            AddWall(car, "Wall -X", new Vector3(local.min.x, local.min.y + height * 0.5f, local.center.z),
                new Vector3(thickness, height, local.size.z));
            AddWall(car, "Wall +Z", new Vector3(local.center.x, local.min.y + height * 0.5f, local.max.z),
                new Vector3(local.size.x, height, thickness));
            AddWall(car, "Wall -Z", new Vector3(local.center.x, local.min.y + height * 0.5f, local.min.z),
                new Vector3(local.size.x, height, thickness));
        }

        static void AddWall(Transform car, string name, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject(name + "（橋接自動加）");
            go.transform.SetParent(car, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>把模型的 Renderer 包圍盒換算成車廂的區域座標。</summary>
        static Bounds LocalBounds(Transform car, GameObject model, float fallbackLength)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds result = new Bounds(Vector3.zero, Vector3.zero);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                // ★ 只算「真的在畫」的 renderer：未啟用的物件 bounds 是 0，
                //   把它算進去會讓整個包圍盒塌成原點附近的小盒子 ——
                //   那就是「明明沒東西卻撞到無形牆」的真因。
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;

                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;      // 也是退化值，跳過

                Vector3 min = b.min, max = b.max;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? min.x : max.x,
                        (c & 2) == 0 ? min.y : max.y,
                        (c & 4) == 0 ? min.z : max.z);
                    Vector3 localPoint = car.InverseTransformPoint(corner);
                    if (!has) { result = new Bounds(localPoint, Vector3.zero); has = true; }
                    else result.Encapsulate(localPoint);
                }
            }

            // 量不到、或量出來小到不像一節車廂 → 用沙盤車距推一個合理盒子
            bool tooSmall = !has
                || result.size.x < 0.5f || result.size.z < 0.5f || result.size.y < 0.3f;
            if (tooSmall)
            {
                float length = Mathf.Max(1f, fallbackLength) * 0.9f;
                result = new Bounds(
                    new Vector3(0f, length * 0.25f, 0f),
                    new Vector3(length * 0.5f, length * 0.5f, length));
            }

            return result;
        }

        // ────────────────────────────────────────────────────────────
        //  玩家
        // ────────────────────────────────────────────────────────────

        /// <summary>在車廂底下找（或建）生成點；高度以地板為準。</summary>
        Transform EnsureSpawnPoint(Transform car)
        {
            float y = floorReady ? floorY + 0.03f : 0.85f;

            Transform[] all = car.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, spawnPointName, System.StringComparison.OrdinalIgnoreCase))
                {
                    all[i].localPosition = new Vector3(0f, y, 0f);
                    return all[i];
                }
            }

            var go = new GameObject(spawnPointName);
            go.transform.SetParent(car, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = Quaternion.identity;

            Debug.Log(string.Format("[橋接] 在車廂「{0}」底下建立生成點（區域 y={1:0.00}，{2}）",
                car.name, y, floorReady ? "貼在模型地板上" : "沒有地板，用預設高度"));
            return go.transform;
        }

        /// <summary>玩家跟車廂同比例縮小，並決定要不要開重力。</summary>
        void ApplyPlayerScaleAndPhysics(GameObject player)
        {
            if (scalePlayerWithCar)
                player.transform.localScale = Vector3.one * Mathf.Max(0.05f, realCarScale);

            PlayerFirstPerson fp = player.GetComponent<PlayerFirstPerson>();
            if (fp == null) return;

            bool useGravity = floorReady && gravityWhenFloorExists;
            fp.useGravity = useGravity;

            if (!useGravity)
                Debug.Log("[橋接] 沒有地板 → 已關掉玩家重力（不然會直接掉到地底）。");

            // 沒有四面牆時，用「車廂長度」當可動範圍，避免走出車外掉下去。
            // ★ 注意：這是世界公尺，不是小小的固定值；範圍 = 實測車長的一半。
            if (!addWalls && focusLength > 0.1f)
            {
                fp.clampToStart = true;
                fp.range = Mathf.Max(0.6f, focusLength * 0.45f);
                Debug.Log(string.Format("[橋接] 可動範圍 = 車長一半 {0:0.00} 公尺（沒有四面牆，用範圍代替）", fp.range));
            }
            else
            {
                fp.clampToStart = false;      // 有牆就不需要半徑限制
            }
        }

        // ────────────────────────────────────────────────────────────
        //  相機
        // ────────────────────────────────────────────────────────────

        /// <summary>
        /// 建玩家相機（獨立一台，位置／朝向由 `CameraModeSwitcher` 控制），
        /// 再交給沙盤的車窗槽去顯示（右下面板）。
        /// </summary>
        Camera PrepareCamera()
        {
            entry = Object.FindObjectOfType<SandboxSceneEntry>();
            view = Object.FindObjectOfType<RegionAtlasView>();

            var go = new GameObject("[玩家相机]");
            var cam = go.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.03f * Mathf.Max(0.05f, realCarScale);
            cam.farClipPlane = 1000f;
            cam.depth = 2f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.rect = new Rect(0f, 0f, 1f, 1f);

            if (view != null && view.windowCamera != null)
            {
                cam.fieldOfView = view.windowCamera.fieldOfView;
                cam.cullingMask = view.windowCamera.cullingMask;
            }

            playerCamera = cam;

            // 小地圖（右下角車窗視角）不要了：關掉佔位相機，也不把我們的相機綁進去。
            if (hideMinimap && view != null && view.windowCamera != null)
            {
                view.windowCamera.enabled = false;
                Debug.Log("[橋接] 已關閉沙盤的右下角小地圖／車窗視角（只留地圖鏡頭與第一人稱）。");
            }

            return cam;
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleViewKey)) SetFirstPerson(!firstPerson);
        }

        /// <summary>
        /// 兩個視角，只有一個在畫：
        ///   firstPerson = true  → 我們的全屏相機；玩家可動；**滑鼠鎖進去**（走路／轉頭）
        ///   firstPerson = false → 沙盤的 mapCamera（地圖）；玩家凍住；**滑鼠放出來**（可以按 UI）
        /// </summary>
        public void SetFirstPerson(bool on)
        {
            firstPerson = on;

            if (playerCamera != null) playerCamera.enabled = on;

            bool mapOn = !on;
            if (view != null)
            {
                if (view.mapCamera != null) view.mapCamera.enabled = mapOn;
                view.enabled = mapOn;                       // 讓它每幀擺地圖相機、也讓它的 GUI 能點
                if (view.windowCamera != null) view.windowCamera.enabled = false;   // 小地圖永遠關
            }

            if (on && switcher != null) switcher.Switch(CameraModeSwitcher.Mode.Character);

            // 玩家輸入（SetInputEnabled 會順便鎖／放滑鼠）
            if (playerController != null) playerController.SetInputEnabled(on);

            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;

            Debug.Log(on
                ? "[橋接] → 車內第一人稱（滑鼠鎖定：WASD 走動、滑鼠轉頭；" + toggleViewKey + " 回地圖）"
                : "[橋接] → 沙盤地圖鏡頭（玩家凍住、滑鼠放開，可以點 UI；" + toggleViewKey + " 回車內）");
        }

        // ────────────────────────────────────────────────────────────

        static Transform FindNamed(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != root && all[i].name == name) return all[i];
            return null;
        }

        static Transform FindStartsWith(Transform root, string prefix)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != root && all[i].name.StartsWith(prefix)) return all[i];
            return null;
        }
    }
}
