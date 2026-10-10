// =============================================================================
//  IntroAmbienceDriver.cs —— ★ 转场一开始，让车厢里的白噪音「退场」（很小很远）
//  归属：Scripts/Intro/
//  挂哪儿：`[环境音]` 这个组上（它下面就是那三条环境音：轨道底噪 / 风雪 / 木板吱呀）
//
//  用户 2026-10-10 原话（★ 这是**要做的效果**，不是 bug —— 我第一遍读成了故障）：
//    「在我们选择现在播放一遍的时候我们的列车哐当的声音就要停」
//    「我希望不止哐当声音停了，而且一开始所有在原场景的白噪音应该都声音变得很小很远」
//
//  ---------------------------------------------------------------------------
//  ★ 为什么要有这个脚本
//    他描述的现象听起来像"声音被谁弄没了"，但真身是：
//      · 三条环境音都是 **2D 音源**（场景 YAML 里 `panLevelCustomCurve` 首键 = 0）
//        ⇒ 它们**不会**随相机走出门而变小 —— 「很远」这件事**必须有人主动做**，物理上不会自己发生；
//      · 新加的转场音轨音量是 1.0，而这三条是 0.05 / 0.3 / 0.6 ⇒ 听感上"被盖住"。
//    既然他要的效果就是"车内的声音退场"，就把它做成**一个看得见、能量、能拖进 Inspector 的对象**
//    （明面化原则），而不是靠混音音量碰运气。
//
//    「很小」= 音量降下去；「很远」= 挂一个 **Audio Low Pass Filter** 把高频砍掉
//    （隔着门 / 隔着一堵墙听就是这个听感）。Unity 自带这个组件，**不需要 AudioMixer**。
//    真实 API 照 `UnityEngine.AudioModule.xml` 核过：`cutoffFrequency` / `lowpassResonanceQ`。
//
//  ★ 三条纪律（和后处理 / 糊脸层那两个拨档同款）
//    ① **底样**（= 他自己摆在场景里的现值）在 Play 第一帧、k 还是 0 的时候抄一次，之后只做插值
//       ⇒ 绝不动他的静态数值，他以后手改也跟得上。
//    ② 曲线复用 `OutroTransitionPlan.BlizzardRamp`（同一条 smoothstep）⇒ 没有阶跃。
//    ③ **只写 AudioSource.volume 与 AudioLowPassFilter.cutoffFrequency，绝不 Stop() / Play()**
//       —— 停了之后第二次演出就再也出不了声（最阴的一类故障），而音量 0 已经等于"停"了。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    public class IntroAmbienceDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  一行 = 一条要退场的环境音
        // ---------------------------------------------------------------------
        [System.Serializable]
        public class Entry
        {
            [Tooltip("要退场的那条环境音（场景里的 AudioSource）。")]
            public AudioSource source;

            [Tooltip("转场结束时它的音量。★ 0 = 完全停下（哐当那条就填 0）。")]
            public float endVolume = 0f;

            [Tooltip("转场结束时它的高频截止频率（越小越闷、越像隔着门听）。参考值：22000 ≈ 不闷（等于没做）｜3000 ≈ 退到隔壁房间｜800 ≈ 隔着一扇门｜400 ≈ 隔着一堵墙。\n★ 只有在这条音源上挂了 Audio Low Pass Filter 才管用 —— 没挂的那条会被跳过，Console 会点名。")]
            public float endCutoff = 800f;
        }

        [Header("① 总开关与时间")]
        [Tooltip("关掉 = 这条脚本一个数都不写，环境音照原样播（改坏了就先关它）。")]
        [SerializeField] private bool _drive = true;

        [Tooltip("转场开始后第几秒开始退场。0 = 一点「▶ 现在演一遍」立刻开始退。")]
        [SerializeField] private float _fadeAt = 0f;

        [Tooltip("用几秒退完（走的是和暴风雪同一条平滑曲线，不会有阶跃）。")]
        [SerializeField] private float _fadeSeconds = 1.2f;

        [Header("② 退场清单（一行一条环境音；右键组件 → 「自动认领」能一键填满）")]
        [SerializeField] private Entry[] _entries = new Entry[0];

        [Header("③ 试听（★ 要有声音必须在 Play 模式下；编辑器里只改数值、不发声）")]
        [Tooltip("勾上 = 不听转场，直接用手动进度自己试（拖动下面那个滑杆，从 0 拖到 1 听退场过程）。")]
        [SerializeField] private bool _useManualK = false;

        [Range(0f, 1f)]
        [Tooltip("0 = 还在车里（原样）｜1 = 已经在门外（退干净）。")]
        [SerializeField] private float _manualK = 0f;

        // ---- 运行态 ----
        private bool _baseCaptured;
        private float[] _baseVolume = new float[0];
        private float[] _baseCutoff = new float[0];
        private float _lastK = -1f;

        // ---------------------------------------------------------------------
        //  给导演用的两个口
        // ---------------------------------------------------------------------
        /// <summary>
        /// 抄底样 + 归到 k = 0。★ 由导演在 Play() 里调，**必须早于任何写入**
        /// （那一刻 k 还是 0，读到的就是他手摆在场景里的音量 / 截止频率）。
        /// </summary>
        public void Begin()
        {
            if (!_drive) return;
            // ★ 底样**一次 Play 只抄一次**（和后处理底样同一条纪律）：第二次点「现在演一遍」时音量早就退到 0 了，
            //   这时候要是重抄，就会把 0 当成"车里的原样"⇒ 第二遍听起来环境音从头到尾都不见了。
            //   正确做法 = 底样留着，先用它把声音**还原到车里**（下面的 ApplyK(0)），再重新退一遍。
            EnsureBaselines();
            ApplyK(0f);

            int n = CountValid(out int noFilter);
            Debug.Log("[环境音] 退场清单 " + n + " 条（转场第 " + _fadeAt.ToString("0.0")
                + " 秒起，用 " + _fadeSeconds.ToString("0.0") + " 秒退完）："
                + DescribeList()
                + (noFilter > 0 ? "\n[环境音] ⚠ 有 " + noFilter + " 条没挂 Audio Low Pass Filter ⇒ 它们只会变小声，不会变「闷/远」。想更远就给那条物体 Add Component ▸ Audio ▸ Audio Low Pass Filter。" : ""));
        }

        /// <summary>导演每帧往前推（喂的是它自己的真实秒表 _elapsed）。</summary>
        public void Advance(float elapsed)
        {
            if (!_drive) return;
            if (_entries == null || _entries.Length == 0) return;

            // ★ 试听模式：手动滑杆说了算，转场推不动它（方便他反复听同一个 k）。
            if (_useManualK) { ApplyK(_manualK); return; }

            ApplyK(OutroTransitionPlan.BlizzardRamp(elapsed, _fadeAt, _fadeSeconds));
        }

        /// <summary>按进度 k（0 = 车里原样，1 = 门外退干净）写一遍音量与截止频率。</summary>
        public void ApplyK(float k)
        {
            if (!_drive) return;
            EnsureBaselines();

            k = Mathf.Clamp01(k);
            _lastK = k;

            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e == null || e.source == null) continue;

                e.source.volume = Mathf.Lerp(_baseVolume[i], e.endVolume, k);

                AudioLowPassFilter lp = e.source.GetComponent<AudioLowPassFilter>();
                if (lp != null) lp.cutoffFrequency = Mathf.Lerp(_baseCutoff[i], e.endCutoff, k);
            }
        }

        /// <summary>一行读数（给导演 / 面板看的）。</summary>
        public string OneLine()
        {
            int noFilter = 0;
            int n = CountValid(out noFilter);
            return "环境音 " + n + " 条 ｜ 进度 " + (_lastK < 0f ? "—" : _lastK.ToString("0.00"));
        }

        // ---------------------------------------------------------------------
        //  底样
        // ---------------------------------------------------------------------
        /// <summary>
        /// 抄一次底样（只抄一次）。★ 没挂 Audio Low Pass Filter 的那几条，底样按 22000 记
        /// （= 不闷），这样它至少还能"变小声"这部分是准的。
        /// </summary>
        private void EnsureBaselines()
        {
            int n = (_entries == null) ? 0 : _entries.Length;

            // 抄过一次、而且清单长度没变 ⇒ 直接复用（清单长度变了说明他在 Play 里改了行数，那必须重抄）。
            if (_baseCaptured && _baseVolume.Length == n) return;
            _baseCaptured = true;

            _baseVolume = new float[n];
            _baseCutoff = new float[n];

            for (int i = 0; i < n; i++)
            {
                Entry e = _entries[i];
                if (e == null || e.source == null) continue;

                _baseVolume[i] = e.source.volume;

                AudioLowPassFilter lp = e.source.GetComponent<AudioLowPassFilter>();
                _baseCutoff[i] = (lp != null) ? lp.cutoffFrequency : 22000f;
            }
        }

        [ContextMenu("重新抄底样（把现在听到的音量当成「还在车里」）")]
        public void RecaptureBaseline()
        {
            _baseCaptured = false;
            EnsureBaselines();
            Debug.Log("[环境音] 底样已重抄：" + DescribeList());
        }

        // ---------------------------------------------------------------------
        //  便利按钮（都在组件的右键菜单里）
        // ---------------------------------------------------------------------
        [ContextMenu("自动认领：把这个物体下面所有的环境音填进清单")]
        public void AutoWireFromChildren()
        {
            // ★ 先还原到「车里」再改清单：要是在 Play 里已经退干净了，这时候重抄底样会把 0 当成原样。
            if (_baseCaptured) ApplyK(0f);

            AudioSource[] found = GetComponentsInChildren<AudioSource>();
            if (found == null || found.Length == 0)
            {
                Debug.LogWarning("[环境音] 这个物体下面一个 AudioSource 都没有 —— 把本脚本挂到 `[环境音]` 那个组上。");
                return;
            }

            System.Collections.Generic.List<Entry> list = new System.Collections.Generic.List<Entry>();
            if (_entries != null)
            {
                for (int i = 0; i < _entries.Length; i++) if (_entries[i] != null) list.Add(_entries[i]);
            }

            int added = 0;
            for (int i = 0; i < found.Length; i++)
            {
                bool already = false;
                for (int j = 0; j < list.Count; j++)
                    if (list[j].source == found[i]) { already = true; break; }
                if (already) continue;

                Entry e = new Entry();
                e.source = found[i];
                e.endVolume = 0f;      // 默认退干净；不想退到底就把这一格往上填
                e.endCutoff = 800f;    // 默认「隔着一扇门」
                list.Add(e);
                added++;
            }

            _entries = list.ToArray();
            _baseCaptured = false;     // 清单变了 ⇒ 底样要重抄
            Debug.Log("[环境音] 自动认领：新增 " + added + " 条，现在共 " + _entries.Length + " 条。"
                + "（★ 音量/截止频率要你自己按听感填，默认 0 / 800 只是「退到底」的起点）");
        }

        [ContextMenu("清空清单")]
        public void ClearEntries()
        {
            if (_baseCaptured) ApplyK(0f);   // 同上：先把声音还原回车里，再丢清单
            _entries = new Entry[0];
            _baseCaptured = false;
            Debug.Log("[环境音] 清单已清空（环境音回到原样，脚本不再写任何数）。");
        }

        [ContextMenu("试听：还在车里（k = 0）")]
        public void AuditionInside() { AuditionAt(0f); }

        [ContextMenu("试听：已经在门外（k = 1）")]
        public void AuditionOutside() { AuditionAt(1f); }

        private void AuditionAt(float k)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[环境音] 试听要有声音必须在 **Play 模式**下（编辑器里 AudioSource 不播）。");
                return;
            }
            _useManualK = true;
            _manualK = k;
            ApplyK(k);
            Debug.Log("[环境音] 试听 k = " + k.ToString("0.00") + "（" + OneLine()
                + "）—— 想回到「跟转场自动走」就取消勾「试听」。");
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------
        private int CountValid(out int noFilter)
        {
            noFilter = 0;
            if (_entries == null) return 0;

            int n = 0;
            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e == null || e.source == null) continue;
                n++;
                if (e.source.GetComponent<AudioLowPassFilter>() == null) noFilter++;
            }
            return n;
        }

        private string DescribeList()
        {
            if (_entries == null || _entries.Length == 0) return "（清单是空的 —— 点右键「自动认领」）";

            string s = "";
            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e == null || e.source == null) continue;
                if (s.Length > 0) s += " ｜ ";
                s += e.source.name + "（" + _baseVolume[i].ToString("0.00") + " → " + e.endVolume.ToString("0.00")
                   + "，闷度 " + _baseCutoff[i].ToString("0") + " → " + e.endCutoff.ToString("0") + "）";
            }
            return (s.Length > 0) ? s : "（清单里全是空行）";
        }

        private void Awake()
        {
            if (Application.isPlaying) EnsureBaselines();
        }

        private void OnValidate()
        {
            if (_fadeAt < 0f) _fadeAt = 0f;
            if (_fadeSeconds < 0f) _fadeSeconds = 0f;

            // ★ 试听开着的时候，滑杆一动就立刻应用 —— **只在 Play 里**：编辑模式写进场景会脏数据，
            //   而且那时候根本没声音，拖了也没有反馈。写的是两个 float 属性，不涉及 SendMessage，
            //   在 OnValidate 里是安全的（换网格那种才会报错，见教训「OnValidate 里不能写 sharedMesh」）。
            if (_useManualK && _drive && Application.isPlaying) ApplyK(_manualK);
        }
    }
}
