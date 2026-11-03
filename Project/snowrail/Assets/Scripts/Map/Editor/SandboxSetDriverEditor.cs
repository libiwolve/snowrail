using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// `SandboxSetDriver` 的 Inspector：只负责把那几个按钮画出来，真正干活的是 `SandboxSetTool`。
    /// 这样运行时脚本不依赖任何 Editor 代码，打包也不会带上工具逻辑。
    /// </summary>
    [CustomEditor(typeof(SandboxSetDriver))]
    public sealed class SandboxSetDriverEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            var driver = (SandboxSetDriver)target;

            EditorGUILayout.LabelField("一键操作（参数取上面这些）", EditorStyles.boldLabel);

            if (GUILayout.Button("① 搭/重搭沙盘布设（台面 + 腿 + 四个道具 + 相机）", GUILayout.Height(24)))
            {
                SandboxSetTool.RunBuild(driver);
            }
            if (GUILayout.Button("⑤ 光照修复（关雾 + 主光软阴影 + 环境光中性 + 关掉备光）", GUILayout.Height(24)))
            {
                SandboxSetTool.RunFixLight(driver);
            }
            if (GUILayout.Button("⑦ 相机归正（去掉滚转 + 按俯角装下全图）", GUILayout.Height(24)))
            {
                SandboxSetTool.RunFixCamera(driver);
            }
            if (GUILayout.Button("⑧ 天空：渐变天空盒（用下面的天空颜色）", GUILayout.Height(24)))
            {
                SandboxSetTool.RunFixSky(driver);
            }
            if (GUILayout.Button("④ 地图归位（摘到场景根 + 缩放 ×1 + 居中）"))
            {
                SandboxSetTool.RunNormalizeMap();
            }
            if (GUILayout.Button("② 删掉沙盘布设（地图保留）"))
            {
                SandboxSetTool.RunRemoveAll();
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "台面厚度/外扩/腿高都是按地图尺寸算的，地图多大台面就多大。\n" +
                "改完参数点「①」重搭一次即可；只想改光就点「⑤」。",
                MessageType.Info);
        }

        [MenuItem("Tools/Snowrail/沙盘布设/⑥ 在场景里建「沙盘布设控制器」（之后都在 Inspector 里调）", false, 65)]
        private static void CreateDriver()
        {
            SandboxSetDriver found = Object.FindObjectsOfType<SandboxSetDriver>().Length > 0
                ? Object.FindObjectsOfType<SandboxSetDriver>()[0] : null;
            if (found == null)
            {
                var go = new GameObject("沙盘布设控制器");
                Undo.RegisterCreatedObjectUndo(go, "建沙盘布设控制器");
                found = go.AddComponent<SandboxSetDriver>();
            }
            Selection.activeObject = found;
            EditorGUIUtility.PingObject(found);
        }
    }
}
