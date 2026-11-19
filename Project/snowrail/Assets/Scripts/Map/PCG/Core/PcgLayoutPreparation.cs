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
            Attach(data, layout, mask, settlements);
        }

        /// <summary>
        /// 把已装配好的布局提交到地图上。正式流程请走 <see cref="Apply"/>；
        /// 工具/自检自己读了一组布局 DTO 时用这个，别在别的命名空间里手写
        /// 「写 Layout + 同步 cell.Settlement」这两步（Layout/Placement 的 setter 是 internal）。
        /// </summary>
        public static void Attach(MapData data, PcgWorldLayout layout, PcgPlacementMask mask,
                                  SettlementInformation settlements = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (layout != null)
            {
                foreach (var cell in data.Cells) cell.Settlement = layout.LevelAt(cell.Index);
            }
            data.Layout = layout;
            data.Placement = mask;
            if (settlements != null) data.Settlements = settlements;
        }
    }
}
