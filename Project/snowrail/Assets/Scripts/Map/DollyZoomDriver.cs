using UnityEngine;

/// <summary>
/// DollyZoomDriver —— 推轨变焦（希区柯克变焦）。
///
/// 它**只做一件事：写相机的 FOV**，绝不碰相机的 transform。
/// 为什么这么切：运镜（相机怎么走）交给 Timeline 里的动画 clip，本组件只管镜头 ——
/// 两边写的是**不同字段** ⇒ 不会出现"脚本每帧都是最后写者、把 K 的动画擦掉"那个坑。
/// （已核实：Assets 下所有 .anim 都没有 FOV / 镜头曲线的关键帧，FOV 目前没人写。）
///
/// 原理：要让主体在画面里**大小不变**，FOV 必须随距离反着变：
///     fov = 2·atan( tan(基准fov/2) × 基准距离 ÷ 当前距离 )
/// 基准 = 「这段运镜**起点**」那一刻的 FOV 与到主体的距离（就是下面 `_baseFov` / `_baseDistance` 两格，手填）
/// ⇒ 相机怎么推都不会把主体看大看小，而**背景却被抻开** —— 这就是希区柯克变焦。
///
/// ★ 两条硬纪律（都是踩出来的，别改回去）：
///   ① **绝不自动取基准**。原来 OnEnable 里会读一次相机现值当基准，结果面板上填好的
///      `_baseFov = 58` 一进 Play 就被冲成相机那一刻的值（实测被冲成 48.8）—— 更糟的是
///      那个"现值"可能正是本组件上一帧自己写进去的，等于自己污染自己。
///      基准只能**手填**；要让程序自动认，只能由导演脚本在「演出触发帧」调 `CacheBaseline()`
///      （那一刻相机确实停在起点姿态，取现值才是对的）。
///   ② **相机比基准距离更远时，一个字节都不碰 FOV**（见 Update 里那条早退）。本组件是给
///      "往里推"用的，相机还在起点之外就不该插手 —— 否则它会去抢开场运镜（CameraMoveDriver）
///      写的 FOV，也会在编辑模式下把停着不动的相机写成别的视角、把场景弄脏。
///
/// 挂哪儿：挂在那台相机上（或者任何一个地方，把 `_camera` 拖进去也行）。
/// 注意：带 [ExecuteAlways] ⇒ 编辑模式下相机移动时 FOV 也会实时跟着变（方便你预览），
///       这会让场景变"脏"。不想让它动就把 `_strength` 设 0 或把组件禁掉。
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class DollyZoomDriver : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("要看住的主体 —— 把那张沙盘薄板拖进来。推镜时它的大小保持不变。")]
    [SerializeField] private Transform _target;

    [Tooltip("用哪个相机。留空 = 先在自己身上找，再退回场景主相机。")]
    [SerializeField] private Camera _camera;

    [Header("变焦")]
    [Tooltip("0 = 不变焦（就是普通推镜）；1 = 经典希区柯克（主体大小完全不变）；大于 1 = 更夸张。")]
    [SerializeField] private float _strength = 1f;

    [Tooltip("基准 FOV：这段运镜【起点】那一刻相机应有的 FOV。本工程填 58（= 开场运镜的终点 FOV）。★ 必须手填，本组件不会自动取现值。")]
    [SerializeField] private float _baseFov = 58f;

    [Tooltip("基准距离：这段运镜【起点】离主体的距离（米）。本工程填 0.875。★ 相机比它更远时本组件完全不碰 FOV，比它更近才接管。")]
    [SerializeField] private float _baseDistance = 0.875f;

    // ★ 这里**故意没有 OnEnable / Awake 自动取基准** —— 理由见类注释「硬纪律 ①」。
    //   要重取基准：Inspector 右键 →「把当前位姿当基准」，
    //   或由导演脚本（MapIntroDirector）在演出触发帧调 CacheBaseline()。

    private void Update()
    {
        // ★ 「0 = 交给你」要落到"一个字节都不写"：强度为 0 就直接早退。
        //    否则下面那句会把 FOV 每帧写成 _baseFov，把别人的 FOV 动画（比如开场运镜的 49.9 → 58）压平。
        if (_strength <= 0.01f)
        {
            return;
        }

        Camera camera = ResolveCamera();
        if (camera == null || _target == null || _baseDistance <= 0.01f)
        {
            return;
        }

        float distance = Vector3.Distance(camera.transform.position, _target.position);
        if (distance <= 0.01f)
        {
            return;
        }

        // ★ 硬纪律 ②：相机还在基准距离之外（开场运镜还没飞完 / 编辑模式下相机停着不动）⇒
        //   一个字节都不碰 FOV。抢 FOV 会跟 CameraMoveDriver 打起来，编辑模式下还会把场景弄脏。
        //   等相机推得比基准更近时再接管 —— 那一刻 keepSizeFov 恰好等于 _baseFov，接得天衣无缝。
        if (distance >= _baseDistance)
        {
            return;
        }

        // 保持主体大小所需的 FOV：距离越近、FOV 越小（视野越窄）。
        float keepSizeFov = 2f * Mathf.Atan(Mathf.Tan(_baseFov * 0.5f * Mathf.Deg2Rad) * _baseDistance / distance) * Mathf.Rad2Deg;

        // _strength = 0 时就是基准 FOV（不变焦）；= 1 时完全保持主体大小。
        camera.fieldOfView = Mathf.Clamp(Mathf.Lerp(_baseFov, keepSizeFov, _strength), 1f, 179f);
    }

    /// <summary>把"现在这一刻"的相机 FOV 与到主体的距离当基准（右键组件 → 这个菜单项）。</summary>
    [ContextMenu("把当前位姿当基准")]
    public void CacheBaseline()
    {
        Camera camera = ResolveCamera();
        if (camera == null || _target == null)
        {
            return;
        }

        _baseFov = camera.fieldOfView;
        _baseDistance = Mathf.Max(0.01f, Vector3.Distance(camera.transform.position, _target.position));
    }

    private Camera ResolveCamera()
    {
        if (_camera != null)
        {
            return _camera;
        }

        _camera = GetComponent<Camera>();
        if (_camera == null)
        {
            _camera = Camera.main;
        }
        return _camera;
    }
}
