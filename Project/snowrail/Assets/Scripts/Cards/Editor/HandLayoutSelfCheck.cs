// =============================================================================
// HandLayoutSelfCheck.cs —— 手牌布局的纯逻辑自检（Editor only）
//
// 菜单：Snowrail → 卡牌 → 手牌布局自检
// 不需要进 Play、不需要场景，直接断言 HandWindowState / LinearHandLayout / HandOrder。
// 期望输出：PASS 全绿，Console 里最后一行 [HandLayout] 自检：PASS N / FAIL 0。
// =============================================================================
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Cards.EditorTools
{
    public static class HandLayoutSelfCheck
    {
        [MenuItem("Snowrail/卡牌/手牌布局自检", false, 20)]
        private static void Run()
        {
            var report = new StringBuilder();
            int pass = 0;
            int fail = 0;

            void Check(string label, bool ok)
            {
                if (ok) pass++; else fail++;
                report.AppendLine((ok ? "[PASS] " : "[FAIL] ") + label);
            }

            var settings = ScriptableObject.CreateInstance<HandCardLayoutSettings>();
            settings.Validate();
            float pitch = settings.Pitch;       // 168
            float peek = settings.StackPeek;    // 10

            Check("默认配置：pitch=168、peek=10",
                Mathf.Approximately(pitch, 168f) && Mathf.Approximately(peek, 10f));

            var layout = new LinearHandLayout();
            var state = new HandWindowState();

            HandSlot[] Arrange()
            {
                return layout.Arrange(new HandLayoutInput
                {
                    Total = state.Total,
                    VisibleCount = state.VisibleCount,
                    Scroll = state.Scroll,
                    Pitch = pitch,
                    StackPeek = peek,
                });
            }

            // ---- 0 张 ----
            state.Reset(0, 8, true);
            Check("0 张：First=0、无槽位", state.First == 0 && Arrange().Length == 0);

            // ---- 少于显示区：整排居中 ----
            state.Reset(5, 8, true);
            HandSlot[] slots = Arrange();
            Check("5/8：整排居中（首张 X = (8-5)/2×pitch）",
                slots.Length == 5 && Mathf.Approximately(slots[0].X, 1.5f * pitch));
            Check("5/8：全部在显示区", !slots[0].Stacked && !slots[4].Stacked);

            // ---- 正好填满 ----
            state.Reset(8, 8, true);
            slots = Arrange();
            Check("8/8：首张 X=0", Mathf.Approximately(slots[0].X, 0f));
            Check("8/8：末张 X=7×pitch", Mathf.Approximately(slots[7].X, 7f * pitch));

            // ---- 多一张：右侧一条露边 ----
            state.Reset(9, 8, true);
            slots = Arrange();
            Check("9/8：first=0", state.First == 0);
            Check("9/8：第 9 张 = 7×pitch + peek 且在堆叠区",
                Mathf.Approximately(slots[8].X, 7f * pitch + peek) && slots[8].Stacked);

            // ---- 100 张：开局居中 ----
            state.Reset(100, 8, true);
            Check("100/8：开局居中 first=46", state.First == 46);

            // ---- 跳到设计示例 [19,26] ----
            state.JumpTo(19);
            slots = Arrange();
            Check("100/8 @19：19 在 0", Mathf.Approximately(slots[19].X, 0f));
            Check("100/8 @19：18=-peek、17=-2×peek",
                Mathf.Approximately(slots[18].X, -peek) && Mathf.Approximately(slots[17].X, -2f * peek));
            Check("100/8 @19：1–16 也在 -2×peek",
                Mathf.Approximately(slots[0].X, -2f * peek) && Mathf.Approximately(slots[16].X, -2f * peek));
            Check("100/8 @19：26 在 7×pitch", Mathf.Approximately(slots[26].X, 7f * pitch));
            Check("100/8 @19：27=+peek、28=+2×peek",
                Mathf.Approximately(slots[27].X, 7f * pitch + peek)
                && Mathf.Approximately(slots[28].X, 7f * pitch + 2f * peek));
            Check("100/8 @19：29–100 也在 +2×peek",
                Mathf.Approximately(slots[99].X, 7f * pitch + 2f * peek));

            // ---- 层级 ----
            Check("层级：显示区 > 左堆", slots[19].Depth > slots[18].Depth);
            Check("层级：左堆 19>18>17",
                slots[18].Depth > slots[17].Depth && slots[17].Depth > slots[16].Depth);
            Check("层级：右堆 26>27>28",
                slots[26].Depth > slots[27].Depth && slots[27].Depth > slots[28].Depth);
            Check("层级：显示区右压左", slots[25].Depth > slots[24].Depth);

            // ★ 回归保护：CardStageRenderer 用 z = -order×0.002、相机在 z=-1，
            //   order ≥ ~490 会被推到相机后面（整排手牌消失）。布局深度必须留在这条线以内。
            bool depthInRange = true;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Depth < 0 || slots[i].Depth >= 490) depthInRange = false;
            Check("层级：所有牌深度落在 0~489（不会被相机裁掉）", depthInRange);

            // ---- 夹取 ----
            state.ScrollBy(-1000f);
            Check("夹取：左端 Scroll=0", Mathf.Approximately(state.Scroll, 0f) && state.First == 0);
            state.ScrollBy(1000f);
            Check("夹取：右端 Scroll=92", Mathf.Approximately(state.Scroll, 92f) && state.First == 92);
            Check("夹取：到右端后 CanScrollRight=false", !state.CanScrollRight);

            // ---- 吸附 ----
            state.SetScroll(19.4f);
            Check("吸附：19.4 → 19", Mathf.Approximately(state.SnapTarget, 19f));
            state.SetScroll(19.6f);
            Check("吸附：19.6 → 20", Mathf.Approximately(state.SnapTarget, 20f));

            // ---- 跨整数连续 ----
            state.SetScroll(18.5f);
            slots = Arrange();
            Check("连续：18.5 时 18=-0.5×peek", Mathf.Approximately(slots[18].X, -0.5f * peek));
            Check("连续：18.5 时 19=+0.5×pitch", Mathf.Approximately(slots[19].X, 0.5f * pitch));

            // ---- 控制器：卷动 / 到端 / 吸附 ----
            var controller = new HandLayoutController();
            controller.Configure(new LinearHandLayout(), pitch, peek, 8f, 0.12f);
            controller.SetCounts(100, 8, true);
            Check("控制器：开局居中 first=46", controller.First == 46);

            controller.SetScrollDirection(-1);
            controller.Tick(0.3f);                       // 46 - 8×0.3 = 43.6
            Check("控制器：左卷 0.3s = -2.4 格", Mathf.Approximately(controller.Scroll, 43.6f));

            controller.SetScrollDirection(0);            // 松开 → 吸附
            for (int i = 0; i < 20; i++) controller.Tick(0.05f);
            Check("控制器：吸附到 44", Mathf.Approximately(controller.Scroll, 44f));

            controller.SetScrollDirection(1);
            controller.Tick(1000f);                      // 一路到右端
            Check("控制器：到右端 Scroll=92 且停止",
                Mathf.Approximately(controller.Scroll, 92f) && !controller.IsScrolling);

            controller.JumpTo(19);
            controller.SetScrollDirection(-1);
            controller.Tick(0.1f);                       // 19 - 0.8 = 18.2
            controller.StopAndSnap();                    // 拖拽打断
            for (int i = 0; i < 20; i++) controller.Tick(0.05f);
            Check("控制器：拖拽打断后吸附到 18", Mathf.Approximately(controller.Scroll, 18f));

            // ---- 排序 ----
            var list = new List<int> { 1, 2, 3, 4 };
            Check("Move(0→3)：{2,3,1,4}",
                HandOrder.Move(list, 0, 3) && string.Join(",", list) == "2,3,1,4");
            Check("Move(3→0)：{4,2,3,1}",
                HandOrder.Move(list, 3, 0) && string.Join(",", list) == "4,2,3,1");
            Check("Move 到自己前后 = 不变", !HandOrder.Move(list, 1, 1) && !HandOrder.Move(list, 1, 2));
            Check("Move 越界 from 被拒", !HandOrder.Move(list, 9, 0));
            Check("InsertIndexFor(3, after)=4", HandOrder.InsertIndexFor(3, true) == 4);

            UnityEngine.Object.DestroyImmediate(settings);

            string summary = "[HandLayout] 自检：PASS " + pass + " / FAIL " + fail + "\n" + report;
            if (fail == 0) Debug.Log(summary);
            else Debug.LogError(summary);
        }
    }
}
