using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Informational only. No card instances, random rolls, survival effects or input targets.
    public sealed class ExpeditionContextCards : MonoBehaviour
    {
        ExplorationSystem exploration;
        ExpeditionContextCardSettings settings;
        ExpeditionContextCardSettings.Place place;
        GameObject overlay;
        RectTransform locationPanel,weatherPanel,proxy;
        Text placeTitle,description,weatherTitle,weatherDescription;
        ExpeditionWeatherSymbol weatherSymbol;
        Image weatherArtwork;
        RawImage placeArtwork;
        CanvasGroup detail,weatherDetail;
        CardStageRenderer stage;
        Transform model;
        string node;
        WeatherType? lastWeather;
        float placeUntil,weatherUntil,nextPoll,slide,weatherSlide;
        EventTableWindowView table;
        ExpeditionRewardFeedback receipt;
        public string PlaceTitle=>placeTitle ? placeTitle.text : "";
        public string WeatherTitle=>weatherTitle ? weatherTitle.text : "";
        public bool Expanded {get;private set;}
        public bool HasModel=>model;
        public bool HasArtwork=>model || (placeArtwork && placeArtwork.texture);

        public void Bind(ExplorationSystem system,ExpeditionContextCardSettings config)
        {
            exploration=system;settings=config;
            overlay=new GameObject("地点与天气牌签",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            overlay.transform.SetParent(transform,false);
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=UISortingOrder.UILayer+2;
            var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            locationPanel=Panel("地点",new Vector2(108,35),new Vector2(184,370));
            placeTitle=Label(locationPanel,new Vector2(0,155),new Vector2(174,42),24);
            description=Label(locationPanel,new Vector2(0,-143),new Vector2(164,70),18);
            proxy=new GameObject("地点卡位置",typeof(RectTransform)).GetComponent<RectTransform>();proxy.SetParent(locationPanel,false);
            proxy.sizeDelta=new Vector2(162,227);proxy.anchoredPosition=new Vector2(0,4);
            detail=description.gameObject.AddComponent<CanvasGroup>();
            var illustration=new GameObject("地点插画",typeof(RectTransform),typeof(RawImage));illustration.transform.SetParent(locationPanel,false);
            placeArtwork=illustration.GetComponent<RawImage>();placeArtwork.raycastTarget=false;placeArtwork.enabled=false;
            weatherPanel=Panel("天气",new Vector2(108,-215),new Vector2(184,116));
            weatherTitle=Label(weatherPanel,new Vector2(0,27),new Vector2(174,40),21);
            weatherDescription=Label(weatherPanel,new Vector2(0,-25),new Vector2(164,62),17);
            weatherDetail=weatherDescription.gameObject.AddComponent<CanvasGroup>();
            var symbol=new GameObject("天气图标",typeof(RectTransform),typeof(ExpeditionWeatherSymbol));symbol.transform.SetParent(weatherPanel,false);
            weatherSymbol=symbol.GetComponent<ExpeditionWeatherSymbol>();weatherSymbol.color=settings.ink;weatherSymbol.raycastTarget=false;
            var artwork=new GameObject("天气插画",typeof(RectTransform),typeof(Image));artwork.transform.SetParent(weatherPanel,false);
            weatherArtwork=artwork.GetComponent<Image>();weatherArtwork.preserveAspect=true;weatherArtwork.raycastTarget=false;
        }

        RectTransform Panel(string name,Vector2 pos,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(overlay.transform,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.anchoredPosition=pos;r.sizeDelta=size;
            var bg=go.GetComponent<Image>();bg.color=settings.paper;bg.raycastTarget=false;return r;
        }
        Text Label(RectTransform parent,Vector2 pos,Vector2 size,int fontSize)
        {
            var go=new GameObject("文字",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var r=(RectTransform)go.transform;r.anchoredPosition=pos;r.sizeDelta=size;
            var t=go.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=fontSize;
            t.color=settings.ink;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;return t;
        }

        void Update()
        {
            if(!overlay || !exploration)return;
            if(!receipt)receipt=GetComponent<ExpeditionRewardFeedback>();
            bool visible=exploration.IsExploring && !(receipt && receipt.IsPresenting);
            overlay.SetActive(visible);
            if(!visible){SetArtworkVisible(false);return;}
            var state=GameManager.Instance?.State.World;if(state==null)return;
            if(Time.unscaledTime>=nextPoll)
            {
                nextPoll=Time.unscaledTime+.1f;
                if(node!=exploration.CurrentNodeId || placeTitle.text.Length==0)ChangePlace(exploration.CurrentNodeId);
                if(!HasArtwork && place!=null && !string.IsNullOrEmpty(place.cardId))LoadArtwork();
                if(lastWeather!=state.Weather){lastWeather=state.Weather;weatherUntil=Time.unscaledTime+settings.expandSeconds;}
                var weather=settings.weather.FirstOrDefault(w=>w.type==state.Weather);
                weatherTitle.text=(place!=null && place.interior && table && table.isActiveAndEnabled ? "窗外 · " : "天气 · ")+(weather!=null ? weather.title : state.Weather.ToString());
                weatherDescription.text=weather!=null ? weather.description : "";
                weatherSymbol.SetWeather(state.Weather);
                weatherArtwork.sprite=weather!=null ? weather.artwork : null;
                weatherArtwork.enabled=weatherArtwork.sprite;
                weatherSymbol.enabled=!weatherArtwork.sprite;
            }
            if(!table)table=FindObjectOfType<EventTableWindowView>(true);
            Expanded=place!=null && (Time.unscaledTime<placeUntil || (table && table.isActiveAndEnabled));
            slide=Mathf.MoveTowards(slide,Expanded?1:0,Time.unscaledDeltaTime*4);
            bool illustrated=placeArtwork.texture;
            float height=Mathf.Lerp(52,illustrated?250:model?370:132,slide);
            locationPanel.sizeDelta=new Vector2(184,height);
            locationPanel.anchoredPosition=new Vector2(108,220-height*.5f);
            ((RectTransform)placeTitle.transform).anchoredPosition=new Vector2(0,(height*.5f-30)*slide);
            ((RectTransform)description.transform).anchoredPosition=new Vector2(0,illustrated?-82:model?-143:-22);
            detail.alpha=slide;
            description.gameObject.SetActive(slide>.01f);
            bool showArtwork=HasArtwork && slide>.01f;
            SetArtworkVisible(showArtwork);
            if(showArtwork && model){proxy.sizeDelta=new Vector2(162,227)*Mathf.Max(.01f,slide);stage.Place(model,proxy,0);}
            if(illustrated)
            {
                float aspect=(float)placeArtwork.texture.width/placeArtwork.texture.height;
                var size=aspect>1.5f ? new Vector2(162,162/aspect) : new Vector2(108*aspect,108);
                placeArtwork.rectTransform.sizeDelta=size*slide;
                placeArtwork.rectTransform.anchoredPosition=new Vector2(0,12);
                placeArtwork.color=new Color(1,1,1,slide);
            }
            bool expandedWeather=Time.unscaledTime<weatherUntil;
            weatherSlide=Mathf.MoveTowards(weatherSlide,expandedWeather?1:0,Time.unscaledDeltaTime*4);
            float weatherBlend=Mathf.SmoothStep(0,1,weatherSlide);
            weatherPanel.sizeDelta=new Vector2(184,Mathf.Lerp(46,166,weatherBlend));
            // Keep the top edge below the location card in both compact and expanded states.
            weatherPanel.anchoredPosition=new Vector2(108,locationPanel.anchoredPosition.y-locationPanel.sizeDelta.y*.5f-12-weatherPanel.sizeDelta.y*.5f);
            var titleRect=(RectTransform)weatherTitle.transform;
            titleRect.anchoredPosition=Vector2.Lerp(new Vector2(17,0),new Vector2(0,56),weatherBlend);
            float titleScale=Mathf.Lerp(1,21f/18f,weatherBlend);
            titleRect.localScale=Vector3.one*titleScale;
            titleRect.sizeDelta=new Vector2(Mathf.Lerp(146,174,weatherBlend)/titleScale,40);
            weatherTitle.fontSize=18;
            ((RectTransform)weatherDescription.transform).anchoredPosition=new Vector2(0,-53);
            ((RectTransform)weatherDescription.transform).sizeDelta=new Vector2(164,52);
            var symbolSize=Vector2.Lerp(new Vector2(29,29),new Vector2(124,56),weatherBlend);
            var symbolPosition=Vector2.Lerp(new Vector2(-68,0),new Vector2(0,9),weatherBlend);
            weatherSymbol.rectTransform.sizeDelta=weatherArtwork.rectTransform.sizeDelta=symbolSize;
            weatherSymbol.rectTransform.anchoredPosition=weatherArtwork.rectTransform.anchoredPosition=symbolPosition;
            // Details appear only once their space is open, and fade before it folds away.
            weatherDetail.alpha=Mathf.InverseLerp(.85f,1,weatherBlend);
            weatherDescription.gameObject.SetActive(weatherDetail.alpha>0);
        }

        void ChangePlace(string current)
        {
            node=current;place=settings.places.FirstOrDefault(p=>p.nodeId==current);
            var actual=ExpeditionContextSlot.Station?.Profile.nodes.FirstOrDefault(n=>n.id==current);
            placeTitle.text=actual!=null ? actual.label : "行进途中";
            description.text=place!=null ? place.description : "";
            if(model){stage.Untrack(model);Destroy(model.gameObject);model=null;}
            placeArtwork.texture=null;
            LoadArtwork();
            placeUntil=Time.unscaledTime+settings.expandSeconds;
        }
        void LoadArtwork()
        {
            if(place!=null && place.artwork){placeArtwork.texture=place.artwork;return;}
            if(place==null || string.IsNullOrEmpty(place.cardId))return;
            var card=Snowrail.Events.EventSystem.Instance?.LookupCard(place.cardId);
            if(card && card.ModelPrefab)
            {
                if(!stage)stage=CardStageRenderer.Create("[CardStage-PlaceContext]",(RectTransform)overlay.transform,true);
                model=Instantiate(card.ModelPrefab,stage.StageRoot,false).transform;stage.Track(model);
            }
        }
        void SetArtworkVisible(bool visible)
        {
            if(placeArtwork)placeArtwork.enabled=visible && placeArtwork.texture;
            if(!stage)return;
            visible=visible && model;
            // The render surface lives under the overlay; the camera lives in a separate root.
            // Hide both so a cached card image cannot remain when collapsing or leaving a place.
            stage.Surface.enabled=visible;
            if(stage.gameObject.activeSelf!=visible)
            {
                stage.gameObject.SetActive(visible);
                if(visible)stage.SetDirty();
            }
            if(model)model.gameObject.SetActive(visible);
        }
        void OnDisable(){if(overlay)overlay.SetActive(false);if(stage)stage.gameObject.SetActive(false);}
        void OnEnable(){if(stage)stage.gameObject.SetActive(true);}
        void OnDestroy(){if(stage)Destroy(stage.gameObject);if(overlay)Destroy(overlay);}
    }
}
