using System;
using System.Linq;
using Snowrail.Exploration;
using Snowrail.Map.Regions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.Editor
{
    public static class ExpeditionBoardSetup
    {
        [MenuItem("Snowrail/探险/应用冬日棋盘美术")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            const string path = "Assets/Resources/Expedition/WinterBoard.asset";
            var board = AssetDatabase.LoadAssetAtPath<ExpeditionBoardStyle>(path);
            if (!board) { board = ScriptableObject.CreateInstance<ExpeditionBoardStyle>(); AssetDatabase.CreateAsset(board, path); }
            board.surfaceShader = Shader.Find("Snowrail/Expedition Winter Board");
            var atlas = AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>("Assets/Art/RegionAtlasV02/Atlas.asset");
            board.trees = atlas.forest.Template(4).prefabs.ToArray();
            board.treeHeight = new Vector2(1.4f, 2.1f);
            board.tileInset = .990f;
            board.bevel = .025f;
            EditorUtility.SetDirty(board);
            var art = Resources.Load<ExpeditionWorldArt>("Expedition/ExpeditionWorld");
            art.boardStyle = board; art.maxRelief = .45f;
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            OpeningStationSceneSetup.Industrial();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.48f, .55f, .62f);
            foreach (var light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light.type == LightType.Directional) { light.color = new Color(.90f, .94f, 1f); light.intensity = .85f; }
            var camera = Camera.main;
            if (camera)
            {
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .17f, .20f);
                var rig = camera.GetComponent<ExpeditionMapCameraRig>();
                if (rig)
                {
                    var so = new SerializedObject(rig);
                    so.FindProperty("_pitch").floatValue = 65;
                    so.FindProperty("_farPitch").floatValue = 65;
                    so.FindProperty("_maxZoom").floatValue = 9;
                    so.FindProperty("_distance").floatValue = 46;
                    so.FindProperty("_edgeMargin").floatValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    camera.transform.position = new Vector3(0, 46 * Mathf.Sin(65 * Mathf.Deg2Rad), -1.6f - 46 * Mathf.Cos(65 * Mathf.Deg2Rad));
                    camera.transform.rotation = Quaternion.Euler(65, 0, 0);
                }
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("冬日棋盘：沙盘同源树棋子、雪灰六边格、未知格覆盖；节点与剧情规则保持。");
        }
    }
}
