using UnityEngine;
using Snowrail.CameraSystem;
using Snowrail.Player;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 玩家身上的「互動偵測器」—— 照 FYP `PlayerInteractAction` 的分工：
    /// **它只做三件事**：射線偵測、顯示提示、按鍵時呼叫物件的 `TriggerAction()`。
    /// 互動之後會發生什麼，全部寫在物件自己的腳本裡。
    ///
    /// 掛法：掛在玩家 prefab 根節點（沙盤模式由 `SandboxTrainBridge` 自動加）。
    /// 射線來源：優先用 `PlayerFirstPerson` 的眼睛點（`head`），沒有就用 `CameraModeSwitcher.targetCamera`，
    /// 再沒有就 `Camera.main`。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [Header("偵測")]
        [Tooltip("互動距離（公尺）。")]
        public float maxDistance = 3f;

        [Tooltip("要打哪些 layer（預設全部）。")]
        public LayerMask mask = ~0;

        [Tooltip("忽略觸發器（通常要勾）。")]
        public bool ignoreTriggers = true;

        [Tooltip("預設開啟：只認 tag = Interactable 的物件（照 FYP 的做法）。")]
        public bool requireInteractableTag = true;

        [Tooltip("真的找不到 tag 時，退回用介面判斷（建議保持勾選）。")]
        public bool fallbackToInterface = true;

        [Header("按鍵")]
        [Tooltip("互動鍵。")]
        public KeyCode interactKey = KeyCode.E;

        [Header("輸入")]
        [Tooltip("關掉 = 不偵測也不吃按鍵（地圖模式／對話中）。")]
        public bool inputEnabled = true;

        [Header("描邊")]
        public bool showOutlines = true;
        [Min(0f)] public float nearbyOutlineDistance = 4f;
        public Material nearbyOutlineMaterial;
        public Material focusedOutlineMaterial;

        readonly InteractionOutline outlines = new InteractionOutline();

        void Awake()
        {
            if (nearbyOutlineMaterial == null)
                nearbyOutlineMaterial = Resources.Load<Material>("InteractionOutline/Outline");
            if (focusedOutlineMaterial == null)
                focusedOutlineMaterial = Resources.Load<Material>("InteractionOutline/RedOutline");
        }

        void LateUpdate() { outlines.Tick(this); }
        void OnDisable() { outlines.Clear(); SetCurrent(null); }


        [Header("提示 UI")]
        [Tooltip("在畫面中央下方顯示提示（不需要任何 UI 系統）。")]
        public bool showPrompt = true;

        [Tooltip("提示文字的大小。")]
        public int promptFontSize = 20;

        [Tooltip("提示文字的位移（像素，從畫面中心往下）。")]
        public float promptOffsetY = 80f;

        [Header("除錯")]
        [Tooltip("每次換目標時印一行。")]
        public bool logTargetChanges;

        [Tooltip("跳過玩家自己身上的碰撞體（眼睛點常常在自己的膠囊裡，不跳過就永遠打到自己）。")]
        public bool skipOwnColliders = true;

        [Tooltip("射線用「真正在畫的相機」當來源（照 FYP 的做法）；取消 = 用玩家眼睛點。")]
        public bool preferRenderedCamera = true;

        [Tooltip("照 FYP 的嚴格規則：預設只看碰撞體身上的元件。勾起來才會往父層找。")]
        public bool lookAtAncestors;

        [Tooltip("把目標物件的路徑也畫在提示下面（除錯用，平常關掉）。")]
        public bool showTargetPathInPrompt;

        [Tooltip("印出射線命中與判定過程（查「沒反應」時打開）。")]
        public bool debugRay = true;
        [Tooltip("射線粗細（公尺）。0.05 左右可以讓門板接縫不再時好時壞；0 = 純細線。")]
        public float probeRadius = 0.05f;

        /// <summary>目前看到、可以互動的物件（沒有就是 null）。</summary>
        public IInteractable Current { get; private set; }

        /// <summary>目前看到的物件被擋住的原因（null = 可互動）。</summary>
        public string CurrentBlockedReason { get; private set; }

        /// <summary>換目標時通知（UI／音效可以接這裡）。</summary>
        public event System.Action<IInteractable> targetChanged;

        /// <summary>成功互動後通知。</summary>
        float nextMismatchLog;
        public event System.Action<IInteractable> interacted;

        readonly RaycastHit[] hitBuffer = new RaycastHit[32];
        float nextRayLog;
        string lastId;
        string lastPrompt;

        void Update()
        {
            if (!inputEnabled)
            {
                SetCurrent(null);
                return;
            }

            Scan();

            if (Input.GetKeyDown(dumpKey)) DumpSceneInteractables();

            if (inputEnabled && Current == null && Input.GetKeyDown(interactKey) && debugRay)
                Debug.Log("[互動] 按了 " + interactKey + " 但沒有目標（射線沒打到互動物件）。");

            if (Current != null && Input.GetKeyDown(interactKey))
            {
                IInteractable target = Current;
                if (debugRay) Debug.Log("[互動] 按下 " + interactKey + " → " + target.ID + "（" + target.GetType().Name + "）");
                target.TriggerAction(gameObject);
                if (interacted != null) interacted(target);
                Scan();     // 互動後狀態可能改變，立刻重掃一次
            }
        }

        /// <summary>手動掃一次（不需要每幀跑的情況）。</summary>
        public void Scan()
        {
            Transform source = Source();
            DrawDebugRay(source);
            LogSourceMismatch(source);

            if (source == null)
            {
                SetCurrent(null);
                if (debugRay) Debug.LogWarning("[互動][射線] 找不到射線來源（相機與眼睛點都沒有）。");
                return;
            }

            float distance = Mathf.Max(0.1f, maxDistance);
            QueryTriggerInteraction triggers = ignoreTriggers
                ? QueryTriggerInteraction.Ignore
                : QueryTriggerInteraction.Collide;

            int count = probeRadius > 0.001f
                ? Physics.SphereCastNonAlloc(source.position, probeRadius, source.forward, hitBuffer, distance, mask, triggers)
                : Physics.RaycastNonAlloc(source.position, source.forward, hitBuffer, distance, mask, triggers);
            if (count <= 0)
            {
                SetCurrent(null);
                if (debugRay) Debug.Log("[互動][射線] 沒打到任何東西（長度 " + distance.ToString("0.0") + " 公尺）");
                return;
            }

            System.Array.Sort(hitBuffer, 0, count, HitDistanceComparer.Instance);

            // ★ 沿線「一路往下找」第一個真的可互動的物件，而不是第一個碰撞體沒互動就放棄。
            //   門常常有兩片門板、或先打到門框；只認第一個碰撞體就會時好時壞。
            string missed = null;

            for (int i = 0; i < count; i++)
            {
                Collider c = hitBuffer[i].collider;
                if (c == null) continue;
                if (skipOwnColliders && IsOwnCollider(c)) continue;

                IInteractable found = Resolve(c);
                if (found != null)
                {
                    SetCurrent(found);
                    if (debugRay)
                        Debug.Log("[互動][射線] 找到互動物件：" + found.ID + "（" + found.GetType().Name
                            + " @ " + PathOf(((MonoBehaviour)found).transform) + "，" + hitBuffer[i].distance.ToString("0.00") + " m）");
                    return;
                }

                if (missed == null)
                    missed = PathOf(c.transform) + "(" + hitBuffer[i].distance.ToString("0.00") + " m)";
            }

            SetCurrent(null);
            if (debugRay)
            {
                if (missed == null)
                    Debug.Log("[互動][射線] 沿線只有自己身上的碰撞體（已全部跳過）。");
                else
                    Debug.Log("[互動][射線] 沿線沒有可互動的物件；第一個沒互動的是 " + missed);
            }
        }

        void DebugRaySummary(Collider c, float distance, IInteractable found)
        {
            if (!debugRay) return;
            if (Time.unscaledTime < nextRayLog) return;
            nextRayLog = Time.unscaledTime + 0.5f;

            Debug.Log("[互動][射線] 摘要：命中 " + c.name + "（tag=" + SafeTag(c) + "，距離 "
                + distance.ToString("0.00") + "）→ " + (found != null ? found.ID : "無互動"));
        }

        /// <summary>這個碰撞體是不是玩家自己（含子物件）。</summary>
        bool IsOwnCollider(Collider c)
        {
            Transform t = c.transform;
            int guard = 0;
            while (t != null && guard++ < 32)
            {
                if (t == transform) return true;
                t = t.parent;
            }
            return false;
        }

        void DebugRay(Collider hitCollider, float distance, string note)
        {
            if (!debugRay) return;
            if (Time.unscaledTime < nextRayLog) return;
            nextRayLog = Time.unscaledTime + 0.5f;

            if (hitCollider == null)
                Debug.Log("[互動][射線] " + note + "（長度 " + distance.ToString("0.0") + " 公尺）");
            else
                Debug.Log("[互動][射線] " + note + "：" + hitCollider.name
                    + "（tag=" + SafeTag(hitCollider) + "，距離 " + distance.ToString("0.00") + "）");
        }

        static string SafeTag(Collider c)
        {
            try { return c.tag; } catch (System.Exception) { return "?"; }
        }

        sealed class HitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new HitDistanceComparer();
            public int Compare(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); }
        }

        /// <summary>互動 tag 的名稱（要在 Project Settings → Tags and Layers 先建立）。</summary>
        public const string InteractableTag = "Interactable";

        bool tagProbed, tagExists;

        /// <summary>
        /// TagManager 裡到底有沒有這個 tag。`CompareTag` 對**未定義的 tag** 會丟例外（不是回 false），
        /// 所以必須先試一次、把結果記下來，之後才敢比較。
        /// </summary>
        bool TagExists()
        {
            if (tagProbed) return tagExists;
            tagProbed = true;
            try
            {
                // 用自己身上任一個物件試；tag 不存在時 Unity 會丟 UnityException
                gameObject.CompareTag(InteractableTag);
                tagExists = true;
            }
            catch (System.Exception)
            {
                tagExists = false;
                Debug.LogWarning("[互動] Project Settings 裡沒有「" + InteractableTag + "」這個 tag："
                    + "先到 Edit → Project Settings → Tags and Layers 新增它（大小寫要一樣）；"
                    + "在那之前，互動只用 IInteractable 介面判斷（不會再丟例外）。");
            }
            return tagExists;
        }

        /// <summary>找不到互動介面時，把「為什麼」講清楚（哪一層有元件、是不是被關掉）。</summary>
        void ExplainMiss(Collider col)
        {
            if (!debugRay || col == null) return;

            var sb = new System.Text.StringBuilder();
            Transform t = col.transform;
            int depth = 0;

            while (t != null && depth < 6)
            {
                if (depth > 0) sb.Append(" ← ");
                sb.Append(t.name).Append(t.gameObject.activeSelf ? "" : "[物件停用]");

                MonoBehaviour[] comps = t.GetComponents<MonoBehaviour>();
                for (int i = 0; i < comps.Length; i++)
                {
                    MonoBehaviour c = comps[i];
                    if (c == null) continue;                    // Missing Script
                    if (!(c is IInteractable)) continue;

                    sb.Append("［").Append(c.GetType().Name);
                    sb.Append(c.enabled ? "" : " 已停用");
                    IInteractable asInteractable = c as IInteractable;
                    if (asInteractable.IsNotShowOutline()) sb.Append(" 不顯示提示");
                    sb.Append("］");
                }

                t = t.parent;
                depth++;
            }

            IInteractable inChild = col.GetComponentInChildren<IInteractable>(true);
            string childNote = inChild != null
                ? "；子物件上其實有 " + inChild.GetType().Name
                : "；子物件上也沒有";

            Debug.Log("[互動][射線] 沒找到可互動的介面。鏈上＝" + sb + childNote);
        }

        IInteractable Resolve(Collider col)
        {
            if (col == null) return null;

            bool hasTag = TagExists();
            bool tagged = hasTag && col.CompareTag(InteractableTag);

            if (requireInteractableTag && !tagged && !fallbackToInterface)
            {
                if (debugRay) Debug.Log("[互動][射線] 「" + col.name + "」tag 不是 Interactable，略過。");
                return null;
            }

            string rejected = null;

            // ★ 照 FYP：**只認碰撞體自己身上的元件**。
            //   （碰撞體在 door_leaf，腳本就要掛在 door_leaf；掛在門的根物件不算。）
            IInteractable found = PickUsable(col.GetComponents<MonoBehaviour>(), out rejected);

            // 預設不往上找；真的需要時把 lookAtAncestors 勾起來
            if (found == null && lookAtAncestors)
                found = PickUsable(col.GetComponentsInParent<MonoBehaviour>(true), out rejected);

            if (found == null)
            {
                if (debugRay)
                {
                    if (!string.IsNullOrEmpty(rejected))
                        Debug.Log("[互動][射線] 「" + col.name + "」身上的互動腳本不可用：" + rejected);
                    else
                        Debug.Log("[互動][射線] 「" + col.name + "」身上沒有 IInteractable"
                            + "（照 FYP 的規則：腳本要掛在**射線打到的這個物件**上）。");
                }
                ExplainMiss(col);
                return null;
            }

            return found;
        }

        /// <summary>從一堆元件裡挑第一個「啟用中、物件也啟用、且有顯示提示」的 IInteractable。</summary>
        static IInteractable PickUsable(MonoBehaviour[] comps, out string rejected)
        {
            rejected = null;
            if (comps == null) return null;

            for (int i = 0; i < comps.Length; i++)
            {
                IInteractable it = comps[i] as IInteractable;
                if (it == null) continue;

                MonoBehaviour mb = comps[i];
                if (!mb.isActiveAndEnabled)
                {
                    if (string.IsNullOrEmpty(rejected))
                        rejected = mb.GetType().Name + "@" + mb.name + "（元件或物件停用）";
                    continue;
                }
                if (it.IsNotShowOutline())
                {
                    if (string.IsNullOrEmpty(rejected))
                        rejected = mb.GetType().Name + "@" + mb.name + "（勾了不顯示提示）";
                    continue;
                }
                return it;
            }
            return null;
        }

        void SetCurrent(IInteractable next)
        {
            CurrentBlockedReason = next != null ? next.IsHasCondition() : null;
            Current = next;

            string id = next != null ? next.ID : null;
            if (logTargetChanges && id != lastId)
                Debug.Log("[互動] 目標：" + (id ?? "（無）"));

            if (id != lastId)
            {
                lastId = id;
                if (targetChanged != null) targetChanged(next);
            }

            lastPrompt = BuildPrompt();
        }

        string BuildPrompt()
        {
            if (Current == null) return null;
            if (!inputEnabled) return null;

            string text = Current.Massage();
            if (string.IsNullOrEmpty(text)) text = "按 " + interactKey + " 互動";

            if (!string.IsNullOrEmpty(CurrentBlockedReason))
                return text + "（" + CurrentBlockedReason + "）";

            return text + "　[" + interactKey + "]";
        }

        /// <summary>
        /// 射線來源。**優先使用「真正在畫的那台相機」**（照 FYP 的 `Camera.main.transform` 做法），
        /// 這樣「準心在哪、射線就在哪」；只有拿不到相機時才退回眼睛點 / Camera.main。
        ///
        /// 為什麼要改：我們的眼睛點（`CameraTarget`）只是玩家 prefab 裡的一個空物件，
        /// 相機是由 `CameraModeSwitcher` 每幀**複製它的位姿**；兩者只要差一點（或相機在車外模式），
        /// 射線就會偏離畫面中央 —— 你看到的「對著門卻打到牆」就是這個。
        /// </summary>
        Transform Source()
        {
            if (preferRenderedCamera)
            {
                CameraModeSwitcher switcher = Object.FindObjectOfType<CameraModeSwitcher>();
                if (switcher != null && switcher.targetCamera != null && switcher.targetCamera.enabled)
                    return switcher.targetCamera.transform;

                Camera main = Camera.main;
                if (main != null && main.enabled) return main.transform;
            }

            var fp = GetComponent<PlayerFirstPerson>();
            if (fp == null) fp = GetComponentInChildren<PlayerFirstPerson>();
            if (fp != null && fp.head != null) return fp.head;

            Camera fallback = Camera.main;
            return fallback != null ? fallback.transform : null;
        }

        /// <summary>來源與相機差多少（除錯用）。</summary>
        void LogSourceMismatch(Transform source)
        {
            if (!debugRay) return;
            if (Time.unscaledTime < nextMismatchLog) return;
            nextMismatchLog = Time.unscaledTime + 1f;
            CameraModeSwitcher switcher = Object.FindObjectOfType<CameraModeSwitcher>();
            if (switcher == null || switcher.targetCamera == null) return;

            Camera cam = switcher.targetCamera;
            float posDelta = Vector3.Distance(source.position, cam.transform.position);
            float angleDelta = Vector3.Angle(source.forward, cam.transform.forward);
            if (posDelta > 0.02f || angleDelta > 1f)
                Debug.LogWarning(string.Format("[互動][射線] 來源與相機不一致：位置差 {0:0.00} 公尺、角度差 {1:0.0} 度"
                    + "（射線來源 {2}）", posDelta, angleDelta, source.name));
        }

        /// <summary>在 Scene / Game 視窗畫出射線（要看 Scene 視窗的 Gizmos）。</summary>
        void DrawDebugRay(Transform source)
        {
            if (!debugRay || source == null) return;

            float d = Mathf.Max(0.1f, maxDistance);
            Color color = Current != null ? Color.green : Color.yellow;

            Debug.DrawRay(source.position, source.forward * d, color, 0f, false);
            // 起點前 25 公分用紅色，方便看「射線到底從哪裡出去」
            Debug.DrawRay(source.position, source.forward * Mathf.Min(0.25f, d), Color.red, 0f, false);
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying) return;
            Transform source = null;
            var fp = GetComponent<PlayerFirstPerson>();
            if (fp == null) fp = GetComponentInChildren<PlayerFirstPerson>();
            if (fp != null) source = fp.head;
            if (source == null) return;

            float d = Mathf.Max(0.1f, maxDistance);
            Gizmos.color = Current != null ? Color.green : new Color(1f, 0.9f, 0.2f, 0.8f);
            Gizmos.DrawLine(source.position, source.position + source.forward * d);
            Gizmos.DrawWireSphere(source.position, 0.03f);
            Gizmos.DrawWireSphere(source.position + source.forward * d, 0.03f);
        }

        void OnGUI()
        {
            if (!showPrompt || !inputEnabled) return;
            if (Current == null) return;

            // ★ 每次畫都重新問 Massage()：物件的狀態（開／關、鎖住…）可能變了，
            //   不能只靠 SetCurrent 時算好的那一份，否則提示會停在舊字。
            string text = Current.Massage();
            if (string.IsNullOrEmpty(text)) return;

            if (!string.IsNullOrEmpty(CurrentBlockedReason))
                text += "（" + CurrentBlockedReason + "）";
            else
                text += "　[" + interactKey + "]";

            // 除錯用的目標路徑：只在 showTargetPathInPrompt 勾起來時才寫在畫面上
            if (showTargetPathInPrompt)
            {
                MonoBehaviour mb = Current as MonoBehaviour;
                if (mb != null) text += "\n<size=12>目標：" + PathOf(mb.transform) + "</size>";
            }

            var style = new GUIStyle(GUI.skin.label);
            style.fontSize = promptFontSize;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = Color.white;
            style.fontStyle = FontStyle.Bold;
            style.richText = true;

            float height = promptFontSize * (showTargetPathInPrompt ? 3.2f : 2f);
            var rect = new Rect(0f, Screen.height * 0.5f + promptOffsetY, Screen.width, height);

            var shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, shadow);

            GUI.Label(rect, text, style);
        }

        [Header("現場快照")]
        [Tooltip("按這個鍵把所有 IInteractable 與距離印出來（查「明明有卻沒反應」最快的方法）。")]
        public KeyCode dumpKey = KeyCode.F8;

        void DumpSceneInteractables()
        {
            Transform source = Source();
            Vector3 origin = source != null ? source.position : transform.position;
            Vector3 forward = source != null ? source.forward : transform.forward;

            var sb = new System.Text.StringBuilder();
            sb.Append("[互動][快照] 射線來源=").Append(source != null ? source.name : "（null）")
              .Append(" 位置=").Append(origin.ToString("0.00"))
              .Append(" 目前目標=").Append(Current != null ? Current.ID : "（無）").Append('\n');

            // 1. 場景裡所有 IInteractable
            MonoBehaviour[] all = Object.FindObjectsOfType<MonoBehaviour>();
            int listed = 0;
            for (int i = 0; i < all.Length; i++)
            {
                IInteractable it = all[i] as IInteractable;
                if (it == null) continue;

                MonoBehaviour mb = all[i];
                float dist = Vector3.Distance(origin, mb.transform.position);
                if (dist > 30f) continue;

                sb.Append("  · ").Append(mb.GetType().Name)
                  .Append(" @ ").Append(PathOf(mb.transform))
                  .Append("｜距離 ").Append(dist.ToString("0.00"))
                  .Append("｜元件").Append(mb.enabled ? "啟用" : "停用")
                  .Append("｜物件").Append(mb.gameObject.activeInHierarchy ? "啟用" : "停用")
                  .Append("｜tag ").Append(SafeTagOf(mb.gameObject))
                  .Append('\n');
                listed++;
                if (listed >= 12) break;
            }
            if (listed == 0) sb.Append("  （30 公尺內找不到任何 IInteractable）\n");

            // 2. 射線沿線最近的 5 個碰撞體
            QueryTriggerInteraction dumpTriggers = ignoreTriggers
                ? QueryTriggerInteraction.Ignore
                : QueryTriggerInteraction.Collide;
            float dumpDistance = Mathf.Max(0.1f, maxDistance);
            int count = probeRadius > 0.001f
                ? Physics.SphereCastNonAlloc(origin, probeRadius, forward, hitBuffer, dumpDistance, mask, dumpTriggers)
                : Physics.RaycastNonAlloc(origin, forward, hitBuffer, dumpDistance, mask, dumpTriggers);

            sb.Append(" 射線沿線（前 5 個）：");
            int shown = 0;
            for (int i = 0; i < count && shown < 5; i++)
            {
                Collider c = hitBuffer[i].collider;
                if (c == null) continue;
                if (skipOwnColliders && IsOwnCollider(c)) continue;

                bool hasI = c.GetComponentInParent<IInteractable>() != null || c.GetComponentInChildren<IInteractable>(true) != null;
                sb.Append('\n').Append("    ").Append(c.name)
                  .Append("（").Append(hitBuffer[i].distance.ToString("0.00")).Append(" m")
                  .Append("，tag=").Append(SafeTagOf(c.gameObject))
                  .Append("，有介面=").Append(hasI ? "是" : "否").Append("）");
                shown++;
            }
            if (shown == 0) sb.Append("（只打到自己或沒打到東西）");

            Debug.Log(sb.ToString());
        }

        static string PathOf(Transform t)
        {
            string p = t.name;
            Transform cur = t.parent;
            int guard = 0;
            while (cur != null && guard++ < 6)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }
            return p;
        }

        static string SafeTagOf(GameObject go)
        {
            try { return go.tag; } catch (System.Exception) { return "?"; }
        }
    }
}
