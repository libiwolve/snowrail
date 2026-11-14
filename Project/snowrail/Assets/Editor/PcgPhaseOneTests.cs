using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgPhaseOneTests
    {
        public static void Check(MapData data, PcgSettings settings)
        {
            Require(data.Layout.Settlements.centers.Length == 17, "现役据点数量改变。");
            Require(data.Cells.All(c => c.Settlement == data.Layout.LevelAt(c.Index)), "占地与查询不一致。");
            Require(data.Layout.HasAppearance(12941), "暖站配置未接通。");
            Require(new ScriptableObject[] { settings.layoutSource, settings.clearance, settings.ruins, settings.railwayAppearance, settings.siteAppearances[0] }
                .All(a => a && AssetDatabase.Contains(a)), "配置必须是已保存的资产。");
            foreach (var center in data.Layout.Settlements.centers)
            {
                var c = data.Layout.Cells[center.i]; Require(data.Placement.Blocks(c.X, c.Z, true), "树木未避让据点：" + center.i);
            }
            foreach (int id in data.Layout.RailCells)
            { var c = data.Layout.Cells[id]; Require(data.Placement.Blocks(c.X, c.Z, true), "铁路净空缺失：" + id); }
            foreach (var a in settings.siteAppearances) foreach (var z in a.zones)
                Require(data.Placement.Blocks(z.bounds.center.x, z.bounds.center.z), "作业区净空缺失。");
            var signature = PcgBakedRailAppearance.Signature(data);
            PcgLayoutPreparation.Apply(data, settings);
            Require(signature == PcgBakedRailAppearance.Signature(data), "重复准备结果不稳定。");
            var source = (PcgJsonLayoutSource)settings.layoutSource;
            var broken = Object.Instantiate(source); broken.columns++;
            bool rejected = false;
            try { broken.Read(data); } catch (InvalidOperationException) { rejected = true; } finally { Object.DestroyImmediate(broken); }
            Require(rejected, "地图尺寸不匹配应明确拒绝。");
            var testRoot = new GameObject("Temporary regeneration check");
            try
            {
                var ctx = new PcgContext(data, settings, testRoot.transform, new[] { AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_山.mat") }, null);
                new SettlementLayer().Build(ctx); new RailLayer().Build(ctx);
                Require(testRoot.transform.Find("[PCG聚落]/[Town12941] 河湾暖站"), "重生成丢失暖站。");
                Require(testRoot.transform.Find("[PCG铁轨-河湾样式]"), "重生成丢失新铁轨。");
                // These test meshes are transient; release them before deleting the test hierarchy.
                foreach (var f in testRoot.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh && !AssetDatabase.Contains(f.sharedMesh)) Object.DestroyImmediate(f.sharedMesh);
            }
            finally { Object.DestroyImmediate(testRoot); }
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
