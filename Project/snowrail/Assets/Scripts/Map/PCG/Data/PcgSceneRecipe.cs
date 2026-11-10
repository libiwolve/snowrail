using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/轻量场景配方")]
    public sealed class PcgSceneRecipe : ScriptableObject
    {
        public PcgSettings settings;
        public Material[] terrainMaterials = new Material[0];
        public Material[] waterMaterials = new Material[0];

        public void Validate()
        {
            if (!settings || !settings.layoutSource || !settings.climate || !settings.biome ||
                !settings.settlement || !settings.resource || !settings.terrain || !settings.snow ||
                !settings.steam || !settings.water || !settings.tree)
                throw new InvalidOperationException(name + ": 生成配置不完整，请拉取配方及其依赖资产。");
            ValidateMaterials(terrainMaterials, MapData.TerrainCount, "地形");
            ValidateMaterials(waterMaterials, MapData.IceKindCount, "水面");
        }

        static void ValidateMaterials(Material[] materials, int count, string label)
        {
            if (materials == null || materials.Length != count)
                throw new InvalidOperationException(label + "材质数量不正确。");
            foreach (var material in materials)
                if (!material || !material.shader) throw new InvalidOperationException(label + "材质或 Shader 缺失。");
        }
    }
}
