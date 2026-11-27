// =============================================================================
//  InteriorHud.cs —— 剖面场景（Interior）HUD 的根节点
//  归属：UI/Interior（表现层）。
//
//  干什么（只有三件）：
//    1. 自动收集挂在自己下面的所有 HudWidgetBase（层级多深都行）；
//    2. 订阅 GameEvents.CharacterChanged / SceneChanged，数据一变就把部件重画一遍；
//    3. 决定"现在显示谁的状态"（_characterId 留空 = 跟随玩家当前操控的角色）。
//  不干什么：**不算任何数值、不写玩法规则、不碰别人的系统**。
//
//  为什么不用 Update 里轮询 GameState：架构四原则第 3 条 —— 状态变了发事件、UI 订阅。
//  用法：挂在"状态图标那一坨的父节点"上即可（例如 Canvas 下的 StatusPanel），
//        不需要额外套一层空容器 —— 本组件收集的是"自己（含子节点）身上的 HudWidgetBase"。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class InteriorHud : MonoBehaviour
    {
        [Header("显示谁的状态")]
        [Tooltip("角色 id。留空 = 跟随 GameState.ControlledCharacter（玩家当前操控的角色）。")]
        [SerializeField] private string _characterId = "";

        [Header("调试")]
        [Tooltip("每帧重画一次（只在对位置/调样式时用，正式跑请关掉）。")]
        [SerializeField] private bool _forceRefreshEveryFrame = false;

        private HudWidgetBase[] _widgets = new HudWidgetBase[0];
        [System.NonSerialized] private CharacterState _boundCharacter;
        private bool _warnedMissingId;

        /// <summary>当前 HUD 显示的角色，可能为空（开局还没建角）。</summary>
        public CharacterState BoundCharacter => _boundCharacter;

        private void OnEnable()
        {
            _widgets = GetComponentsInChildren<HudWidgetBase>(true);
            _boundCharacter = null;
            _warnedMissingId = false;

            // ★ 订阅放在 OnEnable：GameEvents.ClearAll() 会把订阅清空（切场景/重进 Play 时），
            //   所以每次面板被启用都重新订阅一次。
            GameEvents.CharacterChanged += OnCharacterChanged;
            GameEvents.SceneChanged += OnSceneChanged;

            RefreshAll();
        }

        private void OnDisable()
        {
            GameEvents.CharacterChanged -= OnCharacterChanged;
            GameEvents.SceneChanged -= OnSceneChanged;
        }

        private void Update()
        {
            if (_forceRefreshEveryFrame) RefreshAll();
        }

        /// <summary>重画所有部件（数据变了、或只想手动刷一下时调）。</summary>
        public void RefreshAll()
        {
            var character = ResolveCharacter();
            bool rebind = !ReferenceEquals(character, _boundCharacter);
            _boundCharacter = character;

            foreach (var widget in _widgets)
            {
                if (widget == null) continue;
                if (rebind) widget.Bind(character);
                else widget.Refresh(character);
            }
        }

        /// <summary>换人（例：剖面里点了另一个人）。传空 = 回到"跟随玩家当前操控的角色"。</summary>
        public void ShowCharacter(string characterId)
        {
            _characterId = characterId;
            _warnedMissingId = false;
            RefreshAll();
        }

        private void OnCharacterChanged(CharacterState changed)
        {
            // 只关心"我在显示的那个人"变了。别人变了不重画（省一点，也少踩无谓的刷新）。
            if (changed == null) { RefreshAll(); return; }
            if (ReferenceEquals(changed, _boundCharacter) || _boundCharacter == null) RefreshAll();
        }

        private void OnSceneChanged(GameSceneId from, GameSceneId to) => RefreshAll();

        private CharacterState ResolveCharacter()
        {
            var state = GameManager.Instance != null ? GameManager.Instance.State : null;
            if (state == null || state.Characters == null || state.Characters.Count == 0)
                return null;   // 开局没有角色：部件会显示占位，不是错误

            // 留空 = 跟随玩家当前操控的角色（GameState.ControlledCharacterId）
            if (string.IsNullOrEmpty(_characterId))
                return state.ControlledCharacter;

            var found = state.Characters.Get(_characterId);
            if (found != null) return found;

            if (!_warnedMissingId)
            {
                _warnedMissingId = true;   // 只报一次，别每帧刷屏
                Debug.LogWarning($"[InteriorHud] 名册里找不到角色 '{_characterId}'，" +
                                 "先退回跟随玩家当前操控的角色。检查一下 Inspector 里填的 id。");
            }

            return state.ControlledCharacter;
        }

        [ContextMenu("手动刷新一次")]
        private void DebugRefresh() => RefreshAll();
    }
}
