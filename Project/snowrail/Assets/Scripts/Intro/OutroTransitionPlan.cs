// =============================================================================
//  OutroTransitionPlan.cs —— ★【转场·下车探险】的时间表 + 几何（一份**纯数据**，谁都不许抄第二遍）
//  归属：Scripts/Intro/
//
//  用户 2026-10-07 原话（这一整段要演的东西）：
//    「到时候转场是我们的摄像机先模拟走路到门口，然后掀开门帘，然后按下把手，
//      然后往前推门顺势向右拉，然后被雪糊脸」
//
//  ---------------------------------------------------------------------------
//  ★ 为什么单独一个文件
//    运行时脚本（IntroOutroDirector）要用这套数，离线断言（check-start-screen.ps1 的 Stage 4）
//    也要用同一套数。数字抄两遍 = 迟早对不上，而且对不上时**两边都"看着对"**。
//
//  ★ 为什么校验写成 Validate(Values) 而不是一堆 if 常量
//    第一版是「拿常量互相比较」，编译器直接把条件**常量折叠**成死代码（CS0162 × 10）——
//    也就是说那些检查写是写了，**永远不会触发**（"看着有守门，其实门是画的"）。
//    现在改成：常量装进一个 Values 结构体，校验函数只读结构体的字段。
//    好处有两个：① 分支是活的；② 运行时脚本可以把**它在 Inspector 里被改过的值**、
//    以及**Timeline 的真实时长**填进去一起校验（不是只验那套出厂常数）。
//
//  ★ 四个管事人（别让两个人抢同一份数据）
//      ① 相机 / 帘子 / 门        → Timeline 上三条轨（时机就是下面这几个数）
//      ② 门外的雪 + 雾           → IntroOutroDirector 在运行时现造
//      ③ 全屏白闪（兼切场景遮罩）→ IntroOutroDirector 用 OnGUI 画
//      ④ 切下一个场景            → SceneManager.LoadSceneAsync
//
//  ★★ 全篇最要命的一条约束：**白闪盖满的时刻必须早于 Timeline 结束的时刻**
//     PlayableDirector 的 Wrap Mode = None ⇒ 播到片尾它就停，一停相机/门/帘子就**当场跳回**
//     转场前的姿态。那一下唯一的遮罩就是白闪 —— 所以白闪必须在那之前已经是不透明的。
//     这条由 Validate() 的 WhiteMargin 守着。
//
//  ★ 几何口径（世界坐标，全部实测自场景，不是猜的）
//       门帘平面 / 门洞所在的世界 X = 1.082
//       门洞：世界 Z 1.850~2.776（宽 0.926）、Y 0.000~2.000（高 2.000）⇒ 中心 (1.082, 1.000, 2.313)
//       相机父级 CabinShake 世界位置 (0.578, 1.710, -3.792)，旋转 = 单位、缩放 = 1
//         ⇒ 相机 local = 世界 − 这个偏移量（父链上没有旋转/缩放，这条换算才敢用）
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Intro
{
    public static class OutroTransitionPlan
    {
        // ---------------------------------------------------------------------
        //  时间表（秒；0 = Timeline 开始播）
        // ---------------------------------------------------------------------
        /// <summary>走到门口站定用多少秒（相机 clip 里 0 → 这个数）。</summary>
        public const float WalkSeconds = 2.60f;

        /// <summary>掀门帘那一拍什么时候开始（Timeline 上帘轨的起点）。</summary>
        public const float CurtainStart = 2.60f;

        /// <summary>按把手 / 推门那一拍（Timeline 上门轨的起点）。</summary>
        public const float DoorStart = 3.60f;

        /// <summary>门滑到位（= DoorStart + 2.0s，就是 DoorOpen_v1 的长度）。</summary>
        public const float DoorEnd = 5.60f;

        /// <summary>门外暴风雪从这一刻开始灌进来（门已经开了个缝）。</summary>
        public const float BlizzardAt = 4.20f;

        /// <summary>雪淡入用多久（0 → 满）。</summary>
        public const float BlizzardFadeSeconds = 0.35f;

        /// <summary>白闪开始（此刻画面还全看得见，只是开始泛白）。
        /// ★ 2026-10-09 由 7.00 挪到 10.60 = 出门走到位那一刻；
        /// ★ 2026-10-10 跟他的场景对齐到 **8.00**（他把片尾剪短、白闪提前，说「闪白这个不用调」）——
        ///   计划表必须反映**盘上真实在跑的那套数**，否则 Stage 4 的"两处必须一样长"会一直红。
        ///   他现在场景里填的就是 8.00（实测 `_flashStart: 8`）。</summary>
        public const float FlashStart = 8.00f;

        /// <summary>白闪从 0 到 1 用多久。★ 2026-10-10 跟他的场景对齐：1.30 → 1.60（实测 `_flashSeconds: 1.6`）。</summary>
        public const float FlashSeconds = 1.60f;

        /// <summary>白闪盖满之后再多停一拍，然后才切场景（留一口气，别切得太急）。</summary>
        public const float HoldWhiteSeconds = 0.30f;

        /// <summary>相机 clip 的长度 = Timeline 的总长（★ 相机 clip 必须正好是这个长度）。
        /// ★ 2026-10-09 由 8.60 加到 12.20（多出来的两秒 = 出门走进雪里那段）；
        /// ★ 2026-10-10 他在 Unity 里**自己把片尾剪短了**（`m_StopTime: 11.133333`，末帧姿态没动、
        ///   剪掉的是末段"站在雪里"的那一拍）⇒ 计划表跟到 **11.1333**。
        ///   这一条就是被他这次编辑触发的红灯抓出来的（Stage 4：clip 11.13s / 计划 12.20s）。
        ///   以后改 clip 长度：要么改回 12.20，要么把这里一起改 —— 两处必须一样长。</summary>
        public const float ClipSeconds = 11.1333f;

        /// <summary>相机 clip 里"推门后往里迈一步"的结束时刻（相机 clip 内部的时间表）。</summary>
        public const float StepInEnd = 5.60f;

        // ---------------------------------------------------------------------
        //  几何（米；世界坐标）
        // ---------------------------------------------------------------------
        /// <summary>门帘平面 / 门洞所在的世界 X。</summary>
        public const float CurtainPlaneX = 1.082f;
        /// <summary>门洞中心的世界 Z（门洞 Z 1.850~2.776）。</summary>
        public const float DoorCenterZ = 2.313f;
        /// <summary>门洞宽（米）。</summary>
        public const float DoorWidth = 0.926f;
        /// <summary>门洞高（米）。</summary>
        public const float DoorHeight = 2.000f;
        /// <summary>门洞底的世界 Y（门洞 Y 0.000~2.000）。</summary>
        public const float DoorBottomY = 0.000f;
        /// <summary>站着时的视线高度（米）。</summary>
        public const float EyeHeight = 1.600f;
        /// <summary>推门前站在门外多远（米）。★ 2026-10-08 由 1.00 收到 0.90；★ 2026-10-09 再收到 0.70（用户仍报"离门太远"）。</summary>
        public const float StandBackMeters = 0.70f;
        /// <summary>推开门后往门里迈到离门口多近（米）—— 就是"被雪糊脸"的位置。★ 由 0.55 → 0.42 → 0.36。下限 = 近裁剪面 0.30 + 0.05 余量（想再贴必须先降相机 Near）。</summary>
        public const float StepInMeters = 0.36f;
        /// <summary>★ 2026-10-09 新增：「抬头看完雪之后还要往前走一段，边走边被暴风雪糊脸」⇒ 从 stepInMeters 的位置再往门外走这么多米（0.90 ⇒ 末帧在门帘外 0.54 m、正好钻进门外那套暴风雪的粒子盒里）。</summary>
        public const float WalkOutMeters = 0.90f;
        /// <summary>出门那一段的起止时刻（秒）：起身抬脚 / 站到雪里（= 白闪开始）。</summary>
        public const float WalkOutStart = 8.60f;
        public const float WalkOutEnd = 10.60f;
        /// <summary>相机近裁剪面（米）。比它近的东西会被裁掉 ⇒ 站位不能比它更贴门帘。</summary>
        public const float NearClipHint = 0.30f;
        /// <summary>相机父级 CabinShake 的世界 X（局部 = 世界 − 它；父链无旋转/缩放，所以只减不平移）。</summary>
        public const float RigWorldX = 0.578f;
        /// <summary>相机父级 CabinShake 的世界 Y。</summary>
        public const float RigWorldY = 1.710f;
        /// <summary>相机父级 CabinShake 的世界 Z。</summary>
        public const float RigWorldZ = -3.792f;

        // ---------------------------------------------------------------------
        //  相机 clip 的两端（★ 生成器 gen-camera-clip.js 和门禁对账用的就是这几个数）
        //   首帧必须**正好**等于「开场运镜」的终点姿态（CameraMoveDriver 的 _endLocal*），
        //   否则玩家从沙盘视角切进转场时会看到跳一下。
        // ---------------------------------------------------------------------
        /// <summary>相机 clip 首帧（相对 CabinShake 的局部坐标）= 运镜终点。</summary>
        public const float CamStartLocalX = -1.080f;
        public const float CamStartLocalY = -0.110f;
        public const float CamStartLocalZ = 2.960f;
        /// <summary>相机 clip 首帧欧拉角（75, -90, 0 = 俯视沙盘）。</summary>
        public const float CamStartEulerX = 75f;
        public const float CamStartEulerY = -90f;
        public const float CamStartEulerZ = 0f;
        /// <summary>相机 clip 末帧局部 X = 站在离门帘 stepInMeters 的位置，**再走出去 walkOutMeters**（所以末帧在门帘外面）。</summary>
        public static float CamEndLocalX { get { return (CurtainPlaneX - StepInMeters + WalkOutMeters) - RigWorldX; } }
        /// <summary>相机 clip 末帧局部 Y = 视线高度。</summary>
        public static float CamEndLocalY { get { return EyeHeight - RigWorldY; } }
        /// <summary>相机 clip 末帧局部 Z = 正对门洞中心。</summary>
        public static float CamEndLocalZ { get { return DoorCenterZ - RigWorldZ; } }
        /// <summary>相机 clip 末帧欧拉角（3, 90, 0 = 微微仰头、面朝门）。</summary>
        public const float CamEndEulerX = 3f;
        public const float CamEndEulerY = 90f;
        public const float CamEndEulerZ = 0f;

        // ---------------------------------------------------------------------
        //  一整套可校验的值（常量装进来 + 运行时可覆盖）
        // ---------------------------------------------------------------------
        public struct Values
        {
            public float walkSeconds, curtainStart, doorStart, doorEnd;
            public float blizzardAt, flashStart, flashSeconds, holdWhiteSeconds, clipSeconds;
            public float standBackMeters, stepInMeters, eyeHeight;
            public float walkOutMeters, walkOutStart, walkOutEnd;

            /// <summary>白闪盖满的时刻 = flashStart + flashSeconds。</summary>
            public float FlashFull { get { return flashStart + flashSeconds; } }
            /// <summary>真正去 LoadSceneAsync 的时刻。</summary>
            public float LoadAt { get { return FlashFull + holdWhiteSeconds; } }
            /// <summary>白闪盖满之后、Timeline 结束之前还剩多少秒（要 > 0，否则会看见相机跳回去）。</summary>
            public float WhiteMargin { get { return clipSeconds - FlashFull; } }
        }

        /// <summary>出厂的那一套（= 上面那些常量）。</summary>
        public static Values DefaultValues
        {
            get
            {
                var v = new Values();
                v.walkSeconds = WalkSeconds;
                v.curtainStart = CurtainStart;
                v.doorStart = DoorStart;
                v.doorEnd = DoorEnd;
                v.blizzardAt = BlizzardAt;
                v.flashStart = FlashStart;
                v.flashSeconds = FlashSeconds;
                v.holdWhiteSeconds = HoldWhiteSeconds;
                v.clipSeconds = ClipSeconds;
                v.standBackMeters = StandBackMeters;
                v.stepInMeters = StepInMeters;
                v.eyeHeight = EyeHeight;
                v.walkOutMeters = WalkOutMeters;
                v.walkOutStart = WalkOutStart;
                v.walkOutEnd = WalkOutEnd;
                return v;
            }
        }

        /// <summary>出厂值的校验结果（断言用）。</summary>
#if UNITY_EDITOR
        public static List<string> Validate() { return Validate(DefaultValues); }

        // ---------------------------------------------------------------------
        //  校验：把所有"一看就知道会穿帮"的组合挑出来
        //  ★ 返回空 List = 没问题。
        // ---------------------------------------------------------------------
        public static List<string> Validate(Values v)
        {
            var p = new List<string>();

            if (v.walkSeconds <= 0.2f)
                p.Add("走到门口的时间太短：walkSeconds 必须 > 0.2s（现在是 " + v.walkSeconds + "s）");

            if (v.curtainStart < v.walkSeconds - 1e-4f)
                p.Add("帘子比人先动：curtainStart(" + v.curtainStart + "s) 必须 >= walkSeconds(" + v.walkSeconds
                      + "s) —— 人还没走到门口就掀帘，那只手是空的");

            if (v.doorStart < v.curtainStart - 1e-4f)
                p.Add("门比帘子先开：doorStart(" + v.doorStart + "s) 必须 >= curtainStart(" + v.curtainStart
                      + "s) —— 顺序是「先掀帘 → 再按把手 → 再推门」");

            if (v.doorEnd <= v.doorStart)
                p.Add("门根本没动：doorEnd 必须 > doorStart");

            if (v.blizzardAt < v.doorStart - 1e-4f)
                p.Add("雪比门还先来：blizzardAt(" + v.blizzardAt + "s) 必须 >= doorStart(" + v.doorStart
                      + "s) —— 雪是从门口灌进来的，门没开就没有雪");

            if (v.flashStart <= v.blizzardAt + 0.15f)
                p.Add("雪糊脸的时间太短：flashStart(" + v.flashStart + "s) 至少要比 blizzardAt(" + v.blizzardAt
                      + "s) 晚 0.15s，否则玩家还没看清雪就白屏了");

            if (v.WhiteMargin < 0.10f)
                p.Add("★ 白闪盖满的时刻(" + v.FlashFull + "s) 离 Timeline 结束(" + v.clipSeconds
                      + "s) 只剩 " + v.WhiteMargin + "s（要 >= 0.10s）。Timeline 一结束，相机/门/帘子会当场跳回转场前的样子，"
                      + "白闪必须在那之前就已经盖满。修法：flashSeconds 调小、flashStart 提前，或把相机 clip 拉长");

            if (v.holdWhiteSeconds < 0f)
                p.Add("holdWhiteSeconds 不能是负数");

            if (v.stepInMeters < NearClipHint + 0.05f)
                p.Add("★ 站得太贴门帘（" + v.stepInMeters + " m）：相机近裁剪面是 " + NearClipHint
                      + " m，门帘会被裁掉一大块甚至整片消失。建议 >= " + (NearClipHint + 0.15f) + " m");

            if (v.standBackMeters <= v.stepInMeters + 0.05f)
                p.Add("standBackMeters(" + v.standBackMeters + " m) 必须比 stepInMeters(" + v.stepInMeters
                      + " m) 大至少 0.05 m —— 否则「先站远、再往里迈一步」就没有位移了");

            if (v.eyeHeight < 1.2f || v.eyeHeight > 1.9f)
                p.Add("视线高度 " + v.eyeHeight + " m 不像人站的（合理范围 1.2~1.9 m）");

            if (v.clipSeconds <= 0.5f)
                p.Add("相机 clip 长度 clipSeconds 必须 > 0.5s（现在是 " + v.clipSeconds + "s）");

            // ★ 2026-10-09 新增：第四段「出门走进雪里」的三条
            if (v.walkOutMeters > 0.01f && v.walkOutMeters <= v.stepInMeters)
                p.Add("★ 出门那一段只走了 " + v.walkOutMeters + " m，比「往里迈」的 " + v.stepInMeters
                      + " m 还短 ⇒ 人还卡在门框上、根本没走出去（要 > stepInMeters 才算站到门外）");

            if (v.walkOutMeters > 0.01f && v.walkOutStart < v.doorEnd - 1e-4f)
                p.Add("门还没滑完人就往外走了：walkOutStart(" + v.walkOutStart + "s) 必须 >= doorEnd(" + v.doorEnd
                      + "s) —— 否则像是从还没开够的门缝里挤出去");

            if (v.walkOutEnd > v.clipSeconds + 1e-4f)
                p.Add("出门那段结束得比 clip 还晚：walkOutEnd(" + v.walkOutEnd + "s) 必须 <= clipSeconds(" + v.clipSeconds
                      + "s)，否则最后那一步没演完就切场景了");

            return p;
        }

        // ---------------------------------------------------------------------
#endif
        //  曲线（纯函数 —— 运行时和断言共用同一份）
        // ---------------------------------------------------------------------
        /// <summary>
        /// 白闪的不透明度：0 = 全透明（看得见画面），1 = 全白（什么都不透）。
        /// 用 smoothstep（慢起慢收），不是线性 —— 线性的话"白起来/白下去"都会显得很生硬。
        /// </summary>
        public static float FlashAlpha(float t, float flashStart, float flashSeconds)
        {
            if (flashSeconds <= 0f) return t >= flashStart ? 1f : 0f;
            float k = (t - flashStart) / flashSeconds;
            if (k <= 0f) return 0f;
            if (k >= 1f) return 1f;
            return k * k * (3f - 2f * k);
        }

        /// <summary>门外暴风雪的强度（0 = 没有，1 = 满）。到点前是 0。</summary>
        public static float BlizzardRamp(float t, float at, float fadeSeconds)
        {
            if (t <= at) return 0f;
            if (fadeSeconds <= 0f) return 1f;
            float k = (t - at) / fadeSeconds;
            if (k >= 1f) return 1f;
            return k * k * (3f - 2f * k);
        }
    }
}
