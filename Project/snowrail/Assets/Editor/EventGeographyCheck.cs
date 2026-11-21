using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>探险节点地理筛选、旧剧情兼容和混元地标绑定自检。</summary>
    public static class EventGeographyCheck
    {
        [MenuItem("Snowrail/事件/自检：探险地理约束与地标")]
        public static void Run()
        {
            var spring = new EventGeographyConstraint
            {
                MapType = "Expedition",
                AllowedBiomes = new[] { "Geothermal" },
                AllowedLandmarkKinds = new[] { "HotSpringCamp" },
                RequiresContext = true,
            };
            bool springMatch = spring.Matches("Expedition", "Geothermal", "HotSpringCamp", "None",
                new List<string>(), true, out _);
            bool mapTypeScoped = spring.AllowsMapType("Expedition") && !spring.AllowsMapType("Sandbox");
            bool rejectsWrongMap = !spring.Matches("Sandbox", "Geothermal", "HotSpringCamp", "None",
                new List<string>(), true, out _);
            bool rejectsWrongLandmark = !spring.Matches("Expedition", "Geothermal", "Camp", "None",
                new List<string>(), true, out _);
            bool rejectsUnknown = !spring.Matches("Expedition", "Unknown", "HotSpringCamp", "None",
                new List<string>(), true, out _);
            bool rejectsWater = !spring.Matches("Expedition", "Water", "HotSpringCamp", "None",
                new List<string>(), true, out _);
            bool rejectsMissingContext = !spring.Matches("Expedition", "Geothermal", "HotSpringCamp", "None",
                new List<string>(), false, out _);

            var stones = new EventGeographyConstraint
            {
                MapType = "Expedition",
                AllowedBiomes = new[] { "GravelSlope", "WindRidge", "Glacier", "Tundra" },
                RequiredPropKinds = new[] { "Rock", "RockB" },
                RequiredPropRadius = 3.5f,
            };
            bool stonesMatch = stones.Matches("Expedition", "GravelSlope", "Camp", "None",
                new List<string> { "RockB" }, false, out _);
            bool rejectsMissingRock = !stones.Matches("Expedition", "GravelSlope", "Camp", "None",
                new List<string>(), false, out _);

            bool oldJsonCompatible = LoadsLegacyStoryWithoutGeography();
            List<EventStory> stories = LoadConstrainedStories(out bool constrainedStoriesValid);
            bool plannerAssignmentsValid = constrainedStoriesValid && PlannerUsesEventSystemCallbacks(stories);
            bool candidateAdvanceValid = constrainedStoriesValid && PlannerAdvancesEventCandidates(stories);
            bool duplicateFallbackValid = constrainedStoriesValid && PlannerAllowsCandidateReuse(stories);
            bool mountainRouteRejected = ValidatorRejectsMountainRoute();
            bool treeRouteRejected = ValidatorRejectsTreeRoute();
            bool artBound = HasHotSpringPrefabBound();
            bool railcarArtBound = HasAbandonedRailcarPrefabBound();
            bool eventSpecificArtBound = HasEventSpecificLandmarksBound(stories);
            bool passed = springMatch && mapTypeScoped && rejectsWrongMap && rejectsWrongLandmark && rejectsUnknown &&
                          rejectsWater && rejectsMissingContext && stonesMatch && rejectsMissingRock &&
                          oldJsonCompatible && constrainedStoriesValid && plannerAssignmentsValid &&
                          candidateAdvanceValid && duplicateFallbackValid && mountainRouteRejected &&
                          treeRouteRejected && artBound && railcarArtBound && eventSpecificArtBound;

            Debug.Log("[探险事件地理自检] " + (passed ? "PASS" : "FAIL") +
                      $"；温泉匹配={springMatch}，地图范围={mapTypeScoped}，地图/地标/未知/水面/上下文拒绝={rejectsWrongMap && rejectsWrongLandmark && rejectsUnknown && rejectsWater && rejectsMissingContext}，" +
                      $"石堆附近道具={stonesMatch && rejectsMissingRock}，旧 JSON={oldJsonCompatible}，剧情配置={constrainedStoriesValid}，" +
                      $"规划器逐节点事件分配={plannerAssignmentsValid}，候选推进={candidateAdvanceValid}，" +
                      $"候选耗尽复用={duplicateFallbackValid}，山体/树木路径阻挡拒绝={mountainRouteRejected && treeRouteRejected}，" +
                      $"温泉/车厢 prefab={artBound && railcarArtBound}，事件专属地标={eventSpecificArtBound}");
            if (!passed) Debug.LogError("[探险事件地理自检] 失败。先运行“重建事件地标 3D 素材表”，再检查事件规则。");
        }

        private static bool LoadsLegacyStoryWithoutGeography()
        {
            string path = Path.Combine(Application.dataPath, "Resources/EventData/Common/EVS-camp.json");
            JObject root = JObject.Parse(File.ReadAllText(path));
            root.Remove("geography");
            return EventStoryLoader.TryLoad(root.ToString(), "legacy-EVS-camp", out EventStory story, out _) &&
                   story != null && story.Geography == null;
        }

        private static List<EventStory> LoadConstrainedStories(out bool valid)
        {
            valid = false;
            var stories = new List<EventStory>();
            var storyIds = new HashSet<string>();
            string directory = Path.Combine(Application.dataPath, "Resources/EventData/Common");
            string[] paths = Directory.GetFiles(directory, "*.json");
            Array.Sort(paths, StringComparer.Ordinal);
            if (paths.Length == 0) return stories;
            int checkedStories = 0;
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                string name = Path.GetFileNameWithoutExtension(path);
                if (!EventStoryLoader.TryLoad(File.ReadAllText(path), name, out EventStory story, out _) ||
                    story.Geography == null || !story.Geography.AllowsMapType("Expedition") ||
                    string.IsNullOrEmpty(story.StoryId) || !storyIds.Add(story.StoryId) ||
                    story.Geography.AllowedBiomes == null || story.Geography.AllowedBiomes.Length == 0 ||
                    story.Geography.AllowedLandmarkKinds == null || story.Geography.AllowedLandmarkKinds.Length == 0 ||
                    !EventStoryValidator.Validate(story, null).IsValid)
                    return stories;
                bool hasUsableLandmark = false;
                for (int kind = 0; kind < story.Geography.AllowedLandmarkKinds.Length; kind++)
                    hasUsableLandmark |= ExpeditionPoiKinds.TryKindOf(story.Geography.AllowedLandmarkKinds[kind], out _);
                if (!hasUsableLandmark) return stories;
                stories.Add(story);
                checkedStories++;
            }
            valid = checkedStories == paths.Length;
            return stories;
        }

        private static bool PlannerUsesEventSystemCallbacks(List<EventStory> stories)
        {
            EventSystem eventSystem = EventSystem.Instance;
            if (eventSystem == null || eventSystem.Library == null || eventSystem.Library.Count == 0)
                return PlannerAssignsFixtureStories(stories);
            if (GameManager.Instance == null || GameManager.Instance.State == null ||
                GameManager.Instance.State.World == null)
                return PlannerAssignsFixtureStories(stories);

            ExpeditionTerrainRules rules = ExpeditionTerrainRules.Default();
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261120, rules,
                eventSystem.AssignExpeditionNodeEvents,
                eventSystem.ValidateExpeditionNodeEvents,
                eventSystem.AdvanceExpeditionNodeEventAssignment,
                out ExpeditionMapReport report);

            if (plan == null || report == null || !report.Passed || !plan.EventAssignmentValid ||
                plan.NodeEventStoryIds == null || plan.NodeEventNames == null || plan.NodePoi == null ||
                plan.NodeEventCandidateStoryIds == null ||
                plan.NodeEventStoryIds.Length != plan.Nodes.Count || plan.NodeEventNames.Length != plan.Nodes.Count ||
                plan.NodePoi.Length != plan.Nodes.Count || plan.NodeEventCandidateStoryIds.Length != plan.Nodes.Count ||
                plan.Landmarks == null ||
                plan.Landmarks.Count != plan.Nodes.Count)
                return false;

            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                EventStory story = eventSystem.Library.FindStory(plan.NodeEventStoryIds[i]);
                if (story == null || string.IsNullOrEmpty(plan.NodeEventNames[i]) ||
                    plan.NodeEventNames[i] != story.DisplayNameOrId ||
                    !AssignedLandmarkIsAllowedByStory(story, plan.NodePoi[i]) ||
                    plan.NodeEventCandidateStoryIds[i] == null ||
                    !plan.NodeEventCandidateStoryIds[i].Contains(story.StoryId) ||
                    plan.Landmarks[i].NodeId != plan.Nodes[i].Id)
                    return false;
            }
            return ExpeditionNodeField.Validate(plan.Nodes, out _) &&
                   plan.Landmarks != null && plan.Landmarks.Count == plan.Nodes.Count &&
                   plan.NodeEventStoryIds.All(id => !string.IsNullOrEmpty(id));
        }

        private static bool PlannerAssignsFixtureStories(List<EventStory> stories)
        {
            List<EventStory> candidates = FixtureStories(stories);
            ExpeditionTerrainRules rules = ExpeditionTerrainRules.Default();
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261120, rules,
                current => AssignStories(current, candidates, 0),
                current => MatchesAssignedStories(current, candidates), out ExpeditionMapReport report);
            return HasCompleteFixtureAssignment(plan, report, candidates);
        }

        private static bool AssignedLandmarkIsAllowedByStory(EventStory story, int assignedPoi)
        {
            if (story == null || story.Geography == null || story.Geography.AllowedLandmarkKinds == null)
                return false;
            for (int i = 0; i < story.Geography.AllowedLandmarkKinds.Length; i++)
            {
                if (ExpeditionPoiKinds.TryKindOf(story.Geography.AllowedLandmarkKinds[i], out int allowed) &&
                    allowed == assignedPoi)
                    return true;
            }
            return false;
        }

        private static bool PlannerAdvancesEventCandidates(List<EventStory> stories)
        {
            EventSystem eventSystem = EventSystem.Instance;
            if (eventSystem == null || eventSystem.Library == null || eventSystem.Library.Count == 0 ||
                GameManager.Instance == null || GameManager.Instance.State == null ||
                GameManager.Instance.State.World == null)
                return PlannerAdvancesFixtureStories(stories);

            var initialAssignments = new Dictionary<int, string[]>();
            int advances = 0;
            ExpeditionTerrainRules rules = ExpeditionTerrainRules.Default();
            rules.Generation.MaxAttempts = 1;

            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261122, rules,
                current =>
                {
                    if (!eventSystem.AssignExpeditionNodeEvents(current)) return false;
                    initialAssignments[current.Seed] = (string[])current.NodeEventStoryIds.Clone();
                    return true;
                },
                current => current.NodeEventAssignmentVariant > 0 &&
                           eventSystem.ValidateExpeditionNodeEvents(current),
                current =>
                {
                    advances++;
                    return eventSystem.AdvanceExpeditionNodeEventAssignment(current);
                },
                out ExpeditionMapReport report);

            if (plan == null || report == null || !report.Passed || advances == 0 ||
                plan.NodeEventAssignmentVariant == 0 || !eventSystem.ValidateExpeditionNodeEvents(plan) ||
                !initialAssignments.TryGetValue(plan.Seed, out string[] initialIds) ||
                initialIds == null || plan.NodeEventStoryIds == null ||
                initialIds.Length != plan.NodeEventStoryIds.Length)
                return false;

            for (int i = 0; i < initialIds.Length; i++)
                if (!string.Equals(initialIds[i], plan.NodeEventStoryIds[i], StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static bool PlannerAdvancesFixtureStories(List<EventStory> stories)
        {
            List<EventStory> candidates = FixtureStories(stories);
            var initialAssignments = new Dictionary<int, string[]>();
            int advances = 0;
            ExpeditionTerrainRules rules = ExpeditionTerrainRules.Default();
            rules.Generation.MaxAttempts = 1;
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261122, rules,
                current =>
                {
                    if (!AssignStories(current, candidates, 0)) return false;
                    initialAssignments[current.Seed] = (string[])current.NodeEventStoryIds.Clone();
                    return true;
                },
                current => current.NodeEventAssignmentVariant > 0 && MatchesAssignedStories(current, candidates),
                current =>
                {
                    advances++;
                    if (current.NodeEventAssignmentVariant >= 1) return false;
                    return AssignStories(current, candidates, current.NodeEventAssignmentVariant + 1);
                },
                out ExpeditionMapReport report);

            if (!HasCompleteFixtureAssignment(plan, report, candidates) || advances == 0 ||
                plan.NodeEventAssignmentVariant == 0 ||
                !initialAssignments.TryGetValue(plan.Seed, out string[] initialIds) ||
                initialIds == null || plan.NodeEventStoryIds == null ||
                initialIds.Length != plan.NodeEventStoryIds.Length)
                return false;

            for (int i = 0; i < initialIds.Length; i++)
                if (!string.Equals(initialIds[i], plan.NodeEventStoryIds[i], StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static List<EventStory> FixtureStories(List<EventStory> stories)
        {
            return stories.Where(story =>
                (story.Geography.RequiredPropKinds == null || story.Geography.RequiredPropKinds.Length == 0) &&
                string.IsNullOrEmpty(story.Geography.RequiredFeature)).ToList();
        }

        private static bool HasCompleteFixtureAssignment(ExpeditionMapPlan plan, ExpeditionMapReport report,
                                                         List<EventStory> stories)
        {
            if (plan == null || report == null || !report.Passed || !plan.EventAssignmentValid ||
                plan.NodeEventStoryIds == null || plan.NodeEventNames == null || plan.NodePoi == null ||
                plan.NodeEventCandidateStoryIds == null || plan.NodeEventStoryIds.Length != plan.Nodes.Count ||
                plan.NodeEventNames.Length != plan.Nodes.Count || plan.NodePoi.Length != plan.Nodes.Count ||
                plan.NodeEventCandidateStoryIds.Length != plan.Nodes.Count || plan.Landmarks == null ||
                plan.Landmarks.Count != plan.Nodes.Count || !MatchesAssignedStories(plan, stories))
                return false;

            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                EventStory story = stories.Find(candidate => candidate.StoryId == plan.NodeEventStoryIds[i]);
                if (story == null || plan.NodeEventNames[i] != story.DisplayNameOrId ||
                    !AssignedLandmarkIsAllowedByStory(story, plan.NodePoi[i]) ||
                    plan.NodeEventCandidateStoryIds[i] == null ||
                    !plan.NodeEventCandidateStoryIds[i].Contains(story.StoryId) ||
                    plan.Landmarks[i].NodeId != plan.Nodes[i].Id)
                    return false;
            }
            return ExpeditionNodeField.Validate(plan.Nodes, out _);
        }

        private static bool PlannerAllowsCandidateReuse(List<EventStory> stories)
        {
            EventStory camp = stories.Find(story => story.StoryId == "EVS-camp");
            if (camp == null) return false;
            var onlyCandidate = new List<EventStory> { camp };
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261120, ExpeditionTerrainRules.Default(),
                current => AssignStories(current, onlyCandidate, 0),
                current => MatchesAssignedStories(current, onlyCandidate), out ExpeditionMapReport report);
            if (plan == null || report == null || !report.Passed || plan.NodeEventStoryIds == null ||
                plan.NodeEventStoryIds.Length != plan.Nodes.Count || plan.Nodes.Count < 2)
                return false;
            for (int i = 0; i < plan.NodeEventStoryIds.Length; i++)
                if (plan.NodeEventStoryIds[i] != camp.StoryId || plan.NodeEventNames[i] != camp.DisplayNameOrId)
                    return false;
            return true;
        }

        private static bool AssignStories(ExpeditionMapPlan plan, List<EventStory> stories, int variant)
        {
            if (plan == null || plan.Nodes == null || stories == null || stories.Count == 0) return false;
            int count = plan.Nodes.Count;
            var candidatesByNode = new List<EventStory>[count];
            for (int nodeIndex = 0; nodeIndex < count; nodeIndex++)
            {
                ExpeditionBiome biome = plan.NodeTheme != null && nodeIndex < plan.NodeTheme.Length
                    ? plan.NodeTheme[nodeIndex]
                    : plan.NodeBiomes != null && nodeIndex < plan.NodeBiomes.Length
                        ? plan.NodeBiomes[nodeIndex] : ExpeditionBiome.Unknown;
                var candidates = candidatesByNode[nodeIndex] = new List<EventStory>();
                for (int storyIndex = 0; storyIndex < stories.Count; storyIndex++)
                {
                    EventStory story = stories[storyIndex];
                    if (!story.Geography.AllowsMapType("Expedition") ||
                        (story.Geography.RequiresContext && !plan.ContextDriven) ||
                        !story.Geography.AllowedBiomes.Contains(biome.ToString(), StringComparer.OrdinalIgnoreCase))
                        continue;
                    if (story.Geography.AllowedLandmarkKinds.Any(kind =>
                            ExpeditionPoiKinds.TryKindOf(kind, out _)))
                        candidates.Add(story);
                }
                if (candidates.Count == 0) return false;
            }

            var nodeOrder = Enumerable.Range(0, count)
                .OrderBy(index => candidatesByNode[index].Count)
                .ThenBy(index => index)
                .ToArray();
            var selectedByNode = new EventStory[count];
            var used = new HashSet<string>();
            for (int order = 0; order < nodeOrder.Length; order++)
            {
                int nodeIndex = nodeOrder[order];
                List<EventStory> candidates = candidatesByNode[nodeIndex];
                candidates.Sort((left, right) => string.CompareOrdinal(left.StoryId, right.StoryId));
                int start = variant % candidates.Count;
                EventStory selected = null;
                for (int offset = 0; offset < candidates.Count; offset++)
                {
                    EventStory candidate = candidates[(start + offset) % candidates.Count];
                    if (!used.Contains(candidate.StoryId)) { selected = candidate; break; }
                }
                if (selected == null) selected = candidates[start];
                selectedByNode[nodeIndex] = selected;
                used.Add(selected.StoryId);
            }

            plan.NodeEventStoryIds = new string[count];
            plan.NodeEventNames = new string[count];
            plan.NodeEventCandidateStoryIds = new string[count][];
            plan.NodePoi = new byte[count];
            for (int i = 0; i < count; i++)
            {
                EventStory selected = selectedByNode[i];
                if (!selected.Geography.AllowedLandmarkKinds.Any(kind =>
                        ExpeditionPoiKinds.TryKindOf(kind, out _))) return false;
                string poiName = selected.Geography.AllowedLandmarkKinds.First(kind =>
                    ExpeditionPoiKinds.TryKindOf(kind, out _));
                if (!ExpeditionPoiKinds.TryKindOf(poiName, out int poi)) return false;
                plan.NodeEventStoryIds[i] = selected.StoryId;
                plan.NodeEventNames[i] = selected.DisplayNameOrId;
                plan.NodePoi[i] = (byte)poi;
                plan.NodeEventCandidateStoryIds[i] = candidatesByNode[i].Select(story => story.StoryId).ToArray();
            }
            plan.NodeEventAssignmentVariant = variant;
            plan.EventAssignmentValid = true;
            return true;
        }

        private static bool MatchesAssignedStories(ExpeditionMapPlan plan, List<EventStory> stories)
        {
            if (plan == null || plan.Nodes == null || plan.NodeEventStoryIds == null ||
                plan.NodePoi == null || plan.NodeEventStoryIds.Length != plan.Nodes.Count ||
                plan.NodePoi.Length != plan.Nodes.Count) return false;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                EventStory story = stories.Find(candidate => candidate.StoryId == plan.NodeEventStoryIds[i]);
                if (story == null) return false;
                ExpeditionNodeSpec node = plan.Nodes[i];
                var nearbyProps = new List<string>();
                if (plan.Props != null)
                {
                    float radiusSquared = story.Geography.RequiredPropRadius * story.Geography.RequiredPropRadius;
                    for (int propIndex = 0; propIndex < plan.Props.Count; propIndex++)
                    {
                        ExpeditionPropSpec prop = plan.Props[propIndex];
                        float dx = prop.X - node.X, dz = prop.Z - node.Z;
                        if (dx * dx + dz * dz <= radiusSquared) nearbyProps.Add(prop.Kind.ToString());
                    }
                }
                ExpeditionBiome biome = plan.NodeBiomes != null && i < plan.NodeBiomes.Length
                    ? plan.NodeBiomes[i] : ExpeditionBiome.Unknown;
                ExpeditionFeatureKind feature = plan.FeatureAt(node.X, node.Z);
                if (!story.Geography.Matches("Expedition", biome.ToString(), ExpeditionPoiKinds.NameOf(plan.NodePoi[i]),
                        feature.ToString(), nearbyProps, plan.ContextDriven, out _)) return false;
            }
            return true;
        }

        private static bool ValidatorRejectsMountainRoute()
        {
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261121,
                ExpeditionTerrainRules.Default(), out ExpeditionMapReport report);
            if (plan == null || report == null || !report.Passed || plan.Feature == null ||
                plan.Feature.Length != plan.Grid.Length || !ExpeditionNodeField.Validate(plan.Nodes, out _))
                return false;

            int edgeStart = -1;
            int edgeEnd = -1;
            for (int i = 0; i < plan.Nodes.Count && edgeStart < 0; i++)
            {
                int[] links = plan.Nodes[i].Links;
                if (links == null) continue;
                for (int j = 0; j < links.Length; j++)
                {
                    if (links[j] <= i || links[j] >= plan.Nodes.Count) continue;
                    edgeStart = i;
                    edgeEnd = links[j];
                    break;
                }
            }
            if (edgeStart < 0) return false;

            ExpeditionNodeSpec from = plan.Nodes[edgeStart];
            ExpeditionNodeSpec to = plan.Nodes[edgeEnd];
            float x = (from.X + to.X) * 0.5f;
            float z = (from.Z + to.Z) * 0.5f;
            int gx = Mathf.Clamp((int)((x / plan.MapWidth + 0.5f) * plan.GridW), 0, plan.GridW - 1);
            int gy = Mathf.Clamp((int)((z / plan.MapLength + 0.5f) * plan.GridH), 0, plan.GridH - 1);
            plan.Feature[gy * plan.GridW + gx] = (byte)ExpeditionFeatureKind.Mountain;

            return ExpeditionTerrainValidator.Validate(plan).Any(violation =>
                violation.RuleId == ExpeditionRuleId.Links &&
                violation.Message.Contains("路径走廊穿过山/湖地形"));
        }

        private static bool ValidatorRejectsTreeRoute()
        {
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(20261123,
                ExpeditionTerrainRules.Default(), out ExpeditionMapReport report);
            if (plan == null || report == null || !report.Passed || plan.Props == null ||
                !ExpeditionNodeField.Validate(plan.Nodes, out _))
                return false;

            if (!TryFindFirstLinkMidpoint(plan, out float x, out float z)) return false;
            plan.Props.Add(new ExpeditionPropSpec
            {
                Kind = ExpeditionPropKind.PineD,
                X = x,
                Z = z,
                Height = plan.Rules.Prop.TreeHeightMax,
            });

            return ExpeditionTerrainValidator.Validate(plan).Any(violation =>
                violation.RuleId == ExpeditionRuleId.Links &&
                violation.Message.Contains("路径被 PineD 阻挡"));
        }

        private static bool TryFindFirstLinkMidpoint(ExpeditionMapPlan plan, out float x, out float z)
        {
            x = 0f;
            z = 0f;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                int[] links = plan.Nodes[i].Links;
                if (links == null) continue;
                for (int j = 0; j < links.Length; j++)
                {
                    if (links[j] <= i || links[j] >= plan.Nodes.Count) continue;
                    ExpeditionNodeSpec from = plan.Nodes[i];
                    ExpeditionNodeSpec to = plan.Nodes[links[j]];
                    x = (from.X + to.X) * 0.5f;
                    z = (from.Z + to.Z) * 0.5f;
                    return true;
                }
            }
            return false;
        }

        private static bool HasHotSpringPrefabBound()
        {
            ExpeditionPoiArt art = AssetDatabase.LoadAssetAtPath<ExpeditionPoiArt>(
                "Assets/Resources/Expedition/EventLandmarks.asset");
            return art != null && art.prefabs != null && art.prefabs.Length >= ExpeditionArtMetrics.PoiCount &&
                   art.prefabs[ExpeditionPoiKinds.HotSpringCamp] != null &&
                   Mathf.Abs(art.ScaleFor(ExpeditionPoiKinds.HotSpringCamp) - 1.2f) < 0.001f;
        }

        private static bool HasAbandonedRailcarPrefabBound()
        {
            ExpeditionPoiArt art = AssetDatabase.LoadAssetAtPath<ExpeditionPoiArt>(
                "Assets/Resources/Expedition/EventLandmarks.asset");
            return art != null && art.prefabs != null && art.prefabs.Length > ExpeditionPoiKinds.AbandonedRailcar &&
                   art.prefabs[ExpeditionPoiKinds.AbandonedRailcar] != null;
        }

        private static bool HasEventSpecificLandmarksBound(List<EventStory> stories)
        {
            ExpeditionPoiArt art = AssetDatabase.LoadAssetAtPath<ExpeditionPoiArt>(
                "Assets/Resources/Expedition/EventLandmarks.asset");
            if (art == null || art.prefabs == null || art.prefabs.Length != ExpeditionArtMetrics.PoiCount ||
                !StoryAllowsLandmark(stories, "EVS-avalanche", ExpeditionPoiKinds.AvalancheDeposit) ||
                !StoryAllowsLandmark(stories, "EVS-icecave", ExpeditionPoiKinds.IceCave) ||
                !StoryAllowsLandmark(stories, "EVS-tunnelcave", ExpeditionPoiKinds.IceCave) ||
                !StoryAllowsLandmark(stories, "EVS-bunkerdoor", ExpeditionPoiKinds.BunkerEntrance) ||
                !StoryAllowsLandmark(stories, "EVS-shelter", ExpeditionPoiKinds.BunkerEntrance))
                return false;

            return HasTexturedLandmarkPrefab("AvalancheDeposit") &&
                   HasTexturedLandmarkPrefab("IceCave") &&
                   HasTexturedLandmarkPrefab("BunkerEntrance") &&
                   art.prefabs[ExpeditionPoiKinds.AvalancheDeposit] != null &&
                   art.prefabs[ExpeditionPoiKinds.IceCave] != null &&
                   art.prefabs[ExpeditionPoiKinds.BunkerEntrance] != null;
        }

        private static bool HasTexturedLandmarkPrefab(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/EventLandmarks/Prefabs/" + name + ".prefab");
            if (prefab == null) return false;
            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                if (materials == null || materials.Length == 0) return false;
                for (int j = 0; j < materials.Length; j++)
                {
                    Material material = materials[j];
                    if (material == null) return false;
                    bool hasBaseMap = material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null;
                    bool hasMainTexture = material.HasProperty("_MainTex") && material.GetTexture("_MainTex") != null;
                    if (!hasBaseMap && !hasMainTexture && material.mainTexture == null) return false;
                }
            }
            return true;
        }

        private static bool StoryAllowsLandmark(List<EventStory> stories, string storyId, int landmarkKind)
        {
            EventStory story = stories.Find(candidate => candidate.StoryId == storyId);
            return story != null && AssignedLandmarkIsAllowedByStory(story, landmarkKind);
        }
    }
}
