// =============================================================================
//  MapArrivalSound.cs —— 【进沙盘 · 到达音】加载完成的那一刻响一声（**「合」= 鼓**）
//  归属：Scripts/Intro/     挂在哪：**目标场景**（SandboxMap）里新建一个空物体，例如「[到达音]」
//
//  用户 2026-10-13 原话（这次需求，逐字保留）：
//    「这个铛加鼓声我想放到就是咱们加载完毕后云散开之前响一声代表我们加载好了」
//
//  ★ 当天口径又往前走了一步（用户原话，逐字保留）：
//    「我们在点 play() 之后我们先响的是钟声，然后在加载完（之后等我们做上存档功能，load 完存档后）
//      之后响的是鼓声，做到是起承转合的效果」
//    ⇒ 本侧现在只管**「合」那一声鼓**；「起」那一声**钟**搬到了 intro 侧的
//      `MapIntroDirector._bellClip`（点 `Play()` 那一刻敲）。想退回旧行为（两声都在本侧）：
//      `_sounds` 放两格，第 1 条鼓 delay 0、第 2 条钟 delay 0.06。
//
//  ---------------------------------------------------------------------------
//  ★ 2026-10-14 补的一条（用户原话，逐字保留）：
//    「我还是感觉那个鼓的时间段不太好，就应该是在鼓响完之后白色才开始消退（云开始散），
//      而不是云散完之后鼓才响」
//    ⇒ 本组件现在会把转场白幕**按住**（`SceneFlowManager.HoldArrivalFade()`）：
//      场景激活 → 白幕保持全遮罩 + 鼓开始响 → 鼓全部响完、再等 `_revealDelaySeconds` 秒
//      → 放行（`ReleaseArrivalFade()`）→ 白幕才开始退 ⇒ 顺序变成「鼓 → 散云 → 看见沙盘」。
//      ★ 时间不是手填的：按住多久 = `max(delaySeconds + clip.length)` **算出来的**
//        ⇒ 以后换鼓（或换更长的鼓）时机自动跟着变，不需要改第二处数字。
//    · **旧口径（已作废）**：白幕走 `SceneFlowManager.FadeInSeconds`（0.35s）自己的计时，
//      鼓在后面自管自响 ⇒ 白幕先散完、鼓还在响。
//    · **想退回旧行为**：把面板上的 `Hold Fade Until Sounds End` **取消勾选**。
//
//  ---------------------------------------------------------------------------
//  ★ 为什么「合」这声鼓必须落在**到达侧**（而不是 intro 场景里的 MapIntroDirector）：
//    SceneFlowManager 的转场三步（`SceneFlowManager.cs:14-18`）：
//      ① 淡出 0.35s（FadeOutSeconds）→ ② `LoadSceneAsync(Single)` → ③ 淡入 0.35s（FadeInSeconds）
//    「加载完毕」= 新场景激活、白幕刚开始淡走的那一帧。而**那一刻 intro 场景已经销毁**
//    ⇒ 在 intro 侧播的延音会被场景卸载掐断（鼓的长尾直接断在半截上）。
//    所以：本组件挂在目标场景的物体上，场景一激活（= 加载完成）就开始计时、依次响。
//    「云散开之前」也对得上：白幕淡入 / 将来那条云散开的 Timeline 都在这一帧之后。
//    （反过来：钟能在切场景**之前**就响完 ⇒ 它留在 intro 侧反而是安全的。）
//
//  ---------------------------------------------------------------------------
//  用法三步（照着做就行）：
//    ① SandboxMap 场景里新建空物体，命名「[到达音]」，位置随便摆（2D 音不受距离影响）；
//    ② 挂本组件 + 挂一个 AudioSource
//         · Play On Awake  → **关掉**（不然它会去播 AudioSource 自己那格 Clip，和本组件打架）
//         · Spatial Blend  → **拉到 2D**（拉到 3D 的话，这个物体离相机远时会听不清）
//    ③ 把 clip 拖进 Sounds 列表：**第 1 条放鼓**（Delay Seconds 填 0）。**钟声不在这儿** ——
//       它在 intro 侧的 `MapIntroDirector._bellClip` 上（理由见上面那条）。
//       想把鼓再弄厚一档：数组 Size 改 2，第 2 条叠一条低频层、Delay 也填 0（两条同时响）。
//
//  ★ 纪律（改的时候别破坏）：
//    · **只响一次**：场景激活后按 Delay 依次各响一次，不复播、不循环、不监听任何事件；
//    · **音量与音色只有一处可调** —— 都在 AudioSource 和 AudioClip 上，
//      本组件**不藏任何音频参数**（面板上那两格只管"什么时候响"）；
//    · 用 `Time.unscaledDeltaTime` 计时 ⇒ 就算转场里有人动了 `timeScale` 也照响。
//
//  ★ 顺带说明（免得当成 bug）：**直接开 SandboxMap 点 Play 也会响一次** ——
//    本组件认的是"场景激活"，不区分你是切过来的还是直接开的。调试时不想听，把组件禁掉即可。
// =============================================================================

using System;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/进沙盘到达音 (MapArrivalSound)")]
    public class MapArrivalSound : MonoBehaviour
    {
        /// <summary>一条到达音：放哪个 clip + 比场景激活晚多少秒响。</summary>
        [Serializable]
        public struct Entry
        {
            [Tooltip("要响的音效。**留空 = 这一条不响**（可以留着当空位）。")]
            public AudioClip clip;

            [Tooltip("比「场景激活」晚多少秒响。0 = 一进场景就响；\n" +
                     "想让鼓先、铛后，就给铛填 0.03~0.1。")]
            [Range(0f, 3f)] public float delaySeconds;
        }

        [Header("到达音（一条一个音效，按 Delay 从小到大）")]
        [Tooltip("默认留两格：第 1 条放**鼓**（加载完成那一刻响），第 2 条留空（想加厚就叠一条低频层）。\n" +
                 "★ 钟声不在这儿 —— 它是「起」，在 intro 侧的 MapIntroDirector 上。留空的条目不响。")]
        [SerializeField] private Entry[] _sounds = new Entry[2];

        [Header("白幕放行（鼓响完 → 白色才开始消退）")]
        [Tooltip("勾上（默认）：本组件把转场白幕**按住**，等上面的音效全部响完再放行。\n" +
                 "★ 按住多久是**自动算**的（delaySeconds + clip.length 的最大值），不用手填。\n" +
                 "取消勾选 = 退回旧行为（白幕一进场景就开始退，鼓在后面还在响）。")]
        [SerializeField] private bool _holdFadeUntilSoundsEnd = true;

        [Tooltip("鼓响完之后再等几秒才开始退白。\n" +
                 "0 = 鼓一停就开始退；\n" +
                 "负值 = 提前退（例：-1.5 ⇒ 鼓还剩 1.5 秒时白幕就开始散，鼓尾压着画面一起亮起来）。\n" +
                 "★ 只有勾了上面那一格才起作用。")]
        [Range(-3f, 3f)] [SerializeField] private float _revealDelaySeconds = 0.2f;

        [Header("调试")]
        [Tooltip("响的时候在 Console 打一行 —— 用来确认「加载完毕」这个时刻对不对。")]
        [SerializeField] private bool _logOnFire = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private AudioSource _source;
        private float _elapsed;
        private bool[] _fired;
        private bool _done;

        private float _lastSoundEnd;      // 最后一条音效响完的时刻（秒，相对场景激活）
        private float _revealAt;          // 放行白幕的时刻（unscaledTime）
        private bool _holdRegistered;     // 已经跟 SceneFlowManager 说过"我按住白幕"
        private bool _released;           // 已经放行（只放一次）

        private void Awake()
        {
            // ★ 先把「白幕要到什么时候才放行」算出来（跟有没有 AudioSource 无关）：
            //   最后一条音效响完 + 面板上那个微调 ⇒ 时间是从 clip 长度算的，不是手填的。
            _lastSoundEnd = LastSoundEndSeconds();
            _revealAt = Time.unscaledTime + _lastSoundEnd + _revealDelaySeconds;

            _source = GetComponent<AudioSource>();

            if (_source == null)
            {
                Debug.LogWarning("[到达音] 本物体上没有 AudioSource ⇒ 声音不会响。" +
                                 "Add Component ▸ Audio ▸ Audio Source，并把 Play On Awake 关掉。");
                _done = true;
                return;
            }

            // ★ 只提醒、不替你改设置：Spatial Blend > 0 是 3D 音，这个物体离听者远时会听不清。
            if (_source.spatialBlend > 0.01f)
            {
                Debug.LogWarning("[到达音] AudioSource 的 Spatial Blend 不是 2D（现在是 " +
                                 _source.spatialBlend.ToString("0.##") + "）⇒ " +
                                 "这个物体离相机远时会听不清，建议把 Spatial Blend 拉到最左边 2D。");
            }
        }

        private void Update()
        {
            // ★ 放行白幕要单独先跑：音效全部响完之后（_done = true）这一条还得继续盯着。
            TickReveal();

            if (_done || _sounds == null) return;

            // 面板上加了/删了条目也跟得上（编辑时改、进 Play 生效）。
            if (_fired == null || _fired.Length != _sounds.Length) _fired = new bool[_sounds.Length];

            // ★ 未缩放时间：转场里就算有人改 timeScale，这一声也照响。
            _elapsed += Time.unscaledDeltaTime;

            bool allDone = true;
            for (int i = 0; i < _sounds.Length; i++)
            {
                if (_fired[i]) continue;

                if (_sounds[i].clip == null)     // 空位：跳过，不算"没响完"
                {
                    _fired[i] = true;
                    continue;
                }

                if (_elapsed < _sounds[i].delaySeconds)
                {
                    allDone = false;
                    continue;
                }

                _fired[i] = true;
                _source.PlayOneShot(_sounds[i].clip);
                if (_logOnFire)
                {
                    Debug.Log("[到达音] 加载完成，" + _elapsed.ToString("0.##") + "s 响「" +
                              _sounds[i].clip.name + "」");
                }
            }

            if (allDone) _done = true;
        }

        // ---------------------------------------------------------------------
        //  白幕放行（★ 「鼓响完 → 白色才开始消退」）
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 把转场白幕按住到"鼓响完"，到点再放行。就算音效已经全部响完也继续盯着这个时刻，
        /// 所以它必须写在 Update 的 `_done` 早退**之前**。
        /// 按不住 / 不该按（没勾、没有 clip、拿不到转场服务）时就什么都不做 —— 白幕照旧自己退。
        /// </summary>
        private void TickReveal()
        {
            if (_released) return;

            // ① 按住：只有一个持有者，只按一次（重复按会刷新保险时限，没必要）。
            //    没有 AudioSource（= 根本不会响）时不按 —— 免得白屏干等 5 秒。
            if (_holdFadeUntilSoundsEnd && !_holdRegistered && _source != null && _lastSoundEnd > 0f &&
                Services.Director is SceneFlowManager flow)
            {
                flow.HoldArrivalFade();
                _holdRegistered = true;
            }

            // ② 还没到放行时刻：白幕继续被按着。
            if (Time.unscaledTime < _revealAt) return;

            // ③ 放行：白幕从这一刻起才开始退（= 云开始散）。
            _released = true;
            if (_holdRegistered && Services.Director is SceneFlowManager director)
            {
                director.ReleaseArrivalFade();
            }

            if (_logOnFire && _holdRegistered)
            {
                Debug.Log("[到达音] 音效已响完（" + _lastSoundEnd.ToString("0.##") +
                          "s）⇒ 放行白幕，现在开始退白。");
            }
        }

        /// <summary>最后一条音效响完的时刻（秒，相对场景激活）；没有 clips 时返回 0。</summary>
        private float LastSoundEndSeconds()
        {
            float end = 0f;
            if (_sounds == null) return end;

            for (int i = 0; i < _sounds.Length; i++)
            {
                var entry = _sounds[i];
                if (entry.clip == null) continue;

                end = Mathf.Max(end, entry.delaySeconds + entry.clip.length);
            }
            return end;
        }
    }
}
