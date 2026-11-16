using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 一整列車的視覺配置。**你做的「整列車」prefab 指定在這裡，菜單 ①／⑤ 就用它**，
    /// 不再生成占位長方體。
    ///
    /// 為什麼是獨立資產而不是寫在場景裡：菜單 ⑤ 是「先刪掉舊的 [列车] 再重建」的冪等操作，
    /// 寫在場景元件上的 prefab 參考會被自己刪掉；寫成資產，每次重建都找得到。
    ///
    /// 契約（結構照 `Docs/列车-脚本与交接-2026-11-08.md` §2）：
    /// <code>
    /// prefab 根
    /// └─ Car_0 … Car_N        ← 一定要叫 Car_0、Car_1…（腳本靠名字收進 cars 陣列）
    ///    ├─ Body              ← 車體網格放這裡
    ///    ├─ Bogie_F           ← 前轉向架錨點（可省略，省略就不擺輪位）
    ///    └─ Bogie_R           ← 後轉向架錨點
    /// </code>
    /// 每節車的**局部 +Z 必須是車頭方向**，車根原點落在**軌面**（車體自己抬高）。
    /// </summary>
    [CreateAssetMenu(fileName = "TrainConsist", menuName = "Snowrail/列车/列车编组", order = 40)]
    public sealed class TrainConsist : ScriptableObject
    {
        [Tooltip("整列車 prefab。根下面要有 Car_0…Car_N，每節下面放 Body（車體）。留空 = 菜單仍生成占位長方體。")]
        public GameObject trainPrefab;

        [Tooltip("填了 prefab 但裡面找不到 Car_* 時：勾上 = 退回占位長方體（並在 Console 警告）；不勾 = 直接報錯不生成。")]
        public bool usePlaceholderWhenInvalid = false;

        [Tooltip("車與車之間的淨空（米）。0 = 自動（車長 × 18%，夾在 0.35~1.5）。\n"
                 + "菜單會把 carSpacing 設成「車長 + 淨空」，車廂還互插就把這個加大到 0.6~1.0 再點一次菜單。")]
        public float carGap = 0f;

        [Tooltip("車心到前/後轉向架的距離（米）。0 = 自動：照 prefab 的 Bogie_F–Bogie_R 量，\n"
                 + "量到的值不合理（不在車長 30%~55%）就用 0.48 × 車長。要手感就填死。")]
        public float bogieHalfOverride = 0f;

        // ── 過道（風擋）────────────────────────────────────────────
        [Tooltip("要不要在車廂之間自動生過道。關掉 = 列車照跑，只是兩節車之間是空的。")]
        public bool makeGangways = true;

        [Tooltip("過道 prefab（可留空）。留空 = 生一個長方體占位。\n"
                 + "契約：長度假設 1 公尺（沿局部 +Z），底邊在原點；腳本只會縮放它的 Z。")]
        public GameObject gangwayPrefab;

        [Tooltip("過道截面佔車體的比例（0~1）。占位長方體用：0.8 左右才看得到接縫，1 = 跟車一樣寬高。")]
        public float gangwayCrossShrink = 0.8f;

        [Tooltip("占位過道的寬度（米）—— 只在量不到車體斷面時當後備值。")]
        public float gangwayWidth = 0.9f;

        [Tooltip("占位過道的高度（米）—— 只在量不到車體斷面時當後備值。")]
        public float gangwayHeight = 1.9f;

        [Tooltip("過道兩端各插進車廂多少（米），用來蓋住接縫。")]
        public float gangwayTuck = 0.12f;

        [Tooltip("一條縫的兩個半截在中间重疊多少（米）。彎道越急、車越長要越大；0.3~0.5 對沙盤尺度夠用。")]
        public float gangwayOverlap = 0.3f;

        [Tooltip("兩端「橡膠套」各讓出多少長度（米）。這是程序生成的梯形皮，專門吃掉彎道的角度差。")]
        public float gangwaySleeveLength = 0.12f;

        [Tooltip("橡膠套的材質（可留空 → 自動生一個深色材質）。")]
        public Material gangwaySleeveMaterial;
    }
}
