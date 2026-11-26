using System;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Cards
{
    [CreateAssetMenu(fileName = "HandCrafting", menuName = "Snowrail/手牌合成配置")]
    public sealed class HandCraftingSettings : ScriptableObject
    {
        public CardRecipeTable[] Tables = Array.Empty<CardRecipeTable>();
        static HandCraftingSettings loaded;
        static bool warned;
        public static HandCraftingSettings Current
        {
            get
            {
                if (!loaded) loaded = Resources.Load<HandCraftingSettings>("HandCrafting");
                if (!loaded && !warned) { warned = true; Debug.LogError("缺少 Resources/HandCrafting 配置，手牌合成不可用。"); }
                return loaded;
            }
        }

        public CardRecipeTable.Recipe Find(CardData first, CardData second)
        {
            CardRecipeTable.Recipe found = null;
            foreach (var table in Tables ?? Array.Empty<CardRecipeTable>())
            {
                if (!table) continue;
                foreach (var recipe in table.Recipes ?? Array.Empty<CardRecipeTable.Recipe>())
                {
                    if (recipe == null || !recipe.Matches(first, second)) continue;
                    if (found != null) { Debug.LogError($"合成表配方冲突：{found.Id} / {recipe.Id}，已拒绝合成。", this); return null; }
                    found = recipe;
                }
            }
            return found;
        }

        void OnValidate()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var table in Tables ?? Array.Empty<CardRecipeTable>())
            {
                if (!table) { Debug.LogError("手牌合成配置存在空表引用。", this); continue; }
                foreach (var recipe in table.Recipes ?? Array.Empty<CardRecipeTable.Recipe>())
                {
                    if (recipe == null || !recipe.Enabled) continue;
                    if (!ids.Add(recipe.Id ?? "")) Debug.LogError($"重复配方编号：{recipe.Id}", this);
                    if (recipe.IsValid) { Find(recipe.First, recipe.Second); if(recipe.AllowReverse) Find(recipe.Second, recipe.First); }
                }
            }
        }
    }
}
