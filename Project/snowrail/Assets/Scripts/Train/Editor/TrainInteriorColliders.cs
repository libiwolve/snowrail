using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Snowrail.Interaction;
using Snowrail.Player;
using Snowrail.Train;
using UnityEditor;
using UnityEngine;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>
    /// Model-side follow-up to the 2026-11-19 train/player/camera/interaction handoff:
    /// ⑫ gives the solid interior furniture of every car a collider (the handoff leaves this to the model team),
    /// ⑬ checks the train, gangway and player prefabs against the contract in §5 of that handoff.
    /// Both read the prefab from Resources/Trains/TrainConsist.asset, so they follow whatever train is plugged in.
    /// </summary>
    public static class TrainInteriorColliders
    {
        private const string ConsistPath = "Assets/Resources/Trains/TrainConsist.asset";
        private const string PlayerConfigPath = "Assets/Resources/PlayerConfig.asset";

        /// <summary>
        /// Furniture the player should bump into. One box per object, fitted to its meshes.
        /// `maindoor` is the animated door leaf: the box sits on it (not on the Door root) so it swings with the
        /// animation and so a door interaction script can live on the object the ray actually hits.
        /// Left out on purpose: floor cans, carpet, kettle and the wall-hung coat, gun, painting and lantern.
        /// </summary>
        public static readonly string[] SolidFurniture = { "Stove", "StovePipe", "StorageCabinet", "Stool", "ChairBack", "maindoor" };

        private static readonly Regex CarName = new Regex(@"^Car_(\d+)$");

        [MenuItem("Snowrail/列车/⑫ 内装补碰撞体（炉子·柜子·凳子·门）", false, 80)]
        public static void AddFurnitureColliders()
        {
            string path = TrainPrefabPath();
            if (path == null) return;

            var log = new StringBuilder();
            int added = 0, kept = 0;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (Transform car in Cars(root))
                {
                    Transform body = car.Find("Body");
                    if (body == null) continue;
                    foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
                    {
                        if (!SolidFurniture.Contains(t.name.Trim())) continue;
                        if (HasSolidCollider(t)) { kept++; continue; }
                        if (!RendererBounds(t, t, out Bounds local)) continue;

                        var box = t.gameObject.AddComponent<BoxCollider>();
                        box.center = local.center;
                        box.size = local.size;
                        added++;
                        log.AppendLine("  + " + car.name + "/" + t.name.Trim() + "  " + SizeInCar(car, box));
                    }
                }
                if (added > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[列车内装] " + path + "：新增 " + added + " 个碰撞体，已有 " + kept + " 个保持不动。\n" + log);
        }

        [MenuItem("Snowrail/列车/⑬ 检查列车·过道·玩家 prefab 契约", false, 81)]
        public static void CheckContract() => ValidateContract();

        internal static bool ValidateContract()
        {
            var problems = new List<string>();
            var notes = new List<string>();

            string path = TrainPrefabPath();
            if (path != null) CheckTrain(path, problems, notes);
            else problems.Add("没有可以检查的列车 prefab");
            CheckGangway(problems, notes);
            CheckPlayer(problems, notes);
            if (!UnityEditorInternal.InternalEditorUtility.tags.Contains("Interactable"))
                problems.Add("Project Settings 里没有 `Interactable` tag");

            string report = "[列车契约] " + (problems.Count == 0 ? "全部通过" : problems.Count + " 个问题")
                            + "\n" + string.Join("\n", problems.Select(p => "  ✗ " + p))
                            + (problems.Count > 0 ? "\n" : "") + string.Join("\n", notes.Select(n => "  · " + n));
            if (problems.Count == 0) Debug.Log(report); else Debug.LogWarning(report);
            return problems.Count == 0;
        }

        /// <summary>Batch entry: Unity -batchmode -executeMethod Snowrail.TrainVisuals.EditorTools.TrainInteriorColliders.BatchRun</summary>
        public static void BatchRun()
        {
            AddFurnitureColliders();
            CheckContract();
        }

        // ---------------------------------------------------------------- checks

        private static void CheckTrain(string path, List<string> problems, List<string> notes)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                List<Transform> cars = Cars(root);
                if (cars.Count == 0) { problems.Add(path + " 里找不到 Car_0…Car_N"); return; }
                for (int i = 0; i < cars.Count; i++)
                    if (cars[i].name != "Car_" + i) problems.Add("车厢编号不连续：第 " + i + " 节叫 " + cars[i].name);
                TrainCarDressing.CheckInstalled(path, cars, problems);

                int spawns = 0;
                foreach (Transform car in cars)
                {
                    Transform body = car.Find("Body");
                    if (body == null) { problems.Add(car.name + " 缺 Body"); continue; }
                    if (car.Find("Bogie_F") == null || car.Find("Bogie_R") == null)
                        notes.Add(car.name + " 没有 Bogie_F / Bogie_R（车长与轴距改用后备值）");

                    if (!RendererBounds(car, body, out Bounds shell)) { problems.Add(car.name + "/Body 里没有网格"); continue; }
                    if (shell.size.x > shell.size.z)
                        problems.Add(car.name + " 的长轴不在局部 Z（" + shell.size.x.ToString("0.00") + " × " + shell.size.z.ToString("0.00") + "）→ 车会横着跑");

                    BoxCollider[] boxes = body.GetComponentsInChildren<BoxCollider>(false).Where(b => b.enabled && !b.isTrigger).ToArray();
                    Bounds[] inCar = boxes.Select(b => BoxInSpace(car, b)).ToArray();
                    bool floor = inCar.Any(b => b.max.y < shell.center.y && b.size.x > shell.size.x * 0.5f && b.size.z > shell.size.z * 0.5f);
                    if (!floor) problems.Add(car.name + " 找不到地板碰撞体 → 玩家会掉下去");
                    // A side wall is closed when solid boxes hugging that side cover the car's length at waist height.
                    float waist = shell.min.y + shell.size.y * 0.35f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float edge = side < 0 ? shell.min.x : shell.max.x;
                        float covered = Coverage(inCar.Where(b => b.min.y < waist && b.max.y > waist
                                                                  && Mathf.Abs(b.center.x - edge) < shell.size.x * 0.15f), shell.min.z, shell.max.z);
                        if (covered < 0.9f)
                            problems.Add(car.name + (side < 0 ? " 左" : " 右") + "侧墙的碰撞体只盖住车长的 " + (covered * 100f).ToString("0") + "% → 玩家会走出车外");
                    }

                    foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
                    {
                        string n = t.name.Trim();
                        if (Normalize(n) == "spawnplayerpoint") spawns++;
                        if (SolidFurniture.Contains(n) && t.gameObject.activeInHierarchy && !HasSolidCollider(t)) problems.Add(car.name + "/" + n + " 没有碰撞体（跑一次菜单 ⑫）");
                        if (t.CompareTag("Interactable"))
                        {
                            if (t.GetComponent<Collider>() == null) problems.Add(car.name + "/" + n + " 有 Interactable tag 但自己身上没有碰撞体");
                            if (t.GetComponent<IInteractable>() == null) problems.Add(car.name + "/" + n + " 有 Interactable tag 但没挂互动脚本");
                        }
                    }
                    notes.Add(car.name + "：车体 " + shell.size.x.ToString("0.00") + " × " + shell.size.y.ToString("0.00") + " × " + shell.size.z.ToString("0.00")
                              + " m，实心碰撞体 " + boxes.Length + " 个");

                    Bounds[] floors = inCar.Where(b => b.max.y < shell.center.y && b.size.x > shell.size.x * 0.5f && b.size.z > shell.size.z * 0.5f).ToArray();
                    if (floors.Length > 0) CheckWalkable(root, car, body, shell, floors.Max(b => b.max.y), problems, notes);
                }
                if (spawns == 0) notes.Add("没有 `spawn player point` → 运行时自动建一个（BridgeConfig.carIndex 那一节）");
                else if (spawns > 1) notes.Add("`spawn player point` 有 " + spawns + " 个，只会用第一个");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Slides the player's capsule over a grid of the car floor and flood-fills from the rear end to the front end:
        /// the furniture colliders must leave a way through, and the spawn point must not sit inside one.
        /// </summary>
        private static void CheckWalkable(GameObject root, Transform car, Transform body, Bounds shell, float floorTop,
            List<string> problems, List<string> notes)
        {
            float radius = 0.1f, height = 0.4f;
            var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath);
            CharacterController controller = config != null && config.playerPrefab != null ? config.playerPrefab.GetComponent<CharacterController>() : null;
            if (controller != null)
            {
                Vector3 scale = controller.transform.lossyScale;
                radius = controller.radius * Mathf.Max(scale.x, scale.z);
                height = Mathf.Max(controller.height * scale.y, radius * 2f);
            }

            PhysicsScene physics = root.scene.GetPhysicsScene();
            Physics.SyncTransforms();
            var hits = new Collider[8];
            float low = floorTop + radius + 0.02f, high = floorTop + height - radius + 0.02f;
            bool Blocked(float x, float z)
            {
                return physics.OverlapCapsule(car.TransformPoint(new Vector3(x, low, z)), car.TransformPoint(new Vector3(x, high, z)),
                    radius, hits, ~0, QueryTriggerInteraction.Ignore) > 0;
            }

            const float cell = 0.05f;
            int nx = Mathf.Max(1, Mathf.FloorToInt((shell.size.x - radius * 2f) / cell)), nz = Mathf.Max(2, Mathf.FloorToInt((shell.size.z - radius * 2f) / cell));
            var free = new bool[nx, nz];
            int freeCount = 0;
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                free[ix, iz] = !Blocked(shell.min.x + radius + ix * cell, shell.min.z + radius + iz * cell);
                if (free[ix, iz]) freeCount++;
            }

            // The gangway anchors mark the usable ends of the aisle. On the last coach
            // the rear anchor is inside the closed observation end wall.
            Vector2Int AnchorCell(Transform anchor)
            {
                Vector3 p = car.InverseTransformPoint(anchor.position);
                return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((p.x - shell.min.x - radius) / cell), 0, nx - 1),
                                      Mathf.Clamp(Mathf.RoundToInt((p.z - shell.min.z - radius) / cell), 0, nz - 1));
            }
            var reached = new bool[nx, nz];
            var queue = new Queue<Vector2Int>();
            void StartAt(Vector2Int c)
            {
                if (!free[c.x, c.y]) return;
                reached[c.x, c.y] = true;
                queue.Enqueue(c);
            }
            Transform rear = car.Find("Gangway_R"), front = car.Find("Gangway_F");
            if (rear != null) StartAt(AnchorCell(rear));
            else for (int ix = 0; ix < nx; ix++) StartAt(new Vector2Int(ix, 0));
            Vector2Int exit = front != null ? AnchorCell(front) : default;
            bool through = false;
            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                if (front != null ? c == exit : c.y == nz - 1) { through = true; break; }
                foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    Vector2Int n = c + d;
                    if (n.x < 0 || n.y < 0 || n.x >= nx || n.y >= nz || !free[n.x, n.y] || reached[n.x, n.y]) continue;
                    reached[n.x, n.y] = true;
                    queue.Enqueue(n);
                }
            }
            if (!through) problems.Add(car.name + " 从车尾走不到车头：碰撞体把通道堵死了（玩家胶囊半径 " + radius.ToString("0.00") + " m）");
            notes.Add(car.name + "：可站立地面 " + (100f * freeCount / (nx * nz)).ToString("0") + "%，" + (through ? "车尾 → 车头走得通" : "走不通"));

            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            {
                if (Normalize(t.name.Trim()) != "spawnplayerpoint") continue;
                Vector3 p = car.InverseTransformPoint(t.position);
                if (Blocked(p.x, p.z)) problems.Add(car.name + " 的 `spawn player point` 卡在碰撞体里 → 玩家一生成就被挤开");
            }
        }

        private static void CheckGangway(List<string> problems, List<string> notes)
        {
            var consist = AssetDatabase.LoadAssetAtPath<TrainConsist>(ConsistPath);
            if (consist == null || !consist.makeGangways || consist.gangwayPrefab == null) return;
            Transform g = consist.gangwayPrefab.transform;
            if (g.GetComponentsInChildren<Collider>(true).Length == 0) problems.Add("过道 prefab 没有碰撞体 → 走过接缝会掉下去");
            if (RendererBounds(g, g, out Bounds b))
                notes.Add("过道：长 " + b.size.z.ToString("0.00") + " m（契约 1 m，沿 +Z），截面 " + b.size.x.ToString("0.00") + " × " + b.size.y.ToString("0.00"));
        }

        private static void CheckPlayer(List<string> problems, List<string> notes)
        {
            var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath);
            if (config == null) { problems.Add("找不到 " + PlayerConfigPath); return; }
            GameObject player = config.playerPrefab;
            if (player == null) { notes.Add("PlayerConfig.playerPrefab 留空 → 运行时用胶囊占位"); return; }
            if (player.GetComponent("PlayerFirstPerson") == null) problems.Add("玩家 prefab 根节点缺 PlayerFirstPerson");
            if (player.GetComponent("PlayerPlatformRider") == null) notes.Add("玩家 prefab 没挂 PlayerPlatformRider → 生成时自动补");
            if (player.GetComponent<CharacterController>() == null) problems.Add("玩家 prefab 根节点缺 CharacterController");
            if (player.transform.Find(config.cameraTargetChildName) == null)
                notes.Add("玩家 prefab 没有 `" + config.cameraTargetChildName + "` 子物件 → 运行时自动建");
        }

        // ---------------------------------------------------------------- helpers

        private static string TrainPrefabPath()
        {
            var consist = AssetDatabase.LoadAssetAtPath<TrainConsist>(ConsistPath);
            if (consist == null || consist.trainPrefab == null)
            {
                Debug.LogError("[列车内装] " + ConsistPath + " 没有指定 trainPrefab。");
                return null;
            }
            return AssetDatabase.GetAssetPath(consist.trainPrefab);
        }

        private static List<Transform> Cars(GameObject root)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .Where(t => CarName.IsMatch(t.name))
                .OrderBy(t => int.Parse(CarName.Match(t.name).Groups[1].Value))
                .ToList();
        }

        private static bool HasSolidCollider(Transform t)
        {
            return t.GetComponentsInChildren<Collider>(false).Any(c => c.enabled && !c.isTrigger);
        }

        private static string Normalize(string name)
        {
            return name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
        }

        /// <summary>Bounds of every active mesh under <paramref name="content"/>, expressed in <paramref name="space"/>.</summary>
        internal static bool RendererBounds(Transform space, Transform content, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (MeshFilter filter in content.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled) continue;
                Encapsulate(ref bounds, ref any, space.worldToLocalMatrix * filter.transform.localToWorldMatrix, filter.sharedMesh.bounds);
            }
            return any;
        }

        private static Bounds BoxInSpace(Transform space, BoxCollider box)
        {
            Bounds bounds = default;
            bool any = false;
            Encapsulate(ref bounds, ref any, space.worldToLocalMatrix * box.transform.localToWorldMatrix, new Bounds(box.center, box.size));
            return bounds;
        }

        internal static Bounds MeshInSpace(Transform space, MeshFilter filter)
        {
            Bounds bounds = default;
            bool any = false;
            if (filter.sharedMesh != null)
                Encapsulate(ref bounds, ref any, space.worldToLocalMatrix * filter.transform.localToWorldMatrix, filter.sharedMesh.bounds);
            return bounds;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool any, Matrix4x4 toSpace, Bounds source)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = source.center + Vector3.Scale(source.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = toSpace.MultiplyPoint3x4(corner);
                if (any) bounds.Encapsulate(p);
                else { bounds = new Bounds(p, Vector3.zero); any = true; }
            }
        }

        /// <summary>Fraction of [from, to] covered by the boxes' z extents.</summary>
        private static float Coverage(IEnumerable<Bounds> boxes, float from, float to)
        {
            float covered = 0f, cursor = from;
            foreach (Bounds b in boxes.OrderBy(b => b.min.z))
            {
                float start = Mathf.Max(cursor, b.min.z), end = Mathf.Min(to, b.max.z);
                if (end > start) { covered += end - start; cursor = end; }
            }
            return to > from ? covered / (to - from) : 0f;
        }

        private static string SizeInCar(Transform car, BoxCollider box)
        {
            Bounds b = BoxInSpace(car, box);
            return b.size.x.ToString("0.00") + " × " + b.size.y.ToString("0.00") + " × " + b.size.z.ToString("0.00") + " m @ "
                   + b.center.x.ToString("0.00") + ", " + b.center.y.ToString("0.00") + ", " + b.center.z.ToString("0.00");
        }
    }
}
