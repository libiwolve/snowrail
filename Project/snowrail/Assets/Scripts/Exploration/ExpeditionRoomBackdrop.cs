using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Story-owned presentation. The event table and hand keep their existing input layers.
    public sealed class ExpeditionRoomBackdrop : MonoBehaviour
    {
        GameObject panel;
        RawImage image;
        string shown;
        void LateUpdate()
        {
            var events = Snowrail.Events.EventSystem.Instance;
            var table = FindObjectOfType<EventTableView>();
            string path = table && events ? events.RoomBackdrop(table.ShownInstanceId) : null;
            if (string.IsNullOrEmpty(path)) { if(panel) panel.SetActive(false); return; }
            if (!panel)
            {
                panel = new GameObject("事件室内背景", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                panel.transform.SetParent(transform, false);
                var canvas = panel.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = UISortingOrder.UILayer - 1;
                var child = new GameObject("背景", typeof(RectTransform), typeof(RawImage));
                child.transform.SetParent(panel.transform, false);
                var rect = (RectTransform)child.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                image = child.GetComponent<RawImage>(); image.raycastTarget = false;
                image.color = new Color(.55f,.55f,.55f,1);
            }
            if (shown != path)
            {
                shown = path; image.texture = Resources.Load<Texture2D>(path);
                if(!image.texture) Debug.LogError("剧情室内背景不存在：" + path);
            }
            panel.SetActive(image.texture);
        }
        void OnDisable() { if(panel) panel.SetActive(false); }
        void OnDestroy() { if(panel) Destroy(panel); }
    }
}
