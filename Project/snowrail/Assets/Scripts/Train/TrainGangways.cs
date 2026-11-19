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

        [Tooltip("一條縫用「兩個半截」互相重疊來接。彎道上兩節車端面不平行，直管貼不住，外側會開楔形缺口；"
                 + "兩半截各自咬住自己的車就沒有這個問題。關掉 = 舊的直管拉伸模式。")]
        public bool splitHalves = true;

        [Tooltip("兩個半截在縫中間重疊多少（米）。彎道越急、車越長，要越大；0.3~0.5 對沙盤尺度夠用。")]
        public float halvesOverlap = 0.3f;

        [Tooltip("依車體實測斷面自動定寬高（占位長方體用）。用有造型的過道 prefab 時要關掉。")]
        public bool autoCrossSection = true;

        [Tooltip("過道截面佔車體的比例（0~1）。1 = 跟車一樣寬高，0.8 左右才看得到接縫。")]
        public float crossShrink = 0.8f;

        // ── 橡膠套（程序生成）────────────────────────────────────────
        [Tooltip("用「一根主體 + 兩端程序生成的橡膠套」來接。主體就是你的 prefab（或占位長方體），"
                 + "橡膠套是每幀依兩節車的實際端面放樣出來的梯形管，專門吃掉彎道的角度差。")]
        public bool collarSleeves = true;

        [Tooltip("橡膠套物件，一條縫兩個（靠前車 / 靠後車）。只在 collarSleeves 開啟時使用。")]
        public Transform[] collars = new Transform[0];

        [Tooltip("橡膠套的材質。留空 = 自動生一個深色材質。")]
        public Material sleeveMaterial;

        [Tooltip("主體每端讓給橡膠套的長度（米）。太大主體會被拉很短，太小橡膠套沒有形狀。")]
        public float sleeveLength = 0.12f;

        /// <summary>一節車在自己局部座標裡的包圍盒。minZ / maxZ 就是真正的車尾 / 車頭端面。</summary>
        struct Extent
        {
            public float minX, maxX, minY, maxY, minZ, maxZ;
            public bool valid;
        }

        Extent[] extents;      // 執行期量一次就快取；車廂陣列換了會重量
        Extent[] rearSections;   // 車尾端面附近（一個帶寬內）的截面
        Extent[] frontSections;  // 車頭端面附近的截面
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

        void OnEnable()
        {
            // 程序生成的網格／材質不會跟著場景存下來。場景重新載入時重建一次，
            // 編輯器裡才看得到橡膠套（不然要進 Play 才冒出來）。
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
            rearSections = new Extent[convoy.cars.Length];
            frontSections = new Extent[convoy.cars.Length];
            for (int i = 0; i < convoy.cars.Length; i++)
                extents[i] = MeasureCar(convoy.cars[i], out rearSections[i], out frontSections[i]);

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

        static Extent MeasureCar(Transform car, out Extent rearBand, out Extent frontBand)
        {
            // out 參數先給值：下面有多個提前 return，漏一個就編不過（CS0177）
            rearBand = new Extent();
            frontBand = new Extent();

            var e = new Extent();
            if (car == null) return e;

            e.minX = e.minY = e.minZ = float.MaxValue;
            e.maxX = e.maxY = e.maxZ = float.MinValue;

            Matrix4x4 worldToCar = car.worldToLocalMatrix;
            var boxes = new List<Bounds>();     // 每個 renderer 在車廂局部座標的 AABB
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
                Vector3 lmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 lmax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? lb.min.x : lb.max.x,
                        (c & 2) == 0 ? lb.min.y : lb.max.y,
                        (c & 4) == 0 ? lb.min.z : lb.max.z);
                    Vector3 local = m.MultiplyPoint3x4(corner);
                    lmin = Vector3.Min(lmin, local);
                    lmax = Vector3.Max(lmax, local);
                }
                if (lmax.x < lmin.x) continue;

                boxes.Add(new Bounds((lmin + lmax) * 0.5f, lmax - lmin));

                if (lmin.x < e.minX) e.minX = lmin.x;
                if (lmax.x > e.maxX) e.maxX = lmax.x;
                if (lmin.y < e.minY) e.minY = lmin.y;
                if (lmax.y > e.maxY) e.maxY = lmax.y;
                if (lmin.z < e.minZ) e.minZ = lmin.z;
                if (lmax.z > e.maxZ) e.maxZ = lmax.z;
            }

            e.valid = e.maxZ > e.minZ + 0.01f;
            rearBand = new Extent();
            frontBand = new Extent();
            if (!e.valid) return e;

            // 端面截面：只看「離端面一個帶寬內」的 renderer。車頭車尾若收窄，這個數字才是門框大小。
            float band = Mathf.Max(0.2f, (e.maxZ - e.minZ) * 0.12f);
            rearBand = UnionWithin(boxes, e.minZ, e.minZ + band, e);
            frontBand = UnionWithin(boxes, e.maxZ - band, e.maxZ, e);
            return e;
        }

        /// <summary>把落在 [z0, z1] 這一段的 renderer 的 X/Y 聯集起來；帶寬內沒東西就退回整車。</summary>
        static Extent UnionWithin(List<Bounds> boxes, float z0, float z1, Extent full)
        {
            var u = new Extent();
            u.minX = u.minY = float.MaxValue;
            u.maxX = u.maxY = float.MinValue;
            u.minZ = z0;
            u.maxZ = z1;

            for (int i = 0; i < boxes.Count; i++)
            {
                Bounds b = boxes[i];
                if (b.max.z < z0 || b.min.z > z1) continue;
                if (b.min.x < u.minX) u.minX = b.min.x;
                if (b.max.x > u.maxX) u.maxX = b.max.x;
                if (b.min.y < u.minY) u.minY = b.min.y;
                if (b.max.y > u.maxY) u.maxY = b.max.y;
            }

            if (u.maxX < u.minX) u = full;   // 端面附近是空的 → 用整車的
            u.valid = u.maxX >= u.minX;
            return u;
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

        /// <summary>
        /// 把過道接到兩節車的實際端面之間。
        ///
        /// 預設是**「一條縫兩個半截」**：每個半截剛性咬在自己那節車的端面上、往縫裡伸，中間互相重疊。
        /// 為什麼不用一根會伸縮的直管：車在彎道上，兩節車的端面是不平行的；直管只能沿 A→B 拉長，
        /// 兩頭都貼不住端面 —— 外側就開一個楔形缺口（直走看不出來，一轉彎就露）。
        /// 兩個半截各自跟著自己的車轉，怎麼彎都咬得住，重疊量吃掉角度差。
        /// </summary>
        public void Place()
        {
            ResolveConvoy();
            if (convoy == null || convoy.cars == null || convoy.cars.Length < 2) return;
            if (links == null || links.Length == 0) return;
            if (extents == null || extents.Length != convoy.cars.Length) Measure();

            int seams = convoy.cars.Length - 1;
            bool halves = splitHalves && links.Length >= seams * 2;

            // 模式三：一根主體 + 兩端程序生成的橡膠套（主體可以是你的 prefab）
            bool collarsMode = collarSleeves && seams > 0
                && links.Length >= seams && collars != null && collars.Length >= seams * 2;

            for (int s = 0; s < seams; s++)
            {
                Vector3 a = Port(s, false);        // 前一節的車尾端面
                Vector3 b = Port(s + 1, true);     // 後一節的車頭端面
                float gap = Vector3.Distance(a, b);

                Transform linkA = collarsMode ? links[s] : (halves ? links[s * 2] : links[s]);
                Transform linkB = halves && !collarsMode ? links[s * 2 + 1] : null;
                Transform colA = collarsMode ? collars[s * 2] : null;
                Transform colB = collarsMode ? collars[s * 2 + 1] : null;

                // 起步時車尾幾節會被 Clamp 在起點、疊在一起，那幾條不畫
                if (gap < minSpan)
                {
                    if (linkA != null) SetActive(linkA, false);
                    if (linkB != null) SetActive(linkB, false);
                    if (colA != null) SetActive(colA, false);
                    if (colB != null) SetActive(colB, false);
                    continue;
                }

                if (collarsMode)
                {
                    if (linkA != null) SetActive(linkA, true);
                    if (colA != null) SetActive(colA, true);
                    if (colB != null) SetActive(colB, true);
                    PlaceBodyWithSleeves(s, linkA, a, b, gap);
                }
                else if (halves)
                {
                    if (linkA != null)
                    {
                        SetActive(linkA, true);
                        PlaceHalf(linkA, s, a, -convoy.cars[s].forward, gap);
                    }
                    if (linkB != null)
                    {
                        SetActive(linkB, true);
                        PlaceHalf(linkB, s + 1, b, convoy.cars[s + 1].forward, gap);
                    }
                }
                else if (linkA != null)
                {
                    SetActive(linkA, true);
                    PlaceWhole(linkA, s, a, b, gap);
                }
            }

            // 多出來的物件（換過車廂數量、或舊場景）收起來
            int used = collarsMode ? seams : (halves ? seams * 2 : seams);
            for (int i = used; i < links.Length; i++)
                if (links[i] != null) SetActive(links[i], false);
            int usedCollars = collarsMode ? seams * 2 : 0;
            for (int i = usedCollars; i < collars.Length; i++)
                if (collars[i] != null) SetActive(collars[i], false);

            if (!warnedCount)
            {
                bool ok = collarsMode || links.Length == seams || links.Length == seams * 2;
                if (!ok)
                {
                    warnedCount = true;
                    Debug.LogWarning(string.Format(
                        "[列车] 過道物件 {0} 個、車廂 {1} 節：數量對不上，請重新點一次菜单 ⑤ 重建。",
                        links.Length, convoy.cars.Length));
                }
            }
        }

        /// <summary>
        /// 一根主體（你的 prefab／占位長方體）跨在縫中間，兩端各接一個程序生成的橡膠套。
        /// 主體是剛性的、只沿 A→B；**橡膠套負責吃掉角度差**：一端貼著車廂真正的端面框（用車自己的
        /// right/up），另一端貼著主體的端面框，中間就是一片梯形／扭曲的皮 —— 彎道那個楔形洞就是它補的。
        /// </summary>
        void PlaceBodyWithSleeves(int seamIndex, Transform body, Vector3 a, Vector3 b, float gap)
        {
            Transform carA = convoy.cars[seamIndex];
            Transform carB = convoy.cars[seamIndex + 1];

            float dirLen = Mathf.Max(1e-4f, gap);
            Vector3 dir = (b - a) / dirLen;
            Vector3 up = carA != null ? carA.up : Vector3.up;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;

            float sleeve = Mathf.Clamp(sleeveLength, 0f, gap * 0.45f);
            float bodyLen = Mathf.Max(0.05f, gap - 2f * sleeve);

            if (body != null)
            {
                body.position = (a + b) * 0.5f + Vector3.up * lift;
                body.rotation = Quaternion.LookRotation(dir, up);

                Vector3 ps = body.parent != null ? body.parent.lossyScale : Vector3.one;
                Vector3 sc = body.localScale;
                sc.z = bodyLen / AbsOr1(ps.z);
                body.localScale = sc;
            }

            // 兩端的接點框：有 Gangway_F / Gangway_R 錨點就用錨點（位置／朝向／寬高都能指定），
            // 沒有就用「端面附近的實測截面」。這是「貼不貼合」的關鍵 —— 用整車 AABB 的寬高會比門框大一圈。
            Vector3 posA, rightA, upA, posB, rightB, upB;
            float wA, hA, wB, hB;
            ConnectionFrame(seamIndex, false, out posA, out rightA, out upA, out wA, out hA);
            ConnectionFrame(seamIndex + 1, true, out posB, out rightB, out upB, out wB, out hB);

            float w = Mathf.Min(wA, wB);
            float h = Mathf.Min(hA, hB);

            // 主體兩端的世界 frame（主體是單位長度模型，長度 = bodyLen）
            Vector3 fwd = Quaternion.LookRotation(dir, up) * Vector3.forward;
            Vector3 mid = (a + b) * 0.5f + Vector3.up * lift;
            Vector3 bodyEndA = mid - fwd * (bodyLen * 0.5f);
            Vector3 bodyEndB = mid + fwd * (bodyLen * 0.5f);
            Vector3 rightB0 = Quaternion.LookRotation(dir, up) * Vector3.right;
            Vector3 upB0 = Quaternion.LookRotation(dir, up) * Vector3.up;

            BuildSleeve(collars[seamIndex * 2], posA, rightA, upA, bodyEndA, rightB0, upB0, w, h);
            BuildSleeve(collars[seamIndex * 2 + 1], posB, rightB, upB, bodyEndB, rightB0, upB0, w, h);
        }

        /// <summary>
        /// 接點框：位置 + 朝向 + 開口寬高。
        /// 有 Gangway_F / Gangway_R 錨點 → 用它（位置、旋轉、scale.x/y 當寬高；scale 是 1 就用實測截面）。
        /// 沒有 → 量到的「端面附近截面」+ 車體朝向。
        /// </summary>
        bool ConnectionFrame(int index, bool front, out Vector3 pos, out Vector3 right, out Vector3 up, out float w, out float h)
        {
            pos = Vector3.zero;
            right = Vector3.right;
            up = Vector3.up;
            w = 0.6f;
            h = 1.2f;

            Transform car = convoy.cars[index];
            if (car == null) return false;

            Transform anchor = car.Find(front ? "Gangway_F" : "Gangway_R");
            if (anchor != null)
            {
                pos = anchor.position;
                right = anchor.right;
                up = anchor.up;

                Vector3 s = anchor.lossyScale;
                bool sized = Mathf.Abs(s.x - 1f) > 0.001f || Mathf.Abs(s.y - 1f) > 0.001f;
                if (sized)
                {
                    // 錨點的 scale.x / scale.y 就是門框寬高（直接採用，不再縮）
                    w = Mathf.Max(0.05f, Mathf.Abs(s.x));
                    h = Mathf.Max(0.05f, Mathf.Abs(s.y));
                }
                else
                {
                    float sw, sh;
                    if (SectionOf(index, front, out sw, out sh)) { w = sw; h = sh; }
                }
                return true;
            }

            pos = Port(index, front);
            right = car.right;
            up = car.up;

            float ww, hh;
            if (!SectionOf(index, front, out ww, out hh)) return false;
            w = ww;
            h = hh;
            return true;
        }

        /// <summary>把一個橡膠套的 8 個頂點算出來（世界座標）。車端框 ↔ 主體端框，四面 + 反面。</summary>
        void BuildSleeve(Transform collar, Vector3 cCar, Vector3 rCar, Vector3 uCar,
                         Vector3 cBody, Vector3 rBody, Vector3 uBody, float w, float h)
        {
            if (collar == null) return;

            MeshFilter mf = collar.GetComponent<MeshFilter>();
            if (mf == null) return;

            Mesh mesh = mf.sharedMesh;
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = "GangwaySleeve";
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
            }

            MeshRenderer mr = collar.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial == null) mr.sharedMaterial = SleeveMaterial();

            // 頂點用世界座標：物件釘在 identity，掛在哪個父物件下都不影響（父物件縮放要還原）
            collar.position = Vector3.zero;
            collar.rotation = Quaternion.identity;
            if (collar.parent != null)
            {
                Vector3 ps = collar.parent.lossyScale;
                collar.localScale = new Vector3(1f / AbsOr1(ps.x), 1f / AbsOr1(ps.y), 1f / AbsOr1(ps.z));
            }

            float hw = w * 0.5f, hh = h * 0.5f;

            // ★ 兩端框的「正面」必須同向，否則對應角點會接到對面去 —— 四片牆會扭成蝴蝶結，
            //   看起來就像把入口／出口封死了（車端框的法線朝車外，主體端框朝縫裡，天生相反）。
            Vector3 axis = cBody - cCar;
            if (axis.sqrMagnitude < 1e-6f) axis = Vector3.forward;
            axis.Normalize();
            if (Vector3.Dot(Vector3.Cross(rCar, uCar), axis) < 0f) rCar = -rCar;
            if (Vector3.Dot(Vector3.Cross(rBody, uBody), axis) < 0f) rBody = -rBody;

            // 車端那一圈往車廂裡塞一點：接縫就被車體蓋住，不會看到一圈「浮在門口」的邊。
            cCar -= axis * Mathf.Max(0f, tuck);

            // 主體那一圈也往主體裡塞 1 公分：不然它會跟主體 prefab 的端面**共平面**，
            // 深度一樣 → 每幀比大小 → 整片閃爍（z-fighting）。
            cBody += axis * 0.01f;

            Vector3[] v = new Vector3[8];
            v[0] = cCar - rCar * hw - uCar * hh;
            v[1] = cCar + rCar * hw - uCar * hh;
            v[2] = cCar + rCar * hw + uCar * hh;
            v[3] = cCar - rCar * hw + uCar * hh;
            v[4] = cBody - rBody * hw - uBody * hh;
            v[5] = cBody + rBody * hw - uBody * hh;
            v[6] = cBody + rBody * hw + uBody * hh;
            v[7] = cBody - rBody * hw + uBody * hh;

            // ★ 只建「一面」。以前為了保險把正反兩面都塞進去 —— 但那兩片三角形**完全共平面**，
            //   深度一樣，每幀誰先誰後不固定，畫面就是一直閃。雙面改由材質的 Cull Off 負責。
            int[] tris = new int[4 * 6];
            int t = 0;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) & 3;
                tris[t++] = i; tris[t++] = 4 + i; tris[t++] = 4 + j;
                tris[t++] = i; tris[t++] = 4 + j; tris[t++] = j;
            }

            mesh.Clear();
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        Material cachedSleeveMat;

        /// <summary>
        /// 橡膠套用的材質。幾何只建一面，**雙面靠材質的 Cull Off**（比塞重複三角形乾淨得多 ——
        /// 兩片共平面的三角形深度一樣，每幀誰先誰後不固定，畫面就是一直閃）。
        /// </summary>
        Material SleeveMaterial()
        {
            if (cachedSleeveMat != null) return cachedSleeveMat;

            if (sleeveMaterial != null)
            {
                // 使用者給的材質：做一份執行期副本再改，不動他的資產
                cachedSleeveMat = new Material(sleeveMaterial)
                {
                    name = sleeveMaterial.name + "（過道套）",
                    hideFlags = HideFlags.DontSave
                };
            }
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) return null;

                cachedSleeveMat = new Material(sh) { name = "GangwaySleeve", hideFlags = HideFlags.DontSave };
                cachedSleeveMat.color = new Color(0.07f, 0.07f, 0.08f, 1f);
            }

            if (cachedSleeveMat.HasProperty("_Cull")) cachedSleeveMat.SetFloat("_Cull", 0f);          // URP / Standard
            if (cachedSleeveMat.HasProperty("_CullMode")) cachedSleeveMat.SetFloat("_CullMode", 0f);  // 其他 shader 寫法

            return cachedSleeveMat;
        }

        /// <summary>一個半截：從自己那節車的端面往縫裡伸，長度 = 半個縫 + 重疊 + 插進車廂的量。</summary>
        void PlaceHalf(Transform link, int carIndex, Vector3 port, Vector3 dir, float gap)
        {
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            dir.Normalize();

            float overlap = Mathf.Max(0f, halvesOverlap);
            float intoCar = Mathf.Max(0f, tuck);
            float halfLen = gap * 0.5f + overlap + intoCar;

            // 外端插進車廂 intoCar，內端伸到縫的一半 + overlap
            Vector3 center = port + dir * ((gap * 0.5f + overlap - intoCar) * 0.5f);

            Transform car = convoy.cars[carIndex];
            Vector3 up = car != null ? car.up : Vector3.up;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;

            link.position = center + Vector3.up * lift;
            link.rotation = Quaternion.LookRotation(dir, up);

            Vector3 ps = link.parent != null ? link.parent.lossyScale : Vector3.one;
            Vector3 sc = link.localScale;

            if (autoCrossSection)
            {
                float w, h;
                if (SectionOf(carIndex, out w, out h))
                {
                    sc.x = w / AbsOr1(ps.x);
                    sc.y = h / AbsOr1(ps.y);
                }
            }
            sc.z = halfLen / AbsOr1(ps.z);
            link.localScale = sc;
        }

        /// <summary>舊模式：一根沿 A→B 拉長／縮短的直管。彎道上會露楔形缺口，只留給舊場景。</summary>
        void PlaceWhole(Transform link, int seamIndex, Vector3 a, Vector3 b, float dist)
        {
            Vector3 d = b - a;
            Vector3 mid = (a + b) * 0.5f;

            float w, h;
            float wa, ha, wb, hb;
            bool hasA = SectionOf(seamIndex, out wa, out ha);
            bool hasB = SectionOf(seamIndex + 1, out wb, out hb);
            if (hasA && hasB) { w = Mathf.Min(wa, wb); h = Mathf.Min(ha, hb); }
            else { w = 0f; h = 0f; }

            Vector3 up = convoy.cars[seamIndex] != null ? convoy.cars[seamIndex].up : Vector3.up;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;

            link.position = mid + Vector3.up * lift;
            link.rotation = Quaternion.LookRotation(d / Mathf.Max(1e-4f, dist), up);

            Vector3 ps = link.parent != null ? link.parent.lossyScale : Vector3.one;
            Vector3 s = link.localScale;
            s.z = (dist + 2f * Mathf.Max(0f, tuck)) / AbsOr1(ps.z);
            if (w > 0.01f) s.x = w / AbsOr1(ps.x);
            if (h > 0.01f) s.y = h / AbsOr1(ps.y);
            link.localScale = s;
        }

        /// <summary>某節車的截面（已乘 crossShrink）。量不到回 false。</summary>
        bool SectionOf(int carIndex, out float width, out float height)
        {
            width = 0f; height = 0f;
            if (extents == null || carIndex < 0 || carIndex >= extents.Length) return false;
            if (!extents[carIndex].valid) return false;

            Extent e = extents[carIndex];
            float k = Mathf.Clamp(crossShrink, 0.2f, 1f);
            width = Mathf.Max(0.15f, (e.maxX - e.minX) * k);
            height = Mathf.Max(0.15f, (e.maxY - e.minY) * k);
            return true;
        }

        /// <summary>某節車「某一端」的截面（端面附近一個帶寬內的實測，已乘 crossShrink）。</summary>
        bool SectionOf(int carIndex, bool front, out float width, out float height)
        {
            width = 0f; height = 0f;

            Extent[] arr = front ? frontSections : rearSections;
            if (arr == null || carIndex < 0 || carIndex >= arr.Length) return false;

            Extent e = arr[carIndex];
            if (!e.valid) return false;

            // ★ 這裡不乘 crossShrink：橡膠套要「剛好貼住門框」，縮小就會四周留一圈縫。
            width = Mathf.Max(0.05f, e.maxX - e.minX);
            height = Mathf.Max(0.05f, e.maxY - e.minY);
            return true;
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

            var sb = new System.Text.StringBuilder("[列车] 断面实测（宽 × 高 × 长，米；括号内是端面附近的截面）：");
            for (int i = 0; i < extents.Length; i++)
            {
                if (!extents[i].valid) { sb.Append(" Car_").Append(i).Append("=?"); continue; }
                sb.Append(" Car_").Append(i).Append("=")
                  .Append((extents[i].maxX - extents[i].minX).ToString("F2")).Append("×")
                  .Append((extents[i].maxY - extents[i].minY).ToString("F2")).Append("×")
                  .Append((extents[i].maxZ - extents[i].minZ).ToString("F2"));

                if (rearSections != null && i < rearSections.Length && rearSections[i].valid)
                {
                    sb.Append("(端 ")
                      .Append((rearSections[i].maxX - rearSections[i].minX).ToString("F2")).Append("×")
                      .Append((rearSections[i].maxY - rearSections[i].minY).ToString("F2")).Append(")");
                }

                Transform car = convoy.cars != null && i < convoy.cars.Length ? convoy.cars[i] : null;
                if (car != null && (car.Find("Gangway_F") != null || car.Find("Gangway_R") != null))
                    sb.Append("[有锚点]");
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
