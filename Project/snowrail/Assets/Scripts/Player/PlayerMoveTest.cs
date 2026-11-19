using UnityEngine;

namespace Snowrail.Player
{
    /// <summary>
    /// 玩家「前後移動」的原型：W/S（或 ↑/↓）沿**車廂縱向**走。
    ///
    /// 為什麼是「沿車廂」而不是世界 Z：
    /// 玩家是生成點的**子物件**（跟著列車跑），列車會轉彎、上坡，
    /// 所以移動方向要取 `transform.parent.forward`，不是世界的 Z。
    ///
    /// 注意：這是**測試用**的原型，不是正式控制器 ——
    ///   - 沒有動畫、沒有蹲跳、沒有鏡頭跟隨（相機自己在 CameraModeSwitcher 裡跟）；
    ///   - 有 `CharacterController` 就用它移動（吃碰撞），沒有就直接改 `transform.position`；
    ///   - 預設「不能走出車廂範圍」（`clampToSpawnRange`），方便在 3 公尺長的車廂裡測。
    ///
    /// 掛法：**直接掛在玩家 prefab 的根節點上**，不需要任何場景參考。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerMoveTest : MonoBehaviour
    {
        [Header("按鍵")]
        [Tooltip("往前（往車頭方向）。")]
        public KeyCode forwardKey = KeyCode.W;

        [Tooltip("往後（往車尾方向）。")]
        public KeyCode backKey = KeyCode.S;

        [Tooltip("備用往前鍵。")]
        public KeyCode forwardKeyAlt = KeyCode.UpArrow;

        [Tooltip("備用往後鍵。")]
        public KeyCode backKeyAlt = KeyCode.DownArrow;

        [Header("移動")]
        [Tooltip("最高速度（公尺/秒）。車廂只有 3 公尺左右，1~2 比較好控。")]
        public float moveSpeed = 1.2f;

        [Tooltip("加速度（公尺/秒²）。0 = 瞬間到達最高速（硬）；8~15 比較像走路。")]
        public float acceleration = 12f;

        [Tooltip("勾 = 沿「父物件」的前方移動（＝車廂縱向）。不勾 = 沿世界 Z。")]
        public bool moveAlongParentForward = true;

        [Tooltip("有 CharacterController 就用它移動（會吃碰撞）；沒有就直接改 transform。")]
        public bool useCharacterController = true;

        [Header("範圍限制（原型用）")]
        [Tooltip("勾 = 玩家只能在起始點前後 range 公尺內移動（避免走出車廂外）。")]
        public bool clampToSpawnRange = true;

        [Tooltip("前後可走的距離（公尺）。")]
        public float range = 1.4f;

        [Header("除錯")]
        [Tooltip("關掉就完全不接受輸入（之後接 UI／對話時可以用 SetInputEnabled 控制）。")]
        public bool inputEnabled = true;

        /// <summary>目前速度（公尺/秒，有正負）。</summary>
        public float CurrentSpeed { get; private set; }

        Vector3 origin;
        CharacterController controller;

        void Awake()
        {
            origin = transform.position;               // 生成點的位置（生成器是「先 Instantiate 再 SetParent」）
            controller = GetComponent<CharacterController>();
        }

        void OnEnable()
        {
            CurrentSpeed = 0f;
        }

        /// <summary>給 UI／劇情用：暫時沒收或交回輸入權。</summary>
        public void SetInputEnabled(bool value)
        {
            inputEnabled = value;
            if (!value) CurrentSpeed = 0f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            float input = 0f;
            if (inputEnabled)
            {
                if (Input.GetKey(forwardKey) || Input.GetKey(forwardKeyAlt)) input += 1f;
                if (Input.GetKey(backKey) || Input.GetKey(backKeyAlt)) input -= 1f;
            }

            float target = input * moveSpeed;
            CurrentSpeed = acceleration > 0.001f
                ? Mathf.MoveTowards(CurrentSpeed, target, acceleration * dt)
                : target;

            if (Mathf.Abs(CurrentSpeed) < 0.0001f) return;

            Vector3 dir = Direction();
            Vector3 delta = dir * (CurrentSpeed * dt);

            if (clampToSpawnRange) delta = ClampToRange(delta);

            if (delta.sqrMagnitude < 1e-10f) return;

            if (useCharacterController && controller != null && controller.enabled)
                controller.Move(delta);                 // 吃碰撞（車廂有碰撞體時才有效果）
            else
                transform.position += delta;
        }

        /// <summary>移動方向：車廂的縱向（水平化，不要走著走著爬坡）。</summary>
        Vector3 Direction()
        {
            Vector3 dir = (moveAlongParentForward && transform.parent != null)
                ? transform.parent.forward
                : Vector3.forward;

            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            return dir.normalized;
        }

        /// <summary>把這次位移夾在「起始點 ±range」之內。</summary>
        Vector3 ClampToRange(Vector3 delta)
        {
            Vector3 dir = Direction();
            Vector3 next = transform.position + delta;

            float along = Vector3.Dot(next - origin, dir);
            if (along > range) next -= dir * (along - range);
            else if (along < -range) next -= dir * (along + range);

            return next - transform.position;
        }

        void OnDrawGizmosSelected()
        {
            Vector3 from = Application.isPlaying ? origin : transform.position;
            Vector3 dir = Direction();

            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
            Gizmos.DrawLine(from, from + dir * range);
            Gizmos.DrawLine(from, from - dir * range);
        }
    }
}
