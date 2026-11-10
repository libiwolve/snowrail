using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 車廂之間的**過道**（風擋）。接的是前後兩節車的**實際端面**，寬高也照車體量，不是寫死的常數。
    ///
    /// 為什麼要量：車廂不是標準長方體（有斜面、有車鉤、每節長度與高度都可能不同），
    /// 用「車心 ± 車長/2」猜端點、用固定寬高做過道，結果就是過道插進車裡、或高得像一面牆。
    /// 這裡一次量出每節車的 Renderer 包圍盒在**車廂局部座標**的範圍，之後每幀：
    ///   接點 = 前一節的車尾端面中心 ↔ 後一節的車頭端面中心
    ///   寬高 = 兩節車端面處的**重疊區**（取小的那個，再縮一點）
    ///
    /// 想完全手控：在 Car_i 底下加空物件 `Gangway_F` / `Gangway_R` 指定接點（腳本優先採用），
    /// 或把 `autoCrossSection` 關掉、自己在 prefab 裡做定死的截面。
    ///
    /// 刻意獨立於 <see cref="TrainConvoy"/>：運動一行都不動，不要過道就停用或刪掉這支。
    /// 契約：link 是**邊長 1 公尺的單位方塊**（沿局部 +Z 長 1），腳本直接改它的 scale 當尺寸。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainGangways : MonoBehaviour
    {
        [Tooltip("留空 = 自動找本物體或父物體上的 TrainConvoy。")]
        public TrainConvoy convoy;

        [Tooltip("過道物體：第 i 個接 Car_i 與 Car_(i+1)。")]
        public Transform[] links = new Transform[0];

        [Tooltip("量不到車體幾何時的備用車長（米）。正常情況用不到 —— 腳本會量 Renderer。")]
        public float bodyLength = 3.6f;

        [Tooltip("兩端各插進車廂多少（米），蓋住接縫。")]
        public float tuck = 0.12f;

        [Tooltip("整個過道再往上抬多少（米）。0 = 對齊兩節車端面的重疊區。")]
        public float lift = 0f;

        [Tooltip("兩端距離小於這個值就不畫（米）。列車剛起步時車尾被夾在起點、幾節車疊在一起，那幾條要隱藏。")]
        public float minSpan = 0.15f;

        [Tooltip("依車體實測斷面自動定寬高（占位長方體用）。用有造型的過道 prefab 時要關掉。")]
        public bool autoCrossSection = true;

        [Tooltip("過道截面佔車體的比例（0~1）。1 = 跟車一樣寬高，0.8 左右才看得到接縫。")]
        public float crossShrink = 0.8f;

        /// <summary>一節車在自己局部座標裡的包圍盒。minZ / maxZ 就是真正的車尾 / 車頭端面。</summary>
        struct Extent
        {
            public float minX, maxX, minY, maxY, minZ, maxZ;
            public bool valid;
        }

        Extent[] extents;      // 執行期量一次就快取；車廂陣列換了會重量
        bool warnedCount;

        void Awake()
        {
            ResolveConvoy();
            Measure();
        }

        // 晚於 TrainConvoy.Update（同幀先擺車、再擺過道），否則過道差一幀。
        void LateUpdate()
        {
            Place();
        }

        void ResolveConvoy()
        {
            if (convoy != null) return;
            convoy = GetComponent<TrainConvoy>();
            if (convoy == null) convoy = GetComponentInParent<TrainConvoy>();
        }

        /// <summary>量每節車的實際幾何範圍。車廂陣列或 prefab 改了之後可以手動再叫一次。</summary>
        public void Measure()
        {
            ResolveConvoy();
            if (convoy == null || convoy.cars == null || convoy.cars.Length == 0)
            {
                extents = null;
                return;
            }
            if (extents != null && extents.Length == convoy.cars.Length) return;

            extents = new Extent[convoy.cars.Length];
            for (int i = 0; i < convoy.cars.Length; i++)
                extents[i] = MeasureCar(convoy.cars[i]);

            ClampOutliers();
        }

        /// <summary>
        /// 擋掉「某一節車量到離譜尺寸」：多半是車上掛了特效（煙、蒸氣、雪、粒子）或一個超大的
        /// 輔助物件，它的包圍盒可以把整節車撐成幾十公尺 —— 過道就會被拉成一條 40 公尺的長條。
        /// 判定：某節車某一軸超過全部車該軸中位數的 3 倍 ⇒ 以車心為準夾回去，並在 Console 講清楚。
        /// </summary>
        void ClampOutliers()
        {
            var sx = new List<float>();
            var sy = new List<float>();
            var sz = new List<float>();
            for (int i = 0; i < extents.Length; i++)
            {
                if (!extents[i].valid) continue;
                sx.Add(extents[i].maxX - extents[i].minX);
                sy.Add(extents[i].maxY - extents[i].minY);
                sz.Add(extents[i].maxZ - extents[i].minZ);
            }
            if (sz.Count == 0) return;

            float medX = Median(sx), medY = Median(sy), medZ = Median(sz);
            float limX = medX * 3f, limY = medY * 3f, limZ = medZ * 3f;

            for (int i = 0; i < extents.Length; i++)
            {
                if (!extents[i].valid) continue;

                Extent e = extents[i];
                float w = e.maxX - e.minX, h = e.maxY - e.minY, d = e.maxZ - e.minZ;
                bool badX = limX > 0.01f && w > limX;
                bool badY = limY > 0.01f && h > limY;
                bool badZ = limZ > 0.01f && d > limZ;
                if (!badX && !badY && !badZ) continue;

                Debug.LogWarning(string.Format(
                    "[列车] Car_{0} 量到 {1:F2}×{2:F2}×{3:F2} 米，遠大於其他車（中位數 {4:F2}×{5:F2}×{6:F2}）。"
                    + "多半是車上掛了特效（煙/蒸氣/雪）或超大的輔助物件。已夾回合理範圍，過道才不會被拉成幾十公尺。",
                    i, w, h, d, medX, medY, medZ));

                var min = new[] { e.minX, e.minY, e.minZ };
                var max = new[] { e.maxX, e.maxY, e.maxZ };
                var lim = new[] { limX, limY, limZ };
                for (int a = 0; a < 3; a++)
                {
                    if (lim[a] <= 0.01f || max[a] - min[a] <= lim[a]) continue;
                    float c = (max[a] + min[a]) * 0.5f;
                    min[a] = c - lim[a] * 0.5f;
                    max[a] = c + lim[a] * 0.5f;
                }

                e.minX = min[0]; e.maxX = max[0];
                e.minY = min[1]; e.maxY = max[1];
                e.minZ = min[2]; e.maxZ = max[2];
                extents[i] = e;
            }
        }

        static float Median(List<float> values)
        {
            if (values == null || values.Count == 0) return 0f;
            var copy = new List<float>(values);
            copy.Sort();
            return copy[copy.Count / 2];
        }

        static Extent MeasureCar(Transform car)
        {
            var e = new Extent();
            if (car == null) return e;

            e.minX = e.minY = e.minZ = float.MaxValue;
            e.maxX = e.maxY = e.maxZ = float.MinValue;

            Matrix4x4 worldToCar = car.worldToLocalMatrix;
            Renderer[] rs = car.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;

                // 煙、蒸氣、雪、拖尾、線這類「特效」不是車體幾何，包圍盒又常常大到離譜，一律不計。
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                // 用 renderer 自己的 localBounds：換算進車廂座標時不會被世界 AABB 的旋轉膨脹放大。
                Bounds lb = r.localBounds;
                Matrix4x4 m = worldToCar * r.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? lb.min.x : lb.max.x,
                        (c & 2) == 0 ? lb.min.y : lb.max.y,
                        (c & 4) == 0 ? lb.min.z : lb.max.z);
                    Vector3 local = m.MultiplyPoint3x4(corner);
                    if (local.x < e.minX) e.minX = local.x;
                    if (local.x > e.maxX) e.maxX = local.x;
                    if (local.y < e.minY) e.minY = local.y;
                    if (local.y > e.maxY) e.maxY = local.y;
                    if (local.z < e.minZ) e.minZ = local.z;
                    if (local.z > e.maxZ) e.maxZ = local.z;
                }
            }

            e.valid = e.maxZ > e.minZ + 0.01f;
            return e;
        }

        /// <summary>接點：車廂某端的實際端面中心（世界座標）。手擺的 Gangway_F / Gangway_R 優先。</summary>
        Vector3 Port(int index, bool front)
        {
            Transform car = convoy.cars[index];
            if (car == null) return Vector3.zero;

            Transform anchor = car.Find(front ? "Gangway_F" : "Gangway_R");
            if (anchor != null) return anchor.position;

            if (extents != null && index < extents.Length && extents[index].valid)
            {
                Extent e = extents[index];
                float y = (e.minY + e.maxY) * 0.5f;
                return car.TransformPoint(new Vector3(0f, y, front ? e.maxZ : e.minZ));
            }

            float half = Mathf.Max(0.05f, bodyLength) * 0.5f;
            return car.position + car.forward * (front ? half : -half);
        }

        /// <summary>把每一條過道接到兩節車的實際端面之間。改完參數想立刻看效果就手動調一次。</summary>
        public void Place()
        {
            ResolveConvoy();
            if (convoy == null || convoy.cars == null || convoy.cars.Length < 2) return;
            if (links == null || links.Length == 0) return;
            if (extents == null || extents.Length != convoy.cars.Length) Measure();

            for (int i = 0; i < links.Length; i++)
            {
                Transform link = links[i];
                if (link == null) continue;

                if (i + 1 >= convoy.cars.Length)
                {
                    SetActive(link, false);
                    continue;
                }

                Vector3 a = Port(i, false);       // 前一節的車尾
                Vector3 b = Port(i + 1, true);    // 後一節的車頭
                Vector3 d = b - a;
                float dist = d.magnitude;

                // 起步時車尾幾節會被 Clamp 在起點、疊在一起，那幾條不畫
                if (dist < minSpan)
                {
                    SetActive(link, false);
                    continue;
                }

                SetActive(link, true);

                Vector3 mid = (a + b) * 0.5f;
                bool sized = false;
                float w = 0f, h = 0f;

                if (autoCrossSection && extents != null && i + 1 < extents.Length
                    && extents[i].valid && extents[i + 1].valid)
                {
                    Transform ca = convoy.cars[i];
                    Transform cb = convoy.cars[i + 1];
                    Extent ea = extents[i];
                    Extent eb = extents[i + 1];

                    // 各車「在自己的端面處」的上下緣（世界 Y）。取兩者的**重疊區**當截面，
                    // 這樣一邊高一邊矮也不會冒出去。
                    float botA = ca.TransformPoint(new Vector3(0f, ea.minY, ea.minZ)).y;
                    float topA = ca.TransformPoint(new Vector3(0f, ea.maxY, ea.minZ)).y;
                    float botB = cb.TransformPoint(new Vector3(0f, eb.minY, eb.maxZ)).y;
                    float topB = cb.TransformPoint(new Vector3(0f, eb.maxY, eb.maxZ)).y;

                    float bot = Mathf.Max(botA, botB);
                    float top = Mathf.Min(topA, topB);
                    float ha = topA - botA, hb = topB - botB;

                    w = Mathf.Min(ea.maxX - ea.minX, eb.maxX - eb.minX);
                    h = top - bot;
                    if (h < 0.2f)   // 兩車高度差太大或量壞了：退回合併高度的 80%
                    {
                        h = Mathf.Max(0.2f, Mathf.Min(ha, hb) * 0.8f);
                        bot = Mathf.Min(botA, botB);
                    }

                    w *= Mathf.Clamp(crossShrink, 0.2f, 1f);
                    if (w < 0.15f) w = 0.15f;

                    mid.y = bot + h * 0.5f;
                    sized = true;
                }

                Vector3 up = convoy.cars[i] != null ? convoy.cars[i].up : Vector3.up;
                if (up.sqrMagnitude < 1e-6f) up = Vector3.up;

                link.position = mid + Vector3.up * lift;
                link.rotation = Quaternion.LookRotation(d / dist, up);

                // scale 是局部的：父物體若被縮放，尺寸要還原回去才對得上世界距離
                Vector3 ps = link.parent != null ? link.parent.lossyScale : Vector3.one;
                float sx = AbsOr1(ps.x);
                float sy = AbsOr1(ps.y);
                float sz = AbsOr1(ps.z);

                Vector3 s = link.localScale;
                s.z = (dist + 2f * Mathf.Max(0f, tuck)) / sz;
                if (sized)
                {
                    s.x = w / sx;
                    s.y = h / sy;
                }
                link.localScale = s;
            }

            if (!warnedCount && links.Length != convoy.cars.Length - 1)
            {
                warnedCount = true;
                Debug.LogWarning(string.Format(
                    "[列车] 過道 {0} 條、車廂 {1} 節：應該是「車廂數 − 1」條。少掉的縫不會被蓋住。",
                    links.Length, convoy.cars.Length));
            }
        }

        static float AbsOr1(float v)
        {
            float a = Mathf.Abs(v);
            return a < 1e-4f ? 1f : a;
        }

        /// <summary>把量到的每節車斷面印出來（菜單用）。「過道太高/太寬」這類問題看這行就知道程式量到什麼。</summary>
        public void LogExtents()
        {
            if (extents == null || extents.Length == 0)
            {
                Debug.Log("[列车] 断面：量不到任何车厢几何（没有 Renderer？）。");
                return;
            }

            var sb = new System.Text.StringBuilder("[列车] 断面实测（宽 × 高 × 长，米）：");
            for (int i = 0; i < extents.Length; i++)
            {
                if (!extents[i].valid) { sb.Append(" Car_").Append(i).Append("=?"); continue; }
                sb.Append(" Car_").Append(i).Append("=")
                  .Append((extents[i].maxX - extents[i].minX).ToString("F2")).Append("×")
                  .Append((extents[i].maxY - extents[i].minY).ToString("F2")).Append("×")
                  .Append((extents[i].maxZ - extents[i].minZ).ToString("F2"));
            }
            Debug.Log(sb.ToString());
        }

        static void SetActive(Transform link, bool on)
        {
            if (link.gameObject.activeSelf != on) link.gameObject.SetActive(on);
        }

        /// <summary>菜單用：接到指定的車廂與過道清單上（執行期不需要呼叫）。</summary>
        public void Bind(TrainConvoy target, Transform[] linkList, float carBodyLength)
        {
            convoy = target;
            links = linkList != null ? linkList : new Transform[0];
            bodyLength = carBodyLength;
            extents = null;      // 換了車廂就重量
        }
    }
}
