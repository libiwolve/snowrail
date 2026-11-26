using Snowrail.Core;
using Snowrail.Cards;
using UnityEngine;
using UnityEngine.UI;
namespace Snowrail.UI
{
    public sealed class HandCapacityView : MonoBehaviour
    {
        Text label;
        void Start()
        {
            var go=new GameObject("手牌容量",typeof(RectTransform),typeof(Text));
            go.transform.SetParent(HandCardHud.Instance.Panel,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=new Vector2(1,1);r.pivot=new Vector2(1,0);
            r.anchoredPosition=new Vector2(-12,10);r.sizeDelta=new Vector2(280,32);
            label=go.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=22;label.alignment=TextAnchor.MiddleRight;label.raycastTarget=false;
        }
        void Update()
        {
            var state=GameManager.Instance?.State;var system=HandCardSystem.Instance;if(!label||state==null||!system)return;
            int count=system.GetHandList(state.ControlledCharacterId)?.Count??0,capacity=system.Capacity(state.ControlledCharacterId);
            label.text=$"手牌 {count}/{capacity}  ·  行动牌不计";label.color=count>=capacity?new Color(1,.65f,.35f):new Color(.95f,.92f,.82f);
        }
    }
}
