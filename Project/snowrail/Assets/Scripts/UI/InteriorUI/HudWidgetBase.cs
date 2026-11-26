// =============================================================================
//  HudWidgetBase.cs —— 剖面 HUD 里「一个部件」的公共基类
//  归属：UI/Interior（表现层）。★ 只负责显示，不写任何玩法逻辑。
//
//  约定：部件挂成 InteriorHud 节点的子节点即可（层级多深都行），InteriorHud 会自动收集。
//  要加一个新部件：继承本类 → 实现 OnRefresh → 丢进 Canvas，**不用改 InteriorHud**。
//  加新数值（比如精神力）：先在 StatIconView 的 HudStatKind 里加一项，再写 case。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    public abstract class HudWidgetBase : MonoBehaviour
    {
        /// <summary>面板上现在有没有拿到角色数据。false 时部件应该显示占位（比如 "--"）。</summary>
        protected bool HasCharacter { get; private set; }

        /// <summary>当前绑定的角色，可能为空（开局还没建角）。</summary>
        [System.NonSerialized] private CharacterState _character;

        protected CharacterState Character
        {
            get => _character;
            private set => _character = value;
        }

        /// <summary>由 InteriorHud 调用：换了个角色（或第一次拿到角色）。</summary>
        public void Bind(CharacterState character)
        {
            Character = character;
            HasCharacter = character != null;
            OnBind(character);
            OnRefresh(character);
        }

        /// <summary>由 InteriorHud 调用：数据变了，重画一遍。</summary>
        public void Refresh(CharacterState character)
        {
            Character = character;
            HasCharacter = character != null;
            OnRefresh(character);
        }

        /// <summary>换角色时触发（例如"换人要把头像也换掉"）。默认什么都不做。</summary>
        protected virtual void OnBind(CharacterState character) { }

        /// <summary>★ 唯一要做的事：把 character 上的数字画到 UI 上。character 允许为空。</summary>
        protected abstract void OnRefresh(CharacterState character);
    }
}
