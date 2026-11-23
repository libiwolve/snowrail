using UnityEngine;
using Snowrail.Core;
using Snowrail.Events;

namespace Snowrail.Facilities
{
    /// <summary>
    /// 原型测试用：开局往仓库放几张 Item 卡，方便验证仓库页面和拖拽。
    /// 只在新游戏仓库为空时执行一次；正式仓库内容接入后删除。
    /// </summary>
    public static class WarehouseTestSeeder
    {
        private static readonly string[] TestCardIds =
        {
            "ITM-firewood",
            "ITM-coal",
            "ITM-rope",
            "ITM-canned-food",
            "ITM-medkit",
            "ITM-toolkit",
            "ITM-lantern",
            "ITM-warmcoat",
            "ITM-stone",
            "ITM-cloth",
            "ITM-scrap",
            "ITM-spike",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Seed()
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null ||
                manager.State.Facilities == null ||
                manager.State.Facilities.Warehouse == null)
                return;

            var warehouse = manager.State.Facilities.Warehouse;
            if (warehouse.Cards != null && warehouse.Cards.Count > 0) return;

            var catalog = Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            if (catalog == null)
            {
                Debug.LogWarning("[Facilities][Test] 找不到 CardCatalog，跳过仓库测试发牌。");
                return;
            }

            if (warehouse.Cards == null) warehouse.Cards = new System.Collections.Generic.List<CardInstance>();
            int added = 0;
            for (int i = 0; i < TestCardIds.Length; i++)
            {
                CardData data = catalog.Find(TestCardIds[i]);
                if (data == null) continue;
                warehouse.Cards.Add(CardInstance.From(data, CardZone.Storage, null));
                added++;
            }

            if (added > 0)
            {
                var facilities = Services.Facilities;
                if (facilities != null) facilities.NotifyChanged(warehouse);
                Debug.Log($"[Facilities][Test] 仓库测试发牌：{added} 张。");
            }
        }
    }
}
