using UnityEngine;

namespace Snowrail.Player
{
    /// <summary>
    /// 沙盤列車橋接的「可保存設定」。放在 `Assets/Resources/Trains/BridgeConfig.asset`，
    /// 執行期由 `SandboxTrainBridge` 讀取並套用。
    ///
    /// 為什麼需要它：`[沙盤列車橋接]` 是**執行期才建立**的物件（Play 才出現），
    /// 在 Inspector 上調的數字一停止 Play 就沒了。把旋鈕放進這個資產，
    /// 就可以在編輯模式直接改、每次 Play 都套用。
    /// </summary>
    [CreateAssetMenu(fileName = "BridgeConfig", menuName = "Snowrail/沙盤/列車橋接設定", order = 60)]
    public sealed class SandboxBridgeConfig : ScriptableObject
    {
        [Header("列車")]
        [Tooltip("整列 prefab 的 Resources 路徑（不含副檔名）。")]
        public string trainResource = SandboxTrainBridge.TrainResource;

        [Tooltip("實例化縮放（1 = 真實尺寸）。")]
        public float trainScale = 1f;

        [Tooltip("車廂長度覆寫（0 = 自動量測）。")]
        public float carLengthOverride = 0f;

        [Tooltip("車廂之間額外空隙（公尺）。車距 = 車長 × 1.18 + 這個值。")]
        public float carGapExtra = 0.35f;

        [Tooltip("關掉沙盤原本的佔位車廂。")]
        public bool hideSandboxCars = true;

        [Header("玩家")]
        [Tooltip("玩家生在第幾節車廂（找不到 spawn player point 時才用）。")]
        public int carIndex = 2;

        [Tooltip("生成點名稱（prefab 裡原本的名字）。")]
        public string spawnPointName = "spawn player point";

        [Tooltip("找不到生成點時自己建一個的高度（區域座標）。")]
        public float spawnHeight = 0.2f;

        [Header("視角")]
        [Tooltip("切換車內第一人稱／沙盤地圖的按鍵。")]
        public KeyCode toggleViewKey = KeyCode.None;

        [Tooltip("一進沙盤就從車內第一人稱開始。")]
        public bool startInFirstPerson = true;

        [Header("车内渲染")]
        [Tooltip("同时产生实时阴影的最近车内点光源数量。灯光本身保持开启，前照灯不受此限制。设为 6 可恢复当前列车全部灯影。")]
        [Min(0)] public int cabinShadowLights = 1;
    }
}
