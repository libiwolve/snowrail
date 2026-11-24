using System.Linq;
using Snowrail.Train;
using UnityEditor;
using UnityEngine;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>
    /// Dresses Car_1…Car_4 of the cabin-greybox train with CC0 props from Assets/ThirdParty so the four copies of the
    /// captain's cabin read as a storage, bunk, workshop and dining car. Car_0 is left alone.
    /// The layout is the table below: positions are in CabinGreybox units, which are roughly metres (x across the car,
    /// z towards the front, floor at y 0). Menu ⑭ rebuilds the props from scratch.
    ///
    /// Floor plan every layout has to respect (the captain's animated set stays in each car):
    ///   left wall  x -1.28: table z -1.71…-0.10 (under the window), stove z 0.13…1.36
    ///   right wall x  1.12: gun on the wall z -0.82…0.53 from y 0.74 up, coat z 0.74…1.42, side door z 1.88…2.81
    ///   aisle      x -0.31…0.45 runs the whole length and must stay clear; windows are z -2.09…-0.49 from y 1.10 up
    /// So props go in four pockets: left rear (z -3.5…-1.75), right rear (z -3.5…-0.85, low things up to z 0.5),
    /// left front (z 1.45…3.5) and right front (z 2.9…3.5).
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
            public string Model; public float Scale; public Vector3 Position; public float Yaw; public bool Solid; public Vector3 Stretch;
            public Prop(string model, float scale, float x, float y, float z, float yaw = 0f, bool solid = true)
            { Model = model; Scale = scale; Position = new Vector3(x, y, z); Yaw = yaw; Solid = solid; Stretch = Vector3.one; }

            /// <summary>Per-axis multiplier on top of Scale, for pieces that have to fit a pocket (a long table against a wall).</summary>
            public Prop Stretched(float x, float y, float z) { Stretch = new Vector3(x, y, z); return this; }
        }

        private static readonly Prop[][] Layouts =
        {
            null, // Car_0: captain's cabin, spawn point and evan's interactable stove; untouched
            new[] // Car_1: storage — the quartermaster's stores: bulk at the rear, fuel by the stove, tools by the door
            {
                // left rear: crate stack, a big case with a small one on it, and a wall shelf of small stores above
                new Prop(KayKitDungeon + "crates_stacked", KayKit, -0.80f, 0f, -2.95f),
                new Prop(KayKitDungeon + "box_large", 0.42f, -0.96f, 0f, -2.08f),
                new Prop(KayKitDungeon + "box_small", 0.34f, -0.98f, 0.63f, -2.08f, 18f, false),
                new Prop(KayKitDungeon + "shelf_large", 0.6f, -1.28f, 1.50f, -2.85f, 90f, false),
                new Prop(KayKitDungeon + "trunk_small_A", 0.42f, -1.13f, 1.56f, -3.15f, 90f, false),
                new Prop(KayKitDungeon + "bottle_C_green", 0.28f, -1.13f, 1.56f, -2.80f, 0f, false),
                new Prop(KayKitDungeon + "box_small", 0.22f, -1.13f, 1.56f, -2.48f, 10f, false),
                // right rear: a two-board wall rack (boards at y 0.72 and 1.62) stocked on the floor and on both boards,
                // then barrels under the window and a trunk below the gun
                new Prop(KayKitDungeon + "shelves", 0.6f, 1.27f, 0f, -2.75f, -90f, false),
                new Prop(KayKitDungeon + "trunk_large_B", KayKit, 0.80f, 0f, -3.00f, 90f),
                new Prop(KayKitDungeon + "box_small", KayKit, 0.84f, 0f, -2.40f),
                new Prop(KayKitDungeon + "box_small", 0.28f, 0.96f, 0.72f, -3.18f, 0f, false),
                new Prop(KayKitDungeon + "box_small", 0.28f, 0.96f, 0.72f, -2.84f, 12f, false),
                new Prop(KayKitDungeon + "bottle_B_brown", 0.28f, 0.96f, 0.72f, -2.52f, 0f, false),
                new Prop(KayKitDungeon + "trunk_small_C", 0.4f, 0.96f, 0.72f, -2.28f, 90f, false),
                new Prop(KayKitDungeon + "trunk_medium_A", 0.35f, 0.96f, 1.62f, -3.10f, 90f, false),
                new Prop(KayKitDungeon + "box_small", 0.25f, 0.96f, 1.62f, -2.70f, -8f, false),
                new Prop(KayKitDungeon + "bottle_C_brown", 0.25f, 0.96f, 1.62f, -2.36f, 0f, false),
                new Prop(KayKitDungeon + "barrel_large", 0.34f, 0.80f, 0f, -1.62f),
                new Prop(KayKitDungeon + "barrel_large", 0.34f, 0.80f, 0f, -0.98f, 40f),
                new Prop(KayKitDungeon + "barrel_small", 0.34f, 0.80f, 0.68f, -1.30f, 0f, false),
                new Prop(KayKitDungeon + "trunk_large_A", KayKit, 0.80f, 0f, -0.10f, 90f),
                new Prop(KayKitDungeon + "trunk_small_B", KayKit, 0.80f, 0.45f, -0.10f, 70f, false),
                // on the free edge of the table: the stores ledger and the keys
                new Prop(KayKitFurniture + "book_set", 0.4f, -0.45f, 0.88f, -1.40f, 90f, false),
                new Prop(KayKitDungeon + "keyring", 0.25f, -0.45f, 0.79f, -0.50f, 30f, false),
                // left front, next to the stove: firewood, then a keg at the end
                new Prop(KenneySurvival + "tree-log-small", 1.5f, -1.06f, 0f, 2.00f),
                new Prop(KenneySurvival + "tree-log-small", 1.5f, -0.66f, 0f, 2.00f),
                new Prop(KenneySurvival + "tree-log-small", 1.5f, -0.86f, 0.36f, 2.00f, 0f, false),
                new Prop(KayKitDungeon + "keg", 0.42f, -0.88f, 0f, 3.02f),
                // right front, past the side door: an open barrel holding the long tools
                new Prop(KenneySurvival + "barrel-open", 2.3f, 0.82f, 0f, 3.20f),
                new Prop(KenneySurvival + "tool-shovel", 3.0f, 0.76f, 0.10f, 3.14f, 0f, false),
                new Prop(KenneySurvival + "tool-pickaxe", 3.0f, 0.90f, 0.10f, 3.26f, 60f, false),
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
            new[] // Car_4: dining — two window booths at the rear, the stove as the galley, a sideboard and water at the front
            {
                // The chair model faces its own +x, so yaw -90 looks towards the front of the car and yaw 90 towards the rear:
                // every chair is turned to face its table.
                // left rear: a two-seat booth
                new Prop(KayKitDungeon + "chair", 0.7f, -0.92f, 0f, -3.20f, -90f),
                new Prop(KayKitDungeon + "table_small", 0.66f, -0.92f, 0f, -2.59f),
                new Prop(KayKitDungeon + "chair", 0.7f, -0.92f, 0f, -1.98f, 90f),
                new Prop(KayKitDungeon + "plate_food_A", 0.3f, -1.02f, 0.66f, -2.72f, 0f, false),
                new Prop(KayKitDungeon + "plate_small", 0.4f, -0.82f, 0.66f, -2.44f, 0f, false),
                new Prop(KayKitDungeon + "bottle_A_labeled_brown", 0.3f, -1.12f, 0.66f, -2.44f, 0f, false),
                new Prop(KayKitDungeon + "candle", 0.3f, -0.74f, 0.66f, -2.74f, 0f, false),
                // right rear: the long mess table under the window, a chair at each end
                new Prop(KayKitDungeon + "chair", 0.7f, 0.80f, 0f, -3.20f, -90f),
                new Prop(KayKitDungeon + "table_long", 0.68f, 0.80f, 0f, -2.15f).Stretched(0.47f, 1f, 0.56f),
                new Prop(KayKitDungeon + "chair", 0.7f, 0.80f, 0f, -1.10f, 90f),
                new Prop(KayKitDungeon + "plate_food_B", 0.3f, 0.72f, 0.68f, -2.62f, 0f, false),
                new Prop(KayKitDungeon + "plate_food_A", 0.3f, 0.72f, 0.68f, -1.68f, 90f, false),
                new Prop(KayKitDungeon + "plate_stack", 0.25f, 0.96f, 0.68f, -2.15f, 0f, false),
                new Prop(KayKitDungeon + "bottle_B_green", 0.3f, 0.96f, 0.68f, -2.46f, 0f, false),
                new Prop(KayKitDungeon + "bottle_A_green", 0.3f, 0.96f, 0.68f, -1.84f, 0f, false),
                // below the gun: a trunk with a cushion on it, a spare seat
                new Prop(KayKitDungeon + "trunk_large_C", KayKit, 0.80f, 0f, -0.20f, 90f),
                new Prop(KayKitFurniture + "pillow_A", 0.6f, 0.80f, 0.51f, -0.20f, 90f, false),
                // a runner down the aisle between the booths
                new Prop(KayKitFurniture + "rug_rectangle_stripes_B", 0.4f, 0.07f, 0f, -2.50f, 90f, false),
                // left front, past the stove: the galley sideboard with a shelf over it, and a small barrel at the end
                new Prop(KayKitFurniture + "cabinet_medium", 0.65f, -0.95f, 0f, 2.15f, 90f),
                new Prop(KayKitDungeon + "plate_stack", 0.3f, -1.00f, 0.65f, 1.75f, 0f, false),
                new Prop(KayKitDungeon + "plate", 0.5f, -0.95f, 0.65f, 2.20f, 0f, false),
                new Prop(KenneySurvival + "fish-large", 1.6f, -0.95f, 0.70f, 2.20f, 90f, false),
                new Prop(KayKitDungeon + "bottle_C_brown", 0.3f, -1.05f, 0.65f, 2.60f, 0f, false),
                new Prop(KayKitDungeon + "shelf_large", 0.6f, -1.28f, 1.45f, 2.15f, 90f, false),
                new Prop(KayKitDungeon + "bottle_A_brown", 0.3f, -1.13f, 1.51f, 1.80f, 0f, false),
                new Prop(KayKitDungeon + "bottle_B_brown", 0.3f, -1.13f, 1.51f, 2.15f, 0f, false),
                new Prop(KayKitDungeon + "plate_stack", 0.22f, -1.13f, 1.51f, 2.50f, 0f, false),
                new Prop(KayKitDungeon + "barrel_small", 0.5f, -1.00f, 0f, 3.15f),
                // right front, past the side door: the water butt
                new Prop(KenneySurvival + "barrel-open", 2.3f, 0.82f, 0f, 3.20f),
                new Prop(KenneySurvival + "bucket", Kenney, 0.50f, 0f, 3.36f, 0f, false),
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
        public static void Dress() { Apply(i => true); }

        [MenuItem("Snowrail/列车/⑮ 隐藏 Car_1–Car_4 里重复的车长家具（不动道具）", false, 83)]
        public static void HideCaptainFurniture() { Apply(i => false); }

        /// <summary>Rebuilds the props of the listed cars only (1…4), so the other cars' objects keep their ids.</summary>
        public static void Rebuild(params int[] cars) { Apply(i => System.Array.IndexOf(cars, i) >= 0); }

        private static void Apply(System.Func<int, bool> rebuild)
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
                    if (Layouts[i] == null) continue;
                    bool rebuildProps = rebuild(i);
                    Transform old = greybox.Find(GroupName);
                    if (old != null && rebuildProps) Object.DestroyImmediate(old.gameObject);

                    foreach (string name in CaptainOnly)
                    {
                        Transform piece = greybox.Find("01_家具/" + name);
                        if (piece == null || !piece.gameObject.activeSelf) continue;
                        piece.gameObject.SetActive(false);
                        hidden++;
                    }
                    if (!rebuildProps)
                    {
                        if (old != null) Mute(old);
                        continue;
                    }

                    Transform group = new GameObject(GroupName).transform;
                    group.SetParent(greybox, false);
                    foreach (Prop prop in Layouts[i])
                    {
                        var model = AssetDatabase.LoadAssetAtPath<GameObject>(prop.Model + ".fbx");
                        if (model == null) { Debug.LogError("[列车布置] 找不到 " + prop.Model + ".fbx（先导入 Assets/ThirdParty）。"); continue; }
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, group);
                        instance.transform.localPosition = prop.Position;
                        instance.transform.localRotation = Quaternion.Euler(0f, prop.Yaw, 0f);
                        instance.transform.localScale = prop.Stretch * prop.Scale;
                        if (prop.Solid && TrainInteriorColliders.RendererBounds(instance.transform, instance.transform, out Bounds bounds))
                        {
                            var box = instance.AddComponent<BoxCollider>();
                            box.center = bounds.center;
                            box.size = bounds.size;
                        }
                        placed++;
                    }
                    Mute(group);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[列车布置] " + path + "：Car_1–Car_4 共摆了 " + placed + " 个第三方道具，隐藏了 " + hidden + " 件重复的车长家具。跑一次菜单 ⑬ 确认车厢还走得通。");
        }

        /// <summary>Swaps every pack material under the group for its muted copy (see TrainPropPalette).</summary>
        private static void Mute(Transform group)
        {
            foreach (Renderer renderer in group.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++) materials[m] = TrainPropPalette.Muted(materials[m]);
                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>Batch entry: dress, then run the contract check (which includes the walk-through test).</summary>
        public static void BatchRun()
        {
            Dress();
            TrainInteriorColliders.CheckContract();
        }
    }
}
