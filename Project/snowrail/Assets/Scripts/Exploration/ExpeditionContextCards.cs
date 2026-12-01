using System.Collections.Generic;
using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 站点数据绑定器：读取当前节点和天气，驱动 UiRoot 下的 ContextCardsView。
    /// 不再创建 Canvas，也不负责卡牌布局。
    /// </summary>
    public sealed class ExpeditionContextCards : MonoBehaviour
    {
        ExplorationSystem exploration;
        ExpeditionContextCardSettings settings;
        ContextCardsView view;
        ExpeditionRewardFeedback receipt;
        string node;
        WeatherType? lastWeather;
        float nextPoll;
        GameObject openingPlace;
        string openingTitle;
        GameObject shownPlace;
        string shownWeather;
        SurvivalProfile survival;
        public string PlaceTitle { get; private set; } = "";
        public string WeatherTitle { get; private set; } = "";
        public bool Expanded => view != null && view.gameObject.activeSelf;
        public bool WeatherExpanded => false;
        public bool HasModel => view != null;
        public bool HasArtwork => view != null;

        public void SetOpeningPlace(GameObject prefab, string title)
        {
            openingPlace = prefab;
            openingTitle = title;
            node = null;
            PlaceTitle = "";
            if (view != null) view.SetLocation(openingPlace, openingTitle);
        }

        public void Bind(ExplorationSystem system, ExpeditionContextCardSettings config,
            ContextCardsView boundView = null)
        {
            exploration = system;
            settings = config;
            survival = Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            view = boundView != null ? boundView : FindView();
            if (view == null)
            {
                Debug.LogWarning("[探险信息牌] 当前场景没有放置 ContextCardsView。", this);
                return;
            }
            view.Initialize(settings);
            if (openingPlace != null) view.SetLocation(openingPlace, openingTitle);
        }

        ContextCardsView FindView()
        {
            return FindObjectOfType<ContextCardsView>(true);
        }

        void Update()
        {
            if (view == null || exploration == null || settings == null) return;
            if (!receipt) receipt = GetComponent<ExpeditionRewardFeedback>();
            bool visible = exploration.IsExploring && !(receipt && receipt.IsPresenting);
            view.SetVisible(visible);
            if (!visible) return;

            var state = GameManager.Instance?.State.World;
            if (state == null || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + .1f;

            if (node != exploration.CurrentNodeId || string.IsNullOrEmpty(PlaceTitle))
            {
                node = exploration.CurrentNodeId;
                var place = settings.places.FirstOrDefault(p => p.nodeId == node);
                var actual = ExpeditionContextSlot.Station?.Profile.nodes.FirstOrDefault(p => p.id == node);
                PlaceTitle = openingPlace ? openingTitle : actual != null ? actual.label : "行进途中";
                var prefab = openingPlace ? openingPlace : place?.modelPrefab;
                if (prefab != shownPlace)
                {
                    shownPlace = prefab;
                    view.SetLocation(prefab, PlaceTitle);
                }
            }

            if (lastWeather != state.Weather)
            {
                lastWeather = state.Weather;
                var weather = settings.weather.FirstOrDefault(w => w.type == state.Weather);
                WeatherTitle = weather != null ? weather.title : state.Weather.ToString();
                if (WeatherTitle != shownWeather)
                {
                    shownWeather = WeatherTitle;
                    view.SetWeather(weather?.modelPrefab, WeatherTitle);
                }
            }
            var player = GameManager.Instance.State.ControlledCharacter;
            if (player != null && Services.Survival?.IsReady == true)
            {
                string carried = SurvivalDescription.Carried(player);
                view.SetWeatherDetails(WeatherTitle + "\n" + SurvivalDescription.Weather(survival, state.Weather) +
                    (string.IsNullOrEmpty(carried) ? "" : "\n\n" + carried));
            }
        }

        void OnDisable()
        {
            if (view != null) view.SetVisible(false);
        }

        void OnDestroy()
        {
            if (view != null)
            {
                view.Clear();
                view.SetVisible(false);
            }
        }
    }
}
