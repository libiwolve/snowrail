using System;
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

        public const string FileName = "rail_curve_winter304x216.json";
        public const string MapName = "winter304x216";

        /// <summary>
        /// 地形 + 路网 + 全部生成参数的哈希。任何一个变了，旧曲线都必须重导。
        /// 基底复用 <see cref="PcgBakedRailAppearance.Signature"/>（它已经把每格的 Index/X/Z/Height 与路网 JSON 拌进去了）。
        /// </summary>
        public static string Compute(MapData map, float step, float blend, float cornerRadius,
            float verticalSmooth, Vector3 rootOffset)
        {
            if (map == null) throw new ArgumentNullException("map");
            string tail = string.Format(
                "|schema{0}|step{1:0.####}|blend{2:0.####}|corner{3:0.####}|vs{4:0.####}|root{5:0.####},{6:0.####},{7:0.####}|railTop{8:0.####}",
                SchemaVersion, step, blend, cornerRadius, verticalSmooth,
                rootOffset.x, rootOffset.y, rootOffset.z, RailTopOffset);

            byte[] head = Encoding.UTF8.GetBytes(PcgBakedRailAppearance.Signature(map) + tail);
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(head)).Replace("-", "");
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

            if (map != null)
            {
                if (file.cols != map.Cols || file.rows != map.Rows)
                {
                    src.Reject = string.Format("权威曲线是 {0}×{1}，当前地图是 {2}×{3}：换图了，必须重导。",
                        file.cols, file.rows, map.Cols, map.Rows);
                    return src;
                }

                var root = new Vector3(file.rootOffset[0], file.rootOffset[1], file.rootOffset[2]);
                string now = RailCurveContract.Compute(map, file.step, file.blend, FirstCorner(file), file.verticalSmooth, root);
                if (now != file.signature)
                {
                    src.Reject = "地图或路网与这份曲线不匹配（signature 不符），必须重导。";
                    return src;
                }
            }

            src.File = file;
            src.Reject = null;
            return src;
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
                    if (d < bestD) { bestD = d; best = c; }
                }
            }
            return best;
        }
    }
}
