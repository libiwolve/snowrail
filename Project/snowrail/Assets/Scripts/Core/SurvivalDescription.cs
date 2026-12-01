using System.Globalization;
using System.Collections.Generic;
using System.Linq;

namespace Snowrail.Core
{
    /// <summary>说明与结算读取同一资产，避免天气牌写一套、数值跑另一套。</summary>
    public static class SurvivalDescription
    {
        static string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        public static string Weather(SurvivalProfile profile, WeatherType weather)
        {
            if (profile == null || !profile.Validate(out _)) return "天气消耗配置不可用";
            if (!profile.consumptionEnabled) return "行动消耗已关闭";
            var rate = profile.weatherRates.First(r => r.weather == weather);
            var effects = new List<string>();
            void Consumption(string name, float multiplier)
            {
                if (System.Math.Abs(multiplier - 1) < .0001f) return;
                effects.Add(name + (multiplier < 1 ? "减少" : "增加") + N(System.Math.Abs(multiplier - 1) * 100) + "%");
            }
            Consumption("饱食消耗", rate.satiety);
            Consumption("水分消耗", rate.hydration);
            if (System.Math.Abs(rate.cooling - 1) >= .0001f)
                effects.Add("降温" + (rate.cooling < 1 ? "减缓" : "加快") + N(System.Math.Abs(rate.cooling - 1) * 100) + "%");
            if (rate.healthLossPerMinute > 0)
                effects.Add("生命每分钟−" + N(rate.healthLossPerMinute) + "（保留" + N(profile.minimumWeatherHealth) + "）");
            return Mood(weather) + (effects.Count == 0 ? "" : "\n室外：" + string.Join("，", effects) + "。");
        }
        static string Mood(WeatherType weather)
        {
            switch (weather)
            {
                case WeatherType.Clear: return "日光稍暖，脚步也轻快了些。";
                case WeatherType.LightSnow: return "雪落得很轻，暂时没有额外影响。";
                case WeatherType.Snowstorm: return "每一步都在和风雪较劲。";
                case WeatherType.Blizzard: return "寒风撕扯衣领，赶路格外吃力。";
                case WeatherType.Hail: return "冰粒砸在身上，露天行走会受伤。";
                case WeatherType.IceFog: return "寒雾浸透衣物，呼吸也愈发干涩。";
                case WeatherType.Aurora: return "光带掠过夜空，饥渴仿佛退远了些。";
                case WeatherType.MoonlitNight: return "月下脚步渐缓，寒意却没有散去。";
                default: return "";
            }
        }
        public static string Carried(CharacterState character)
        {
            var effects = SurvivalEquipment.CarriedModifiers(character).Select(m =>
                m.displayName + (m.coolingPercent != 0 ? " · 降温" + m.coolingPercent.ToString("+0%;-0%;0%", CultureInfo.InvariantCulture) : ""));
            return string.Join("\n", effects);
        }
        public static string Forecast(SurvivalCost cost, int minutes) =>
            "每格" + minutes + "分钟，当前预计\n饱食 −" + N(cost.Satiety) + " · 水分 −" + N(cost.Hydration) +
            "\n体温 −" + N(cost.BodyTemperature) + "℃ · 生命 −" + N(cost.Health);
    }
}
