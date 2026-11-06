// =============================================================================
//  ExpeditionPCGArtCheck.cs —— 「美术尺寸表」体检
//  菜单：Tools/Snowrail/探险/核对美术尺寸表
//
//  为什么需要它：
//    PCG 的摆放全部按**墨迹**尺寸算（ExpeditionArtMetrics）。这张表是手写的常量，
//    一旦换了美术资产却忘了改表，就会出现「树浮在地面上」「树丛按画布宽度算间距」
//    这种很难查的问题（2026-10-26 之前就是按画布算的）。
//    这个菜单直接读场景里绑定的贴图，量一遍 alpha>0.35 的墨迹包围盒，和表里的数对比。
//
//  ★ 道具贴图默认不开 Read/Write，这里会临时打开、量完再改回去（只在编辑器里点菜单时执行）。
// =============================================================================
using System.Collections.Generic;
using System.Text;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionPCGArtCheck
    {
        private const float AlphaThreshold = 0.35f;

        [MenuItem("Tools/Snowrail/探险/核对美术尺寸表")]
        public static void Check()
        {
            var gen = Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null)
            {
                EditorUtility.DisplayDialog("核对美术尺寸表",
                    "当前场景里没有 ExpeditionPCGGenerator。\n请先打开 ExpeditionDiorama。", "好");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== PCG 美术尺寸表核对（墨迹为 alpha>" + AlphaThreshold + " 的包围盒）===");
            int mismatches = 0, checkedCount = 0;

            mismatches += Compare(sb, "PineA", gen.TreeSprite(0), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineA), ref checkedCount);
            mismatches += Compare(sb, "PineB", gen.TreeSprite(1), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineB), ref checkedCount);
            mismatches += Compare(sb, "PineC", gen.TreeSprite(2), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineC), ref checkedCount);
            mismatches += Compare(sb, "PineCluster", gen.TreeSprite(3), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineCluster), ref checkedCount);
            mismatches += Compare(sb, "PineD", gen.TreeSprite(4), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineD), ref checkedCount);
            mismatches += Compare(sb, "PineE", gen.TreeSprite(5), ExpeditionArtMetrics.Prop(ExpeditionPropKind.PineE), ref checkedCount);
            mismatches += Compare(sb, "ClumpA", gen.ClumpSprite(0), ExpeditionArtMetrics.Prop(ExpeditionPropKind.ClumpA), ref checkedCount);
            mismatches += Compare(sb, "ClumpB", gen.ClumpSprite(1), ExpeditionArtMetrics.Prop(ExpeditionPropKind.ClumpB), ref checkedCount);
            mismatches += Compare(sb, "ClumpC", gen.ClumpSprite(2), ExpeditionArtMetrics.Prop(ExpeditionPropKind.ClumpC), ref checkedCount);
            mismatches += Compare(sb, "Rock", gen.RockSprite(0), ExpeditionArtMetrics.Prop(ExpeditionPropKind.Rock), ref checkedCount);
            mismatches += Compare(sb, "RockB", gen.RockSprite(1), ExpeditionArtMetrics.Prop(ExpeditionPropKind.RockB), ref checkedCount);
            mismatches += Compare(sb, "Cabin", gen.CabinSprite(), ExpeditionArtMetrics.Prop(ExpeditionPropKind.Cabin), ref checkedCount);

            for (int i = 0; i < ExpeditionArtMetrics.PoiCount; i++)
                mismatches += Compare(sb, "POI_" + ExpeditionPoiKinds.NameOf(i), gen.PoiSprite(i),
                                      ExpeditionArtMetrics.Poi(i), ref checkedCount);
            for (int i = 0; i < ExpeditionArtMetrics.MountainCount; i++)
                mismatches += Compare(sb, "Mountain_" + i, gen.MountainSprite(i),
                                      ExpeditionArtMetrics.Mountain(i), ref checkedCount);
            mismatches += Compare(sb, "Lake", gen.LakeSprite(), ExpeditionArtMetrics.Lake(), ref checkedCount);
            for (int i = 0; i < ExpeditionArtMetrics.DriftCount; i++)
                mismatches += Compare(sb, "TinySlope_" + i, gen.DriftSprite(i),
                                      ExpeditionArtMetrics.Drift(i), ref checkedCount);

            sb.AppendLine();
            sb.AppendLine(mismatches == 0
                ? "结论：全部一致（" + checkedCount + " 张）。"
                : "结论：" + mismatches + " / " + checkedCount + " 张与表不一致 —— 换过美术就要改 ExpeditionArtMetrics.cs。");
            Debug.Log(sb.ToString());
            try
            {
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "Logs");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "pcg_art_metrics.txt"), sb.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[PCG] 写尺寸表报告失败：" + e.Message); }
        }

        private static int Compare(StringBuilder sb, string label, Texture2D tex,
                                   ExpeditionArtInfo info, ref int checkedCount)
        {
            if (tex == null)
            {
                sb.AppendLine("· " + label + "：未绑定，跳过");
                return 0;
            }
            checkedCount++;

            bool restore = false;
            string path = AssetDatabase.GetAssetPath(tex);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && !tex.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                restore = true;
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (tex == null || !tex.isReadable)
            {
                sb.AppendLine("· " + label + "：读不到像素，跳过");
                return 0;
            }

            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a / 255f <= AlphaThreshold) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0)
            {
                sb.AppendLine("· " + label + "：整张透明？跳过");
                if (restore) RestoreImporter(path);
                return 0;
            }

            float inkW = maxX - minX + 1;
            float inkH = maxY - minY + 1;
            float canvasAspect = (float)w / h;
            // Unity 像素原点在左下：padBot 用 maxY 算
            float padBot = (h - 1 - maxY) / (float)h;
            float inkWidthPerHeight = canvasAspect * inkW / w;
            float inkHeight = inkH / h;
            float cx = ((minX + maxX) * 0.5f - (w - 1) * 0.5f) / w;

            int bad = 0;
            bad += Diff(sb, label + ".CanvasAspect", canvasAspect, info.CanvasAspect, 0.01f);
            bad += Diff(sb, label + ".InkWidthPerHeight", inkWidthPerHeight, info.InkWidthPerHeight, 0.01f);
            bad += Diff(sb, label + ".InkHeight", inkHeight, info.InkHeight, 0.01f);
            bad += Diff(sb, label + ".GroundPad", padBot, info.GroundPad, 0.01f);
            bad += Diff(sb, label + ".CenterOffsetX", cx, info.CenterOffsetX, 0.01f);

            if (restore) RestoreImporter(path);
            if (bad == 0) sb.AppendLine("· " + label + "：一致（" + w + "×" + h + "）");
            return bad > 0 ? 1 : 0;
        }

        private static int Diff(StringBuilder sb, string name, float actual, float table, float tolerance)
        {
            if (Mathf.Abs(actual - table) <= tolerance) return 0;
            sb.AppendLine("  ✗ " + name + "：实测 " + actual.ToString("F4")
                          + " / 表里 " + table.ToString("F4"));
            return 1;
        }

        private static void RestoreImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }
    }
}
