using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Cards
{
    [CreateAssetMenu(fileName = "CardRecipes", menuName = "Snowrail/手牌合成表")]
    public sealed class CardRecipeTable : ScriptableObject
    {
        public Recipe[] Recipes = Array.Empty<Recipe>();

        [Serializable]
        public sealed class Recipe
        {
            public string Id;
            public bool Enabled = true;
            public CardData First, Second, Result;
            public bool ConsumeFirst;
            public bool ConsumeSecond = true;
            public bool AllowReverse = true;
            public string Label;
            public bool IsValid => !string.IsNullOrWhiteSpace(Id) && First && Second && Result &&
                (ConsumeFirst || ConsumeSecond) && (Result.Kind == CardKind.Item || Result.Kind == CardKind.Equipment);
            public bool Matches(CardData a, CardData b) => Enabled && IsValid &&
                ((a == First && b == Second) || (AllowReverse && a == Second && b == First));
        }

        void OnValidate()
        {
            foreach (var recipe in Recipes ?? Array.Empty<Recipe>())
                if (recipe != null && recipe.Enabled && !recipe.IsValid)
                    Debug.LogError($"合成表 {name}：配方 {recipe.Id} 缺少引用、编号或消耗项。", this);
        }
    }
}
