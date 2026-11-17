using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Editor-only entry to existing generation and opening commands.</summary>
    public sealed class WinterSandboxStart : EditorWindow
    {
        internal const string Local = "Assets/LocalWinterFoodWorldV01";
        const string Streams = "Assets/StreamingAssets/WildernessChunks/WinterFoodWorldV01";
        string lastError;
        Vector2 scroll;

        internal enum LocalState { MissingSource, NotGenerated, Incomplete, Saved }
        internal static LocalState ReadState()
        {
            if (!File.Exists(WinterFoodWorldSource.Presentation)) return LocalState.MissingSource;
            bool anyOutput = Directory.Exists(Local) || Directory.Exists(Streams);
            if (!anyOutput) return LocalState.NotGenerated;
            return File.Exists(Local + "/complete.txt") &&
                   File.Exists(Local + "/G1cSnowJourney.unity") &&
                   File.Exists(Local + "/G1cClassroomDemo.unity") && Directory.Exists(Streams)
                ? LocalState.Saved : LocalState.Incomplete;
        }

        [MenuItem("Snowrail/沙盘入口与操作", false, 1)]
        public static void Open()
        {
            var window = GetWindow<WinterSandboxStart>(false, "长途沙盘", true);
            window.minSize = new Vector2(390, 470);
            window.Show();
        }

        void OnFocus() { Repaint(); }
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(10);
            GUILayout.Label("核冬天 · 长途沙盘", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("在当前工程里生成一次，之后直接打开已保存地图。", EditorStyles.wordWrappedLabel);
            GUILayout.Space(10);
            var state = ReadState();
            switch (state)
            {
                case LocalState.MissingSource:
                    EditorGUILayout.HelpBox("当前工程缺少新版沙盘配方。请先取得完整的新版地图资源与配置；只拉取旧版地图不能生成这一版。", MessageType.Warning);
                    break;
                case LocalState.NotGenerated:
                    EditorGUILayout.HelpBox("这台电脑还没有生成当前沙盘。首次生成会建立正常旅程与课堂演示，之后退出 Play 或重开编辑器都会保留。", MessageType.Info);
                    break;
                case LocalState.Incomplete:
                    EditorGUILayout.HelpBox("发现已有生成文件，但完整标记、基础场景或分块目录不齐。请保留现场并检查上次生成错误；这里不会删除缓存或覆盖重建。", MessageType.Warning);
                    break;
                case LocalState.Saved:
                    EditorGUILayout.HelpBox("已找到本地保存地图。打开时会核对资源和版本；这条提示本身不代表所有资源已通过检查。", MessageType.Info);
                    break;
            }
            if (!string.IsNullOrEmpty(lastError)) EditorGUILayout.HelpBox(lastError, MessageType.Error);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (state == LocalState.NotGenerated && GUILayout.Button("首次生成当前沙盘", GUILayout.Height(30)))
                    Run("从源首次生成");
                using (new EditorGUI.DisabledScope(state != LocalState.Saved))
                {
                    Journey("正常旅程", "G1cSnowJourney.unity", "打开正常旅程", NormalJourneyDescription());
                    Journey("课堂演示", "G1cClassroomDemo.unity", "打开课堂演示", "同一地图，演示时长可单独调整。");
                    Journey("粮运分岔", "GrainDelivery.unity", "打开或生成粮运旅程", "可选择继续干线或进入支线。");
                    Journey("探索迷雾", "G1cExplorationJourney.unity", "打开或生成探索旅程", "已探区域会保留；每次运行列车仍从本段起点出发。");
                }
                GUILayout.Space(6);
                using (new EditorGUI.DisabledScope(state == LocalState.MissingSource))
                    if (GUILayout.Button("调整正常行驶参数")) Run("调整正常行驶参数");
                using (new EditorGUI.DisabledScope(!File.Exists(WinterFoodWorldSource.Folder + "/ClassroomJourney.asset")))
                    if (GUILayout.Button("调整课堂行驶时长")) Run("调整课堂行驶时长");
            }
            GUILayout.Space(12);
            GUILayout.Label("打开后点击 Unity 的 Play", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("滚轮：缩放　右键拖动：自由看图\nHome：回到列车　O：整图总览 / 返回\n粮运分岔：1 继续干线，2 选择支线；越过改选点后锁定。", EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("课堂配置中的 Target Journey Seconds 填 60–120 可用于一至两分钟演示；该时间不含地图加载与讲解。", EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("已有地图打开时不会重生成；缺少的粮运或探索场景会复用已保存环境建立，保留其他场景。", EditorStyles.wordWrappedLabel);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("停止 Play 后再切换旅程。", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        static string NormalJourneyDescription()
        {
            var source = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var normal = source ? source.normalJourney : null;
            if (!normal) return "使用正常旅程配置；起终点与车速以配置为准。";
            if (normal.departureStop && normal.arrivalStop)
                return normal.departureStop.displayName + " → " + normal.arrivalStop.displayName +
                    "。当前先体验这一段的赶路节奏，全程安排待定。";
            return "使用正常车速与配置中的起终点，不受课堂演示时长影响。";
        }

        void Journey(string title, string file, string command, string description)
        {
            GUILayout.Space(6);
            bool saved = File.Exists(Local + "/" + file);
            if (GUILayout.Button((saved ? "打开 · " : "生成并打开 · ") + title, GUILayout.Height(26))) Run(command);
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
        }
        void Run(string command)
        {
            lastError = null;
            try
            {
                switch (command)
                {
                    case "从源首次生成": WinterFoodWorldSource.GenerateFromMenu(); break;
                    case "打开正常旅程": WinterFoodWorldSource.OpenNormal(); break;
                    case "打开课堂演示": WinterFoodWorldSource.OpenDemo(); break;
                    case "打开或生成粮运旅程": WinterFoodBranchScene.Open(); break;
                    case "打开或生成探索旅程": WinterExplorationScene.Open(); break;
                    case "调整课堂行驶时长": WinterFoodWorldSource.SelectTiming(); break;
                    case "调整正常行驶参数": WinterFoodWorldSource.SelectNormalTiming(); break;
                    default: throw new InvalidOperationException("找不到沙盘操作入口：" + command);
                }
            }
            catch (Exception error) { lastError = error.Message; Debug.LogException(error); }
            Repaint();
        }
    }
}
