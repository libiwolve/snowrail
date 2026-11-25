using System.Collections.Generic;
using System.Linq;
using Snowrail.Facilities;
using Snowrail.Train;
using UnityEditor;
using UnityEngine;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>后两节车的布局直接保存在独立 prefab 中。编辑源资产即可更新整列车。</summary>
    public static class TrainCarDressing
    {
        private const string TrainPath = "Assets/Prefabs/train/[列车].prefab";

        [MenuItem("Snowrail/列车/⑭ 编辑储物车内装", false, 82)]
        private static void OpenStorage() => Open(1);

        [MenuItem("Snowrail/列车/⑮ 编辑起居车内装", false, 83)]
        private static void OpenLiving() => Open(2);

        private static void Open(int index)
        {
            var kit = Resources.Load<TrainConsist>("Trains/TrainConsist");
            var convoy = kit && kit.trainPrefab ? kit.trainPrefab.GetComponentInChildren<TrainConvoy>(true) : null;
            Transform room = convoy && convoy.cars != null && index < convoy.cars.Length ? NestedRoom(convoy.cars[index]) : null;
            if (room != null) AssetDatabase.OpenAsset(PrefabUtility.GetCorrespondingObjectFromSource(room.gameObject));
            else Debug.LogError("当前编组的 Car_" + index + "/Body 缺少独立内装 prefab");
        }

        private static Transform NestedRoom(Transform car)
        {
            Transform body = car ? car.Find("Body") : null;
            if (body == null || body.childCount != 1) return null;
            Transform room = body.GetChild(0);
            return PrefabUtility.IsAnyPrefabInstanceRoot(room.gameObject) ? room : null;
        }

        internal static void CheckInstalled(string path, List<Transform> cars, List<string> problems)
        {
            if (path != TrainPath) return;
            if (cars.Count != 3)
            {
                problems.Add("正式编组需要车头、储物车和起居车，实际有 " + cars.Count + " 节");
                return;
            }

            var convoy = cars[0].GetComponentInParent<TrainConvoy>();
            if (convoy == null || convoy.cars == null || convoy.cars.Length != 3 ||
                convoy.cars[0] != cars[0] || convoy.cars[1] != cars[1] || convoy.cars[2] != cars[2])
                problems.Add("TrainConvoy 的编组顺序应为 Car_0、Car_1、Car_2");

            Transform storage = NestedRoom(cars[1]), living = NestedRoom(cars[2]);
            if (storage == null || living == null)
            {
                problems.Add("Car_1 和 Car_2 的 Body 各需要一个独立内装 prefab");
                return;
            }
            if (PrefabUtility.GetCorrespondingObjectFromSource(storage.gameObject) ==
                PrefabUtility.GetCorrespondingObjectFromSource(living.gameObject))
                problems.Add("储物车和起居车共用了同一个内装 prefab");
            if (!storage.GetComponentInChildren<WarehouseInteractable>())
                problems.Add("储物车缺少可用的仓库交互点");
            CheckRoom(storage, problems);
            CheckRoom(living, problems);
        }

        private static void CheckRoom(Transform room, List<string> problems)
        {
            Transform shell = room.Find("车体"), furnishings = room.Find("陈设");
            if (shell == null || furnishings == null)
            {
                problems.Add(room.name + " 缺少车体或陈设分组");
                return;
            }

            // The shell is built from rectangular panels. Use each panel's actual bounds
            // so that empty window and gangway openings stay empty in this check, too.
            var panels = shell.GetComponentsInChildren<MeshFilter>();
            var walls = panels.Select(panel => TrainInteriorColliders.MeshInSpace(room, panel)).ToArray();
            var props = furnishings.GetComponentsInChildren<MeshFilter>();
            var bounds = props.Select(prop => TrainInteriorColliders.MeshInSpace(room, prop)).ToArray();
            var models = props.Select(prop => PrefabUtility.GetNearestPrefabInstanceRoot(prop.gameObject)).ToArray();
            for (int i = 0; i < props.Length; i++)
            {
                for (int j = 0; j < walls.Length; j++)
                    if (Overlap(bounds[i], walls[j]))
                        problems.Add(room.name + "：" + props[i].name + " 的包围盒与 " + panels[j].name + " 重叠");
                for (int j = 0; j < i; j++)
                {
                    // A compound prop can have joined meshes within its own source model.
                    if (models[i] != null && models[i] != room.gameObject && models[i] == models[j]) continue;
                    if (Overlap(bounds[i], bounds[j]))
                        problems.Add(room.name + "：" + props[i].name + " 与 " + props[j].name + " 的陈设包围盒重叠");
                }
            }
        }

        private static bool Overlap(Bounds a, Bounds b)
        {
            Vector3 depth = Vector3.Min(a.max, b.max) - Vector3.Max(a.min, b.min);
            return Mathf.Min(depth.x, depth.y, depth.z) > .005f;
        }

        // Existing batch entry for the production train. Loading the prefab already
        // resolves both interiors, so validation needs no asset rewrite.
        public static void BatchRun()
        {
            if (!TrainInteriorColliders.ValidateContract())
                throw new System.InvalidOperationException("列车 prefab 契约检查未通过，详见控制台。");
        }
    }
}
