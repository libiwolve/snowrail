// =============================================================================
//  MapIntroDirector.cs —— 【进沙盘演出：总开关】
//  归属：Scripts/Intro/     挂在哪：新建空物体「[进沙盘导演]」（就挂在 intro-cabin 场景里）
//
//  用户 2026-10-13 原话（这场演出的全部需求，逐字保留）：
//    「可以用一个希区柯克变焦？或者之类的然后左上角的煤油灯开始从缓慢变化到灯光变成昼夜
//      快速变化然后在加载完成时又变成正常的时间（就好像时间加速一样），然后一群云围了上来，
//      我们开始换场景，到最后我们"铛"的一声，就像打鼓那一声，或者是钟声"铛铛铛"意味着游戏
//      加载好了，我们镜头开始到我们的 sanboxmap」
//
//  ---------------------------------------------------------------------------
//  本组件只干这四件事（别的都别往里塞）：
//    ① `Play()` —— **唯一的入口**。演出与触发解耦：薄板上那个「点击开始游戏」的可点物件、
//       UI 按钮、走近触发……谁来调都行，以后换哪个都不用改本组件。
//    ② 起播**俯冲运镜**（`[游戏开始导演]` 上的 `gamebeginTimeline`，就是第 ③ 段那 4.5s）。
//    ③ 让煤油灯的**昼夜快速转圈**（转几整圈由你填）。
//    ④ **交棒换场景**：`EndTakeover()` → `RequestSwitch(_targetSceneId, _maskColor)`。
//
//  ★ 两声分家：**钟在这侧（起）、鼓在到达侧（合）** —— 2026-10-13 当天改过一次口径，以这条为准。
//    用户原话（新口径）：「我们在点 play() 之后我们先响的是钟声，然后在加载完（之后等我们做上
//    存档功能，load 完存档后）之后响的是鼓声，做到是起承转合的效果」
//    ⇒ 「起」= **钟**（`_bellClip`），响在**本侧**：点 `Play()` 那一刻 intro 场景还在，钟能完整响完；
//      「合」= **鼓**，响在**到达侧** `MapArrivalSound`（SandboxMap 激活时 = 加载完成）。
//    ★ 鼓为什么不能留在本侧：SceneFlowManager 的转场 = 淡出 0.35s → `LoadSceneAsync` → 淡入 0.35s，
//      **加载完成那一刻 intro 场景已经销毁** ⇒ 在这一侧播的延音会被卸载当场掐断。
//      钟能留在本侧，是因为它在切场景**之前**就响完了 ⇒ 钟声长度必须 < `_switchAt`（默认 4.5s）。
//    ★ 作废的旧口径（留档）：当天早先定的是「两声都归到达侧（`MapArrivalSound._sounds` 第 1 条鼓、
//      第 2 条铛）」⇒ 已被上面的「起承转合」取代。**想退回旧行为**：把 `_bellClip` 留空（本侧不响），
//      改用 SandboxMap 里的 `MapArrivalSound` 放两格（鼓 delay 0 / 钟 delay 0.06）。
//
//  ★ 四条纪律（全是踩出来的，改的时候别破坏）：
//    · **起播 Timeline 一律走 `Restart()`，不许裸 `Play()`** —— `PlayableDirector.Play()` 是
//      **续播**（从上次停下的时间接着播），Play On Awake 勾着时它是从片尾 4.5s 起播的
//      ⇒ 症状 = 演出日志照打、时间也走、**就是没运镜**（2026-10-13 实测）。
//    · **先 `EndTakeover()` 再 `RequestSwitch()`** —— 反了会被 SceneFlowManager 当成
//      「有人在接管画面」驳回（同一个坑见 `IntroOutroDirector.cs:33`）。
//    · **转场期间绝不改 `GameState` 时钟** —— 加速只是演出效果，落地时松手让光照读回
//      **玩家存档**里的时刻。用户原话：「加速时间只是一个转场效果，最后到达的时间应该是
//      玩家存档里的那个 gamestate 时间，所以这个是个独立的」。
//    · **不碰 `DollyZoomDriver` 的基准** —— 变焦组件的两条硬纪律之一就是"绝不自动取基准"
//      （会自动污染自己），基准只能手填 58 / 0.875 ⇒ 本组件**故意不调** `CacheBaseline()`。
//
//  ★ 时间加速为什么一行光照代码都不用写：`IntroLightingDriver` 早就有手动档
//    （`ManualMode` / `ManualHour`，见 `IntroLightingDriver.cs:186-187`），
//    而它第 262 行是 `_currentHour = _manualHour ? _manualHourValue : ReadGameHour()`
//    ⇒ **手动档根本不碰 GameState**，松手（`ManualMode = false`）自动落回存档时间。
//    本组件只负责"进手动档 / 出手动档"，一个数值都不自己算光照。
//
//  ★ 白闪也不用另画：`RequestSwitch` 内部就走 `PlayTransition`（淡出 → 加载 → 淡入），
//    所以这里不重复搞 `OnGUI` 遮罩。
//
//  ★ 同一个组件挂两次 = 两条演出：看沙盘填 `MainMap`；下车探险填探险场景的登记名
//    （那条属 Harry 的线，登记名要跟他对齐，别自己拍）。
// =============================================================================
using UnityEngine;
using UnityEngine.Playables;
using Snowrail.Core;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/进沙盘演出 (MapIntroDirector)")]
    public class MapIntroDirector : MonoBehaviour
    {
        /// <summary>自动接线认领俯冲 Timeline 的线索：**先认资源名**（改物体名/挪父级都不怕），物体名兜底。</summary>
        private const string DiveTimelineAssetName = "gamebeginTimeline";

        /// <summary>挂着 `gamebeginTimeline` 的那个物体（实测 2026-10-13 叫 `[游戏开始导演]`）。</summary>
        private const string DiveDirectorObjectName = "[游戏开始导演]";

        /// <summary>它的父组（早期文档里写的名字，一并收着当兜底）。</summary>
        private const string DiveDirectorGroupName = "[游戏开始转场]";

        // ---------------------------------------------------------------------
        //  接线
        // ---------------------------------------------------------------------
        [Header("接线")]
        [Tooltip("「[游戏开始转场]」上那个 PlayableDirector（挂 gamebeginTimeline 的那个）。\n" +
                 "第 ③ 段俯冲运镜 + 摇晃都在这条 Timeline 上。\n" +
                 "留空 = 演出照跑但镜头不动（会打黄字提醒）。")]
        [SerializeField] private PlayableDirector _diveTimeline;

        [Tooltip("「云围上来」那条 Timeline。**还没有就留空** —— 空着只是不演这一段，不报错。")]
        [SerializeField] private PlayableDirector _cloudTimeline;

        [Tooltip("场景里的 [IntroLightingManager]（挂着 IntroLightingDriver 的那个物体）。\n" +
                 "时间加速靠它的手动档。留空 = 不加速，只切场景。")]
        [SerializeField] private IntroLightingDriver _lighting;

        // ---------------------------------------------------------------------
        //  起 · 钟声（点 Play() 那一刻敲）
        // ---------------------------------------------------------------------
        [Header("起 · 钟声（演出开始时敲）")]
        [Tooltip("开演时敲的钟。留空 = 不敲（不影响其它环节）。\n" +
                 "★ 钟归这一侧、鼓归到达侧：加载完成时 intro 场景已经销毁，在这一侧响的延音会被掐断。")]
        [SerializeField] private AudioClip _bellClip;

        [Tooltip("比开演晚多少秒敲（0 = 点下去就敲）。\n" +
                 "默认 0.15s：让变焦先起步，钟声不跟点击挤在同一帧。")]
        [Range(0f, 3f)]
        [SerializeField] private float _bellDelaySeconds = 0.15f;

        [Tooltip("谁来放这一声。**留空 = 自动找本物体上的 AudioSource**，都没有就打黄字跳过（不报错、不挡演出）。\n" +
                 "★ 建议拖一个**独立物体**上的 AudioSource（例：[钟声]，放场景根、Play On Awake 关掉、Spatial Blend 拉满 2D）\n" +
                 "  —— 这样「钟跨过切场景响完」才生效；直接挂在本物体上时钟会被切场景掐断（会打黄字说明）。")]
        [SerializeField] private AudioSource _audio;

        [Tooltip("勾上 = 这一声钟**跨过切场景**响完（余韵飘进沙盘，和到达侧的鼓叠在一起）。\n" +
                 "取消勾选 = 退回旧行为：场景一换，钟声立刻被掐断。\n" +
                 "生效前提 = `_audio` 指向的是**独立物体**（不是本物体）。")]
        [SerializeField] private bool _keepBellAcrossScenes = true;

        [Tooltip("钟放完后再留多久（秒）才清理承载它的物体 —— 给混响尾巴一点时间。")]
        [Range(0f, 2f)]
        [SerializeField] private float _bellTailSeconds = 0.4f;

        // ---------------------------------------------------------------------
        //  落点
        // ---------------------------------------------------------------------
        [Header("落点")]
        [Tooltip("要切到哪个场景。\n" +
                 "  看沙盘   → MainMap\n" +
                 "  下车探险 → 探险场景的登记名（★ 属 Harry 的线，要跟他对齐）")]
        [SerializeField] private GameSceneId _targetSceneId = GameSceneId.MainMap;

        [Tooltip("换场景时盖上的遮罩颜色（白 = 雪夜那种干净感）。")]
        [SerializeField] private Color _maskColor = Color.white;

        [Tooltip("关掉 = **只演不切场景**（调试用：看完整场演出，但停在 intro 里不动）。")]
        [SerializeField] private bool _switchSceneAtEnd = true;

        // ---------------------------------------------------------------------
        //  时刻表（都相对点 Play() 那一刻）
        // ---------------------------------------------------------------------
        [Header("时刻表（秒，都从点 Play() 那一刻算起）")]
        [Tooltip("云从第几秒围上来（要 `_cloudTimeline` 有接线才有效）。")]
        [SerializeField] private float _cloudAt = 1.5f;

        [Tooltip("从第几秒开始交棒换场景。默认 = 俯冲片长 4.5s。\n" +
                 "★ 这个值同时是**时间加速的终点**，所以它一变，加速的节奏也跟着变。")]
        [SerializeField] private float _switchAt = 4.5f;

        // ---------------------------------------------------------------------
        //  时间加速
        // ---------------------------------------------------------------------
        [Header("时间加速（煤油灯昼夜转圈）")]
        [Tooltip("整场演出里时间转几**整圈**（24h = 1 圈）。\n" +
                 "★ 建议填整数：转整圈 ⇒ 松手那一刻正好回到起始小时，光照不会跳。\n" +
                 "  0 = 不加速。")]
        [Range(0f, 6f)]
        [SerializeField] private float _timeWarpTurns = 2f;

        [Tooltip("加速的形状：1 = 全程匀速；2~3 = **先缓慢、后快速**（就是你要的\n" +
                 "「从缓慢变化到快速变化」）；再大就更极端。")]
        [Range(1f, 5f)]
        [SerializeField] private float _timeWarpEasePower = 2.5f;

        [Tooltip("演出结束（交棒那一刻）把手动时刻还回去 ⇒ 光照自动读**玩家存档**里的时间。\n" +
                 "关掉 = 一直停在加速结束的那个钟点（一般别关）。")]
        [SerializeField] private bool _restoreSaveTimeOnEnd = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private bool _playing;
        private float _elapsed;
        private bool _cloudFired;
        private bool _bellFired;
        private float _warpStartHour;
        private System.Action _beforeSwitch;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        /// <summary>正在演（`Play()` 到交棒之间为真）。</summary>
        public bool IsPlaying => _playing;

        /// <summary>开演到现在过了几秒（调试/面板读）。</summary>
        public float Elapsed => _elapsed;

        /// <summary>一行摘要（面板/日志用）。</summary>
        public string OneLine()
        {
            return "落点 " + _targetSceneId +
                   " / 起钟 " + (_bellClip != null ? "晚 " + _bellDelaySeconds.ToString("0.##") + "s" : "没填") +
                   " / 俯冲 " + (_diveTimeline != null ? _diveTimeline.name : "★ 没接线") +
                   " / 时钟 " + (_lighting == null
                       ? "不加速"
                       : (_timeWarpTurns > 0f ? "转 " + _timeWarpTurns.ToString("0.##") + " 圈" : "不加速")) +
                   " / 交棒 " + (_switchSceneAtEnd ? _switchAt.ToString("0.##") + "s" : "不切（调试）");
        }

        // ---------------------------------------------------------------------
        //  ★ 唯一入口
        // ---------------------------------------------------------------------
        /// <summary>
        /// 开演。**演出与触发解耦** —— 薄板上那个「点击开始游戏」的可点物件、UI 按钮、
        /// 走近触发，谁来调都行。重复调用会被忽略（正在演就不重入）。
        /// </summary>
        public void PlayTo(GameSceneId target, Color mask, System.Action beforeSwitch = null)
        {
            if (_playing) return;
            _targetSceneId = target;
            _maskColor = mask;
            _switchSceneAtEnd = true;
            _beforeSwitch = beforeSwitch;
            Play();
        }

        public void Play()
        {
            if (_playing) return;

            if (!Application.isPlaying)
            {
                Debug.LogWarning("[进沙盘] 这场演出只能在 **Play 模式**下跑（要点亮场景、要换场景）。");
                return;
            }

            _playing = true;
            _elapsed = 0f;
            _cloudFired = false;
            _bellFired = false;

            // ① 先声明"画面归我管"：期间 SceneFlowManager 会驳回别人的换场景请求，
            //    免得演到一半被人插队切走。
            if (Services.Director is SceneFlowManager flow) flow.BeginTakeover();

            // ② 时间加速：进手动档之前先记住当前钟点，曲线从它开始转 ⇒ 起步不跳。
            _warpStartHour = _lighting != null ? _lighting.CurrentHour : 0f;
            if (_lighting != null && _timeWarpTurns > 0f) _lighting.ManualMode = true;

            // ③ 起播俯冲运镜。★ 必须用 Restart 而不是裸 Play()：`PlayableDirector.Play()` 是
            //    **从当前时间续播**，而这条 Timeline 只要自动播过一次（Play On Awake 勾着、或演出已演
            //    过一遍），时间就停在片尾 4.5s ⇒ Play() 等于"从结尾播" ⇒ **镜头一动不动**
            //    （2026-10-13 实测踩到：Console 里演出日志照打、就是没运镜）。
            if (_diveTimeline != null) Restart(_diveTimeline);
            else Debug.LogWarning("[进沙盘] 没接线俯冲 Timeline ⇒ 演出照跑，但镜头不会动。" +
                                  "把「" + DiveDirectorObjectName + "」上的 PlayableDirector 拖进 `_diveTimeline`。");

            Debug.Log("[进沙盘] 开演 —— " + OneLine());
        }

        /// <summary>面板右键就能演一次（省得另做编辑器按钮）。</summary>
        [ContextMenu("演一次（只在 Play 模式有效）")]
        public void PlayFromContextMenu() => Play();

        /// <summary>
        /// 把一条 Timeline **从头**起播。三条都不能省：
        /// `Stop()` 才会把时间归零（`Play()` 是续播，这是"点了没反应"的头号原因）；
        /// `time = 0` 双保险；`Evaluate()` 立刻把第 0 帧摆上，免得旧姿态闪一帧。
        /// </summary>
        private static void Restart(PlayableDirector director)
        {
            if (director == null) return;
            director.Stop();
            director.time = 0.0;
            director.Evaluate();
            director.Play();
        }

        /// <summary>
        /// 敲钟（「起」）。找不到 AudioSource 就跳过 + 打黄字 —— **不报错、不挡演出**
        /// （一个音频没接好不该让整场演出卡住）。
        /// </summary>
        private void RingBell()
        {
            if (_bellClip == null) return;

            AudioSource source = _audio != null ? _audio : GetComponent<AudioSource>();
            if (source == null)
            {
                Debug.LogWarning("[进沙盘] 「起」这一声钟跳过：本物体上没有 AudioSource。" +
                                 "加一个（Play On Awake 关掉、Spatial Blend 拉满 2D），或把现成的拖进 `_audio` 那一格。");
                return;
            }

            source.PlayOneShot(_bellClip);
            Debug.Log("[进沙盘] 「起」—— 钟声「" + _bellClip.name + "」");

            KeepBellAcrossScenes(source);
        }

        /// <summary>
        /// 让这一声钟**跨过切场景**响完。
        /// 切场景 = `LoadSceneAsync(Single)` ⇒ 旧场景里的 AudioSource 会随场景销毁，正在响的延音被硬切
        /// （2026-10-14 实测：钟还在响第二下，场景就没了 ⇒ 用户听到的「戛然而止」）。做法 = 把**承载它的
        /// 那个独立物体**挂到 `DontDestroyOnLoad`，它就能跟着进新场景把余韵响完；再用**引擎的定时销毁**
        /// 把它清理掉（定时销毁本身就是安全上限，不需要额外的计时器 / 轮询）。
        /// ★ 拒绝拿本物体当宿主：`[进沙盘演出]` 自己飘进沙盘会把整条 Timeline / 接线一起带过去。
        /// </summary>
        private void KeepBellAcrossScenes(AudioSource source)
        {
            if (!_keepBellAcrossScenes || source == null || _bellClip == null) return;

            GameObject host = source.gameObject;

            if (host == gameObject)
            {
                Debug.LogWarning("[进沙盘] 钟声这次**不会**跨场景（换场景那一刻会被掐断）：AudioSource 就挂在本物体上。" +
                                 "建一个空的独立物体（例：[钟声]，放场景根 + Play On Awake 关掉 + 拖进 `_audio`）就能跨过去。", this);
                return;
            }

            // DontDestroyOnLoad 只认**场景根物体**：被塞进分组物体里时先提出来，并说出来（不许静默失效）。
            if (host.transform.parent != null)
            {
                Debug.LogWarning("[进沙盘] 「" + host.name + "」挂在「" + host.transform.parent.name +
                                 "」下面 —— DontDestroyOnLoad 只对场景根物体生效，已把它提到根物体。", this);
                host.transform.SetParent(null, true);
            }

            float life = _bellClip.length + _bellTailSeconds;
            DontDestroyOnLoad(host);
            Destroy(host, life);

            Debug.Log("[进沙盘] 钟声会跨过切场景响完：「" + host.name + "」已挂到 DontDestroyOnLoad，" +
                      life.ToString("0.#") + " 秒后自动清理。");
        }

        // ---------------------------------------------------------------------
        //  演出推进
        // ---------------------------------------------------------------------
        private void Update()
        {
            if (!_playing) return;

            _elapsed += Time.deltaTime;

            // ★「起」：钟声。比开演晚 `_bellDelaySeconds`（默认 0.15s，让变焦先起步）。
            //   放在 Update 里而不是开协程：同一个 `_elapsed` 时钟既管云、又管交棒，只有一处时间源。
            if (!_bellFired && _elapsed >= _bellDelaySeconds)
            {
                _bellFired = true;
                RingBell();
            }

            if (!_cloudFired && _cloudTimeline != null && _elapsed >= _cloudAt)
            {
                _cloudFired = true;
                Restart(_cloudTimeline);
            }

            ApplyTimeWarp();

            if (_elapsed >= _switchAt) HandOver();
        }

        /// <summary>
        /// 把「手动时刻」沿曲线往前推。**只写表现层** —— 一个字节都不碰 `GameState`。
        /// 形状 = `t^power`：power &gt; 1 时先缓慢后快速（对应「从缓慢变化到快速变化」）。
        /// </summary>
        private void ApplyTimeWarp()
        {
            if (_lighting == null || _timeWarpTurns <= 0f) return;

            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _switchAt));
            float u = Mathf.Pow(t, Mathf.Max(1f, _timeWarpEasePower));
            _lighting.ManualHour = _warpStartHour + _timeWarpTurns * 24f * u;
        }

        /// <summary>
        /// 交棒：把手动时刻还回去 → 还回画面控制权 → 请求换场景。
        /// ⚠️ 顺序不能反（先 `EndTakeover` 再 `RequestSwitch`），否则会被自己驳回。
        /// </summary>
        private void HandOver()
        {
            _playing = false;

            if (_lighting != null && _restoreSaveTimeOnEnd) _lighting.ManualMode = false;

            if (!_switchSceneAtEnd)
            {
                if (Services.Director is SceneFlowManager previewFlow) previewFlow.EndTakeover();
                Debug.Log("[进沙盘] 演出结束（调试档：不切场景）。");
                return;
            }

            ICameraDirector director = Services.Director;
            if (director == null)
            {
                Debug.LogError("[进沙盘] 拿不到 SceneFlowManager（Services.Director 为空）⇒ 换不了场景。" +
                               "先确认场景里有 GameManager / SceneFlowManager。");
                return;
            }

            if (director is SceneFlowManager flow) flow.EndTakeover();
            var beforeSwitch = _beforeSwitch;
            _beforeSwitch = null;
            beforeSwitch?.Invoke();
            director.RequestSwitch(_targetSceneId, _maskColor);

            Debug.Log("[进沙盘] 交棒 → " + _targetSceneId + "（遮罩色 " + _maskColor + "）。");
        }

        /// <summary>演出中途被打断（物体被禁用/场景在卸载）⇒ 至少把时钟还回去，别把场景留在手动档。</summary>
        private void OnDisable()
        {
            if (!_playing) return;
            if (Services.Director is SceneFlowManager flow) flow.EndTakeover();
            _playing = false;
            _beforeSwitch = null;
            if (_lighting != null && _restoreSaveTimeOnEnd) _lighting.ManualMode = false;
        }

        // ---------------------------------------------------------------------
        //  ★ 自动认领接线（能自动填的自动填，填不了的说清让你手拖）
        // ---------------------------------------------------------------------
        [ContextMenu("把场景里的接线自动填上")]
        public void AutoWireFromScene()
        {
            int filled = 0;

            if (_diveTimeline == null)
            {
                PlayableDirector[] all = FindObjectsOfType<PlayableDirector>();

                // ① 先按**资源名**认（物体被改名、或埋在父组下面都不怕 —— 实测它叫「[游戏开始导演]」，
                //    而它父组才叫「[游戏开始转场]」，只按物体名找会扑空）。
                for (int i = 0; i < all.Length; i++)
                {
                    PlayableAsset asset = all[i].playableAsset;
                    if (asset == null || asset.name != DiveTimelineAssetName) continue;
                    _diveTimeline = all[i];
                    filled++;
                    break;
                }

                // ② 兜底：按物体名（导演物体 / 它父组的名字都收）。
                if (_diveTimeline == null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        string n = all[i].gameObject.name;
                        if (n != DiveDirectorObjectName && n != DiveDirectorGroupName) continue;
                        _diveTimeline = all[i];
                        filled++;
                        break;
                    }
                }
            }

            if (_lighting == null)
            {
                _lighting = FindObjectOfType<IntroLightingDriver>();
                if (_lighting != null) filled++;
            }

            Debug.Log(filled > 0
                ? "[进沙盘] 自动接线填了 " + filled + " 格。（云 Timeline 还没做、不瞎认领；" +
                  "「合」那一声鼓归到达侧的 MapArrivalSound；钟声 `_bellClip` 与 AudioSource 要你手拖。）"
                : "[进沙盘] 没有可自动认领的格子（可能已经填好了）。");
        }
    }
}
