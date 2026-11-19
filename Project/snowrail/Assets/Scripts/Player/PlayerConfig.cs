using UnityEngine;

namespace Snowrail.Player
{
    /// <summary>
    /// 玩家設定資產：**prafab 記在這裡，不記在場景物件上**。
    ///
    /// 為什麼要這樣（跟 `TrainConsist` 同一個理由）：
    /// - 正式流程是「開始場景 → 載入 Sandbox → 執行期建立 `[玩家生成器]`」，
    ///   那顆生成器是**執行期才生的**，不可能在 Inspector 上拖 prefab；
    /// - 場景物件上的參考換場景就失效，資產參考不會；
    /// - 只有一份設定，改一次全部生效。
    ///
    /// 放在 `Assets/Resources/PlayerConfig.asset` 是刻意的：`PlayerSpawner` 在執行期
    /// （生成器還不存在時）用 `Resources.Load("PlayerConfig")` 就能找到它，不需要任何場景參考。
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "Snowrail/玩家/玩家設定", order = 50)]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("玩家")]
        [Tooltip("玩家的 prefab（玩家要自己做的話就拖進來）。留空 = 生成膠囊占位（只為了先跑流程）。")]
        public GameObject playerPrefab;

        [Tooltip("列車裡「生成玩家的點」的名字（大小寫／空白／底線不拘）。")]
        public string spawnPointName = "spawn player point";

        [Tooltip("玩家 prefab 底下「眼睛位置」的空物件名字。找得到就把它當相機注視點。")]
        public string cameraTargetChildName = "CameraTarget";

        [Header("生成行為")]
        [Tooltip("生成後把玩家掛在生成點底下 → 跟著列車跑。")]
        public bool parentToSpawnPoint = true;

        [Tooltip("生成後自動把相機切到人物模式。")]
        public bool switchCameraToCharacter = true;
    }
}
