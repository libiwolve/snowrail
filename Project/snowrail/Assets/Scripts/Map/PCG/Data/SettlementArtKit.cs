using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public sealed class SettlementArtModule
    {
        public string id;
        public SettlementFacility facility;
        public GameObject prefab;
        [Min(.01f)] public float scale=1;
        public float yawOffset;
        public bool pathSurface;
        public bool entrance;
        public Vector3 threshold;
        public Vector2 outward=new Vector2(0,-1);
    }
    [CreateAssetMenu(menuName="Snowrail/聚落/美术模块库")]
    public sealed class SettlementArtKit : ScriptableObject
    {
        public SettlementArtModule[] modules=new SettlementArtModule[0];
        public SettlementDetailRule[] details=new SettlementDetailRule[0];
        public Material foundationMaterial;
        public Material pathMaterial;
        [Min(0)] public float clearance=.35f;
    }
    [Serializable]
    public sealed class SettlementDetailRule
    {
        public string id;
        public SettlementFacility beside;
        public GameObject prefab;
        [Tooltip("相对建筑中心、以出门方向为 +Z 的偏移（沙盘单位）。")]
        public Vector3 offset;
        public float yaw;
        [Min(.01f)] public float scale=1;
        [Range(0,1)] public float chance=1;
        public Vector3[] supportPoints=new Vector3[0];
        public Material supportMaterial;
    }
}
