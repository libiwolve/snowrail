using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Turns a composition recipe into a terrain-fitted prefab and shared placement exclusions.</summary>
    public static class SettlementCompositionBaker
    {
        public sealed class Result
        {
            public GameObject root;
            public readonly List<Bounds> footprints = new List<Bounds>();
            public readonly List<string> notes = new List<string>();
        }

        public static Result Build(SettlementComposition recipe, MapData map, IMapSurface surface = null)
        {
            var cell = map.Layout.Cells[recipe.centerCell];
            var origin = new Vector3(cell.X, Height(map,cell.X,cell.Z,surface), cell.Z);
            var result = new Result { root = new GameObject(recipe.displayName) };
            result.root.transform.position = origin;
            var groups = new Dictionary<string, Transform>();
            var modules = new Dictionary<string, Transform>();
            try
            {
                foreach (var placement in recipe.modules)
                {
                    if (!placement.prefab) throw new InvalidOperationException("组合配方缺少模型：" + placement.name);
                    if (!groups.TryGetValue(placement.group, out var group))
                    {
                        group = new GameObject(placement.group).transform; group.SetParent(result.root.transform, false); groups.Add(placement.group, group);
                    }
                    var obj = (GameObject)PrefabUtility.InstantiatePrefab(placement.prefab, group);
                    obj.name = placement.name;
                    if (modules.ContainsKey(placement.name)) throw new InvalidOperationException("组合配方中建筑名称重复：" + placement.name);
                    modules.Add(placement.name, obj.transform);
                    obj.transform.SetPositionAndRotation(origin + new Vector3(placement.offset.x, 0, placement.offset.z), Quaternion.Euler(0, placement.yaw, 0));
                    obj.transform.localScale = placement.scale;
                    var b = BoundsOf(obj);
                    var heights = SampleBounds(map, b, surface).ToArray();
                    float bottom = heights.Max() + .06f + placement.offset.y;
                    obj.transform.position += Vector3.up * (bottom - b.min.y);
                    b = BoundsOf(obj);
                    if (placement.groundSupportPoints != null && placement.groundSupportPoints.Length > 0)
                    {
                        if (!placement.groundSupportMaterial) throw new InvalidOperationException("支脚缺少材质：" + placement.name);
                        foreach (var anchor in placement.groundSupportPoints)
                        {
                            var top = obj.transform.TransformPoint(anchor);
                            float ground = Height(map, top.x, top.z, surface) - .03f;
                            float gap = top.y - ground;
                            if (gap > .65f) throw new InvalidOperationException("院落支脚过高，请换更平缓的位置：" + placement.name);
                            if (gap <= .02f) continue;
                            var post = Box(group, placement.name + " - ground post", new Vector3(top.x, (top.y + ground) * .5f, top.z),
                                new Vector3(placement.groundSupportWidth * placement.scale.x, gap, placement.groundSupportWidth * placement.scale.z), placement.groundSupportMaterial);
                            post.transform.rotation = obj.transform.rotation;
                        }
                    }
                    if (placement.foundation)
                    {
                        float low = heights.Min() - .06f;
                        var local = LocalBounds(obj);
                        var size = Vector3.Scale(local.size, obj.transform.lossyScale);
                        var center = obj.transform.TransformPoint(local.center);
                        // Rotate the footing with the building, so unused AABB corners never cover tracks.
                        var footing = Box(group, placement.name + " - stone footing", new Vector3(center.x, (low + bottom) * .5f, center.z),
                            new Vector3(size.x * .92f, Mathf.Max(.12f, bottom - low), size.z * .92f), recipe.foundationMaterial);
                        footing.transform.rotation = obj.transform.rotation;
                        var shape=placement.prefab.GetComponent<PcgFootingShape>();
                        if(shape)shape.ApplyTo(footing.GetComponent<MeshFilter>());
                    }
                    if (placement.reserve)
                    {
                        int slices=placement.clearanceSlices;
                        if(slices<1||slices>64)throw new InvalidOperationException("模块净空切片数需要1–64："+placement.name);
                        if(slices==1){b.Expand(new Vector3(recipe.edgeClearance * 2, 0, recipe.edgeClearance * 2)); result.footprints.Add(b);}
                        else
                        {
                            var local=LocalBounds(obj);
                            for(int slice=0;slice<slices;slice++)
                            {
                                float z0=Mathf.Lerp(local.min.z,local.max.z,slice/(float)slices),z1=Mathf.Lerp(local.min.z,local.max.z,(slice+1)/(float)slices);
                                var part=new Bounds(obj.transform.TransformPoint(new Vector3(local.min.x,local.min.y,z0)),Vector3.zero);
                                foreach(float x in new[]{local.min.x,local.max.x})foreach(float y in new[]{local.min.y,local.max.y})foreach(float z in new[]{z0,z1})
                                    part.Encapsulate(obj.transform.TransformPoint(new Vector3(x,y,z)));
                                part.Expand(new Vector3(recipe.edgeClearance*2,0,recipe.edgeClearance*2));result.footprints.Add(part);
                            }
                        }
                    }
                    if (placement.foundation && heights.Max() - heights.Min() > 1.2f)
                        throw new InvalidOperationException(placement.name + " 跨越的坡面过高，应调整位置。");
                    result.notes.Add(placement.name + " ground relief=" + (heights.Max() - heights.Min()).ToString("F2") + " floor=" + bottom.ToString("F2"));
                }
                var lanes = new GameObject("Paths and stepped approaches").transform; lanes.SetParent(result.root.transform, false);
                foreach (var lane in recipe.lanes)
                    for (int i = 1; i < lane.points.Length; i++)
                    {
                        var a = origin + new Vector3(lane.points[i - 1].x, 0, lane.points[i - 1].y);
                        var b = origin + new Vector3(lane.points[i].x, 0, lane.points[i].y);
                        var vector = b - a; vector.y = 0;
                        int steps = Mathf.Max(1, Mathf.CeilToInt(vector.magnitude / .38f));
                        var tops = new float[steps];
                        for (int j = 0; j < steps; j++)
                        {
                            var p = Vector3.Lerp(a,b,(j+.5f)/steps);
                            tops[j] = Height(map,p.x,p.z,surface) + .07f;
                        }
                        // Short stair runs bridge the existing stepped hex terrain without large solid blocks.
                        for(int j=1;j<steps;j++) tops[j]=Mathf.Max(tops[j],tops[j-1]-.14f);
                        for(int j=steps-2;j>=0;j--) tops[j]=Mathf.Max(tops[j],tops[j+1]-.14f);
                        for (int j = 0; j < steps; j++)
                        {
                            var point = Vector3.Lerp(a, b, (j + .5f) / steps);
                            float top = tops[j], ground = Height(map,point.x,point.z,surface);
                            var slab = Box(lanes, lane.name, new Vector3(point.x, top - .045f, point.z),
                                new Vector3(lane.width, .09f, vector.magnitude / steps + .02f), recipe.pathMaterial);
                            slab.transform.rotation = Quaternion.LookRotation(vector);
                            if (top-ground>.18f && j%2==0)
                                Box(lanes,"Stair support",new Vector3(point.x,(top+ground)*.5f-.04f,point.z),new Vector3(.16f,top-ground,.16f),recipe.foundationMaterial);
                            var reserve = slab.GetComponent<Renderer>().bounds; reserve.Expand(new Vector3(.7f, 0, .7f)); result.footprints.Add(reserve);
                        }
                    }
                SettlementEntranceBaker.Build(recipe, map, result, modules, lanes, surface);
                return result;
            }
            catch { Object.DestroyImmediate(result.root); throw; }
        }

        public static float Height(MapData map, float x, float z, IMapSurface surface = null)
        {
            if(surface==null)return CellAt(map,x,z).Height;
            if(!surface.TrySample(x,z,out float height))throw new InvalidOperationException("聚落超出有效地表。");
            return height;
        }

        public static MapCell CellAt(MapData map, float x, float z)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(z / 1.5f), 0, map.Rows - 1);
            int col = Mathf.Clamp(Mathf.RoundToInt(x / map.CellW - (row & 1) * .5f), 0, map.Cols - 1);
            var cell = map.Layout.Cells[row * map.Cols + col];
            return new[] { cell.Index }.Concat(cell.Neighbours).Select(i => map.Layout.Cells[i])
                .OrderBy(c => (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z)).First();
        }
        static IEnumerable<float> SampleBounds(MapData map, Bounds b, IMapSurface surface)
        {
            for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++)
                yield return Height(map, Mathf.Lerp(b.min.x, b.max.x, i / 4f), Mathf.Lerp(b.min.z, b.max.z, j / 4f),surface);
        }
        public static Bounds BoundsOf(GameObject obj)
        {
            var renderers = obj.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds; foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds); return bounds;
        }
        static Bounds LocalBounds(GameObject obj)
        {
            bool first = true; var bounds = new Bounds();
            foreach (var filter in obj.GetComponentsInChildren<MeshFilter>()) foreach (var vertex in filter.sharedMesh.vertices)
            {
                var p = obj.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p);
            }
            return bounds;
        }
        public static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, true);
            go.transform.position = position; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
        }
    }
}
