// =============================================================================
//  CameraPostFixTool.cs —— 【沙盘】诊断并修复「沙盘的调色和 intro 不一样」
//
//  归属：Scripts/Map/Editor/（编辑器工具，不进包）
//
//  ---------------------------------------------------------------------------
//  ★ 为什么需要这个工具
//
//    取证（2026-10-28）：Parchment Post 这个 Renderer Feature 只挂在
//      Assets/Settings/URP-HighFidelity-Renderer.asset 上，而当前质量档是
//      QualitySettings.m_CurrentQuality = 2（High Fidelity）⇒ 后期本该生效。
//
//    但 intro-cabin.unity 的相机挂了 URP 的「额外相机数据」组件
//      （UniversalAdditionalCameraData，guid a79441f348de89743a2939f4d699eac1），
//      里面 m_RenderPostProcessing: 1；
//    而 SandboxMap.unity 里这个组件 **一个都没有**（同 guid 命中 0 次）
//      ⇒ 沙盘相机走的是 URP 默认值，后期相关开关全按默认来。
//
//    所以两边的画面语言天然不一致：intro 是「暖光曲线 + 后期」，沙盘是「白日光 + 默认值」。
//  ---------------------------------------------------------------------------
//
//  用法：
//    ① `诊断：相机后期与光照链路` —— 只打印，不改任何东西
//    ② `修：给相机补 URP 相机数据（开后期）` —— 缺组件就加、把后期打开
// =============================================================================
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    public static class CameraPostFixTool
    {
        private const string CamDataType = "UniversalAdditionalCameraData";

        [MenuItem("Tools/Snowrail/地图 PCG/诊断：相机后期与光照链路", false, 60)]
        private static void Diagnose()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("诊断", "场景里没有 MainCamera（相机 Tag 不是 MainCamera？）", "好");
                return;
            }

            Type cd = FindType(CamDataType);
            Component existing = cd == null ? null : cam.GetComponent(cd);
            string post = "无组件";
            if (existing != null)
            {
                PropertyInfo p = cd.GetProperty("renderPostProcessing", BindingFlags.Public | BindingFlags.Instance);
                if (p != null) post = p.GetValue(existing, null).ToString();
            }

            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>();
            int dir = 0;
            string dirInfo = "";
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null || lights[i].type != LightType.Directional) continue;
                dir++;
                if (dir <= 3)
                {
                    dirInfo += string.Format(" [{0}] inten={1:F2} color=({2:F2},{3:F2},{4:F2})",
                        lights[i].name, lights[i].intensity,
                        lights[i].color.r, lights[i].color.g, lights[i].color.b);
                }
            }

            string msg = string.Format(
                "主相机：{0}\n" +
                "URP 相机数据：{1}，后期开关 = {2}\n" +
                "环境光模式：{3}，颜色 = ({4:F2},{5:F2},{6:F2})，强度 = {7:F2}\n" +
                "天空盒：{8}\n" +
                "雾：{9}，模式 {10}，起 {11:F1} / 止 {12:F1}，色 ({13:F2},{14:F2},{15:F2})\n" +
                "方向光 {16} 盏：{17}",
                cam.name,
                cd == null ? "**找不到 UniversalAdditionalCameraData 类型**" : (existing == null ? "缺失" : "有"),
                post,
                RenderSettings.ambientMode,
                RenderSettings.ambientLight.r, RenderSettings.ambientLight.g, RenderSettings.ambientLight.b,
                RenderSettings.ambientIntensity,
                RenderSettings.skybox == null ? "无" : RenderSettings.skybox.name,
                RenderSettings.fog ? "开" : "关",
                RenderSettings.fogMode,
                RenderSettings.fogStartDistance, RenderSettings.fogEndDistance,
                RenderSettings.fogColor.r, RenderSettings.fogColor.g, RenderSettings.fogColor.b,
                dir, dirInfo);

            Debug.Log("[相机诊断] " + msg.Replace("\n", " | "));
            EditorUtility.DisplayDialog("相机诊断", msg, "好");
        }

        [MenuItem("Tools/Snowrail/地图 PCG/修：给相机补 URP 相机数据（开后期）", false, 61)]
        private static void FixCameraData()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("修相机", "场景里没有 MainCamera。", "好");
                return;
            }

            Type cd = FindType(CamDataType);
            if (cd == null)
            {
                EditorUtility.DisplayDialog("修相机",
                    "找不到 UniversalAdditionalCameraData 类型。\n可能是 URP 包没装 / 工程不是 URP。", "好");
                return;
            }

            Component comp = cam.GetComponent(cd);
            bool added = false;
            if (comp == null)
            {
                comp = cam.gameObject.AddComponent(cd);
                added = true;
            }
            if (comp == null)
            {
                EditorUtility.DisplayDialog("修相机", "添加 URP 相机数据失败。", "好");
                return;
            }

            PropertyInfo p = cd.GetProperty("renderPostProcessing", BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) p.SetValue(comp, true, null);

            EditorUtility.SetDirty(comp);
            EditorSceneDirty();
            Debug.Log(string.Format("[相机修] {0}：{1} URP 相机数据，后期已开。",
                cam.name, added ? "补上" : "已有"));
            EditorUtility.DisplayDialog("修相机",
                (added ? "已补上 URP 相机数据" : "已有 URP 相机数据") + "，并把「后期」打开。\n" +
                "回到 Game 视图看纸感是否出现；如果还是不出现，先确认质量档是 High Fidelity。", "好");
        }

        private static Type FindType(string shortName)
        {
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type[] types;
                try { types = asms[i].GetTypes(); }
                catch (Exception) { continue; }
                for (int t = 0; t < types.Length; t++)
                {
                    if (types[t] != null && types[t].Name == shortName) return types[t];
                }
            }
            return null;
        }

        private static void EditorSceneDirty()
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
