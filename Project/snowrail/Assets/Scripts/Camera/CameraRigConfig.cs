using UnityEngine;

namespace Snowrail.CameraSystem
{
    /// <summary>
    /// 相機系統的設定資產：**先設定好，執行期由 `CameraModeSwitcher` 直接讀**。
    ///
    /// 為什麼要這個：相機系統是「執行期自動建立」的（`CameraModeSwitcher.EnsureInScene()`），
    /// 場景裡那顆物件沒有被存檔，所以你在 Inspector 調好的數字**不會**出現在下一次 Play。
    /// 把設定放進 `Resources/CameraRigConfig.asset`，執行期用 `Resources.Load` 讀，
    /// 就等於「先設定好、每次 Play 都套用同一組」。
    ///
    /// 讀取優先序：切換器上的欄位（Inspector 測試用）→ 這個資產 → 程式預設值。
    /// `EnsureInScene()` 建立時會載入資產並套用；也可以手動呼叫 `ApplyConfig()`。
    /// </summary>
    [CreateAssetMenu(fileName = "CameraRigConfig", menuName = "Snowrail/相機/相機設定", order = 55)]
    public sealed class CameraRigConfig : ScriptableObject
    {
        [Header("車外鏡頭（跟著列車）")]
        [Tooltip("以第幾節車為焦點（0 = Car_0）。")]
        public int focusCar = 2;

        [Tooltip("相機在列車後方的距離（公尺）。")]
        public float exteriorDistance = 18f;

        [Tooltip("相機離軌面的高度（公尺）。")]
        public float exteriorHeight = 18f;

        [Tooltip("左右偏移（公尺）。正 = 車頭方向的右側。")]
        public float exteriorSide = -12f;

        [Tooltip("勾 = 跟著列車朝向前後（追車）；不勾 = 固定世界方向（側面看列車跑）。")]
        public bool exteriorFollowHeading = false;

        [Tooltip("看向的高度（相對焦點車廂）。")]
        public float exteriorLookHeight = 1.5f;

        [Header("人物鏡頭")]
        [Tooltip("有眼睛點（CameraTarget）時優先第一人稱。")]
        public bool preferFirstPerson = true;

        [Tooltip("相機在角色後方的距離（公尺）。負 = 在角色前方往回看。")]
        public float characterDistance = -1f;

        [Tooltip("看向的高度（公尺）。0 = 直接看落點本身。")]
        public float characterLookHeight = 0f;

        [Tooltip("跟隨平滑（秒）。0 = 硬跟。")]
        public float characterSmooth = 0.06f;

        [Tooltip("避牆球半徑（公尺）。")]
        public float collisionRadius = 0.22f;

        [Tooltip("避牆要打哪些 layer。")]
        public LayerMask collisionMask = ~0;

        [Header("相機設定")]
        [Tooltip("人物鏡頭近裁面（公尺）。")]
        public float characterNearClip = 0.03f;

        [Tooltip("車外鏡頭近裁面（公尺）。")]
        public float exteriorNearClip = 0.3f;

        [Header("輸入（測試）")]
        [Tooltip("允許 Tab 切換。")]
        public bool allowHotkey = false;

        [Tooltip("切換鍵。")]
        public KeyCode toggleKey = KeyCode.None;
    }
}
