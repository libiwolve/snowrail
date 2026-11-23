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
//      ④ 切下一个场景       → `Services.Director.RequestSwitch(_nextSceneId, Color.white)`（交棒给 SceneFlowManager）
//
//  ★★ 铁律一：同一个 transform 只能有一个写者
//     Timeline 从第 0 帧起就在写相机的 local transform，所以 Play() 的第一件事就是把
//     `CameraMoveDriver` **整个关掉**（它也在写相机的 local）。两个都写 = 每帧互相盖 = 抖。
//
//  ★★ 铁律二：白闪必须**在 Timeline 结束之前**就盖满
//     PlayableDirector 的 Wrap Mode = None ⇒ 播到片尾它一停，相机/门/帘子会当场跳回转场前的样子。
//     这段时间唯一的遮罩就是白闪。这条由 OutroTransitionPlan.Validate() 守着（每次 Play 都会跑一遍）。
//
//  ★★ 铁律三：白闪盖满之后**交棒**给 SceneFlowManager（2026-10-12 改）
//     以前是"白屏硬切"（靠场景被销毁把白带走）；现在改成：白闪盖满 → `EndTakeover()` →
//     `Services.Director.RequestSwitch(_nextSceneId, Color.white)` ——
//     由 SceneFlowManager 加载 + 记账 + 广播，并在新场景上做"白 → 透明"的淡入。
//     ★ 之所以看不到它自己的"淡出"：本组件的白闪是 `OnGUI` 画的，画在所有 Canvas 之上，
//       Director 的白幕藏在它底下 ⇒ 白 → 白，天然衔接，不会闪出游戏画面。
//     ⚠️ 顺序不能反：先 `EndTakeover()` 再 `RequestSwitch()`，否则会被当成"有人在接管画面"驳回。
//     ⇒ `_fadeFromWhiteOnStart`（旧做法：在新场景里挂本组件勾白淡入）**已废弃**，会和它打架。
//
//  ★ 相机 FOV：转场期间本组件每帧在 LateUpdate 里**锁住** FOV。
//    因为 Timeline 的 Animation Track 只写了 localPosition/localRotation，没写 FOV ——
//    它接管 Animator 时可能把没写到的属性按场景里的默认值重置（场景里是 49.9，而运镜终点是 58，
//    一重置就会"啪"地拉一下视角）。本组件在 LateUpdate 里最后写一次 ⇒ 谁也盖不过它。
// =============================================================================
using Snowrail.Core;    // Services（切场景走 SceneFlowManager）/ GameSceneId
using UnityEngine;
using UnityEngine.Playables;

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
        [Tooltip("要切到哪个场景（比如「下车探险」）。\n" +
                 "★ 留 `Boot` = 只停在白屏上、不切场景（调试试用）—— Boot 是空壳枚举值，永远不会是有效目标。\n" +
                 "★ 不用你填场景名：这里只选枚举，真正的 Unity 场景名统一在 `GameSceneCatalog` 登记。")]
        [SerializeField] private GameSceneId _nextSceneId = GameSceneId.Boot;

        [Tooltip("★ 2026-10-12 起**已废弃**：新场景的“白 → 画面”淡入已改由 SceneFlowManager 的白幕负责，\n" +
                 "本开关会和它打架。保留只为兼容旧数据，别勾。")]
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
        //   已经换成下面那个 `_boost`（按倍率把场景那两套粒子的**真实发射率**放大，写的是绝对值，见 `WriteRate`）
        //   ⇒ 阵风默认值 1 = 永远不打，就是面板上的死旋钮。要恢复同上（git 里那份还在）。

        // ★ 冰痕（冷冻特效）/ 镜头结霜这一层：2026-10-09 删过一次（那段代码从没生效）→ 2026-10-10 恢复接线
        //   → **同日又按用户「算了，去掉 forzen texture 吧，感觉还是好奇怪」再删一次**。
        //   两次性质不同：这次是它**真生效之后**他看过效果给的结论。
        //   恢复办法：`git log -p -- Project/snowrail/Assets/Scripts/Intro/IntroOutroDirector.cs`。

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
        [SerializeField] private float _postFxAt = 3.6f;             // 从第几秒起拨（门开始滑）
        [SerializeField] private float _postFxSeconds = 1.6f;        // 拨多久（3.6 + 1.6 = 5.2 s 到位 = 门刚滑完）

        [SerializeField] private float _fogStartNear = 6f;           // 雾：起（米）
        [SerializeField] private float _fogEndNear = 24f;            // 雾：可见距离（米）★ 越小树越看不见
        [SerializeField] private float _dofFocusNear = 2.0f;         // 景深：聚焦（米）
        [SerializeField] private float _dofApertureNear = 2.0f;      // 景深：光圈（URP 限 1~32，越小越糊）
        [SerializeField] private float _dofFocalNear = 110f;         // 景深：焦距 mm（URP 限 1~300）
        [SerializeField] private float _bloomWeightNear = 1f;        // bloom：Volume 权重
        [SerializeField] private float _bloomIntensityNear = 1.6f;   // bloom：强度
        [SerializeField] private float _bloomThresholdNear = 0.75f;  // bloom：阈值（越低越多像素发光）

        // ★ 2026-10-10：bloom 从「雾/景深」那条线上**拆出来单独走一条时间线**。
        //   起因（用户原话）：「按照我目前的一些数据，把我的 inspector 里的数据弄的更合理一些，
        //   因为我减少了中间观看雪景的时间所有有些数据都得调……主要是 BLOOM 和浓雾这个要调」。
        //   为什么必须拆：这两件事要的时间**根本不一样** ——
        //     · 雾 + 景深 = "把远处的树吃掉"，必须在**门一动就到位**（他就是要"开门之后让树看不见"）；
        //     · bloom    = "雪糊脸那层慢慢涨起来的光晕"，要**越到后面越亮**（白闪之前涨满）。
        //   挤在一条线上必然有一头不对：他把 `_postFxAt/_postFxSeconds` 填成 5 / 7.2 之后，
        //   雾在切场景那一刻只走到 76%（BlizzardRamp 是 smoothstep）⇒ 白闪盖上来之前树还看得见。
        [SerializeField] private float _bloomAt = 6.2f;              // bloom 从第几秒开始涨
        [SerializeField] private float _bloomSeconds = 1.4f;         // 涨满用多久（默认 6.2 → 7.6 s，正好落在白闪盖上来之前）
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
        [Tooltip("出现的过程中沿相机正前方多伸出去多少米。★ 填 0（或 ≤0.01）= 脚本完全不碰手的位置，" +
                 "整段位置交给你自己 K 的 Animation clip（LateUpdate 里不写，就不会覆盖 Timeline）。")]
        [SerializeField] private float _handReachMeters = 0.04f;
        private Vector3 _handBasePos;
        private bool _handBaseCaptured;

        // ★ 2026-10-10 新增：⑧ 糊脸层（一片片的雪糊在镜头上 + 镜头结霜）。
        //   用户原话：「我终于把这个转场动画 K 完了，而且我还比较满意，现在唯一的问题就是这个闪白不太像
        //             被雪糊住的白而是一个全白，有没有那种屏幕一片一片的白，就像被雪打到脸上的这种感觉」
        //   ⇒ 白闪**不动**（它同时是切场景的遮罩），在它**前面**补一拍，凑成"一片片白 → 全白"：
        //     糊脸雪：一块一块白斑糊上来、越糊越密（相机子物体的粒子，Local 空间 ⇒ 贴着镜头不飞走）
        //   ★ 时刻写成"比白闪早多少秒"⇒ 你以后再挪白闪，这一拍自动跟着走，不用两头改。
        //   ★ 原本还有第二拍「镜头结霜」（整屏霜花贴图），2026-10-10 按他「算了，去掉，感觉还是好奇怪」砍掉。
        [Header("⑧ 糊脸层：一片片的白雪糊上来")]
        [Tooltip("糊脸雪（挂在 Main Camera 下的那套粒子）。留空 = 不做这一拍。右键组件 ⋮ 有「在场景里生成」。" +
                 "★ 它自己的 Rate over Time = 每秒糊几片（最该调的一个数）。")]
        [SerializeField] private ParticleSystem _faceSnow;

        [Tooltip("比白闪早几秒开始糊（默认 0.8）。填大 = 更早开始；0 = 和白闪同时开始。")]
        [SerializeField] private float _faceLeadSeconds = 0.8f;

        [Tooltip("从 0 糊到满用多久（默认 0.5）。")]
        [SerializeField] private float _faceRampSeconds = 0.5f;

        [Tooltip("最糊的时候是它自己那个 Rate 的几倍（默认 2.5 = 越到后面糊得越快）。")]
        [SerializeField] private float _facePeak = 2.5f;

        [Tooltip("软白斑材质（拖 Assets/Materials/Intro/Snow_Splat.mat）—— 「在场景里生成糊脸雪」时用它。")]
        [SerializeField] private Material _splatMaterial;

        // ★ 2026-10-10 新增：⑨ 环境音退场（车里的白噪音随转场退到「很小很远」）。
        //   用户原话：「在我们选择现在播放一遍的时候我们的列车哐当的声音就要停」
        //             「我希望不止哐当声音停了，而且一开始所有在原场景的白噪音应该都声音变得很小很远」
        //   ★ 参数**全在** `[环境音]` 上那个 IntroAmbienceDriver 自己的面板里（旋钮收到一个地方管），
        //     导演这边只留一根线：把那个组件拖进来。留空 = 环境音一个数都不写（原来的行为）。
        [Header("⑨ 环境音退场：车里的白噪音退到「很小很远」")]
        [Tooltip("拖 `[环境音]` 上那个 IntroAmbienceDriver 进来。留空 = 环境音照原样播（点面板「自动填场景引用」也能认领）。")]
        [SerializeField] private IntroAmbienceDriver _ambience;

        // ★★ 「镜头结霜」（整屏霜花贴图那一层）**最终砍掉**了 —— 2026-10-10 用户原话：
        //   「算了，去掉 forzen texture 吧，感觉还是好奇怪」。
        //   履历：2026-10-09 因「字段太冗杂」删过一次（当时贴图槽是空的 = 那段代码从没生效）
        //        → 2026-10-10 按他「可以准备 froze 的这个 texture 步骤了」恢复 + 接线
        //        → 他 Play 后报「太突兀 / 对比度太大」，把 2.6→0.8 s、0.8→0.30 调过一轮仍不对味
        //        ⇒ 直接去掉这一层。「一片片糊在镜头上的白」改由**糊脸雪**（上面那三格）单独负责。
        //   资产不删、留在盘上（0 引用 ⇒ 不进包 = 天然备份）：`Assets/Art/Textures/ScreenFrost.png`
        //   ＋生成器 `工具\gen-face-overlays.py`。恢复办法：`git log -p -- <本文件>` 找 2026-10-10 这一版之前那份。

        // ★ 门外暴风雪"明面化"（2026-10-09 用户：「你只需要做到把这个暴风雪做成明对象就行」）
        //   这两个槽位指向**场景里的真粒子对象** —— 用面板按钮「在场景里生成门外暴风雪」一键造好并自动接线。
        //   接了就绝不再运行时现造 ⇒ 场景里只有一份暴风雪，你能拖、能改名、能进「粒子效果」组、能讲给组员。
        [SerializeField] private ParticleSystem _flakeSystem;  // 雪片（场景对象）：把场景里现成的 Right_Windows_Snow 拖进来
        [SerializeField] private ParticleSystem _mistSystem;   // 雾片 / WindMist（场景对象）：拖 WindMist_风吹雪右

        // ★ 演出时把雪「变大」的倍率（2026-10-09 用户原话：「我自己复制了 windmist 风吹雪右，我本身也有
        //   right_windows_snow，所以导演里面用这个就行了，可以说在我们开始导演的时候把粒子放到 3 倍我感觉就行了」）
        //   ★ 场景那两套是**开场就在跑的环境雪**，所以导演不会把它们归零，只在这个时间窗内从 1 倍平滑升到 _boost 倍。
        //   ★★ 2026-10-10 第二课（用户原话：「事实就是它变得几乎没有」）：**倍率不是"档位"，档位标定才是这套东西最坑的地方**。
        //      真实发射率 = 场景里那个底样 × _boost。`Right_Windows_Snow` 底样 **200/秒**、寿命 2 s ⇒ 同屏 ≈ 200 × 2 × _boost：
        //        _boost   1 =    200/秒 =    400 颗 = 场景原样（开场那 10 秒就是这么密）
        //        _boost   3 =    600/秒 =  1,200 颗 = 我建议的「3 倍」—— 他看过之后的原话是**几乎没有**
        //        _boost  30 =  6,000/秒 = 12,000 颗 = 看得出是暴雪了
        //        _boost 100 = 20,000/秒 = 40,000 颗 = ★ 想要「窗外糊成一片白」从这里起步
        //        _boost 600 = 120,000/秒 = 240,000 颗 = 他 2026-10-09 亲手填过、并且看着满意的那一档
        //      ⇒ 结论：**「3 倍」只是"比开场密三倍"，不等于"暴雪"**；要暴雪的量级得填几十到几百。
        //        （他填 600 那次实测跑下来了 —— 我先前说「帧率当场崩」是说重了，那是转场最后约 1 秒的极端 overdraw。）
        //      ⇒ 池子不用管：`RaiseMaxParticles` 会按 `发射率 × 寿命 × _boost × 1.15` 自动把 Max Particles 抬够
        //        （3 倍 ⇒ 1,380 < 现有的 4,000 不动；600 倍 ⇒ 自动抬到 276,000）。
        //   ★ 写法（2026-10-10 第一课）：写的是**绝对值**（`rateOverTime = 底样 × 倍率`、乘数格不动）
        //     ⇒ 填完点 Play，面板 Emission ▸ Rate over Time 上显示的就是**真实发射率**（填 3 显示 600、填 600 显示 12 万）。
        [Tooltip("开演后把门外暴风雪的发射率放大到这个倍数（真实发射率 = 场景里那个数 × 这个倍率，Play 时在粒子的 Emission ▸ Rate over Time 上直接看得到）。参考档位：1 = 场景原样（200/秒）／3 = 600/秒（只是密三倍）／30 = 6,000/秒／100 = 20,000/秒（从这档起窗外会糊成一片白）／600 = 12 万/秒（你之前亲眼看过的那一档）。粒子池会按发射率×寿命自动抬够，不用管 Max Particles。")]
        [SerializeField] private float _boost = 3f;            // 开演后升到几倍（1 = 不打；★ 要「糊成一片白」填 30~600，见上方注释）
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

        /// <summary>正在演 / 演完了。</summary>
        public bool IsPlaying { get { return _playing; } }
        public GameSceneId Destination => _nextSceneId;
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

#if UNITY_EDITOR
            PrintPlanProblems();
#endif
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

            // ★ 这里原来有一段兜底：加载完了本物体还活着（父物体被 DontDestroyOnLoad 了）就自己把白屏淡掉。
            //   2026-10-12 起删掉了 —— 加载已经交给 `SceneFlowManager`（`StartLoad` 调 `RequestSwitch`），
            //   这边拿不到 AsyncOperation 了；而且"白 → 新场景"的淡入现在归它的白幕负责。
            //   正常情况本来也不会触发：Single 模式加载会把旧场景连同本物体一起销毁。
            //   （万一以后真遇到"新场景一直白着"，先查 `[转场]` 的父物体上是不是挂了 DontDestroyOnLoad。）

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
            {
                // ★ 两条线各走各的：雾/景深（挡树，门一动就得到位）｜bloom（光晕，越到后面越亮）
                ApplyPostFx(OutroTransitionPlan.BlizzardRamp(_elapsed, _postFxAt, _postFxSeconds),
                            OutroTransitionPlan.BlizzardRamp(_elapsed, _bloomAt, _bloomSeconds));
            }

            // ---- ⑧ 糊脸雪：白闪前 _faceLeadSeconds 开始，一块一块白斑糊在镜头上 ----
            ApplyFaceSnow(OutroTransitionPlan.BlizzardRamp(_elapsed, FaceSnowAt, _faceRampSeconds));

            // ---- ⑨ 环境音退场：车里的白噪音（哐当 / 风雪 / 木板吱呀）退到「很小很远」 ----
            //   ★ 导演只负责"到点了往前推"，音量/闷度全在 `[环境音]` 上那个组件自己的面板里调。
            if (_ambience != null) _ambience.Advance(_elapsed);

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
        private void ApplyPostFx(float k, float bloomK)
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
            //    ★ 2026-10-10 起它走**自己那条时间线**（`_bloomAt/_bloomSeconds`），不和雾/景深挤在一起：
            //      雾必须在门口就到位（开门后树看不见），bloom 要留到最后一段才涨满。
            if (_bloomVolume != null)
            {
                _bloomVolume.weight = Mathf.Lerp(_bloomWeightBase, _bloomWeightNear, bloomK);
                UnityEngine.Rendering.Universal.Bloom bloom;
                if (_bloomVolume.profile.TryGet(out bloom))
                {
                    bloom.intensity.value = Mathf.Lerp(_bloomIntensityBase, _bloomIntensityNear, bloomK);
                    bloom.threshold.value = Mathf.Lerp(_bloomThresholdBase, _bloomThresholdNear, bloomK);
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

            // ★★ 2026-10-09 修：位置**只在 `_handReachMeters > 0` 时才写**。
            //    本方法跑在 `LateUpdate`，而 Timeline 在 `DirectorUpdate`（Update 阶段）写**同一个** transform
            //    ⇒ 这里只要写一帧，就等于**每帧把你自己 K 的动画整段覆盖掉**（LateUpdate 永远是最后一个写者）。
            //    `_handReachMeters = 0` 的语义 = "位置全交给你自己 K 的 clip" ⇒ 那就一个数都别写。
            //    旧写法在 reach=0 时仍会写回"窗口第一帧偷存的基准位置"，而那一帧手大概率还在画面外
            //    ⇒ 手被钉死在画面外、整段一动不动（2026-10-09 用户实测症状：手没进画面）。
            if (_handReachMeters <= 0.01f) return;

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

        // =====================================================================
        //  ⑧ 糊脸雪：一块一块的白斑糊在镜头上
        //   ★ 做法：**相机子物体**上的一套粒子，模拟空间 = Local ⇒ 粒子跟着相机走、贴着镜头不动，
        //     读起来就是"糊在镜头上"，而不是"雪从眼前飞过去"。
        //   ★ 发射盒卡在镜头前 0.38 m：近裁剪面是 0.30 ⇒ 再近会被切掉、看着像凭空出现。
        //   ★ 时间点写成"比白闪早几秒"⇒ 你以后再挪白闪，它自动跟着走，不用两头改。
        // =====================================================================
        /// <summary>糊脸雪从第几秒开始（= 白闪时刻往前推 _faceLeadSeconds）。</summary>
        private float FaceSnowAt { get { return Mathf.Max(0f, _flashStart - Mathf.Max(0f, _faceLeadSeconds)); } }

        /// <summary>糊脸雪的浓度：写的是**绝对发射率**（= 它自己摆的 Rate × 倍率）。0 = 镜头干净。
        /// ★ 2026-10-10 起走 `WriteRate`（写绝对值）⇒ 「▶ 现在演一遍」时面板那个数就是每秒糊几片。</summary>
        private void ApplyFaceSnow(float k)
        {
            if (_faceSnow == null) return;
            WriteRate(_faceSnow, _faceRateBaseOk, _faceRateBase, Mathf.Clamp01(k) * Mathf.Max(0.01f, _facePeak));
        }

        /// <summary>
        /// 【明面化】在场景里真造出「糊脸雪」：挂在 Main Camera 下面的一套粒子（Local 空间）。
        /// ★ 编辑模式调用 ⇒ 造出来的是**场景里的真对象**：能改名、能进分组、能一条条改参数、能讲给组员。
        /// ★ 它只管**喂数据**，不管时间：什么时候开始糊、糊多满，由上面的 ⑧ 三个时间旋钮说了算。
        /// </summary>
        [ContextMenu("⑧ 在场景里生成「糊脸雪」粒子（相机镜头前）")]
        public void CreateFaceSnowInScene()
        {
            if (_faceSnow != null)
            {
                WriteEmission(_faceSnow, 1f);
                Debug.Log("[转场] 糊脸雪已经接好线了（" + _faceSnow.name
                          + "）⇒ 不重复生成。直接改它自己的参数就是改这一拍。");
                return;
            }
            if (_camera == null) _camera = Camera.main;
            if (_camera == null)
            {
                Debug.LogWarning("[转场] 找不到主相机 ⇒ 先给「相机」槽位拖一下 Main Camera，再点这个菜单。");
                return;
            }

            var go = new GameObject("糊脸雪（镜头前）");
            go.transform.SetParent(_camera.transform, false);          // ★ 挂在相机下面 ⇒ 跟着镜头走
            go.transform.localPosition = new Vector3(0f, 0f, 0.38f);   // 近裁剪面 0.30，别比它更近
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            // ★ 和 MakeSystem 同一个坑：AddComponent 出来的粒子系统默认"已经在播"，配置前必须先停干净。
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.prewarm = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.2f);   // 活得够久 ⇒ 白斑攒在镜头上不消失
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);              // 不飞，就贴在那儿
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);     // 在镜头前 0.38 m 处 ≈ 小半个屏幕
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.2831855f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.9f));
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;        // ★★ Local = 贴在镜头上
            main.maxParticles = 200;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(10f);       // ★ 每秒糊上来几片（最该调的一个数）

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.00f, 0.66f, 0.04f);                    // 比 0.38 m 处的画面略大 ⇒ 满屏随机

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                if (_splatMaterial != null) r.material = _splatMaterial;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sortingFudge = -50f;   // 离镜头最近，本来就该压在手/门/雪之上
            }

            ps.Stop();
            _faceSnow = ps;
            ApplyFaceSnow(1f);           // 编辑期给满 ⇒ 你在 Scene 视图里能立刻看见一片片白斑
            Debug.Log("[转场] 已在场景里生成「糊脸雪」（挂在 Main Camera 下，Local 空间，镜头前 0.38 m）。"
                      + "★ 记得 Ctrl+S 存场景。调参：它自己的 Rate over Time = 每秒糊几片；"
                      + "导演上「⑧ 糊脸层」那几个数是**时间**（比白闪早几秒 / 多久糊满 / 最糊几倍）。"
                      + (_splatMaterial == null
                         ? " ⚠️ 材质槽空着 ⇒ 先用默认材质也看得出形状，想要软白斑就把 Snow_Splat.mat 拖进「糊脸雪材质」。"
                         : " 材质：" + _splatMaterial.name));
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

            // ★ 上台挂牌（2026-10-12）：告诉 SceneFlowManager"画面现在归我管"——
            //   演出期间它会驳回别人的切场景请求（否则白闪上会再叠一层黑幕、两个 LoadSceneAsync 打架）。
            //   ★ `BeginTakeover` 是 SceneFlowManager 类上的方法（没放进接口，因为没别人要读它）⇒ 这里要转型。
            //   ⚠️ 反向不用担心：转场期间 SceneFlowManager 的遮罩会挡住所有 UI 点击，
            //     所以"转场中事件牌触发本演出"这种情况点不出来。
            if (Services.Director is SceneFlowManager flow) flow.BeginTakeover();
            else if (_log) Debug.LogWarning("[转场] 没有 SceneFlowManager（Services.Director 是空的）⇒ 演出期间没人拦切场景请求。");

            if (_cameraMove == null) _cameraMove = FindObjectOfType<CameraMoveDriver>();
            if (_cabinShake == null) _cabinShake = FindObjectOfType<CabinShakeDriver>();
            if (_camera == null) _camera = Camera.main;
            if (_ambience == null) _ambience = FindObjectOfType<IntroAmbienceDriver>();

#if UNITY_EDITOR
            PrintPlanProblems();
#endif

            _playing = true;
            _phase = Phase.Playing;
            _elapsed = 0f;
            _flashAlpha = 0f;

            // ★ ⑨ 环境音退场：**先抄底样再写**。这一刻 k 还是 0 ⇒ 抄到的就是他手摆在场景里的音量/闷度。
            if (_ambience != null) _ambience.Begin();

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
                CaptureBlizzardRateBases();              // ★ 先抄基准，必须早于任何写入（抄到的是他自己摆的 200 / 45）
                WriteRate(_flakes, _flakeRateBaseOk, _flakeRateBase, _flakesFromScene ? 1f : 0f);
                WriteRate(_mists, _mistRateBaseOk, _mistRateBase, _mistsFromScene ? 1f : 0f);
                RaiseMaxParticles(_flakes, _boost);      // 池子不够大 ⇒ Unity 会停发成锯齿，这里自动放大
                RaiseMaxParticles(_mists, _boost);
                if (_log) Debug.Log("[转场] 门外暴风雪用**场景里现成的那两套**（"
                    + (_flakes != null ? _flakes.name : "—") + " / " + (_mists != null ? _mists.name : "—")
                    + "），发射率 " + RateText(_flakes, _flakeRateBaseOk, _flakeRateBase, _boost)
                    + " —— ★ 面板 Emission ▸ Rate over Time 那格里紧挨着的小格子是**乘数**，"
                    + "脚本不写它了；要看「每秒到底多少颗」就看下面这三行体检：");
#if UNITY_EDITOR
                Debug.Log("[转场·体检] 雪片 " + RateProbe(_flakes)
                    + "\n[转场·体检] 雾片 " + RateProbe(_mists)
                    + "\n[转场·体检] 糊脸雪 " + RateProbe(_faceSnow));
#endif
            }

            SceneryScroller.GlobalSpeedFactor = 1f;   // 撤销上一次演出留下的"停住"

            // ★ ⑧ 糊脸雪归零：它和场景里那两套"环境雪"不一样 —— 它不是开场就有的，是**只在最后一拍出现**的，
            //   所以演出开始时必须停干净并清空（否则上一遍留下的白斑会糊在镜头上，一点开演就是花的）。
            // ★★ 顺序要紧：**先按峰值算池子、再归零** —— 改成写绝对值之后，归零会把 Rate 真的写成 0，
            //   那之后再调 RaiseMaxParticles 就读到 0、直接早退（池子永远不够大 = 糊到最密时被切成一波一波）。
            CaptureFaceRateBase();                        // 抄基准也要早于归零
            if (_faceSnow != null)
            {
                RaiseMaxParticles(_faceSnow, _facePeak);   // 池子按峰值算够，免得糊到最密时被 Unity 掐成"一波一波"
                _faceSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            ApplyFaceSnow(0f);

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

            if (_nextSceneId == GameSceneId.Boot)
            {
                _phase = Phase.White;
                if (_log) Debug.Log("[转场] 「下一个场景」没填（还是 Boot）⇒ 就停在白屏上（调试试用）。验完请在 Inspector 里选一个场景。");
                return;
            }

            // ★★ 2026-10-12 收敛：不再自己 LoadSceneAsync —— 交棒给 SceneFlowManager。
            //   它负责：加载 Unity 场景 + `GameManager.SetScene` 记账 + 广播 `SceneChanged`。
            //   ★ 白幕：本组件那层白闪已经盖满，Director 的"淡出"藏在它底下（看不见），
            //     加载完在新场景上做"淡入"（白 → 透明）—— 正好接上"白光退去、新场景开幕"。
            var director = Services.Director;
            if (director == null)
            {
                _phase = Phase.White;
                Debug.LogError("[转场] 没有 SceneFlowManager（Services.Director 是空的）⇒ 切不了场景，停在白屏上。");
                return;
            }

            //   ⚠️ 顺序不能反：先摘牌（把画面还给 SceneFlowManager）再交棒，
            //     否则会被它当成"有人在接管画面"驳回 —— 它只看自己那个 `_takeover` 标记。
            //     和 `Play()` 里一样：`EndTakeover` 是 SceneFlowManager **类上**的方法
            //     （没放进 ICameraDirector，因为没有外部读者）⇒ 这里必须转型。
            if (director is SceneFlowManager flow) flow.EndTakeover();

            director.RequestSwitch(_nextSceneId, Color.white);
            if (_log) Debug.Log($"[转场] 已把切场景交给 SceneFlowManager：{_nextSceneId}（白幕，加载完由它淡入）");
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
            // ★ 写**绝对值**（面板上看得见真实发射率）；运行时现造的那两套没有基准 ⇒ 自动退回写乘数。
            WriteRate(_flakes, _flakeRateBaseOk, _flakeRateBase, _flakesFromScene ? sceneMult : k);
            WriteRate(_mists, _mistRateBaseOk, _mistRateBase, _mistsFromScene ? sceneMult : k);
        }

        /// <summary>把一套粒子的发射率写成"倍率"（1 = 它自己在场景里摆的那个 Rate over Time）。
        /// ★ 只在**还没抄到基准**（编辑期预览 / 曲线模式 / 运行时现造的那两套）时用；Play 里一律走 `WriteRate`。</summary>
        private static void WriteEmission(ParticleSystem ps, float mult)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule e = ps.emission;
            // ★★★ Constant / TwoConstants 模式下**绝不能写乘数** —— 它就是发射率本身（见 WriteRate 的第三课）。
            //     这条路只在**编辑期预览 / 右键菜单**里走：拿当前值当基准现算一份（调用点传的都是 1 倍 ⇒ 不会累积）。
            ParticleSystem.MinMaxCurve current = e.rateOverTime;
            ParticleSystem.MinMaxCurve scaled;
            if (TryScaleRate(current, mult, out scaled))
                e.rateOverTime = scaled;
            else
                e.rateOverTimeMultiplier = mult;   // 曲线模式：乘数语义成立（它是曲线外挂的倍率）
            if (mult > 0f && !ps.isPlaying) ps.Play();
        }

        // =====================================================================
        //  ★★★ 发射率：只写 `rateOverTime`（绝对值），**乘数那一格永远不碰**
        //      （2026-10-10 由用户亲手做的对照实验定案）
        //  事故链：① 旧代码写 `rateOverTimeMultiplier = 3` ⇒ 他在面板上看到 200 变成 3，原话
        //            「我还能骗你不成……要不然就是你在乘的时候根本没有考虑到200」——**他是对的**：
        //            Constant 模式下那一格和「发射率那个数」是**同一块存储** ⇒ 发射率真的变成 3/秒。
        //          ② 我改成「写绝对值」，却又在写完补了一句 `rateOverTimeMultiplier = 1f;` ⇒ 又砸回 1/秒
        //            （他截图里那个「1」就是它）⇒ 他说的「几乎没有」是实况，不是错觉，也不是标定问题。
        //          ③ 他自己做实验：**删掉那一句 ⇒ 粒子从 200 一路涨到 12,000；加回来 ⇒ 恒定 1**。
        //  做法：演出开始时把每套粒子**自己的** Rate over Time 抄成「底样」，之后每帧只写
        //        `rateOverTime = 底样 × 倍率`。乘数那一格**不读、不写、不折算**（新建的曲线它读出来是 0，
        //        写它等于直接改发射率）⇒ 面板那个数就是真实发射率（200 × `_boost`）。
        //  兜底：曲线模式读不出单个基准数 ⇒ 退回写乘数（那种模式下乘数才是「曲线外挂的倍率」，语义成立）。
        //  复原：这些写入只发生在 Play 里，**退出 Play 会自动变回场景里存的值**（200 一直还在场景里）。
        // =====================================================================
        private ParticleSystem.MinMaxCurve _flakeRateBase, _mistRateBase, _faceRateBase;
        private bool _flakeRateBaseOk, _mistRateBaseOk, _faceRateBaseOk;

        /// <summary>抄下门外暴风雪那两套粒子各自的发射率当基准（只抄一次，抄到就不动）。</summary>
        private void CaptureBlizzardRateBases()
        {
            if (_flakeRateBaseOk || _mistRateBaseOk) return;   // Play 里第二次触发时不许再抄（那时写的已是放大值）
            // ★ 编辑模式右键菜单进来时，运行时字段 `_flakes/_mists` 还是空的 ⇒ 直接看场景里接的那两个槽。
            ParticleSystem f = _flakes != null ? _flakes : _flakeSystem;
            ParticleSystem m = _mists != null ? _mists : _mistSystem;
            _flakeRateBaseOk = TryReadRate(f, out _flakeRateBase);
            _mistRateBaseOk = TryReadRate(m, out _mistRateBase);
        }

        /// <summary>抄下糊脸雪自己的发射率当基准（必须早于任何一次归零写入）。</summary>
        private void CaptureFaceRateBase()
        {
            if (_faceRateBaseOk) return;
            _faceRateBaseOk = TryReadRate(_faceSnow, out _faceRateBase);
        }

        /// <summary>改过粒子的 Rate 之后想让它重新当基准：右键组件 ⋮ 点这一条。</summary>
        [ContextMenu("重抄「发射率基准」（改过粒子 Rate 之后点一下）")]
        public void RecaptureRateBases()
        {
            _flakeRateBaseOk = _mistRateBaseOk = _faceRateBaseOk = false;
            CaptureBlizzardRateBases();
            CaptureFaceRateBase();
            Debug.Log("[转场] 发射率基准已重抄：" + RateText(_flakes, _flakeRateBaseOk, _flakeRateBase, 1f)
                + " ／ " + RateText(_mists, _mistRateBaseOk, _mistRateBase, 1f)
                + " ／ 糊脸雪 " + RateText(_faceSnow, _faceRateBaseOk, _faceRateBase, 1f));
        }

        private static bool TryReadRate(ParticleSystem ps, out ParticleSystem.MinMaxCurve baseRate)
        {
            baseRate = default(ParticleSystem.MinMaxCurve);
            if (ps == null) return false;
            ParticleSystem.EmissionModule e = ps.emission;
            // ★★★ 2026-10-10 第三课：**不要去折算 `rateOverTimeMultiplier`**。
            //    Constant 模式下那一格和"发射率那个数"共用同一块存储，行为不可靠：
            //      · 场景里没被脚本碰过时它读出 1（看着像"纯乘数"）；
            //      · 一旦脚本刚写过 `rateOverTime = new MinMaxCurve(x)`，它读出 **0**（新构造的曲线没带乘数）；
            //      · 而写它 = 把发射率直接改成那个数（用户实测：加回那句归 1 ⇒ 发射率恒为 1）。
            //    ⇒ 只读能确定的常数（Constant 用 `constant`、TwoConstants 用 min/max），乘数一概不碰、也不折算。
            ParticleSystem.MinMaxCurve m = e.rateOverTime;
            if (m.mode == ParticleSystemCurveMode.Constant || m.mode == ParticleSystemCurveMode.TwoConstants)
            { baseRate = m; return true; }
            return false;   // 曲线模式：读不出单个基准数 ⇒ 不碰绝对值
        }

        private static bool TryScaleRate(ParticleSystem.MinMaxCurve b, float m,
                                         out ParticleSystem.MinMaxCurve scaled)
        {
            switch (b.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    scaled = new ParticleSystem.MinMaxCurve(Mathf.Max(0f, b.constant * m));
                    return true;
                case ParticleSystemCurveMode.TwoConstants:
                    scaled = new ParticleSystem.MinMaxCurve(Mathf.Max(0f, b.constantMin * m),
                                                            Mathf.Max(0f, b.constantMax * m));
                    return true;
                default:
                    scaled = b;
                    return false;
            }
        }

        /// <summary>
        /// 写发射率：有基准就写**绝对值**（= 基准 × 倍率）；没基准（曲线模式）才退回写乘数。
        /// ★ `RaiseMaxParticles` 读的是 `rateOverTime.constantMax` ⇒ 写绝对值之后它算出来的池子才准，
        ///   但**必须在"归零"之前调它**（归零后它读到 0，会直接早退）。
        /// ★★ **乘数那一格一个字节都不写** —— 见下面 `WriteRate` 里的第三课（Constant 模式下它就是发射率本身）。
        /// </summary>
        private static void WriteRate(ParticleSystem ps, bool hasBase, ParticleSystem.MinMaxCurve baseRate, float mult)
        {
            if (ps == null) return;
            mult = Mathf.Max(0f, mult);
            ParticleSystem.EmissionModule e = ps.emission;
            ParticleSystem.MinMaxCurve scaled;
            if (hasBase && TryScaleRate(baseRate, mult, out scaled))
            {
                e.rateOverTime = scaled;
                // ★★★ 2026-10-10 第三课 —— **Constant 模式下 `rateOverTimeMultiplier` 就是"发射率那个数"本身**
                //    用户亲手做的对照实验：删掉这里原先那句 `e.rateOverTimeMultiplier = 1f;`
                //    ⇒ 粒子立刻从 200 一路涨到 12,000；把那句加回来 ⇒ **恒定 1**。
                //    结论：这两者共用同一块存储 —— **写乘数 = 把发射率直接改成那个数**。
                //    （所以老代码写 3 时，发射率是真的变成 3/秒 ⇒ 他说的「几乎没有」完全属实；
                //      而我"改成写绝对值"之后又补了这句归 1 ⇒ 又把它砸回 1/秒，等于没修。）
                //    铁律：**只写 `rateOverTime`，乘数那一格永远一个字节都不碰**；
                //    要"倍率"就自己乘进曲线里再写（`TryScaleRate` 就是这么干的）。
            }
            else
            {
                e.rateOverTimeMultiplier = mult;
            }
            if (mult > 0f && !ps.isPlaying) ps.Play();
        }

        /// <summary>给日志/面板用："200/s → 600/s"（写绝对值之后，面板显示的就是这两个数）。</summary>
        private static string RateText(ParticleSystem ps, bool hasBase, ParticleSystem.MinMaxCurve baseRate, float mult)
        {
            if (ps == null) return "—";
            if (hasBase)
                return Mathf.RoundToInt(RateValue(baseRate)) + "/s → "
                     + Mathf.RoundToInt(Mathf.Max(0f, RateValue(baseRate) * mult)) + "/s";
            return "×" + mult + "（曲线模式：面板显示的是乘数，真实值 = 曲线 × " + mult + "）";
        }

        /// <summary>从一条 MinMaxCurve 里取"每秒多少颗"的那一侧。
        /// ★ 千万别只认 `constantMax`：Constant 模式下真正存值的是 `constant`
        ///   （面板上那个 200 就是它），`constantMax` 是 TwoConstants 模式才用的 ⇒ 只读它会读到 0。</summary>
        private static float RateValue(ParticleSystem.MinMaxCurve m)
        {
            if (m.mode == ParticleSystemCurveMode.Constant) return m.constant;
            if (m.mode == ParticleSystemCurveMode.TwoConstants) return m.constantMax;
            return 0f;
        }

        /// <summary>
        /// ★ 体检：把「面板上那个数到底等于每秒多少颗」直接算出来打给人看。
        ///   为什么要它（2026-10-10 教训）：面板 `Rate over Time` 那行紧挨着一个**乘数格**，
        ///   光看面板/截图分不清那个「1」是发射率还是乘数（旧代码写乘数 3、新代码写 1，
        ///   用户看到的都是那一格）⇒ 从此**以这一行 Console 为准**。
        /// </summary>
#if UNITY_EDITOR
        public static string RateProbe(ParticleSystem ps)
        {
            if (ps == null) return "（槽位是空的）";
            ParticleSystem.EmissionModule e = ps.emission;
            ParticleSystem.MinMaxCurve m = e.rateOverTime;
            float k = e.rateOverTimeMultiplier;
            string head = ps.name + "：模式 " + m.mode
                        + "，Rate over Time = " + RateValue(m) + "，乘数 = " + k;
            if (m.mode == ParticleSystemCurveMode.Constant || m.mode == ParticleSystemCurveMode.TwoConstants)
                return head + " ⇒ 每秒 " + Mathf.RoundToInt(RateValue(m) * k) + " 颗"
                     + "（现在活着 " + ps.particleCount + " 颗，池子 " + ps.main.maxParticles + "）";
            return head + " ⇒ 曲线模式（每秒 = 曲线 × " + k + "，读不出单一数）"
                 + "（现在活着 " + ps.particleCount + " 颗）";
        }

        [ContextMenu("体检：门外暴风雪现在每秒多少颗")]
        public void ProbeRates()
        {
            ParticleSystem f = _flakes != null ? _flakes : _flakeSystem;
            ParticleSystem m = _mists != null ? _mists : _mistSystem;
            Debug.Log("[转场·体检] 雪片 " + RateProbe(f)
                + "\n[转场·体检] 雾片 " + RateProbe(m)
                + "\n[转场·体检] 糊脸雪 " + RateProbe(_faceSnow)
                + "\n[转场·体检] ★ 只有这一行算数：面板 Emission 里紧挨着发射率数字的那个**小格子是乘数**，"
                + "它不是我写出来的发射率（旧代码往那格写 3、现在一个字节都不写）。");
        }

        /// <summary>
        /// 同屏粒子数 ≈ 发射率 × 寿命，必须 ≤ Max Particles，否则 Unity 会停发 ⇒ 画面出现"一波一波 + 中间真空"。
        /// 倍率一放大就得跟着放大池子。★ 曲线模式读不到常数就跳过（宁可不放大，也不瞎放大）。
        /// </summary>
#endif
        private static void RaiseMaxParticles(ParticleSystem ps, float mult)
        {
            if (ps == null) return;
            var main = ps.main;
            float rate = RateValue(ps.emission.rateOverTime);   // ★ 用 RateValue：Constant 模式下值存在 constant 里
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
            // （这里原本还有一拍「⑧ 镜头结霜」的整屏贴图，2026-10-10 按用户
            //   「算了，去掉 forzen texture 吧，感觉还是好奇怪」砍掉了 ⇒ ⑧ 只剩**糊脸雪**那一层，
            //   它是在相机的粒子系统上、不在这里画。恢复办法见文件上方那段注释。）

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
            string nxt = _nextSceneId == GameSceneId.Boot ? "下一个场景：没填（会停在白屏）" : "下一个场景：" + _nextSceneId;
            string st = _playing ? ("演出中 " + _elapsed.ToString("0.00") + "s（白闪 " + _flashAlpha.ToString("0.00") + "）") : "待命";
            return "转场：" + tl + " ｜ " + nxt + " ｜ " + st;
        }

#if UNITY_EDITOR
        private void PrintPlanProblems()
        {
            // ★ 验的是**这个物体上真实生效的那套数**（Inspector 可能被改过），
            //   并且把 Timeline 的**真实时长**填进 clipSeconds —— 这样"白闪会不会晚于片尾"是真判据，
            //   而不是只验一遍出厂常数。
            OutroTransitionPlan.Values v = CurrentValues();
            var problems = OutroTransitionPlan.Validate(v);
            for (int i = 0; i < problems.Count; i++) Debug.LogWarning("[转场] 时间表有问题：" + problems[i]);
        }

#endif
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

#if UNITY_EDITOR
        [ContextMenu("打印状态")]
        private void MenuPrint() { Debug.Log("[转场] " + OneLine()); }
#endif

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
#if UNITY_EDITOR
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
#endif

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

            // ★ ⑧ 糊脸雪：主相机下面如果是**唯一**一套粒子，就认领它（多套就不猜，免得认错）。
            if (_faceSnow == null && _camera != null)
            {
                ParticleSystem[] underCam = _camera.GetComponentsInChildren<ParticleSystem>();
                if (underCam.Length == 1) { _faceSnow = underCam[0]; filled++; }
                else if (underCam.Length > 1)
                    Debug.Log("[转场] 主相机下面有 " + underCam.Length + " 套粒子 ⇒ 不敢替你猜，请手拖「⑧ 糊脸层 → 糊脸雪」。");
            }

            // ★ ⑨ 环境音退场：场景里**唯一**一个就认领（多过就不猜，免得认错）。
            if (_ambience == null)
            {
                IntroAmbienceDriver[] ambs = FindObjectsOfType<IntroAmbienceDriver>();
                if (ambs.Length == 1) { _ambience = ambs[0]; filled++; }
                else if (ambs.Length > 1)
                    Debug.Log("[转场] 场景里有 " + ambs.Length + " 个 IntroAmbienceDriver ⇒ 不敢替你猜，请手拖「⑨ 环境音退场」。");
            }

            Debug.Log("[转场] 自动填引用：填了 " + filled + " 项。- Timeline " + (_timeline != null ? "OK" : "缺")
                + " ｜ 运镜 " + (_cameraMove != null ? "OK" : "缺")
                + " ｜ 车晃 " + (_cabinShake != null ? "OK" : "缺")
                + " ｜ 相机 " + (_camera != null ? "OK" : "缺")
                + " ｜ 雾驱动 " + (_lighting != null ? "OK" : "缺")
                + " ｜ 景深盘 " + (_dofVolume != null ? "OK" : "缺")
                + " ｜ bloom盘 " + (_bloomVolume != null ? "OK" : "缺")
                + " ｜ 环境音 " + (_ambience != null ? "OK" : "缺（留空也行，就是不退场）"));
            if (_snowMaterial == null || _mistMaterial == null)
                Debug.LogWarning("[转场] 雪片/雾片材质还空着：这两项要你手拖（`Assets/Materials/Intro/Snow_Particle.mat` 与 `Steam.mat`），留空粒子会是默认材质。");
            if (_splatMaterial == null)
                Debug.LogWarning("[转场] ⑧ 糊脸雪的材质空着：拖 `Assets/Materials/Intro/Snow_Splat.mat` 进来（留空的话粒子会是默认方块，很丑）。");
            if (_timeline == null)
                Debug.LogWarning("[转场] 这个物体上没有 PlayableDirector：先把 `DoorIntro` 拖到 Timeline 字段，或者把本脚本挂到已经绑了 Timeline 的那个物体上。");
        }
    }
}
