using System;
using System.Globalization;
using System.IO;
using System.Text;
using Snowrail.Map.PCG;
using Snowrail.Train;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 发布器来源校验的一键自检（2026-11-09 Codex §44 要求反例、§51 要求修四个误判点）：
    /// 空白 JSON / 二次发布 / 同长度异线位 / XZ 平移 / 缺格号 / 旧 crossings。
    /// ★ 四个误判点的修法：
    ///   ① 地图只加载一次，且用 P1 归档 + 两份真实 DTO 装配好 PcgWorldLayout（辅助函数不再自己重载裸地图）；
    ///   ② 临时文件保留真实 basename（long_rail_curve_p1.json / long_rail_p1.json），否则先被 curveFile 文件名拒掉；
    ///   ③ 二次发布把第一次的产物喂回去，用 JsonUtility 真实解析 + 重复 key 扫描判定，不用 StartsWith/EndsWith；
    ///   ④ ShiftCurveX 兼容 `"p": [` 的空格（按括号深度找 `]`），并断言 p 真变了、y 与 length 没变、拒绝原因是格号不符。
    /// 只在 Temp 副本上跑，跑完删除，不碰正式产物。
    /// </summary>
    public static class RailCurvePublishSelfTest
    {
        const string SaDir = "Assets/StreamingAssets/";
        const string P1Manifest = SaDir + "MapArchives/P1/manifest.json";
        const string SettlementsFile = SaDir + "long_settlement_p1.json";
        const string RailwayFile = SaDir + "long_rail_p1.json";
        const string CurveFile = SaDir + "long_rail_curve_p1.json";
        const string StationsFile = SaDir + "long_stations_p1.json";
        const string TempDir = "Temp/RailCurveSelfTest";

        // 临时文件名必须与正式件同名：发布器用 basename 做 curveFile 比对
        static string TempCurve => Path.GetFullPath(Path.Combine(TempDir, Path.GetFileName(CurveFile)));
        static string TempRail => Path.GetFullPath(Path.Combine(TempDir, Path.GetFileName(RailwayFile)));
        static string TempStations => Path.GetFullPath(Path.Combine(TempDir, Path.GetFileName(StationsFile)));

        static MapData Map;
        static string Terrain = "";
        static Vector3 Offset = Vector3.zero;
        static string LastCurve = "", LastRail = "", LastStations = "";

        [MenuItem("Snowrail/列车/⑨ 自检：发布器来源校验（6 个用例）", false, 77)]
        public static void Run()
        {
            if (!LoadP1()) { if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true); return; }

            int pass = 0, fail = 0;
            var sb = new StringBuilder("[自检] 发布器来源校验\n");
            sb.AppendFormat("地图 {0}×{1} / 地形 {2} / rootOffset {3}\n", Map.Cols, Map.Rows, Terrain, Offset);

            string curveText = File.ReadAllText(Full(CurveFile), Encoding.UTF8);
            string railText = File.ReadAllText(Full(RailwayFile), Encoding.UTF8);

            // ① 空白 JSON：冒号后加空格仍应读到长度并通过
            {
                string rail = railText.Replace("\"curveLength\":", "\"curveLength\":   ");
                bool ok = Publish(curveText, rail, null, out string msg);
                Record(sb, "① 空白 JSON 应当通过", true, ok, msg, ref pass, ref fail);
            }

            // ② 二次发布：把第一次的产物再发一次
            {
                bool ok1 = Publish(curveText, railText, null, out string m1);
                string c1 = LastCurve, r1 = LastRail;
                bool ok2 = Publish(c1, r1, null, out string m2);
                string c2 = LastCurve, r2 = LastRail;

                bool curveParses = TryParseCurve(c2, out RailCurveFile f2);
                bool railParses = TryParseJson(r2);
                int publishKeys = CountKey(r2, "\"publish\"");
                bool dupe = r2.IndexOf("\"publish\": \"publish\"", StringComparison.Ordinal) >= 0;
                bool pSame = curveParses && f2.curves != null && f2.curves.Length > 0 && SamePoints(c1, c2);
                bool good = ok1 && ok2 && curveParses && railParses && publishKeys == 1 && !dupe && pSame;

                RecordBool(sb, "② 二次发布不写坏 JSON", good,
                    (m2 ?? "") + string.Format(" | ok1={0} parseCurve={1} parseRail={2} publishKeys={3} dupe={4} pSame={5}",
                        ok1, curveParses, railParses, publishKeys, dupe, pSame), ref pass, ref fail);
            }

            // ③ 同长度异线位：改一处 railTopY
            {
                string rail = TweakRailY(railText, 0.1f);
                bool changed = rail != railText;
                bool ok = Publish(curveText, rail, null, out string msg);
                bool clean = Untouched(curveText, rail, null);
                RecordBool(sb, "③ 高度不符被拒且不落盘", !ok && clean && changed,
                    (msg ?? "") + " | 已改高处=" + changed, ref pass, ref fail);
            }

            // ④ XZ 平移：p 的 x 全体 +5
            {
                string curve = ShiftCurveX(curveText, 5f);
                bool pMoved = !SamePoints(curveText, curve);
                bool ySame = SameY(curveText, curve);
                bool lenSame = TryParseCurve(curveText, out RailCurveFile o) && TryParseCurve(curve, out RailCurveFile s)
                               && Math.Abs(o.curves[0].length - s.curves[0].length) < 1e-4;
                bool ok = Publish(curve, railText, null, out string msg);
                bool clean = Untouched(curve, railText, null);
                bool reason = msg != null && (msg.Contains("格号") || msg.Contains("XZ"));
                RecordBool(sb, "④ XZ 平移被拒（格号不一致）且不落盘",
                    !ok && clean && pMoved && ySame && lenSame && reason,
                    (msg ?? "") + string.Format(" | p已平移={0} y未变={1} length未变={2} 拒绝理由是格号={3}",
                        pMoved, ySame, lenSame, reason), ref pass, ref fail);
            }

            // ⑤ 缺格号
            {
                string rail = StripCellIds(railText);
                bool changed = rail != railText;
                bool ok = Publish(curveText, rail, null, out string msg);
                bool clean = Untouched(curveText, rail, null);
                RecordBool(sb, "⑤ 缺格号被拒且不落盘", !ok && clean && changed,
                    (msg ?? "") + " | 已剥离格号=" + changed, ref pass, ref fail);
            }

            // ⑥ 旧 crossings：长度不符
            {
                string rail = railText.Replace("\"curveLength\": 2575", "\"curveLength\": 2766");
                bool changed = rail != railText;
                bool ok = Publish(curveText, rail, null, out string msg);
                bool clean = Untouched(curveText, rail, null);
                RecordBool(sb, "⑥ 旧 crossings 长度不符被拒且不落盘", !ok && clean && changed,
                    (msg ?? "") + " | 长度字段已改=" + changed, ref pass, ref fail);
            }

            sb.AppendFormat("\n[自检] 通过 {0} / 失败 {1}", pass, fail);
            if (fail == 0) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
            if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true);
        }

        // ---------- 地图：只加载一次，且带 P1 真实布局 ----------
        static bool LoadP1()
        {
            string manifest = Full(P1Manifest);
            if (!File.Exists(manifest)) { Debug.LogError("[自检] 找不到 P1 归档：" + P1Manifest); return false; }
            Map = PcgMapArchive.Load(manifest);
            if (Map == null) { Debug.LogError("[自检] P1 归档读不出来。"); return false; }

            try
            {
                var settlements = JsonUtility.FromJson<SettlementLayer.SettlementDto>(
                    File.ReadAllText(Full(SettlementsFile), Encoding.UTF8));
                var railway = JsonUtility.FromJson<RailLayer.RailDto>(
                    File.ReadAllText(Full(RailwayFile), Encoding.UTF8));
                // 不能直接写 Map.Layout（setter 是 internal）⇒ 走正式提交口，顺带同步 cell.Settlement。
                PcgLayoutPreparation.Attach(Map, new PcgWorldLayout(Map, settlements, railway), null);
            }
            catch (Exception e)
            {
                // 布局装配不了就整轮不跑：否则「地图不对」会被误读成「发布器拒绝」
                Debug.LogError("[自检] P1 布局装配失败，本轮不出结论：" + e.Message);
                return false;
            }

            string manifestText = File.ReadAllText(manifest, Encoding.UTF8);
            Terrain = ReadString(manifestText, "\"mapRevision\"");
            Offset = ReadRootOffset(File.ReadAllText(Full(CurveFile), Encoding.UTF8));
            Directory.CreateDirectory(TempDir);
            return true;
        }

        // ---------- 一次发布：临时副本 + 真实 basename ----------
        static bool Publish(string curveText, string railText, string stationsText, out string message)
        {
            File.WriteAllText(TempCurve, curveText, new UTF8Encoding(false));
            File.WriteAllText(TempRail, railText, new UTF8Encoding(false));
            if (stationsText != null) File.WriteAllText(TempStations, stationsText, new UTF8Encoding(false));

            var input = new RailCurvePublishInput
            {
                inputPath = TempCurve,
                outputPath = TempCurve,
                mapName = "p1",
                rootOffset = Offset,
                terrainRevision = Terrain,
                algorithm = "",
                railPath = TempRail,
                stationsPath = stationsText == null ? "" : TempStations
            };
            bool ok = RailCurvePublisher.Publish(Map, input, out RailCurveFile _, out message);
            LastCurve = ReadOrEmpty(TempCurve);
            LastRail = ReadOrEmpty(TempRail);
            LastStations = ReadOrEmpty(TempStations);
            return ok;
        }

        static bool Untouched(string curveText, string railText, string stationsText)
        {
            if (LastCurve != curveText || LastRail != railText) return false;
            if (stationsText != null && LastStations != stationsText) return false;
            return true;
        }

        static string ReadOrEmpty(string path) => File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "";
        static string Full(string assetPath) => Path.GetFullPath(assetPath);

        // ---------- 判定辅助 ----------
        static bool TryParseCurve(string text, out RailCurveFile file)
        {
            file = null;
            if (string.IsNullOrEmpty(text)) return false;
            try { file = JsonUtility.FromJson<RailCurveFile>(text); } catch { return false; }
            return file != null && file.curves != null && file.curves.Length > 0;
        }

        static bool TryParseJson(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            try { return JsonUtility.FromJson<RailCurveFile>(text) != null; } catch { return false; }
        }

        static bool SamePoints(string a, string b)
        {
            if (!TryParseCurve(a, out RailCurveFile fa) || !TryParseCurve(b, out RailCurveFile fb)) return false;
            float[] pa = fa.curves[0].p, pb = fb.curves[0].p;
            if (pa == null || pb == null || pa.Length != pb.Length) return false;
            for (int i = 0; i < pa.Length; i++) if (pa[i] != pb[i]) return false;
            return true;
        }

        static bool SameY(string a, string b)
        {
            if (!TryParseCurve(a, out RailCurveFile fa) || !TryParseCurve(b, out RailCurveFile fb)) return false;
            float[] pa = fa.curves[0].p, pb = fb.curves[0].p;
            if (pa == null || pb == null || pa.Length != pb.Length) return false;
            for (int i = 1; i < pa.Length; i += 3) if (Mathf.Abs(pa[i] - pb[i]) > 1e-5f) return false;
            return true;
        }

        static int CountKey(string json, string key)
        {
            int n = 0, idx = 0;
            while ((idx = json.IndexOf(key, idx, StringComparison.Ordinal)) >= 0) { n++; idx += key.Length; }
            return n;
        }

        static void RecordBool(StringBuilder sb, string name, bool good, string msg, ref int pass, ref int fail)
        {
            if (good) pass++; else fail++;
            sb.AppendFormat("\n{0} {1}\n    {2}", good ? "OK  " : "FAIL", name,
                string.IsNullOrEmpty(msg) ? "(无答复)" : msg.Replace("\n", " "));
        }

        static void Record(StringBuilder sb, string name, bool expectPass, bool passed, string msg, ref int pass, ref int fail)
        {
            bool good = passed == expectPass;
            if (good) pass++; else fail++;
            sb.AppendFormat("\n{0} {1}（期望{2}，实际{3}）\n    {4}", good ? "OK  " : "FAIL", name,
                expectPass ? "通过" : "拒绝", passed ? "通过" : "被拒",
                string.IsNullOrEmpty(msg) ? "(无答复)" : msg.Replace("\n", " "));
        }

        // ---------- 造坏输入 ----------
        static string TweakRailY(string rail, float delta)
        {
            int key = rail.IndexOf("\"railTopY\"", StringComparison.Ordinal);
            if (key < 0) return rail;
            int open = rail.IndexOf('[', key);
            if (open < 0) return rail;
            int comma = rail.IndexOf(',', open);
            if (comma < 0) return rail;
            string raw = rail.Substring(open + 1, comma - open - 1).Trim();
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return rail;
            string repl = (v + delta).ToString("0.####", CultureInfo.InvariantCulture);
            return rail.Substring(0, open + 1) + repl + rail.Substring(comma);
        }

        /// <summary>把 "p" 数组里每个 x 加 dx（兼容 `"p": [` 与换行；按括号深度找数组结尾）。</summary>
        static string ShiftCurveX(string curve, float dx)
        {
            int key = curve.IndexOf("\"p\"", StringComparison.Ordinal);
            if (key < 0) return curve;
            int open = curve.IndexOf('[', key);
            if (open < 0) return curve;
            int depth = 0, close = -1;
            for (int i = open; i < curve.Length; i++)
            {
                if (curve[i] == '[') depth++;
                else if (curve[i] == ']') { depth--; if (depth == 0) { close = i; break; } }
            }
            if (close < 0) return curve;
            string[] parts = curve.Substring(open + 1, close - open - 1).Split(',');
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i % 3 == 0 &&
                    float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x))
                    sb.Append((x + dx).ToString("0.####", CultureInfo.InvariantCulture));
                else sb.Append(parts[i]);
                if (i < parts.Length - 1) sb.Append(',');
            }
            return curve.Substring(0, open + 1) + sb + curve.Substring(close);
        }

        static string StripCellIds(string rail)
        {
            return rail.Replace("\"startCellId\":", "\"x_startCellId\":")
                       .Replace("\"midCellId\":", "\"x_midCellId\":")
                       .Replace("\"endCellId\":", "\"x_endCellId\":");
        }

        static Vector3 ReadRootOffset(string curveText)
        {
            int key = curveText.IndexOf("\"rootOffset\"", StringComparison.Ordinal);
            if (key < 0) return Vector3.zero;
            int open = curveText.IndexOf('[', key);
            if (open < 0) return Vector3.zero;
            int close = curveText.IndexOf(']', open);
            if (close < 0) return Vector3.zero;
            string[] parts = curveText.Substring(open + 1, close - open - 1).Split(',');
            if (parts.Length < 3) return Vector3.zero;
            float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x);
            float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float y);
            float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z);
            return new Vector3(x, y, z);
        }

        static string ReadString(string text, string key)
        {
            int i = text.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return "";
            int colon = text.IndexOf(':', i);
            if (colon < 0) return "";
            int q = text.IndexOf('"', colon + 1);
            if (q < 0) return "";
            int q2 = text.IndexOf('"', q + 1);
            return q2 > q ? text.Substring(q + 1, q2 - q - 1) : "";
        }
    }
}
