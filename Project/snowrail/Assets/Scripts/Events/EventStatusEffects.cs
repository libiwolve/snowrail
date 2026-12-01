using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Events
{
    internal static class EventStatusEffects
    {
        const string Prefix = "status.";
        public static bool IsKey(string key) => key?.StartsWith(Prefix, StringComparison.Ordinal) == true;
        public static bool Validate(EventEffect effect, out string error)
        {
            var config = Resources.Load<CharacterStatusProfile>(CharacterStatusProfile.ResourcePath);
            var status = IsKey(effect?.Key) ? config?.Find(effect.Key.Substring(Prefix.Length)) : null;
            bool valid = status != null && status.CanGrant && effect.Value == "1" &&
                (string.IsNullOrEmpty(effect.Op) || effect.Op == "set");
            error = valid ? null : "status.<状态ID> 需要有效的状态配置，只支持 set 1。";
            return valid;
        }
        public static bool Apply(EventEffect effect, string owner)
        {
            if (!IsKey(effect?.Key)) return false;
            if (!Validate(effect, out var error)) throw new InvalidOperationException(error);
            Resources.Load<CharacterStatusProfile>(CharacterStatusProfile.ResourcePath).GrantOnce(effect.Key.Substring(Prefix.Length), owner);
            return true;
        }
    }
}
