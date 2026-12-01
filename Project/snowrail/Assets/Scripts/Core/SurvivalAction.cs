using System;

namespace Snowrail.Core
{
    public enum SurvivalActivity { Walk, Effort }
    public enum SurvivalExposure { Sheltered, Outdoor }

    /// <summary>调用方声明实际行动与暴露条件，不从相机或 IsOnTrain 推断。</summary>
    public readonly struct SurvivalAction
    {
        public readonly string CharacterId, Reason;
        public readonly SurvivalActivity Activity;
        public readonly SurvivalExposure Exposure;
        public SurvivalAction(string characterId, string reason, SurvivalActivity activity, SurvivalExposure exposure)
        { CharacterId = characterId; Reason = reason; Activity = activity; Exposure = exposure; }
    }

    /// <summary>同来源替换，不重复叠层；-0.25 表示消耗减少25%。</summary>
    [Serializable]
    public sealed class SurvivalModifier
    {
        public string sourceId, displayName;
        public float satietyPercent, hydrationPercent, coolingPercent;
        // -1 持续到主动移除；正数为剩余有耗时行动次数；0 已到期。
        public int remainingActions = -1;
        public bool IsValid => !string.IsNullOrWhiteSpace(sourceId) && remainingActions >= -1 &&
            Finite(satietyPercent) && Finite(hydrationPercent) && Finite(coolingPercent);
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        public SurvivalModifier Copy() => (SurvivalModifier)MemberwiseClone();
    }

    public readonly struct SurvivalCost
    {
        public readonly float Satiety, Hydration, BodyTemperature, Health;
        public readonly float WeatherHealth, StarvationHealth, DehydrationHealth;

        public SurvivalCost(float satiety, float hydration, float bodyTemperature, float health = 0,
            float weatherHealth = 0, float starvationHealth = 0, float dehydrationHealth = 0)
        {
            Satiety = satiety;
            Hydration = hydration;
            BodyTemperature = bodyTemperature;
            Health = health;
            WeatherHealth = weatherHealth;
            StarvationHealth = starvationHealth;
            DehydrationHealth = dehydrationHealth;
        }

        /// <summary>饥饿/干渴造成的伤害；不受天气保护下限约束。</summary>
        public float ZeroStatHealth => StarvationHealth + DehydrationHealth;
    }

    /// <summary>实际扣除回执：表现与音效只读，不再扣一次数值。</summary>
    public readonly struct SurvivalSettlement
    {
        public readonly SurvivalAction Action;
        public readonly int Minutes;
        public readonly SurvivalCost Loss;
        public SurvivalSettlement(SurvivalAction action, int minutes, SurvivalCost loss)
        { Action = action; Minutes = minutes; Loss = loss; }
    }
}
