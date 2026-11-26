using System;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.UI
{
    /// <summary>当前只做空窗口：标题 + 右上角关闭按钮。</summary>
    public sealed class FacilityWindowShellView : FacilityWindowView
    {
        public Text TitleText;
        public Button CloseButton;

        public event Action CloseRequested;
        private bool _bound;

        private void Awake() => EnsureBound();

        public void EnsureBound()
        {
            if (_bound) return;
            _bound = true;
            if (CloseButton != null)
                CloseButton.onClick.AddListener(() => CloseRequested?.Invoke());
        }

        public override void Bind(FacilityState state, IFacilitySystem facilities)
        {
            EnsureBound();
            if (TitleText != null && state != null)
            {
                switch (state.Kind)
                {
                    case FacilityKind.Warehouse: TitleText.text = "仓库"; break;
                    case FacilityKind.Workbench: TitleText.text = "工作台"; break;
                    case FacilityKind.Stove: TitleText.text = "火炉"; break;
                    default: TitleText.text = state.FacilityId; break;
                }
            }
        }

        /// <summary>容器窗口没有 FacilityState，只设置标题。</summary>
        public void BindContainer(string title)
        {
            EnsureBound();
            if (TitleText != null)
                TitleText.text = string.IsNullOrWhiteSpace(title) ? "随身物品" : title;
        }
    }
}
