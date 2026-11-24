using UnityEngine;
using Snowrail.Train;

namespace Snowrail.CameraSystem
{
    /// <summary>
    /// 一台相機、兩個「鏡頭」之間**硬切**：
    ///   Exterior  —— 車外，跟著列車跑（位置由列車的某節車推算）
    ///   Character —— 人物，跟著玩家（第三人稱、後方、會避牆）
    ///
    /// 為什麼是一台相機而不是兩台 SetActive 切換：
    ///   一台就沒有「兩個 AudioListener 同時在場」的問題，也不會忘記關掉其中一台而白渲染兩次。
    ///   切換只是一個 enum 加一次 SetPositionAndRotation —— 硬切，沒有過渡緩動。
    ///
    /// 列車是菜單 ⑤ 生成的 `[列车]`：這裡刻意**不持有它的參考**，找不到就用名字找，
    /// 所以每次重新生成列車都不用重新接線。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraModeSwitcher : MonoBehaviour
    {
        public enum Mode { Exterior, Character }

        [Header("相機")]
        [Tooltip("留空 = 自動用 Camera.main（場景相機要掛 MainCamera tag）。")]
        public Camera targetCamera;

        [Header("車外鏡頭（跟著列車）")]
        [Tooltip("留空 = 自動找場景裡的 [列车]；列車是菜單 ⑤ 生成的，重建後會自己重新找到。")]
        public Transform trainRoot;

        [Tooltip("留空 = 從 [列车] 底下找 TrainConvoy，用來取「聚焦車廂」。")]
        public TrainConvoy convoy;

        [Tooltip("以第幾節車為焦點（0 = Car_0）。★ 注意：車外鏡頭只認 Car_N，不認 [列车] 根 ——"
                 + "[列车] 的位置是錯的（根物件不在軌面上），拿它對齊會整台相機歪掉。")]
        public int focusCar = 2;

        [Tooltip("相機在列車後方的距離（公尺）。")]
        public float exteriorDistance = 18f;

        [Tooltip("相機離軌面的高度（公尺）。")]
        public float exteriorHeight = 18f;

        [Tooltip("左右偏移（公尺）。正 = 車頭方向的右側。")]
        public float exteriorSide = -12f;

        [Tooltip("勾 = 跟著列車朝向前後（追車）；不勾 = 固定世界方向（側面看列車跑）。")]
        public bool exteriorFollowHeading = false;

        [Tooltip("看向的高度（相對焦點車廂位置）。")]
        public float exteriorLookHeight = 1.5f;

        [Header("人物鏡頭（車廂內）")]
        [Tooltip("玩家的根節點。玩家生成後拖進來；留空 = 自動用列車裡那個「生成點」空物件。")]
        public Transform characterTarget;

        [Tooltip("第一人稱的眼睛點（玩家 prefab 裡的 CameraTarget）。有值就直接把相機擺在它身上，"
                 + "不再算第三人稱的距離與平滑。")]
        public Transform firstPersonAnchor;

        [Tooltip("有眼睛點時優先第一人稱。關掉 = 即使有眼睛點也用第三人稱。")]
        public bool preferFirstPerson = true;

        [Tooltip("列車裡「之後生成玩家」的空物件名字（大小寫／空白／底線不拘）。"
                 + "characterTarget 是空的時候會自動找它，作為車內鏡頭的落點。")]
        public string spawnPointName = "spawn player point";

        [Tooltip("相機相對落點的距離（公尺）。正 = 在落點後方；負 = 在落點前方（往回看）。")]
        public float characterDistance = -1f;

        [Tooltip("看向的高度（公尺）。0 = 直接看落點本身。")]
        public float characterLookHeight = 0f;

        [Tooltip("跟隨平滑時間（秒）。0 = 完全硬跟（會抖）。")]
        public float characterSmooth = 0.06f;

        [Tooltip("避牆球半徑（公尺）。車內碰撞體做好之後才有效果。")]
        public float collisionRadius = 0.22f;

        [Tooltip("避牆要打哪些 layer。")]
        public LayerMask collisionMask = ~0;

        [Header("切換時套用的相機設定")]
        [Tooltip("人物鏡頭的近裁面（公尺）。車廂內要小一點，不然貼牆會穿。")]
        public float characterNearClip = 0.03f;

        [Tooltip("車外鏡頭的近裁面（公尺）。")]
        public float exteriorNearClip = 0.3f;

        [Header("輸入（測試用）")]
        [Tooltip("勾 = 按快捷鍵切換，方便 Play 裡直接試。")]
        public bool allowHotkey = true;

        /// <summary>
        /// 由外部（例如沙盤橋接）接管時設成 true：
        /// 這時 **熱鍵與設定資產都不准改 allowHotkey / toggleKey**，避免「按 Tab 又切回舊的車外鏡頭」。
        /// 為什麼需要：`ResolveConfig()` 會把 `CameraRigConfig.allowHotkey/toggleKey` 套回來，
        /// 而互動腳本每次 `EnsureInScene()` 都會呼叫它 —— 等於把熱鍵偷偷打開。
        /// </summary>
        public bool externalControl;

        [Tooltip("切換快捷鍵。")]
        public KeyCode toggleKey = KeyCode.Tab;

        public Mode CurrentMode { get; private set; }

        /// <summary>切換完成後觸發（UI／音效可以掛這裡）。</summary>
        public event System.Action<Mode> modeChanged;

        Vector3 smoothVelocity;
        Transform spawnPoint;      // 「生成玩家的點」的快取；列車重建後（假 null）會自己重找
        bool warnedNoCamera;
        bool warnedNoTrain;
        bool warnedNoTarget;
        bool warnedLostTarget;
        bool loggedConvoy;

        void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            ResolveConfig();          // 有設定資產就套用（執行期建立的物件也會走到這裡）
            CurrentMode = Mode.Exterior;
        }

        void Start()
        {
            ApplyCameraSettings();
            SnapToMode();
        }

        void Update()
        {
            if (!externalControl && allowHotkey && Input.GetKeyDown(toggleKey)) Toggle();
        }

        /// <summary>
        /// 外部接管相機的錨點（Timeline 運鏡用）。
        /// 非 null 時，LateUpdate 直接把相機貼到它身上，**跳過** Exterior／Character 的計算。
        /// 沒人設定＝null＝行為與以前完全一樣。
        /// </summary>
        public Transform overrideAnchor;

        /// <summary>現在是否有外部在接管相機。</summary>
        public bool HasOverride { get { return overrideAnchor != null; } }

        /// <summary>開始接管（Timeline 演出時呼叫）。</summary>
        public void BeginOverride(Transform anchor)
        {
            overrideAnchor = anchor;
            if (overrideAnchor != null && targetCamera != null)
                targetCamera.transform.SetPositionAndRotation(overrideAnchor.position, overrideAnchor.rotation);
        }

        /// <summary>結束接管，相機回到正常模式（演出結束／中斷時一定要呼叫）。</summary>
        public void EndOverride()
        {
            overrideAnchor = null;
        }

        void LateUpdate()
        {
            if (targetCamera == null)
            {
                if (!warnedNoCamera)
                {
                    warnedNoCamera = true;
                    Debug.LogError("[相机] 找不到相機：場景裡要有一台掛 MainCamera tag 的 Camera，或把 targetCamera 填上。");
                }
                return;
            }

            // ★ 外部接管（Timeline 運鏡）：直接貼上去，不要被 Exterior／Character 覆蓋
            if (overrideAnchor != null)
            {
                targetCamera.transform.SetPositionAndRotation(overrideAnchor.position, overrideAnchor.rotation);
                return;
            }

            if (CurrentMode == Mode.Exterior) UpdateExterior();
            else UpdateCharacter();
        }

        /// <summary>切換模式。硬切：這一幀就把相機擺到新位置，沒有過渡。</summary>
        public void Switch(Mode mode)
        {
            CurrentMode = mode;
            ApplyCameraSettings();
            SnapToMode();

            // 切到車外時順便把「正在跟哪一節車」講出來 —— 鏡頭不動時一眼就知道是不是找不到車
            if (mode == Mode.Exterior)
            {
                Transform car = FocusCar();
                Debug.Log("[相机] 切到車外：focusCar=" + focusCar
                    + "，焦點=" + (car != null ? car.name : "（找不到！列車或 TrainConvoy 不在場景裡）")
                    + "，距離=" + exteriorDistance + " 高度=" + exteriorHeight);
            }

            System.Action<Mode> h = modeChanged;
            if (h != null) h(mode);
        }

        public void Toggle()
        {
            Switch(CurrentMode == Mode.Exterior ? Mode.Character : Mode.Exterior);
        }

        /// <summary>
        /// 找場景裡的切換系統；沒有就建一顆`[相机系统]`（自動接 Camera.main）。
        /// 「開始遊戲」流程在場景載入後可以直接呼叫它 —— 這樣就不必把這個物件烘在場景裡。
        /// </summary>
        public static CameraModeSwitcher EnsureInScene()
        {
            CameraModeSwitcher found = Object.FindObjectOfType<CameraModeSwitcher>();
            if (found != null)
            {
                found.ResolveConfig();
                return found;
            }

            var go = new GameObject("[相机系统]");
            var switcher = go.AddComponent<CameraModeSwitcher>();
            switcher.targetCamera = Camera.main;
            switcher.ResolveConfig();
            Debug.Log("[相机] 場景裡沒有切換系統，已自動建立 [相机系统]。");
            return switcher;
        }

        /// <summary>設定資產放在 `Resources/` 底下的名字（不含副檔名）。</summary>
        public const string DefaultConfigResource = "CameraRigConfig";

        [Header("設定資產")]
        [Tooltip("相機設定資產。留空 = 執行期自動從 Resources/CameraRigConfig 載入。"
                 + "（相機系統是執行期建立的，所以「先調好」的設定必須放在資產裡才帶得過去。）")]
        public CameraRigConfig config;

        /// <summary>有設定資產就把它的值套到這個元件上（Inspector 的欄位會被覆蓋）。</summary>
        public bool applyConfigOnAwake = true;

        CameraRigConfig loadedConfig;

        /// <summary>取得設定資產（欄位優先，其次 Resources）。</summary>
        public CameraRigConfig ResolveConfig()
        {
            if (config != null) { loadedConfig = config; }
            else if (loadedConfig == null) loadedConfig = Resources.Load<CameraRigConfig>(DefaultConfigResource);

            if (loadedConfig == null)
            {
                Debug.LogWarning("[相机] 找不到 Resources/" + DefaultConfigResource
                    + ".asset（相機設定資產）：改用程式預設值與 Inspector 上的值。");
                return null;
            }

            if (applyConfigOnAwake) ApplyConfig(loadedConfig);
            return loadedConfig;
        }

        /// <summary>把設定資產的值套進這個元件。</summary>
        public void ApplyConfig(CameraRigConfig cfg)
        {
            if (cfg == null) return;

            focusCar = cfg.focusCar;
            exteriorDistance = cfg.exteriorDistance;
            exteriorHeight = cfg.exteriorHeight;
            exteriorSide = cfg.exteriorSide;
            exteriorFollowHeading = cfg.exteriorFollowHeading;
            exteriorLookHeight = cfg.exteriorLookHeight;

            preferFirstPerson = cfg.preferFirstPerson;
            characterDistance = cfg.characterDistance;
            characterLookHeight = cfg.characterLookHeight;
            characterSmooth = cfg.characterSmooth;
            collisionRadius = cfg.collisionRadius;
            collisionMask = cfg.collisionMask;

            characterNearClip = cfg.characterNearClip;
            exteriorNearClip = cfg.exteriorNearClip;

            if (!externalControl)
            {
                allowHotkey = cfg.allowHotkey;
                toggleKey = cfg.toggleKey;
            }

            Debug.Log("[相机] 已套用設定資產：車外 focusCar=" + focusCar
                + " 距離=" + exteriorDistance + " 高度=" + exteriorHeight + " 側偏=" + exteriorSide
                + " 追車=" + exteriorFollowHeading + "；人物 距離=" + characterDistance);
        }

        /// <summary>
        /// 換「人物」鏡頭的跟隨目標。玩家生成後由 <see cref="Snowrail.Player.PlayerSpawner"/> 呼叫；
        /// 也可以由你自己的流程直接指定。
        /// </summary>
        public void SetCharacterTarget(Transform target)
        {
            characterTarget = target;
            warnedNoTarget = false;
        }

        /// <summary>
        /// 指定第一人稱的眼睛點（通常是玩家 prefab 裡的 CameraTarget）。傳 null = 回到第三人稱。
        /// 玩家生成後由 <see cref="Snowrail.Player.PlayerSpawner"/> 自動呼叫。
        /// </summary>
        public void SetFirstPersonAnchor(Transform anchor)
        {
            firstPersonAnchor = anchor;
        }

        // ─────────────────────────────────────────────────────────────

        void ApplyCameraSettings()
        {
            if (targetCamera == null) return;
            targetCamera.nearClipPlane = CurrentMode == Mode.Character ? characterNearClip : exteriorNearClip;
        }

        void SnapToMode()
        {
            smoothVelocity = Vector3.zero;
            if (targetCamera == null) return;

            Vector3 pos;
            Quaternion rot;
            if (CurrentMode == Mode.Exterior) PoseExterior(out pos, out rot);
            else PoseCharacter(false, out pos, out rot);

            targetCamera.transform.SetPositionAndRotation(pos, rot);
        }

        void UpdateExterior()
        {
            Vector3 pos;
            Quaternion rot;
            PoseExterior(out pos, out rot);
            targetCamera.transform.SetPositionAndRotation(pos, rot);
        }

        void UpdateCharacter()
        {
            // 玩家／眼睛點被銷毀（例如重跑菜單 ⑤ 重建了 [列车]，玩家是它的子物件）→
            // 不要讓鏡頭凍在原地，退回車外跟著列車跑，並講一次。
            if (characterTarget == null && firstPersonAnchor == null)
            {
                if (!warnedLostTarget)
                {
                    warnedLostTarget = true;
                    Debug.LogWarning("[相机] 人物鏡頭的目標不見了（玩家被銷毀？重跑菜單 ⑤ 會連玩家一起重建）。"
                        + "已退回車外模式；按 F5 或重新生成玩家即可再切回人物。");
                }
                Switch(Mode.Exterior);
                return;
            }

            Vector3 pos;
            Quaternion rot;
            PoseCharacter(true, out pos, out rot);
            targetCamera.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>車外：以「聚焦車廂」為中心，往後方／上方拉。</summary>
        void PoseExterior(out Vector3 pos, out Quaternion rot)
        {
            Transform car = FocusCar();
            if (car == null)
            {
                if (!warnedNoTrain)
                {
                    warnedNoTrain = true;
                    Debug.LogWarning("[相机] 找不到列車（場景裡沒有 [列车]，也找不到 TrainConvoy）：車外鏡頭先停在原地。先點一次菜单 ⑤。");
                }
                pos = targetCamera.transform.position;
                rot = targetCamera.transform.rotation;
                return;
            }

            Vector3 center = car.position;
            Vector3 fwd = exteriorFollowHeading ? car.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, fwd);   // 車頭方向的右側

            pos = center - fwd * exteriorDistance + Vector3.up * exteriorHeight + right * exteriorSide;

            Vector3 lookAt = center + Vector3.up * exteriorLookHeight;
            Vector3 dir = lookAt - pos;
            if (dir.sqrMagnitude < 1e-6f)
            {
                rot = targetCamera.transform.rotation;
                return;
            }
            rot = Quaternion.LookRotation(dir, Vector3.up);
        }

        /// <summary>人物：第三人稱，後方＋避牆；沒有角色就先給一個「車廂室內」的替代視角。</summary>
        void PoseCharacter(bool smooth, out Vector3 pos, out Quaternion rot)
        {
            Vector3 look;

            // ── 第一人稱：相機直接吃眼睛點的位姿（不做距離、不做平滑）──
            if (preferFirstPerson && firstPersonAnchor != null)
            {
                pos = firstPersonAnchor.position;
                rot = firstPersonAnchor.rotation;
                smoothVelocity = Vector3.zero;
                return;
            }

            if (characterTarget != null)
            {
                look = characterTarget.position + Vector3.up * characterLookHeight;

                Vector3 back = characterTarget.rotation * Vector3.back;
                if (back.sqrMagnitude < 1e-6f) back = Vector3.back;

                Vector3 desired = look + back * characterDistance;
                desired = ResolveCollision(look, desired);

                if (smooth && characterSmooth > 0.001f)
                    desired = Vector3.SmoothDamp(targetCamera.transform.position, desired, ref smoothVelocity, characterSmooth);

                pos = desired;
            }
            else
            {
                Transform spawn = ResolveSpawnPoint();
                if (spawn != null)
                {
                    // 用列車裡那個「之後生成玩家的點」：以它為落點，相機退到它後方、看著它的前方。
                    look = spawn.position + Vector3.up * characterLookHeight;
                    Vector3 fwd = spawn.forward;
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    pos = look - fwd * characterDistance;
                    smoothVelocity = Vector3.zero;
                }
                else
                {
                    if (!warnedNoTarget)
                    {
                        warnedNoTarget = true;
                        Debug.Log("[相机] 找不到 characterTarget，也找不到 spawn point（\"" + spawnPointName
                            + "\"）：人物鏡頭先用聚焦車廂的室內點。");
                    }

                    Transform car = FocusCar();
                    if (car == null)
                    {
                        pos = targetCamera.transform.position;
                        rot = targetCamera.transform.rotation;
                        return;
                    }

                    // 站在車內偏車尾，往車頭方向看
                    pos = car.position + Vector3.up * characterLookHeight - car.forward * 1.0f;
                    look = car.position + Vector3.up * characterLookHeight + car.forward * 2.0f;
                    smoothVelocity = Vector3.zero;
                }
            }

            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 1e-6f)
            {
                rot = targetCamera.transform.rotation;
                return;
            }
            rot = Quaternion.LookRotation(dir, Vector3.up);
        }

        /// <summary>從角色（頭）往相機打一條球射線，撞到東西就把相機拉近。</summary>
        Vector3 ResolveCollision(Vector3 from, Vector3 desired)
        {
            Vector3 delta = desired - from;
            float dist = delta.magnitude;
            if (dist < 0.01f) return desired;

            Vector3 dir = delta / dist;
            RaycastHit hit;
            if (Physics.SphereCast(from, Mathf.Max(0.01f, collisionRadius), dir, out hit, dist,
                    collisionMask, QueryTriggerInteraction.Ignore))
            {
                float d = Mathf.Max(0.15f, hit.distance - 0.02f);
                return from + dir * d;
            }
            return desired;
        }

        // ─────────────────────────────────────────────────────────────

        /// <summary>[列车] 是菜單 ⑤ 生成的：不持有參考，找不到就用名字找，重建列車後會自動接上。</summary>
        Transform ResolveTrain()
        {
            if (trainRoot != null) return trainRoot;

            GameObject go = GameObject.Find("[列车]");
            if (go != null) { trainRoot = go.transform; return trainRoot; }

            // 名字對不上：用 TrainConvoy 的根節點當列車根
            TrainConvoy any = Object.FindObjectOfType<TrainConvoy>();
            if (any != null)
            {
                Transform root = any.transform;
                while (root.parent != null) root = root.parent;
                trainRoot = root;
                Debug.Log("[相机] 場景裡找不到「[列车]」：改用 TrainConvoy 所在的根節點「" + root.name + "」當列車根。");
            }

            return trainRoot;
        }

        TrainConvoy ResolveConvoy()
        {
            if (convoy != null) return convoy;

            Transform t = ResolveTrain();
            if (t != null) convoy = t.GetComponentInChildren<TrainConvoy>(true);

            // ★ 名字找不到 [列车] 時（改名、被包一層、或還沒生成）就用場景裡的 TrainConvoy 兜底。
            //   車外鏡頭只需要 cars，不需要那個根節點。
            if (convoy == null)
            {
                convoy = Object.FindObjectOfType<TrainConvoy>();
            }

            if (convoy != null && !loggedConvoy)
            {
                loggedConvoy = true;
                Transform root = convoy.transform;
                while (root.parent != null) root = root.parent;
                Debug.Log("[相机] 車外鏡頭焦點來源：TrainConvoy 在「" + convoy.name + "」（場景根 = "
                    + root.name + "），cars=" + (convoy.cars != null ? convoy.cars.Length : 0));
            }

            return convoy;
        }

        /// <summary>
        /// 聚焦車廂：只認 TrainConvoy 的 cars（Car_N）。
        /// ★ 刻意**不**退回 [列车] 根 —— 那個根的位置是錯的（不在軌面上），
        ///   拿它算車外鏡頭會整台歪掉。找不到就回 null，讓上層警告並停在原地。
        /// </summary>
        Transform FocusCar()
        {
            TrainConvoy c = ResolveConvoy();
            if (c == null || c.cars == null || c.cars.Length == 0) return null;

            int i = Mathf.Clamp(focusCar, 0, c.cars.Length - 1);
            if (c.cars[i] != null) return c.cars[i];

            for (int k = 0; k < c.cars.Length; k++)
                if (c.cars[k] != null) return c.cars[k];

            return null;
        }

        /// <summary>列車裡那個「之後生成玩家的點」。名字比對忽略大小寫、空白、底線。</summary>
        Transform ResolveSpawnPoint()
        {
            if (spawnPoint != null) return spawnPoint;

            Transform t = ResolveTrain();
            if (t == null) return null;

            string want = Normalize(spawnPointName);
            if (want.Length == 0) return null;

            Transform[] all = t.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (Normalize(all[i].name) == want)
                {
                    spawnPoint = all[i];
                    Debug.Log("[相机] 車內落點 = 「" + all[i].name + "」（在 " + t.name + " 底下）");
                    return spawnPoint;
                }
            }
            return null;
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
    }

#if UNITY_EDITOR
    /// <summary>一鍵把切換系統放進場景（避免手動接線接錯）。</summary>
    public static class CameraModeSwitcherMenu
    {
        [UnityEditor.MenuItem("Snowrail/相机/① 建立相机切换系统", false, 90)]
        public static void CreateInScene()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                UnityEditor.EditorUtility.DisplayDialog("相机", "场景里没有 Camera.main。\n请先给主相机挂上 MainCamera tag。", "好");
                return;
            }

            CameraModeSwitcher existing = UnityEngine.Object.FindObjectOfType<CameraModeSwitcher>();
            if (existing != null)
            {
                UnityEditor.Selection.activeObject = existing.gameObject;
                UnityEditor.EditorGUIUtility.PingObject(existing.gameObject);
                Debug.Log("[相机] 场景里已经有切换系统：" + existing.name + "（没有重复建立）");
                return;
            }

            var go = new GameObject("[相机系统]");
            var switcher = go.AddComponent<CameraModeSwitcher>();
            switcher.targetCamera = cam;

            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "建立相机切换系统");
            UnityEditor.Selection.activeObject = go;

            Debug.Log("[相机] 已建立 [相机系统]。进 Play 后按 Tab 切换：车外（跟着列车）／人物（车厢内）。\n"
                + "  玩家生成后，把角色的根节点拖到 characterTarget。");
        }

        /// <summary>選取（沒有就建立）相機設定資產 —— 相機系統是執行期建立的，設定要放這裡才帶得過去。</summary>
        [UnityEditor.MenuItem("Snowrail/相机/③ 選取相機設定資產（CameraRigConfig）", false, 92)]
        public static void SelectConfig()
        {
            const string path = "Assets/Resources/" + CameraModeSwitcher.DefaultConfigResource + ".asset";
            CameraRigConfig cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CameraRigConfig>(path);
            if (cfg == null)
            {
                string dir = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);

                cfg = ScriptableObject.CreateInstance<CameraRigConfig>();
                UnityEditor.AssetDatabase.CreateAsset(cfg, path);
                UnityEditor.AssetDatabase.SaveAssets();
                Debug.Log("[相机] 找不到設定資產，已建立 " + path);
            }

            UnityEditor.Selection.activeObject = cfg;
            UnityEditor.EditorGUIUtility.PingObject(cfg);
            Debug.Log("[相机] 相機設定填在 " + path + "。執行期會自動載入並套用。");
        }

        /// <summary>
        /// 把「目前場景裡那個 CameraModeSwitcher 的全部欄位值」印成一行，方便貼給別人（或貼給 AI）
        /// 直接把預設值改成你調好的數字。不需要存檔場景（存 1.9 GB 的沙盤很痛）。
        /// </summary>
        [UnityEditor.MenuItem("Snowrail/相机/② 印出目前場景的相機切換設定", false, 91)]
        public static void DumpSettings()
        {
            CameraModeSwitcher s = UnityEngine.Object.FindObjectOfType<CameraModeSwitcher>(true);
            if (s == null)
            {
                UnityEditor.EditorUtility.DisplayDialog("相机", "这个场景里找不到 CameraModeSwitcher。\n先点 ① 建立，或确认你现在开的是那个场景。", "好");
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.Append("[相机] 目前設定\n");
            sb.Append("--- COPY BELOW ---\n");
            sb.Append("focusCar=").Append(s.focusCar).Append('\n');
            sb.Append("exteriorDistance=").Append(R(s.exteriorDistance)).Append('\n');
            sb.Append("exteriorHeight=").Append(R(s.exteriorHeight)).Append('\n');
            sb.Append("exteriorSide=").Append(R(s.exteriorSide)).Append('\n');
            sb.Append("exteriorFollowHeading=").Append(s.exteriorFollowHeading ? 1 : 0).Append('\n');
            sb.Append("exteriorLookHeight=").Append(R(s.exteriorLookHeight)).Append('\n');
            sb.Append("spawnPointName=").Append(s.spawnPointName).Append('\n');
            sb.Append("characterDistance=").Append(R(s.characterDistance)).Append('\n');
            sb.Append("characterLookHeight=").Append(R(s.characterLookHeight)).Append('\n');
            sb.Append("characterSmooth=").Append(R(s.characterSmooth)).Append('\n');
            sb.Append("collisionRadius=").Append(R(s.collisionRadius)).Append('\n');
            sb.Append("collisionMask=").Append(s.collisionMask.value).Append('\n');
            sb.Append("characterNearClip=").Append(R(s.characterNearClip)).Append('\n');
            sb.Append("exteriorNearClip=").Append(R(s.exteriorNearClip)).Append('\n');
            sb.Append("allowHotkey=").Append(s.allowHotkey ? 1 : 0).Append('\n');
            sb.Append("toggleKey=").Append(s.toggleKey).Append('\n');
            sb.Append("characterTarget=").Append(s.characterTarget != null ? s.characterTarget.name : "null").Append('\n');
            sb.Append("trainRoot=").Append(s.trainRoot != null ? s.trainRoot.name : "null").Append('\n');
            sb.Append("--- COPY ABOVE ---");

            Debug.Log(sb.ToString());
        }

        static string R(float v)
        {
            return v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
#endif
}
