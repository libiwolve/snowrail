// =============================================================================
//  IntroCabinSceneView.cs —— ★【intro-cabin 的场景壳】进场景相机摆哪 + 飞完之后干什么
//  归属：Scripts/Intro/（开场界面专属）
//
//  挂在哪：场景里的空物体「[intro]」（它现在就是个分组空物体，只带 Transform）。
//
//  ★ 它只干两件事，别的都不管：
//      ① 进入本场景时，把相机摆到**起点**还是**终点**
//      ② 开场运镜飞完之后记录已经演过；场景可配置继续进入正式沙盘。
//
//  ---------------------------------------------------------------------------
//  ★ 判据（`_arrival = Auto`）：**本局游戏里开场运镜演过没有**（`HasPlayedIntroMove`）
//      · 游戏刚启动 → 没演过 → 相机停在**起点**（开始界面视角），等玩家点一下
//      · 从别的场景（剖面…）切回来 → 演过了 → 相机直接在**终点**（沙盘游戏视角），
//        并把「点击开始」触发器 Skip 掉 —— 否则玩家一点，镜头就退回起点重飞一遍
//
//  为什么不用「从哪个场景来的」来判断：Single 模式加载新场景时，
//  `GameManager.SetScene()` 已经把 `State.CurrentScene` 写成 `IntroCabin` 了（新场景的 Start 跑之前
//  或之后都一样）⇒ 在场景里读不到「上一站」。而「这一局演过没有」是唯一确定的事实，
//  而且正好就是要判断的东西。
//  ⚠️ `HasPlayedIntroMove` 是 **static**：一局游戏内有效，重新 Play（域重载）自动归零。
//     想强行看另一种状态：把 `_arrival` 改成 `Start` / `End`。
//
//  ★ 单一写者（别破坏这条）：相机姿态**只由 `CameraMoveDriver` 写**（它写相机的 local）。
//    本组件**绝不直接写相机 transform** —— 它只是把 `CameraMoveDriver.Progress` 设成 0 或 1，
//    让运镜自己把姿态摆过去（FOV、摇晃强度也会跟着一起对）。
// =============================================================================
using System.Collections;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/开场场景壳 (IntroCabinSceneView)")]
    public class IntroCabinSceneView : MonoBehaviour
    {
        /// <summary>进场景时相机摆哪。</summary>
        public enum Arrival
        {
            /// <summary>看「本局运镜演过没有」：没演过摆起点、演过摆终点。</summary>
            Auto = 0,
            /// <summary>强制摆在起点（等玩家点开始）。调试试用。</summary>
            Start = 1,
            /// <summary>强制摆在终点（沙盘视角）。调试试用。</summary>
            End = 2,
        }

        // ---------------------------------------------------------------------
        //  接线
        // ---------------------------------------------------------------------
        [Header("接线（留空 = 场景里自动找）")]
        [Tooltip("开场运镜驱动。")]
        [SerializeField] private CameraMoveDriver _move;

        [Tooltip("「点击开始」触发器（从别处切回来时要把它 Skip 掉）。")]
        [SerializeField] private CameraMoveTrigger _trigger;

        // ---------------------------------------------------------------------
        //  进场景时相机摆哪
        // ---------------------------------------------------------------------
        [Header("进场景时相机摆哪")]
        [Tooltip("Auto = 按「本局开场运镜演过没有」决定（推荐）。")]
        [SerializeField] private Arrival _arrival = Arrival.Auto;

        // ---------------------------------------------------------------------
        //  飞完之后干什么
        // ---------------------------------------------------------------------
        [Tooltip("在 Console 报一句。")]
        [SerializeField] private bool _log = true;

        [Header("开场衔接")]
        [Tooltip("运镜完成后通过现有场景导演进入正式沙盘；关闭可单独预览 Intro。")]
        [SerializeField] private bool _continueToSandbox;
        [Min(0), SerializeField] private float _arrivalPause = .6f;
        [Tooltip("运镜末尾提前淡出音乐，降至静音再切场景。")]
        [Min(.05f), SerializeField] private float _musicExitFadeSeconds = 1.5f;
        private Coroutine _continuation;
        private MusicLoop[] _exitMusic;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        /// <summary>★ 本局游戏里开场运镜演完过没有（static ⇒ 一局一次、跨场景保持）。</summary>
        public static bool HasPlayedIntroMove { get; private set; }

        /// <summary>死亡回到标题时重置：下一局重新显示封面并等待点击。</summary>
        public static void ResetIntroMove() => HasPlayedIntroMove = false;

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _exitMusic = null;
            Resolve();
            if (_move != null) _move.Finished += OnMoveFinished;
        }

        private void OnDisable()
        {
            if (_move != null) _move.Finished -= OnMoveFinished;
            if (_continuation != null) StopCoroutine(_continuation);
            _continuation = null;
        }

        private void Start()
        {
            Resolve();
            ArrangeCamera();     // ★ 放在 Start：CameraMoveDriver.OnEnable 已经写过一次姿态，这里盖过去
        }

        // ---------------------------------------------------------------------
        //  ① 进场景：相机摆哪
        // ---------------------------------------------------------------------

        private void ArrangeCamera()
        {
            if (_move == null)
            {
                Debug.LogWarning("[开场场景] 场景里没找到 CameraMoveDriver ⇒ 相机姿态没法摆。");
                return;
            }

            bool goToEnd;
            switch (_arrival)
            {
                case Arrival.Start: goToEnd = false; break;
                case Arrival.End: goToEnd = true; break;
                default: goToEnd = HasPlayedIntroMove; break;
            }

            _move.Stop();                       // 先把「正在飞」停掉，免得它继续往终点/起点推

            if (!goToEnd)
            {
                _move.Progress = 0f;
                if (_log) Debug.Log("[开场场景] 相机摆在【起点】：这一局还没演过开场运镜，等玩家点一下开始。");
                return;
            }

            _move.Progress = 1f;                // 摆到终点（FOV / 摇晃强度也跟着一起对）

            if (_move.PlayOnStart)
                Debug.LogWarning("[开场场景] `CameraMoveDriver` 的「一进 Play 就自己飞」还勾着 ⇒ " +
                                 "它马上会把镜头退回起点重飞一遍。请到那个组件上取消勾选。");

            if (_trigger != null)
            {
                _trigger.Skip();                // 别再等点击（否则一点就退回起点重飞）
            }
            else
            {
                Debug.LogWarning("[开场场景] 场景里没找到 CameraMoveTrigger（「点击开始」）⇒ " +
                                 "玩家点屏幕还是会把镜头退回起点重飞一次。");
            }

            if (_log) Debug.Log("[开场场景] 相机摆在【终点】：这一局已经演过开场运镜。");
            RunAfterMove();                     // 相当于"这一拍早就演完了"，落定逻辑照跑
        }

        // ---------------------------------------------------------------------
        //  ② 飞完之后：落定逻辑
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 运镜飞到终点时由 `CameraMoveDriver.Finished` 调到这里。
        /// 也是"这一拍演完该干的事"的唯一入口（手写调用也可以，不重复执行无所谓）。
        /// </summary>
        public void OnMoveFinished()
        {
            if (_log) Debug.Log("[开场场景] 运镜飞完 ⇒ 执行落定逻辑。");
            RunAfterMove();
        }

        private void RunAfterMove()
        {
            HasPlayedIntroMove = true;      // ★ 记住"演过了"：下次从别的场景切回来直接摆终点
            if (_continueToSandbox && _continuation == null)
                _continuation = StartCoroutine(ContinueToSandbox());
        }

        private IEnumerator ContinueToSandbox()
        {
            BeginMusicExit();
            yield return new WaitForSecondsRealtime(_arrivalPause);
            // Normally the fade completes during the camera move. Also handle a skipped move.
            while (System.Array.Exists(_exitMusic, music => music && music.isActiveAndEnabled &&
                music.IsPlaying && !music.IsStopped)) yield return null;
            if (Services.Director == null)
            {
                Debug.LogError("[开场场景] 缺少场景导演，无法继续进入沙盘。", this);
                yield break;
            }
            var mapIntro = FindObjectOfType<MapIntroDirector>();
            if (!mapIntro)
            {
                Debug.LogError("[开场场景] 缺少 MapIntroDirector，无法播放推镜、时间加速与钟声。", this);
                yield break;
            }
            mapIntro.PlayTo(GameSceneId.Exploration, Color.black, Snowrail.Exploration.RepairOpeningSession.Request);
        }

        private void Update()
        {
            if (_continueToSandbox && _move && _move.IsPlaying &&
                (1f - _move.Progress) * _move.DurationSeconds <= _musicExitFadeSeconds)
                BeginMusicExit();
        }

        private void BeginMusicExit()
        {
            if (_exitMusic != null) return;
            Snowrail.Audio.JourneyMusic.Ensure()?.BeginDeparture();
            _exitMusic = System.Array.FindAll(FindObjectsOfType<MusicLoop>(),
                music => music.gameObject.scene == gameObject.scene);
            foreach (var music in _exitMusic) music.FadeOutAndStop(_musicExitFadeSeconds);
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        private void Resolve()
        {
            if (_move == null) _move = FindObjectOfType<CameraMoveDriver>();
            if (_trigger == null) _trigger = FindObjectOfType<CameraMoveTrigger>();
        }
    }
}
