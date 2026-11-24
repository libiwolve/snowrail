using System.Linq;
using Snowrail.Train;
using UnityEditor;
using UnityEngine;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>
    /// Dresses Car_1…Car_4 of the cabin-greybox train with CC0 props from Assets/ThirdParty so the four copies of the
    /// captain's cabin read as a storage, bunk, workshop and pantry car. Car_0 is left alone.
    /// The layout is the table below: positions are in CabinGreybox units (x across the car, z towards the front),
    /// and only the four empty corners are used so the aisle stays clear. Menu ⑭ rebuilds the props from scratch.
    /// </summary>
    public static class TrainCarDressing
    {
        private const string ConsistPath = "Assets/Resources/Trains/TrainConsist.asset";
        private const string GroupName = "03_道具_ThirdParty";
        private const string KayKitDungeon = "Assets/ThirdParty/KayKit/DungeonRemastered/Models/";
        private const string KayKitFurniture = "Assets/ThirdParty/KayKit/FurnitureBits/Models/";
        private const string KenneySurvival = "Assets/ThirdParty/Kenney/SurvivalKit/Models/";
        private const float KayKit = 0.45f;   // KayKit ships at roughly twice the cabin's furniture scale
        private const float Kenney = 2.6f;    // Kenney's survival kit ships at roughly a third of it

        private struct Prop
        {
            public string Model; public float Scale; public Vector3 Position; public float Yaw; public bool Solid;
            public Prop(string model, float scale, float x, float y, float z, float yaw = 0f, bool solid = true)
            { Model = model; Scale = scale; Position = new Vector3(x, y, z); Yaw = yaw; Solid = solid; }
        }

        private static readonly Prop[][] Layouts =
        {
            null, // Car_0: captain's cabin, spawn point and evan's interactable stove; untouched
            new[] // Car_1: storage
            {
                new Prop(KayKitDungeon + "crates_stacked", KayKit, -0.80f, 0f, -2.95f),
                new Prop(KayKitDungeon + "barrel_large", KayKit, 0.85f, 0f, -3.02f),
                new Prop(KayKitDungeon + "barrel_small", KayKit, 0.98f, 0f, -2.36f),
                new Prop(KayKitDungeon + "keg", KayKit, -0.85f, 0f, 2.15f),
                new Prop(KayKitDungeon + "trunk_large_A", KayKit, -0.90f, 0f, 3.05f, 90f),
                new Prop(KayKitDungeon + "trunk_small_B", KayKit, -0.90f, 0.45f, 3.05f, 70f, false),
                new Prop(KayKitDungeon + "box_small", KayKit, 0.98f, 0f, 3.20f),
                new Prop(KayKitDungeon + "box_small", KayKit, 0.98f, 0.45f, 3.20f, 20f, false),
            },
            new[] // Car_2: bunks
            {
                new Prop(KayKitDungeon + "bed_frame", KayKit, -0.92f, 0f, 2.50f),
                new Prop(KayKitDungeon + "bed_frame", KayKit, 0.92f, 0f, -2.80f, 180f),
                new Prop(KayKitDungeon + "trunk_large_B", KayKit, -0.90f, 0f, -3.05f, 90f),
                new Prop(KayKitFurniture + "lamp_table", KayKit, -0.90f, 0.45f, -3.05f, 0f, false),
                new Prop(KayKitDungeon + "trunk_medium_C", KayKit, 0.98f, 0f, 3.20f, 90f),
            },
            new[] // Car_3: workshop
            {
                new Prop(KenneySurvival + "workbench", Kenney, -0.85f, 0f, 2.05f, 90f),
                new Prop(KenneySurvival + "workbench-anvil", Kenney, -0.85f, 0f, 2.95f, 90f),
                new Prop(KenneySurvival + "workbench-grind", Kenney, 0.85f, 0f, -2.95f, -90f),
                new Prop(KenneySurvival + "bucket", Kenney, 0.98f, 0f, -2.32f),
                new Prop(KenneySurvival + "resource-planks", 1.6f, -0.90f, 0f, -2.95f),
                new Prop(KenneySurvival + "barrel-open", Kenney, 0.98f, 0f, 3.20f),
            },
            new[] // Car_4: pantry
            {
                new Prop(KayKitDungeon + "keg", KayKit, -0.85f, 0f, -2.95f),
                new Prop(KayKitFurniture + "cabinet_medium", KayKit, 1.03f, 0f, -2.85f, 90f),
                new Prop(KayKitDungeon + "bottle_A_labeled_brown", KayKit, 1.03f, 0.45f, -3.10f, 0f, false),
                new Prop(KayKitDungeon + "bottle_B_green", KayKit, 1.03f, 0.45f, -2.85f, 0f, false),
                new Prop(KayKitDungeon + "plate_stack", KayKit, 1.03f, 0.45f, -2.58f, 0f, false),
                new Prop(KayKitDungeon + "barrel_small_stack", KayKit, -1.03f, 0f, 2.10f, 90f),
                new Prop(KayKitDungeon + "barrel_large", KayKit, -0.85f, 0f, 2.95f),
                new Prop(KayKitDungeon + "box_small", KayKit, 0.98f, 0f, 3.20f),
                new Prop(KayKitDungeon + "bottle_C_brown", KayKit, 0.98f, 0.45f, 3.20f, 0f, false),
            },
        };

        /// <summary>
        /// Captain's-cabin furniture that is switched off in every dressed car, so the car's own props carry its role.
        /// Only static pieces are listed. The rest of the captain's set stays because it is animated or holds something
        /// that is: the table carries the flickering lamp, clock, thermometer and weather ball; the stove has the swaying
        /// fire door, the kettle steam and the boiler light; gun, coat, floor cans and door lantern sway with the cabin;
        /// the door has its Animator. Pieces are deactivated, not deleted: re-tick one in the Inspector to bring it back.
        /// </summary>
        private static readonly string[] CaptainOnly = { "StorageCabinet", "ChairBack", "Stool", "Carpet", "Painting" };

        [MenuItem("Snowrail/列车/⑭ 用第三方道具布置车厢（重建 Car_1–Car_4）", false, 82)]
        public static void Dress() { Apply(true); }

        [MenuItem("Snowrail/列车/⑮ 隐藏 Car_1–Car_4 里重复的车长家具（不动道具）", false, 83)]
        public static void HideCaptainFurniture() { Apply(false); }

        private static void Apply(bool rebuildProps)
        {
            var consist = AssetDatabase.LoadAssetAtPath<TrainConsist>(ConsistPath);
            if (consist == null || consist.trainPrefab == null) { Debug.LogError("[列车布置] " + ConsistPath + " 没有指定 trainPrefab。"); return; }
            string path = AssetDatabase.GetAssetPath(consist.trainPrefab);

            int placed = 0, hidden = 0;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = 0; i < Layouts.Length; i++)
                {
                    Transform greybox = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Car_" + i)?.Find("Body/CabinGreybox");
                    if (greybox == null) continue;   // a different train: nothing to dress
                    Transform old = greybox.Find(GroupName);
                    if (old != null && rebuildProps) Object.DestroyImmediate(old.gameObject);
                    if (Layouts[i] == null) continue;

                    foreach (string name in CaptainOnly)
                    {
                        Transform piece = greybox.Find("01_家具/" + name);
                        if (piece == null || !piece.gameObject.activeSelf) continue;
                        piece.gameObject.SetActive(false);
                        hidden++;
                    }
                    if (!rebuildProps) continue;

                    Transform group = new GameObject(GroupName).transform;
                    group.SetParent(greybox, false);
                    foreach (Prop prop in Layouts[i])
                    {
                        var model = AssetDatabase.LoadAssetAtPath<GameObject>(prop.Model + ".fbx");
                        if (model == null) { Debug.LogError("[列车布置] 找不到 " + prop.Model + ".fbx（先导入 Assets/ThirdParty）。"); continue; }
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, group);
                        instance.transform.localPosition = prop.Position;
                        instance.transform.localRotation = Quaternion.Euler(0f, prop.Yaw, 0f);
                        instance.transform.localScale = Vector3.one * prop.Scale;
                        if (prop.Solid && TrainInteriorColliders.RendererBounds(instance.transform, instance.transform, out Bounds bounds))
                        {
                            var box = instance.AddComponent<BoxCollider>();
                            box.center = bounds.center;
                            box.size = bounds.size;
                        }
                        placed++;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[列车布置] " + path + "：Car_1–Car_4 共摆了 " + placed + " 个第三方道具，隐藏了 " + hidden + " 件重复的车长家具。跑一次菜单 ⑬ 确认车厢还走得通。");
        }

        /// <summary>Batch entry: dress, then run the contract check (which includes the walk-through test).</summary>
        public static void BatchRun()
        {
            Dress();
            TrainInteriorColliders.CheckContract();
        }
    }
}
