using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Connects explicit local door anchors to the already baked public lanes.</summary>
    public static class SettlementEntranceBaker
    {
        public static void Build(SettlementComposition recipe, MapData map,
            SettlementCompositionBaker.Result result, IReadOnlyDictionary<string, Transform> modules, Transform lanes, IMapSurface groundSurface = null)
        {
            if (recipe.entrances == null || recipe.entrances.Length == 0) return;
            var surfaces = lanes.GetComponentsInChildren<MeshRenderer>().Where(r => r.name != "Stair support").ToArray();
            if (surfaces.Length == 0) throw new InvalidOperationException("入户路径需要至少一条公共小路。");
            var group = new GameObject("Household entrances").transform;
            group.SetParent(result.root.transform, false);
            foreach (var entry in recipe.entrances)
            {
                if (!modules.TryGetValue(entry.moduleName, out var house))
                    throw new InvalidOperationException("入户配置找不到建筑：" + entry.moduleName);
                if (entry.outward.sqrMagnitude < .001f || entry.width <= 0 || entry.landingDepth <= 0)
                    throw new InvalidOperationException("入户配置方向或尺寸无效：" + entry.moduleName);
                Vector3 door = house.TransformPoint(entry.threshold);
                Vector3 forward = house.TransformDirection(new Vector3(entry.outward.x, 0, entry.outward.y)).normalized;
                Vector3 start = door + forward * entry.landingDepth;
                Vector3 requestedJoin = result.root.transform.position + new Vector3(entry.laneJoin.x, 0, entry.laneJoin.y);
                var surface = surfaces.OrderBy(r => FlatDistance(r.bounds.center, requestedJoin)).First();
                if (FlatDistance(surface.bounds.center, requestedJoin) > .6f)
                    throw new InvalidOperationException("入户接点离公共小路过远：" + entry.moduleName);
                Vector3 end = surface.bounds.center; end.y = surface.bounds.max.y;
                var run = new GameObject(entry.moduleName + " entrance").transform; run.SetParent(group, false);
                Slab(run, "Door landing", door + forward * (entry.landingDepth * .5f),
                    forward, entry.width, entry.landingDepth, recipe, map, result, groundSurface);
                var direction = end - start; direction.y = 0;
                float length = direction.magnitude;
                if (length < .05f) throw new InvalidOperationException("门前平台与公共小路重叠：" + entry.moduleName);
                int count = Mathf.Max(2, Mathf.CeilToInt(length / .22f), Mathf.CeilToInt(Mathf.Abs(end.y - start.y) / .12f));
                var tops = new float[count + 1];
                for (int j = 0; j <= count; j++)
                {
                    var p = Vector3.Lerp(start, end, (float)j / count);
                    tops[j] = Mathf.Max(p.y, SettlementCompositionBaker.Height(map, p.x, p.z,groundSurface) + .07f);
                }
                for (int j = 1; j <= count; j++) tops[j] = Mathf.Max(tops[j], tops[j - 1] - .14f);
                for (int j = count - 1; j >= 0; j--) tops[j] = Mathf.Max(tops[j], tops[j + 1] - .14f);
                if (tops[0] > start.y + .08f || tops[count] > end.y + .08f)
                    throw new InvalidOperationException("入户路径地形高于门槛或接点，需要调整线路：" + entry.moduleName);
                tops[0] = start.y; tops[count] = end.y;
                for (int j = 0; j <= count; j++)
                {
                    var p = Vector3.Lerp(start, end, (float)j / count); p.y = tops[j];
                    if (j > 0 && Mathf.Abs(tops[j] - tops[j - 1]) > .221f)
                        throw new InvalidOperationException("入户路径台阶过高：" + entry.moduleName);
                    Slab(run, "Entry tread", p, direction.normalized, entry.width, length / count + .025f, recipe, map, result, groundSurface);
                }
                result.notes.Add("ENTRY " + entry.moduleName + " threshold=" + door.ToString("F3") +
                    " join=" + end.ToString("F3") + " steps=" + count + " connected=PASS");
            }
        }

        static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x,a.z), new Vector2(b.x,b.z));

        static void Slab(Transform parent, string name, Vector3 top, Vector3 forward, float width, float length,
            SettlementComposition recipe, MapData map, SettlementCompositionBaker.Result result, IMapSurface groundSurface)
        {
            var slab = SettlementCompositionBaker.Box(parent, name, top - Vector3.up * .045f,
                new Vector3(width, .09f, length), recipe.pathMaterial);
            slab.transform.rotation = Quaternion.LookRotation(forward);
            float ground = SettlementCompositionBaker.Height(map, top.x, top.z,groundSurface);
            if (top.y - ground > .18f)
                SettlementCompositionBaker.Box(parent, "Entry support", new Vector3(top.x, (top.y + ground) * .5f - .045f, top.z),
                    new Vector3(.13f, top.y - ground, .13f), recipe.foundationMaterial);
            var bounds = slab.GetComponent<Renderer>().bounds;
            bounds.Expand(new Vector3(.5f, 0, .5f)); result.footprints.Add(bounds);
        }
    }
}
