// =============================================================================
//  FacilityUiArtInstaller.cs —— 设施 UI 贴图安装 + 接线（仓库 / 火炉）
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/安装设施 UI 贴图（16 张 + 接线）
//
//  两件事，幂等：
//    ① 修 16 张图的导入设置：Sprite/Single/FullRect/PPU200/Uncompressed/关 Mip/
//       ★ Wrap 统一 Clamp（交付的 .meta 里全是 Repeat），border 按表。
//    ② 接进 InteractWindowUI.prefab 的 WarehouseWindowView / StoveWindowView：
//       火焰 on/off/glow、槽位空/可放/锁定、两条（轨道/燃料/冷却）、时间图标、
//       仓库滚动条轨道/滑块、空仓插图、tab 底色（复用 EventUI 窗框）。
//
//  只改导入设置与这些 Sprite 字段，不动布局 / 不动其它脚本字段。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class FacilityUiArtInstaller
    {
        private const string PrefabPath = "Assets/Prefabs/UI/InteractWindowUI.prefab";
        private const string Root = "Assets/Textures/UI/Facilities/";
        private const string EventArt = "Assets/Textures/UI/EventUI/";

        private sealed class Spec
        {
            public string Path; public int MaxSize; public Vector4 Border;
            public Spec(string path, int maxSize, int border)
            {
                Path = path; MaxSize = maxSize;
                Border = new Vector4(border, border, border, border);
            }
            public Spec(string path, int maxSize, Vector4 border) { Path = path; MaxSize = maxSize; Border = border; }
        }

        private static readonly Spec[] Specs =
        {
            new Spec(Root + "Stove/UI_Facility_Flame_On.png",        1024, 0),
            new Spec(Root + "Stove/UI_Facility_Flame_Off.png",       1024, 0),
            new Spec(Root + "Stove/UI_Facility_Flame_Glow.png",      1024, 0),
            new Spec(Root + "Stove/UI_Facility_Slot_Empty.png",      1024, 24),
            new Spec(Root + "Stove/UI_Facility_Slot_Hover.png",      1024, 24),
            new Spec(Root + "Stove/UI_Facility_Slot_Valid.png",      1024, 24),
            new Spec(Root + "Stove/UI_Facility_Slot_Locked.png",     1024, 24),
            new Spec(Root + "Stove/UI_Facility_Bar_Track.png",       1024, 16),
            new Spec(Root + "Stove/UI_Facility_Bar_Fuel.png",        1024, 16),
            new Spec(Root + "Stove/UI_Facility_Bar_Cooldown.png",    1024, 16),
            new Spec(Root + "Stove/UI_Facility_TimeIcon.png",         256, 0),
            new Spec(Root + "Shared/UI_Facility_ScrollTrack.png",    1024, new Vector4(18, 16, 18, 16)),
            new Spec(Root + "Shared/UI_Facility_ScrollHandle.png",    256, 14),
            new Spec(Root + "Shared/UI_Facility_ScrollHandle_Hover.png", 256, 14),
            new Spec(Root + "Shared/UI_Facility_CardDragShadow.png", 1024, 0),
            new Spec(Root + "Storage/UI_Facility_StorageEmpty.png",  1024, 0),
        };

        [MenuItem("Tools/Snowrail/UI/安装设施 UI 贴图（16 张 + 接线）")]
        public static void Run()
        {
            int imported = FixImporters();

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == PrefabPath)
            {
                Debug.LogError("[Facility UI] 请先关掉 InteractWindowUI 的 Prefab Mode。导入设置已修好，Prefab 未动。");
                return;
            }

            int wired = WirePrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Facility UI] 完成：导入设置 {imported}/{Specs.Length}，接线 {wired} 处。");
        }

        private static int FixImporters()
        {
            int done = 0;
            foreach (var spec in Specs)
            {
                var importer = AssetImporter.GetAtPath(spec.Path) as TextureImporter;
                if (importer == null) { Debug.LogWarning("[Facility UI] 找不到 " + spec.Path); continue; }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 200f;          // 2× 交付口径
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;    // 交付的 meta 是 Repeat，这里改成 Clamp
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = spec.MaxSize;
                importer.spriteBorder = spec.Border;

                var s = new TextureImporterSettings();
                importer.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(s);

                importer.SaveAndReimport();
                done++;
            }
            return done;
        }

        private static int WirePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null) { Debug.LogError("[Facility UI] 读不到 " + PrefabPath); return 0; }

            int n = 0;
            try
            {
                foreach (var stove in root.GetComponentsInChildren<StoveWindowView>(true))
                {
                    var so = new SerializedObject(stove);
                    n += Set(so, "_flameOnSprite", Load(Root + "Stove/UI_Facility_Flame_On.png"));
                    n += Set(so, "_flameOffSprite", Load(Root + "Stove/UI_Facility_Flame_Off.png"));
                    n += Set(so, "_flameGlowSprite", Load(Root + "Stove/UI_Facility_Flame_Glow.png"));
                    n += Set(so, "_slotEmptySprite", Load(Root + "Stove/UI_Facility_Slot_Empty.png"));
                    n += Set(so, "_slotValidSprite", Load(Root + "Stove/UI_Facility_Slot_Valid.png"));
                    n += Set(so, "_slotLockedSprite", Load(Root + "Stove/UI_Facility_Slot_Locked.png"));
                    n += Set(so, "_barTrackSprite", Load(Root + "Stove/UI_Facility_Bar_Track.png"));
                    n += Set(so, "_barFuelSprite", Load(Root + "Stove/UI_Facility_Bar_Fuel.png"));
                    n += Set(so, "_barCooldownSprite", Load(Root + "Stove/UI_Facility_Bar_Cooldown.png"));
                    n += Set(so, "_timeIconSprite", Load(Root + "Stove/UI_Facility_TimeIcon.png"));
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                foreach (var warehouse in root.GetComponentsInChildren<WarehouseWindowView>(true))
                {
                    var so = new SerializedObject(warehouse);
                    n += Set(so, "_scrollTrackSprite", Load(Root + "Shared/UI_Facility_ScrollTrack.png"));
                    n += Set(so, "_scrollHandleSprite", Load(Root + "Shared/UI_Facility_ScrollHandle.png"));
                    n += Set(so, "_emptySprite", Load(Root + "Storage/UI_Facility_StorageEmpty.png"));
                    // tab 底：沿用 EventUI 窗框（美术清单 §3.1 已定，实测正常）
                    n += Set(so, "_tabNormalSprite", Load(EventArt + "UI_Window_TitleBar.png"));
                    n += Set(so, "_tabActiveSprite", Load(EventArt + "UI_Btn_Confirm.png"));
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }
            return n;
        }

        private static int Set(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[Facility UI] {so.targetObject.GetType().Name} 上没有 {field}"); return 0; }
            p.objectReferenceValue = value;
            return value != null ? 1 : 0;
        }

        private static Sprite Load(string path)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp == null) Debug.LogWarning("[Facility UI] 载入失败：" + path);
            return sp;
        }
    }
}
