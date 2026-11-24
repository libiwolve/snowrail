// =============================================================================
//  CameraMoveDriver.cs —— ★【开场运镜】从"开始界面视角"飞到"游戏画面视角"
//  归属：Scripts/Intro/
//
//  用户 2026-09-23：「我们从开始界面到我们沙盘那个地方的一个运镜……
//                   我等会把我的 main camera 放到我们开始游戏后的那个视角，
//                   你拟合一条运镜曲线让摄像机从我们现在的位置到新位置」
//
//  ---------------------------------------------------------------------------
//  ★★ 它挂在哪、写什么（和摇晃的分工，别搞错）
//
//      CabinShake            ← CabinShakeDriver 每帧写它的 local（抖动）
//         └─ Main Camera     ← **本组件**每帧写它的 local（运镜）
//
//    各写一层，互不覆盖。⚠️ **本组件绝不能写 `transform.position`（世界坐标）**：
//    写世界 = 反算 local = 把父物体的位移扣掉 ⇒ **摇晃会当场消失**。
//    （详见 CabinShakeDriver 顶部那条更正。）
//
//  ★ 起点/终点都是**相对 CabinShake 的 local pose**（因为是同一层关系，读数最稳）。
//    要换构图：把相机摆好 → Inspector 里点组件右上角 ⋮ →
//      「把当前姿态抓成终点」/「把当前姿态抓成起点」 —— **不用找人重新生成代码**。
//
//  ★ 编辑器里可以直接拖：`进度 0→1` 那个滑块，**拖一遍就知道曲线好不好、会不会撞墙**。
//    （运镜这种东西静态看 pose 是判断不了的。）
//
//  ★ 摇晃怎么收（2026-10-13 改口径）：运镜期间每帧把 `CabinShakeDriver.Weight` 从 1 压到
//    `_shakeFloor`（默认 0.35）⇒ **落定后还留着一点轻微的晃**。
//    旧口径是压到 0（"游戏画面不晃"）；但沙盘薄板现在只是**预览 / 入口**、不再是玩沙盘的地方，
//    不需要一个稳如三脚架的俯视视角 ⇒ 悬停在沙盘上方时有点摇晃反而更对
//    （用户 2026-10-13 原话：「我们的沙盘薄板已经不是我们的沙盒游玩位置了，所以就没必要禁止了」）。
//    想要旧行为就把 `_shakeFloor` 填 0。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/开场运镜 (CameraMoveDriver)")]
    public class CameraMoveDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  起点（开场视角）—— 2026-09-23 用户摆好前读的快照
        // ---------------------------------------------------------------------
        [Header("起点（开场：站在车厢门口斜看车头）")]
        [SerializeField] private Vector3 _startLocalPosition = new Vector3(0f, 0f, 0f);
        [SerializeField] private Vector3 _startLocalEuler = new Vector3(17.505f, -26.995f, 0f);
        [SerializeField] private float _startFov = 49.9f;

        // ---------------------------------------------------------------------
        //  终点（游戏画面视角）—— 用户 2026-09-23 摆好后读的
        // ---------------------------------------------------------------------
        [Header("终点（游戏画面：俯视沙盘）")]
        [SerializeField] private Vector3 _endLocalPosition = new Vector3(-1.08f, -0.11f, 2.96f);
        [SerializeField] private Vector3 _endLocalEuler = new Vector3(75f, -90f, 0f);
        [SerializeField] private float _endFov = 58f;

        // ---------------------------------------------------------------------
        //  曲线
        // ---------------------------------------------------------------------
        [Header("曲线")]
        [Tooltip("走完全程用多少秒。")]
        [SerializeField] private float _durationSeconds = 3f;

        [Tooltip("**起点**手柄的长度比例（= 两端距离 × 这个值）。0 = 直接朝终点走（拐弯生硬）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _handleScale = CameraMoveProfile.DefaultHandleScale;

        [Tooltip("**终点**手柄的长度比例。\n" +
                 "⚠️ 终点的朝向是**接近垂直向下**（俯角 75°），所以这个手柄一旦给长，\n" +
                 "相机在最后 1/3 段会**先向下潜再抬起来落定**：\n" +
                 "   0.35 ⇒ 最低点降到 1.08m（比终点低 0.5m，明显是「俯冲再落座」）\n" +
                 "   0.15 ⇒ 最低点 1.35m（温和很多）← **默认**\n" +
                 "   0    ⇒ 一路直线（最低 1.60m）\n" +
                 "喜欢那个俯冲感就往 0.35 调；嫌它晃就再往下。**用进度滑块拖一遍最直观。**")]
        [Range(0f, 1f)]
        [SerializeField] private float _handleScaleEnd = 0.15f;

        [Tooltip("缓动强度：1 = 匀速；3 = 标准 easeInOutCubic（起步慢、中间快、结尾稳）。")]
        [Range(1f, 6f)]
        [SerializeField] private float _easePower = CameraMoveProfile.DefaultEasePower;

        // ---------------------------------------------------------------------
        //  开关
        // ---------------------------------------------------------------------
        [Header("开关")]
        [SerializeField] private bool _playOnStart = true;
        [Tooltip("连 FOV 一起插值（用户 2026-09-23 把终点 FOV 改成了 58，起点 49.9 ⇒ 视野会变宽）。")]
        [SerializeField] private bool _driveFov = true;
        [Tooltip("运镜期间把「车厢摇晃」的强度从 1 压到下面那格 `_shakeFloor`。\n关掉 = 全程满幅晃（那就没有「落定」这个过程了）。")]
        [SerializeField] private bool _fadeOutShake = true;

        [Tooltip("落定后**残留**的摇晃强度（0~1）：\n" +
                 "  0    = 落到沙盘上方后完全静止（旧口径）\n" +
                 "  0.35 = 还轻轻晃着（★ 默认，2026-10-13 定的新口径）\n" +
                 "  1    = 跟运镜刚开始时一样晃\n" +
                 "★ 第③段俯冲的摇晃曲线会**照这个值取起点**（见 MapIntroDiveBuilder 的第二个菜单），\n" +
                 "  所以改完这格要重新点一次「生成进沙盘摇晃（强度曲线）」。")]
        [Range(0f, 1f)]
        [SerializeField] private float _shakeFloor = 0.35f;

        // ---------------------------------------------------------------------
        //  进度（★ 编辑器里拖这个滑块看运镜）
        // ---------------------------------------------------------------------
        [Header("预览（编辑器里直接拖它看运镜）")]
        [Range(0f, 1f)]
        [SerializeField] private float _progress;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private Camera _camera;
        private CabinShakeDriver _shake;
        private bool _playing;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public float Progress
        {
            get => _progress;
            set { _progress = Mathf.Clamp01(value); ApplyAt(_progress); }
        }

        public float DurationSeconds { get => _durationSeconds; set => _durationSeconds = Mathf.Max(0.01f, value); }
        public float HandleScale { get => _handleScale; set => _handleScale = Mathf.Clamp01(value); }
        public float HandleScaleEnd { get => _handleScaleEnd; set => _handleScaleEnd = Mathf.Clamp01(value); }
        public float EasePower { get => _easePower; set => _easePower = Mathf.Clamp(value, 1f, 6f); }
        public bool IsPlaying => _playing;

        /// <summary>「一进 Play 就自己飞」的当前值（`CameraMoveTrigger` 读它来决定要不要提醒你取消勾选）。</summary>
        public bool PlayOnStart => _playOnStart;

        /// <summary>
        /// ★ 2026-10-11 新增：**飞到终点**时抛一次（每次 `Play()` 最多一次）。
        /// 为什么要有它：本组件只管"怎么飞"，不认识"飞完该干什么"（那是各个场景的事）。
        /// 场景侧订阅它就够了 —— 例：`IntroCabinSceneView` 收到后只做场景自己的收尾，不加载 HUD。
        /// ★ 回调发生在 `ApplyAt(1)` **之后** ⇒ 订阅者读到的已经是终点姿态，不是"还差一帧"。
        /// </summary>
        public event System.Action Finished;

        /// <summary>一行摘要（面板/日志用）。</summary>
        public string OneLine()
        {
            var d = _endLocalPosition - _startLocalPosition;
            float dist = Mathf.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
            return $"进度 {_progress:0.###} / 时长 {_durationSeconds:0.#}s / 手柄 {_handleScale:0.##} / " +
                   $"缓动 {_easePower:0.#} / 两端相距 {dist:0.##}m / " +
                   $"FOV {(_driveFov ? $"{_startFov:0.#}→{_endFov:0.#}" : "不动")} / " +
                   $"摇晃 {(_fadeOutShake ? $"1→{_shakeFloor:0.##}" : "全程满幅")}";
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _shake = FindObjectOfType<CabinShakeDriver>();
            ApplyAt(_progress);
        }

        private void OnValidate()
        {
            _durationSeconds = Mathf.Max(0.01f, _durationSeconds);
            _camera = GetComponent<Camera>();
            if (_shake == null) _shake = FindObjectOfType<CabinShakeDriver>();
            ApplyAt(_progress);          // ★ 拖滑块立刻看到效果
        }

        private void Start()
        {
            // ★ 2026-09-23 补的：**这里原来漏了** —— `_playOnStart` 声明了却从没被调用，
            //   所以用户点 Play 时"什么都不发生"（他报的第一个问题就是这个）。
            if (_playOnStart) Play();
        }

        /// <summary>
        /// ★ 用 `Update`（不用 LateUpdate）：本组件写的是**相机自己的 local**，
        ///   而摇晃写的是**父物体的 local** —— 两者不同层，没有先后之争。
        /// </summary>
        private void Update()
        {
            if (!_playing) return;

            float dt = _durationSeconds <= 0.01f ? 1f : Time.deltaTime / _durationSeconds;
            _progress = Mathf.Clamp01(_progress + dt);

            // ★ 2026-10-11：原来是 `if (_progress >= 1f) _playing = false;`，
            //   现在多记一个"这一帧刚好走完"，好把事件抛在 ApplyAt 后面。
            bool justFinished = false;
            if (_progress >= 1f) { _playing = false; justFinished = true; }

            ApplyAt(_progress);

            // ★ 先摆好终点姿态，再喊人（订阅者收到时画面已经是落定的样子）
            if (justFinished) Finished?.Invoke();
        }

        // ---------------------------------------------------------------------
        //  控制
        // ---------------------------------------------------------------------

        /// <summary>从头播一次（会把进度归零）。</summary>
        public void Play() { _playing = true; _progress = 0f; ApplyAt(0f); }

        public void Stop() => _playing = false;

        /// <summary>立刻跳到某一进度（面板滑块 / 断点用）。</summary>
        public void ApplyAt(float t)
        {
            float u = CameraMoveProfile.Ease(t, _easePower);

            Quaternion q0 = Quaternion.Euler(_startLocalEuler);
            Quaternion q3 = Quaternion.Euler(_endLocalEuler);

            Vector3 a = _startLocalPosition;
            Vector3 b = _endLocalPosition;

            // 手柄 = 顺着两端各自的朝向往外推 ⇒ "顺出顺入"（两端比例分开给，末端能单独压平）
            Vector3 da = b - a;
            float hStart = CameraMoveProfile.HandleLength(da.x, da.y, da.z, _handleScale);
            float hEnd = CameraMoveProfile.HandleLength(da.x, da.y, da.z, _handleScaleEnd);
            Vector3 c1 = a + (q0 * Vector3.forward) * hStart;
            Vector3 c2 = b + (q3 * Vector3.forward) * hEnd;

            // ⚠️ 写 **local**（相对 CabinShake）—— 写世界坐标会把父物体的抖动扣掉
            transform.localPosition = new Vector3(
                CameraMoveProfile.Bezier(a.x, c1.x, c2.x, b.x, u),
                CameraMoveProfile.Bezier(a.y, c1.y, c2.y, b.y, u),
                CameraMoveProfile.Bezier(a.z, c1.z, c2.z, b.z, u));

            // 朝向：最短弧插值（不做贝塞尔 —— 四元数插值再叠缓动就够，且不会出现"歪着飞"）
            transform.localRotation = Quaternion.Slerp(q0, q3, u);

            if (_driveFov && _camera != null)
                _camera.fieldOfView = Mathf.Lerp(_startFov, _endFov, u);

            if (_fadeOutShake && _shake != null)
                _shake.Weight = Mathf.Lerp(1f, _shakeFloor, u);
        }

        // ---------------------------------------------------------------------
        //  Inspector 右键菜单：抓姿态（改构图不用找人改代码）
        // ---------------------------------------------------------------------

        [ContextMenu("把当前姿态抓成【起点】")]
        public void CaptureStartFromCamera()
        {
            _startLocalPosition = transform.localPosition;
            _startLocalEuler = transform.localEulerAngles;
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera != null) _startFov = _camera.fieldOfView;
            Debug.Log($"[运镜] 起点已抓：localPos {_startLocalPosition} / euler {_startLocalEuler} / FOV {_startFov:0.#}");
        }

        [ContextMenu("把当前姿态抓成【终点】")]
        public void CaptureEndFromCamera()
        {
            _endLocalPosition = transform.localPosition;
            _endLocalEuler = transform.localEulerAngles;
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera != null) _endFov = _camera.fieldOfView;
            Debug.Log($"[运镜] 终点已抓：localPos {_endLocalPosition} / euler {_endLocalEuler} / FOV {_endFov:0.#}");
        }

        [ContextMenu("立刻跳到【起点】")]
        public void SnapToStart() => Progress = 0f;

        [ContextMenu("立刻跳到【终点】")]
        public void SnapToEnd() => Progress = 1f;

        // ---------------------------------------------------------------------
        //  ★ 给编辑器用的世界坐标接口（场景里画轨迹 + 拖手柄）
        //    —— 数学留在这里，编辑器脚本只负责"画"和"转发"，保持薄薄一层。
        // ---------------------------------------------------------------------
        public Vector3 StartWorld => ToWorld(_startLocalPosition);
        public Vector3 EndWorld => ToWorld(_endLocalPosition);
        public Vector3 StartForwardWorld => ToWorldDir(Quaternion.Euler(_startLocalEuler) * Vector3.forward);
        public Vector3 EndForwardWorld => ToWorldDir(Quaternion.Euler(_endLocalEuler) * Vector3.forward);
        public float TravelDistance => Vector3.Distance(_startLocalPosition, _endLocalPosition);
        public Vector3 StartControlWorld => ToWorld(ControlPoint(true));
        public Vector3 EndControlWorld => ToWorld(ControlPoint(false));

        /// <summary>把整条轨迹采样成世界坐标点（编辑器画线用）。`dst.Length` 至少 2。</summary>
        public void SampleWorldPath(Vector3[] dst)
        {
            if (dst == null || dst.Length < 2) return;
            Vector3 c1 = ControlPoint(true);
            Vector3 c2 = ControlPoint(false);

            for (int i = 0; i < dst.Length; i++)
            {
                float t = (float)i / (dst.Length - 1);
                float u = CameraMoveProfile.Ease(t, _easePower);
                dst[i] = ToWorld(new Vector3(
                    CameraMoveProfile.Bezier(_startLocalPosition.x, c1.x, c2.x, _endLocalPosition.x, u),
                    CameraMoveProfile.Bezier(_startLocalPosition.y, c1.y, c2.y, _endLocalPosition.y, u),
                    CameraMoveProfile.Bezier(_startLocalPosition.z, c1.z, c2.z, _endLocalPosition.z, u)));
            }
        }

        /// <summary>★ 把起点手柄拖到某个世界点 ⇒ 反推手柄比例（只取沿该端朝向的分量，夹到 0~1）。</summary>
        public void DragStartHandleTo(Vector3 world)
        {
            HandleScale = ScaleFrom(StartWorld, StartForwardWorld, world);
            ApplyAt(_progress);
        }

        /// <summary>★ 把终点手柄拖到某个世界点 ⇒ 反推手柄比例。</summary>
        public void DragEndHandleTo(Vector3 world)
        {
            HandleScaleEnd = ScaleFrom(EndWorld, EndForwardWorld, world);
            ApplyAt(_progress);
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        private Vector3 ControlPoint(bool start)
        {
            Vector3 da = _endLocalPosition - _startLocalPosition;
            if (start)
            {
                float h = CameraMoveProfile.HandleLength(da.x, da.y, da.z, _handleScale);
                return _startLocalPosition + (Quaternion.Euler(_startLocalEuler) * Vector3.forward) * h;
            }
            float he = CameraMoveProfile.HandleLength(da.x, da.y, da.z, _handleScaleEnd);
            return _endLocalPosition + (Quaternion.Euler(_endLocalEuler) * Vector3.forward) * he;
        }

        /// <summary>local → 世界（父物体 = 摇晃 rig，**缩放恒为 1** ⇒ 只做"旋转 + 平移"，不用 TransformPoint）。</summary>
        private Vector3 ToWorld(Vector3 local)
        {
            var p = transform.parent;
            if (p == null) return local;
            return p.position + p.rotation * local;
        }

        private Vector3 ToWorldDir(Vector3 localDir)
        {
            var p = transform.parent;
            if (p == null) return localDir;
            return p.rotation * localDir;
        }

        /// <summary>把"拖到的点"投到该端朝向上，换成 0~1 的手柄比例。</summary>
        private float ScaleFrom(Vector3 originWorld, Vector3 dirWorld, Vector3 draggedWorld)
        {
            float dist = TravelDistance;
            if (dist < 1e-4f) return 0f;
            Vector3 d = dirWorld.sqrMagnitude > 1e-6f ? dirWorld.normalized : Vector3.forward;
            float along = Vector3.Dot(draggedWorld - originWorld, d);
            return Mathf.Clamp01(along / dist);
        }
    }
}
