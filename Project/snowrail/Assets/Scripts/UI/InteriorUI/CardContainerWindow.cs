using Snowrail.Core;
using Snowrail.Cards;
using UnityEngine;
using UnityEngine.UI;
namespace Snowrail.UI
{
    public sealed class CardContainerWindow : MonoBehaviour
    {
        static CardContainerWindow current;
        public static bool IsOpen => current != null && current.isActiveAndEnabled;
        WarehouseState state; CardInstance bag; string owner,title;
        Text heading, message; float messageUntil;
        public static void Show(WarehouseState storage, string title, CardInstance bag=null)
        {
            if(current) Destroy(current.gameObject);
            var go=new GameObject("随身物品窗口",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            current=go.AddComponent<CardContainerWindow>();current.state=storage;current.title=title;current.bag=bag;
            current.owner=GameManager.Instance.State.ControlledCharacterId;current.Build();
        }
        void Build()
        {
            var c=GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=UISortingOrder.FacilityWindow;
            var scale=GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.5f;
            var panel=Rect("Panel",transform);panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);panel.sizeDelta=new Vector2(740,570);panel.anchoredPosition=new Vector2(300,180);
            panel.gameObject.AddComponent<Image>().color=new Color(.12f,.14f,.16f,.98f);
            heading=Text("Title",panel,new Vector2(0,1),new Vector2(1,1),new Vector2(20,-52),new Vector2(-85,-8),24);
            var close=Rect("Close",panel);close.anchorMin=close.anchorMax=Vector2.one;close.pivot=Vector2.one;close.sizeDelta=new Vector2(65,44);close.anchoredPosition=new Vector2(-8,-8);
            close.gameObject.AddComponent<Image>().color=new Color(.3f,.3f,.3f);close.gameObject.AddComponent<Button>().onClick.AddListener(()=>Destroy(gameObject));
            var label=Text("Label",close,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,22);label.text="关闭";
            var body=Rect("BodyArea",panel);body.anchorMin=Vector2.zero;body.anchorMax=Vector2.one;body.offsetMin=new Vector2(16,50);body.offsetMax=new Vector2(-16,-65);
            var view=Rect("Grid",body).gameObject.AddComponent<WarehouseWindowView>();
            view.BindContainer(state,card=>CardContainerTransfer.Store(state,bag,owner,card),card=>CardContainerTransfer.Take(state,bag,owner,card),Report);
            message=Text("Status",panel,Vector2.zero,new Vector2(1,0),new Vector2(16,5),new Vector2(-16,47),18);
            Report("拖动物品存入或取出；包内物品不占手牌容量。");
        }
        public void Report(string text){message.text=text;messageUntil=Time.unscaledTime+5;}
        void Update()
        {
            if(Input.GetKeyDown(KeyCode.Escape)){Destroy(gameObject);return;}
            if(Services.Director?.IsTransitioning==true || (bag!=null && Services.Hand?.GetHandList(owner)?.Contains(bag)!=true)) {Destroy(gameObject);return;}
            if(bag==null && state==GameManager.Instance?.State?.Facilities?.Residence &&
                (Services.Exploration as Snowrail.Exploration.ExplorationSystem)?.CurrentNodeId!="A1")
            {Destroy(gameObject);return;}
            heading.text=title+"   "+state.Cards.Count+"/"+(state.Capacity>0?state.Capacity.ToString():"不限");
            if(Time.unscaledTime>messageUntil)message.text="拖入存放 · 拖回手牌取出";
        }
        void OnDestroy(){if(current==this)current=null;}
        static RectTransform Rect(string name,Transform parent){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        static Text Text(string name,Transform parent,Vector2 min,Vector2 max,Vector2 low,Vector2 high,int size)
        {var r=Rect(name,parent);r.anchorMin=min;r.anchorMax=max;r.offsetMin=low;r.offsetMax=high;var t=r.gameObject.AddComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=size;t.color=Color.white;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;return t;}
    }
}
