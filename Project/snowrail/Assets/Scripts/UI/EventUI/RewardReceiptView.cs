using System;
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    // Displays a receipt of rewards already granted by Events. Never grants cards.
    public sealed class RewardReceiptView : MonoBehaviour
    {
        readonly List<Transform> models = new List<Transform>();
        readonly List<RectTransform> positions = new List<RectTransform>();
        readonly List<Graphic> halos = new List<Graphic>();
        readonly List<CanvasGroup> captions = new List<CanvasGroup>();
        IReadOnlyList<CardData> cards;
        RewardSummaryStyle style;
        CardStageRenderer stage;
        RectTransform panel;
        CanvasGroup panelGroup;
        Button confirm;
        Text confirmLabel, heading;
        Action closed;
        float began, dismissed = -1;
        int page;
        const int PageSize=4;
        public bool IsFlying => dismissed>=0;
        public int VisibleCards => models.Count;

        public void Show(string location, IReadOnlyList<CardData> rewards, RewardSummaryStyle config, Action onClosed)
        {
            cards=rewards; style=config; closed=onClosed;
            var canvas=gameObject.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=UISortingOrder.DragLayer+20;
            var scaler=gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var veil=Image("阅读收获时拦截地图点击",(RectTransform)transform,new Color(.015f,.025f,.04f,.72f));
            veil.rectTransform.anchorMin=Vector2.zero;veil.rectTransform.anchorMax=Vector2.one;
            veil.rectTransform.offsetMin=veil.rectTransform.offsetMax=Vector2.zero;
            veil.raycastTarget=true;
            var bg=Image("收获面板",(RectTransform)transform,style.panel); panel=bg.rectTransform;
            panel.sizeDelta=new Vector2(1240,690);
            panelGroup=panel.gameObject.AddComponent<CanvasGroup>();
            var rule=Image("金线",panel,style.gold);rule.rectTransform.sizeDelta=new Vector2(1100,2);rule.rectTransform.anchoredPosition=new Vector2(0,255);
            heading=Label(panel,"调查告一段落 · "+location,29,new Vector2(0,296),new Vector2(1120,52));
            Label(panel,rewards.Count>0 ? "本次收获" : "本次调查完成",38,new Vector2(0,210),new Vector2(1000,60));
            Label(panel,rewards.Count>0 ? "已收入手牌 · 共 "+rewards.Count+" 张" : "这次没有带走物品。你仍可继续探索其他地点。",22,new Vector2(0,157),new Vector2(1100,45));
            stage=CardStageRenderer.Create("[CardStage-Receipt]",(RectTransform)transform,true);
            var button=Image("继续探索",panel,style.gold);button.raycastTarget=true;
            button.rectTransform.anchoredPosition=new Vector2(0,-278);button.rectTransform.sizeDelta=new Vector2(360,58);
            confirm=button.gameObject.AddComponent<Button>();confirm.targetGraphic=button;
            confirm.onClick.AddListener(Confirm);
            confirmLabel=Label(button.rectTransform,"收好，继续探索",24,Vector2.zero,new Vector2(350,54));
            confirmLabel.color=style.panel;
            ShowPage();
        }

        static Image Image(string name,RectTransform parent,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }
        Text Label(RectTransform parent,string text,int size,Vector2 position,Vector2 dimensions)
        {
            var go=new GameObject("文字",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.anchoredPosition=position;rect.sizeDelta=dimensions;
            var label=go.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text=text;label.fontSize=size;label.alignment=TextAnchor.MiddleCenter;label.color=style.ink;label.raycastTarget=false;return label;
        }

        void ShowPage()
        {
            foreach(var model in models)if(model){stage.Untrack(model);Destroy(model.gameObject);}
            foreach(var pos in positions)if(pos)Destroy(pos.gameObject);
            foreach(var halo in halos)if(halo)Destroy(halo.gameObject);
            foreach(var text in captions)if(text)Destroy(text.gameObject);
            models.Clear();positions.Clear();halos.Clear();captions.Clear();
            int start=page*PageSize, count=Mathf.Min(PageSize,cards.Count-start);
            for(int i=0;i<count;i++)
            {
                var data=cards[start+i];
                var pos=new GameObject("收获卡位置",typeof(RectTransform)).GetComponent<RectTransform>();pos.SetParent(panel,false);positions.Add(pos);
                var haloGo=new GameObject("收获金光",typeof(RectTransform),typeof(RewardHaloGraphic));haloGo.transform.SetParent(panel,false);
                var halo=haloGo.GetComponent<RewardHaloGraphic>();halo.raycastTarget=false;halos.Add(halo);
                var prefab=data.ModelPrefab ? data.ModelPrefab : Resources.Load<GameObject>("Cards/Card_Placeholder");
                Transform model=prefab ? Instantiate(prefab,stage.StageRoot,false).transform : null;
                if(model)stage.Track(model);models.Add(model);
                var name=Label(panel,data.DisplayName,21,Vector2.zero,new Vector2(245,60));
                captions.Add(name.gameObject.AddComponent<CanvasGroup>());
            }
            confirm.transform.SetAsLastSibling();
            confirmLabel.text=start+count<cards.Count ? "查看其余收获" : cards.Count>0 ? "收好，继续探索" : "继续探索";
            began=Time.unscaledTime;
        }

        public void Confirm()
        {
            if(!confirm || !confirm.interactable || IsFlying)return;
            if((page+1)*PageSize<cards.Count){page++;ShowPage();return;}
            dismissed=Time.unscaledTime;confirm.interactable=false;
        }

        void Update()
        {
            if(!stage)return;
            float age=Time.unscaledTime-began;
            float fly=IsFlying ? Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-dismissed)/style.flySeconds)) : 0;
            confirm.interactable=!IsFlying && age>=Mathf.Max(.4f,(positions.Count-1)*style.cardInterval+style.revealSeconds);
            Vector2 target=new Vector2(-770,-400);
            var hand=HandCardHud.Instance;
            var parentCanvas=hand ? hand.GetComponentInParent<Canvas>() : null;
            var toggle=parentCanvas ? parentCanvas.GetComponentInChildren<HandPanelToggleView>(true) : null;
            if(toggle)RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,toggle.transform.position,null,out target);
            for(int i=0;i<positions.Count;i++)
            {
                float t=Mathf.Clamp01((age-i*style.cardInterval)/style.revealSeconds);
                float pop=1+Mathf.Pow(1-t,3)*(2.2f*(t-1)+1.2f);
                var p=new Vector2((i-(positions.Count-1)*.5f)*268,-28);
                positions[i].anchoredPosition=Vector2.Lerp(p+Vector2.down*(1-t)*35,target,fly);
                positions[i].sizeDelta=new Vector2(224,314)*Mathf.Max(.01f,pop)*Mathf.Lerp(1,.14f,fly);
                if(models[i])stage.Place(models[i],positions[i],i);
                var h=(RectTransform)halos[i].transform;h.anchoredPosition=p;h.sizeDelta=new Vector2(500,540);
                h.localRotation=Quaternion.Euler(0,0,age*12+i*33);
                var color=style.gold;color.a=.68f*t*(1-fly)*( .85f+.15f*Mathf.Sin(age*3+i));halos[i].color=color;
                ((RectTransform)captions[i].transform).anchoredPosition=p+Vector2.down*190;captions[i].alpha=t*(1-fly);
            }
            stage.Surface.color=new Color(1,1,1,1-fly);
            panelGroup.alpha=1-fly;
            if(IsFlying && Time.unscaledTime-dismissed>=style.flySeconds)
            {
                var callback=closed;closed=null;callback?.Invoke();Destroy(gameObject);
            }
        }
        void OnDestroy(){if(stage)Destroy(stage.gameObject);}
    }
}
