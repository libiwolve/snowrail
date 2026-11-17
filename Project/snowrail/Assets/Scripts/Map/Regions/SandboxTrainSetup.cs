using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class SandboxCarAppearance
    {
        public GameObject prefab;
        public Vector3 offset,rotation;
        public Vector3 scale=Vector3.one;
    }

    [CreateAssetMenu(menuName="Snowrail/沙盘/试玩列车配置")]
    public sealed class SandboxTrainSetup : ScriptableObject
    {
        public const string ResourcePath="Sandbox/TrainSetup";
        [Tooltip("每次 Play 从起点开始；不读取或覆盖原远征行程。关闭后恢复原存档行为。")]
        public bool freshJourney=true;
        [Min(.1f)] public float spacing=1.8f;
        [Min(.01f)] public float bogieHalf=.6f,acceleration=.35f,braking=.55f;
        [Tooltip("按头车到尾车排列。只换外观，不更换车根和运动组件。留空保留当前外观。")]
        public SandboxCarAppearance[] cars={new SandboxCarAppearance(),new SandboxCarAppearance(),new SandboxCarAppearance()};
    }
}
