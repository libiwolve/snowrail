// =============================================================================
//  InteractableTimelineCheck.cs —— 【互動物件 → Timeline 接線體檢】
//  歸屬：Scripts/Interaction/Editor/
//  選單：Snowrail / 互動 / 檢查 Timeline 互動接線
//
//  為什麼要有這支：下面三個錯**在畫面上都長得一樣**（按了 E 沒反應、或東西飛出車廂），
//  但根因完全不同，靠眼睛看不出來：
//
//    ① 軌道綁到**玩家根物件** —— 列車開走時玩家被釘在原地。
//       （玩家不是車廂子物體，他的世界座標歸 PlayerPlatformRider 管；Timeline 一寫就打架）
//    ② 軌道綁到**相機**     —— 跟 CameraModeSwitcher 搶同一個 transform，每幀互蓋。
//    ③ 軌道綁到**車廂外的物件** —— 動畫本身沒錯，但列車一走，那個物件就被留在世界原處。
//
//  這三條都是「座標系歸屬」問題，不是美術／參數問題 ⇒ 可以用程式判定，就別用猜的。
// =============================================================================
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Snowrail.Player;
using Snowrail.Train;

namespace Snowrail.Interaction.EditorTools
{
    public static class InteractableTimelineCheck
    {
        private const string MenuPath = "Snowrail/互動/檢查 Timeline 互動接線";

        [MenuItem(MenuPath, false, 20)]
        public static void Run()
        {
            InteractableTimeline[] all = Object.FindObjectsOfType<InteractableTimeline>(true);
            PlayerFirstPerson player = Object.FindObjectOfType<PlayerFirstPerson>(true);
            TrainConvoy convoy = Object.FindObjectOfType<TrainConvoy>(true);
            Camera mainCamera = Camera.main;
            Transform playerRoot = player != null ? player.transform : null;

            StringBuilder report = new StringBuilder();
            report.AppendLine("=== 互動 → Timeline 接線體檢 ===");
            report.AppendLine("互動物件 " + all.Length + " 個"
                + "／玩家 " + (playerRoot != null ? "「" + playerRoot.name + "」" : "★ 場景裡找不到")
                + "／編組 " + (convoy != null && convoy.cars != null ? convoy.cars.Length + " 節車" : "★ 找不到"));
            report.AppendLine();

            int errors = 0;
            int warns = 0;

            // 同一個 director 被兩個互動物件共用 = 綁定會互相蓋掉，查起來極痛
            Dictionary<PlayableDirector, InteractableTimeline> ownerOf =
                new Dictionary<PlayableDirector, InteractableTimeline>();

            for (int i = 0; i < all.Length; i++)
            {
                InteractableTimeline item = all[i];
                string where = PathOf(item.transform);

                report.AppendLine("──── " + where);
                report.AppendLine("     " + item.OneLine());

                // 射線是打在 Collider 上、再由 Collider 反查 IInteractable。
                // 沒有 Collider ⇒ 永遠按不到；是 Trigger ⇒ 預設被 ignoreTriggers 跳過。
                Collider col = item.GetComponent<Collider>();
                if (col == null) col = item.GetComponentInParent<Collider>();
                if (col == null) col = item.GetComponentInChildren<Collider>(true);

                if (col == null)
                {
                    report.AppendLine("  [錯誤] 這個物件（含父／子）沒有 Collider —— 互動射線永遠打不到它，按 E 不會有反應。");
                    errors++;
                }
                else
                {
                    if (col.isTrigger)
                    {
                        report.AppendLine("  [警告] 命中用的 Collider「" + PathOf(col.transform) + "」是 Trigger ——"
                            + "PlayerInteractor 預設 ignoreTriggers=true 會跳過它。");
                        warns++;
                    }
                    report.AppendLine("     collider=" + PathOf(col.transform) + (col.isTrigger ? "（trigger）" : ""));
                }

                PlayableDirector director = item.Director;

                if (director == null)
                {
                    report.AppendLine("  [錯誤] 沒有接 PlayableDirector（也沒有掛在同一個物件上）。");
                    errors++;
                    report.AppendLine();
                    continue;
                }

                if (ownerOf.ContainsKey(director))
                {
                    report.AppendLine("  [錯誤] 這個 director 已經被「" + PathOf(ownerOf[director].transform)
                        + "」用掉了。一條 Timeline 只能有一個互動物件。");
                    errors++;
                }
                else
                {
                    ownerOf.Add(director, item);
                }

                if (director.playableAsset == null)
                {
                    report.AppendLine("  [錯誤] PlayableDirector 上沒有指定 PlayableAsset（.playable）。");
                    errors++;
                    report.AppendLine();
                    continue;
                }

                if (director.playableAsset.duration <= 0.0)
                {
                    report.AppendLine("  [錯誤] Timeline 長度是 0 —— 按 E 會什麼都不發生。");
                    errors++;
                }

                if (director.extrapolationMode == DirectorWrapMode.Loop)
                {
                    report.AppendLine("  [錯誤] Wrap Mode = Loop：演出永遠不會結束，玩家會被鎖在演出狀態。"
                        + "互動用的 Timeline 請用 Hold 或 None。");
                    errors++;
                }

                if (director.playOnAwake)
                {
                    report.AppendLine("  [警告] Play On Awake 勾著 —— 一進場景就自己播一次，不等玩家按 E。"
                        + "互動用的 Timeline 通常要取消勾選。");
                    warns++;
                }

                report.AppendLine("     wrap=" + director.extrapolationMode
                    + "／playOnAwake=" + director.playOnAwake);

                int trackCount = 0;
                int boundCount = 0;

                foreach (PlayableBinding binding in director.playableAsset.outputs)
                {
                    TrackAsset track = binding.sourceObject as TrackAsset;
                    if (track == null) continue;
                    trackCount++;

                    Object bound = director.GetGenericBinding(track);
                    Transform boundTr = ToTransform(bound);

                    if (boundTr == null)
                    {
                        report.AppendLine("  [警告] 「" + track.name + "」沒有綁定物件（這條軌道不會有任何效果）。");
                        warns++;
                        continue;
                    }

                    boundCount++;
                    string bindingPath = PathOf(boundTr);

                    // ① 綁到玩家根（或玩家的祖先）
                    if (playerRoot != null && IsAncestorOrSelf(boundTr, playerRoot))
                    {
                        report.AppendLine("  [錯誤] 「" + track.name + "」綁到玩家「" + bindingPath + "」——"
                            + "列車開走時玩家會被釘在原地。要動身體請綁玩家底下的手臂節點，不要動根。");
                        errors++;
                        continue;
                    }

                    // ② 綁到相機
                    if (mainCamera != null && (boundTr == mainCamera.transform
                        || boundTr.IsChildOf(mainCamera.transform) || mainCamera.transform.IsChildOf(boundTr)))
                    {
                        report.AppendLine("  [警告] 「" + track.name + "」綁到相機「" + bindingPath + "」——"
                            + "會和 CameraModeSwitcher 每幀互蓋。要做運鏡請用車廂底下的 ShotRig 當錨點。");
                        warns++;
                        continue;
                    }

                    // ③ 綁到車廂外的物件
                    if (convoy != null && convoy.cars != null && !IsUnderAnyCar(boundTr, convoy))
                    {
                        report.AppendLine("  [警告] 「" + track.name + "」綁到車廂外的「" + bindingPath + "」——"
                            + "列車開走後它會被留在世界原處。確認你真的是要動場景裡的東西。");
                        warns++;
                        continue;
                    }

                    report.AppendLine("     · " + track.GetType().Name + "「" + track.name + "」→ " + bindingPath);
                }

                if (trackCount == 0)
                {
                    report.AppendLine("  [警告] 這條 Timeline 裡一條軌道都沒有（按 E 只會空跑一次）。");
                    warns++;
                }
                else if (boundCount == 0)
                {
                    report.AppendLine("  [錯誤] 所有軌道都沒有綁定物件 —— 按 E 不會有任何變化。");
                    errors++;
                }

                if (item.RestoreOnFinish && boundCount == 0)
                {
                    report.AppendLine("  [警告] 勾了「播完還原」但沒有可還原的綁定物件。");
                    warns++;
                }

                report.AppendLine();
            }

            report.AppendLine("=== 結論：" + errors + " 個錯誤、" + warns + " 個警告 ===");

            if (errors > 0) Debug.LogError(report.ToString());
            else if (warns > 0) Debug.LogWarning(report.ToString());
            else Debug.Log(report.ToString());
        }

        // ---------------------------------------------------------------------
        //  工具
        // ---------------------------------------------------------------------
        private static bool IsAncestorOrSelf(Transform possibleAncestor, Transform node)
        {
            if (possibleAncestor == null || node == null) return false;
            Transform t = node;
            while (t != null)
            {
                if (t == possibleAncestor) return true;
                t = t.parent;
            }
            return false;
        }

        private static bool IsUnderAnyCar(Transform t, TrainConvoy convoy)
        {
            if (convoy == null || convoy.cars == null) return true;   // 判斷不了就別誤報

            for (int i = 0; i < convoy.cars.Length; i++)
            {
                Transform car = convoy.cars[i];
                if (car != null && IsAncestorOrSelf(car, t)) return true;
            }
            return false;
        }

        private static Transform ToTransform(Object obj)
        {
            if (obj == null) return null;
            Transform tr = obj as Transform;
            if (tr != null) return tr;
            GameObject go = obj as GameObject;
            if (go != null) return go.transform;
            Component comp = obj as Component;
            return comp != null ? comp.transform : null;
        }

        private static string PathOf(Transform t)
        {
            if (t == null) return "（空）";

            string path = t.name;
            Transform p = t.parent;
            int guard = 0;
            while (p != null && guard++ < 12)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }
    }
}
