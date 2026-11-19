using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Cards
{
    // UI cards keep their authored face and paper normal, but never inherit world
    // night lighting into their cached image. Source prefabs/materials stay intact.
    internal sealed class CardStageMaterials : IDisposable
    {
        readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        readonly Dictionary<Transform, Dictionary<Renderer, Material[]>> originals = new Dictionary<Transform, Dictionary<Renderer, Material[]>>();
        Shader shader;

        public void Track(Transform card)
        {
            if (originals.ContainsKey(card)) return;
            if (!shader) shader = Resources.Load<Shader>("Cards/CardStagePaper");
            if (!shader) throw new InvalidOperationException("缺少 Cards/CardStagePaper 卡面阅读着色器。");
            var bindings = new Dictionary<Renderer, Material[]>();
            originals.Add(card, bindings);
            foreach (var renderer in card.GetComponentsInChildren<Renderer>(true))
            {
                var source = renderer.sharedMaterials;
                var target = (Material[])source.Clone();
                bool changed = false;
                for (int i = 0; i < source.Length; i++)
                {
                    var material = source[i];
                    // Existing unlit and specialist card effects keep their own shader.
                    if (!material || material.shader.name != "Universal Render Pipeline/Lit") continue;
                    if (!copies.TryGetValue(material, out var copy))
                    {
                        copy = new Material(material) { name = material.name + " · UI阅读", shader = shader };
                        copy.shaderKeywords = Array.Empty<string>();
                        if (material.IsKeywordEnabled("_NORMALMAP")) copy.EnableKeyword("_NORMALMAP");
                        if (material.IsKeywordEnabled("_ALPHATEST_ON")) copy.EnableKeyword("_ALPHATEST_ON");
                        copies.Add(material, copy);
                    }
                    target[i] = copy; changed = true;
                }
                if (changed) { bindings.Add(renderer, source); renderer.sharedMaterials = target; }
            }
        }

        public void Untrack(Transform card)
        {
            if (!originals.TryGetValue(card, out var bindings)) return;
            foreach (var pair in bindings) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            originals.Remove(card);
        }

        public void Dispose()
        {
            foreach (var bindings in originals.Values)
                foreach (var pair in bindings) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            originals.Clear();
            foreach (var material in copies.Values)
                if (Application.isPlaying) UnityEngine.Object.Destroy(material); else UnityEngine.Object.DestroyImmediate(material);
            copies.Clear();
        }
    }
}
