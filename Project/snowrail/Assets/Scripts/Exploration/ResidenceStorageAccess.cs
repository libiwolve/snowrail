using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;
using UnityEngine.UI;
namespace Snowrail.Exploration
{
    public sealed class ResidenceStorageAccess : MonoBehaviour
    {
        GameObject buttonRoot;
        void Start()
        {
            buttonRoot=new GameObject("住所置物架",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));buttonRoot.transform.SetParent(transform,false);
            var canvas=buttonRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=UISortingOrder.FacilityWindow;
            var scale=buttonRoot.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1920,1080);
            var b=new GameObject("暂存",typeof(RectTransform),typeof(Image),typeof(Button));b.transform.SetParent(buttonRoot.transform,false);
            var r=(RectTransform)b.transform;r.anchorMin=r.anchorMax=new Vector2(1,0);r.anchoredPosition=new Vector2(-145,350);r.sizeDelta=new Vector2(240,44);
            b.GetComponent<Image>().color=new Color(.2f,.24f,.22f,.96f);
            b.GetComponent<Button>().onClick.AddListener(()=>{
                var state=GameManager.Instance.State.Facilities.Residence;
                if(!InteractWindowHost.ShowContainer(state,"住所置物架"))
                    CardContainerWindow.Show(state,"住所置物架");
            });
            var text=new GameObject("文字",typeof(RectTransform),typeof(Text));text.transform.SetParent(b.transform,false);var tr=(RectTransform)text.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=tr.offsetMax=Vector2.zero;
            var t=text.GetComponent<Text>();t.text="住所置物架 · 暂存 / 取回";t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=18;t.alignment=TextAnchor.MiddleCenter;t.color=Color.white;t.raycastTarget=false;
        }
        void Update()
        {
            if(!buttonRoot)return;
            var exploration=GetComponent<ExplorationSystem>();var profile=ExpeditionContextSlot.Station?.Profile;
            buttonRoot.SetActive(profile && profile.unloadPortableCargoOnBoarding && exploration && exploration.CurrentNodeId=="A1");
        }
        void OnDestroy(){if(buttonRoot)Destroy(buttonRoot);}
    }
}
