using System.Linq;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>事件牌出现时提示玩家点击；维修开场事件不参与。</summary>
    public sealed class ExpeditionEventGuide : MonoBehaviour
    {
        private GameGuideDirector director;
        private EventPileView pile;
        private GuideRuntime guide;
        private string instanceId;

        private void Start()
        {
            director = GetComponent<GameGuideDirector>();
            TryBindPile();
        }

        private void Update()
        {
            if (pile == null) TryBindPile();
            if (guide != null && guide.IsOpen && guide.Target == null)
            {
                guide.CompleteSilently();
                guide.Close();
            }
        }

        private void TryBindPile()
        {
            pile = FindObjectOfType<EventPileView>(true);
            if (pile == null) return;
            pile.CardShown += OnCardShown;
            pile.CardOpened += OnCardOpened;
        }

        private void OnCardShown(string id, RectTransform rect)
        {
            if (RepairOpeningSession.Active || director == null || rect == null) return;
            var events = Snowrail.Events.EventSystem.Instance;
            var source = events?.ActiveEvents?
                .FirstOrDefault(e => e.InstanceId == id)?.SourceNodeId;
            if (!string.IsNullOrEmpty(source) &&
                source.IndexOf("repair-intro", System.StringComparison.Ordinal) >= 0) return;

            guide = director.Get("click-event");
            if (guide == null || guide.HasTriggered) return;
            instanceId = id;
            guide.Target = rect;
            guide.Trigger();
        }

        private void OnCardOpened(string id)
        {
            if (guide == null || id != instanceId) return;
            guide.CompleteSilently();
            guide.Close();
        }

        private void OnDestroy()
        {
            if (pile == null) return;
            pile.CardShown -= OnCardShown;
            pile.CardOpened -= OnCardOpened;
        }
    }
}
