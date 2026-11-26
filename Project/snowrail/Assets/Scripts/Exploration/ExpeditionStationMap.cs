using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Events;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Fixed opening districts use the saved miniature's buildings and terrain.
    // Roadside expeditions use the shared terrain/events with a free-walking layout.
    public sealed class ExpeditionStationMap
    {
        public ExpeditionStationProfile Profile { get; private set; }
        public PcgExplorationContext Context { get; private set; }
        public string WorldId { get; private set; }
        public ExpeditionStationStreets Streets { get; private set; }
        readonly List<SandboxOpeningAnchor> buildings = new List<SandboxOpeningAnchor>();
        readonly Dictionary<string, Vector3> positions = new Dictionary<string, Vector3>();
        SandboxOpeningProfile art;
        float buildingProjectionScale;

        // Clone only for this run: normal station visits keep their authored spawn.
        public void UseOpeningSpawn()
        {
            Profile = UnityEngine.Object.Instantiate(Profile);
            Profile.spawnNodeId = Profile.boardingNodeId;
        }

        public static bool TryCapture(RegionAtlasWorld world, Vector3 landing, int visitSeed,
            out ExpeditionStationMap station)
        {
            station = null;
            world.Initialize();
            var plan = world.Plan;
            var opening = plan.opening;
            if (opening == null || string.IsNullOrEmpty(opening.settlementId)) return false;
            var site = plan.sites.Where(s => s.id == opening.industrialSiteId || s.id == opening.residentialSiteId)
                .OrderBy(s => SandboxDemoRouteBuilder.Flat(s.railPosition, landing)).FirstOrDefault();
            if (site == null || SandboxDemoRouteBuilder.Flat(site.railPosition, landing) > 18) return false;
            bool industrial = site.id == opening.industrialSiteId;
            var profile = Resources.Load<ExpeditionStationProfile>("Expedition/Stations/" + (industrial ? "Industrial" : "Lakeside"));
            if (!profile) throw new InvalidOperationException("缺少固定开局探险配置。");
            var map = new ExpeditionStationMap { Profile = profile, WorldId = plan.worldId, art = world.profile.openingArt };
            map.buildings.AddRange(opening.anchors.Where(a => a.siteId == site.id && a.role != "lake"));
            foreach (var node in profile.nodes)
            {
                Vector3 p;
                if (node.anchorId == "platform") p = site.railPosition + Vector3.forward * 3;
                else
                {
                    var anchor = opening.anchors.Single(a => a.id == node.anchorId);
                    p = anchor.position;
                    if(anchor.role=="rail-repair")p=opening.repairShed.entrance;
                    else if (anchor.role != "lake") p += Quaternion.Euler(0, anchor.yaw, 0) * Vector3.back * (anchor.radius + .6f);
                }
                map.positions.Add(node.id, p);
            }
            // Industrial platform shares the source rail location but must not recenter
            // the already-authored factory projection when a transit point is added.
            var points = map.positions.Where(p => !industrial ||
                profile.nodes.Single(n => n.id == p.Key).anchorId != "platform")
                .Select(p => p.Value).Concat(map.buildings.Select(a => a.position)).ToArray();
            var lo = new Vector3(points.Min(p => p.x) - 5, 0, points.Min(p => p.z) - 5);
            var hi = new Vector3(points.Max(p => p.x) + 5, 0, points.Max(p => p.z) + 5);
            var centre = (lo + hi) * .5f;
            float scale = Mathf.Min(22f / (hi.x - lo.x), 13f / (hi.z - lo.z));
            map.buildingProjectionScale = profile.modelProjectionScale>0?profile.modelProjectionScale:scale;
            scale = Mathf.Max(scale, profile.minimumTerrainProjectionScale);
            // Keep landing identity; recenter only the paper projection, never the train.
            int radius = Mathf.CeilToInt(points.Max(p => SandboxDemoRouteBuilder.Flat(p, landing)) / (1.5f * plan.hexRadius)) + 4;
            if (profile.worldArt != null)
            {
                // Include staggered terrain edges as well as the playable rectangle.
                // Two extra source rings cover rounding around the requested landing.
                var half = profile.worldArt.BoardSize * .5f + Vector2.one * profile.worldArt.cellW;
                float farthest = 0;
                for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
                    farthest = Mathf.Max(farthest, SandboxDemoRouteBuilder.Flat(landing,
                        centre + new Vector3(x * half.x / scale, 0, z * half.y / scale)));
                radius = Mathf.Max(radius, Mathf.CeilToInt(farthest / (1.5f * plan.hexRadius)) + 2);
            }
            if (radius > PcgLocalAreaQuery.MaximumRadiusCells) throw new InvalidOperationException("固定地区范围超过上下文协议支持的 32 圈。");
            if (!RegionAtlasExploration.TryReadArea(world, landing, radius, out var area, out var error))
                throw new InvalidOperationException("固定地区上下文失败：" + error);
            var cell = area.Cells.Single(c => c.CellId == area.CenterCell);
            var paperOrigin = new Vector2(cell.MapLocalCenter.x - centre.x, cell.MapLocalCenter.z - centre.z) * scale;
            map.Context = PcgExplorationContext.Create(area, paperOrigin, Vector2.up, scale, "opening-stations-v1", visitSeed);
            if (!map.Context.MapEntrySuitable) throw new InvalidOperationException("固定地区下车点不可用：" + area.Rejection);
            station = map;
            return true;
        }

        public ExpeditionMapPlan Build(ExpeditionTerrainRules rules, out ExpeditionMapReport report)
        {
            rules.Sanitize();
            var plan = new ExpeditionMapPlan { Seed = Context.DeriveContentSeed("opening-station", false),
                MapWidth = rules.Node.MapWidth, MapLength = rules.Node.MapLength,
                GridW = rules.Bake.GridResX, GridH = rules.Bake.GridResY, Rules = rules };
            if (Profile.worldArt != null)
            {
                var size = Profile.worldArt.BoardSize;
                plan.MapWidth = size.x; plan.MapLength = size.y;
            }
            report = new ExpeditionMapReport { Seed = plan.Seed };
            Streets = Profile.useHexStreets ? new ExpeditionStationStreets(Profile) : null;
            var ids = Profile.nodes.Select(n => n.id).ToArray();
            if (ids.Distinct().Count() != ids.Length || !ids.Contains(Profile.spawnNodeId) || !ids.Contains(Profile.boardingNodeId))
                throw new InvalidOperationException("固定地区节点身份、出生点或登车点无效。");
            if (Profile.requiredVisitsBeforeBoarding.Any(id => !Profile.nodes.Any(n => n.id == id &&
                !string.IsNullOrEmpty(n.entryModuleId) && !n.requiresBoardingVisits)))
                throw new InvalidOperationException("登车前调查须指向有事件入口且不依赖登车解锁的地点。");
            foreach (var node in Profile.nodes)
            {
                var source = Context.MapLocalToPaper(positions[node.id]);
                if (!Context.TrySample(source, out var cell) || cell.HasWater)
                    report.Violations.Add(new ExpeditionRuleViolation("StationLand", node.id + " 未落在已捕获的陆地上"));
                var p = NodePoint(node);
                var links = node.neighbours.Select(id => Array.IndexOf(ids, id)).ToArray();
                if (links.Any(i => i < 0)) throw new InvalidOperationException("固定地区存在未知邻接节点。");
                plan.Nodes.Add(new ExpeditionNodeSpec { Id = node.id, X = p.x, Z = p.y,
                    IsStart = node.id == Profile.spawnNodeId, IsGoal = node.id == Profile.boardingNodeId, Links = links });
            }
            for (int i = 0; i < plan.Nodes.Count; i++) foreach (int j in plan.Nodes[i].Links)
                if (!plan.Nodes[j].Links.Contains(i)) throw new InvalidOperationException("固定地区连线必须可以返回。");
            var visited = new HashSet<int>(); var queue = new Queue<int>(); queue.Enqueue(Array.IndexOf(ids, Profile.spawnNodeId));
            while (queue.Count > 0) { int i = queue.Dequeue(); if (!visited.Add(i)) continue; foreach (int j in plan.Nodes[i].Links) queue.Enqueue(j); }
            if (visited.Count != ids.Length) throw new InvalidOperationException("固定地区存在孤立节点。");
            if (Streets != null)
            {
                foreach (var path in Streets.Paths) for (int i = 1; i < path.Length; i++)
                    for (int s = 0; s <= 8; s++)
                    {
                        var p = Vector2.Lerp(path[i - 1], path[i], s / 8f);
                        if (Mathf.Abs(p.x) + Streets.Radius > plan.MapWidth * .5f ||
                            Mathf.Abs(p.y) + Streets.Radius > plan.MapLength * .5f ||
                            !Context.TrySample(p, out var cell) || cell.HasWater)
                            report.Violations.Add(new ExpeditionRuleViolation("StreetLand", "展开街道超界或进入水面：" + p));
                    }
            }
            ExpeditionContextSurface.Populate(Context, plan);
            ValidateDressing(plan, report);
            if (Profile.worldArt != null && plan.HeightKnown.Any(known => !known))
                report.Violations.Add(new ExpeditionRuleViolation("StationCoverage",
                    "展开地形超出已知沙盘数据，不能用默认雪地填补；请缩小地区或重新捕获。"));
            plan.NodeTheme = ExpeditionContextTerrain.AssignNodeBiomes(Context, plan.Nodes, plan.Seed, rules, out _);
            plan.NodeBiomes = plan.NodeTheme.Select(ExpeditionContextTerrain.ToStructural).ToArray();
            plan.NodePoi = new byte[ids.Length];
            plan.NodeEventNames = Profile.nodes.Select(n => n.label).ToArray();
            plan.NodeEventStoryIds = new string[ids.Length];
            report.Passed = report.HardViolationCount == 0;
            return plan;
        }

        public string Publish(string nodeId, EventSystem events)
        {
            if (RepairOpeningSession.Active) return null;
            var node = Profile.nodes.Single(n => n.id == nodeId);
            // Transit-only points (the platform) deliberately have no authored story.
            if (string.IsNullOrEmpty(node.entryModuleId)) return null;
            var matches = events.Library?.Stories.Where(s => s.EntryModuleId == node.entryModuleId).ToArray();
            if (matches == null || matches.Length != 1)
            {
                Debug.LogWarning("[Opening] " + node.label + "等待唯一剧情入口 " + node.entryModuleId + "；不以随机事件替代。");
                return null;
            }
            // Station tutorials stay available while the player reads. Match the
            // existing expedition entry: focus only when no other chain owns input.
            string instanceId = events.Publish(matches[0].StoryId, WorldId + "/opening/" + nodeId, 0);
            if (!string.IsNullOrEmpty(instanceId) && !events.InChain) events.Focus(instanceId);
            return instanceId;
        }

        public IEnumerable<Bounds> SceneryClearance()
        {
            foreach (var footprint in BuildingClearance())
            {
                var bounds = footprint;
                bounds.Expand(new Vector3(Profile.vegetationMargin * 2, 0, Profile.vegetationMargin * 2));
                yield return bounds;
            }
        }

        public IEnumerable<Bounds> BuildingClearance()
        {
            foreach (var prop in Profile.props) yield return prop.Clearance;
            foreach (var anchor in buildings)
            {
                var p = BuildingPoint(anchor);
                float radius = (anchor.radius + .7f) * buildingProjectionScale * BuildingScale(anchor);
                yield return new Bounds(new Vector3(p.x, 0, p.y), new Vector3(radius * 2, 100, radius * 2));
            }
            foreach (var node in ExteriorNodes())
            {
                var p = NodePoint(node) + node.buildingOffset;
                float radius = node.exteriorRadius + .2f;
                yield return new Bounds(new Vector3(p.x, 0, p.y), new Vector3(radius * 2, 100, radius * 2));
            }
        }

        IEnumerable<ExpeditionStationNode> ExteriorNodes() => Profile.useHexStreets
            ? Profile.nodes.Where(n => n.exteriorPrefab && !buildings.Any(a => a.id == n.anchorId))
            : Enumerable.Empty<ExpeditionStationNode>();

        public bool TryGetAnchorNode(string anchorId, out Vector2 paper)
        {
            var node = Profile.nodes.FirstOrDefault(n => n.anchorId == anchorId);
            paper = node == null ? default : NodePoint(node);
            return node != null;
        }

        public bool TryGetStreetBuilding(string nodeId, out Vector2 point, out float radius)
        {
            var node = Profile.useHexStreets ? Profile.nodes.FirstOrDefault(n => n.id == nodeId) : null;
            var anchor = node == null ? null : buildings.FirstOrDefault(a => a.id == node.anchorId);
            if (anchor == null && node != null && node.exteriorPrefab)
            {
                point = NodePoint(node) + node.buildingOffset;
                radius = node.exteriorRadius;
                return true;
            }
            point = anchor == null ? default : BuildingPoint(anchor);
            radius = anchor == null ? 0 : (anchor.radius + .5f) * buildingProjectionScale * BuildingScale(anchor);
            return anchor != null;
        }

        public void BuildModels(Transform parent, Func<float, float, float> ground, float centreZ)
        {
            var foundations = new AtlasMesh();
            var dressing = new GameObject("[厂院陈设]");
            dressing.transform.SetParent(parent, false);
            foreach (var prop in Profile.props)
            {
                var go = UnityEngine.Object.Instantiate(prop.prefab, dressing.transform);
                go.name = prop.label;
                if (!string.IsNullOrEmpty(prop.lampLocationId))
                    go.AddComponent<StationLamp>().LocationId = prop.lampLocationId;
                go.transform.localPosition = new Vector3(prop.position.x,
                    ground(prop.position.x, prop.position.y), prop.position.y + centreZ);
                go.transform.localRotation = Quaternion.Euler(0, prop.yaw, 0);
                go.transform.localScale *= prop.scale;
                if (prop.foundation)
                {
                    var size = prop.footprint * prop.scale;
                    var p = go.transform.localPosition;
                    p.y = ExpeditionStationFoundation.Height(prop.position, size, prop.yaw, ground, out _);
                    go.transform.localPosition = p;
                    ExpeditionStationFoundation.Add(foundations, prop.position, size, prop.yaw, ground, centreZ);
                }
            }
            foreach (var node in ExteriorNodes())
            {
                if (node.exteriorRadius <= 0) throw new InvalidOperationException("室外地点模型缺少占地半径：" + node.id);
                var p = NodePoint(node) + node.buildingOffset;
                var exterior = UnityEngine.Object.Instantiate(node.exteriorPrefab, parent);
                exterior.name = node.anchorId + " · 同源展开";
                exterior.transform.localPosition = new Vector3(p.x, ground(p.x, p.y), p.y + centreZ);
                exterior.transform.localRotation = Quaternion.Euler(0, node.buildingYaw, 0);
                exterior.transform.localScale *= node.buildingScale;
                // Keep the outdoor label at the boarding disc; the shelter is roadside scenery.
            }
            foreach (var anchor in buildings)
            {
                var p = BuildingPoint(anchor);
                var go = UnityEngine.Object.Instantiate(art.Resolve(anchor.role), parent);
                go.name = anchor.id + " · 同源展开";
                go.transform.localPosition = new Vector3(p.x, ground(p.x, p.y), p.y + centreZ);
                var layout = Profile.useHexStreets ? Profile.nodes.FirstOrDefault(n => n.anchorId == anchor.id) : null;
                go.transform.localRotation = Quaternion.Euler(0, layout != null ? layout.buildingYaw : anchor.yaw, 0);
                go.transform.localScale *= buildingProjectionScale * BuildingScale(anchor);
                if (layout != null && layout.foundationSize.x > 0 && layout.foundationSize.y > 0)
                {
                    var position = go.transform.localPosition;
                    position.y = ExpeditionStationFoundation.Height(p, layout.foundationSize, layout.buildingYaw, ground, out _);
                    go.transform.localPosition = position;
                    ExpeditionStationFoundation.Add(foundations, p, layout.foundationSize, layout.buildingYaw, ground, centreZ);
                    ExpeditionStationFoundation.Entrance(foundations, this, layout, p, ground, centreZ);
                }
                var node = Profile.nodes.FirstOrDefault(n => n.anchorId == anchor.id);
                var label = node == null ? null : parent.Find("NodeMarkers/PoiLabel_" + node.id);
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (label != null && renderers.Length > 0)
                {
                    // Put the name on its own building, not on the next house's roof
                    // when the ground-level entrance is occluded by the camera angle.
                    var bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    label.position = new Vector3(bounds.center.x, bounds.max.y + .03f, bounds.center.z);
                }
            }
            foundations.Build("厂院地基与门前台阶", parent, Profile.foundationMaterial);
        }

        void ValidateDressing(ExpeditionMapPlan plan, ExpeditionMapReport report)
        {
            bool Land(Vector2 p) => Mathf.Abs(p.x) < plan.MapWidth * .5f &&
                Mathf.Abs(p.y) < plan.MapLength * .5f && Context.TrySample(p, out var c) && c.SurfaceKnown && !c.HasWater;
            if ((Profile.props.Any(p => p.foundation) || Profile.nodes.Any(n => n.foundationSize.sqrMagnitude > 0)) && !Profile.foundationMaterial)
                throw new InvalidOperationException("启用厂院地基需要指定材质。");
            foreach (var node in Profile.nodes)
            {
                var size = node.foundationSize;
                if (size == Vector2.zero) continue;
                var anchor = buildings.FirstOrDefault(a => a.id == node.anchorId);
                if (!Profile.useHexStreets || anchor == null ||
                    !Finite(size.x) || !Finite(size.y) || !Finite(node.buildingYaw) || size.x <= 0 || size.y <= 0)
                {
                    report.Violations.Add(new ExpeditionRuleViolation("FoundationShape", "地基需要同源建筑及正数宽深：" + node.id));
                    continue;
                }
                var centre = BuildingPoint(anchor);
                float radius = (anchor.radius + .7f) * buildingProjectionScale * BuildingScale(anchor);
                float angle = node.buildingYaw * Mathf.Deg2Rad;
                var extent = new Vector2(Mathf.Abs(Mathf.Cos(angle)) * size.x + Mathf.Abs(Mathf.Sin(angle)) * size.y,
                    Mathf.Abs(Mathf.Sin(angle)) * size.x + Mathf.Abs(Mathf.Cos(angle)) * size.y) * .5f;
                // Keep foundation geometry inside the same footprint used by vegetation and walking.
                if (extent.x > radius || extent.y > radius)
                {
                    report.Violations.Add(new ExpeditionRuleViolation("FoundationClearance", "地基超出建筑统一占地：" + node.id));
                    continue;
                }
                if (ExpeditionStationFoundation.Footprint(centre, size, node.buildingYaw).Any(p => !Land(p)))
                    report.Violations.Add(new ExpeditionRuleViolation("FoundationLand", "地基采样超出已知陆地：" + node.id));
            }
            foreach (var cell in Profile.courtyardCells)
            {
                var p = Profile.StreetPoint(cell);
                if (BuildingClearance().Any(b => b.Contains(new Vector3(p.x, 0, p.y))))
                    report.Violations.Add(new ExpeditionRuleViolation("YardBuilding", "厂院铺装进入建筑或设施占地：" + cell));
                for (int i = 0; i < 6; i++)
                {
                    float a = (30 + i * 60) * Mathf.Deg2Rad;
                    if (!Land(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Profile.streetRadius))
                        report.Violations.Add(new ExpeditionRuleViolation("YardLand", "厂院铺装超出已知陆地：" + cell));
                }
            }
            foreach (var prop in Profile.props)
            {
                if (!prop.prefab || !Finite(prop.scale) || !Finite(prop.footprint.x) || !Finite(prop.footprint.y) ||
                    !Finite(prop.position.x) || !Finite(prop.position.y) || !Finite(prop.yaw) ||
                    prop.scale <= 0 || prop.footprint.x <= 0 || prop.footprint.y <= 0)
                    throw new InvalidOperationException("厂院陈设缺少模型或占地：" + prop.label);
                var b = prop.Clearance;
                foreach (float x in new[] { b.min.x, b.max.x }) foreach (float z in new[] { b.min.z, b.max.z })
                    if (!Land(new Vector2(x, z)))
                        report.Violations.Add(new ExpeditionRuleViolation("PropLand", "厂院陈设超出已知陆地：" + prop.label));
                if (prop.foundation && b.size.x < plan.MapWidth && b.size.z < plan.MapLength &&
                    ExpeditionStationFoundation.Footprint(prop.position, prop.footprint * prop.scale, prop.yaw).Any(p => !Land(p)))
                    report.Violations.Add(new ExpeditionRuleViolation("FoundationLand", "陈设地基采样超出已知陆地：" + prop.label));
                if (Streets != null && Streets.Cells.Any(p =>
                    Vector3.Distance(b.ClosestPoint(new Vector3(p.x, 0, p.y)), new Vector3(p.x, 0, p.y)) < Profile.streetRadius * .95f))
                    report.Violations.Add(new ExpeditionRuleViolation("PropRoad", "厂院陈设侵入铺装通道：" + prop.label));
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        Vector2 NodePoint(ExpeditionStationNode node) => Profile.useHexStreets
            ? Profile.StreetPoint(node.streetCell) : Context.MapLocalToPaper(positions[node.id]);

        Vector2 BuildingPoint(SandboxOpeningAnchor anchor)
        {
            var node = Profile.useHexStreets ? Profile.nodes.FirstOrDefault(n => n.anchorId == anchor.id) : null;
            return node == null ? Context.MapLocalToPaper(anchor.position) : NodePoint(node) + node.buildingOffset;
        }

        float BuildingScale(SandboxOpeningAnchor anchor)
        {
            var node = Profile.useHexStreets ? Profile.nodes.FirstOrDefault(n => n.anchorId == anchor.id) : null;
            return node == null ? 1 : Mathf.Max(.1f, node.buildingScale);
        }
    }
}
