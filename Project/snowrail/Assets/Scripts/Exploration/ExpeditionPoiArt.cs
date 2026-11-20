using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 探险事件地标的 3D 素材表，顺序与 ExpeditionPoiKinds 一致。
    /// 放 Resources/Expedition/EventLandmarks，由编辑器菜单从 Art/EventLandmarks/Prefabs 生成，
    /// 避免手写场景引用。生成器没有在 Inspector 指定时按路径加载。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/探险/事件地标 3D 素材")]
    public sealed class ExpeditionPoiArt : ScriptableObject
    {
        [Tooltip("按 ExpeditionPoiKinds 顺序：通用六类、HotSpringCamp、AbandonedRailcar、AvalancheDeposit、IceCave、BunkerEntrance。")]
        public GameObject[] prefabs = new GameObject[0];
        [Tooltip("普通节点比例；端点统一乘 1.85/1.40。")]
        [Min(0.01f)] public float normalScale = 1f;
        [Tooltip("可选逐类型比例，顺序与 prefabs 相同；0 表示使用普通节点比例。")]
        public float[] scales = new float[0];
        [Tooltip("模型正面朝 -Z；是否额外转 180° 面向镜头方向（按需）。")]
        public bool yaw180 = false;

        public float ScaleFor(int kind)
        {
            if (scales != null && kind >= 0 && kind < scales.Length && scales[kind] > 0.01f)
                return scales[kind];
            return normalScale;
        }
    }
}
