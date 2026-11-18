using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Events;

namespace Snowrail.EditorTools
{
    /// <summary>回应槽位分配自检：复现"放了动作牌仍被拒"的回归。</summary>
    public static class EventSlotRespondCheck
    {
        [MenuItem("Snowrail/事件/自检：回应槽位分配")]
        public static void Run()
        {
            var actionCard = ScriptableObject.CreateInstance<CardData>();
            actionCard.Id = "action_test";
            actionCard.DisplayName = "动作测试";
            actionCard.Kind = CardKind.Action;
            var itemCard = ScriptableObject.CreateInstance<CardData>();
            itemCard.Id = "item_test";
            itemCard.DisplayName = "物品测试";
            itemCard.Kind = CardKind.Item;
            var lookup = new Func<string, CardData>(id =>
                id == actionCard.Id ? actionCard : id == itemCard.Id ? itemCard : null);
            var action = new CardInstance(actionCard, CardZone.Hand, "", false, 1, 1);
            var item = new CardInstance(itemCard, CardZone.Hand, "", false, 1, 1);

            var demand = new ResponseDemand();
            demand.Slots.Add(new EventSlot
            {
                Index = 0,
                Label = "动作卡",
                Optional = false,
                AcceptsKinds = new List<CardKind> { CardKind.Action },
            });

            bool ok1 = EventSystem.TryAssignSlots(demand, new[] { action }, lookup,
                new List<EventSlotPlacement>(), out string e1);
            Debug.Log($"[槽位自检] 必填+动作牌：{ok1}（{(e1 ?? "通过")}）");

            bool ok2 = EventSystem.TryAssignSlots(demand, new CardInstance[0], lookup,
                new List<EventSlotPlacement>(), out string e2);
            Debug.Log($"[槽位自检] 必填+空：{ok2}（{e2}）");

            bool ok3 = EventSystem.TryAssignSlots(demand, new[] { item }, lookup,
                new List<EventSlotPlacement>(), out string e3);
            Debug.Log($"[槽位自检] 必填+错牌：{ok3}（{e3}）");

            var optionalDemand = new ResponseDemand();
            optionalDemand.Slots.Add(new EventSlot { Index = 0, Label = "可选", Optional = true });
            bool ok4 = EventSystem.TryAssignSlots(optionalDemand, new CardInstance[0], lookup,
                new List<EventSlotPlacement>(), out string e4);
            Debug.Log($"[槽位自检] 可选+空：{ok4}（{(e4 ?? "通过")}）");

            bool pass = ok1 && !ok2 && e2 != null && e2.Contains("动作卡") &&
                        !ok3 && ok4 && e4 == null;
            Debug.Log(pass ? "[槽位自检] PASS" : "[槽位自检] FAIL");

            UnityEngine.Object.DestroyImmediate(actionCard);
            UnityEngine.Object.DestroyImmediate(itemCard);
        }
    }
}
