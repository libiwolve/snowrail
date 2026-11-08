using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 多节车厢沿轨道行进：**每节车厢各自取自己那一段轨道的位姿**，不挂在车头下面同步转。
    ///
    /// 为什么必须各取各的：蛇形编组时第 3 节车厢在弯道上的位置，和「车头位置 + 固定偏移」
    /// 差得很远 —— 后者过弯会整列像一根硬棍子横扫过去，车厢之间还会互相穿插。正确做法是
    /// 每节车按「自己已经走了多少米」在弧长曲线上取样，弯道自然各自转向。
    ///
    /// 朝向 = **前转向架点 − 后转向架点**。这两个点也是真实转向架该在的地方，所以
    /// `Bogie_F` / `Bogie_R` 会被单独摆到轨道上；车体视觉（Body）只跟车根走，Evan 换模型时
    /// 只替换 Body，运动与转向架锚点都不动。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainConvoy : MonoBehaviour
    {
        [Header("数据")]
        [Tooltip("烘进场景的轨道。留空则用本物体或父物体上的 TrainRailTrack。")]
        public TrainRailTrack track;

        [Tooltip("车厢根节点，按「车头 → 车尾」顺序填。每个下面应有 Bogie_F / Bogie_R / Body。")]
        public Transform[] cars = new Transform[0];

        [Header("运动")]
        [Tooltip("前进速度（米/秒）。沙盘尺度下 6~12 比较像样。")]
        public float speed = 8f;

        [Tooltip("相邻车厢中心的弧长间距（米）。要比车厢长一点，否则过弯会叠在一起。")]
        public float carSpacing = 4.2f;

        [Tooltip("车厢中心到前后转向架的距离（米）。半个车长左右。")]
        public float bogieHalf = 1.55f;

        [Tooltip("勾上 = 跑完一圈从头再来；取消 = 到终点停住。")]
        public bool loop = true;

        [Tooltip("开局已经走过的弧长（米）。想从某个位置开始看就用它。")]
        public float startOffset = 0f;

        [Header("外观")]
        [Tooltip("车身是否要跟着坡度一起抬头/低头。列车建议勾上。")]
        public bool followSlope = true;

        float headS;
        bool stopped;

        public TrainRailSpline Spline { get { return track != null ? track.Spline : null; } }
        public float Progress { get { return headS; } }
        public bool Stopped { get { return stopped; } }

        void Awake()
        {
            if (track == null) track = GetComponent<TrainRailTrack>();
            if (track == null) track = GetComponentInParent<TrainRailTrack>();
            headS = startOffset;
            stopped = false;
            Place();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (stopped) return;

            TrainRailSpline spline = Spline;
            if (spline == null || !spline.IsUsable) return;

            headS += speed * Time.deltaTime;
            if (!loop && headS >= spline.Length)
            {
                headS = spline.Length;
                stopped = true;
            }

            Place();
        }

        /// <summary>把当前 headS 套用到每一节车厢上。改完参数想立刻看效果就手动调一次。</summary>
        public void Place()
        {
            TrainRailSpline spline = Spline;
            if (spline == null || !spline.IsUsable || cars == null) return;

            for (int i = 0; i < cars.Length; i++)
            {
                Transform car = cars[i];
                if (car == null) continue;

                // ★ 每节车自己的弧长位置：车头往后一节一节退，而不是共享一个 transform 的位移
                // ★ 不绕圈时要把 s 夹在 [0, Length] 里：车头刚到起点时后面几节 s 是负的，
                //   再让样条去 Wrap 会把它们瞬移到线路另一头（看上去像车厢飞到了地图外）。
                float s = headS - i * carSpacing;
                if (!loop) s = spline.Clamp(s);
                PlaceCar(car, spline, s);
            }
        }

        void PlaceCar(Transform car, TrainRailSpline spline, float s)
        {
            Vector3 front = spline.PositionAt(s + bogieHalf);
            Vector3 rear = spline.PositionAt(s - bogieHalf);

            // 车心 = 两个转向架的中点。比直接用 Sample(s) 更稳：曲线局部弯曲时中点不会
            // 因为前后取点不同而左右跳。
            car.position = (front + rear) * 0.5f;

            Vector3 forward = front - rear;
            if (forward.sqrMagnitude > 1e-6f)
            {
                Vector3 dir = forward.normalized;
                if (!followSlope) dir.y = 0f;
                if (dir.sqrMagnitude > 1e-6f)
                    car.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            Transform bf = car.Find("Bogie_F");
            if (bf != null) bf.position = front;

            Transform br = car.Find("Bogie_R");
            if (br != null) br.position = rear;
        }

        /// <summary>把列车挪到指定弧长（进度条 / 截图用）。</summary>
        public void SetProgress(float s)
        {
            headS = s;
            stopped = false;
            Place();
        }

        /// <summary>在 0~1 之间取位置，方便做「从起点到终点跑一遍」的验收。</summary>
        public void SetNormalized(float t)
        {
            TrainRailSpline spline = Spline;
            if (spline == null || !spline.IsUsable) return;
            SetProgress(Mathf.Clamp01(t) * spline.Length);
        }
    }
}
