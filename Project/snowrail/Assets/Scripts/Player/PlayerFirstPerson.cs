using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Player
{
    /// <summary>
    /// 第一人稱玩家（最初版）：滑鼠轉頭 + WASD 走動。
    ///
    /// 參考來源：`W:\unity\unity project\FYP\Assets\Script` 的 `PlayerController` / `CameraController`
    /// （同作者舊專案）。**只取做法，沒有搬程式**：那份用新版 Input System、Rigidbody、Cinemachine，
    /// 這裡的世界條件不一樣（要站在「會移動的車廂」裡、沒有地板碰撞體、用舊版 Input Manager），
    /// 所以重寫成最小可用版本：
    ///   - 身體（本物件）負責 yaw，頭（anchor）負責 pitch —— 跟舊專案的分法一樣；
    ///   - 用 `Input.GetAxisRaw`（舊 Input Manager），不引入 Input System 套件；
    ///   - 不做重力／蹲下／上下樓梯（車內先沒有地板碰撞體，開了重力會直接穿下去）。
    ///
    /// 掛法：掛在玩家 prefab 的根節點；把眼睛點（prefab 裡叫 `CameraTarget` 的空物件）拖到 `head`。
    /// 相機不需要是子物件 —— `CameraModeSwitcher` 會每幀把相機擺到 `head` 的位置與朝向。
    /// </summary>
    [DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class PlayerFirstPerson : MonoBehaviour
    {
        [Header("轉身 / 視角")]
        [Tooltip("滑鼠靈敏度（度 / 滑鼠像素）。1.5~3 一般。")]
        public float lookSensitivity = 2f;

        [Tooltip("勾 = 上下相反（有人習慣反向）。")]
        public bool invertY = false;

        [Tooltip("抬頭低頭的上限（度）。車廂內 60~80 就夠。")]
        public float pitchLimit = 75f;

        [Tooltip("眼睛所在的空物件（通常在 prefab 裡叫 CameraTarget）。留空 = 自動找子物件同名者。")]
        public Transform head;

        [Tooltip("可動範圍的參考點（通常 = 生成點）。留空就用父物件。由 PlayerSpawner 自動指定。")]
        public Transform clampAnchor;

        [Tooltip("眼睛高度（公尺）。只有在找不到 head 時才會用（自動生一個）。")]
        public float eyeHeight = 0.95f;

        [Header("走動")]
        [Tooltip("走路速度（公尺/秒）。")]
        public float moveSpeed = 1.2f;

        [Tooltip("加速度（公尺/秒²）。0 = 瞬間到底。")]
        public float acceleration = 12f;

        [Tooltip("勾 = 可以左右平移（A/D）。不勾 = 只有前後。")]
        public bool allowStrafe = true;

        [Header("重力與碰撞（車內碰撞體做好之後）")]
        [Tooltip("勾 = 套用重力（會踩在車廂地板上）。不勾 = 純平移（沒有碰撞體時的安全模式）。")]
        public bool useGravity = false;

        [Tooltip("重力加速度（公尺/秒²）。-9.81 是真實值；遊戲常用 -12 ~ -20 比較扎實。")]
        public float gravity = -14f;

        [Tooltip("貼地速度（公尺/秒，負值）。站在地上時往下壓，避免走下坡時一直離地。")]
        public float groundStick = -2f;

        [Tooltip("有 CharacterController 就用它移動（吃碰撞）；沒有就用 raycast 貼地 + 平移。")]
        public bool useCharacterController = true;

        [Tooltip("勾 = 可以跳（空白鍵）。車內空間小，預設關掉。")]
        public bool allowJump = false;

        [Tooltip("起跳速度（公尺/秒）。")]
        public float jumpSpeed = 2.2f;

        [Header("範圍限制（車內原型用）")]
        [Tooltip("勾 = 只能在起始點附近 range 公尺內走動（沒有地板碰撞體時避免走出車廂）。")]
        public bool clampToStart = true;

        [Tooltip("可走動的半徑（公尺）。")]
        public float range = 1.4f;

        [Header("游標")]
        [Tooltip("進 Play 就鎖住游標（像一般 FPS）。")]
        public bool lockCursorOnStart = true;

        // ⛔ 不要加「按住右鍵才轉視角」這類模式（2026-11-21 已移除全專案相關程式）。
        //    本專案的手感就是：進車內吃掉游標、滑鼠直接轉視角；按 releaseCursorKey（ESC）才放開，
        //    放開後點 UI 不會被搶回鎖定（見 Update 的 PointerOverUI 判斷）。

        [Tooltip("按這個鍵放開游標。")]
        public KeyCode releaseCursorKey = KeyCode.Escape;

        [Tooltip("按住 Alt 臨時放開游標，鬆開自動鎖回（和 Esc 的持續放開不同）。")]
        public bool altReleasesCursor = true;

        /// <summary>true = 本次「放開」是 Alt 臨時造成的，鬆開時要搶回來。</summary>
        bool _altCursorRelease;

        [Header("物理（重要）")]
        [Tooltip("prefab 上有 Rigidbody 時，自動把它設成 Kinematic 並關掉重力。\n"
                 + "原因：車內目前沒有地板碰撞體，而且玩家是掛在「會移動的車廂」底下 —— "
                 + "非 Kinematic 的 Rigidbody 會被重力直接拉下去、跟父物件的位移打架（看起來像瞬移到地下）。")]
        public bool makeRigidbodyKinematic = true;

        [Header("除錯")]
        [Tooltip("關掉就不接受任何輸入（之後開 UI／對話時用 SetInputEnabled 控制）。")]
        public bool inputEnabled = true;

        /// <summary>目前水平速度（公尺/秒）。</summary>
        public float CurrentSpeed { get; private set; }

        /// <summary>目前視線方向（世界座標，水平為主）。</summary>
        public Vector3 LookDirection { get { return head != null ? head.forward : transform.forward; } }

        float yaw;
        float pitch;
        Vector3 startLocal;     // ★ 起始位置要用**區域座標**：玩家是車廂的子物件，車會跑
        Vector3 planarVelocity;
        CharacterController controller;
        PlayerPlatformRider platformRider;
        float verticalVelocity;
        /// <summary>玩家层是否要求锁定；真实光标状态看 <see cref="CursorController.IsLocked"/>。</summary>
        bool cursorLocked => CursorController.GameplayLock;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (controller == null)
            {
                CharacterController inChild = GetComponentInChildren<CharacterController>(true);
                if (inChild != null)
                {
                    Debug.LogError("[玩家] CharacterController 掛在子物件「" + inChild.name + "」上，但 PlayerFirstPerson 在「"
                        + name + "」。兩者必須在**同一個物件**（根節點）：\n"
                        + "  → 把 CharacterController 移到根節點，子物件只留模型（可縮放）。\n"
                        + "  子物件有縮放時，CC 的尺寸會被那個縮放乘上去，移動也會跟根節點對不上。");
                }
            }

            // ★ 車內沒有地板碰撞體，玩家又掛在會移動的車廂底下：
            //   Rigidbody 只要不是 Kinematic，重力就會把它拉到地底，位移又跟父物件打架。
            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null && makeRigidbodyKinematic && !body.isKinematic)
            {
                body.useGravity = false;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                Debug.Log("[玩家] prefab 上有 Rigidbody：已設成 Kinematic 並關掉重力"
                    + "（第一人稱原型用 Transform 移動，不需要物理）。");
            }

            // 舊的原型腳本同時讀 W/S 會打架：同一顆物件上有它就自動關掉。
            PlayerMoveTest legacy = GetComponent<PlayerMoveTest>();
            if (legacy != null)
            {
                legacy.enabled = false;
                Debug.LogWarning("[玩家] 偵測到 PlayerMoveTest，已自動關掉（改用第一人稱控制器）。");
            }

            if (head == null)
            {
                Transform found = FindChildByName(transform, "CameraTarget");
                if (found != null) head = found;
            }

            if (head == null)
            {
                var eye = new GameObject("CameraTarget");
                eye.transform.SetParent(transform, false);
                eye.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
                head = eye.transform;
                Debug.Log("[玩家] prefab 沒有 CameraTarget，已自動建立一個（眼睛高度 " + eyeHeight.ToString("0.00") + " 公尺）。");
            }

            yaw = transform.localEulerAngles.y;
            pitch = 0f;
        }

        void Start()
        {
            // ★ 一定要在 Start 記：Awake 的時候生成器還沒把我們 SetParent 到車廂底下
            RebaseStart();

            if (lockCursorOnStart && inputEnabled) SetCursorLocked(true);
        }

        void OnDisable()
        {
            SetCursorLocked(false);
        }

        /// <summary>
        /// 給 UI／劇情／相機系統用：沒收或交回輸入。
        /// 沒收時順便結束移動、放開游標（切到車外視角時看得到滑鼠）。
        /// </summary>
        public void SetInputEnabled(bool value)
        {
            if (inputEnabled == value)
            {
                // 仍然確保游標狀態正確（例如剛切模式）
                if (!value) SetCursorLocked(false);
                return;
            }

            inputEnabled = value;

            if (!value)
            {
                planarVelocity = Vector3.zero;
                CurrentSpeed = 0f;
                SetCursorLocked(false);
            }
            else if (lockCursorOnStart)
            {
                SetCursorLocked(true);
            }
        }

        /// <summary>把玩家擺回起始位置、視線歸零（重生／測試用）。</summary>
        public void ResetToStart()
        {
            transform.position = StartOrigin();
            yaw = 0f;
            pitch = 0f;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
            CurrentSpeed = 0f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // ★ 只有「玩家可以操作」時才處理游標鎖定。
            //   否則在 UI 模式（inputEnabled = false，例如沙盤地圖要點按鈕）底下，
            //   一次點擊就會被這裡重新鎖住游標 → 按鈕永遠點不到。
            if (lockCursorOnStart && inputEnabled)
            {
                // 按住 Alt = 临时放开；松开且没别的东西占着光标 → 锁回去。
                if (altReleasesCursor)
                {
                    bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                    if (altHeld && CursorController.IsLocked)
                    {
                        SetCursorLocked(false);
                        _altCursorRelease = true;
                    }
                    else if (!altHeld && _altCursorRelease)
                    {
                        _altCursorRelease = false;
                        // ★ 松手就收回去：这里**不看鼠标是否停在 UI 上**。
                        //   否则光标停在按钮上松 Alt，就永远收不回来了。
                        if (CanRecaptureCursor(requirePointerFree: false)) SetCursorLocked(true);
                    }
                }

                if (Input.GetKeyDown(releaseCursorKey))
                {
                    _altCursorRelease = false;          // Esc = 持续放开，别被 Alt 的松手抢回
                    if (cursorLocked) SetCursorLocked(false);
                }
                else if (!cursorLocked && Input.GetMouseButtonDown(0) && CanRecaptureCursor(requirePointerFree: true))
                {
                    SetCursorLocked(true);
                }
            }

            bool canLook = inputEnabled && (!lockCursorOnStart || CursorController.IsLocked);
            if (canLook) Look(dt);

            if (!platformRider) platformRider = GetComponent<PlayerPlatformRider>();
            if (platformRider && platformRider.isActiveAndEnabled) platformRider.CarryBeforeWalking();
            Move(dt);
        }


        /// <summary>
        /// 能不能把光标抢回锁定：得有人要它（没窗口/牌桌占着）、鼠标不在 UI 上、窗口在前台。
        /// 任何一个不满足都不抢，免得把正在操作的 UI 锁死。
        /// </summary>
        /// <param name="requirePointerFree">
        /// 点击重锁要 true（点在 UI 上不抢，否則車廂按鈕點不到）；
        /// Alt 松手要 false（松手就该收回光标，跟指针停在哪无关）。
        /// </param>
        static bool CanRecaptureCursor(bool requirePointerFree)
        {
            if (Snowrail.UI.InteractWindowHost.IsOpen) return false;
            if (Snowrail.UI.EventTableWindowView.IsAnyOpen) return false;
            if (!Application.isFocused) return false;
            return !requirePointerFree || !PointerOverUI();
        }

        /// <summary>滑鼠是否停在 UI 上（是的話不要用點擊去鎖游標，否則車廂裡的按鈕點不到）。</summary>
        static bool PointerOverUI()
        {
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        void Look(float dt)
        {
            float mx = Input.GetAxisRaw("Mouse X") * lookSensitivity;
            float my = Input.GetAxisRaw("Mouse Y") * lookSensitivity * (invertY ? 1f : -1f);

            yaw += mx;
            pitch = Mathf.Clamp(pitch + my, -pitchLimit, pitchLimit);

            // 身體負責左右轉，頭負責上下 —— 這樣走動方向不會被抬頭影響
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move(float dt)
        {
            float h = 0f;
            float v = 0f;

            if (inputEnabled)
            {
                v = Input.GetAxisRaw("Vertical");       // W/S（或 ↑/↓）
                if (allowStrafe) h = Input.GetAxisRaw("Horizontal");  // A/D
            }

            Vector3 wish = transform.forward * v + (allowStrafe ? transform.right * h : Vector3.zero);
            wish.y = 0f;
            if (wish.sqrMagnitude > 1f) wish.Normalize();   // 斜走不要比較快

            Vector3 targetVelocity = wish * moveSpeed;
            planarVelocity = acceleration > 0.001f
                ? Vector3.MoveTowards(planarVelocity, targetVelocity, acceleration * dt)
                : targetVelocity;

            CurrentSpeed = planarVelocity.magnitude;

            bool hasController = useCharacterController && controller != null && controller.enabled;

            // ── 垂直 ──────────────────────────────────────────
            if (useGravity)
            {
                if (hasController)
                {
                    if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = groundStick;
                    if (allowJump && controller.isGrounded && inputEnabled && Input.GetKeyDown(KeyCode.Space))
                        verticalVelocity = jumpSpeed;
                }
                else if (allowJump && inputEnabled && Input.GetKeyDown(KeyCode.Space) && IsGroundedByRay())
                {
                    verticalVelocity = jumpSpeed;
                }

                verticalVelocity += gravity * dt;
            }
            else
            {
                verticalVelocity = 0f;
            }

            Vector3 delta = planarVelocity * dt;
            delta.y = verticalVelocity * dt;

            if (clampToStart) delta = ClampHorizontal(delta);

            if (hasController)
            {
                // CharacterController 會自己處理碰撞；被车厢带着走（父物件移动）也吃得下
                controller.Move(delta);

                if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = 0f;
            }
            else
            {
                if (useGravity && verticalVelocity <= 0f) delta = SnapToGround(delta);
                transform.position += delta;
            }
        }

        /// <summary>只夾水平位移，Y 原封不動（不然重力會被吃掉）。</summary>
        Vector3 ClampHorizontal(Vector3 delta)
        {
            Vector3 origin = StartOrigin();

            Vector3 next = transform.position + delta;
            Vector3 flat = next - origin;
            flat.y = 0f;

            if (flat.magnitude > range)
            {
                Vector3 limited = origin + flat.normalized * range;
                delta.x = limited.x - transform.position.x;
                delta.z = limited.z - transform.position.z;
            }

            return delta;
        }

        bool IsGroundedByRay()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.05f, Vector3.down, 0.25f,
                ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>沒有 CharacterController 時的簡易貼地：往下打一條射線，撞到就貼上去。</summary>
        Vector3 SnapToGround(Vector3 delta)
        {
            RaycastHit hit;
            float probe = 0.05f + Mathf.Abs(delta.y) + 0.1f;
            if (Physics.Raycast(transform.position + Vector3.up * 0.05f, Vector3.down, out hit, probe,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                delta.y = hit.point.y - transform.position.y;
                verticalVelocity = 0f;
            }
            return delta;
        }

        /// <summary>平台轉彎時由 PlayerPlatformRider 呼叫：把身體的 yaw 一起轉（滑鼠視角仍然可動）。</summary>
        public void AddYawDelta(float degrees)
        {
            if (Mathf.Abs(degrees) < 1e-4f) return;
            yaw += degrees;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// 重新記「起始位置」：用 clampAnchor（沒有就用父物件）的區域座標。
        /// 生成器把玩家掛好、或改了 clampAnchor 之後會呼叫。
        /// </summary>
        public void RebaseStart()
        {
            Transform anchor = RefTransform();
            startLocal = anchor != null ? anchor.InverseTransformPoint(transform.position) : transform.position;
        }

        Transform RefTransform()
        {
            return clampAnchor != null ? clampAnchor : transform.parent;
        }

        Vector3 StartOrigin()
        {
            Transform anchor = RefTransform();
            return anchor != null ? anchor.TransformPoint(startLocal) : startLocal;
        }

        void SetCursorLocked(bool value)
        {
            CursorController.SetGameplayLock(value);
        }

        static Transform FindChildByName(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != root && string.Equals(all[i].name, name, System.StringComparison.OrdinalIgnoreCase))
                    return all[i];
            return null;
        }
    }
}
