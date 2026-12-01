using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Debugging
{
    /// <summary>
    /// 临时调试入口：按 P 清空当前受控角色的饮水。
    /// TODO（临时）：验证饮水归零伤害和死亡流程后删除本文件。
    /// </summary>
    public sealed class SurvivalDebugHotkeys : MonoBehaviour
    {
        private static SurvivalDebugHotkeys _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[SurvivalDebugHotkeys]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SurvivalDebugHotkeys>();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.P)) return;

            var manager = GameManager.Instance;
            var character = manager != null ? manager.State.ControlledCharacter : null;
            if (character == null)
            {
                Debug.LogWarning("[SurvivalDebug] 没有受控角色，无法清空饮水。");
                return;
            }

            character.Hydration = 0f;
            GameEvents.RaiseCharacterChanged(character);
            Debug.Log($"[SurvivalDebug] 已清空 {character.DisplayName} 的饮水。");
        }
    }
}
