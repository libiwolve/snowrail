using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Train
{
    /// <summary>
    /// 铁路权威曲线的契约常量。**列车与铺轨两边都只认这里的值**，不许各自加抬升。
    /// 2026-11-08 与 Codex 约定：曲线 y = 平滑地形基线；轨面 = 曲线 y + <see cref="RailTopOffset"/>。
    /// </summary>
    public static class RailCurveContract
    {
        /// <summary>文件格式版本。结构一变就 +1，消费方版本不等直接拒绝，不做兼容猜测。</summary>
        public const int SchemaVersion = 2;

        /// <summary>轨面相对曲线 y 的共同抬升（米）。列车车根与钢轨顶都用它，别一边 0.06 一边 0.10。</summary>
        public const float RailTopOffset = 0.06f;

        /// <summary>曲线文件名：按当前地图区域自动拼（`rail_curve_winter304x216.json`）。换图不用改代码。</summary>
        public static string FileName { get { return MapDataLoader.FileFor("rail_curve_"); } }

        /// <summary>地图区域名，写进文件头供读端核对。</summary>
        public static string MapName { get { return MapDataLoader.Region; } }

        /// <summary>
        /// 地形 + 路网 + 全部生成参数的哈希。任何一个变了，旧曲线都必须重导。
        /// 基底复用 <see cref="PcgBakedRailAppearance.Signature"/>（它已经把每格的 Index/X/Z/Height 与路网 JSON 拌进去了）。
        /// </summary>
        public static string Compute(MapData map, float step, float blend, float cornerRadius,
            float verticalSmooth, Vector3 rootOffset)
        {
            if (map == null) throw new ArgumentNullException("map");
            // ★ 必须钉 InvariantCulture：小数字符在德/法语系统是逗号，签名会悄悄变。
            string tail = string.Format(CultureInfo.InvariantCulture,
                "|schema{0}|step{1:0.####}|blend{2:0.####}|corner{3:0.####}|vs{4:0.####}|root{5:0.####},{6:0.####},{7:0.####}|railTop{8:0.####}",
                SchemaVersion, step, blend, cornerRadius, verticalSmooth,
                rootOffset.x, rootOffset.y, rootOffset.z, RailTopOffset);

            byte[] head = Encoding.UTF8.GetBytes(PcgBakedRailAppearance.Signature(map) + tail);
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(head)).Replace("-", "");
        }

        /// <summary>
        /// 最终点数组的哈希。2026-11-09 与 Codex 约定：正式产物必须把**最终 p 数组**也钉进契约，
        /// 否则「连续线位」被换掉、或采样被重排，签名照样对得上。
        /// </summary>
        public static string HashPoints(float[] p)
        {
            if (p == null) return "";
            var sb = new StringBuilder(p.Length * 12);
            for (int i = 0; i < p.Length; i++)
            {
                sb.Append(p[i].ToString("0.####", CultureInfo.InvariantCulture));
                sb.Append(i % 3 == 2 ? ';' : ',');
            }
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "");
        }

        /// <summary>
        /// 整包哈希：**全包一份**，逐条曲线带上 pathId 与点数，避免「多条路径拼起来」和「逐条比较」两种口径打架。
        /// </summary>
        public static string HashPackage(RailCurve[] curves)
        {
            if (curves == null) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < curves.Length; i++)
            {
                RailCurve c = curves[i];
                if (c == null) continue;
                sb.Append(c.pathId).Append('|').Append(c.p == null ? 0 : c.p.Length / 3)
                  .Append('|').Append(HashPoints(c.p)).Append('\n');
            }
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "");
        }

        /// <summary>
        /// 发布签名：地形/参数签名 + 最终点数组哈希 + 算法与地形版本，一起拌进最终签名。
        /// 只有导出端（菜单⑦ / <see cref="RailCurvePublisher"/>）能写，美术层不得代签。
        /// </summary>
        public static string SignPublished(string baseSignature, string pHash, string algorithm, string terrainRevision)
        {
            string tail = string.Format(CultureInfo.InvariantCulture, "|p{0}|alg{1}|terr{2}",
                pHash ?? "", algorithm ?? "", terrainRevision ?? "");
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes((baseSignature ?? "") + tail))).Replace("-", "");
        }

        /// <summary>
        /// 读端验签：**两套契约各自严格，互不放行**（2026-11-09 Codex §26）。
        /// · 旧基础契约（现役 304×216 曲线）：只有 <c>signature</c>，按 <see cref="Compute"/> 重算比对；
        /// · 新发布契约（P1 / continuous）：必须齐 pHash + algorithm + terrainRevision，按 <see cref="SignPublished"/> 比对。
        /// 缺字段的新契约**拒绝**，不当作旧格式放行。返回 null = 通过。
        /// </summary>
        public static string Verify(RailCurveFile f, MapData map, Vector3 rootOffset)
        {
            if (f == null) return "权威曲线为空。";
            float corner = f.curves != null && f.curves.Length > 0 ? f.curves[0].cornerRadius : 4f;

            bool looksPublished = !string.IsNullOrEmpty(f.pHash)
                || !string.IsNullOrEmpty(f.algorithm)
                || !string.IsNullOrEmpty(f.terrainRevision)
                || (!string.IsNullOrEmpty(f.alignment) && f.alignment.StartsWith("continuous", StringComparison.Ordinal));

            if (!looksPublished)
            {
                // 旧基础契约：别把组员正在用的旧沙盘铁路一刀切拒掉。
                string legacy = Compute(map, f.step, f.blend, corner, f.verticalSmooth, rootOffset);
                if (legacy != f.signature) return "地图或路网与这份曲线不匹配（旧版基础签名不符），必须重导。";
                return null;
            }

            if (string.IsNullOrEmpty(f.pHash)) return "发布契约缺 pHash（新契约必须完整，不能当旧格式放行）。";
            if (string.IsNullOrEmpty(f.algorithm)) return "发布契约缺 algorithm。";
            if (string.IsNullOrEmpty(f.terrainRevision)) return "发布契约缺 terrainRevision。";

            string phash = HashPackage(f.curves);
            if (phash != f.pHash) return "曲线采样点与 pHash 不符（文件被改过或没重新发布）。";

            string baseSig = Compute(map, f.step, f.blend, corner, f.verticalSmooth, rootOffset);
            string now = SignPublished(baseSig, f.pHash, f.algorithm, f.terrainRevision);
            if (now != f.signature) return "地图/路网/算法参数与这份曲线不匹配（发布签名不符），必须重新发布。";
            return null;
        }
    }

    [Serializable]
    public sealed class RailCurve
    {
        public string pathId;          // 版本内唯一：group:index:首格-末格
        public string group;           // trunk / branches / loops / dead_ends
        public int index;
        public int cells;              // 源路径格数
        public int[] sourceCellIds;    // 源格号序列（诊断与净空检查用，不代表曲线实际覆盖格）
        public float length;           // 弧长（米）
        public float step;             // 实际等距 = length/(n-1)
        public float cornerRadius;
        public float[] p;              // x,y,z 交错，世界坐标
        public float[] t;              // tx,tz 交错，水平单位切线
    }

    [Serializable]
    public sealed class RailCurveFile
    {
        public int schemaVersion;
        public string map;
        public int cols;
        public int rows;
        public float cellW;
        public string signature;       // 见 RailCurveContract.Compute
        public float[] rootOffset;     // 导出时实际用的地图根偏移 x,y,z
        public float railTopOffset;    // 轨面共同抬升
        public float step;             // 名义采样步长（签名用；实际等距见每条曲线的 step）
        public float blend;
        public float verticalSmooth;
        public string alignment;       // cell-center（逐格折线）/ continuous（允许偏离格心的连续线位）
        public string pHash;           // 最终 p 数组哈希（见 RailCurveContract.HashPoints）
        public string algorithm;       // 算法与参数串（rdp/minseg/fillet/vsmooth/maxg/dev/lam）
        public string terrainRevision; // 地形归档 revision（Codex 的 MapArchives/<map>/manifest.json）
        public string mapRevision;     // 约定字段（与 terrainRevision 同值，读端按这个认；两个都留着追溯）
        public string signedAt;        // 发布签名时间（UTC ISO8601）
        public RailCurve[] curves;
    }

    /// <summary>
    /// 权威曲线的**只读**读端。铺轨与列车都从这里取，谁也不许自己从格心重算。
    /// 用法：
    /// <code>
    /// var src = RailCurveSource.Load(map);      // map 从 MapDataLoader 拿
    /// if (!src.IsValid) { Debug.LogError(src.Reject); return; }
    /// RailCurve c = src.Find("trunk:4:...") ?? src.Curves[0];
    /// </code>
    /// </summary>
    public sealed class RailCurveSource
    {
        public RailCurveFile File { get; private set; }

        /// <summary>不为空表示这份文件不能用（版本不符 / 签名不符 / 尺寸不符），内容就是人话原因。</summary>
        public string Reject { get; private set; }

        public bool IsValid { get { return File != null && string.IsNullOrEmpty(Reject); } }
        public RailCurve[] Curves { get { return File == null ? new RailCurve[0] : File.curves; } }
        public float RailTopOffset { get { return File == null ? RailCurveContract.RailTopOffset : File.railTopOffset; } }
        public Vector3 RootOffset
        {
            get
            {
                if (File == null || File.rootOffset == null || File.rootOffset.Length < 3) return Vector3.zero;
                return new Vector3(File.rootOffset[0], File.rootOffset[1], File.rootOffset[2]);
            }
        }

        public static string PathOf(string fileName)
        {
            return Path.Combine(Application.streamingAssetsPath,
                string.IsNullOrEmpty(fileName) ? RailCurveContract.FileName : fileName);
        }

        /// <summary>从 StreamingAssets 读并校验。<paramref name="map"/> 传 null 时只查版本与尺寸，不查签名。</summary>
        public static RailCurveSource Load(MapData map, string fileName = null)
        {
            var src = new RailCurveSource();
            string path = PathOf(fileName);
            if (!System.IO.File.Exists(path)) { src.Reject = "找不到权威曲线：" + path; return src; }

            RailCurveFile file;
            try { file = JsonUtility.FromJson<RailCurveFile>(System.IO.File.ReadAllText(path, Encoding.UTF8)); }
            catch (Exception e) { src.Reject = "权威曲线读不出来：" + e.Message; return src; }

            if (file == null || file.curves == null || file.curves.Length == 0)
            { src.Reject = "权威曲线是空的：" + path; return src; }

            if (file.schemaVersion != RailCurveContract.SchemaVersion)
            {
                src.Reject = string.Format("权威曲线格式版本 {0} ≠ 当前 {1}，请重新点「Snowrail/列车/③ 导出轨道平滑曲线」。",
                    file.schemaVersion, RailCurveContract.SchemaVersion);
                return src;
            }

            if (file.rootOffset == null || file.rootOffset.Length < 3)
            {
                src.Reject = "权威曲线缺少 rootOffset（旧版文件），必须重导。";
                return src;
            }

            if (map != null)
            {
                if (file.cols != map.Cols || file.rows != map.Rows)
                {
                    src.Reject = string.Format("权威曲线是 {0}×{1}，当前地图是 {2}×{3}：换图了，必须重导。",
                        file.cols, file.rows, map.Cols, map.Rows);
                    return src;
                }

                var root = new Vector3(file.rootOffset[0], file.rootOffset[1], file.rootOffset[2]);
                // ★ 统一成「发布签名」一种口径（2026-11-09 Codex §25）：读者必须按发布规则重算，
                //   不能用 Compute(base) 直接比 —— 发布端签的是 SignPublished(base, pHash, 算法, 地形)。
                string bad2 = RailCurveContract.Verify(file, map, root);
                if (bad2 != null)
                {
                    src.Reject = bad2;
                    return src;
                }
            }

            // 字段级体检：坏一条就整份拒绝，别让半份数据把列车带沟里。
            string bad = CheckCurves(file);
            if (bad != null) { src.Reject = bad; return src; }

            src.File = file;
            src.Reject = null;
            return src;
        }

        static string CheckCurves(RailCurveFile f)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < f.curves.Length; i++)
            {
                RailCurve c = f.curves[i];
                if (c == null) return string.Format("第 {0} 条曲线是 null。", i);
                if (string.IsNullOrEmpty(c.pathId)) return string.Format("第 {0} 条曲线缺 pathId。", i);
                if (!seen.Add(c.pathId)) return "pathId 重复：" + c.pathId;
                if (c.p == null || c.p.Length < 6 || c.p.Length % 3 != 0)
                    return string.Format("{0} 的采样点数组长度不合法（{1}，应为 3 的倍数且 ≥6）。",
                        c.pathId, c.p == null ? 0 : c.p.Length);
                if (c.t != null && c.t.Length != (c.p.Length / 3) * 2)
                    return string.Format("{0} 的切线与采样点数量不匹配。", c.pathId);
                if (!(c.length > 0f) || float.IsNaN(c.length) || float.IsInfinity(c.length))
                    return string.Format("{0} 的弧长不合法（{1}）。", c.pathId, c.length);
                if (!(c.step > 0f) || float.IsNaN(c.step) || float.IsInfinity(c.step))
                    return string.Format("{0} 的采样步长不合法（{1}）。", c.pathId, c.step);
                for (int k = 0; k < c.p.Length; k++)
                {
                    float v = c.p[k];
                    if (float.IsNaN(v) || float.IsInfinity(v))
                        return string.Format("{0} 第 {1} 个采样分量不是有限数。", c.pathId, k);
                }
                // pHash 是**整包一份**，在 RailCurveContract.Verify 里统一核对，这里不逐条比（两种口径会打架）。
            }
            return null;
        }

        static float FirstCorner(RailCurveFile f)
        {
            return f.curves != null && f.curves.Length > 0 ? f.curves[0].cornerRadius : 4f;
        }

        public RailCurve Find(string pathId)
        {
            if (File == null || string.IsNullOrEmpty(pathId)) return null;
            for (int i = 0; i < File.curves.Length; i++)
                if (File.curves[i].pathId == pathId) return File.curves[i];
            return null;
        }

        /// <summary>离某个世界坐标最近的曲线（按全部采样点算，只用于"我在哪条线上"这类粗查询）。</summary>
        public RailCurve Nearest(Vector3 world)
        {
            float ignored;
            return Nearest(world, out ignored);
        }

        /// <summary>同上，并把最近点的**投影弧长**带出来（采样点精度，别当精确投影用）。</summary>
        public RailCurve Nearest(Vector3 world, out float arcLength)
        {
            arcLength = 0f;
            RailCurve best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Curves.Length; i++)
            {
                RailCurve c = Curves[i];
                float[] p = c.p;
                if (p == null) continue;
                for (int k = 0; k + 2 < p.Length; k += 3)
                {
                    float dx = p[k] - world.x, dz = p[k + 2] - world.z;
                    float d = dx * dx + dz * dz;
                    if (d < bestD) { bestD = d; best = c; arcLength = (k / 3) * c.step; }
                }
            }
            return best;
        }
    }
}
