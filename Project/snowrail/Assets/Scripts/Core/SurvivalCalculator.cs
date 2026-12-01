using System;

namespace Snowrail.Core
{
    /// <summary>预览与结算共用的纯计算，不改角色/时间/表现。</summary>
    public static class SurvivalCalculator
    {
        public static SurvivalCost Calculate(SurvivalProfile profile, CharacterState character,
            WorldState world, SurvivalAction action, int minutes)
        {
            if (profile == null) throw new InvalidOperationException("缺少生存消耗配置。");
            if (!profile.Validate(out var error)) throw new InvalidOperationException(error);
            if (character == null || world == null) throw new ArgumentNullException("角色或世界状态缺失。");
            if (!Enum.IsDefined(typeof(SurvivalActivity), action.Activity) ||
                !Enum.IsDefined(typeof(SurvivalExposure), action.Exposure))
                throw new ArgumentException("未知行动或暴露类型。");
            if (!profile.consumptionEnabled || minutes <= 0 || !character.IsAlive) return default;
            if (!SurvivalModifier.Finite(world.OutsideTemperature)) throw new InvalidOperationException("室外温度无效。");
            float food = 1f, water = 1f, cold = 1f;
            if (character.SurvivalModifiers != null)
                foreach (var modifier in character.SurvivalModifiers)
                {
                    if (modifier == null || !modifier.IsValid) throw new InvalidOperationException("角色生存修正无效。");
                    if (modifier.remainingActions == 0) continue;
                    food += modifier.satietyPercent; water += modifier.hydrationPercent; cold += modifier.coolingPercent;
                }
            foreach (var modifier in SurvivalEquipment.CarriedModifiers(character))
            { food += modifier.satietyPercent; water += modifier.hydrationPercent; cold += modifier.coolingPercent; }
            float effort = action.Activity == SurvivalActivity.Effort ? profile.effortMultiplier : 1f;
            float weatherFood = 1, weatherWater = 1, weatherCold = 1;
            float healthLoss = 0;
            bool found = false;
            foreach (var rate in profile.weatherRates)
                if (rate.weather == world.Weather)
                {
                    found = true;
                    if (action.Exposure == SurvivalExposure.Outdoor)
                    { weatherFood = rate.satiety; weatherWater = rate.hydration; weatherCold = rate.cooling;
                        healthLoss = rate.healthLossPerMinute * minutes; }
                    break;
                }
            if (!found) throw new InvalidOperationException("当前天气没有生存倍率配置。");
            float cooling = action.Exposure == SurvivalExposure.Outdoor
                ? Math.Max(0, profile.comfortableTemperature - world.OutsideTemperature -
                    character.ColdResistance * profile.degreesPerColdResistance) * profile.coolingPerDegreeMinute : 0;
            float Limit(float value) => Math.Min(profile.maximumModifierMultiplier, Math.Max(0, value));
            return new SurvivalCost(
                Math.Min(character.Satiety, minutes * profile.satietyPerMinute * effort * weatherFood * Limit(food)),
                Math.Min(character.Hydration, minutes * profile.hydrationPerMinute * effort * weatherWater * Limit(water)),
                Math.Min(Math.Max(0, character.BodyTemperature - profile.minimumBodyTemperature),
                    minutes * cooling * weatherCold * Limit(cold)),
                Math.Min(Math.Max(0, character.Health - profile.minimumWeatherHealth), healthLoss));
        }
    }
}
