using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 一个停车点。挂在空物体上，摆到轨道附近即可 —— **只有水平位置参与计算**，
    /// 高度不参与（列车贴的是轨道，不是站台）。
    ///
    /// 用法：把 TrainConvoy 的 `stations` 数组填上这些标记，列车就会在它们前面刹车、
    /// 停稳、等 `dwell` 秒再起步。数组留空 = 全程匀速，不停车。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainStation : MonoBehaviour
    {
        [Tooltip("站名。只用于 Console 提示，方便验收时对号。")]
        public string stationName = "站";

        [Tooltip("停稳后停留多少秒。0 = 停一下就立刻走。")]
        public float dwell = 3f;

        [Tooltip("车头停在哪儿：0 = 正好停在标记点的投影处；正数 = 再往前开这么多米（站台长一点时用）。")]
        public float stopAhead = 0f;

        [Tooltip("终点站：停稳后保持停车，不再往 spline 末尾蹭。终点站必须勾，否则 dwell 结束后会继续前进去吃掉站区余量。")]
        public bool terminal = false;
    }
}
