// =============================================================================
// HandOrder.cs —— 手牌排序的纯函数
//
// 为什么单独拿出来：HUD 只负责"算落点"，真正的 List 挪动放这里，
// 这样不依赖 GameManager / 场景，能在自检菜单里直接断言（见 HandLayoutSelfCheck）。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Cards
{
    public static class HandOrder
    {
        /// <summary>
        /// 把 <paramref name="from"/> 挪到"原列表下标 <paramref name="insertIndex"/> 之前"。
        /// <paramref name="insertIndex"/> 取 <c>[0, Count]</c>，= Count 表示挪到末尾。
        /// 返回 true = 顺序真的变了（放到自己前后算没动）。
        /// </summary>
        public static bool Move<T>(IList<T> list, int from, int insertIndex)
        {
            if (list == null || list.Count < 2) return false;
            if (from < 0 || from >= list.Count) return false;

            if (insertIndex < 0) insertIndex = 0;
            if (insertIndex > list.Count) insertIndex = list.Count;

            // 放到自己前面 / 自己后面 = 没动
            if (insertIndex == from || insertIndex == from + 1) return false;

            T item = list[from];
            list.RemoveAt(from);
            if (insertIndex > from) insertIndex--;   // 先删后插，后面的下标会前移
            list.Insert(insertIndex, item);
            return true;
        }

        /// <summary>目标卡 + 落点在左半边还是右半边 → 插入下标（原列表坐标）。</summary>
        public static int InsertIndexFor(int targetIndex, bool after)
        {
            return after ? targetIndex + 1 : targetIndex;
        }
    }
}
