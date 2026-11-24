using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Snowrail.Interaction;
using Snowrail.Player;

namespace Snowrail.Cinematics
{
    /// <summary>
    /// 中央 Timeline 播放器 —— 一行就能播任何一段動畫：
    ///
    /// <code>
    /// TimelinePlayer.Play(myTimeline);                                  // 直接播
    /// TimelinePlayer.Play(myTimeline, cabinRoot);                       // 指定綁定根節點
    /// TimelinePlayer.Play(myTimeline, null, () => bridge.ApplyView(false));  // 播完做事
    /// </code>
    ///
    /// **綁定規則（唯一要記的事）**：Timeline 裡的每條軌，**軌名要跟場景物件的名字一樣**。
    ///   - 例如軌叫 `CabinShake`，就會去找名字是 `CabinShake` 的物件（先找 `bindRoot` 底下，再找全場景）
    ///   - 找不到的軌會在 Console 列出來，不會靜靜地不播
    ///
    /// 這樣就不用每加一段動畫就加一個 `PlayableDirector`：整個專案只有一個播放器，
    /// 換 `playableAsset` 就好。
    /// </summary>
    [AddComponentMenu("Snowrail/動畫/Timeline 播放器 (TimelinePlayer)")]
    public sealed class TimelinePlayer : MonoBehaviour
    {
        static TimelinePlayer instance;

        [Header("播放器（留空會自動建立）")]
        [Tooltip("實際播放的 PlayableDirector。留空 = 執行期自己建一個隱藏物件。")]
        public PlayableDirector director;

        [Header("預設綁定根節點（可留空）")]
        [Tooltip("找綁定物件時先從這裡往下找。留空 = 直接找整個場景。")]
        public Transform defaultBindRoot;

        [Header("玩家")]
        [Tooltip("演出期間關掉玩家移動／視角／互動。")]
        public bool lockPlayerWhilePlaying = true;

        [Header("除錯")]
        public bool logBindings;

        /// <summary>現在有演出在播嗎。</summary>
        public bool IsPlaying { get; private set; }

        PlayerFirstPerson _fp;
        PlayerInteractor _interactor;
        bool _fpWasEnabled;
        bool _interactorWasEnabled;
        Coroutine _waiting;

        /// <summary>取得（必要時建立）唯一的播放器。</summary>
        public static TimelinePlayer Ensure()
        {
            if (instance != null) return instance;

            instance = UnityEngine.Object.FindObjectOfType<TimelinePlayer>();
            if (instance != null) return instance;

            var go = new GameObject("[Timeline播放器]");
            instance = go.AddComponent<TimelinePlayer>();
            return instance;
        }

        /// <summary>
        /// **最簡單的用法**：只要把一條 Timeline 丟進來就好。
        /// <code>TimelinePlayer.Play(myTimeline);</code>
        /// 回傳 false = 已經有別段在播（不會排隊）。
        /// </summary>
        public static bool Play(TimelineAsset asset)
        {
            return Ensure().PlayInternal(asset, null, null);
        }

        /// <summary>進階：指定綁定根節點（只在「同名物件有兩個以上」時才需要）。</summary>
        public static bool Play(TimelineAsset asset, Transform bindRoot)
        {
            return Ensure().PlayInternal(asset, bindRoot, null);
        }

        /// <summary>進階：播完後做一件事（例如切視角）。</summary>
        public static bool Play(TimelineAsset asset, Action onFinish)
        {
            return Ensure().PlayInternal(asset, null, onFinish);
        }

        /// <summary>停止目前的演出（會解鎖玩家）。</summary>
        public static void Stop()
        {
            if (instance != null) instance.StopInternal();
        }

        void Awake()
        {
            if (instance == null) instance = this;
            EnsureDirector();
        }

        PlayableDirector EnsureDirector()
        {
            if (director == null) director = GetComponent<PlayableDirector>();
            if (director == null)
            {
                director = gameObject.AddComponent<PlayableDirector>();
                director.playOnAwake = false;
                director.extrapolationMode = DirectorWrapMode.None;
            }
            return director;
        }

        bool PlayInternal(TimelineAsset asset, Transform bindRoot, Action onFinish)
        {
            if (asset == null) { Debug.LogWarning("[Timeline] 沒有指定 Timeline 資產。"); return false; }
            if (IsPlaying) { Debug.Log("[Timeline] 已經有一段在播，這次忽略。"); return false; }

            PlayableDirector d = EnsureDirector();

            // ★ 換資產之前先停掉舊的，再重新綁定（綁定是「這份資產的軌道 → 物件」）
            d.Stop();
            d.playableAsset = asset;
            BindAll(d, asset, bindRoot != null ? bindRoot : defaultBindRoot);

            d.time = 0;
            d.Evaluate();
            d.Play();

            IsPlaying = true;
            LockPlayer(true);

            if (_waiting != null) StopCoroutine(_waiting);
            _waiting = StartCoroutine(WaitFinish(d, (float)asset.duration, onFinish));
            return true;
        }

        void StopInternal()
        {
            if (director != null) director.Stop();
            if (_waiting != null) { StopCoroutine(_waiting); _waiting = null; }
            if (!IsPlaying) return;
            IsPlaying = false;
            LockPlayer(false);
        }

        IEnumerator WaitFinish(PlayableDirector d, float duration, Action onFinish)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, duration));
            _waiting = null;
            IsPlaying = false;
            LockPlayer(false);
            if (onFinish != null) onFinish();
        }

        /// <summary>
        /// 逐條軌綁定：**用軌名去找同名物件**。
        /// 先找 bindRoot 底下，再找整個場景；都找不到就印出來。
        /// </summary>
        void BindAll(PlayableDirector d, TimelineAsset asset, Transform bindRoot)
        {
            var missing = new List<string>();

            foreach (PlayableBinding output in asset.outputs)
            {
                string trackName = output.streamName;
                Type wantType = output.outputTargetType;

                UnityEngine.Object target = null;

                if (wantType == typeof(Animator) || wantType == typeof(GameObject) || wantType == typeof(Transform))
                {
                    Transform found = FindByName(trackName, bindRoot);
                    if (found != null)
                        target = wantType == typeof(Animator) ? (UnityEngine.Object)found.GetComponent<Animator>() : found.gameObject;
                    if (target == null && wantType == typeof(Animator)) target = found;
                }
                else if (wantType == typeof(AudioSource))
                {
                    target = GetComponent<AudioSource>();
                }

                if (target != null)
                {
                    d.SetGenericBinding(output.sourceObject, target);
                    if (logBindings) Debug.Log("[Timeline] 「" + trackName + "」→ " + target.name);
                }
                else
                {
                    missing.Add(trackName);
                }
            }

            // 保險：只剩一條 Animator 軌沒綁、而且場景也只有一個 Animator → 直接綁它
            if (missing.Count == 1)
            {
                Animator onlyAnimator = null;
                Animator[] allAnimators = UnityEngine.Object.FindObjectsOfType<Animator>();
                if (allAnimators.Length == 1) onlyAnimator = allAnimators[0];

                if (onlyAnimator != null)
                {
                    foreach (PlayableBinding output in asset.outputs)
                    {
                        if (output.streamName != missing[0]) continue;
                        if (output.outputTargetType != typeof(Animator) && output.outputTargetType != typeof(GameObject)) continue;

                        d.SetGenericBinding(output.sourceObject, onlyAnimator);
                        missing.Clear();
                        if (logBindings) Debug.Log("[Timeline] 「" + output.streamName + "」→ " + onlyAnimator.name + "（場上唯一的 Animator）");
                        break;
                    }
                }
            }

            if (missing.Count > 0)
                Debug.LogWarning("[Timeline] 這些軌沒有綁到物件（軌名要和物件同名）：" + string.Join("、", missing));
        }

        static Transform FindByName(string name, Transform root)
        {
            if (string.IsNullOrEmpty(name)) return null;

            if (root != null)
            {
                Transform[] all = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                    if (all[i].name == name) return all[i];
            }

            GameObject go = GameObject.Find(name);       // 全場景找同名
            return go != null ? go.transform : null;
        }

        void LockPlayer(bool locked)
        {
            if (!lockPlayerWhilePlaying) return;

            if (_fp == null) _fp = UnityEngine.Object.FindObjectOfType<PlayerFirstPerson>();
            if (_interactor == null) _interactor = UnityEngine.Object.FindObjectOfType<PlayerInteractor>();

            if (locked)
            {
                if (_fp != null) { _fpWasEnabled = _fp.inputEnabled; _fp.SetInputEnabled(false); }
                if (_interactor != null) { _interactorWasEnabled = _interactor.inputEnabled; _interactor.inputEnabled = false; }
            }
            else
            {
                if (_fp != null) _fp.SetInputEnabled(_fpWasEnabled);
                if (_interactor != null) _interactor.inputEnabled = _interactorWasEnabled;
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
