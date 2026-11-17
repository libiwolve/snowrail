using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Presentation
{
    // A resident chunk shares its tree meshes. Camera-specific calls preserve the detail union.
    public sealed class MapForestBatches
    {
        public static readonly Unity.Profiling.ProfilerMarker DrawMarker=new Unity.Profiling.ProfilerMarker("Snowrail.Map.ForestDrawSubmit");
        sealed class Batch
        {
            public Mesh mesh;
            public Matrix4x4[] local, world;
            public MaterialPropertyBlock properties;
        }
        readonly List<Batch> batches = new List<Batch>();
        static readonly int NearWeightId = Shader.PropertyToID("_ForestLodNearWeight");
        readonly Material material;
        bool hasNearWeight;
        float lastNearWeight;
        Matrix4x4 lastTransform;
        bool transformed;

        public MapForestBatches(MapForestFile data, MapForestInstanceSet set)
        {
            set.Validate();
            if (data.revision != set.revision) throw new InvalidOperationException("森林模型版本不匹配。");
            material = set.material;
            var groups = new SortedDictionary<int, List<PcgForestTree>>();
            foreach (var tree in data.trees)
            {
                set.Model(tree.palette, tree.variant);
                int key = tree.palette * 3 + tree.variant;
                if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = new List<PcgForestTree>());
                list.Add(tree);
            }
            foreach (var pair in groups)
            {
                for (int start = 0; start < pair.Value.Count; start += 1023)
                {
                    int count = Math.Min(1023, pair.Value.Count - start);
                    var batch = new Batch { mesh = set.models[pair.Key], local = new Matrix4x4[count],
                        world = new Matrix4x4[count], properties = new MaterialPropertyBlock() };
                    var tint = new Vector4[count];
                    for (int i = 0; i < count; i++)
                    {
                        var tree = pair.Value[start + i];
                        batch.local[i] = Matrix4x4.TRS(tree.position, Quaternion.identity, Vector3.one * (tree.height / set.referenceHeight));
                        tint[i] = new Vector4(tree.colorJitter.x, tree.colorJitter.y, 0, 0);
                    }
                    batch.properties.SetVectorArray("_TreeInstanceTint", tint);
                    batches.Add(batch);
                }
            }
        }

        public void Draw(Camera camera, Transform root, float nearWeight = 1)
        {
            if (!camera) return;
            using(DrawMarker.Auto())DrawBatches(camera,root,nearWeight);
        }
        void DrawBatches(Camera camera,Transform root,float nearWeight)
        {
            var transform = root.localToWorldMatrix;
            bool changed = !transformed || transform != lastTransform;
            // Blocks are private to this instance, shared by all cameras. Compare with
            // the last actual submission so alternating camera weights remain correct.
            bool weightChanged = !hasNearWeight || nearWeight != lastNearWeight;
            foreach (var batch in batches)
            {
                if (weightChanged) batch.properties.SetFloat(NearWeightId, nearWeight);
                if (changed) for (int i = 0; i < batch.local.Length; i++) batch.world[i] = transform * batch.local[i];
                Graphics.DrawMeshInstanced(batch.mesh, 0, material, batch.world, batch.world.Length, batch.properties,
                    ShadowCastingMode.Off, false, root.gameObject.layer, camera, LightProbeUsage.Off);
            }
            hasNearWeight = true; lastNearWeight = nearWeight;
            transformed = true; lastTransform = transform;
        }
    }
}
