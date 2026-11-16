using UnityEngine;

namespace Snowrail.Player
{
    /// <summary>
    /// 讓「沒有掛在車廂底下」的玩家跟著移動平台（＝車廂）跑。
    ///
    /// 為什麼需要這個：玩家一掛上物理（CharacterController / Rigidbody）就**不該再當車廂的子物件** ——
    /// 子物件會被父物件的位移「硬拖」，碰撞體會跟車廂互相推擠，結果就是站不穩、不跟車、被牆彈開。
    /// 正確做法是玩家留在世界座標，每幀由這支把「平台的位移與旋轉」補到玩家身上
    /// （業界叫 moving platform rider）。
    ///
    /// 它跟 `PlayerFirstPerson` 的合作方式：
    ///   - 位置：這支每幀補平台位移（含繞平台樞紐的旋轉）；
    ///   - 朝向：把平台的 yaw 變化透過 `AddYawDelta` 交給第一人稱控制器，
    ///     這樣「列車轉彎 → 你的身體也跟著轉」，但滑鼠視角仍然由你控制。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerPlatformRider : MonoBehaviour
    {
        [Tooltip("要跟隨的平台（通常是車廂 Car_N 或生成點）。由 PlayerSpawner 自動指定。")]
        public Transform platform;

        [Tooltip("勾 = 連平台的旋轉一起套用（列車轉彎時玩家也跟著轉向）。")]
        public bool applyRotation = true;

        [Tooltip("勾 = 把平台的 yaw 變化轉給第一人稱控制器（讓身體跟著車轉）。")]
        public bool addYawToController = true;

        [Tooltip("除錯：每幀印出平台位移（會很吵，只在查問題時開）。")]
        public bool logDeltas = false;

        [Tooltip("啟動後前幾秒，每秒印一次「平台這一秒走了多少」（0 = 不印）。查「玩家不跟車」很好用。")]
        public float startupLogSeconds = 4f;

        Transform lastPlatform;
        Vector3 lastPos;
        Quaternion lastRot;
        bool primed;
        float bornTime;
        float nextStartupLog;
        Vector3 lastStartupPos;

        PlayerFirstPerson fp;

        void Awake()
        {
            fp = GetComponent<PlayerFirstPerson>();
            bornTime = Time.time;
            nextStartupLog = Time.time + 1f;
        }

        /// <summary>指定平台並重置基準（換車廂、重生時呼叫）。</summary>
        public void Bind(Transform target)
        {
            platform = target;
            ResetBaseline();
        }

        /// <summary>把「現在的平台位置」當成基準，下一幀才開始補位移。</summary>
        public void ResetBaseline()
        {
            primed = false;
            lastPlatform = null;
        }

        // ★ 一定要 LateUpdate：等列車（Update）把自己搬到定位、玩家（Update）處理完輸入之後，
        //   才把平台的位移補上，否則會慢一幀、看起來像「走著走著被追上」。
        void LateUpdate()
        {
            if (platform == null) return;

            if (!primed || lastPlatform != platform)
            {
                lastPlatform = platform;
                lastPos = platform.position;
                lastRot = platform.rotation;
                primed = true;
                return;
            }

            Vector3 pPos = platform.position;
            Quaternion pRot = platform.rotation;

            Vector3 deltaMove = pPos - lastPos;
            Quaternion deltaRot = applyRotation ? (pRot * Quaternion.Inverse(lastRot)) : Quaternion.identity;

            if (deltaMove.sqrMagnitude > 1e-10f || deltaRot != Quaternion.identity)
            {
                // 位置：先繞「平台樞紐」旋轉自身相對位置，再平移
                Vector3 offset = transform.position - lastPos;
                Vector3 wanted = pPos + deltaRot * offset;
                Vector3 step = wanted - transform.position;

                // ★ 有 CharacterController 一定要走 controller.Move()，不能直接寫 transform.position：
                //   直接寫等於「傳送」，CC 的內部狀態會落後，下一幀它會用去穿透把玩家推回去 ——
                //   結果就是「跟著車跑一點點、但越拉越遠」（實測 8 m/s 的車、玩家只跟到 3.3 m/s）。
                CharacterController cc = GetComponent<CharacterController>();
                if (cc != null && cc.enabled) cc.Move(step);
                else transform.position = wanted;

                if (applyRotation)
                {
                    // 朝向：把平台的 yaw 變化交給第一人稱，不要直接改 transform（會跟滑鼠視角打架）
                    float yawDelta = Mathf.DeltaAngle(lastRot.eulerAngles.y, pRot.eulerAngles.y);
                    if (addYawToController && fp != null) fp.AddYawDelta(yawDelta);
                    else transform.rotation = deltaRot * transform.rotation;
                }

                if (logDeltas)
                    Debug.Log(string.Format("[載具] 平台位移 {0:0.000}、yaw {1:0.00}°",
                        deltaMove.magnitude, Mathf.DeltaAngle(lastRot.eulerAngles.y, pRot.eulerAngles.y)));
            }

            lastPos = pPos;
            lastRot = pRot;

            // 啟動診斷：印出「平台這一秒到底有沒有在動」——查「玩家不跟車」時最先看這個
            if (startupLogSeconds > 0.01f && Time.time < bornTime + startupLogSeconds && Time.time >= nextStartupLog)
            {
                nextStartupLog = Time.time + 1f;
                float movedThisSecond = (pPos - lastStartupPos).magnitude;
                lastStartupPos = pPos;
                Debug.Log(string.Format("[載具] 平台「{0}」這 1 秒位移 {1:0.00} 公尺；玩家離平台 {2:0.00} 公尺",
                    platform.name, movedThisSecond, Vector3.Distance(transform.position, pPos)));
            }
        }
    }
}
