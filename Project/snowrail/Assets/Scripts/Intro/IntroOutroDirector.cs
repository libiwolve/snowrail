// =============================================================================
//  IntroOutroDirector.cs —— ★【转场·下车探险】走到门口 → 掀帘 → 推门 → 被雪糊脸 → 切场景
//  归属：Scripts/Intro/
//
//  挂在哪：空物体「[转场]」上（那里已经有一个 PlayableDirector 了 —— 就拖它进来，别新建）
//
//  用户 2026-10-07 原话（这段要演的东西）：
//    「到时候转场是我们的摄像机先模拟走路到门口，然后掀开门帘，然后按下把手，
//      然后往前推门顺势向右拉，然后被雪糊脸」
//
//  ---------------------------------------------------------------------------
//  ★ 一整段转场 = 四件事，各归各的管事人（一个数据只留一个写者）
//
//      ① 相机 / 帘子 / 门   → Timeline（DoorIntro.playable）上三条轨
//      ② 门外的雪 + 雾      → **本组件运行时现造**（不用你在场景里手摆粒子，也不用建预制体）
//      ③ 全屏白闪           → **本组件用 OnGUI 画**（不用建 Canvas；它同时是"切场景的遮罩"）
//      ④ 切下一个场景       → SceneManager.LoadSceneAsync
//
//  ★★ 铁律一：同一个 transform 只能有一个写者
//     Timeline 从第 0 帧起就在写相机的 local transform，所以 Play() 的第一件事就是把
//     `CameraMoveDriver` **整个关掉**（它也在写相机的 local）。两个都写 = 每帧互相盖 = 抖。
//
//  ★★ 铁律二：白闪必须**在 Timeline 结束之前**就盖满
//     PlayableDirector 的 Wrap Mode = None ⇒ 播到片尾它一停，相机/门/帘子会当场跳回转场前的样子。
//     这段时间唯一的遮罩就是白闪。这条由 OutroTransitionPlan.Validate() 守着（每次 Play 都会跑一遍）。
//
//  ★★ 铁律三：白闪结束的那一刻**不要**去"淡出"
//     场景是 Single 模式加载的 ⇒ 本物体（连同这块白）会随着旧场景一起被销毁，白屏自动消失、
//     新场景直接开幕。这是**故意的**：白 → 新场景的硬切最干净，也最不容易出错。
//     （如果想让新场景从白淡入，在新场景里挂一个本组件、勾上 `_fadeFromWhiteOnStart` 即可。）
//
//  ★ 相机 FOV：转场期间本组件每帧在 LateUpdate 里**锁住** FOV。
//    因为 Timeline 的 Animation Track 只写了 localPosition/localRotation，没写 FOV ——
//    它接管 Animator 时可能把没写到的属性按场景里的默认值重置（场景里是 49.9，而运镜终点是 58，
//    一重置就会"啪"地拉一下视角）。本组件在 LateUpdate 里最后写一次 ⇒ 谁也盖不过它。
// =============================================================================
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/转场·下车探险 (IntroOutroDirector)")]
    public class IntroOutroDirector : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  接线
        // ---------------------------------------------------------------------
        [Header("接线")]
        [Tooltip("「[转场]」上那个 PlayableDirector（就是挂 DoorIntro.playable 的那个）。")]
        [SerializeField] private PlayableDirector _timeline;

        [Tooltip("转场期间要**关掉**的运镜驱动（它和 Timeline 都在写相机的 local transform，只能留一个写者）。留空 = 自动找。")]
        [SerializeField] private CameraMoveDriver _cameraMove;

        [Tooltip("转场期间把它的 Weight 压到 0（车在晃的时候，人分不出是「走」还是「晃」）。留空 = 自动找。")]
        [SerializeField] private CabinShakeDriver _cabinShake;

        [Tooltip("主相机（用来锁 FOV）。留空 = Camera.main。")]
        [SerializeField] private Camera _camera;

        [Tooltip("门外雪片的材质：拖 Assets/Materials/Intro/Snow_Particle.mat")]
        [SerializeField] private Material _snowMaterial;

        [Tooltip("雾片材质：拖 Assets/Materials/Intro/Steam.mat")]
        [SerializeField] private Material _mistMaterial;

        // ---------------------------------------------------------------------
        //  时间表（秒；0 = Timeline 开始播）—— 默认值来自 OutroTransitionPlan，改这里只影响这一个物体
        // ---------------------------------------------------------------------
        [Header("时间表（秒；0 = Timeline 开始播）")]
        [Tooltip("门外暴风雪从这一刻开始灌进来（默认 4.20 = 门已经开了个缝）。")]
        [SerializeField] private float _blizzardAt = OutroTransitionPlan.BlizzardAt;

        [Tooltip("白闪开始（默认 5.20）。")]
        [SerializeField] private float _flashStart = OutroTransitionPlan.FlashStart;

        [Tooltip("白闪从 0 到 1 用多久（默认 0.75s）。")]
        [SerializeField] private float _flashSeconds = OutroTransitionPlan.FlashSeconds;

        [Tooltip("白闪盖满后多停一拍再切场景（默认 0.35s）。")]
        [SerializeField] private float _holdWhiteSeconds = OutroTransitionPlan.HoldWhiteSeconds;

        // ---------------------------------------------------------------------
        //  下一个场景
        // ---------------------------------------------------------------------
        [Header("下一个场景")]
        [Tooltip("要切到哪个场景（比如「下车探险」）。★ 留空 = 只停在白屏上，不切（调试试用）。\n" +
                 "⚠️ 名字必须和 Build Settings 里 Scenes In Build 的那一项**一模一样**。")]
        [SerializeField] private string _nextSceneName = "";

        [Tooltip("勾上 = 本组件所在场景一开局就从全白淡入（给**下一个场景**用的）。勾上后不做别的。")]
        [SerializeField] private bool _fadeFromWhiteOnStart;

        [Tooltip("从白淡入用多久（秒）。")]
        [SerializeField] private float _fadeInSeconds = 0.8f;

        // ---------------------------------------------------------------------
        //  雪糊脸（运行时现造）
        // ---------------------------------------------------------------------
        [Header("雪糊脸")]
        [Tooltip("勾上 = 运行时自动造「门外暴风雪 + 雾片」两套粒子。关掉就纯靠白闪收尾。")]
        [SerializeField] private bool _buildBlizzard = true;

        [Tooltip("雪片的每秒发射数（默认 600）。")]
        [SerializeField] private float _flakeRate = 600f;
        // ★ 「阵风」三个字段（_gustPeak / _gustAt / _gustSeconds）+ GustMultiplier()，2026-10-09 按用户
        //   「把不要的字段去掉」删除：它 2026-10-08 是为了「开门的时候雪不够大」加的，但 2026-10-09 主手段
        //   已经换成下面那个 `_boost`（直接把场景里那两套粒子的发射率乘上去）⇒ 阵风默认值 1 = 永远不打，
        //   就是面板上的死旋钮。要恢复同上（git 里那份还在）。

        // ★ 冰痕（冷冻特效）的 4 个字段 + OnGUI 里那段整屏绘制，2026-10-09 按用户「把不要的字段去掉」删除。
        //   它其实一次都没生效过（用户当时说「先放着不做」，`_frostTexture` 一直是空的 ⇒ 那段代码从没画过）。
        //   要恢复：`git log -p -- Project/snowrail/Assets/Scripts/Intro/IntroOutroDirector.cs` 找 2026-10-09 之前那版。

        // ★ "慢慢加 Bloom"的便宜做法（2026-10-09 用户：「糊到脸上了再慢慢加 BLOOM，不是一下太白了，闪的我眼睛疼」）
        //   白闪不再是一上来就纯白：起手是一层**冷白光晕**（这个颜色），随 alpha 一起过渡到纯白。
        //   观感上就是"光慢慢涨起来"，而不是"啪一下白屏"。想更像 Bloom 就把 r/g/b 调得更暗一点（如 0.72/0.80/0.92）。
        [SerializeField] private Color _flashTint = new Color(0.82f, 0.88f, 0.96f, 1f);

        // ★ 兜底：Timeline 的轨播完（Wrap=None）会把被写过的对象**弹回**转场前的姿态。
        //   这个开关让导演在轨时长之后自己把相机钉在"最后一帧"上 ⇒ 就算忘了把轨拉长，画面也不会跳回去。
        //   （打开时：轨还在跑就每帧偷偷存一下相机局部姿态，轨一停就把它按回去。）
        [SerializeField] private bool _holdEndPose = true;
        private Vector3 _endPosePos;
        private Quaternion _endPoseRot;
        private bool _endPoseValid;

        // ★ 2026-10-09 新增：「开门之后把远处的树糊掉」—— 集中在这里管
        //   （用户原话：「我的想法是开门之后调到让树看不到的数值，现在的数值对于远处看是挺好的，你看能不能脚本统一管理一下」）
        //   思路：**开场那一套"远处好看"的数值一个都不动**（它们就是这里的"底样"），只在转场里平滑拨到"树看不见"那一档：
        //     · 雾    → 只拨 `IntroLightingDriver` 的两个公开旋钮；`RenderSettings` 的唯一写者仍然是它，导演不抢。
        //     · 景深  → 拨「景深」Volume 的 DepthOfField 覆盖。运行时改的是 Volume 的**内部副本**（URP 的
        //                `Volume.profile` 首次访问会 CreateInstance 一份并拷组件）⇒ 资产与场景都不会被弄脏。
        //     · Bloom → 拨 bloom Volume 的 Bloom 覆盖 + **weight**（weight<1 只按比例生效，这是"改了没感觉"的元凶）。
        //   曲线用和暴风雪同一条 `BlizzardRamp`（0→1 平滑）⇒ 天然满足"所有动作都要有平滑过渡"。
        [Header("⑥ 后处理拨档：开门后把树糊掉（开场「远处好看」的数值不受影响）")]
        [SerializeField] private bool _drivePostFx = true;
        [SerializeField] private IntroLightingDriver _lighting;      // 拖 [IntroLightingManager]
        [SerializeField] private UnityEngine.Rendering.Volume _dofVolume;    // 拖场景里的「景深」
        [SerializeField] private UnityEngine.Rendering.Volume _bloomVolume;  // 拖场景里的 flamebloom
        [SerializeField] private float _postFxAt = 3.4f;             // 从第几秒起拨（门开始滑）
        [SerializeField] private float _postFxSeconds = 1.8f;        // 拨多久（3.4 + 1.8 = 5.2 s 到位）
        [SerializeField] private float _fogStartNear = 6f;           // 雾：起（米）
        [SerializeField] private float _fogEndNear = 24f;            // 雾：可见距离（米）★ 越小树越看不见
        [SerializeField] private float _dofFocusNear = 2.0f;         // 景深：聚焦（米）
        [SerializeField] private float _dofApertureNear = 2.0f;      // 景深：光圈（URP 限 1~32，越小越糊）
        [SerializeField] private float _dofFocalNear = 110f;         // 景深：焦距 mm（URP 限 1~300）
        [SerializeField] private float _bloomWeightNear = 1f;        // bloom：Volume 权重
        [SerializeField] private float _bloomIntensityNear = 1.6f;   // bloom：强度
        [SerializeField] private float _bloomThresholdNear = 0.75f;  // bloom：阈值（越低越多像素发光）
        private bool _postFxBaseCaptured;
        private float _fogStartBase, _fogEndBase;
        private float _dofFocusBase, _dofApertureBase, _dofFocalBase;
        private float _bloomWeightBase, _bloomIntensityBase, _bloomThresholdBase;

        // ★ 2026-10-09 新增：⑦ 手套手（第一人称）。
        //   用户原话：「在门口停的那一段等着用手去按把手的事件，我们的镜头应该有一个斜着的 rotation 因为
        //   我们需要把右手伸出去去握把手对吧」+「我先试试你这个低模型手怎么样」
        //   ⇒ 手由**你自己挂好、自己摆位**（建议挂在 Main Camera 下）；导演只管两件事：
        //     ① 在时间窗内把它显出来（窗外出它去 —— 免得开场那个沙盘俯视镜头里凭空多出一只手）；
        //     ② 出现的过程中让它沿**相机正前方**多伸出去一点，读起来就是"伸手去够把手"。
        [Header("⑦ 手套手：走到门口伸手握把手")]
        [Tooltip("手（挂好的那个对象）。留空 = 什么都不做。")]
        [SerializeField] private Transform _hand;
        [Tooltip("从第几秒把手显出来（默认 2.45 = 站定前一点点，抬手去够把手）。")]
        [SerializeField] private float _handShowAt = 2.45f;
        [Tooltip("第几秒收起来（默认 5.90 = 门开透、抬头迎雪那一刻）。")]
        [SerializeField] private float _handHideAt = 5.90f;
        [Tooltip("出现的过程中沿相机正前方多伸出去多少米（0 = 手原地不动）。")]
        [SerializeField] private float _handReachMeters = 0.04f;
        private Vector3 _handBasePos;
        private bool _handBaseCaptured;

        // ★ 门外暴风雪"明面化"（2026-10-09 用户：「你只需要做到把这个暴风雪做成明对象就行」）
        //   这两个槽位指向**场景里的真粒子对象** —— 用面板按钮「在场景里生成门外暴风雪」一键造好并自动接线。
        //   接了就绝不再运行时现造 ⇒ 场景里只有一份暴风雪，你能拖、能改名、能进「粒子效果」组、能讲给组员。
        [SerializeField] private ParticleSystem _flakeSystem;  // 雪片（场景对象）：把场景里现成的 Right_Windows_Snow 拖进来
        [SerializeField] private ParticleSystem _mistSystem;   // 雾片 / WindMist（场景对象）：拖 WindMist_风吹雪右

        // ★ 演出时把雪"变大"的倍率（2026-10-09 用户原话：「我自己复制了 windmist 风吹雪右，我本身也有
        //   right_windows_snow，所以导演里面用这个就行了，可以说在我们开始导演的时候把粒子放到 3 倍我感觉就行了」）
        //   写法 = 直接乘在 `emission.rateOverTimeMultiplier` 上（1 = 它自己在场景里摆的那个 Rate over Time）。
        //   ★ 场景那两套是**开场就在跑的环境雪**，所以导演不会把它们归零，只在这个时间窗内从 1 倍平滑升到 _boost 倍。
        [SerializeField] private float _boost = 3f;            // 开演后升到几倍（1 = 不打）
        [SerializeField] private float _boostAt = 0f;          // 从第几秒开始升（0 = 一开演就升；想等到开门再升就填 3.6）
        [SerializeField] private float _boostSeconds = 0.6f;   // 升上去用多久（秒）

        // ★ 开门后让窗外风景停住（2026-10-09 用户原话：「因为我在做右边树的时候没有考虑到开门后怎么办，
        //   所以能不能就是开门后那个滚动代码就不动了」）
        //   ★ 不是"啪一下停"——按他的原则「所有的动作都应该至少有个平滑的过渡」，这里是**减速到 0**。
        //   它写的是 `SceneryScroller.GlobalSpeedFactor`（静态，一个数管住场景里全部 7 个滚动器，不用拖引用）。
        [SerializeField] private bool _stopScenery = true;         // 关掉 = 风景一直滚
        [SerializeField] private float _sceneryStopAt = 3.6f;      // 从第几秒开始减速（默认 = 按下把手那一刻）
        [SerializeField] private float _sceneryStopSeconds = 0.9f; // 用多久减到 0

        // 这两套粒子到底来自场景还是运行时现造（决定倍率是"1→_boost"还是"0→1"）
        private bool _flakesFromScene;
        private bool _mistsFromScene;

        [Tooltip("雪片朝车里的风速（米/秒，默认 8~12）。")]
        [SerializeField] private float _windMin = 8f;
        [SerializeField] private float _windMax = 12f;

        [Tooltip("雾片的每秒发射数（默认 12）。太大了会糊成一片白、看不出是雪。")]
        [SerializeField] private float _mistRate = 20f;

        // ---------------------------------------------------------------------
        //  相机
        // ---------------------------------------------------------------------
        [Header("相机")]
        // ★ 「锁 FOV」原来是一个开关，2026-10-09 按用户「把不要的字段去掉」改成**永远锁**。
        //   它没有"不锁"的合理场景：Timeline 接管时会把轨里没写到的 FOV 重置成场景默认值（49.9），
        //   而运镜终点是 58 ⇒ 不锁就是"啪"地拉一下。留个开关只会让人误以为可以关。
        [Tooltip("转场开始时的 FOV（运镜终点是 58）。")]
        [SerializeField] private float _fovStart = 58f;

        [Tooltip("被雪糊脸时的 FOV（默认 46 = 轻轻推近，雪砸脸上更有冲击；填 58 = 不推近）。")]
        [SerializeField] private float _fovEnd = 46f;

        // ---------------------------------------------------------------------
        //  调试
        // ---------------------------------------------------------------------
        [Header("调试")]
        // ★ 「Play 后过 N 秒自动演一遍」和「按 F10 演一遍」两个自测开关，2026-10-09 按用户
        //   「把不要的字段去掉」删除 —— 面板上那颗「▶ 现在演一遍」已经完全覆盖它们，而且更安全：
        //   它只在 Play 里有效，不会在你专心看场景的时候自己演一遍、也不会忘了关。
        [Tooltip("触发/结束时在 Console 报一句。")]
        [SerializeField] private bool _log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private enum Phase { Idle, Playing, White, Loading, FadeIn }

        private Phase _phase = Phase.Idle;
        private bool _playing;
        private float _elapsed;          // 从 Play() 起算的真实秒数（白闪/切场景的时钟 —— 不看 Timeline 的，免得被 Wrap Mode 影响）
        private float _flashAlpha;
        private bool _builtBlizzard;
        private ParticleSystem _flakes;
        private ParticleSystem _mists;
        private float _fadeT;
        private AsyncOperation _loadOp;
        private bool _surviveHandled;

        /// <summary>正在演 / 演完了。</summary>
        public bool IsPlaying { get { return _playing; } }
        /// <summary>白闪当前不透明度（0~1）—— 给别的系统读数用。</summary>
        public float FlashAlpha { get { return _flashAlpha; } }

        // =====================================================================
        //  生命周期
        // =====================================================================
        private void Awake()
        {
            // ★ 转场必须是**被事件叫**才演，不能一加载就自己演一遍。
            //   2026-10-08 实测：他场景里 `m_InitialState` 已经是 0（Play On Awake 关掉了）✓，
            //   但这里仍然按停 + 归零 + 顺手把 playOnAwake 关掉 —— 双保险，免得以后又被勾回去。
            if (_timeline != null)
            {
                _timeline.playOnAwake = false;
                _timeline.Stop();
                _timeline.time = 0.0;
            }
            if (_nextSceneName == null) _nextSceneName = "";
        }

        private void Start()
        {
            if (!Application.isPlaying) return;

            if (_fadeFromWhiteOnStart)
            {
                _phase = Phase.FadeIn;
                _flashAlpha = 1f;
                _fadeT = 0f;
                return;
            }

            if (_cameraMove == null) _cameraMove = FindObjectOfType<CameraMoveDriver>();
            if (_cabinShake == null) _cabinShake = FindObjectOfType<CabinShakeDriver>();
            if (_camera == null) _camera = Camera.main;

            if (_timeline == null)
                Debug.LogWarning("[转场] 没接线 PlayableDirector ⇒ Play() 之后相机/帘子/门都不会动。把它从「[转场]」拖进来。");
            if (_snowMaterial == null)
                Debug.LogWarning("[转场] 雪片材质没接线 ⇒ 雪会是默认材质（很可能是一坨粉/白方块）。拖 Assets/Materials/Intro/Snow_Particle.mat 进来。");
            if (_mistMaterial == null)
                Debug.LogWarning("[转场] 雾片材质没接线 ⇒ 同上。拖 Assets/Materials/Intro/Steam.mat 进来。");

            PrintPlanProblems();
            if (_log) Debug.Log("[转场] 就绪。" + OneLine());
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (_phase == Phase.FadeIn)
            {
                _fadeT += Time.deltaTime;
                float k = _fadeInSeconds <= 0.01f ? 1f : Mathf.Clamp01(_fadeT / _fadeInSeconds);
                _flashAlpha = 1f - (k * k * (3f - 2f * k));
                if (k >= 1f) { _flashAlpha = 0f; _phase = Phase.Idle; }
                return;
            }

            // ★ 原来这里有个"Play 后 N 秒自动演一遍 / 按 F10 演一遍"的自测块，2026-10-09 删掉了
            //   （用户：「把不要的字段去掉」）—— 要自测就点面板上那颗「▶ 现在演一遍」。
            if (!_playing) return;

            // ★ 兜底：加载完了本物体**还活着** ⇒ 说明它没随旧场景被销毁
            //   （比如 `[转场]` 的父物体上挂了 DontDestroyOnLoad 的东西）。那样这块白屏会永远盖在
            //   新场景上 ⇒ 自己把它淡掉，别让玩家面对一面白墙。
            //   （正常情况这里不会触发：Single 模式加载会把旧场景连同本物体一起销毁，白屏跟着消失。）
            if (!_surviveHandled && _loadOp != null && _loadOp.isDone)
            {
                _surviveHandled = true;
                if (_log) Debug.LogWarning("[转场] 加载完成后本物体还活着（父物体大概被 DontDestroyOnLoad 了）⇒ 自己把白屏淡掉，免得新场景一直白着。");
                _phase = Phase.FadeIn;
                _flashAlpha = 1f;
                _fadeT = 0f;
                return;
            }

            _elapsed += Time.deltaTime;
            OutroTransitionPlan.Values v = CurrentValues();

            // ---- ② 门外的雪：到点现造，并淡入强度 ----
            if (_buildBlizzard)
            {
                if (!_builtBlizzard && _elapsed >= _blizzardAt) BuildBlizzard();
                if (_builtBlizzard)
                {
                    float k = OutroTransitionPlan.BlizzardRamp(_elapsed, _blizzardAt, OutroTransitionPlan.BlizzardFadeSeconds);
                    ApplyBlizzardRamp(k);
                }

                // ★ 开门后让窗外风景**平滑停住**（2026-10-09 用户：「开门后那个滚动代码就不动了」）。
                //   用"减速到 0"而不是"啪一下停" —— 按他的原则「所有的动作都应该至少有个平滑的过渡」。
                //   写的是 SceneryScroller 的静态倍率：一个数管住场景里全部滚动器，不用抓引用、不用拖组件。
                if (_stopScenery)
                    SceneryScroller.GlobalSpeedFactor =
                        1f - OutroTransitionPlan.BlizzardRamp(_elapsed, _sceneryStopAt, _sceneryStopSeconds);
            }

            // ★ 后处理拨档（2026-10-09）：开门之后把"远处的树"交给雾 + 景深吃掉，bloom 只管那层慢慢涨的光晕。
            //   k 用和暴风雪同一条 0→1 平滑曲线 ⇒ 没有阶跃；门滑开之前 k 一直是 0，开场「远处好看」的数值原样不动。
            //   ★ 故意放在 `_buildBlizzard` 那一块**外面**：它管的是"后处理怎么拨"，跟"雪要不要现造"是两件事。
            if (_drivePostFx)
                ApplyPostFx(OutroTransitionPlan.BlizzardRamp(_elapsed, _postFxAt, _postFxSeconds));

            // ---- ③ 白闪 ----
            _flashAlpha = OutroTransitionPlan.FlashAlpha(_elapsed, _flashStart, _flashSeconds);

            // ---- ④ 到点切场景 ----
            if (_phase != Phase.Loading && _elapsed >= v.LoadAt)
            {
                StartLoad();
            }
            else if (_flashAlpha >= 1f)
            {
                _phase = Phase.White;
            }
        }

        /// <summary>
        /// 抓一份「远处好看」的底样（= 转场开始那一刻的现值），插值和复原都以它为准。
        /// ★ 第一次调用发生在 Play 的第一帧、k 还是 0 的时候 ⇒ 那时导演一个数都没写过，读到的就是原值。
        /// </summary>
        private void CapturePostFxBaseline()
        {
            _postFxBaseCaptured = true;
            if (_lighting != null)
            {
                _fogStartBase = _lighting.FogStartDistance;
                _fogEndBase = _lighting.FogEndDistance;
            }
            if (_dofVolume != null)
            {
                UnityEngine.Rendering.Universal.DepthOfField dof;
                if (_dofVolume.profile.TryGet(out dof))
                {
                    _dofFocusBase = dof.focusDistance.value;
                    _dofApertureBase = dof.aperture.value;
                    _dofFocalBase = dof.focalLength.value;
                }
                else Debug.Log("[转场] 「景深」Volume 上没有 DepthOfField 覆盖 ⇒ 景深这一项不拨，别的不受影响。");
            }
            if (_bloomVolume != null)
            {
                _bloomWeightBase = _bloomVolume.weight;
                UnityEngine.Rendering.Universal.Bloom bloom;
                if (_bloomVolume.profile.TryGet(out bloom))
                {
                    _bloomIntensityBase = bloom.intensity.value;
                    _bloomThresholdBase = bloom.threshold.value;
                }
                else Debug.Log("[转场] bloom Volume 上没有 Bloom 覆盖 ⇒ bloom 这一项不拨，别的不受影响。");
            }
        }

        /// <summary>
        /// k = 0 「远处好看」（原样不动）→ 1 「树看不见」（目标档）。每帧只写一遍，不跟任何人抢 transform。
        /// 每一档都先判引用在不在：**没拖的那一项就跳过**，不会因为漏拖一个而整块失效。
        /// </summary>
        private void ApplyPostFx(float k)
        {
            if (!Application.isPlaying) return;
            if (!_postFxBaseCaptured) CapturePostFxBaseline();

            // ① 雾：拨驱动的两个旋钮（RenderSettings 的唯一写者仍然是 IntroLightingDriver）。
            if (_lighting != null)
            {
                _lighting.FogStartDistance = Mathf.Lerp(_fogStartBase, _fogStartNear, k);
                _lighting.FogEndDistance = Mathf.Lerp(_fogEndBase, _fogEndNear, k);
            }

            // ② 景深：聚焦拉近 + 光圈开大 ⇒ 离得越远糊得越狠，远处那些树变成一团。
            if (_dofVolume != null)
            {
                UnityEngine.Rendering.Universal.DepthOfField dof;
                if (_dofVolume.profile.TryGet(out dof))
                {
                    dof.focusDistance.value = Mathf.Lerp(_dofFocusBase, _dofFocusNear, k);
                    dof.aperture.value = Mathf.Lerp(_dofApertureBase, _dofApertureNear, k);
                    dof.focalLength.value = Mathf.Lerp(_dofFocalBase, _dofFocalNear, k);
                }
            }

            // ③ bloom：负责"雪糊脸之后再慢慢涨起来的那层光晕"，**挡树不靠它**（它只让本来就亮的地方发光）。
            if (_bloomVolume != null)
            {
                _bloomVolume.weight = Mathf.Lerp(_bloomWeightBase, _bloomWeightNear, k);
                UnityEngine.Rendering.Universal.Bloom bloom;
                if (_bloomVolume.profile.TryGet(out bloom))
                {
                    bloom.intensity.value = Mathf.Lerp(_bloomIntensityBase, _bloomIntensityNear, k);
                    bloom.threshold.value = Mathf.Lerp(_bloomThresholdBase, _bloomThresholdNear, k);
                }
            }
        }

        // =====================================================================
        //  ⑦ 手套手：出现 / 收起 / 伸出去
        //    ★ 为什么用 `InverseTransformDirection` 换算一次：手可能被你套在别的带旋转的父物体下，
        //      直接写 `Vector3.forward` 会沿"手自己的 +Z"推、方向就错了；换成**相机正前方**之后，
        //      无论你把手套在哪儿都对。（手直接挂在 Main Camera 下时，两者本来就等价。）
        //    ★ 基准位置只偷存一次（和后处理底样、`_holdEndPose` 同一个套路）⇒ 你之后在 Inspector
        //      里挪手的位置，脚本不会和你打架。
        // =====================================================================
        private void DriveHand()
        {
            if (_hand == null) return;

            bool want = _playing && _elapsed >= _handShowAt && _elapsed <= _handHideAt;
            if (_hand.gameObject.activeSelf != want) _hand.gameObject.SetActive(want);
            if (!want) return;

            if (!_handBaseCaptured)
            {
                _handBasePos = _hand.localPosition;
                _handBaseCaptured = true;
            }
            float k = OutroTransitionPlan.BlizzardRamp(_elapsed, _handShowAt, 0.9f);
            Vector3 fwd = (_camera != null) ? _camera.transform.forward : _hand.forward;
            Vector3 dir = (_hand.parent != null) ? _hand.parent.InverseTransformDirection(fwd) : fwd;
            _hand.localPosition = _handBasePos + dir * (_handReachMeters * k);
        }

        private void LateUpdate()
        {
            DriveHand();     // ★ 手套手：出现/收起 + 伸手那一下（放最前面 —— 它不吃下面那个 _playing 早退）

            // ★ FOV 锁：必须在这里（最后一个写者），Timeline 在 Update 阶段写 transform，
            //   它要是顺手把 FOV 重置了，这一句在后面盖回去。（原来那个 _lockFieldOfView 开关已删，改成永远锁。）
            if (!_playing || _camera == null) return;
            float k = Mathf.InverseLerp(_blizzardAt, _flashStart + _flashSeconds, _elapsed);
            // ★ 兜底（2026-10-09 加）：Timeline 的轨一旦播完（Wrap=None）会把相机**弹回**转场前的姿态。
            //   这里在轨还在跑的时候每帧记一下相机局部姿态，轨一停就把最后记到的那帧按回去 ⇒
            //   就算轨只拉到 6.2 s 而 clip 已经 8.6 s，后半段"站着看大雪"也不会跳回沙盘视角。
            if (_holdEndPose && _camera != null)
            {
                float strip = (_timeline != null) ? (float)_timeline.duration : 0f;
                if (strip > 0f && _elapsed < strip)
                {
                    _endPosePos = _camera.transform.localPosition;
                    _endPoseRot = _camera.transform.localRotation;
                    _endPoseValid = true;
                }
                else if (_endPoseValid)
                {
                    _camera.transform.localPosition = _endPosePos;
                    _camera.transform.localRotation = _endPoseRot;
                }
            }

            _camera.fieldOfView = Mathf.Lerp(_fovStart, _fovEnd, k * k * (3f - 2f * k));
        }

        // =====================================================================
        //  ★ 唯一的入口：事件牌的「确认出发」→ 把这个方法挂到 UnityEvent 上
        // =====================================================================
        public void Play()
        {
            if (_playing)
            {
                if (_log) Debug.Log("[转场] 已经在演了，忽略这一次触发。");
                return;
            }
            if (_phase == Phase.FadeIn) return;

            if (_cameraMove == null) _cameraMove = FindObjectOfType<CameraMoveDriver>();
            if (_cabinShake == null) _cabinShake = FindObjectOfType<CabinShakeDriver>();
            if (_camera == null) _camera = Camera.main;

            PrintPlanProblems();

            _playing = true;
            _phase = Phase.Playing;
            _elapsed = 0f;
            _flashAlpha = 0f;

            // ★ 明面化：场景里已经接了暴风雪（你把现成的粒子拖进了两个槽位）⇒ 用它，绝不运行时现造。
            //   ★★ 这两套是**开场就在跑的环境雪**，所以不能像现造的那样归零 —— 只把倍率压回 1 倍
            //      （撤销上一次演出可能留下的 _boost 倍），真正的放大交给 ApplyBlizzardRamp 平滑升上去。
            _flakesFromScene = _flakeSystem != null;
            _mistsFromScene = _mistSystem != null;
            if (_flakesFromScene || _mistsFromScene)
            {
                _flakes = _flakeSystem;
                _mists = _mistSystem;
                _builtBlizzard = true;
                WriteEmission(_flakes, _flakesFromScene ? 1f : 0f);
                WriteEmission(_mists, _mistsFromScene ? 1f : 0f);
                RaiseMaxParticles(_flakes, _boost);      // 池子不够大 ⇒ Unity 会停发成锯齿，这里自动放大
                RaiseMaxParticles(_mists, _boost);
                if (_log) Debug.Log("[转场] 门外暴风雪用**场景里现成的那两套**（"
                    + (_flakes != null ? _flakes.name : "—") + " / " + (_mists != null ? _mists.name : "—")
                    + "），演出开始时升到 " + _boost + " 倍。");
            }

            SceneryScroller.GlobalSpeedFactor = 1f;   // 撤销上一次演出留下的"停住"

            // ★ 铁律一：先把另一个写者关掉，再让 Timeline 接管。
            //   但在关之前，**先把运镜钉到它的终点**（= 俯视沙盘 = 本 Timeline 相机轨的第 0 帧）。
            //   原因：转场的第一帧就是"俯视沙盘"，如果触发时运镜还在半路（或压根没播过，
            //   比如直接跑调试），相机会从"远视车厢"凭空跳到沙盘位 —— 先把运镜拨到终点，
            //   这一跳就变成"确定的一次、且发生在白闪之前"，也不会出现两个写者互相盖。
            //   （正常流程里运镜早就播完了，这一步是空操作，不会有任何副作用。）
            if (_cameraMove != null)
            {
                _cameraMove.Stop();
                _cameraMove.SnapToEnd();
                _cameraMove.enabled = false;
            }
            if (_cabinShake != null) _cabinShake.Weight = 0f;
            if (_camera != null) _camera.fieldOfView = _fovStart;

            if (_timeline != null)
            {
                _timeline.time = 0.0;
                _timeline.Play();
            }

            if (_log)
            {
                OutroTransitionPlan.Values v = CurrentValues();
                Debug.Log("[转场] 出发。" + OneLine()
                          + " ｜ 时间表：走到 " + OutroTransitionPlan.WalkSeconds + "s ｜ 帘 "
                          + OutroTransitionPlan.CurtainStart + "s ｜ 门 " + OutroTransitionPlan.DoorStart
                          + "~" + OutroTransitionPlan.DoorEnd + "s ｜ 雪 " + _blizzardAt
                          + "s ｜ 白闪 " + _flashStart + "~" + v.FlashFull
                          + "s ｜ 切场景 " + v.LoadAt + "s ｜ 片尾余量 " + v.WhiteMargin + "s");
            }
        }

        // =====================================================================
        //  切场景
        // =====================================================================
        private void StartLoad()
        {
            _phase = Phase.Loading;

            if (string.IsNullOrEmpty(_nextSceneName))
            {
                _phase = Phase.White;
                if (_log) Debug.Log("[转场] _nextSceneName 是空的 ⇒ 就停在白屏上（调试试用）。要在验完之后填上场景名。");
                return;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(_nextSceneName, LoadSceneMode.Single);
            if (op == null)
            {
                _phase = Phase.White;
                Debug.LogError("[转场] 加载场景「" + _nextSceneName
                               + "」没成功 —— 检查这个名字是不是和 Build Settings → Scenes In Build 里那一项一模一样。");
                return;
            }
            op.allowSceneActivation = true;
            _loadOp = op;
            if (_log) Debug.Log("[转场] 开始加载「" + _nextSceneName + "」（白屏一直盖着，加载完直接开幕）");
        }

        // =====================================================================
        //  雪糊脸：运行时现造两套粒子
        //    ★ 为什么发射盒要卡着门洞大小：粒子**不撞墙**。盒子要是比门洞大，
        //      雪就会从墙上"长出来"穿进车厢 ⇒ 看着像屋里在下雪。
        // =====================================================================
        private void BuildBlizzard()
        {
            _builtBlizzard = true;

            // 门洞：世界 Z 1.850~2.776、Y 0.000~2.000，门帘平面 X = 1.082
            Vector3 center = new Vector3(OutroTransitionPlan.CurtainPlaneX + 0.62f, 1.00f, OutroTransitionPlan.DoorCenterZ);
            Vector3 box = new Vector3(1.20f, 1.90f, 1.10f);   // 略大于门洞一点点，正好卡在门框里

            // ---- 雪片：细、密、被风扫成线（对照 Left_Windows_Snow：寿命 3 / 大小 0.2 / 噪声 1.5@0.25 / Snow_Particle.mat）----
            //      ★ maxParticles 必须 ≥ 发射率 × 寿命（这里 600 × 3.4 ≈ 2040），否则 Unity 会停发 ⇒ 一波一波的锯齿。
            _flakes = MakeSystem("暴风雪_雪片", _snowMaterial, center, box,
                rate: _flakeRate, sizeMin: 0.42f, sizeMax: 0.78f,
                lifeMin: 2.60f, lifeMax: 3.40f,
                velXMin: -_windMax, velXMax: -_windMin,
                velYMin: -3.0f, velYMax: -0.8f,
                velZMin: -1.6f, velZMax: 1.6f,
                alpha: 1.0f, maxParticles: Mathf.CeilToInt(_flakeRate * 3.4f * 1.15f), stretch: true,
                noiseStrength: 1.5f, noiseFrequency: 0.25f, noiseDamping: false, noiseScroll: 0f,
                stretchVelocityScale: 0.05f);

            // ---- 雾片：大、慢、极淡，被风揉成丝丝缕缕（对照 WindMist_风吹雪：寿命 3 / 大小 1.8 / 噪声 2.5@0.4 / Stretch）----
            _mists = MakeSystem("暴风雪_雾片", _mistMaterial,
                new Vector3(OutroTransitionPlan.CurtainPlaneX + 0.70f, 1.05f, OutroTransitionPlan.DoorCenterZ),
                new Vector3(1.40f, 2.10f, 1.30f),
                rate: _mistRate, sizeMin: 2.60f, sizeMax: 4.20f,
                lifeMin: 2.60f, lifeMax: 3.40f,
                velXMin: -3.5f, velXMax: -1.4f,
                velYMin: -0.5f, velYMax: -0.1f,
                velZMin: -0.6f, velZMax: 0.6f,
                alpha: 0.09f, maxParticles: Mathf.CeilToInt(_mistRate * 3.4f * 1.15f), stretch: true,
                noiseStrength: 2.5f, noiseFrequency: 0.40f, noiseDamping: true, noiseScroll: 1.5f,
                stretchVelocityScale: 0.25f);

            ApplyBlizzardRamp(0f);
            if (_log) Debug.Log("[转场] 门外暴风雪已生成：雪片 " + _flakeRate + "/s ｜ 雾片 " + _mistRate + "/s"
                                + " ｜ 发射盒 " + box.x + "×" + box.y + "×" + box.z + " m @ 世界 " + center);
        }

        private ParticleSystem MakeSystem(string name, Material mat, Vector3 center, Vector3 box,
            float rate, float sizeMin, float sizeMax, float lifeMin, float lifeMax,
            float velXMin, float velXMax, float velYMin, float velYMax, float velZMin, float velZMax,
            float alpha, int maxParticles, bool stretch,
            float noiseStrength, float noiseFrequency, bool noiseDamping, float noiseScroll,
            float stretchVelocityScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = center;

            var ps = go.AddComponent<ParticleSystem>();

            // ★ AddComponent 出来的粒子系统默认"已经在播"，此时写 duration 会被 Unity 拒绝
            //   （Console: Setting the duration while system is still playing is not supported —— 2026-10-08 用户抓到）。
            //   按报错自己给的办法先停干净再配置；真正开播交给 ApplyBlizzardRamp 里的 Play()。
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 8f;
            main.loop = true;
            main.prewarm = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);      // 速度全交给 velocityOverLifetime，好算
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.2831855f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, alpha));
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0f);  // ★ 0：和 WindMist / Left_Windows_Snow 一致，飘不靠重力
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // ★ 世界空间，风向才是"朝车里"
            main.maxParticles = maxParticles;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;              // ★ 同上
            vel.x = new ParticleSystem.MinMaxCurve(velXMin, velXMax);
            vel.y = new ParticleSystem.MinMaxCurve(velYMin, velYMax);
            vel.z = new ParticleSystem.MinMaxCurve(velZMin, velZMax);

            // 噪声口径照抄场景里那两套现成的（WindMist_风吹雪 / Left_Windows_Snow）—— 那两套是他认可的效果，
            // 所以强度/频率/阻尼/滚动速度一律做成参数传进来，别各写各的。
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(noiseStrength);
            noise.frequency = noiseFrequency;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(noiseScroll);
            noise.damping = noiseDamping;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                if (mat != null) r.material = mat;
                r.sortingFudge = -2f;
                r.lengthScale = 1.2f;                                     // 和 WindMist 一致
                if (stretch)
                {
                    r.renderMode = ParticleSystemRenderMode.Stretch;      // 沿速度拉成线 —— 暴风雪的"扫"
                    r.alignment = ParticleSystemRenderSpace.Velocity;
                    r.velocityScale = stretchVelocityScale;
                }
                else
                {
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                }
            }

            ps.Stop();
            return ps;
        }

        /// <summary>雪的强度：0 = 完全不发射，1 = 满。乘数只改倍率，不动基准曲线（和天气系统一个路子）。</summary>
        // ★ 这里原来有个 GustMultiplier()（阵风倍率鼓包），2026-10-09 按用户「把不要的字段去掉」删掉了
        //   —— 主手段是 `_boost`（乘在场景那两套粒子的发射率上）。要恢复看 git 里那份。

        // =====================================================================
        //  【明面化】在场景里真造出那两套粒子（编辑器面板按钮调用）
        //    ★ 和 BuildBlizzard 的区别只有一个：**在编辑模式下调用它**，造出来的就是场景里的真物件
        //      （Play 里调用才叫"运行时现造"）。所以这个方法是"把暴风雪搬进场景"的唯一入口。
        // =====================================================================
        // ★ 正常流程**不用**点它：直接在 Inspector 上把场景里现成的粒子拖进上面两个槽位就行（见面板上的说明）。
        //   它只是"槽位空着时的兜底"，会在场景里**另造一对同名粒子** ⇒ 已经接线时它会拒绝执行（不会重复生成）。
        [ContextMenu("（兜底）在场景里另造一对门外暴风雪")]
        public void CreateBlizzardInScene()
        {
            if (_flakeSystem != null || _mistSystem != null)
            {
                _flakes = _flakeSystem;
                _mists = _mistSystem;
                _builtBlizzard = true;
                ApplyBlizzardRamp(1f);
                Debug.Log("[转场] 暴风雪已经接好线了（雪片 " + (_flakeSystem != null ? _flakeSystem.name : "（空）")
                          + " / 雾片 " + (_mistSystem != null ? _mistSystem.name : "（空）")
                          + "）⇒ 不重复生成。直接改这两个对象的参数就是改暴风雪。");
                return;
            }

            _builtBlizzard = false;
            _flakes = null;
            _mists = null;
            BuildBlizzard();                       // ★ 编辑模式调用 ⇒ 造出来的就是场景里的真对象
            _flakeSystem = _flakes;
            _mistSystem = _mists;
            ApplyBlizzardRamp(1f);                 // 编辑期给满 1 倍，方便你在 Scene 视图里直接看到雪、直接手调
            Debug.Log("[转场] 已在场景里生成门外暴风雪（明面对象）：雪片 "
                      + (_flakeSystem != null ? _flakeSystem.name : "（没造出来，看上面有没有报错）")
                      + " / 雾片 " + (_mistSystem != null ? _mistSystem.name : "（没造出来）")
                      + "。★ 记得 Ctrl+S 存场景；想让它们更好找，可以把它们拖到「粒子效果」组下面"
                      + "（父物体必须是单位变换，别拖到 CabinShake 这类会动的下面）。");
        }

        private void ApplyBlizzardRamp(float k)
        {
            k = Mathf.Clamp01(k);

            // ★ 两条路，各写各的倍率（2026-10-09 用户：「我自己复制了 windmist 风吹雪右……导演里面用这个就行了，
            //   可以说在我们开始导演的时候把粒子放到 3 倍我感觉就行了」）：
            //     · 场景自带的那两套 = 环境雪，**不归零**，在 _boostAt~+_boostSeconds 里从 1 倍平滑升到 _boost 倍；
            //     · 运行时现造的那两套 = 只为这一拍出生，走 0 → 1 的淡入（老行为不变）。
            float sceneMult = Mathf.Lerp(1f, _boost,
                OutroTransitionPlan.BlizzardRamp(_elapsed, _boostAt, _boostSeconds));
            WriteEmission(_flakes, _flakesFromScene ? sceneMult : k);
            WriteEmission(_mists, _mistsFromScene ? sceneMult : k);
        }

        /// <summary>把一套粒子的发射率写成"倍率"（1 = 它自己在场景里摆的那个 Rate over Time）。</summary>
        private static void WriteEmission(ParticleSystem ps, float mult)
        {
            if (ps == null) return;
            var e = ps.emission;
            e.rateOverTimeMultiplier = mult;
            if (mult > 0f && !ps.isPlaying) ps.Play();
        }

        /// <summary>
        /// 同屏粒子数 ≈ 发射率 × 寿命，必须 ≤ Max Particles，否则 Unity 会停发 ⇒ 画面出现"一波一波 + 中间真空"。
        /// 倍率一放大就得跟着放大池子。★ 曲线模式读不到常数就跳过（宁可不放大，也不瞎放大）。
        /// </summary>
        private static void RaiseMaxParticles(ParticleSystem ps, float mult)
        {
            if (ps == null) return;
            var main = ps.main;
            float rate = ps.emission.rateOverTime.constantMax;
            float life = main.startLifetime.constantMax;
            if (rate <= 0f || life <= 0f) return;
            int need = Mathf.CeilToInt(rate * life * Mathf.Max(1f, mult) * 1.15f);
            if (need > main.maxParticles) main.maxParticles = need;
        }

        // =====================================================================
        //  ③ 白闪：用 OnGUI 画一整屏白
        //    ★ 为什么不用 Canvas：OnGUI 画的东西永远在所有相机之后、盖在最上面，
        //      而且**不需要在场景里建任何物件、不需要管 sortingOrder**，也不会被 Bloom 影响。
        //      一次只有一个 DrawTexture，开销可以忽略（而且只在转场那 1 秒里画）。
        // =====================================================================
        private void OnGUI()
        {
            // ★ 这里原来是"③-a 冰痕"（整屏贴一张冰纹图），2026-10-09 随字段一起删掉了 —— 见字段区那段注释。
            if (_flashAlpha <= 0.001f) return;
            Color keep = GUI.color;
            // ★ 颜色也随 alpha 过渡：起手冷白光晕 → 最后纯白（"慢慢加 Bloom"的便宜版，一次 DrawTexture，零额外物件）
            float fa2 = _flashAlpha;
            GUI.color = new Color(Mathf.Lerp(_flashTint.r, 1f, fa2),
                                  Mathf.Lerp(_flashTint.g, 1f, fa2),
                                  Mathf.Lerp(_flashTint.b, 1f, fa2),
                                  fa2);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = keep;
        }

        // =====================================================================
        //  读数 / 右键菜单（调参用）
        // =====================================================================
        public string OneLine()
        {
            string tl = _timeline != null ? "Timeline 已接线" : "★Timeline 没接线";
            string nxt = string.IsNullOrEmpty(_nextSceneName) ? "下一个场景：没填（会停在白屏）" : "下一个场景：" + _nextSceneName;
            string st = _playing ? ("演出中 " + _elapsed.ToString("0.00") + "s（白闪 " + _flashAlpha.ToString("0.00") + "）") : "待命";
            return "转场：" + tl + " ｜ " + nxt + " ｜ " + st;
        }

        private void PrintPlanProblems()
        {
            // ★ 验的是**这个物体上真实生效的那套数**（Inspector 可能被改过），
            //   并且把 Timeline 的**真实时长**填进 clipSeconds —— 这样"白闪会不会晚于片尾"是真判据，
            //   而不是只验一遍出厂常数。
            OutroTransitionPlan.Values v = CurrentValues();
            var problems = OutroTransitionPlan.Validate(v);
            for (int i = 0; i < problems.Count; i++) Debug.LogWarning("[转场] 时间表有问题：" + problems[i]);
        }

        /// <summary>本物体上真实生效的那套时间（白闪/切场景都用它算，别在别处再拼一遍）。</summary>
        private OutroTransitionPlan.Values CurrentValues()
        {
            OutroTransitionPlan.Values v = OutroTransitionPlan.DefaultValues;
            v.blizzardAt = _blizzardAt;
            v.flashStart = _flashStart;
            v.flashSeconds = _flashSeconds;
            v.holdWhiteSeconds = _holdWhiteSeconds;
            if (_timeline != null && _timeline.duration > 0.01)
                v.clipSeconds = (float)_timeline.duration;   // ★ Timeline 被拉长/缩短 ⇒ 这条判据跟着变
            return v;
        }

        [ContextMenu("打印状态")]
        private void MenuPrint() { Debug.Log("[转场] " + OneLine()); }

        [ContextMenu("现在演一遍（要先按 Play）")]
        private void MenuPlay()
        {
            if (!Application.isPlaying) { Debug.Log("[转场] 得先按 Unity 的 Play 才能真正演一遍。"); return; }
            Play();
        }

        // =====================================================================
        //  面板按钮用的公开口（Inspector 的「打印时间表 / 自检」「自动填场景引用」）
        // =====================================================================
        /// <summary>打印一行读数 + 跑一遍时间表校验 + 念一遍出厂节拍（编辑器里也能点）。</summary>
        [ContextMenu("打印时间表与自检")]
        public void LogPlanStatus()
        {
            Debug.Log("[转场] " + OneLine());
            Debug.Log("[转场] 出厂节拍（秒）：走完 " + OutroTransitionPlan.WalkSeconds.ToString("0.00")
                + " ｜ 门帘 " + OutroTransitionPlan.CurtainStart.ToString("0.00")
                + " ｜ 门 " + OutroTransitionPlan.DoorStart.ToString("0.00") + "→" + OutroTransitionPlan.DoorEnd.ToString("0.00")
                + " ｜ 起雪 " + OutroTransitionPlan.BlizzardAt.ToString("0.00")
                + " ｜ 白闪 " + OutroTransitionPlan.FlashStart.ToString("0.00") + " + " + OutroTransitionPlan.FlashSeconds.ToString("0.00")
                + " ｜ clip 全长 " + OutroTransitionPlan.ClipSeconds.ToString("0.00"));
            Debug.Log("[转场] 实际生效的时长取自这个物体上的字段 + Timeline 的真实 duration（见上面那行校验结果）。");
            PrintPlanProblems();
        }

        /// <summary>
        /// 把场景里现成的引用自动填上（★ 只填空着的，不覆盖你手填的）。
        /// 材质两项故意不自动找（要走资产库），留空会在 Console 里提醒。
        /// </summary>
        [ContextMenu("自动填场景引用（从场景里抓）")]
        public void AutoWireFromScene()
        {
            int filled = 0;
            if (_timeline == null) { _timeline = GetComponent<PlayableDirector>(); if (_timeline != null) filled++; }
            if (_cameraMove == null) { _cameraMove = FindObjectOfType<CameraMoveDriver>(); if (_cameraMove != null) filled++; }
            if (_cabinShake == null) { _cabinShake = FindObjectOfType<CabinShakeDriver>(); if (_cabinShake != null) filled++; }
            if (_camera == null) { _camera = Camera.main; if (_camera != null) filled++; }

            // ★ 后处理拨档那三个引用（2026-10-09 加）：雾驱动 + 景深盘自动认领，bloom 盘只在**唯一**时才认领。
            if (_lighting == null) { _lighting = FindObjectOfType<IntroLightingDriver>(); if (_lighting != null) filled++; }
            if (_dofVolume == null || _bloomVolume == null)
            {
                int bloomCount = 0;
                UnityEngine.Rendering.Volume bloomPick = null;
                UnityEngine.Rendering.Volume[] vols = FindObjectsOfType<UnityEngine.Rendering.Volume>();
                for (int i = 0; i < vols.Length; i++)
                {
                    UnityEngine.Rendering.Volume v = vols[i];
                    if (v == null || v.sharedProfile == null) continue;
                    // 按**覆盖组件**认领，不靠物体名字：带 DepthOfField 的就是景深盘、带 Bloom 的就是 bloom 盘。
                    UnityEngine.Rendering.Universal.DepthOfField d;
                    if (_dofVolume == null && v.sharedProfile.TryGet(out d) && d != null)
                    { _dofVolume = v; filled++; continue; }
                    UnityEngine.Rendering.Universal.Bloom b;
                    if (v.sharedProfile.TryGet(out b) && b != null)
                    { bloomCount++; if (bloomPick == null) bloomPick = v; }
                }
                // 场景里带 Bloom 的有两张（ColdGrade 调色总盘 + flamebloom 灯焰）⇒ 不敢瞎猜，留给他手拖。
                if (_bloomVolume == null && bloomCount == 1) { _bloomVolume = bloomPick; filled++; }
                if (_bloomVolume == null && bloomCount > 1)
                    Debug.Log("[转场] 场景里有 " + bloomCount + " 个带 Bloom 的 Volume（调色总盘 + 灯焰那张）⇒ 不敢替你猜，请手拖「后处理拨档 → Bloom Volume」。");
            }

            Debug.Log("[转场] 自动填引用：填了 " + filled + " 项。- Timeline " + (_timeline != null ? "OK" : "缺")
                + " ｜ 运镜 " + (_cameraMove != null ? "OK" : "缺")
                + " ｜ 车晃 " + (_cabinShake != null ? "OK" : "缺")
                + " ｜ 相机 " + (_camera != null ? "OK" : "缺")
                + " ｜ 雾驱动 " + (_lighting != null ? "OK" : "缺")
                + " ｜ 景深盘 " + (_dofVolume != null ? "OK" : "缺")
                + " ｜ bloom盘 " + (_bloomVolume != null ? "OK" : "缺"));
            if (_snowMaterial == null || _mistMaterial == null)
                Debug.LogWarning("[转场] 雪片/雾片材质还空着：这两项要你手拖（`Assets/Materials/Intro/Snow_Particle.mat` 与 `Steam.mat`），留空粒子会是默认材质。");
            if (_timeline == null)
                Debug.LogWarning("[转场] 这个物体上没有 PlayableDirector：先把 `DoorIntro` 拖到 Timeline 字段，或者把本脚本挂到已经绑了 Timeline 的那个物体上。");
        }
    }
}
