using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    public enum JourneyLandmarkKind { SignalMast, AbandonedShelter, BrokenPylons }

    [Serializable]
    public struct JourneyLandmark
    {
        public string id;
        public string displayName;
        public JourneyLandmarkKind kind;
        public Vector2 position;
        public float yaw;
    }

    [CreateAssetMenu(menuName="Snowrail/沙盘表现/长途沿途美术配置")]
    public sealed class JourneyDressingProfile : ScriptableObject
    {
        [Range(0,1)] public float rockProbability = .20f;
        [Min(2)] public float rockSpacing = 32;
        public Vector2 rockSize = new Vector2(.4f,1.6f);
        public JourneyLandmark[] landmarks;

        public bool IsClear(Vector2 point, float padding)
        {
            if (landmarks == null) return true;
            foreach (var landmark in landmarks)
                if (Vector2.Distance(point,landmark.position) < padding) return false;
            return true;
        }
    }
}
