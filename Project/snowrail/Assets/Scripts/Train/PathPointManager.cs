using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Path point manager: holds an ordered list of waypoints (path nodes) set in the Inspector
// and drives Train along them automatically, one hex-path segment per waypoint.
//
// It does not move the train itself:每段交给 Train.FollowPath（复用现有寻路/惯性/破雾），
// 本组件只负责"下一个节点是谁、什么时候算到达、要不要停下等待、走完去哪"。
[DisallowMultipleComponent]
public class PathPointManager : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("被驱动的列车。留空则运行时自动在场景里找一台。")]
    public Train train;

    [Header("路径节点")]
    [Tooltip("按顺序经过的路径节点。空元素会被跳过；节点必须属于 TileManager 的网格。")]
    public List<HexTile> waypoints = new List<HexTile>();

    [Tooltip("场景开始时自动出发。")]
    public bool autoStart = false;

    [Tooltip("走完最后一个节点后回到第一个节点，循环行驶。")]
    public bool loop = false;

    [Tooltip("每到达一个节点停留的秒数。0 = 不停，直接去下一个。")]
    [Min(0f)]
    public float waitAtWaypoint = 0f;

    [Header("显示")]
    [Tooltip("在 Scene 视图里画出节点与连线。")]
    public bool drawGizmos = true;

    /// <summary>是否正在自动行驶。</summary>
    public bool IsRunning { get; private set; }

    /// <summary>当前正在前往的节点下标；-1 = 未运行。</summary>
    public int CurrentIndex { get; private set; } = -1;

    /// <summary>每到达一个节点触发一次（下标, 节点）。</summary>
    public event Action<int, HexTile> WaypointReached;

    /// <summary>整条路线走完（非循环时）触发一次。</summary>
    public event Action RouteFinished;

    private Coroutine routeRoutine;

    private void Start()
    {
        if (autoStart)
        {
            StartRoute();
        }
    }

    // ---------------- 对外控制 ----------------

    /// <summary>从第一个节点开始自动行驶。已在运行则重新开始。</summary>
    public void StartRoute()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        ResolveTrain();
        if (train == null)
        {
            Debug.LogWarning("[PathPointManager] 没有可用的 Train，无法出发。", this);
            return;
        }

        if (waypoints == null || waypoints.Count == 0)
        {
            Debug.LogWarning("[PathPointManager] 路径节点列表为空，无法出发。", this);
            return;
        }

        if (routeRoutine != null)
        {
            StopCoroutine(routeRoutine);
        }

        CurrentIndex = 0;
        IsRunning = true;
        routeRoutine = StartCoroutine(RunRoute());
    }

    /// <summary>停止自动行驶（列车停在原地，保留剩余路线不接管）。</summary>
    public void StopRoute()
    {
        if (routeRoutine != null)
        {
            StopCoroutine(routeRoutine);
            routeRoutine = null;
        }

        IsRunning = false;
        CurrentIndex = -1;
    }

    /// <summary>暂停：让列车原地停住，节点进度保留，ResumeRoute 后从当前位置继续。</summary>
    public void PauseRoute()
    {
        if (train != null)
        {
            train.StopTrain();
        }
    }

    /// <summary>继续：取消暂停。</summary>
    public void ResumeRoute()
    {
        if (train != null)
        {
            train.StartTrain();
        }
    }

    /// <summary>整份替换路径节点列表。运行中调用会从新的列表第一个节点重新开始。</summary>
    public void SetWaypoints(IEnumerable<HexTile> nodes)
    {
        waypoints = nodes != null ? new List<HexTile>(nodes) : new List<HexTile>();

        if (IsRunning)
        {
            StartRoute();
        }
    }

    /// <summary>在末尾追加一个路径节点。</summary>
    public void AddWaypoint(HexTile node)
    {
        if (waypoints == null)
        {
            waypoints = new List<HexTile>();
        }

        waypoints.Add(node);
    }

    /// <summary>清空路径节点并停止自动行驶。</summary>
    public void ClearWaypoints()
    {
        StopRoute();
        waypoints.Clear();
    }

    // ---------------- 行驶逻辑 ----------------

    private IEnumerator RunRoute()
    {
        int skippedWithoutProgress = 0;

        while (true)
        {
            if (waypoints == null || waypoints.Count == 0)
            {
                break;
            }

            HexTile target = waypoints[CurrentIndex];

            if (!IsUsable(target, out string reason))
            {
                Debug.LogWarning($"[PathPointManager] 跳过第 {CurrentIndex} 个节点：{reason}", this);

                // 一个节点都没走成时不要空转（列表全是坏节点 + loop 的情况）。
                if (++skippedWithoutProgress >= waypoints.Count || !MoveToNextIndex())
                {
                    break;
                }

                continue;
            }

            HexTile from = train.NearestTile();
            if (from == null)
            {
                Debug.LogWarning("[PathPointManager] 找不到列车当前所在格，停止自动行驶。", this);
                break;
            }

            // FindPath(终点, 起点) —— 与 HexTile.OnSelectTile 的调用方向一致，返回 [起点 … 终点]。
            List<HexTile> segment = MapUtils.FindPath(target, from);
            if (segment == null || segment.Count == 0)
            {
                Debug.LogWarning($"[PathPointManager] 从 {from.name} 到 {target.name} 找不到路径，跳过该节点。", this);

                if (++skippedWithoutProgress >= waypoints.Count || !MoveToNextIndex())
                {
                    break;
                }

                continue;
            }

            skippedWithoutProgress = 0;
            train.FollowPath(segment);

            // 一段路走完（含被 StopTrain 暂停的情况：那时 IsMoving 仍为 true，会一直等）。
            while (train.IsMoving)
            {
                yield return null;
            }

            WaypointReached?.Invoke(CurrentIndex, target);

            if (waitAtWaypoint > 0f)
            {
                yield return new WaitForSeconds(waitAtWaypoint);
            }

            if (!MoveToNextIndex())
            {
                break;
            }
        }

        IsRunning = false;
        CurrentIndex = -1;
        routeRoutine = null;
        RouteFinished?.Invoke();
    }

    // 返回 false = 路线结束（非循环时走完了最后一个节点）。
    private bool MoveToNextIndex()
    {
        CurrentIndex++;

        if (CurrentIndex < waypoints.Count)
        {
            return true;
        }

        if (loop)
        {
            CurrentIndex = 0;
            return true;
        }

        return false;
    }

    private bool IsUsable(HexTile node, out string reason)
    {
        if (node == null)
        {
            reason = "节点为空";
            return false;
        }

        TileManager manager = TileManager.instance;
        if (manager != null && manager.hexTiles != null &&
            Array.IndexOf(manager.hexTiles, node) < 0)
        {
            reason = "节点不在 TileManager 的网格里";
            return false;
        }

        reason = null;
        return true;
    }

    private void ResolveTrain()
    {
        if (train == null)
        {
            train = FindObjectOfType<Train>();
        }
    }


    private void OnDrawGizmos()
    {
        if (!drawGizmos || waypoints == null || waypoints.Count == 0)
        {
            return;
        }

        for (int i = 0; i < waypoints.Count; i++)
        {
            HexTile node = waypoints[i];
            if (node == null)
            {
                continue;
            }

            Vector3 position = node.transform.position + new Vector3(0f, 1.5f, 0f);
            Gizmos.color = i == CurrentIndex ? Color.yellow : Color.cyan;
            Gizmos.DrawSphere(position, 0.25f);

            if (i > 0 && waypoints[i - 1] != null)
            {
                Vector3 previous = waypoints[i - 1].transform.position + new Vector3(0f, 1.5f, 0f);
                Gizmos.color = new Color(1f, 0.6f, 0f, 0.9f);
                Gizmos.DrawLine(previous, position);
            }
        }
    }
}
