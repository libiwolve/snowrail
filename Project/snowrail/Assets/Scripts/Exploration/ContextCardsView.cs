using System.Collections;
using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 地点牌/天气牌的纯表现层：倾斜堆叠、拉开换牌、3D 卡舞台。
    /// 不创建 Canvas，挂在 UiRoot 的 Canvas 下。
    /// </summary>
    public sealed class ContextCardsView : MonoBehaviour
    {
        private ExpeditionContextCardSettings settings;
        private CardStageRenderer stage;
        private RectTransform stackHitArea, stageSurface;
        private RectTransform locationSlot, weatherSlot;
        private Text locationLabel, weatherLabel;
        private Text weatherDetails;
        private Transform locationModel, weatherModel;
        private string locationTitle = "", weatherTitle = "";
        private bool frontLocation = true;
        private bool switching;

        public void Initialize(ExpeditionContextCardSettings config)
        {
            settings = config;
            EnsureLayout();
            if (stage == null)
                stage = CardStageRenderer.Create("[CardStage-Context]", stageSurface, true);
            gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (stage != null) stage.gameObject.SetActive(visible);
        }

        public void SetLocation(GameObject prefab, string title)
        {
            bool hadLocation = locationModel != null;
            bool hadWeather = weatherModel != null;
            locationTitle = title ?? "";
            Replace(ref locationModel, prefab, "地点 " + locationTitle);
            ApplyLabel(locationLabel, locationModel, locationTitle);
            UpdateFrontAfterPresence(hadLocation, hadWeather);
        }

        public void SetWeather(GameObject prefab, string title)
        {
            bool hadLocation = locationModel != null;
            bool hadWeather = weatherModel != null;
            weatherTitle = title ?? "";
            Replace(ref weatherModel, prefab, "天气 " + weatherTitle);
            ApplyLabel(weatherLabel, weatherModel, weatherTitle);
            UpdateFrontAfterPresence(hadLocation, hadWeather);
        }

        public void SetWeatherDetails(string description)
        {
            if (weatherDetails == null)
            {
                var panel = new GameObject("WeatherEffects", typeof(RectTransform), typeof(Image));
                panel.transform.SetParent(transform, false);
                panel.GetComponent<Image>().color = new Color(.055f, .10f, .12f, .94f);
                panel.GetComponent<Image>().raycastTarget = false;
                var rect = (RectTransform)panel.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(settings.leftMargin,
                    -settings.topMargin - Mathf.Max(184, settings.cardWidth) * 715f / 512f - 24);
                rect.sizeDelta = new Vector2(304, 230);
                var label = new GameObject("Description", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(rect, false);
                weatherDetails = label.GetComponent<Text>();
                var area = weatherDetails.rectTransform;
                area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
                area.offsetMin = new Vector2(12, 8); area.offsetMax = new Vector2(-12, -8);
                weatherDetails.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                weatherDetails.fontSize = 20; weatherDetails.lineSpacing = 1.12f;
                weatherDetails.color = new Color(.94f, .92f, .82f);
                weatherDetails.raycastTarget = false;
            }
            weatherDetails.text = description;
            ((RectTransform)weatherDetails.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                weatherDetails.preferredHeight + 16);
        }

        private void UpdateFrontAfterPresence(bool hadLocation, bool hadWeather)
        {
            bool hasLocation = locationModel != null;
            bool hasWeather = weatherModel != null;

            if (hasLocation && hasWeather)
            {
                // 从单张变成两张时，新插入的那张一定放到最前。
                if (!hadLocation && hadWeather) frontLocation = true;
                else if (hadLocation && !hadWeather) frontLocation = false;
                return;
            }

            if (hasLocation) frontLocation = true;
            else if (hasWeather) frontLocation = false;
        }

        public void Clear()
        {
            Replace(ref locationModel, null, "地点");
            Replace(ref weatherModel, null, "天气");
            locationTitle = weatherTitle = "";
            if (weatherDetails) weatherDetails.text = "";
            ApplyLabel(locationLabel, null, "");
            ApplyLabel(weatherLabel, null, "");
        }

        public void SwitchFront()
        {
            if (switching || locationModel == null || weatherModel == null) return;
            StartCoroutine(SwitchRoutine());
        }

        private IEnumerator SwitchRoutine()
        {
            switching = true;
            float duration = Mathf.Max(0.01f, settings ? settings.switchDuration : 0.3f);
            float width = Mathf.Max(184f, settings ? settings.cardWidth : 230f);
            float gap = settings ? Mathf.Max(1f, settings.switchSplitGap) : 12f;
            float split = width * .5f + gap;
            Vector2 basePos = BasePosition;
            Vector2 locStart = locationSlot.anchoredPosition;
            Vector2 weaStart = weatherSlot.anchoredPosition;
            float t = 0f;

            // 两张牌先左右拉开；前牌向左，后牌向右。
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                locationSlot.anchoredPosition = Vector2.Lerp(locStart,
                    basePos + (frontLocation ? Vector2.left : Vector2.right) * split, k);
                weatherSlot.anchoredPosition = Vector2.Lerp(weaStart,
                    basePos + (frontLocation ? Vector2.right : Vector2.left) * split, k);
                locationSlot.localRotation = Quaternion.Lerp(locationSlot.localRotation, Quaternion.identity, k);
                weatherSlot.localRotation = Quaternion.Lerp(weatherSlot.localRotation, Quaternion.identity, k);
                yield return null;
            }

            frontLocation = !frontLocation;
            ApplyRestOrder();

            Vector2 locEnd = basePos;
            Vector2 weaEnd = basePos;
            locStart = locationSlot.anchoredPosition;
            weaStart = weatherSlot.anchoredPosition;
            t = 0f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                locationSlot.anchoredPosition = Vector2.Lerp(locStart, locEnd, k);
                weatherSlot.anchoredPosition = Vector2.Lerp(weaStart, weaEnd, k);
                locationSlot.localRotation = Quaternion.Lerp(Quaternion.identity, Quaternion.Euler(0, 0, settings.stackAngle), k);
                weatherSlot.localRotation = Quaternion.Lerp(Quaternion.identity, Quaternion.Euler(0, 0, -settings.stackAngle), k);
                yield return null;
            }

            switching = false;
        }

        private void LateUpdate()
        {
            if (settings == null || stage == null) return;
            if (!switching) ApplyLayout();
            UpdateStage();
        }

        private void ApplyLayout()
        {
            bool hasLocation = locationModel != null;
            bool hasWeather = weatherModel != null;
            if (!hasLocation && !hasWeather) return;

            float width = Mathf.Max(184f, settings.cardWidth);
            float height = width * 715f / 512f;
            locationSlot.sizeDelta = new Vector2(width, height);
            weatherSlot.sizeDelta = new Vector2(width, height);

            Vector2 basePos = BasePosition;
            if (!hasLocation || !hasWeather)
            {
                frontLocation = hasLocation;
                locationSlot.anchoredPosition = basePos;
                weatherSlot.anchoredPosition = basePos;
                locationSlot.localRotation = Quaternion.identity;
                weatherSlot.localRotation = Quaternion.identity;
                ApplyRestOrder();
                FitHitArea(width, height, basePos, true);
                return;
            }

            locationSlot.anchoredPosition = basePos;
            weatherSlot.anchoredPosition = basePos;
            locationSlot.localRotation = Quaternion.Euler(0, 0, settings.stackAngle);
            weatherSlot.localRotation = Quaternion.Euler(0, 0, -settings.stackAngle);
            ApplyRestOrder();
            FitHitArea(width, height, basePos, false);
        }

        private Vector2 BasePosition
        {
            get
            {
                float width = Mathf.Max(184f, settings.cardWidth);
                float height = width * 715f / 512f;
                return new Vector2(settings.leftMargin + width * .5f, -settings.topMargin - height * .5f);
            }
        }

        private void ApplyRestOrder()
        {
            // 前牌 UI 在后，便于命中；3D 顺序由后续 Place(order) 保持一致。
            if (frontLocation)
            {
                weatherSlot.SetSiblingIndex(0);
                locationSlot.SetSiblingIndex(1);
            }
            else
            {
                locationSlot.SetSiblingIndex(0);
                weatherSlot.SetSiblingIndex(1);
            }
            if (stackHitArea != null) stackHitArea.SetAsLastSibling();
        }

        private void FitHitArea(float width, float height, Vector2 center, bool single)
        {
            float radians = Mathf.Abs(settings.stackAngle) * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(radians));
            float s = Mathf.Abs(Mathf.Sin(radians));
            float hitWidth = single ? width : width * c + height * s;
            float hitHeight = single ? height : width * s + height * c;
            stackHitArea.anchorMin = stackHitArea.anchorMax = new Vector2(0, 1);
            stackHitArea.pivot = new Vector2(0, 1);
            stackHitArea.anchoredPosition = center + new Vector2(-hitWidth * .5f, hitHeight * .5f);
            stackHitArea.sizeDelta = new Vector2(hitWidth, hitHeight);
        }

        private void UpdateStage()
        {
            if (!gameObject.activeInHierarchy || locationSlot == null) return;
            if (locationModel != null)
                stage.Place(locationModel, locationSlot, locationSlot.GetSiblingIndex(), true);
            if (weatherModel != null)
                stage.Place(weatherModel, weatherSlot, weatherSlot.GetSiblingIndex(), true);
        }

        private void Replace(ref Transform model, GameObject prefab, string label)
        {
            if (model)
            {
                stage?.Untrack(model);
                Destroy(model.gameObject);
                model = null;
            }
            if (prefab == null) return;
            if (stage == null) return;
            model = Instantiate(prefab, stage.StageRoot, false).transform;
            stage.Track(model);
        }

        private void ApplyLabel(Text label, Transform model, string title)
        {
            if (label == null) return;
            bool show = model == null && !string.IsNullOrEmpty(title);
            label.gameObject.SetActive(show);
            if (show) label.text = title;
        }

        private void EnsureLayout()
        {
            if (stackHitArea == null) stackHitArea = FindRect("StackHitArea");
            if (stageSurface == null) stageSurface = FindRect("StageSurface");
            if (locationSlot == null) locationSlot = FindRect("LocationSlot");
            if (weatherSlot == null) weatherSlot = FindRect("WeatherSlot");

            if (stackHitArea == null || stageSurface == null ||
                locationSlot == null || weatherSlot == null)
            {
                Debug.LogError("[探险信息牌] ContextCardsView Prefab 缺少 Slot/StackHitArea/StageSurface。", this);
                enabled = false;
                return;
            }

            stackHitArea.anchorMin = stackHitArea.anchorMax = new Vector2(0, 1);
            stackHitArea.pivot = new Vector2(0, 1);
            var hit = stackHitArea.GetComponent<Image>() ?? stackHitArea.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var button = stackHitArea.GetComponent<Button>() ?? stackHitArea.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(SwitchFront);

            stageSurface.anchorMin = Vector2.zero;
            stageSurface.anchorMax = Vector2.one;
            stageSurface.offsetMin = stageSurface.offsetMax = Vector2.zero;

            locationSlot.anchorMin = locationSlot.anchorMax = new Vector2(0, 1);
            locationSlot.pivot = new Vector2(0.5f, 0.5f);
            weatherSlot.anchorMin = weatherSlot.anchorMax = new Vector2(0, 1);
            weatherSlot.pivot = new Vector2(0.5f, 0.5f);

            locationLabel = EnsureLabel(locationSlot);
            weatherLabel = EnsureLabel(weatherSlot);
        }

        private Text EnsureLabel(RectTransform slot)
        {
            Transform existing = slot.Find("Label") ?? slot.Find("标签");
            if (existing == null)
            {
                Debug.LogError("[探险信息牌] 卡槽缺少 Label。", slot);
                return null;
            }
            var text = existing.GetComponent<Text>();
            if (text == null) return null;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 21;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = new Color(.94f, .9f, .78f);
            text.raycastTarget = false;
            return text;
        }

        private RectTransform FindRect(string name)
        {
            var child = transform.Find(name);
            return child as RectTransform;
        }

        private void OnDestroy()
        {
            if (stage != null) Destroy(stage.gameObject);
        }
    }
}
