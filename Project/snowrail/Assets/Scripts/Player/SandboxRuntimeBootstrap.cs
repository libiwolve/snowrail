using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Player;
using Snowrail.CameraSystem;

namespace Snowrail.Gameplay
{
    /// <summary>
    /// 進沙盤場景就自動把「相機系統」與「玩家」準備好 —— **不需要場景裡先放物件、也不必存檔**。
    ///
    /// 為什麼要這個：沙盤場景很大（存一次很貴），而 `[相机系统]` / `[玩家生成器]` 只是
    /// 執行期用來切相機、生玩家的「服務物件」。用 `RuntimeInitializeOnLoadMethod` 在場景載入後
    /// 自動建立，就不會出現「忘了放、或放了沒存到 → 按 Play 鏡頭不會跟」的情況。
    ///
    /// 它做的事跟 `GameStartFlow` 重疊，但兩者不衝突：
    ///   - 在編輯器裡直接 Play 沙盤 → 這支負責；
    ///   - 從別的場景按「開始遊戲」進來 → `GameStartFlow` 會先建好，這支看到已經有玩家就跳過。
    /// </summary>
    public static class SandboxRuntimeBootstrap
    {
        /// <summary>要自動準備的場景名稱。</summary>
        public const string SandboxSceneName = "SandboxMap";

        /// <summary>總開關（寫程式時可以關掉）。</summary>
        public static bool Enabled = true;

        /// <summary>進來時要不要順便生玩家。</summary>
        public static bool SpawnPlayerOnEnter = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryBoot(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryBoot(scene);
        }

        static void TryBoot(Scene scene)
        {
            if (!Enabled) return;
            if (scene.name != SandboxSceneName) return;

            // Runtime sandbox bridge creates its camera after the train is ready.

            // ★ 新沙盤（main 的版本）整個世界是執行期生成的，列車是 RegionAtlasJourney 建出來的，
            //   場景裡沒有 [列车]、也沒有 spawn player point。這種情況交給 SandboxTrainBridge 接，
            //   不要在這裡硬生（只會噴「找不到生成點」的警告）。
            if (Object.FindObjectOfType<Snowrail.Map.Regions.RegionAtlasJourney>() != null)
            {
                Debug.Log("[沙盤] 偵測到沙盤列車（RegionAtlasJourney）：玩家改由 SandboxTrainBridge 接到車廂上。");
                return;
            }

            CameraModeSwitcher.EnsureInScene();
            if (!SpawnPlayerOnEnter) return;

            PlayerSpawner spawner = PlayerSpawner.EnsureInScene();
            if (spawner.HasPlayer) return;

            GameObject player = spawner.SpawnPlayer();
            if (player == null)
                Debug.LogWarning("[沙盤] 自動準備玩家失敗（看上面 [玩家] 的警告）：場景裡有 [列车] 和 spawn player point 嗎？");
        }
    }
}
