using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Train
{
    /// <summary>发布输入。全部显式传，**不读默认地图/默认文件名**（2026-11-09 Codex §24）。</summary>
    public struct RailCurvePublishInput
    {
        public string inputPath;        // 已落盘的最终曲线（含连续线位）
        public string outputPath;       // 发布产物；与输入相同则原地覆盖
        public string mapName;          // 本次地图身份（空 = 保留文件里的，绝不擅自写成默认区）
        public Vector3 rootOffset;      // 本次生成实际用的地图根偏移
        public string terrainRevision;  // 地形归档 revision（MapArchives/<map>/manifest.json 的 mapRevision）
        public string algorithm;        // 本次生成实际参数串（空 = 保留文件里的，别让调用方猜）
        public string stationsPath;     // 可选：站区表，发布时同步写入同一个 pHash
        public string railPath;         // 可选：线路文件（含 crossings），发布时同步写入同一个 pHash
    }

    /// <summary>
    /// 权威曲线发布器。**编辑器菜单与外部集成走同一个方法**，不许各自复制签名实现。
    /// 只做：算整包 pHash → 按发布规则签名 → 落盘（并给站区表盖上同一个 pHash）。
    /// 几何检查由生成端报告负责，签名不替代它。
    /// </summary>
    public static class RailCurvePublisher
    {
        public static bool Publish(MapData map, RailCurvePublishInput input,
            out RailCurveFile file, out string message)
        {
            file = null;
            if (map == null) { message = "没有准备好的 MapData（需要已 Apply 布局的地图）。"; return false; }
            if (string.IsNullOrEmpty(input.inputPath)) { message = "没给输入文件路径。"; return false; }
            if (!File.Exists(input.inputPath)) { message = "找不到输入曲线：" + input.inputPath; return false; }

            RailCurveFile f;
            try { f = JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(input.inputPath, Encoding.UTF8)); }
            catch (Exception e) { message = "曲线读不出来：" + e.Message; return false; }

            if (f == null || f.curves == null || f.curves.Length == 0) { message = "曲线文件里没有线路。"; return false; }
            if (f.cols != map.Cols || f.rows != map.Rows)
            {
                message = string.Format("曲线是 {0}×{1}，地图是 {2}×{3}：换图了，必须重新生成。",
                    f.cols, f.rows, map.Cols, map.Rows);
                return false;
            }

            // 参数最终值：调用方给了就用，没给就沿用生成端写进文件里的（不猜、不套默认）
            string algorithm = string.IsNullOrEmpty(input.algorithm) ? f.algorithm : input.algorithm;
            if (string.IsNullOrEmpty(algorithm))
            {
                message = "缺 algorithm：生成端必须把实际参数写进曲线根级，发布器不替你猜。";
                return false;
            }
            string terrain = input.terrainRevision ?? f.terrainRevision ?? "";
            if (string.IsNullOrEmpty(terrain))
            {
                message = "缺 terrainRevision：发布契约要求非空（P1 用 MapArchives/<map>/manifest.json 的 mapRevision）。";
                return false;
            }

            float corner = f.curves[0].cornerRadius;
            string baseSig = RailCurveContract.Compute(map, f.step, f.blend, corner, f.verticalSmooth, input.rootOffset);
            string phash = RailCurveContract.HashPackage(f.curves);

            f.schemaVersion = RailCurveContract.SchemaVersion;
            if (!string.IsNullOrEmpty(input.mapName)) f.map = input.mapName;
            f.cellW = map.CellW;
            f.rootOffset = new[] { input.rootOffset.x, input.rootOffset.y, input.rootOffset.z };
            f.railTopOffset = RailCurveContract.RailTopOffset;
            f.pHash = phash;
            f.algorithm = algorithm;
            f.terrainRevision = terrain;
            f.mapRevision = terrain;   // 约定字段：读端按 mapRevision 认（terrainRevision 保留追溯）
            f.signedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            f.signature = RailCurveContract.SignPublished(baseSig, phash, f.algorithm, f.terrainRevision);

            string outPath = string.IsNullOrEmpty(input.outputPath) ? input.inputPath : input.outputPath;
            string curveText = JsonUtility.ToJson(f, true);

            // ★ 先全部校验、再统一落盘：railPath / stationsPath 显式给了就必须成功，否则整次发布失败且不改任何文件
            string stationText = null, stationNote = "";
            if (!string.IsNullOrEmpty(input.stationsPath))
            {
                if (!TryPrepareStations(input.stationsPath, phash, terrain, out stationText, out stationNote))
                {
                    message = "站区表不通过，整次发布取消（未写任何文件）：" + stationNote;
                    return false;
                }
            }
            string railText = null, railNote = "";
            if (!string.IsNullOrEmpty(input.railPath))
            {
                if (!TryPrepareRail(input.railPath, phash, terrain, f.curves[0], Path.GetFileName(outPath), map, input.rootOffset,
                        out railText, out railNote))
                {
                    message = "线路文件不通过，整次发布取消（未写任何文件）：" + railNote;
                    return false;
                }
            }

            string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(Path.GetFullPath(outPath), curveText, new UTF8Encoding(false));
            if (stationText != null) File.WriteAllText(Path.GetFullPath(input.stationsPath), stationText, new UTF8Encoding(false));
            if (railText != null) File.WriteAllText(Path.GetFullPath(input.railPath), railText, new UTF8Encoding(false));

            int pts = 0;
            for (int i = 0; i < f.curves.Length; i++) pts += f.curves[i].p == null ? 0 : f.curves[i].p.Length / 3;
            message = string.Format(
                "已发布 {0}\n  地图 {1} / 曲线 {2} 条 / 采样点 {3}\n  地形 revision {4}\n  整包 pHash {5}\n  算法 {6}\n  签名 {7}{8}{9}",
                outPath, f.map, f.curves.Length, pts, f.terrainRevision, phash, f.algorithm, f.signature, stationNote, railNote);
            file = f;
            return true;
        }

        /// <summary>给站区表盖上同一个 pHash 与 revision（站区与曲线必须同版本，2026-11-09 Codex §26）。</summary>
        static bool TryPrepareStations(string stationsPath, string phash, string terrainRevision,
            out string newText, out string note)
        {
            newText = null; note = "";
            if (!File.Exists(stationsPath)) { note = "站区表未找到：" + stationsPath; return false; }
            RailStationTable table;
            try { table = JsonUtility.FromJson<RailStationTable>(File.ReadAllText(stationsPath, Encoding.UTF8)); }
            catch (Exception e) { note = "站区表读不出来：" + e.Message; return false; }
            if (table == null || table.stations == null || table.stations.Length == 0)
            { note = "站区表是空的。"; return false; }
            table.pHash = phash;
            table.mapRevision = terrainRevision;
            for (int i = 0; i < table.stations.Length; i++)
                if (table.stations[i] != null) table.stations[i].mapRevision = terrainRevision;
            newText = JsonUtility.ToJson(table, true);
            note = string.Format("\n  站区表 {0} 站已盖 pHash（同一版本）", table.stations.Length);
            return true;
        }

        /// <summary>
        /// 给线路文件（含 crossings）盖上同一个「整包」pHash。
        /// 来源校验不看文件名，看**几何证据**：crossings 的 sStart/sEnd 上的 railTopY 必须与本次曲线同一弧长处的
        /// p.y+RailTopOffset 对上（容差 0.05 米）。同长度但不同线位的文件会被拒（2026-11-09 Codex §39）。
        /// 写回是文本级注入（只加/换一个 publish 块），不动其它字段。
        /// </summary>
        static bool TryPrepareRail(string railPath, string phash, string terrainRevision, RailCurve curve, string curveFile,
            MapData map, Vector3 rootOffset, out string newText, out string note)
        {
            newText = null; note = "";
            if (!File.Exists(railPath)) { note = "线路文件未找到：" + railPath; return false; }
            string text;
            try { text = File.ReadAllText(railPath, Encoding.UTF8); }
            catch (Exception e) { note = "线路文件读不出来：" + e.Message; return false; }

            RailProbe probe = null;
            try { probe = JsonUtility.FromJson<RailProbe>(text); }
            catch (Exception e) { note = "线路文件解析失败：" + e.Message; return false; }
            if (probe == null || probe.crossings == null || probe.crossings.Length == 0)
            { note = "线路文件没有 crossings。"; return false; }

            float declared = ReadNumber(text, "\"curveLength\"");
            if (declared > 0f && Mathf.Abs(declared - curve.length) > 0.05f)
            {
                note = string.Format(CultureInfo.InvariantCulture,
                    "线路 curveLength {0:0.###} 与曲线 {1:0.###} 不符。", declared, curve.length);
                return false;
            }
            string declaredFile = ReadString(text, "\"curveFile\"");
            if (!string.IsNullOrEmpty(declaredFile) && declaredFile != curveFile)
            {
                note = string.Format("线路文件指向 {0}，本次曲线是 {1}。", declaredFile, curveFile);
                return false;
            }

            // ★ 几何同源：逐处 crossings 的高程必须落在本次曲线上（文件名/长度都不算证据）
            for (int i = 0; i < probe.crossings.Length; i++)
            {
                RailProbeCrossing c = probe.crossings[i];
                if (c == null || c.railTopY == null || c.railTopY.Length < 2)
                { note = string.Format("第 {0} 处 crossing 缺 railTopY。", i); return false; }
                if (!TryElevationAt(curve, c.sStart, out float ys) || !TryElevationAt(curve, c.sEnd, out float ye))
                {
                    note = string.Format("第 {0} 处 crossing 的弧长超出曲线（{1:0.#}~{2:0.#} / 全长 {3:0.#}）。",
                        i, c.sStart, c.sEnd, curve.length);
                    return false;
                }
                float topS = ys + RailCurveContract.RailTopOffset;
                float topE = ye + RailCurveContract.RailTopOffset;
                if (Mathf.Abs(topS - c.railTopY[0]) > 0.05f || Mathf.Abs(topE - c.railTopY[1]) > 0.05f)
                {
                    note = string.Format(CultureInfo.InvariantCulture,
                        "第 {0} 处 crossing 的轨顶 {1:0.###}/{2:0.###} 与曲线同位 {3:0.###}/{4:0.###} 不符（crossings 不是这条曲线算的）。",
                        i, c.railTopY[0], c.railTopY[1], topS, topE);
                    return false;
                }

                // ★ XZ 指纹：端点高度对不上只是弱证据（平移 XZ 不改高度），所以还要比生成端写下的格号
                int gs = CellIdAt(curve, c.sStart, map, rootOffset);
                int gm = CellIdAt(curve, (c.sStart + c.sEnd) * 0.5f, map, rootOffset);
                int ge = CellIdAt(curve, c.sEnd, map, rootOffset);
                if (c.startCellId <= 0 && c.midCellId <= 0 && c.endCellId <= 0)
                {
                    note = string.Format("第 {0} 处 crossing 缺 startCellId/midCellId/endCellId（生成端必须写，发布器不补来源）。", i);
                    return false;
                }
                if (c.startCellId != gs || c.midCellId != gm || c.endCellId != ge)
                {
                    note = string.Format("第 {0} 处 crossing 的格号 {1}/{2}/{3} 与曲线同位 {4}/{5}/{6} 不符（XZ 指纹不一致）。",
                        i, c.startCellId, c.midCellId, c.endCellId, gs, gm, ge);
                    return false;
                }
            }

            // ★ block 只是「对象本身」；插入新字段时才补 `"publish": `，替换旧对象时原 key 还在前缀里
            string objBlock = string.Format(CultureInfo.InvariantCulture,
                "{{ \"pHash\": \"{0}\", \"mapRevision\": \"{1}\", \"curveFile\": \"{2}\", \"curveLength\": {3:0.####}, \"crossings\": {4}, \"signedAt\": \"{5}\" }}",
                phash, terrainRevision, curveFile, curve.length, probe.crossings.Length,
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

            int open = text.IndexOf('{');
            if (open < 0) { note = "线路文件不是 JSON 对象。"; return false; }
            int existing = text.IndexOf("\"publish\"", StringComparison.Ordinal);
            if (existing >= 0)
            {
                int objStart = text.IndexOf('{', existing);          // ★ 从 publish 向后找它自己的 '{'
                if (objStart < 0) { note = "已有 publish 块格式不对。"; return false; }
                int depth = 0, objEnd = -1;
                for (int i = objStart; i < text.Length; i++)
                {
                    if (text[i] == '{') depth++;
                    else if (text[i] == '}') { depth--; if (depth == 0) { objEnd = i; break; } }
                }
                if (objEnd < 0) { note = "已有 publish 块括号不配对。"; return false; }
                newText = text.Substring(0, objStart) + objBlock + text.Substring(objEnd + 1);
            }
            else
                newText = text.Substring(0, open + 1) + "\n  \"publish\": " + objBlock + ",\n  " + text.Substring(open + 1).TrimStart();

            note = string.Format("\n  线路文件已绑定同一 pHash（{0} 处 crossings 逐处高程+格号校验通过）", probe.crossings.Length);
            return true;
        }

        /// <summary>
        /// 真实累计**三维**弦长。★ 不能用 XZ 弦长：生成端写进根级的 `length` 就是 3D 弦长
        /// （本图 3D=2575.3873 / 声明 2575.3872；XZ 只有 2574.8126，差 0.57 米会漂半格）。
        /// </summary>
        static float[] CumulativeOf(RailCurve c)
        {
            int n = c.p.Length / 3;
            float[] cum = new float[n];
            for (int i = 1; i < n; i++)
            {
                float dx = c.p[i * 3] - c.p[(i - 1) * 3];
                float dy = c.p[i * 3 + 1] - c.p[(i - 1) * 3 + 1];
                float dz = c.p[i * 3 + 2] - c.p[(i - 1) * 3 + 2];
                cum[i] = cum[i - 1] + Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            }
            return cum;
        }

        /// <summary>弧长 s → 连续位置（XZ 与 Y），按真实累计弦长插值。</summary>
        static bool TrySampleAt(RailCurve c, float s, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            if (c == null || c.p == null || c.p.Length < 6) return false;
            int n = c.p.Length / 3;
            float[] cum = CumulativeOf(c);
            float total = cum[n - 1];
            if (s < -0.01f || s > total + 0.01f) return false;
            if (s <= 0f) { x = c.p[0]; y = c.p[1]; z = c.p[2]; return true; }
            if (s >= total) { int k = (n - 1) * 3; x = c.p[k]; y = c.p[k + 1]; z = c.p[k + 2]; return true; }
            int lo = 0, hi = n - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cum[mid] <= s) lo = mid; else hi = mid;
            }
            float seg = cum[hi] - cum[lo];
            float t = seg <= 0f ? 0f : (s - cum[lo]) / seg;
            x = Mathf.Lerp(c.p[lo * 3], c.p[hi * 3], t);
            y = Mathf.Lerp(c.p[lo * 3 + 1], c.p[hi * 3 + 1], t);
            z = Mathf.Lerp(c.p[lo * 3 + 2], c.p[hi * 3 + 2], t);
            return true;
        }

        /// <summary>取曲线上某弧长处的地形基线高度（不含轨顶抬升）；★ 连续弧长插值，不取离散点。</summary>
        static bool TryElevationAt(RailCurve c, float s, out float y)
        {
            y = 0f;
            if (!TrySampleAt(c, s, out float _, out float yy, out float _)) return false;
            y = yy;
            return true;
        }

        [Serializable] sealed class RailProbe { public RailProbeCrossing[] crossings; }
        [Serializable] sealed class RailProbeCrossing
        {
            public string kind;
            public string terrain;
            public float sStart;
            public float sEnd;
            public float[] railTopY;
            public int startCellId;   // 生成端写：sStart 处的格号（XZ 指纹）
            public int midCellId;
            public int endCellId;
        }

        /// <summary>
        /// 局部坐标 → 格号：以**真实格心最近距离**为准，并对 row±1 / col±1 做邻格纠正。
        /// 与地形渲染同一口径（奇行右移半格），不再用 int(x/cellW) 截断。
        /// </summary>
        public static int NearestCellId(MapData map, float lx, float lz)
        {
            if (map == null) return -1;
            int row0 = Mathf.RoundToInt(lz / 1.5f);
            int col0 = Mathf.RoundToInt((lx - 0.5f * (row0 & 1) * map.CellW) / map.CellW);
            int best = -1;
            float bestD = float.MaxValue;
            for (int dr = -1; dr <= 1; dr++)
            {
                int row = row0 + dr;
                if (row < 0 || row >= map.Rows) continue;
                float off = (row & 1) == 1 ? map.CellW * 0.5f : 0f;
                for (int dc = -1; dc <= 1; dc++)
                {
                    int col = col0 + dc;
                    if (col < 0 || col >= map.Cols) continue;
                    float cx = col * map.CellW + off;
                    float cz = row * 1.5f;
                    float dx = cx - lx, dz = cz - lz;
                    float d = dx * dx + dz * dz;
                    if (d < bestD) { bestD = d; best = row * map.Cols + col; }
                }
            }
            return best;
        }

        /// <summary>连续弧长采样出 XZ，再走最近的格心：发布端与生成端必须共用这一条路。</summary>
        static int CellIdAt(RailCurve c, float s, MapData map, Vector3 rootOffset)
        {
            if (!TrySampleAt(c, s, out float x, out float _, out float z)) return -1;
            return NearestCellId(map, x - rootOffset.x, z - rootOffset.z);
        }

        static float ReadNumber(string text, string key)
        {
            int i = text.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return -1f;
            int c = text.IndexOf(':', i + key.Length);
            if (c < 0) return -1f;
            int e = c + 1;
            while (e < text.Length && char.IsWhiteSpace(text[e])) e++;   // ★ 跳过冒号后的空白
            int start = e;
            while (e < text.Length && (char.IsDigit(text[e]) || text[e] == '-' || text[e] == '+' || text[e] == '.' || text[e] == 'e' || text[e] == 'E')) e++;
            if (e <= start) return -1f;
            float v;
            return float.TryParse(text.Substring(start, e - start), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1f;
        }


        static string ReadString(string text, string key)
        {
            int i = text.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return "";
            int q = text.IndexOf('"', i + key.Length);
            if (q < 0) return "";
            int q2 = text.IndexOf('"', q + 1);
            return q2 > q ? text.Substring(q + 1, q2 - q - 1) : "";
        }

        /// <summary>把本次生成的参数串成一行，写进签名的 algorithm 字段（生成器变参时这里跟着变）。</summary>
        public static string AlgorithmTag(float rdp, float minSeg, float fillet, float verticalSmooth,
            float maxGrade, float dev, float lambda, string alignment)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "rdp{0:0.##}|minseg{1:0.##}|fillet{2:0.##}|vsmooth{3:0.##}|maxg{4:0.####}|dev{5:0.##}|lam{6:0.##}|{7}",
                rdp, minSeg, fillet, verticalSmooth, maxGrade, dev, lambda, alignment);
        }
    }
}
