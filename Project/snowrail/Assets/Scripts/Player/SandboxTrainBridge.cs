using System.Collections;
using UnityEngine;
using Snowrail.Core;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Snowrail.CameraSystem;
using Snowrail.Gameplay;
using Snowrail.Map.Regions;
using Snowrail.Train;

namespace Snowrail.Player
{
    /// <summary>
    /// 把「我們的玩家」放進沙盤，並且**整列使用我們自己的列車 prefab**（不生成任何幾何、不做縮放替換）。
    ///
    /// 做法（全盤用舊 prefab）：
    ///   1. 沙盤世界長出來後，拿到它的 `RegionAtlasJourney.Convoy`（驅動器＋沙盤路線）；
    ///   2. 實例化 `Resources/Trains/Train.prefab`（= 我們 `[列车].prefab` 的副本）；
    ///   3. 把它的 `Car_0…Car_N` 交給**同一個 `TrainConvoy`**（沿用沙盤的軌道曲線），
    ///      並用實測車長設定 `carSpacing` / `bogieHalf`；
    ///   4. 沙盤原本的佔位車廂關掉（不留兩列車）；
    ///   5. 玩家生在我們某一節車廂裡，用 prefab 自帶的碰撞體走動（我們 prefab 有 125 個 BoxCollider）。
    ///
    /// 点击右下窗口或 Tab 交换主次视图；两台相机持续显示。
    /// 车内按住右键转头，松开可点击小地图；沙盘拥有窗口布局与天气。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SandboxTrainBridge : MonoBehaviour
    {
        /// <summary>總開關（程式裡可關）。</summary>
        public static bool Enabled = true;

        /// <summary>我們的整列 prefab 在 Resources 底下的路徑（不含副檔名）。</summary>
        public const string TrainResource = "Trains/Train";

        /// <summary>旋鈕設定資產（Resources 路徑）。這個物件執行期才建立，Inspector 調的數字不會保存。</summary>
        public const string ConfigResource = "Trains/BridgeConfig";

        /// <summary>列車編組設定（舊流程的唯一來源）。</summary>
        public const string ConsistResource = "Trains/TrainConsist";

        [Header("列車")]
        [Tooltip("要用來取代沙盤列車的整列 prefab（Resources 路徑）。")]
        public string trainResource = TrainResource;

        [Tooltip("實例化後的縮放。1 = 真實尺寸（沙盤路線是為小車設計的，可能會看起來很大）。")]
        public float trainScale = 1f;

        [Tooltip("車廂長度的覆寫值（0 = 自動量測）。覺得車廂互相穿插就填實際長度，例如 3.19。")]
        public float carLengthOverride = 0f;

        [Tooltip("車廂之間額外留的空隙（公尺）。車距 = 車長 × 1.18 + 這個值。")]
        public float carGapExtra = 0.35f;

        [Tooltip("關掉沙盤原本的佔位車廂（避免同一個位置有兩列車）。")]
        public bool hideSandboxCars = true;

        [Header("玩家")]
        [Tooltip("玩家要生在第幾節車廂（0 = 車頭）。")]
        public int carIndex = 2;

        [Tooltip("生成點在車廂區域座標的高度（公尺）。")]
        public float spawnHeight = 0.2f;

        [Tooltip("生成點名字（沿用我們的慣例）。")]
        public string spawnPointName = "spawn player point";

        [Header("兩個視角")]
        [Tooltip("切換「車內第一人稱」與「沙盤地圖」的按鍵。")]
        public KeyCode toggleViewKey = KeyCode.None;

        [Tooltip("一進沙盤就從車內第一人稱開始。")]
        public bool startInFirstPerson = false;

        [Header("其他")]
        [Tooltip("幾秒內等不到沙盤列車就放棄。")]
        public float waitSeconds = 20f;

        SandboxSceneEntry entry;
        bool controlsActive;
        RegionAtlasJourney journey;
        RegionAtlasView view;
        Camera playerCamera;
        int cabinShadowLights = 1;
        CameraModeSwitcher switcher;
        PlayerFirstPerson playerController;
        Snowrail.Interaction.PlayerInteractor interactor;
        GameObject[] cabinHudParts;
        /// <summary>UiRoot 底下屬於「車內 HUD」的模組；其餘模組（切換按鈕、事件桌、設施窗、提示窗）兩個視角都要用。</summary>
        static readonly string[] CabinHudModules = { "StatusBar", "HandCardBar" };
        bool startButtonWasActive, stopButtonWasActive, capturedMapButtons;
        TrainConvoy convoy;
        Transform[] cars;
        Transform trainRoot;
        TrainConsist kit;
        PlayerPlatformRider rider;
        TrainGangways gangways;
        Transform spawnCar;
        bool warnedTrackNotReady;
        Transform spawnPointRef;
        Transform playerRoot;
        CharacterController playerControllerCc;
        float carSpacing = 3.75f, bodyLength;

        bool firstPerson = true;
        public bool IsFirstPerson => firstPerson;
        public Camera CabinCamera => playerCamera;
        public event System.Action<bool> ViewChanged;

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

        /// <summary>
        /// 從 `Resources/Trains/BridgeConfig.asset` 讀旋鈕（這個物件是執行期建立的，
        /// 在 Inspector 調的數字不會保存；改資產才會每次 Play 都生效）。
        /// </summary>
        void ApplyConfig()
        {
            SandboxBridgeConfig cfg = Resources.Load<SandboxBridgeConfig>(ConfigResource);
            if (cfg == null)
            {
                Debug.Log("[橋接] 找不到 Resources/" + ConfigResource + "：用程式預設值。"
                    + "（想固定旋鈕就建這個資產：右鍵 → Create → Snowrail/沙盤/列車橋接設定）");
                return;
            }

            if (!string.IsNullOrEmpty(cfg.trainResource)) trainResource = cfg.trainResource;
            trainScale = cfg.trainScale > 0.01f ? cfg.trainScale : 1f;
            carLengthOverride = Mathf.Max(0f, cfg.carLengthOverride);
            carGapExtra = cfg.carGapExtra;
            hideSandboxCars = cfg.hideSandboxCars;

            carIndex = cfg.carIndex;
            if (!string.IsNullOrEmpty(cfg.spawnPointName)) spawnPointName = cfg.spawnPointName;
            spawnHeight = cfg.spawnHeight;

            toggleViewKey = cfg.toggleViewKey;
            startInFirstPerson = cfg.startInFirstPerson;
            cabinShadowLights = cfg.cabinShadowLights;

            Debug.Log(string.Format("[橋接] 已套用設定資產：缩放 {0:0.00}、車長覆寫 {1:0.00}、"
                + "額外車距 {2:0.00}、車廂 {3}、視角鍵 {4}",
                trainScale, carLengthOverride, carGapExtra, carIndex, toggleViewKey));
        }

        IEnumerator Start()
        {
            ApplyConfig();
            entry = Object.FindObjectOfType<SandboxSceneEntry>();
            Debug.Log("[橋接] 等沙盤世界與列車生成…");

            float deadline = Time.time + waitSeconds;
            while (Time.time < deadline)
            {
                journey = Object.FindObjectOfType<RegionAtlasJourney>();
                if (journey != null && journey.Convoy != null && journey.Convoy.track != null)
                    break;
                yield return null;
            }

            if (journey == null || journey.Convoy == null)
            {
                Debug.LogWarning("[橋接] 等不到沙盤列車（RegionAtlasJourney.Convoy）：玩家沒有生成。");
                yield break;
            }

            if (!InstallPrefabTrain())
            {
                Debug.LogWarning("[橋接] 換不上我們的列車 prefab：玩家沒有生成。");
                yield break;
            }

            // ★ 等兩幀：InstallPrefabTrain() 裡的 convoy.Place() 會把 5 節車**瞬間搬到軌道上**
            //   （第一幀的位移可以是 60 公尺）。如果玩家這時已經生成，跟隨器第一幀就要吃掉這 60 公尺，
            //   CharacterController 會被丟進場景幾何裡卡住 —— 這就是「人被丟到很遠的地底」的真因。
            yield return null;
            yield return null;
            Physics.SyncTransforms();
            Debug.Log("[橋接] 等列車就位後才生成玩家（避免第一幀被 60 公尺的位移甩出去）");

            int index = Mathf.Clamp(carIndex, 0, cars.Length - 1);
            // ★ 照舊的做法：直接用 prefab 裡**原本就設好的** spawn player point。
            //   （它在 Car_?/Stove 底下，區域 y=0.902）；找不到才自己建一個。
            Transform spawnPoint = FindExistingSpawnPoint();
            if (spawnPoint == null)
            {
                spawnPoint = CreateSpawnPoint(cars[index]);
                Debug.LogWarning("[橋接] prefab 裡沒有 spawn player point：在「" + cars[index].name
                    + "」建立一個（區域 y=" + spawnHeight + "）");
            }
            Transform car = cars[index];
            spawnPointRef = spawnPoint;

            // Retire only the old sandbox adapter; retain teammate movement and camera control.
            var fallback = journey.GetComponentInChildren<SandboxCabinView>();
            if (fallback) fallback.gameObject.SetActive(false);
            Camera camera = PrepareCamera();
            switcher = CameraModeSwitcher.EnsureInScene();
            switcher.targetCamera = camera;
            switcher.trainRoot = trainRoot;
            switcher.convoy = convoy;
            switcher.allowHotkey = false;            // Tab 由橋接管（要一起處理滑鼠）
            // ★ 接管這個 switcher：之後任何 EnsureInScene()/ResolveConfig() 都不能再把熱鍵打開
            //   （否則按 Tab 會切到舊的「車外跟車鏡頭」，就回不到車內了）
            switcher.externalControl = true;

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            spawner.SetSpawnPoint(spawnPoint);
            GameObject player = spawner.SpawnPlayer();
            if (player == null)
            {
                Debug.LogWarning("[橋接] 生成玩家失敗（看上面 [玩家] 的警告）。");
                yield break;
            }

            playerRoot = player.transform;
            playerControllerCc = player.GetComponent<CharacterController>();
            playerController = player.GetComponent<PlayerFirstPerson>();

            // 互動偵測器：玩家身上只負責「發現 + 提示 + 按 E」；互動內容寫在物件自己的腳本裡。
            interactor = player.GetComponent<Snowrail.Interaction.PlayerInteractor>();
            if (interactor == null) interactor = player.AddComponent<Snowrail.Interaction.PlayerInteractor>();
            Debug.Log("[橋接] 互動偵測器已掛在玩家身上（射線 3 公尺、按 E）。");
            if (playerController != null)
            {
                playerController.useGravity = true;      // 我們的 prefab 自帶碰撞體，可以踩
                playerController.clampToStart = false;   // 不用半徑限制：靠車廂自己的牆
            }

            // ★ 讓跟隨器認「生成點所在的那一節車」。只靠自動選車時，
            //   如果玩家一開始離那節車很遠，旋轉誤差會把人甩到很遠的地方。
            spawnCar = CarContaining(spawnPoint);
            rider = player.GetComponent<PlayerPlatformRider>();
            if (rider == null) rider = player.AddComponent<PlayerPlatformRider>();
            rider.convoy = convoy;
            rider.Bind(spawnCar != null ? spawnCar : cars[index]);
            EnsureAudioListener(player.transform);
            Debug.Log("[橋接] 跟隨平台 = " + (spawnCar != null ? spawnCar.name : cars[index].name)
                + "（生成點的父車廂）");

            Invoke(nameof(DumpUiOnce), 1.5f);
            ApplyView(SandboxSceneEntry.ConsumeCabinIntent() || startInFirstPerson);

            if (GetComponent<Snowrail.Exploration.SandboxGuideFlow>() == null)
                gameObject.AddComponent<Snowrail.Exploration.SandboxGuideFlow>();

            StartCoroutine(Diagnose(spawnCar != null ? spawnCar : cars[index], player.transform));
        }

        /// <summary>前 5 秒每秒印一次「玩家 vs 車廂」的位置，用來抓「人被甩到很遠」。</summary>
        IEnumerator Diagnose(Transform car, Transform player)
        {
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(1f);
                if (car == null || player == null) yield break;

                // Debug.Log(string.Format("[橋接][診斷] {0}s：玩家 {1} / 車廂「{2}」{3} / 距離 {4:0.00} 公尺 / 玩家 y={5:0.00}",
                //     i + 1,
                //     player.position.ToString("0.0"),
                //     car.name,
                //     car.position.ToString("0.0"),
                //     Vector3.Distance(player.position, car.position),
                //     player.position.y));
            }
        }

        /// <summary>往上找：這個 transform 屬於哪一節車（`cars[]` 裡的元素）。</summary>
        Transform CarContaining(Transform t)
        {
            if (t == null || cars == null) return null;
            Transform p = t;
            while (p != null)
            {
                for (int i = 0; i < cars.Length; i++)
                    if (cars[i] == p) return cars[i];
                p = p.parent;
            }
            return null;
        }

        // ────────────────────────────────────────────────────────────
        //  整列換成我們的 prefab
        // ────────────────────────────────────────────────────────────

        /// <summary>
        /// 實例化我們的整列 prefab，把它的 Car_N 接到沙盤同一個 TrainConvoy 上。
        /// **不生成任何幾何、不做縮放替換**。
        /// </summary>
        bool InstallPrefabTrain()
        {
            // ★ 優先讀「TrainConsist」——那才是舊流程的唯一來源（哪個 prefab、車距、過道參數都在裡面）。
            //   Resources 裡的副本只是為了讓執行期載得到；資產內的 prefab 引用會一起被帶進來。
            kit = Resources.Load<TrainConsist>(ConsistResource);
            if (kit == null)
            {
                Debug.Log("[橋接] 找不到 Resources/" + ConsistResource
                    + "：用 Resources/Trains/Train.prefab 這份副本，車距與過道用程式預設值。");
            }

            GameObject prefab = kit != null && kit.trainPrefab != null
                ? kit.trainPrefab
                : Resources.Load<GameObject>(trainResource);

            if (prefab == null)
            {
                Debug.LogError("[橋接] 找不到列車 prefab（TrainConsist.trainPrefab 與 Resources/" + trainResource + " 都空）。");
                return false;
            }
            if (kit != null && kit.trainPrefab != null)
                Debug.Log("[橋接] 列車 prefab 來自 TrainConsist：" + kit.trainPrefab.name);

            GameObject instance = Object.Instantiate(prefab);
            // The prefab carries its review-scene mover. The sandbox journey is
            // the sole movement authority; never leave a second Update driving these cars.
            foreach (var mover in instance.GetComponentsInChildren<TrainConvoy>(true)) mover.enabled = false;
            foreach (var track in instance.GetComponentsInChildren<TrainRailTrack>(true)) track.enabled = false;
            trainRoot = instance.transform;
            instance.name = "列車（我們的 prefab）";
            if (!Mathf.Approximately(trainScale, 1f))
                instance.transform.localScale = Vector3.one * trainScale;

            // 收集 Car_N
            var found = new System.Collections.Generic.List<Transform>();
            Transform[] all = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < 6; i++)
            {
                Transform c = FindNamed(instance.transform, "Car_" + i);
                if (c != null) found.Add(c);
            }
            if (found.Count == 0)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != instance.transform && all[i].name.StartsWith("Car_")) found.Add(all[i]);
            }
            if (found.Count == 0)
            {
                Debug.LogError("[橋接] 這份 prefab 裡沒有 Car_N：請確認 [列车].prefab 的結構。");
                Object.Destroy(instance);
                return false;
            }

            cars = found.ToArray();
            // Furniture is a compound moving collider, not hundreds of moving static bodies.
            foreach (var carriage in cars)
            {
                var body = carriage.GetComponent<Rigidbody>();
                if (!body) body = carriage.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.None; // The rail sampler owns each pose.
            }
            float measured = carLengthOverride > 0.1f ? carLengthOverride : MeasureCarLength(cars[0]);
            if (measured < 2.5f)
            {
                Debug.LogWarning("[橋接] 量到的車長只有 " + measured.ToString("0.00") + " 公尺（不太對）：改用 3.19 公尺");
                measured = 3.19f;
            }
            bodyLength = measured;
            float gapExtra = kit != null ? (kit.carGap > 0 ? kit.carGap : Mathf.Clamp(measured * .18f, .35f, 1.5f)) : measured * .18f + carGapExtra;
            carSpacing = Mathf.Max(1f, measured + gapExtra);
            Debug.Log(string.Format("[橋接] 車長 {0:0.00} 公尺 → 車距 {1:0.00} 公尺（含額外 {2:0.00}）",
                measured, carSpacing, gapExtra));

            // 隱藏沙盤原本的車廂（不刪，之後想切回去還在）
            if (hideSandboxCars && journey.cars != null)
            {
                for (int i = 0; i < journey.cars.Length; i++)
                    if (journey.cars[i] != null) journey.cars[i].gameObject.SetActive(false);
            }

            // ★ 沿用沙盤同一個 TrainConvoy（同一條軌道曲線、同一個運動器），只換車廂
            convoy = journey.Convoy;
            convoy.cars = cars;
            convoy.carSpacing = carSpacing;
            convoy.bogieHalf = kit != null && kit.bogieHalfOverride > 0 ? kit.bogieHalfOverride : measured * .48f;
            convoy.startOffset = Mathf.Clamp(
                carSpacing * (cars.Length - 1) + convoy.bogieHalf + 1f,
                0f, Mathf.Max(0f, convoy.track.Length - 2f));
            if (!journey.RestoredJourney) convoy.SetProgress(convoy.startOffset);
            else convoy.Place();
            Physics.SyncTransforms();   // ★ 剛搬完位置，先讓物理引擎同步，不然射線打不到新位置

            // 讓旅程（路線記錄、窗景取點）也認這幾節車
            journey.cars = cars;

            // ★ 動畫保險：prefab 裡的 PlayableDirector 一律「不要自動播、先停住」，
            //   避免一生成就自己演、或五節車一起演（Timeline 只在 Car_2 放，這裡再壓一次）。
            PlayableDirector[] directors = instance.GetComponentsInChildren<PlayableDirector>(true);
            for (int i = 0; i < directors.Length; i++)
            {
                if (directors[i] == null) continue;
                directors[i].playOnAwake = false;
                directors[i].Stop();
            }
            if (directors.Length > 0)
                Debug.Log("[橋接] 列車上有 " + directors.Length + " 個 PlayableDirector：已設成不自動播放並停住。");

            // ★ 把「編組參數」也寫回旅程：沙盤在換線／岔路時會**重建整個 TrainConvoy**
            //   （RegionAtlasJourney.Install() → new GameObject + AddComponent<TrainConvoy>），
            //   到時它會用自己的 spacing(1.8) / bogieHalf(.6) → 我們的 3.19 公尺車廂就會疊在一起。
            journey.spacing = carSpacing;
            journey.bogieHalf = convoy.bogieHalf;
            Debug.Log(string.Format("[橋接] 已把編組參數寫回旅程：spacing {0:0.00}、bogieHalf {1:0.00}（換線重建時才不會縮回 1.8）",
                journey.spacing, journey.bogieHalf));

            // 車廂間的過道（我們 prefab 自帶的 TrainGangways，但它的 links / collars 都是空的）
            gangways = instance.GetComponentInChildren<TrainGangways>(true);
            if (kit != null && !kit.makeGangways)
            {
                Debug.Log("[橋接] TrainConsist 的 makeGangways = false：不做過道。");
            }
            else if (gangways != null)
            {
                int seams = Mathf.Max(0, cars.Length - 1);

                if (gangways.links == null || gangways.links.Length == 0)
                {
                    gangways.links = MakeGangwayLinks(instance.transform, seams);
                    Debug.Log("[橋接] prefab 的 TrainGangways.links 是空的 → 已在執行期建立 " + gangways.links.Length + " 段過道主體（你的 prefab）");
                }

                // ★ 橡膠套：舊版是「1 根主體 + 2 個程序生成的套」，套子需要有 MeshFilter 才會被建出來
                if (gangways.collars == null || gangways.collars.Length < seams * 2)
                {
                    gangways.collars = MakeSleeveCollars(instance.transform, seams * 2);
                    Debug.Log("[橋接] 已在執行期建立 " + gangways.collars.Length + " 個橡膠套（每條縫 2 個）");
                }
                gangways.collarSleeves = true;
                if (kit != null)
                {
                    gangways.sleeveLength = kit.gangwaySleeveLength;
                    gangways.halvesOverlap = kit.gangwayOverlap;
                    gangways.crossShrink = kit.gangwayCrossShrink;
                    if (kit.gangwaySleeveMaterial != null) gangways.sleeveMaterial = kit.gangwaySleeveMaterial;
                }

                gangways.Bind(convoy, gangways.links, bodyLength);

                // prefab 的 lift = 1.3（那是舊模型的比例）；用在我們的車上會讓過道浮到車頂上方，
                // 看起來就像「沒生成」。歸零讓它落在兩節車的接縫中間。
                gangways.lift = 0f;
                gangways.tuck = kit != null ? kit.gangwayTuck : .12f;
                gangways.minSpan = 0.05f;

                gangways.Place();

                for (int i = 0; i < gangways.links.Length; i++)
                {
                    Transform l = gangways.links[i];
                    if (l == null) continue;
                    Debug.Log(string.Format("[橋接] 過道 {0}：{1}，位置 {2}，縮放 {3}",
                        i, l.gameObject.activeSelf ? "顯示" : "隱藏",
                        l.position.ToString("0.00"), l.localScale.ToString("0.00")));
                }

                Debug.Log(string.Format("[橋接] 過道已綁定：{0} 段（車長 {1:0.00} 公尺）",
                    gangways.links != null ? gangways.links.Length : 0, bodyLength));
            }
            else
            {
                Debug.Log("[橋接] prefab 裡沒有 TrainGangways：不做車廂間過道。");
            }

            Debug.Log(string.Format("[橋接] 已換上我們的列車 prefab：{0} 節、車距 {1:0.00} 公尺、"
                + "轉向架半距 {2:0.00} 公尺（縮放 {3:0.00}）",
                cars.Length, carSpacing, convoy.bogieHalf, trainScale));
            return true;
        }

        /// <summary>量一節車廂的長度（只用真的有在畫的 Renderer；量不到就用 3.19 公尺）。</summary>
        static float MeasureCarLength(Transform car)
        {
            return SandboxTrainWeather.TryMeasure(car, car.Find("Body") ?? car, out var bounds)
                ? bounds.size.z * Mathf.Abs(car.lossyScale.z) : 3.19f;
        }

        // ────────────────────────────────────────────────────────────
        //  玩家
        // ────────────────────────────────────────────────────────────

        /// <summary>在整列 prefab 裡找原本就設好的 `spawn player point`（不猜位置、不建新的）。</summary>
        Transform FindExistingSpawnPoint()
        {
            if (string.IsNullOrEmpty(spawnPointName)) return null;

            Transform[] all = trainRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (!string.Equals(all[i].name, spawnPointName, System.StringComparison.OrdinalIgnoreCase)) continue;

                Debug.Log(string.Format("[橋接] 使用 prefab 原本的生成點：{0}（區域座標 {1}）",
                    PathOf(all[i]), all[i].localPosition.ToString("0.000")));
                return all[i];
            }
            return null;
        }

        /// <summary>真的找不到才建一個（預設在指定車廂、區域 y = spawnHeight）。</summary>
        Transform CreateSpawnPoint(Transform car)
        {
            Transform[] all = car.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (string.Equals(all[i].name, spawnPointName, System.StringComparison.OrdinalIgnoreCase))
                    return all[i];

            var go = new GameObject(spawnPointName);
            go.transform.SetParent(car, false);
            go.transform.localPosition = new Vector3(0f, spawnHeight, 0f);
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        static string PathOf(Transform t)
        {
            string path = t.name;
            Transform p = t.parent;
            int guard = 0;
            while (p != null && guard++ < 8)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }

        // ────────────────────────────────────────────────────────────
        //  兩個視角
        // ────────────────────────────────────────────────────────────

        Camera PrepareCamera()
        {
            view = Object.FindObjectOfType<RegionAtlasView>();

            var go = new GameObject("[玩家相机]");
            var cam = go.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 1500f;
            cam.depth = 2f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.rect = new Rect(0f, 0f, 1f, 1f);

            if (view != null && view.windowCamera != null)
            {
                cam.fieldOfView = view.windowCamera.fieldOfView;
                cam.cullingMask = view.windowCamera.cullingMask;
            }

            playerCamera = cam;
            CoachInteriorLens.BindCamera(cam, cars);
            var shadowBudget = cam.gameObject.AddComponent<CoachShadowBudget>();
            shadowBudget.Configure(cam, cars, cabinShadowLights);

            SetupFullScreenCameras(cam);

            // ★ 以前 `entry.SetWindowCamera(cam, true)` 會順便幫相機加 SandboxWindowEnvironment；
            //   我們不再走那條路，所以自己加，否則 SandboxTrainWeather.Bind 會 NRE。
            var environment = cam.GetComponent<SandboxWindowEnvironment>();
            if (environment == null) environment = cam.gameObject.AddComponent<SandboxWindowEnvironment>();
            environment.sharedSky = true;
            environment.enabled = true;

            SandboxTrainWeather.Bind(cam, cars, gangways != null ? gangways.links : null);

            return cam;
        }

        /// <summary>
        /// 場上一定要有一個 AudioListener。
        /// 以前是「小窗相機」身上那個在充當；我們把相機全屏化並關掉小窗後就沒有了，
        /// 所以把聽點掛在玩家身上（子物件、一直啟用，切到沙盤視角也不會靜音）。
        /// </summary>
        void EnsureAudioListener(Transform player)
        {
            // 场上可能有一个 disabled 的占位相机听点：FindObjectOfType 仍会找到它，
            // 但它不出声。必须确认真有一个 active + enabled 的 AudioListener。
            AudioListener[] listeners = Object.FindObjectsOfType<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null && listeners[i].isActiveAndEnabled) return;
            }

            AudioListener existing = player != null ? player.GetComponentInChildren<AudioListener>(true) : null;
            if (existing != null)
            {
                existing.enabled = true;
                return;
            }

            var go = new GameObject("[音訊聽點]");
            go.transform.SetParent(player, false);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<AudioListener>();
            Debug.Log("[橋接] 場上沒有啟用的 AudioListener，已在玩家身上補一個。");
        }

        /// <summary>
        /// ★ 不再使用同學的「右下小窗」：回到我們原本的兩個全屏視角
        ///   （車內＝我們的相機全屏；沙盤地圖＝mapCamera 全屏）。
        ///   這裡把 ① 小窗換手機制停掉（SandboxSceneEntry）
        ///   ② 小窗相機（windowCamera）關掉　③ mapCamera 恢復全屏。
        /// </summary>
        void SetupFullScreenCameras(Camera cam)
        {
            if (entry != null)
            {
                entry.UseExternalCameraLayout(cam);
                Debug.Log("[桥接] 相机布局交由列车视角控制，保留下车与天气接线。");
            }

            if (view != null)
            {
                view.drivePlaceholderWindow = false;
                if (view.mapCamera != null)
                {
                    view.mapCamera.rect = new Rect(0f, 0f, 1f, 1f);
                    view.mapCamera.depth = 0f;
                }
                if (view.windowCamera != null && view.windowCamera != cam)
                {
                    view.windowCamera.rect = new Rect(0f, 0f, 1f, 1f);
                    view.windowCamera.enabled = false;
                }
            }

            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.depth = 2f;
        }


        /// <summary>
        /// 沙盤在岔路／換線時會**重建 TrainConvoy**（RegionAtlasJourney.Install），
        /// 新物件會用旅程自己的 spacing／bogieHalf → 車廂立刻疊在一起、過道與跟隨器也會斷。
        /// 這裡每一幀檢查，一發現換了物件或車距被改掉，就整套重新套用。
        /// </summary>
        void WatchConvoy()
        {
            if (journey == null || cars == null || cars.Length == 0) return;

            TrainConvoy live = journey.Convoy;
            if (live == null) return;

            bool sameObject = live == convoy;
            bool sameSpacing = Mathf.Abs(live.carSpacing - carSpacing) < 0.01f;
            if (sameObject && sameSpacing) return;

            // ★ 新列車的軌道可能還沒建好（換線時先 new GameObject 再 Rebuild）。
            //   軌道沒好就 Place()，車廂會被丟到 (0,0,0)／很遠的地底 —— 所以等它好再動。
            if (live.track == null || live.track.Length < 2f)
            {
                if (!warnedTrackNotReady)
                {
                    warnedTrackNotReady = true;
                    Debug.Log("[橋接] 新列車的軌道還沒建好：等下一幀再套用（不先搬車廂）。");
                }
                return;
            }

            warnedTrackNotReady = false;

            // 先記住「沙盤把車頭放在哪一個弧長」，套用我們的車距後仍要停在同一個位置，
            // 否則 startOffset 會用沙盤的 1.8 算，車輛會被夾到起點、看起來像整列被搬走。
            float progress = live.Progress;
            float trackLength = live.track.Length;

            Debug.Log(string.Format("[橋接] 沙盤重建了列車（換線／岔路）：重新套用（progress {0:0.0} / 軌道 {1:0.0}）",
                progress, trackLength));

            convoy = live;
            // Journey may reverse this shared array for retreat; never restore the old direction.
            cars = journey.cars;
            convoy.cars = cars;
            if (switcher) switcher.convoy = convoy;
            convoy.carSpacing = carSpacing;
            convoy.bogieHalf = journey.bogieHalf;

            journey.cars = cars;
            journey.spacing = carSpacing;
            journey.bogieHalf = convoy.bogieHalf;

            float minStart = carSpacing * (cars.Length - 1) + convoy.bogieHalf + 1f;
            convoy.startOffset = Mathf.Clamp(progress, minStart, Mathf.Max(minStart, trackLength - 2f));
            convoy.Place();
            Physics.SyncTransforms();

            // 玩家跟著搬到新車廂（先關 CC，避免阻擋瞬移）
            // Rebuilding a route keeps the same car transforms and player position.
            // The existing platform rider carries the player; do not teleport to spawn.

            if (rider != null)
            {
                rider.convoy = convoy;
                // Preserve the current ridden car, including after walking through a gangway.
            }

            if (gangways != null && gangways.isActiveAndEnabled)
            {
                gangways.Bind(convoy, gangways.links, bodyLength);
                gangways.Place();
            }

            // 印出車頭位置，方便確認整列有沒有被搬走
            Debug.Log("[橋接] 重新套用後車廂位置："
                + (cars.Length > 0 && cars[0] != null ? cars[0].position.ToString("0.0") : "?"));
        }
        void Update()
        {
            WatchConvoy();
            if (!playerController) return;
            if (toggleViewKey != KeyCode.None && Input.GetKeyDown(toggleViewKey)) ApplyView(!firstPerson);

            bool active = firstPerson && (view == null || !view.EventTableOpen);
            if (active != controlsActive) ApplyInput(active);
            ApplyCabinHud();   // 事件桌在沙盤視角開／關時 active 不會變，所以每幀自己對一次

        }

        /// <summary>
        /// 兩個全屏視角（回到我們原本的做法，沒有右下小窗）：
        ///   cabin=true  → 車內第一人稱：我們的相機全屏、吃掉游標
        ///   cabin=false → 沙盤地圖：mapCamera 全屏、放開游標、地圖 UI 可點
        /// Tab 切換。
        /// </summary>
        public void ApplyView(bool cabin)
        {
            bool changed = firstPerson != cabin;
            firstPerson = cabin;

            if (playerCamera != null) playerCamera.enabled = cabin;

            if (view != null)
            {
                view.enabled = !cabin;                                    // 地圖的輸入與 IMGUI UI 一起關/開
                if (view.mapCamera != null) view.mapCamera.enabled = !cabin;
                if (view.windowCamera != null && view.windowCamera != playerCamera)
                    view.windowCamera.enabled = false;                     // 小窗相機永久關掉
                // Tab / 按钮切回沙盘时回到跟车视角，避免之前拖图把 follow 留在 false。
                if (!cabin) view.FollowTrain();
            }

            if (switcher != null)
            {
                // Timeline 的相机接管如果因失败/中断没有正常 EndOverride，
                // 这里会留下 overrideAnchor；切回 A 时相机会停在门前的演出位姿（C）。
                if (switcher.HasOverride)
                {
                    switcher.EndOverride();
                    Debug.LogWarning("[橋接] 清理残留的相机 override，避免 Tab 回到错误的机位。");
                }

                if (cabin) switcher.Switch(CameraModeSwitcher.Mode.Character);
            }

            ApplyUiForMode(cabin);
            ApplyInput(cabin);
            if (changed) ViewChanged?.Invoke(cabin);
        }

        /// <summary>（保留給外部呼叫）切到車內／沙盤。</summary>
        public void SetFirstPerson(bool on) { ApplyView(on); }

        /// <summary>舊的焦點事件（SandboxSceneEntry 已停用，這裡只做相容）。</summary>
        void OnCabinFocus(bool on) { ApplyView(on); }

        /// <summary>
        /// 車內／沙盤兩套 UI 的顯示切換。
        /// 同學的 InteriorUI 是「車內 HUD（手牌、狀態）」，它一掛進場景就會一直顯示；
        /// 沙盤地圖模式的 UI 由 RegionAtlasView 自己畫（MapInputActive 控制）。
        /// 這裡只做一件事：**沙盤地圖模式下把車內 HUD 收起來**，避免兩套 UI 疊在一起。
        /// </summary>
        /// <summary>
        /// 車內模式下把「沙盤地圖的操作按鈕」（開車／關車／下車）收起來。
        /// 那些按鈕屬於地圖視角，人在車廂裡時不該看到；
        /// SandboxSceneEntry.Update 每幀會依 Journey.IsStationary 重設「下車」按鈕，
        /// 所以這裡放在 LateUpdate 才壓得住。
        /// </summary>
        void LateUpdate()
        {
            if (controlsActive) HideMapButtons();
        }

        void HideMapButtons()
        {
            if (entry == null) return;
            HideIfActive(entry.startButton);
            HideIfActive(entry.stopButton);
        }

        static void HideIfActive(UnityEngine.UI.Button b)
        {
            if (b != null && b.gameObject.activeSelf) b.gameObject.SetActive(false);
        }

        /// <summary>回到地圖視角時，把被我們收起來的按鈕還原成原本的樣子。</summary>
        void RestoreMapButtons()
        {
            if (entry == null) return;
            if (entry.startButton != null && startButtonWasActive) entry.startButton.gameObject.SetActive(true);
            if (entry.stopButton != null && stopButtonWasActive) entry.stopButton.gameObject.SetActive(true);
        }

        void ApplyUiForMode(bool cabin)
        {
            if (!capturedMapButtons && entry != null)
            {
                capturedMapButtons = true;
                if (entry.startButton != null) startButtonWasActive = entry.startButton.gameObject.activeSelf;
                if (entry.stopButton != null) stopButtonWasActive = entry.stopButton.gameObject.activeSelf;
            }

            ApplyCabinHud();

            // 沙盤地圖的「開車／關車／下車」按鈕：車內收起來，回地圖還原
            if (cabin) HideMapButtons();
            else RestoreMapButtons();
        }

        /// <summary>
        /// 車內 HUD（狀態列、手牌）只在車內視角、或事件桌打開要出牌時顯示；
        /// 沙盤地圖視角收起來，否則會和 RegionAtlasView 自己畫的地圖面板疊在一起。
        /// 2026-11-21 UI 根物件由 InteriorUI 改名為 UiRoot、並放進了兩個視角都要用的模組，
        /// 所以不能再整個根物件開關：新場景只收 <see cref="CabinHudModules"/>，舊場景（還是 InteriorUI）照舊整個收。
        /// </summary>
        void ApplyCabinHud()
        {
            if (cabinHudParts == null) cabinHudParts = FindCabinHudParts();   // UI 根物件一開始就在場景裡，找一次就夠
            bool show = firstPerson || (view != null && view.EventTableOpen);
            for (int i = 0; i < cabinHudParts.Length; i++)
                if (cabinHudParts[i] != null && cabinHudParts[i].activeSelf != show) cabinHudParts[i].SetActive(show);
        }

        static GameObject[] FindCabinHudParts()
        {
            var parts = new System.Collections.Generic.List<GameObject>();
            GameObject legacy = FindRoot("InteriorUI");
            if (legacy != null) parts.Add(legacy);
            GameObject root = FindRoot("UiRoot");
            if (root != null)
                for (int i = 0; i < CabinHudModules.Length; i++)
                {
                    Transform module = root.transform.Find(CabinHudModules[i]);
                    if (module != null) parts.Add(module.gameObject);
                }
            return parts.ToArray();
        }

        static GameObject FindRoot(string name)
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null && roots[i].name == name) return roots[i];
            return null;
        }

        /// <summary>開場印一次畫面上有哪些東西，方便對照「誰彈出來了」。</summary>
        void DumpUiOnce()
        {
            var sb = new System.Text.StringBuilder("[橋接][UI] 場景根物件：\n");
            GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == null) continue;
                Canvas[] cs = go.GetComponentsInChildren<Canvas>(true);
                sb.Append("  · ").Append(go.name)
                  .Append("（active=").Append(go.activeInHierarchy ? "1" : "0")
                  .Append("，Canvas ").Append(cs.Length).Append(" 個");
                for (int k = 0; k < cs.Length && k < 3; k++)
                    sb.Append("｜").Append(cs[k].name).Append(" order=").Append(cs[k].sortingOrder)
                      .Append(cs[k].gameObject.activeInHierarchy ? "" : "(停用)");
                sb.Append("）\n");
            }
            Debug.Log(sb.ToString());
        }

        void ApplyInput(bool active)
        {
            controlsActive = active;
            if (playerController) playerController.SetInputEnabled(active);
            if (interactor) interactor.inputEnabled = active;
            ApplyUiForMode(active);

            // ★ 車內（第一人稱）：把游標吃進去，直接轉視角；按 ESC 才放開。
            //   沙盤地圖／事件表：放開游標，讓 UI 點得到。
            //   具体写 Cursor 的事情交给 CursorController，这里只表达"玩家层想不想锁"。
            CursorController.SetGameplayLock(active);
        }

        void OnDestroy() { if (entry) entry.CabinFocusChanged -= OnCabinFocus; }

        static Transform FindNamed(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != root && all[i].name == name) return all[i];
            return null;
        }

        /// <summary>
        /// 執行期建立過道本體（prefab 的 TrainGangways.links 是空的）。
        /// `TrainGangways.Place()` 會自己擺位、並把 Z 縮放到剛好跨過車縫，所以這裡只要給 1 公尺的方塊。
        /// </summary>
        /// <summary>
        /// 執行期建立「橡膠套」的空殼：只要 MeshFilter（`TrainGangways.BuildSleeve` 會自己生成網格）
        /// 加上 MeshRenderer（材質由它自己配）。每條接縫 2 個（車尾端、車頭端）。
        /// </summary>
        static Transform[] MakeSleeveCollars(Transform parent, int count)
        {
            int n = Mathf.Max(0, count);
            var list = new Transform[n];

            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("GangwaySleeve " + i + "（執行期橡膠套）");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                list[i] = go.transform;
            }

            return list;
        }

        Transform[] MakeGangwayLinks(Transform parent, int count)
        {
            int n = Mathf.Max(0, count);
            var list = new Transform[n];

            // ★ 用你在 TrainConsist 指定的那個過道 prefab（Resources 副本），不是自己做的方塊。
            //   合約：長 1 公尺、沿 local +Z、原點在幾何中心 —— Place() 只會拉伸 Z。
            GameObject prefab = kit != null && kit.gangwayPrefab != null
                ? kit.gangwayPrefab
                : Resources.Load<GameObject>("Trains/Gangway");
            if (prefab == null)
            {
                Debug.LogWarning("[橋接] 找不到 Resources/Trains/Gangway：退回深灰方塊（不是你的 prefab 外觀）。");
            }

            for (int i = 0; i < n; i++)
            {
                GameObject go;
                if (prefab != null)
                {
                    go = Object.Instantiate(prefab, parent, false);
                    go.name = "Gangway " + i + "（你的 prefab）";
                    // ★ 不要動它的碰撞體：你 prefab 裡本來就有 4 個 BoxCollider（走道地板＋側壁），
                    //   那是玩家走過去要踩的東西。之前我在這裡把 Collider 全部 Destroy 掉，
                    //   所以才會「一走過去就掉下地底」。
                    int colliderCount = go.GetComponentsInChildren<Collider>(true).Length;
                    if (colliderCount == 0)
                        Debug.LogWarning("[橋接] 你的 Gangway prefab 沒有任何碰撞體：走過去會掉下去，請在 prefab 裡補一個地板 collider。");
                }
                else
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Gangway " + i + "（執行期方塊）";
                    Collider col = go.GetComponent<Collider>();
                    if (col != null) Object.Destroy(col);
                    go.transform.SetParent(parent, false);
                    go.transform.localScale = new Vector3(1.1f, 1.25f, 1f);

                    var mr = go.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                        if (shader == null) shader = Shader.Find("Standard");
                        mr.sharedMaterial = new Material(shader) { name = "過道（執行期）", color = new Color(0.16f, 0.16f, 0.18f) };
                    }
                }

                list[i] = go.transform;
            }

            return list;
        }    }
}
