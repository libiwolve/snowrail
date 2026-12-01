using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Core
{
    [Serializable]
    public sealed class CharacterStatusDefinition
    {
        public string id, title, sourceId;
        [TextArea] public string description;
        public Texture2D illustration;
        [Tooltip("只有显式剧情效果可以发放；为空则仅展示已有的随身效果。")]
        public string onceMilestone;
        public SurvivalModifier grantedModifier;

        public SurvivalModifier ActiveModifier(CharacterState character)
        {
            var timed = character?.SurvivalModifiers?.FirstOrDefault(m => m != null && m.sourceId == sourceId && m.remainingActions != 0);
            return timed ?? SurvivalEquipment.CarriedModifiers(character).FirstOrDefault(m => m.sourceId == sourceId);
        }
        public bool CanGrant => !string.IsNullOrWhiteSpace(onceMilestone) && grantedModifier != null &&
            grantedModifier.IsValid && grantedModifier.sourceId == sourceId && grantedModifier.remainingActions > 0;
    }

    [CreateAssetMenu(fileName="CharacterStatuses",menuName="Snowrail/人物状态小牌")]
    public sealed class CharacterStatusProfile : ScriptableObject
    {
        public const string ResourcePath = "CharacterStatuses";
        public CharacterStatusDefinition[] statuses = Array.Empty<CharacterStatusDefinition>();
        public Vector2 offset = new Vector2(236, -148);
        public Vector2 cardSize = new Vector2(128, 176);
        public float gap = 12;
        public CharacterStatusDefinition Find(string id) => statuses?.FirstOrDefault(s => s != null && s.id == id);

        public bool GrantOnce(string id, string owner)
        {
            var definition = Find(id);
            if (definition == null || !definition.CanGrant) throw new InvalidOperationException("状态奖励配置缺失或无效：" + id);
            var progress = GameManager.Instance?.State?.Progress;
            if (progress == null || Services.Survival == null) throw new InvalidOperationException("状态奖励系统尚未准备好。");
            if (progress.StoryMilestones == null) progress.StoryMilestones = new System.Collections.Generic.List<string>();
            if (progress.StoryMilestones.Contains(definition.onceMilestone)) return false;
            // Mark before the notification; observers cannot re-enter to refresh the award.
            progress.StoryMilestones.Add(definition.onceMilestone);
            try { Services.Survival.SetModifier(owner, definition.grantedModifier); }
            catch { progress.StoryMilestones.Remove(definition.onceMilestone); throw; }
            return true;
        }
    }
}
