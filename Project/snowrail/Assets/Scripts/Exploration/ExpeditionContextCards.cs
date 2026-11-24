using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Same mesh, paper materials and renderer as hand cards; no playable CardInstance.
    public sealed class ExpeditionContextCards : MonoBehaviour
    {
        ExplorationSystem exploration;
        ExpeditionContextCardSettings settings;
        GameObject overlay;
        RectTransform locationProxy, weatherProxy;
        CardStageRenderer stage;
        Transform locationModel, weatherModel;
        ExpeditionRewardFeedback receipt;
        string node;
        WeatherType? lastWeather;
        float nextPoll;
        GameObject openingPlace;
        string openingTitle;
        bool locationExpanded, weatherExpanded;
        Text locationLabel, weatherLabel;

        public void SetOpeningPlace(GameObject prefab, string title)
        {
            openingPlace = prefab; openingTitle = title; node = null; PlaceTitle = "";
        }
        public string PlaceTitle { get; private set; } = "";
        public string WeatherTitle { get; private set; } = "";
        public bool Expanded => overlay && overlay.activeSelf && locationModel && locationExpanded;
        public bool WeatherExpanded => weatherExpanded;
        public bool HasModel => locationModel;
        public bool HasArtwork => locationModel;

        public void Bind(ExplorationSystem system, ExpeditionContextCardSettings config)
        {
            exploration=system;settings=config;
            locationExpanded=weatherExpanded=settings.startExpanded;
            overlay=new GameObject("地点与天气信息牌",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            overlay.transform.SetParent(transform,false);
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=UISortingOrder.UILayer+2;
            var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            locationProxy=Proxy("地点牌");weatherProxy=Proxy("天气牌");
            stage=CardStageRenderer.Create("[CardStage-Context]",(RectTransform)overlay.transform,true);
            locationLabel=MakeToggle(locationProxy,()=>locationExpanded=!locationExpanded);
            weatherLabel=MakeToggle(weatherProxy,()=>weatherExpanded=!weatherExpanded);
        }

        Text MakeToggle(RectTransform proxy,UnityEngine.Events.UnityAction action)
        {
            var hit=proxy.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var button=proxy.gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
            button.onClick.AddListener(action);
            var label=new GameObject("标签",typeof(RectTransform),typeof(Text));label.transform.SetParent(proxy,false);
            var r=(RectTransform)label.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=new Vector2(8,2);r.offsetMax=new Vector2(-8,-2);
            var text=label.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=21;text.alignment=TextAnchor.MiddleLeft;text.color=new Color(.94f,.9f,.78f);text.raycastTarget=false;
            return text;
        }

        void ApplyToggle(RectTransform proxy,Transform model,Text label,bool expanded,string title)
        {
            if(model && model.gameObject.activeSelf!=expanded){model.gameObject.SetActive(expanded);stage.SetDirty();}
            proxy.GetComponent<Image>().color=expanded?Color.clear:new Color(.12f,.15f,.17f,.94f);
            label.gameObject.SetActive(!expanded);label.text=title+" ▸";
        }

        RectTransform Proxy(string name)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(overlay.transform,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);
            return r;
        }

        void Update()
        {
            if(!overlay||!exploration)return;
            if(!receipt)receipt=GetComponent<ExpeditionRewardFeedback>();
            bool visible=exploration.IsExploring && !(receipt && receipt.IsPresenting);
            overlay.SetActive(visible);stage.gameObject.SetActive(visible);
            if(!visible)return;
            var state=GameManager.Instance?.State.World;if(state==null)return;
            if(Time.unscaledTime>=nextPoll)
            {
                nextPoll=Time.unscaledTime+.1f;
                if(node!=exploration.CurrentNodeId || string.IsNullOrEmpty(PlaceTitle))
                {
                    node=exploration.CurrentNodeId;
                    var place=settings.places.FirstOrDefault(p=>p.nodeId==node);
                    var actual=ExpeditionContextSlot.Station?.Profile.nodes.FirstOrDefault(p=>p.id==node);
                    PlaceTitle=openingPlace ? openingTitle : actual!=null?actual.label:"行进途中";
                    Replace(ref locationModel,openingPlace ? openingPlace : place?.modelPrefab,"地点 "+node);
                }
                if(lastWeather!=state.Weather)
                {
                    lastWeather=state.Weather;
                    var weather=settings.weather.FirstOrDefault(w=>w.type==state.Weather);
                    WeatherTitle=weather!=null?weather.title:state.Weather.ToString();
                    Replace(ref weatherModel,weather?.modelPrefab,"天气 "+WeatherTitle);
                }
            }
            float width=Mathf.Max(184,settings.cardWidth),height=width*715f/512;
            locationProxy.sizeDelta=new Vector2(width,locationExpanded?height:settings.collapsedHeight);
            weatherProxy.sizeDelta=new Vector2(width,weatherExpanded?height:settings.collapsedHeight);
            locationProxy.anchoredPosition=new Vector2(settings.leftMargin,-settings.topMargin);
            weatherProxy.anchoredPosition=locationProxy.anchoredPosition+Vector2.down*(locationProxy.sizeDelta.y+16);
            ApplyToggle(locationProxy,locationModel,locationLabel,locationExpanded,PlaceTitle);
            ApplyToggle(weatherProxy,weatherModel,weatherLabel,weatherExpanded,WeatherTitle);
            if(locationModel&&locationExpanded)stage.Place(locationModel,locationProxy,0);
            if(weatherModel&&weatherExpanded)stage.Place(weatherModel,weatherProxy,1);
        }

        void Replace(ref Transform model,GameObject prefab,string label)
        {
            if(model){stage.Untrack(model);Destroy(model.gameObject);model=null;}
            if(!prefab){Debug.LogWarning("[探险信息牌] 未配置卡牌模型："+label,this);return;}
            model=Instantiate(prefab,stage.StageRoot,false).transform;stage.Track(model);
        }
        void OnDisable(){if(overlay)overlay.SetActive(false);if(stage)stage.gameObject.SetActive(false);}
        void OnDestroy(){if(stage)Destroy(stage.gameObject);if(overlay)Destroy(overlay);}
    }
}
