// =============================================================================
//  ExpeditionMapCameraRig.cs —— 探险地图的「文明 VI 式」相机：45° 俯视 + 地图内平移
//  归属：Scripts/Exploration/（探险场景自己的表现层）
//
//  挂在哪：场景里的 `MapViewCamera` 上（`Tools/Snowrail/探险/Build Expedition Diorama` 会自动挂）。
//
//  ★ 它只做一件事：**在地图上平移注视点**，并把注视点夹在地图范围内（可留一点余量）。
//    - 俯角、正交、视野大小都由 Builder / Inspector 决定，本组件不去改它们；
//    - 位置永远由「注视点 + 45° 偏移」算出来，所以不管怎么平移，俯角都恒为 45°。
//
//  ★ 操作（对齐文明 VI 的手感）：
//    W/A/S/D 或方向键     平移
//    按住鼠标中键 / 右键拖动  平移（抓地拖动：地图跟着鼠标走）
//    边缘滚动（可选，默认关）  鼠标贴边时平移
//
//  ★ 为什么用中键/右键而不是左键：左键要点地图节点（`OnMouseDown`），
//    用左键拖动会和「点节点」抢输入。
// =============================================================================
using UnityEngine;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/探险/地图平移相机 (ExpeditionMapCameraRig)")]
    public sealed class ExpeditionMapCameraRig : MonoBehaviour
    {
        [Header("地图范围（世界 XZ；Builder 会按板子尺寸填）")]
        [Tooltip("地图中心（世界坐标 XZ）。")]
        [SerializeField] private Vector2 _mapCenter = new Vector2(0f, -1.6f);

        [Tooltip("地图尺寸（宽、长）。")]
        [SerializeField] private Vector2 _mapSize = new Vector2(25.46f, 16.26f);

        [Tooltip("允许注视点越过纸边的余量（世界单位）。0 = 严格贴边；4 左右可以自由平移看边缘。")]
        [SerializeField] private float _edgeMargin = 4f;

        [Header("相机姿态")]
        [Tooltip("初始俯角（度）；缩放后由近景/远景俯角插值。")]
        [SerializeField] private float _pitch = 45f;

        [Header("相机（对齐沙盘 RegionAtlasView）")]
        [Tooltip("与沙盘一致的透视相机，使用 FOV 22。")]
        [SerializeField] private bool _perspective = true;
        [SerializeField] private float _fieldOfView = 22f;
        [Tooltip("近景/远景俯角，按缩放插值（沙盘 42→76）")]
        [SerializeField] private float _nearPitch = 42f;
        [SerializeField] private float _farPitch = 76f;
        [Tooltip("正交模式的相机距离下限。")]
        [SerializeField] private float _minDistance = 30f;

        [Tooltip("相机沿视线后退的距离；透视模式下决定缩放。")]
        [SerializeField] private float _distance = 31.1f;

        [Header("缩放（滚轮）")]
        [Tooltip("最小等效视野半高（越小越近）。")]
        [SerializeField] private float _minZoom = 3.2f;   // 再近地形烘焙就跟不上了
        [Tooltip("最大等效视野半高（默认 5.3 = 一屏看全）。")]
        [SerializeField] private float _maxZoom = 7.9f;
        [Tooltip("一格滚轮的缩放比例。")]
        [SerializeField] private float _zoomStep = 0.12f;

        [Header("操作")]
        [Tooltip("键盘平移的目标速度（世界单位/秒）。注意这是**上限**，实际速度由下面的加速度决定。")]
        [SerializeField] private float _keyPanSpeed = 6f;

        [Tooltip("拖动平移灵敏度（1 = 地图 1:1 跟手）。")]
        [SerializeField] private float _dragSensitivity = 1f;

        [Tooltip("按住哪个键拖动平移。")]
        [SerializeField] private int _dragButton = 2;   // 0=左 1=右 2=中

        [Tooltip("鼠标贴边是否自动平移（文明 VI 有这个，但容易误触，默认关）。")]
        [SerializeField] private bool _edgeScroll;

        [Tooltip("贴边平移速度（世界单位/秒）。")]
        [SerializeField] private float _edgeScrollSpeed = 5f;

        [Tooltip("贴边判定宽度（像素）。")]
        [SerializeField] private float _edgeScrollPixels = 12f;

        [Header("平滑（加速度）")]
        [Tooltip("按住方向键时的加速度（世界单位/秒²）。越大越快达到目标速度；0 = 瞬间全速（老行为）。")]
        [SerializeField] private float _acceleration = 26f;

        [Tooltip("松开按键后的减速度（世界单位/秒²）。越小滑得越远、越飘。")]
        [SerializeField] private float _deceleration = 34f;

        [Tooltip("速度上限（世界单位/秒）。防止按住方向键越滑越快。")]
        [SerializeField] private float _maxSpeed = 10f;

        [Tooltip("拖动**松手**后保留多少拖动速度继续滑行（0 = 立刻停，1 = 完全不衰减）。中键甩一下地图会很顺。")]
        [SerializeField, Range(0f, 1f)] private float _dragReleaseInertia = 0.6f;

        [Header("可操作范围（不想让玩家在开场动画里拖地图时关掉）")]
        [SerializeField] private bool _inputEnabled = true;

        private Camera _cam;
        private Vector3 _target;          // 地面上的注视点（y 恒为 0）
        private Vector3 _velocity;        // 当前平移速度（世界单位/秒，XZ 平面）
        private Vector3 _dragOriginWorld;
        private Vector3 _lastDragVelocity; // 拖动时的瞬时速度，松手后拿它做惯性
        private bool _dragging;

        /// <summary>关掉输入时顺手把速度清零，免得重新打开时镜头"接着滑"一下。</summary>
        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                _inputEnabled = value;
                if (!value) { _velocity = Vector3.zero; _dragging = false; }
            }
        }

        /// <summary>当前平移速度（世界单位/秒，仅 XZ）—— 调试用。</summary>
        public Vector3 PanVelocity => _velocity;
        public float CurrentPitch => _pitch;

        // ---------------------------------------------------------------------
        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
        }

        private void Start()
        {
            if (_cam == null) { enabled = false; return; }
            if (_perspective)
            {
                _cam.orthographic = false;
                _cam.fieldOfView = _fieldOfView;
            }
            else
            {
                // 沙盘相机是正交；场景相机可能被别的窗口存成透视，这里强制回正交。
                _cam.orthographic = true;
                _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize, _minZoom, _maxZoom);
            }
            _target = transform.position - Offset();
            _velocity = Vector3.zero;          // 开局不留惯性
            // 开局先夹一次，保证不会一进来就在地图外面
            ClampTarget();
            ApplyPosition();
        }

        private void LateUpdate()
        {
            if (_cam == null) return;

            if (_inputEnabled) HandleInput();

            // 注视点被改过才重算位置（避免每帧写 transform 触发无谓的重新计算）
            ClampTarget();
            ApplyPosition();
        }

        // ---------------------------------------------------------------------
        /// <summary>
        /// 平移分两条路：
        ///   · **拖动** = 1:1 直接跟手（拖的时候不掺加速度，否则手感发胶）；
        ///     松手时把拖动速度乘 `_dragReleaseInertia` 留成惯性，再走减速度滑停。
        ///   · **键盘 / 贴边** = 目标速度 → 按 `_acceleration` / `_deceleration` 逼近 → 积分。
        /// 两条路共用同一个 `_velocity`，所以不管怎么操作，边界夹取都能统一清零。
        /// </summary>
        private void HandleInput()
        {
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);

            // ---------- ⓪ 滚轮缩放：默认 5.3 一屏看全，滚近看细节，滚远回到全景 ----------
            float scroll = Input.mouseScrollDelta.y;
            if (_cam != null && Mathf.Abs(scroll) > 0.01f)
            {
                if (_perspective)
                {
                    // 透视：滚轮改距离；把正交时代的 zoom 范围换算成等效距离区间
                    float halfTan = Mathf.Max(0.05f, Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad));
                    float dMin = _minZoom / halfTan;
                    float dMax = _maxZoom / halfTan;
                    float next = Mathf.Clamp(_distance * (1f - scroll * _zoomStep), dMin, dMax);
                    if (!Mathf.Approximately(next, _distance))
                    {
                        _distance = next;
                        ClampTarget();
                        ApplyPosition();
                    }
                }
                else
                {
                    float size = _cam.orthographicSize;
                    float next = Mathf.Clamp(size * Mathf.Exp(-scroll * 0.18f), _minZoom, _maxZoom);
                    if (!Mathf.Approximately(next, size))
                    {
                        _cam.orthographicSize = next;
                        ClampTarget();
                        ApplyPosition();
                    }
                }
            }

            // ---------- ① 键盘：屏幕上的"上" = 世界 +Z（相机朝 +Z 俯视） ----------
            float h = 0f, v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;

            Vector3 desired = Vector3.zero;
            if (h != 0f || v != 0f)
                desired += new Vector3(h, 0f, v).normalized * _keyPanSpeed;

            // ---------- ② 边缘滚动（默认关）：和键盘一样走加速度 ----------
            if (_edgeScroll)
            {
                Vector3 m = Input.mousePosition;
                float ex = 0f, ez = 0f;
                if (m.x <= _edgeScrollPixels) ex -= 1f;
                if (m.x >= Screen.width - _edgeScrollPixels) ex += 1f;
                if (m.y <= _edgeScrollPixels) ez -= 1f;
                if (m.y >= Screen.height - _edgeScrollPixels) ez += 1f;
                if (ex != 0f || ez != 0f)
                    desired += new Vector3(ex, 0f, ez).normalized * _edgeScrollSpeed;
            }

            if (desired.sqrMagnitude > _maxSpeed * _maxSpeed)
                desired = desired.normalized * _maxSpeed;

            // ---------- ③ 拖动：直接跟手 ----------
            if (Input.GetMouseButtonDown(_dragButton))
            {
                _dragging = true;
                _velocity = Vector3.zero;            // 一抓住就停掉滑行，避免"抓不住"
                _dragOriginWorld = ScreenToGround(Input.mousePosition);
            }

            if (_dragging && Input.GetMouseButton(_dragButton))
            {
                Vector3 now = ScreenToGround(Input.mousePosition);
                Vector3 delta = (_dragOriginWorld - now) * _dragSensitivity;
                delta.y = 0f;

                // 抓地：地图跟手。同时记下瞬时速度，松手时拿它做惯性。
                _target += delta;
                _lastDragVelocity = delta / dt;
                _dragOriginWorld = ScreenToGround(Input.mousePosition);
                _velocity = Vector3.zero;            // 拖动期间不用旧速度
                return;                              // 拖动帧不再叠加键盘速度，避免双重位移
            }

            if (_dragging && !Input.GetMouseButton(_dragButton))
            {
                // 松手：留一点惯性再滑停
                _dragging = false;
                _velocity = Vector3.ClampMagnitude(_lastDragVelocity * _dragReleaseInertia, _maxSpeed);
                _lastDragVelocity = Vector3.zero;
            }

            // ---------- ④ 速度积分（带加速度） ----------
            bool accelerating = desired.sqrMagnitude > 1e-4f;
            float rate = accelerating ? _acceleration : _deceleration;
            _velocity = Vector3.MoveTowards(_velocity, desired, rate * dt);
            _velocity = Vector3.ClampMagnitude(_velocity, _maxSpeed);

            _target += _velocity * dt;
        }

        /// <summary>屏幕点 → 地面平面（y=0）上的世界点。用于把鼠标位移换成地图位移。</summary>
        private Vector3 ScreenToGround(Vector3 screenPos)
        {
            var ray = _cam.ScreenPointToRay(screenPos);
            // 地面平面 y = 0
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return _target;
            float t = -ray.origin.y / ray.direction.y;
            return ray.origin + ray.direction * t;
        }

        /// <summary>
        /// 把注视点夹在「地图范围 − 视野半径 + 余量」内。
        /// 视野半径要从正交尺寸反推：屏幕水平方向直接对应世界 X（半径 = size·aspect），
        /// 屏幕竖直方向投影到地面会被 1/sin(pitch) 拉长（半径 = size/sin(pitch)）。
        /// 地图比视野还小的话就居中，避免来回抖。
        /// </summary>
        private void ClampTarget()
        {
            float size = _perspective
                ? _distance * Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad)
                : _cam.orthographicSize;
            float aspect = _cam.aspect;
            float t = Mathf.InverseLerp(_minZoom, _maxZoom, size);
            float pitch = Mathf.Lerp(_nearPitch, _farPitch, t);
            float sin = Mathf.Max(0.05f, Mathf.Sin(pitch * Mathf.Deg2Rad));

            float halfVisX = size * aspect;
            float halfVisZ = size / sin;

            float minX = _mapCenter.x - _mapSize.x * 0.5f;
            float maxX = _mapCenter.x + _mapSize.x * 0.5f;
            float minZ = _mapCenter.y - _mapSize.y * 0.5f;
            float maxZ = _mapCenter.y + _mapSize.y * 0.5f;

            float beforeX = _target.x;
            float beforeZ = _target.z;

            _target.x = ClampAxis(_target.x, minX, maxX, halfVisX, _edgeMargin);
            _target.z = ClampAxis(_target.z, minZ, maxZ, halfVisZ, _edgeMargin);
            _target.y = 0f;

            // ★ 撞到边界就把该轴的速度清零：否则带着惯性顶在墙上，
            //   松开按键后还会"贴着边蹭"一小段，手感很怪。
            if (Mathf.Abs(_target.x - beforeX) > 1e-5f) _velocity.x = 0f;
            if (Mathf.Abs(_target.z - beforeZ) > 1e-5f) _velocity.z = 0f;
        }

        private static float ClampAxis(float value, float min, float max, float halfView, float margin)
        {
            // 视野比地图大：居中，否则会在地图内外来回弹
            if (halfView * 2f >= (max - min) + margin * 2f)
                return (min + max) * 0.5f;

            float lo = min + halfView - margin;
            float hi = max - halfView + margin;
            if (lo > hi) return (min + max) * 0.5f;
            return Mathf.Clamp(value, lo, hi);
        }

        /// <summary>按当前俯角和距离计算相机相对注视点的偏移。</summary>
        private Vector3 Offset()
        {
            float pitch = _pitch * Mathf.Deg2Rad;
            return new Vector3(0f, _distance * Mathf.Sin(pitch), -_distance * Mathf.Cos(pitch));
        }

        private void ApplyPosition()
        {
            float distance;
            float size;
            if (_perspective)
            {
                float halfTan = Mathf.Max(0.05f, Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad));
                _distance = Mathf.Clamp(_distance, _minZoom / halfTan, _maxZoom / halfTan);
                distance = _distance;
                size = distance * halfTan;
            }
            else
            {
                size = _cam.orthographicSize;
                distance = Mathf.Max(_minDistance, size * 3f);
                _distance = distance;
            }

            float t = Mathf.InverseLerp(_minZoom, _maxZoom, size);
            float pitch = Mathf.Lerp(_nearPitch, _farPitch, t);
            _pitch = pitch;

            var rotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.SetPositionAndRotation(_target - rotation * Vector3.forward * distance, rotation);
        }

        // ---------------------------------------------------------------------
        /// <summary>
        /// 运行时把镜头对准地图上的某个点（生成器进场时对准起点）。
        /// 和 Configure 的区别：只改注视点，不动地图范围。
        /// </summary>
        public void FocusOn(Vector2 worldXZ)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            _target = new Vector3(worldXZ.x, 0f, worldXZ.y);
            _velocity = Vector3.zero;
            if (_cam == null) return;
            ClampTarget();
            ApplyPosition();
        }

        /// <summary>
        /// 给 Builder 用：一次性配好地图范围与初始注视点。
        /// ★ 编辑器里（非 Play）Awake 不会跑，`_cam` 可能是空的 —— 这里要自己兜住，
        ///   否则 Builder 调它会在 `ClampTarget` 里 NRE。
        /// </summary>
        public void Configure(Vector2 mapCenter, Vector2 mapSize, Vector2 startTarget)
        {
            _mapCenter = mapCenter;
            _mapSize = mapSize;
            _target = new Vector3(startTarget.x, 0f, startTarget.y);
            _velocity = Vector3.zero;

            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam == null) return;      // 拿不到相机就只存数据，等 Start 再摆位

            ClampTarget();
            ApplyPosition();
        }
    }
}
