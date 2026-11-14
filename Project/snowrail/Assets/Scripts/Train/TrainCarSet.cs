using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 一节车厢的尺寸与编组参数。
    /// ★ 为什么要这个资产：车厢尺寸原来写死在编辑器菜单的常量里（3.6 / 1.05 / 1.4），
    ///   美术（Evan）换车厢模型时只能改代码。放进 ScriptableObject 后，
    ///   在 Inspector 里拖一个数就能看效果，代码不用动。
    /// ★ 单位：米（Unity 场景单位）。局部轴约定：宽 = X、高 = Y、长 = Z（前进方向）。
    /// </summary>
    [CreateAssetMenu(fileName = "TrainCarSet", menuName = "Snowrail/列车/车厢尺寸配置")]
    public sealed class TrainCarSet : ScriptableObject
    {
        [Header("车体尺寸（局部：宽 X / 高 Y / 长 Z）")]
        public float length = 3.6f;
        public float width = 1.05f;
        public float height = 1.4f;

        [Header("轮对与离地")]
        [Tooltip("轨距（两钢轨中心距）。轮位横向偏移 = 轨距 / 2。现役收窄后为 0.476。")]
        public float gauge = 0.476f;
        [Tooltip("车底离轨面的间隙。")]
        public float floorClearance = 0.18f;

        [Header("编组")]
        public int carCount = 5;
        [Tooltip("相邻车厢的间距（沿弧长）。")]
        public float carSpacing = 4.2f;
        [Tooltip("前/后转向架到车体中心的距离，决定过弯时车体的姿态。")]
        public float bogieHalf = 1.55f;

        [Header("视觉替换（可选）")]
        [Tooltip("留空 = 用长方体占位。填了就用它的实例当 Body，根节点契约（Body / Bogie_F / Bogie_R）不变。")]
        public GameObject carPrefab;
    }
}
