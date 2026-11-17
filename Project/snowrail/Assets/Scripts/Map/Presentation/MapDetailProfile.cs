using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/植被远近配置")]
    public sealed class MapDetailProfile : ScriptableObject
    {
        [Min(0.01f)] public float referenceTreeHeight = 1.55f;
        [Tooltip("树高达到此屏幕像素数时恢复立体树。")]
        [Min(1)] public float enterNearPixels = 18;
        [Tooltip("已经显示立体树时，低于此值才切到平面，防止临界缩放反复闪动。")]
        [Min(1)] public float leaveNearPixels = 12;
        [Tooltip("列车等细节观察点周围保留立体环境，独立于沙盘缩放。")]
        [Min(0)] public float focusRadius = 12;
        [Tooltip("共享树模型与远景树图之间，在离开/进入像素阈值区间渐变；各相机独立计算。仅用于共享模型森林层。")]
        public bool blendForestRepresentations;
        [Tooltip("新加载的树模型或突然缩放时，完成近远交接的最短时间。")]
        [Range(.05f,1)] public float forestBlendSeconds = .35f;
    }
}
