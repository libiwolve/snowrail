using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    internal sealed partial class EventTableRenderer
    {
        CardData inspectedPublication;
        string inspectedContainer;

        void DrawContainer(CardContainerProfile profile, EventTableStepLayout layout, bool current)
        {
            var state = GameManager.Instance?.State;
            var storage = StoryCardContainer.Get(state?.Facilities, profile);
            if (storage == null) return;
            string owner = state.ControlledCharacterId;
            int columns = Mathf.Max(1, profile.TableColumns);
            int rows = Mathf.CeilToInt(profile.InitialItems.Length / (float)columns);
            var size = _view.SmallSize;
            float rowHeight = size.y + 48;
            Arrow(layout.CardRight, layout.SlotsX - 8, 0, null, _view.EdgeLit);
            bool active = current && !_view.IsFinished;
            for (int i = 0; i < profile.InitialItems.Length; i++)
            {
                var data = profile.InitialItems[i];
                if (!data) continue;
                var item = storage.Cards.FirstOrDefault(c => c.Data == data);
                float x = layout.SlotsX + i % columns * (size.x + _view.RowGap);
                float y = EventTableLayout.StackY(i / columns, rows, rowHeight);
                var rt = item != null ? CardProxy(data, x, y, size) : NewRect("EmptyPublication", size, x, y);
                var hit = rt.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = active;
                if (item == null)
                {
                    DashedRectGraphic.Attach(EventCardVisual.Child(rt, "Frame", Vector2.zero, Vector2.zero), _view.LabelColor);
                    EventCardVisual.Label(EventCardVisual.Child(rt, "Empty", new Vector2(8, 8), new Vector2(-8, -8)),
                        data.DisplayName + "\n\n已取走\n可从手牌拖回这里", 16, _view.LabelColor, TextAnchor.MiddleCenter);
                }
                if (!active) continue;
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.onClick.AddListener(() =>
                {
                    inspectedPublication = data;
                    inspectedContainer = profile.EventTableKey;
                    CardSfx.PlayClick(data);
                    if (data.Voice || !string.IsNullOrWhiteSpace(data.ReadingDialogue))
                        Snowrail.Exploration.ExpeditionDialogue.Current?.Replace(data.ReadingDialogue, data.Voice);
                    _view.Refresh();
                    FrameContainer(layout, profile, true);
                });
                var drop = rt.gameObject.AddComponent<HandCardDropZone>();
                drop.Configure(HandCardDropAction.Custom, Color.clear, _view.SlotHoverColor);
                drop.DropRequested += (view, action, _) =>
                {
                    string error = view?.Card?.Data != data ? "请放回对应刊物的位置。" :
                        StoryCardContainer.Return(storage, profile, owner, view.Card);
                    _view.Refresh();
                    _view.ShowContainerStatus(error ?? "已放回报刊架。");
                };
                ContainerButton(item != null ? "阅读" : "查看 / 放回", x, y - size.y * .5f - 18, size.x, () => button.onClick.Invoke());
            }

            if (!active || inspectedContainer != profile.EventTableKey || !inspectedPublication) return;
            var selected = inspectedPublication;
            float previewX = layout.SlotsX + columns * (size.x + _view.RowGap) + _view.Gap;
            CardProxy(selected, previewX, 0, _view.CardSize);
            var inStorage = storage.Cards.FirstOrDefault(c => c.Data == selected);
            var inHand = Services.Hand?.GetHandList(owner)?.FirstOrDefault(c => c.Data == selected && c.Zone == CardZone.Hand);
            if (inStorage != null || inHand != null)
                ContainerButton(inStorage != null ? "拿入手牌" : "放回报刊架", previewX, -_view.CardSize.y * .5f - 22,
                    _view.CardSize.x, () =>
                    {
                        string error = inStorage != null
                            ? CardContainerTransfer.Take(storage, null, owner, inStorage)
                            : StoryCardContainer.Return(storage, profile, owner, inHand);
                        if (error == null) CardSfx.PlayCollect(selected);
                        _view.Refresh();
                        _view.ShowContainerStatus(error ?? (inStorage != null ? "已拿入手牌。" : "已放回报刊架。"));
                    });
            ContainerButton("返回报刊架", previewX, -_view.CardSize.y * .5f - 62, _view.CardSize.x, () =>
            {
                inspectedPublication = null;
                _view.Refresh();
                FrameContainer(layout, profile, false);
            });
        }

        void ContainerButton(string text, float x, float y, float width, UnityEngine.Events.UnityAction action)
        {
            var rt = NewRect("PublicationButton", new Vector2(width, 32), x, y);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(.19f, .23f, .25f, .98f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            EventCardVisual.Label(EventCardVisual.Child(rt, "Text", Vector2.zero, Vector2.zero),
                text, 17, _view.LabelColor, TextAnchor.MiddleCenter);
        }

        void FrameContainer(EventTableStepLayout layout, CardContainerProfile profile, bool reading)
        {
            float width = Mathf.Max(1, profile.TableColumns) * (_view.SmallSize.x + _view.RowGap);
            float x = reading ? layout.SlotsX + width + _view.Gap : layout.SlotsX;
            int rows = Mathf.CeilToInt(profile.InitialItems.Length / (float)Mathf.Max(1, profile.TableColumns));
            float height = reading ? _view.CardSize.y + 100 : rows * (_view.SmallSize.y + 48);
            // Layout positions use a left-centre anchor; TablePanZoom expects local coordinates.
            var table = (RectTransform)_view.transform;
            var bounds = new Rect(table.rect.xMin + x, table.rect.center.y - height * .5f,
                reading ? _view.CardSize.x : width, height);
            _view.transform.parent.GetComponent<TablePanZoom>()?.Frame(bounds, _view.RevealMargin, true);
        }
    }
}
