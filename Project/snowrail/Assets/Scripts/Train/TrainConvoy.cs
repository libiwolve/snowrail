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

        [Tooltip("开局已经走过的弧长（米）。想从某个位置开始看就用它。")]
        public float startOffset = 0f;

        [Header("外观")]
        [Tooltip("车身是否要跟着坡度一起抬头/低头。列车建议勾上。")]
        public bool followSlope = true;

        [Header("到站停车")]
        [Tooltip("站台标记（场景里的空物体 + TrainStation）。留空 = 全程匀速，不停车。")]
        public TrainStation[] stations = new TrainStation[0];
        public event System.Action<TrainStation> StationStopped;

        [Tooltip("刹车减速度（米/秒²）。8 米/秒 在 1.2 时要 27 米才停得住。")]
        public float decel = 1.2f;

        [Tooltip("起步加速度（米/秒²）。比 decel 小一点，像重载列车。")]
        public float accel = 0.6f;

        [Tooltip("离停车点多近就吸附上去（米）。太小会永远差一点、看起来像蹭着走；太大会像瞬移。")]
        public float stopSnap = 0.08f;

        [Tooltip("勾上 = 到站时把当前车厢姿态打一行 Console，方便验收停得准不准。")]
        public bool logStops = false;

        float headS;
        bool stopped;

        // 到站状态
        float currentSpeed;
        float dwellLeft;
        float[] stationS = new float[0];
        int lastStoppedIndex = -1;   // 刚停过的那一站（-1 = 还没停过）
        float departS;               // 刚离开那一站时的车头弧长
        bool firstFrameDone;         // 只丢弃进入 Play 的第一个长帧（§56/§59）


        public TrainRailSpline Spline { get { return track != null ? track.Spline : null; } }
        public float Progress { get { return headS; } }
        public bool Stopped { get { return stopped; } }
        public float CurrentSpeed { get { return currentSpeed; } }

        /// <summary>
        /// 显式继续行驶（终点站停稳之后用）。**不要**用超大 dwell 或禁用组件来"继续"——
        /// 那会把站区余量吃掉、也说不清语义。
        /// </summary>
        public void Resume()
        {
            if (!stopped) return;
            stopped = false;
            lastStoppedIndex = -1;
            departS = headS;
        }

        void Awake()
        {
            if (track == null) track = GetComponent<TrainRailTrack>();
            if (track == null) track = GetComponentInParent<TrainRailTrack>();
            headS = startOffset;
            stopped = false;
            currentSpeed = speed;
            dwellLeft = 0f;
            lastStoppedIndex = -1;
            departS = 0f;
            firstFrameDone = false;
            ResolveStations();
            Place();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (stopped) return;

            TrainRailSpline spline = Spline;
            if (spline == null || !spline.IsUsable) return;

            // ★ 2026-11-09 §56/§59：只丢弃**进入 Play 的第一个长帧**（域重载/资源加载会给出十几秒的
            //   deltaTime），此后按真实时间积分。
            //   以前是每帧 Mathf.Min(Time.deltaTime, 0.05f)，等于把所有慢帧的超额时间永久丢掉：
            //   Codex 实测稳定巡航段有效速度从 8 掉到 6.53，低帧率下还会冲过站点。
            float dt = Time.deltaTime;
            if (!firstFrameDone) { firstFrameDone = true; dt = 0f; }
            if (dt <= 0f) { Place(); return; }

            // 定长小步：单步 ≤ 0.02 秒，一次 Update 最多补 32 步（0.64 秒）。
            // 更长的卡顿（切窗口、断点）只补到上限，剩下的**不追** —— 无限追帧会把自己卡死，
            // 而且真实卡顿本来就不该换算成"车又往前跑了大半张图"。
            const float StepMax = 0.02f;
            const int StepCap = 32;
            float budget = Mathf.Min(dt, StepMax * StepCap);
            int steps = Mathf.Clamp(Mathf.CeilToInt(budget / StepMax), 1, StepCap);
            float h = budget / steps;

            for (int k = 0; k < steps && !stopped; k++) Advance(spline, h);
            Place();
        }

        /// <summary>一个定长小步的推进：刹车 → 到站/越站判定 → 位移。</summary>
        void Advance(TrainRailSpline spline, float dt)
        {
            // 停站中：原地等，等够了就走
            if (dwellLeft > 0f)
            {
                dwellLeft -= dt;
                currentSpeed = 0f;
                return;
            }

            float targetSpeed = speed;
            float gap;
            int nextIndex = NextStationIndex(out gap);
            if (nextIndex >= 0)
            {
                // 刹车曲线：v² = 2·a·d ⇒ 此刻允许的最大速度 = sqrt(2·a·(d - 吸附余量))
                float allow = Mathf.Sqrt(2f * Mathf.Max(0.01f, decel) * Mathf.Max(0f, gap - stopSnap));
                targetSpeed = Mathf.Min(speed, allow);
            }

            float rate = targetSpeed > currentSpeed ? accel : decel;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, Mathf.Max(0.01f, rate) * dt);

            float nextS = headS + currentSpeed * dt;

            if (nextIndex >= 0)
            {
                float stationStop = stationS[nextIndex];
                // ★ 到站判定必须看「这一步会不会踩过去」：低帧率下速度还没降到 0.3 就冲过 stopS，
                //   旧逻辑会判成"这站已经过了"然后重新加速到 8 —— 正式路线上真实发生过（§59）。
                //   这里在**越站前一步**就吸附到 stopS 并置零，不放大 stopSnap、不挪停车点。
                bool willReach = nextS >= stationStop - stopSnap;
                bool slowEnough = gap <= stopSnap && currentSpeed < 0.3f;
                if (willReach || slowEnough)
                {
                    Arrive(spline, nextIndex);
                    return;
                }
            }

            headS = nextS;

            // ★ 只有一种语义：**开到哪停在哪**。没有绕回起点这回事
            //   （2026-11-08 用户：「在主场景其实就不用从头开始了，到哪里就是哪里了，
            //     不会存在传送到起点这样的机制」⇒ 绕圈和它的 Wrap 分支整段删掉，别留给 Evan 猜）。
            if (headS >= spline.Length)
            {
                if (!stopped && logStops)
                    Debug.Log(string.Format("[列车] 已到终点（全长 {0:F2} 米），停在原地。",
                        spline.Length));
                headS = spline.Length;
                currentSpeed = 0f;
                stopped = true;
            }
        }

        void Arrive(TrainRailSpline spline, int index)
        {
            headS = spline.Clamp(stationS[index]);
            currentSpeed = 0f;
            dwellLeft = Mathf.Max(0f, stations[index] != null ? stations[index].dwell : 0f);
            // ★ 记住刚停的是哪一站：否则起步那一刻 gap 仍然是 0，
            //   下一帧又判"到站"，dwell 重置 ⇒ 永远停在第二站不动。
            lastStoppedIndex = index;
            departS = headS;
            // ★ 终点站：停稳就锁死，别等 dwell 结束再往 spline 末尾蹭（那会把站区余量吃掉、
            //   并把前转向架夹在端点上）。以后要"继续行驶"走 Resume()，不靠超大 dwell 糊过去。
            bool terminal = stations[index] != null && stations[index].terminal;
            if (terminal) { dwellLeft = 0f; stopped = true; }
            StationStopped?.Invoke(stations[index]);
            if (logStops)
                Debug.Log(string.Format("[列车] 到站 {0}{1}：车头弧长 {2:F2} 米 / 全长 {3:F2} 米",
                    stations[index] != null ? stations[index].stationName : "#" + index,
                    terminal ? "（终点站，保持停车）" : "",
                    headS, spline.Length));
        }

        /// <summary>
        /// 找「前方最近的那一站」。返回 -1 表示前面没站了（跑过最后一站就是这种情况）。
        /// </summary>
        /// <param name="gap">离那一站还有多少米</param>
        int NextStationIndex(out float gap)
        {
            gap = 0f;
            TrainRailSpline spline = Spline;
            if (spline == null || stationS.Length == 0) return -1;

            int best = -1;
            float bestGap = float.MaxValue;

            for (int i = 0; i < stationS.Length; i++)
            {
                // ★ 刚停过的那一站先跳过：起步那一刻 gap 仍是 0，不跳的话每帧都判"到站"、
                //   dwell 被重置 ⇒ 车永远停在第二站。走出 1 米之后这一站才重新参与判定。
                if (i == lastStoppedIndex && headS - departS < 1f) continue;

                float d = stationS[i] - headS;

                // ★ 判「已经开过这一站」的门槛必须**小于 stopSnap**（这里原来是写死的 0.5 米）。
                //   门槛大于吸附距离时，车一进最后一米就被判成"这站过了"，停车条件永远不成立 —— 车一路开过去。
                if (d < -stopSnap) continue;   // 过了就过了，不会等下一圈

                if (d < bestGap) { bestGap = d; best = i; }
            }

            if (best < 0) return -1;
            gap = bestGap;
            return best;
        }

        /// <summary>把场景里的站台标记投影成弧长。只在 Awake 做一次 —— 标记是静态的。</summary>
        void ResolveStations()
        {
            TrainRailSpline spline = Spline;
            if (spline == null || !spline.IsUsable || stations == null || stations.Length == 0)
            {
                stationS = new float[0];
                return;
            }

            stationS = new float[stations.Length];
            for (int i = 0; i < stations.Length; i++)
            {
                float s = 0f;
                if (stations[i] != null)
                {
                    s = spline.Project(stations[i].transform.position) + stations[i].stopAhead;
                    s = spline.Clamp(s);
                }
                stationS[i] = s;
            }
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
                // ★ 车厢的 s **永远 Clamp 到 [0, Length]**，绝不让它 Wrap：车头还在起点时后面几节
                //   s 是负数，一 Wrap 就跑到线路另一头 —— 这就是"一进场景看到车厢在远处闪一下"的真身。
                //   车尾挂在线路起点外面是对的（物理上那一截还没上轨），不是 bug。
                // ★ 编辑期 Place() 时 Awake 还没跑过 ⇒ headS 仍是 0，整列车会全部叠在起点那一格上
                //   （实测五节车厢坐标一模一样）。没跑起来之前一律从 startOffset 起算。
                float baseS = headS > 0.0001f ? headS : startOffset;
                float s = spline.Clamp(baseS - i * carSpacing);
                PlaceCar(car, spline, s);
            }
        }

        void PlaceCar(Transform car, TrainRailSpline spline, float s)
        {
            // ★ 转向架取样点也要 Clamp：`PositionAt` 内部会 Wrap，后转向架在起点外时会跳到线路终点，
            //   于是车心落在"起点与终点之间"——车厢直接被拉成一条横跨全图的长条。
            Vector3 front = spline.PositionAt(spline.Clamp(s + bogieHalf));
            Vector3 rear = spline.PositionAt(spline.Clamp(s - bogieHalf));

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
