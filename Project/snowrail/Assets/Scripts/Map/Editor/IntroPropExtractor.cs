//  IntroPropExtractor.cs —— 把开场场景里的「桌面摆件」提成 prefab，供沙盘地图复用
//  为什么要提：这些物件现在是直接摆在 intro-cabin.unity 里的（m_PrefabInstance: {fileID:0}），
//             不提取就没法在别的场景/生成器里引用。
//  菜单：Tools/Snowrail/地图 PCG/桌面套件/① 提取摆件为 prefab
//         Tools/Snowrail/地图 PCG/桌面套件/② 打印已提取摆件的原始尺寸
//  产出：Assets/Prefabs/Landmarks/<名字>.prefab  + 一份尺寸清单
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    public static class IntroPropExtractor
    {
        private const string OutDir = "Assets/Prefabs/Landmarks";

        // 要从开场场景里提取的根物体名（与 intro-cabin.unity 里的 m_Name 一一对应）
        private static readonly string[] Roots =
        {
            "房0", "房1", "房2", "房3",
            "残壁0", "残壁1", "残壁2", "残壁3",
            "中_村庄1", "中_废墟5", "中_树丛0", "中_树丛3",
            "近_雪堆0", "近_雪堆1", "近_雪堆2", "近_雪堆3", "近_雪堆4",
            "远_山0_70m", "火车模型",
            // 窗外风景带（滚动树林）—— 借它们的投影当"车厢内的树影"
            "风景轨道_树林_11m_左", "风景轨道_树林_14m_左", "风景轨道_树林_17m_左",
            "风景轨道_树林_17m_右", "风景轨道_树林_20m_左", "风景轨道_近_左",
        };

        [MenuItem("Tools/Snowrail/地图 PCG/桌面套件/① 提取摆件为 prefab", false, 70)]
        private static void Extract()
        {
            if (!AssetDatabase.IsValidFolder(OutDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
                AssetDatabase.CreateFolder("Assets/Prefabs", "Landmarks");
            }

            var report = new StringBuilder();
            report.AppendLine("[PCG] 桌面套件提取结果");
            int ok = 0, miss = 0;

            for (int i = 0; i < Roots.Length; i++)
            {
                string name = Roots[i];
                GameObject src = FindByNameOrPrefix(name);
                if (src == null)
                {
                    report.AppendLine("  缺失：" + name + "（场景里没找到这个根物体）");
                    miss++;
                    continue;
                }

                // 在内存里复制一份，提到 Assets 下再存 prefab —— 不动场景里的原件
                GameObject clone = Object.Instantiate(src);
                clone.name = name;
                clone.transform.SetParent(null, false);
                clone.transform.position = Vector3.zero;
                clone.transform.rotation = Quaternion.identity;

                Bounds b = BoundsOf(clone);
                string path = OutDir + "/" + name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(clone, path);
                Object.DestroyImmediate(clone);

                report.AppendLine(string.Format("  {0} → {1}  原始尺寸 W{2:F3} H{3:F2} D{4:F3} m  底 y={5:F3}",
                    name, path, b.size.x, b.size.y, b.size.z, b.min.y));
                ok++;
            }

            AssetDatabase.Refresh();
            report.AppendLine(string.Format("[PCG] 完成：成功 {0} 个 / 缺失 {1} 个", ok, miss));
            Debug.Log(report.ToString());
            EditorUtility.DisplayDialog("桌面套件",
                string.Format("提取完成：成功 {0} 个，缺失 {1} 个。\n尺寸清单见 Console。", ok, miss), "好");
        }

        [MenuItem("Tools/Snowrail/地图 PCG/桌面套件/③ 整组提取桌面景（保留相对位置）+ 打印整组尺寸", false, 72)]
        private static void ExtractWholeKit()
        {
            if (!AssetDatabase.IsValidFolder(OutDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
                AssetDatabase.CreateFolder("Assets/Prefabs", "Landmarks");
            }

            var root = new GameObject("DesktopKit");
            int ok = 0;
            var miss = new List<string>();

            // 先量原场景里这组东西的世界包围盒（缩放系数就是按它算的）
            Bounds srcBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasSrc = false;

            for (int i = 0; i < Roots.Length; i++)
            {
                GameObject src = FindByNameOrPrefix(Roots[i]);
                if (src == null) { miss.Add(Roots[i]); continue; }

                if (!hasSrc) { srcBounds = BoundsOf(src); hasSrc = true; }
                else srcBounds.Encapsulate(BoundsOf(src));

                GameObject clone = Object.Instantiate(src);
                clone.name = Roots[i];
                clone.transform.SetParent(root.transform, true);   // true = 保留世界位置/朝向/缩放
                ok++;
            }

            Bounds kitBounds = BoundsOf(root);
            string path = OutDir + "/DesktopKit.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.Refresh();

            Debug.Log(string.Format(
                "[PCG] 桌面景整组提取：{0} 个物件 → {1}\n" +
                "  原场景整组世界包围盒：{2:F3} × {3:F3} × {4:F3} m（中心 {5}）\n" +
                "  prefab 内包围盒：{6:F3} × {7:F3} × {8:F3} m\n" +
                "  缩放系数 K = 目标沙盘宽度 / 原宽\n" +
                "  缺失 {9} 个：{10}",
                ok, path,
                srcBounds.size.x, srcBounds.size.y, srcBounds.size.z, srcBounds.center.ToString("F2"),
                kitBounds.size.x, kitBounds.size.y, kitBounds.size.z,
                miss.Count, string.Join("、", miss.ToArray())));
            EditorUtility.DisplayDialog("桌面景",
                string.Format("提取完成 {0} 个物件（缺失 {1}）。\n整组尺寸见 Console —— 我按它算缩放系数。",
                    ok, miss.Count), "好");
        }

        // [DISABLED 2026-10-29 cabin-off] [MenuItem("Tools/Snowrail/地图 PCG/桌面套件/② 打印已提取摆件的原始尺寸", false, 71)]
        private static void ReportSizes()
        {
            var lines = new StringBuilder();
            lines.AppendLine("[PCG] 已提取摆件尺寸（prefab 原始尺寸 / 底面高度）");
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { OutDir });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) continue;
                Bounds b = BoundsOf(go);
                lines.AppendLine(string.Format("  {0}  W{1:F3} H{2:F2} D{3:F3}  底 y={4:F3}",
                    go.name, b.size.x, b.size.y, b.size.z, b.min.y));
            }
            Debug.Log(lines.ToString());
        }

        // [DISABLED 2026-10-29 cabin-off] [MenuItem("Tools/Snowrail/地图 PCG/桌面套件/④ 提取整个车厢（含煤油灯/天气球/温度计/时钟/暖光）", false, 73)]
        private static void ExtractCabinKit()
        {
            if (!AssetDatabase.IsValidFolder(OutDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
                AssetDatabase.CreateFolder("Assets/Prefabs", "Landmarks");
            }

            // 车厢整组 = [CabinGreybox]（结构/家具/煤油灯/天气球/温度计/时钟/暖光源）
            //          + [intro]（桌子 table_沙盘台面 / table_leg_桌腿 + 桌面摆件）
            // 两个都要，缺一个就不是"开场那个车厢"了。
            string[] groups = { "[CabinGreybox]", "[intro]" };
            var root = new GameObject("CabinKit");
            int got = 0;
            for (int i = 0; i < groups.Length; i++)
            {
                GameObject g = FindByNameOrPrefix(groups[i]);
                if (g == null)
                {
                    Debug.LogWarning("[PCG] 没找到 " + groups[i] + "（要在 intro-cabin 场景里跑这一步）");
                    continue;
                }
                GameObject clone = Object.Instantiate(g);
                clone.name = g.name;
                clone.transform.SetParent(root.transform, true);   // true = 保留世界位姿，相对布局不变
                got++;
            }

            if (got == 0)
            {
                Object.DestroyImmediate(root);
                EditorUtility.DisplayDialog("提取车厢", "一个组都没找到。请在 intro-cabin 场景里再点一次。", "好");
                return;
            }

            // 把根归零，子物体跟着动 ⇒ 相对位置保持不变，prefab 可控
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            Bounds b = BoundsOf(root);
            string path = OutDir + "/CabinKit.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.Refresh();

            Debug.Log(string.Format(
                "[PCG] 车厢整组已提取 → {0}（含 {1} 个组：{2}）\n" +
                "  原始尺寸 W{3:F2} × H{4:F2} × D{5:F2} m（底 y={6:F3}）\n" +
                "  内含：桌子(table_沙盘台面/桌腿)、煤油灯、天气球、温度计、时钟、03_光源 暖光、桌面摆件",
                path, got, string.Join(" + ", groups), b.size.x, b.size.y, b.size.z, b.min.y));
            EditorUtility.DisplayDialog("提取车厢", "已提取 CabinKit.prefab（车厢 + 桌子 + 摆件），尺寸见 Console。", "好");
        }

        // ⑤ 提取室内道具（为「沙盘布设」准备：天气球 / 煤油灯 / 时钟 / 温度计）
        // [DISABLED 2026-10-29 cabin-off] [MenuItem("Tools/Snowrail/地图 PCG/桌面套件/⑤ 提取室内道具（天气球 / 煤油灯 / 时钟 / 温度计）", false, 74)]
        private static void ExtractIndoorProps()
        {
            if (!AssetDatabase.IsValidFolder(OutDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
                AssetDatabase.CreateFolder("Assets/Prefabs", "Landmarks");
            }

            string[] prefabNames = { "WeatherBall", "KeroseneLamp", "Clock", "Thermometer" };
            string[] sourceNames = { "WeatherBall", "kerosene_lamp", "Clock", "温度计" };

            var got = new System.Collections.Generic.List<string>();
            var miss = new System.Collections.Generic.List<string>();

            for (int i = 0; i < prefabNames.Length; i++)
            {
                GameObject src = FindByNameOrPrefix(sourceNames[i]);
                if (src == null) { miss.Add(prefabNames[i] + "(搜「" + sourceNames[i] + "」)"); continue; }

                GameObject clone = Object.Instantiate(src);
                clone.name = prefabNames[i];
                clone.transform.position = Vector3.zero;
                clone.transform.rotation = Quaternion.identity;
                clone.transform.localScale = src.transform.localScale;

                Bounds b = BoundsOf(clone);
                string path = OutDir + "/" + prefabNames[i] + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(clone, path);
                Object.DestroyImmediate(clone);
                got.Add(string.Format("{0} (W{1:F2} H{2:F2} D{3:F2})", prefabNames[i], b.size.x, b.size.y, b.size.z));
            }

            AssetDatabase.Refresh();
            Debug.Log("[PCG] 室内道具提取：成功 " + got.Count + " 件。\n  成功：" +
                      string.Join("、", got.ToArray()) + "\n  缺失：" + string.Join("、", miss.ToArray()));
            EditorUtility.DisplayDialog("提取室内道具",
                "成功 " + got.Count + " 件：" + string.Join("、", got.ToArray()) + "\n" +
                "缺失 " + miss.Count + " 件：" + string.Join("、", miss.ToArray()) + "\n" +
                "（缺失的说明 intro 场景里没有这个物件，需要另做模型）", "好");
        }

        /// <summary>先按精确名找，找不到再按前缀找（intro 里的名字常带空格/后缀，写死不鲁棒）</summary>
        private static GameObject FindByNameOrPrefix(string name)
        {
            GameObject exact = GameObject.Find(name);
            if (exact != null) return exact;

            Transform[] all = Object.FindObjectsOfType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (all[i].name.StartsWith(name, System.StringComparison.Ordinal)) return all[i].gameObject;
            }
            return null;
        }

        /// <summary>整棵子树的世界包围盒（只算 MeshRenderer，忽略粒子/灯光/脚本）</summary>
        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                if (!has) { b = rs[i].bounds; has = true; }
                else b.Encapsulate(rs[i].bounds);
            }
            return b;
        }
    }
}
