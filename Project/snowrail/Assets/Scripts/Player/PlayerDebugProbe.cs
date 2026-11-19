using UnityEngine;

namespace Snowrail.Player
{
    /// <summary>
    /// 診斷用探針：**抓「玩家掉下去」那一幀到底發生了什麼**。
    ///
    /// 掛在玩家 prefab 的根節點上（跟 `PlayerFirstPerson` 同一顆）。
    /// 它不解問題，只回答三個問題：
    ///   1. 掉的是 **世界座標** 還是 **區域座標**？（區域不變＝父物件把它帶下去的）
    ///   2. 掉的那一幀，Rigidbody 是 Kinematic 嗎？有速度嗎？
    ///   3. 掉多少、往哪掉？掉完是停了還是繼續？
    ///
    /// 用法：掛上去 → Play → 按一下移動鍵 → 看 Console 那筆 `[探針]`。
    /// 說明：
    ///   - `世界 Y 掉、區域 Y 不變` → 是**父物件**（車廂／生成點）在動，不是玩家程式。
    ///   - `區域 Y 也掉`            → 有東西在寫玩家的 localPosition，看 Console 的 `local 前→後`。
    ///   - `Rigidbody 有速度`       → 物理還在作用（Kinematic 應該是 0）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDebugProbe : MonoBehaviour
    {
        [Header("觸發")]
        [Tooltip("世界 Y 在單幀內變化超過這個值就印一筆。")]
        public float dropThreshold = 0.05f;

        [Tooltip("勾 = 每次 Y 突變都印（可能很多筆）；不勾 = 每次 Play 只印前三筆。")]
        public bool logEveryDrop = false;

        [Header("畫面上的讀數")]
        [Tooltip("左上角顯示即時數據（只在 Play 時）。")]
        public bool showOverlay = true;

        [Header("熱鍵")]
        [Tooltip("印一次完整快照（含父物件鏈）。")]
        public KeyCode snapshotKey = KeyCode.F9;

        [Tooltip("把玩家搬回起始位置（除了探針自己記的，也會叫 PlayerFirstPerson.ResetToStart）。")]
        public KeyCode resetKey = KeyCode.F10;

        Vector3 lastWorld;
        Vector3 lastLocal;
        Vector3 startWorld;
        bool primed;
        int drops;

        void Start()
        {
            startWorld = transform.position;
            lastWorld = startWorld;
            lastLocal = transform.localPosition;
            primed = true;

            LogChain("啟動");
        }

        void LateUpdate()
        {
            if (!primed) return;

            Vector3 now = transform.position;
            float dy = now.y - lastWorld.y;
            float dxz = new Vector2(now.x - lastWorld.x, now.z - lastWorld.z).magnitude;

            if (Mathf.Abs(dy) > dropThreshold || dxz > 0.5f)
            {
                if (logEveryDrop || drops < 3)
                {
                    drops++;
                    Report(dy, dxz, lastWorld, now, lastLocal, transform.localPosition);
                }
            }

            if (Input.GetKeyDown(snapshotKey)) LogChain("手動快照");
            if (Input.GetKeyDown(resetKey)) ResetPlayer();

            lastWorld = now;
            lastLocal = transform.localPosition;
        }

        void Report(float dy, float dxz, Vector3 before, Vector3 after, Vector3 localBefore, Vector3 localAfter)
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            PlayerFirstPerson fp = GetComponent<PlayerFirstPerson>();
            Camera cam = Camera.main;

            var sb = new System.Text.StringBuilder();
            sb.Append("[探針] 第 ").Append(Time.frameCount).Append(" 幀 位移突變")
              .Append("  Δy=").Append(dy.ToString("+0.000;-0.000"))
              .Append("  Δxz=").Append(dxz.ToString("0.000")).Append('\n');

            sb.Append("  世界  前 ").Append(V(after - before)).Append('\t');
            sb.Append("前=").Append(V(before)).Append("  後=").Append(V(after)).Append('\n');

            sb.Append("  區域  前→後 Δ=").Append(V(localAfter - localBefore))
              .Append("   前=").Append(V(localBefore)).Append("  後=").Append(V(localAfter)).Append('\n');

            sb.Append("  父物件=").Append(transform.parent != null ? transform.parent.name : "(無)")
              .Append("  父世界Y=").Append(transform.parent != null ? transform.parent.position.y.ToString("0.000") : "-")
              .Append("  父縮放=").Append(transform.parent != null ? V(transform.parent.lossyScale) : "-").Append('\n');

            if (rb != null)
                sb.Append("  Rigidbody: isKinematic=").Append(rb.isKinematic)
                  .Append(" useGravity=").Append(rb.useGravity)
                  .Append(" 速度=").Append(V(rb.velocity))
                  .Append(" 睡眠=").Append(rb.IsSleeping()).Append('\n');
            else
                sb.Append("  Rigidbody: 沒有\n");

            if (fp != null)
                sb.Append("  FirstPerson: enabled=").Append(fp.enabled)
                  .Append(" inputEnabled=").Append(fp.inputEnabled)
                  .Append(" speed=").Append(fp.CurrentSpeed.ToString("0.000")).Append('\n');

            if (cam != null)
                sb.Append("  相機世界=").Append(V(cam.transform.position))
                  .Append("  相機父=").Append(cam.transform.parent != null ? cam.transform.parent.name : "(無)").Append('\n');

            sb.Append("  起始世界=").Append(V(startWorld));

            if (dy < -0.2f)
                sb.Append("\n  → 大量往下：對照上一行的「區域 Δ」判斷是父物件帶下去的，還是有人寫了 localPosition。");

            Debug.LogWarning(sb.ToString());
        }

        void LogChain(string reason)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("[探針] ").Append(reason).Append(" — 位置與父物件鏈\n");
            sb.Append("  本物件世界=").Append(V(transform.position))
              .Append("  區域=").Append(V(transform.localPosition))
              .Append("  縮放=").Append(V(transform.localScale)).Append('\n');

            Transform t = transform.parent;
            int depth = 1;
            while (t != null)
            {
                sb.Append("  ").Append(new string(' ', depth * 2))
                  .Append("↑ ").Append(t.name)
                  .Append("  世界=").Append(V(t.position))
                  .Append("  縮放=").Append(V(t.lossyScale)).Append('\n');
                t = t.parent;
                depth++;
                if (depth > 10) break;
            }

            Rigidbody rb = GetComponent<Rigidbody>();
            sb.Append("  Rigidbody: ").Append(rb == null ? "沒有"
                : string.Format("isKinematic={0} useGravity={1} mass={2}", rb.isKinematic, rb.useGravity, rb.mass));
            sb.Append('\n');
            sb.Append("  子物件: ");
            for (int i = 0; i < transform.childCount; i++)
                sb.Append(transform.GetChild(i).name).Append(' ');
            sb.Append('\n');
            sb.Append("  元件: ");
            Component[] comps = GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
                if (comps[i] != null) sb.Append(comps[i].GetType().Name).Append(' ');

            Debug.Log(sb.ToString());
        }

        void ResetPlayer()
        {
            PlayerFirstPerson fp = GetComponent<PlayerFirstPerson>();
            if (fp != null) fp.ResetToStart();
            else transform.position = startWorld;

            lastWorld = transform.position;
            lastLocal = transform.localPosition;
            Debug.Log("[探針] 已把玩家搬回起始位置。");
        }

        void OnGUI()
        {
            if (!showOverlay) return;

            Rigidbody rb = GetComponent<Rigidbody>();
            PlayerFirstPerson fp = GetComponent<PlayerFirstPerson>();

            var style = new GUIStyle(GUI.skin.label);
            style.fontSize = 12;
            style.normal.textColor = Color.white;

            var rect = new Rect(8f, 8f, 460f, 132f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(14f, 12f, 450f, 126f));
            GUILayout.Label("世界 " + V(transform.position) + "   區域 " + V(transform.localPosition), style);
            GUILayout.Label("父 " + (transform.parent != null ? transform.parent.name : "(無)")
                + "   父世界Y " + (transform.parent != null ? transform.parent.position.y.ToString("0.000") : "-"), style);
            GUILayout.Label("Rigidbody " + (rb == null ? "無"
                : ("kinematic=" + rb.isKinematic + " 重力=" + rb.useGravity + " 速度=" + rb.velocity.magnitude.ToString("0.000"))), style);
            GUILayout.Label("速度 " + (fp != null ? fp.CurrentSpeed.ToString("0.000") : "-")
                + "   幀 " + Time.frameCount + "   [F9] 快照  [F10] 回起點", style);
            GUILayout.EndArea();
        }

        static string V(Vector3 v)
        {
            return string.Format("({0:0.00}, {1:0.00}, {2:0.00})", v.x, v.y, v.z);
        }
    }
}
