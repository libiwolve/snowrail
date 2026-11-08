using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Scene keeps its authored objects; only this component's disposable child is rebuilt.</summary>
    [DefaultExecutionOrder(-1000), DisallowMultipleComponent]
    public sealed class PcgSceneBootstrap : MonoBehaviour
    {
        public PcgSceneRecipe recipe;
        [SerializeField, HideInInspector] private PcgGeneratedContent generated;
        public bool IsReady { get { return generated != null; } }
        public Transform GeneratedRoot { get { return generated ? generated.transform : null; } }

        void Awake()
        {
            if (Application.isPlaying && !IsReady) Generate();
        }

        public void Generate()
        {
            if (!recipe) throw new InvalidOperationException("沙盘没有指定生成配方。");
            recipe.Validate();
            var data = MapDataLoader.LoadFromStreamingAssets();
            if (data == null) throw new InvalidOperationException("沙盘数据读取失败，保留现有预览。");
            // Complete the new world before disposing the previous one. Failure leaves the old view intact.
            var next = new PcgMapGenerator().Generate(data, recipe.settings,
                recipe.terrainMaterials, recipe.waterMaterials, true);
            next.name = "[Generated Sandbox]";
            next.transform.SetParent(transform, false);
            var content = next.GetComponent<PcgGeneratedContent>();
            Clear();
            generated = content;
        }

        public void Clear()
        {
            if (!generated) return;
            var old = generated;
            generated = null;
            old.gameObject.SetActive(false);
            old.Release();
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
        }
    }
}
