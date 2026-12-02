using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Core
{
    /// <summary>显式行动结算；自动时钟/调试改时间不产生角色消耗。</summary>
    public sealed class SurvivalSystem : ISurvivalSystem
    {
        GameManager manager;
        SurvivalProfile profile;
        bool settling;
        public string SystemName => "Survival";
        public bool IsReady => profile != null && profile.Validate(out _);
        public void OnRegister(GameManager owner)
        {
            manager = owner;
            profile = Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            if (profile == null) Debug.LogError("[生存] 缺少 Resources/SurvivalRules.asset，行动消耗不能启动。");
            else if (!profile.Validate(out var error)) Debug.LogError("[生存] " + error);
            GameEvents.TimeAdvanced += OnTimeAdvanced;
            Services.Register<ISurvivalSystem>(this);
        }
        public void OnSceneChanged(GameSceneId from, GameSceneId to) { }
        CharacterState Character(string id)
        {
            var character = manager?.State.Characters.Get(id);
            if (character == null) throw new ArgumentException("找不到行动角色：" + id);
            return character;
        }
        public SurvivalCost Preview(SurvivalAction action, int minutes) =>
            SurvivalCalculator.Calculate(profile, Character(action.CharacterId), manager.State.World, action, minutes);
        public int AdvanceAction(SurvivalAction action, int minutes)
        {
            if (minutes <= 0 || settling) return 0;
            var character = Character(action.CharacterId);
            if (!character.IsAlive) return 0;
            var cost = Preview(action, minutes); // 配置错误时不能先走时间，再漏扣数值。
            settling = true;
            try
            {
                int advanced = manager.AdvanceMinutes(minutes);
                if (advanced == 0) return 0;
                float food = character.Satiety, water = character.Hydration, temperature = character.BodyTemperature;
                float health = character.Health;
                bool wasAlive = character.IsAlive;
                ApplyCost(character, cost, profile.minimumWeatherHealth);
                character.Satiety -= cost.Satiety;
                character.Hydration -= cost.Hydration;
                character.BodyTemperature = Math.Max(Math.Min(temperature, profile.minimumBodyTemperature),
                    temperature - cost.BodyTemperature);
                if (profile.consumptionEnabled && character.SurvivalModifiers != null)
                {
                    foreach (var modifier in character.SurvivalModifiers)
                        if (modifier.remainingActions > 0) modifier.remainingActions--;
                    character.SurvivalModifiers.RemoveAll(m => m.remainingActions == 0);
                }
                var actual = new SurvivalCost(food - character.Satiety, water - character.Hydration,
                    temperature - character.BodyTemperature, health - character.Health);
                GameEvents.RaiseCharacterChanged(character);
                if (wasAlive && !character.IsAlive)
                    GameEvents.RaiseCharacterDied(character);
                GameEvents.RaiseSurvivalSettled(new SurvivalSettlement(action, advanced, actual));
                return advanced;
            }
            finally { settling = false; }
        }
        private void OnTimeAdvanced(int day, float hour)
        {
            if (settling || manager == null || profile == null || !profile.consumptionEnabled) return;
            GameSceneId scene = manager.State.CurrentScene;
            if (scene == GameSceneId.Boot || scene == GameSceneId.IntroCabin) return;
            var character = manager.State.ControlledCharacter;
            if (character == null || !character.IsAlive) return;

            bool sheltered = scene == GameSceneId.MainMap ||
                scene == GameSceneId.InteriorCutaway;
            float multiplier = sheltered ? profile.shelteredConsumptionMultiplier : 1f;
            var cost = SurvivalCalculator.CalculatePassive(profile, character, 1, multiplier);
            bool wasAlive = character.IsAlive;
            ApplyCost(character, cost, 0f);
            character.Satiety -= cost.Satiety;
            character.Hydration -= cost.Hydration;
            GameEvents.RaiseCharacterChanged(character);
            if (wasAlive && !character.IsAlive)
                GameEvents.RaiseCharacterDied(character);
        }

        private static void ApplyCost(CharacterState character, SurvivalCost cost, float weatherFloor)
        {
            float current = character.Health;
            float weather = Math.Min(cost.WeatherHealth, Math.Max(0f, current - weatherFloor));
            float afterWeather = Math.Max(0f, current - weather);
            float zeroStat = Math.Min(cost.ZeroStatHealth, afterWeather);
            character.Health = Math.Max(0f, afterWeather - zeroStat);
        }

        public void SetModifier(string characterId, SurvivalModifier modifier)
        {
            if (modifier == null || !modifier.IsValid) throw new ArgumentException("生存修正的来源、次数或数值无效。");
            var character = Character(characterId);
            if (character.SurvivalModifiers == null) character.SurvivalModifiers = new List<SurvivalModifier>();
            character.SurvivalModifiers.RemoveAll(m => m.sourceId == modifier.sourceId);
            if (modifier.remainingActions != 0) character.SurvivalModifiers.Add(modifier.Copy());
            GameEvents.RaiseCharacterChanged(character);
        }
        public void RemoveModifier(string characterId, string sourceId)
        {
            var character = Character(characterId);
            if (character.SurvivalModifiers != null &&
                character.SurvivalModifiers.RemoveAll(m => m.sourceId == sourceId) > 0)
                GameEvents.RaiseCharacterChanged(character);
        }
    }
}
