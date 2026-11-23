using System;
using System.Collections.Generic;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    public struct EventChainCardPose
    {
        public CardData card;
        public Rect screenRect;
        public bool hasPosition;
    }

    // A disposable visual copy of completed history; never rearranges the live table or cards.
    public sealed class EventChainFinishView : MonoBehaviour
    {
        readonly List<Transform> models=new List<Transform>();
        readonly List<RectTransform> proxies=new List<RectTransform>();
        readonly List<Vector2> starts=new List<Vector2>();
        readonly List<Vector2> sizes=new List<Vector2>();
        CardStageRenderer stage;
        RewardSummaryStyle style;
        Action done;
        float began;
        float rowSpan;
        public int CardCount=>models.Count;
        public float Age=>Time.unscaledTime-began;

        public static List<EventChainCardPose> Capture(StoryGraphView history,Func<string,CardData> lookup,EventTableView table)
        {
            var result=new List<EventChainCardPose>();int after=0;
            if(history==null)return result;
            void Add(string id)
            {
                if(string.IsNullOrEmpty(id))return;
                var card=lookup(id);if(!card)return;
                Rect rect=default;
                bool positioned=table && table.TryCaptureCardPosition(card,ref after,out rect);
                result.Add(new EventChainCardPose{card=card,screenRect=rect,hasPosition=positioned});
            }
            foreach(var step in history.History)
            {
                Add(step.CardId);
                if(step.Placements!=null)foreach(var played in step.Placements)Add(played.CardDataId);
            }
            return result;
        }

        public void Play(IReadOnlyList<EventChainCardPose> cards,RewardSummaryStyle config,Action completed)
        {
            style=config;done=completed;
            var canvas=gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=UISortingOrder.DragLayer+20;
            var scaler=gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var veil=new GameObject("收牌时拦截输入",typeof(RectTransform),typeof(Image));veil.transform.SetParent(transform,false);
            var r=(RectTransform)veil.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            veil.GetComponent<Image>().color=new Color(.03f,.06f,.09f,.8f);
            stage=CardStageRenderer.Create("[CardStage-ChainFinish]",(RectTransform)transform,true);
            Canvas.ForceUpdateCanvases();
            var root=(RectTransform)transform;
            rowSpan=Mathf.Min(1250,Mathf.Max(0,root.rect.width-180));
            float startPitch=Mathf.Min(190,rowSpan/Mathf.Max(1,cards.Count-1));
            for(int i=0;i<cards.Count;i++)
            {
                var item=cards[i];
                var prefab=item.card.ModelPrefab ? item.card.ModelPrefab : Resources.Load<GameObject>("Cards/Card_Placeholder");
                if(!prefab)continue;
                var model=Instantiate(prefab,stage.StageRoot,false).transform;stage.Track(model);models.Add(model);
                var proxy=new GameObject("经历牌 "+item.card.Id,typeof(RectTransform)).GetComponent<RectTransform>();proxy.SetParent(root,false);proxies.Add(proxy);
                Vector2 start=new Vector2((i-(cards.Count-1)*.5f)*startPitch,60),size=new Vector2(123,172);
                if(item.hasPosition)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(root,item.screenRect.center,null,out start);
                    size=item.screenRect.size/Mathf.Max(.01f,canvas.scaleFactor);
                    start.x=Mathf.Clamp(start.x,-root.rect.width*.55f,root.rect.width*.55f);
                }
                starts.Add(start);sizes.Add(size);
            }
            began=Time.unscaledTime;
            if(models.Count==0)Complete();
        }

        void Update()
        {
            if(!stage || models.Count==0)return;
            float gather=Mathf.SmoothStep(0,1,Mathf.Clamp01(Age/style.chainGatherSeconds));
            float pitch=Mathf.Min(185,rowSpan/Mathf.Max(1,models.Count-1));
            float sweep=Mathf.Min(style.chainSweepSeconds,.075f*Mathf.Max(0,models.Count-1));
            for(int i=0;i<models.Count;i++)
            {
                float delay=models.Count>1 ? sweep*i/(models.Count-1) : 0;
                float t=Mathf.Clamp01((Age-style.chainGatherSeconds-delay)/style.chainLiftSeconds);
                float lift=Mathf.Pow(t,2)*720 + Mathf.Sin(t*Mathf.PI)*35;
                var row=new Vector2((i-(models.Count-1)*.5f)*pitch,10);
                proxies[i].anchoredPosition=Vector2.Lerp(starts[i],row,gather)+Vector2.up*lift;
                proxies[i].sizeDelta=Vector2.Lerp(sizes[i],new Vector2(155,217),gather)*Mathf.Lerp(1,.65f,t);
                stage.Place(models[i],proxies[i],i);
                if(t>=1)models[i].gameObject.SetActive(false);
            }
            if(Age>=style.chainGatherSeconds+sweep+style.chainLiftSeconds)Complete();
        }
        void Complete(){var callback=done;done=null;callback?.Invoke();Destroy(gameObject);}
        void OnDestroy(){if(stage)Destroy(stage.gameObject);}
    }
}
