using System;
using UnityEngine;

namespace Snowrail.Core
{
    [CreateAssetMenu(menuName = "Snowrail/生存/行动消耗配置")]
    public sealed class SurvivalProfile : ScriptableObject
    {
        public const string ResourcePath = "SurvivalRules";
        [Tooltip("关闭后仍推进时间，不结算生存消耗或状态时长。")]
        public bool consumptionEnabled = true;
        [Header("每游戏分钟；仅明确提交的行动，读牌/等待不扣")]
        [Min(0)] public float satietyPerMinute = .25f;
        [Min(0)] public float hydrationPerMinute = .35f;
        [Range(0f, 1f), Tooltip("车内被动消耗倍率；只影响自动时间推进的饱食/水分消耗。")]
        public float shelteredConsumptionMultiplier = .05f;
        [Min(0)] public float effortMultiplier = 1.5f;
        [Header("室外降温：max(0, 舒适温度-室外温度-耐寒度×抵御温差)×速率")]
        public float comfortableTemperature = 10f;
        [Min(0)] public float degreesPerColdResistance = .5f;
        [Min(0)] public float coolingPerDegreeMinute = .002f;
        [Tooltip("温和演示保护线；低于此值时不继续扣，也不会自动升温。无扣血。")]
        [Range(0, 40)] public float minimumBodyTemperature = 35f;
        [Min(1), Tooltip("天气伤害不低于此生命值；不会把低于此值的角色治好。")]
        public float minimumWeatherHealth = 1f;
        [Header("零饱食/零水分逐分钟生命伤害（不受天气保护下限约束）")]
        [Min(0)] public float starvationHealthLossPerMinute = 3f;
        [Min(0)] public float dehydrationHealthLossPerMinute = 5f;
        [Header("天气对室外行动的倍率与生命损失；只在行动完成时结算")]
        public SurvivalWeatherRate[] weatherRates = DefaultWeatherRates();
        [Header("不同来源百分比加总后的倍率上限；下限为0")]
        [Min(1)] public float maximumModifierMultiplier = 3f;

        public bool Validate(out string error)
        {
            error = null;
            if (!NonNegative(satietyPerMinute) || !NonNegative(hydrationPerMinute) ||
                !NonNegative(shelteredConsumptionMultiplier) || shelteredConsumptionMultiplier > 1f ||
                !NonNegative(effortMultiplier) || !SurvivalModifier.Finite(comfortableTemperature) ||
                !NonNegative(degreesPerColdResistance) || !NonNegative(coolingPerDegreeMinute) ||
                !NonNegative(minimumBodyTemperature) || minimumBodyTemperature > GameState.MaxBodyTemperature ||
                !SurvivalModifier.Finite(minimumWeatherHealth) || minimumWeatherHealth < 1 || minimumWeatherHealth > GameState.MaxStatValue ||
                !NonNegative(starvationHealthLossPerMinute) || !NonNegative(dehydrationHealthLossPerMinute) ||
                !SurvivalModifier.Finite(maximumModifierMultiplier) || maximumModifierMultiplier < 1f)
                error = "行动消耗参数必须是有效有限值，保护线与倍率上限须在允许范围内。";
            var types = (WeatherType[])Enum.GetValues(typeof(WeatherType));
            if (error == null && (weatherRates == null || weatherRates.Length != types.Length))
                error = "天气倍率必须为每种天气各配置一行。";
            if (error == null)
                foreach (var type in types)
                {
                    int count = 0;
                    foreach (var rate in weatherRates)
                        if (rate != null && rate.weather == type && NonNegative(rate.satiety) &&
                            NonNegative(rate.hydration) && NonNegative(rate.cooling) && NonNegative(rate.healthLossPerMinute)) count++;
                    if (count != 1) { error = "天气倍率缺失、重复或无效：" + type; break; }
                }
            return error == null;
        }
        static SurvivalWeatherRate[] DefaultWeatherRates()
        {
            var types = (WeatherType[])Enum.GetValues(typeof(WeatherType));
            var rates = new SurvivalWeatherRate[types.Length];
            for (int i = 0; i < types.Length; i++) rates[i] = new SurvivalWeatherRate { weather = types[i] };
            return rates;
        }
        static bool NonNegative(float value) => SurvivalModifier.Finite(value) && value >= 0;
    }

    [Serializable]
    public sealed class SurvivalWeatherRate
    {
        public WeatherType weather;
        [Min(0)] public float satiety = 1f, hydration = 1f, cooling = 1f;
        [Min(0), Tooltip("每室外行动分钟的生命损失；不影响室内/读牌。")]
        public float healthLossPerMinute;
    }
}
