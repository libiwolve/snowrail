using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class PcgWaterValidation
    {
        [MenuItem("Snowrail/沙盘交付/检查温泉与湖冰数据")]
        public static void Verify()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<PcgSceneRecipe>(PcgSceneDeliveryTools.RecipePath);
            recipe.Validate();
            var map = MapDataLoader.LoadFromStreamingAssets();
            PcgClimate.Apply(map, recipe.settings.climate);
            PcgBiome.Apply(map, recipe.settings.biome);
            var springs = map.Cells.Where(c => recipe.settings.biome.RuleOf(c.Biome)?.steamPerCell > 0).ToArray();
            if (springs.Length == 0) throw new Exception("当前地图温泉全部消失。");
            foreach (var cell in springs)
            {
                var rule = recipe.settings.biome.RuleOf(cell.Biome);
                if (rule.minGeo <= 0 || rule.maxWaterDist >= 99 ||
                    cell.Geo < rule.minGeo || cell.WaterDist > rule.maxWaterDist)
                    throw new Exception("温泉缺少地热/水源约束：格 " + cell.Index);
            }

            // 暖地小湖按湖规则仍保留冰盖；河流规则会错误地将它改成敞水。
            var sample = new MapData(new MapDataDto { cols = 2, rows = 1, cells = new[] {
                new MapCellDto { i = 0, lv = MapData.LakeLevel, nb = new[] { 1 }, dn = -1 },
                new MapCellDto { i = 1, x = 2, lv = 1, nb = new[] { 0 }, dn = -1 }
            }});
            var climate = ScriptableObject.CreateInstance<PcgClimateSettings>();
            try
            {
                climate.valleyTemp = 10; climate.lapseRate = 0;
                climate.climateAmp = 0; climate.inlandAmp = 0;
                PcgClimate.Apply(sample, climate);
                if (sample.Cells[0].Ice != 2 || sample.Cells[1].Ice != 0)
                    throw new Exception("湖冰被河流计算覆盖，或河流规则受影响。");
            }
            finally { UnityEngine.Object.DestroyImmediate(climate); }
            Debug.Log("WATER_VALIDATION_PASS: " + springs.Length + " 个温泉格均有地热和水源；湖冰不被河流覆盖。");
        }
    }
}
