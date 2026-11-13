using System;

namespace Snowrail.Map.PCG
{
    public static class PcgLayoutPreparation
    {
        public static void Apply(MapData data, PcgSettings settings)
        {
            if (!settings || !settings.layoutSource) throw new InvalidOperationException("PCG 缺少布局数据源，请配置 PcgSettings.layoutSource。");
            var layout = settings.layoutSource.Read(data);
            layout.Configure(settings.siteAppearances);
            var mask = new PcgPlacementMask(data, layout, settings.clearance);
            var settlements = new SettlementInformation(data, layout, settings.settlementCatalog);
            // Commit only after all configuration checks succeed.
            foreach (var cell in data.Cells) cell.Settlement = layout.LevelAt(cell.Index);
            data.Layout = layout; data.Placement = mask;
            data.Settlements = settlements;
        }
    }
}
