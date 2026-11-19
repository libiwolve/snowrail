using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public sealed class SettlementModulePlacement
    {
        public string name;
        public string group;
        public GameObject prefab;
        [Tooltip("相对据点中心的地图 X/Z 偏移；Y 为离地偏移。")]
        public Vector3 offset;
        public float yaw;
        public Vector3 scale = Vector3.one;
        public bool foundation = true;
        public bool reserve = true;
        [Range(1,64)] public int clearanceSlices = 1;
        [Tooltip("允许公共小路接入的步行表面，例如站台；普通建筑保持关闭。")]
        public bool pathSurface;
        [Tooltip("可选：模型本地坐标的支脚连接点，烘焙时向下补到各自地面。")]
        public Vector3[] groundSupportPoints = new Vector3[0];
        [Min(.01f)] public float groundSupportWidth = .08f;
        public Material groundSupportMaterial;
    }

    [Serializable]
    public sealed class SettlementLane
    {
        public string name;
        public Vector2[] points = new Vector2[0];
        [Min(.1f)] public float width = .65f;
    }

    [Serializable]
    public sealed class SettlementEntrance
    {
        [Tooltip("对应 modules 中唯一的名称。")]
        public string moduleName;
        [Tooltip("模型本地坐标的门槛位置，会随建筑旋转和缩放。")]
        public Vector3 threshold;
        [Tooltip("模型本地 X/Z 中出门的方向。")]
        public Vector2 outward = Vector2.up;
        [Tooltip("相对聚落中心，接入已有小路的位置。")]
        public Vector2 laneJoin;
        [Min(.1f)] public float width = .48f;
        [Min(.1f)] public float landingDepth = .38f;
    }

    /// <summary>Art-only composition recipe. Identity and occupancy remain in the shared world layout.</summary>
    [CreateAssetMenu(menuName = "Snowrail/美术/聚落组合配方")]
    public sealed class SettlementComposition : ScriptableObject
    {
        public int centerCell;
        public string displayName;
        [TextArea] public string designNotes;
        public SettlementModulePlacement[] modules = new SettlementModulePlacement[0];
        public SettlementLane[] lanes = new SettlementLane[0];
        public SettlementEntrance[] entrances = new SettlementEntrance[0];
        [Tooltip("相对据点中心的院落净空范围，不是行政占地。")]
        public Bounds[] openCourts = new Bounds[0];
        [Min(0)] public float edgeClearance = .6f;
        public Material foundationMaterial;
        public Material pathMaterial;
    }
}
